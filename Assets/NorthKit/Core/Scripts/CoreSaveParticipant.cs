using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Core's own block: game time, the player's transform, loose world drops, and the
    /// state of harvestable world objects (trees, rocks, ore).
    ///
    /// <b>How it avoids touching Builder.</b> A building piece is also a Hittable, so a
    /// naive scan would save walls here too. The filter is <see cref="IHitReceiver"/> —
    /// a Core interface that BuildingPiece implements. A Hittable WITH a receiver is
    /// somebody else's business (Builder saves it, refunds it, cascades it); a Hittable
    /// WITHOUT one is a plain resource object and ours. Core never names BuildingPiece.
    ///
    /// Add this component next to SaveSystem.
    /// </summary>
    [DisallowMultipleComponent]
    public class CoreSaveParticipant : MonoBehaviour, ISaveParticipant
    {
        [Tooltip("The player's transform (position/rotation are saved). If left empty, the " +
                 "object tagged \"Player\" is used.")]
        public Transform player;

        [Tooltip("Save loose items lying on the ground (WorldItem). Turn off if your game " +
                 "despawns them anyway.")]
        public bool saveWorldDrops = true;

        [Tooltip("Save harvestable world objects (trees, rocks) — their HP, and the fact that " +
                 "chopped-down ones are gone. Turn off if your world regenerates on load.")]
        public bool saveWorldResources = true;

        public string Key => "core";
        public int Order => 0;      // world first: everything else is placed into it
        public int Version => 1;

        void OnEnable() => SaveRegistry.Register(this);
        void OnDisable() => SaveRegistry.Unregister(this);

        // ── DTOs (flat: JsonUtility handles nothing else) ─────────────────────

        [System.Serializable]
        class DropDto
        {
            public string itemId;
            public int quantity;
            public Vector3 pos;
            public Vector3 rot;   // euler
        }

        [System.Serializable]
        class ResourceDto
        {
            public string saveId;
            public float hp;
            public bool harvested;   // chopped down: present in the scene, but disabled
        }

        [System.Serializable]
        class CoreBlock
        {
            public double gameTime;
            public bool hasPlayer;
            public Vector3 playerPos;
            public Vector3 playerRot;   // euler
            public List<DropDto> drops = new List<DropDto>();
            public List<ResourceDto> resources = new List<ResourceDto>();
        }

        // ── Capture ───────────────────────────────────────────────────────────

        public string Capture()
        {
            var block = new CoreBlock();

            if (GameClock.Instance != null)
                block.gameTime = GameClock.Instance.GameTime;

            Transform p = ResolvePlayer();
            if (p != null)
            {
                block.hasPlayer = true;
                block.playerPos = p.position;
                block.playerRot = p.eulerAngles;
            }

            if (saveWorldDrops)
            {
                foreach (var wi in FindObjectsByType<WorldItem>())
                {
                    if (wi == null || wi.itemData == null || wi.quantity <= 0) continue;
                    block.drops.Add(new DropDto
                    {
                        itemId = ItemRegistry.GetId(wi.itemData) ?? "",
                        quantity = wi.quantity,
                        pos = wi.transform.position,
                        rot = wi.transform.eulerAngles,
                    });
                }
            }

            if (saveWorldResources)
            {
                // FindObjectsInactive.Include is REQUIRED: a chopped-down tree isn't destroyed,
                // it's disabled (Hittable.Harvested). Without Include it wouldn't make it into the
                // save, and loading would resurrect it as if nothing happened.
                foreach (var h in FindObjectsByType<Hittable>(FindObjectsInactive.Include))
                {
                    if (h == null) continue;
                    if (h.GetComponent<IHitReceiver>() != null) continue;   // a building piece — that's Builder's business
                    if (string.IsNullOrEmpty(h.SaveId)) continue;           // no id — don't save it

                    block.resources.Add(new ResourceDto
                    {
                        saveId = h.SaveId,
                        hp = h.currentHp,
                        harvested = h.Harvested,
                    });
                }
            }

            return JsonUtility.ToJson(block);
        }

        // ── Restore ───────────────────────────────────────────────────────────

        public void Restore(string json, int version)
        {
            var block = JsonUtility.FromJson<CoreBlock>(json);
            if (block == null) return;

            if (GameClock.Instance != null)
                GameClock.Instance.SetGameTime(block.gameTime);

            Transform p = ResolvePlayer();
            if (p != null && block.hasPlayer)
            {
                // A CharacterController overrides transform writes on the same frame — disable
                // it across the teleport, otherwise the player snaps straight back.
                var cc = p.GetComponent<CharacterController>();
                bool hadCC = cc != null && cc.enabled;
                if (hadCC) cc.enabled = false;

                p.SetPositionAndRotation(block.playerPos, Quaternion.Euler(block.playerRot));

                if (hadCC) cc.enabled = true;
            }

            if (saveWorldDrops) RestoreDrops(block.drops);
            if (saveWorldResources) RestoreResources(block.resources);
        }

        void RestoreDrops(List<DropDto> drops)
        {
            // Wipe what's on the ground now, then respawn what the file says.
            foreach (var wi in FindObjectsByType<WorldItem>())
                if (wi != null) Destroy(wi.gameObject);

            if (drops == null) return;

            foreach (var d in drops)
            {
                if (d == null || d.quantity <= 0) continue;

                ItemData item = ItemRegistry.Resolve(d.itemId);
                if (item == null)
                {
                    Debug.LogWarning($"[Save] Dropped item \"{d.itemId}\" is not in the project any " +
                              "more — that drop is skipped.");
                    continue;
                }

                var rot = Quaternion.Euler(d.rot);
                GameObject go = item.dropPrefab != null
                    ? Instantiate(item.dropPrefab, d.pos, rot)
                    : new GameObject($"Drop_{item.itemName}");

                if (item.dropPrefab == null)
                {
                    go.transform.SetPositionAndRotation(d.pos, rot);
                    go.AddComponent<SphereCollider>().radius = 0.25f;
                }

                var wi = go.GetComponent<WorldItem>() ?? go.AddComponent<WorldItem>();
                wi.itemData = item;
                wi.quantity = d.quantity;
                wi.addRigidbody = true;
                wi.dropEndTime = 0f;              // pickable immediately — it's been lying there
                wi.initialImpulse = Vector3.zero; // and it isn't being thrown
            }
        }

        void RestoreResources(List<ResourceDto> saved)
        {
            var byId = new Dictionary<string, ResourceDto>();
            if (saved != null)
            {
                foreach (var r in saved)
                    if (r != null && !string.IsNullOrEmpty(r.saveId)) byId[r.saveId] = r;
            }

            foreach (var h in FindObjectsByType<Hittable>(FindObjectsInactive.Include))
            {
                if (h == null) continue;
                if (h.GetComponent<IHitReceiver>() != null) continue;   // a building piece — that's Builder's business
                if (string.IsNullOrEmpty(h.SaveId)) continue;

                if (byId.TryGetValue(h.SaveId, out var dto))
                {
                    // In the save. Restore exactly the state it was in:
                    // chopped down (disabled) or standing (enabled, with its HP).
                    // Doesn't go through Die(): that would spawn drops again, and the real drops
                    // are already restored above — we'd end up with twice the wood out of thin air.
                    if (dto.harvested) h.RestoreHarvested();
                    else h.RestoreAlive(dto.hp);
                }
                else
                {
                    // Present in the scene, missing from the file → the object appeared after the save
                    // (runtime spawn). It wasn't part of the saved world — remove it.
                    Destroy(h.gameObject);
                }
            }
        }

        Transform ResolvePlayer()
        {
            if (player != null) return player;
            var tagged = GameObject.FindGameObjectWithTag("Player");
            return tagged != null ? tagged.transform : null;
        }
    }
}