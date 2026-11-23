using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A resource gathered with a key press (berries, mushrooms, flowers, twigs) — WITHOUT a tool.
    ///
    /// <b>Difference from Hittable.</b> Hittable is "hit with a tool until HP runs out" (tree,
    /// ore): needs an axe and HarvestSystem (that's in Builder) — that's the paid package's
    /// harvesting. Gathering with E is a basic interaction: walk up, press. No tool, no hit. So
    /// this is a lightweight component in Core, and the free inventory relies on it (in the
    /// free scene items are gathered by hand, not knocked out).
    ///
    /// <b>Behaves like a tree when cut:</b> what's gathered DROPS on the ground as a WorldItem
    /// (via item.dropPrefab), rather than jumping into the bag. It's then picked up the normal
    /// way — auto-pickup or E, like any item. The GLOBAL yield multiplier from settings
    /// (Settings.Current) also applies — same as Hittable.SpawnDrops, so "×2 resources" works
    /// here too.
    ///
    /// <b>Self-contained.</b> Its own ray, its own key, its own hint. NOT through PickupManager
    /// (that's in Inventory, a Core→Inventory dependency isn't allowed).
    ///
    /// <b>Setup.</b> On a bush: this component, item = Flower, amountPerHarvest = 2,
    /// yieldMultiplier = 1, respawnSeconds = 60, visualRoot = the flower's child mesh.
    /// The object needs a collider (the ray has to hit something). item must have a dropPrefab.
    /// </summary>
    [DisallowMultipleComponent]
    public class Harvestable : MonoBehaviour, ISaveIdentified
    {
        [Header("Harvest")]
        [Tooltip("Give what's gathered STRAIGHT to the inventory (no dropping on the ground). For " +
                 "water/wells: no flying drops, gather → in the bag. dropPrefab isn't needed then. If " +
                 "the inventory doesn't accept it (full/overweight) — the gather doesn't count, come back later.")]
        public bool giveToInventory = false;

        [Tooltip("What drops when gathered. This ItemData MUST have a dropPrefab — the item falls " +
                 "to the ground as a WorldItem instead of going straight into the bag.")]
        public ItemData item;

        [Tooltip("How many per gather, BEFORE the global multiplier.")]
        [Min(1)] public int amountPerHarvest = 1;

        [Tooltip("This bush's local multiplier, on top of the global one from settings.\n" +
                 "1 = normal. 2 = twice as generous for this bush specifically.\n" +
                 "Total = amountPerHarvest × yieldMultiplier × global_multiplier.")]
        [Min(0f)] public float yieldMultiplier = 1f;

        [Tooltip("Drop prefab. Empty = taken from item.dropPrefab.")]
        public GameObject dropPrefabOverride;

        [Header("Respawn")]
        [Tooltip("Seconds until the resource regrows. 0 = never regrows.\n\n" +
                 "Seconds are REAL — the same scale as food effects and stations: one timescale for " +
                 "the whole package, nothing to recompute. The countdown pauses in menus too.")]
        [Min(0f)] public float respawnSeconds = 0f;

        [Header("Charges / recharge")]
        [Tooltip("How many times it can be gathered IN A ROW, with no delay, before the node is " +
                 "depleted. 1 = as before (gather → respawn). Example: a well with 3 portions of " +
                 "water, a bush with 3-5 berries.")]
        [Min(1)] public int charges = 1;
        [Tooltip("Long cooldown (sec) AFTER all charges are depleted — every charge is restored at " +
                 "once. 0 = uses respawnSeconds (backward compatibility).")]
        [Min(0f)] public float rechargeSeconds = 0f;
        [Tooltip("Hide visualRoot when depleted. OFF for water/gathering points (nothing to hide) — " +
                 "then there's no warning about an empty visualRoot either.")]
        public bool hideOnHarvest = true;

        [Tooltip("What to hide while \"empty\" (the flower/berry mesh).\n" +
                 "Empty = the whole object is hidden — but then with respawnSeconds > 0 it won't " +
                 "regrow (a disabled object doesn't tick).")]
        public GameObject visualRoot;

        [Header("Drop")]
        [Tooltip("Stacked = one WorldItem with the whole amount (cheap, fast pickup).\n" +
                 "Scattered = several items in a cluster (more visible, more expensive). Same as Hittable.")]
        public DropMode dropMode = DropMode.Stacked;

        [Tooltip("Scattered: how many per item in a cluster. 1 = every berry separate.")]
        [Min(1)] public int clusterSize = 1;

        [Tooltip("Scattered: cap on the number of physical items, so that 50 berries don't drop " +
                 "50 objects and tank performance.")]
        [Min(1)] public int maxPhysicalDrops = 12;

        [Tooltip("Radius the item drops within around the bush.")]
        public float dropScatter = 0.3f;

        [Tooltip("Upward pop force of the drop.")]
        public float dropPopForce = 2.5f;

        [Tooltip("How many seconds the drop can't be picked up after gathering.\n" +
                 "Otherwise the flower falls at your feet and is instantly sucked up — the player " +
                 "never sees what actually dropped. 0.6-1.0 = it falls, sits, then you pick it up.")]
        [Min(0f)] public float pickupDelay = 0.7f;

        [Header("Interaction")]
        public KeyCode gatherKey = KeyCode.E;

        [Tooltip("Gather range (metres).")]
        public float reach = 3.5f;

        [Tooltip("Aim ray radius (m). 0 = a thin ray (old behaviour). ~0.4 = a thick ray, like " +
                 "item pickup: easy to land the reticle on a small/thin target (a little bush, a " +
                 "spot by the river) without pixel-perfect aim.")]
        public float aimRadius = 0.4f;

        [Tooltip("Aim camera. Empty = Camera.main.")]
        public Camera aimCamera;

        [Header("Hint")]
        public InventoryUILocalization localization;

        static Harvestable _current;   // who's currently being looked at — so there's only one hint

        [HideInInspector, SerializeField] private SaveId _saveId;

        /// <summary>Stable id between saves (ISaveIdentified).</summary>
        public string SaveId => _saveId.Value;

        /// <summary>Overwrite the id — called by Builder if the bush is recreated.</summary>
        public void SetSaveId(string id) => _saveId.Assign(id);

        bool _harvested;

        // This node's collider — to measure the distance to ITS EDGE (via bounds), not the
        // pivot. Critical for stretched-out zones (a gathering point along a riverbank): the
        // pivot is at the centre of the box, the player walks along the edge — the distance
        // to the pivot is often > reach even though the player is inside the zone.
        // bounds.ClosestPoint is safe on ANY collider (including non-convex MeshCollider),
        // unlike Collider.ClosestPoint, which throws on those.
        Collider _col;

        void Awake() => _col = GetComponent<Collider>();

        /// <summary>
        /// Seconds left until it regrows. The REMAINDER specifically, not a point in time:
        /// Time.time counts from application start, so after loading a save any saved moment
        /// would end up in the past and every bush would regrow at once.
        ///
        /// Counts down via Time.deltaTime, not by comparing to Time.time — so the countdown
        /// naturally pauses in menus: at timeScale = 0 the delta is zero. The same scale used
        /// by food effects and stations, so the number in the inspector means the same thing
        /// everywhere.
        /// </summary>
        float _respawnLeft;
        int _chargesLeft = -1;   // -1 = not initialized yet

        void EnsureCharges() { if (_chargesLeft < 0) _chargesLeft = Mathf.Max(1, charges); }
        float EffectiveCooldown() => rechargeSeconds > 0f ? rechargeSeconds : respawnSeconds;

        /// <summary>Charges remaining 0..1 — for binding visuals (water level / bush appearance).</summary>
        public float ChargesLeft01 =>
            charges > 0 ? Mathf.Clamp01((_chargesLeft < 0 ? charges : _chargesLeft) / (float)charges) : 0f;

        /// <summary>Currently gathered and waiting to regrow.</summary>
        public bool IsHarvested => _harvested;

        // Active camera accounting for FPS/TPS. Camera.main in third person would return the
        // wrong camera, and the ray would fly somewhere other than where the player is
        // looking — the bush would be "invisible". CameraModeProvider returns whichever
        // camera is actually rendering (StorageChest uses the same one).
        Camera Cam
        {
            get
            {
                if (aimCamera != null) return aimCamera;
                var active = CameraModeProvider.ActiveCamera();
                return active != null ? active : Camera.main;
            }
        }

        // Player position — to measure distance FROM THEM, not from the camera. In third
        // person the camera hangs behind the back, and the distance from it to the bush
        // exceeds reach even though the player is standing right next to it. We find the
        // player through the inventory (it's on the player) — without naming Demo types.
        Vector3 PlayerPos
        {
            get
            {
                var inv = InventoryProvider.Current as MonoBehaviour;
                return inv != null ? inv.transform.position : (Cam != null ? Cam.transform.position : transform.position);
            }
        }

        void OnDisable()
        {
            if (_current == this) { HintSystem.ClearPrompt(); _current = null; }
        }

        void Update()
        {
            if (_harvested)
            {
                if (EffectiveCooldown() <= 0f) return;   // doesn't regrow
                _respawnLeft -= Time.deltaTime;
                if (_respawnLeft <= 0f) Respawn();
                return;
            }

            if (IsAimedAt())
            {
                _current = this;
                ShowPrompt();
                if (GetKeyDown(gatherKey)) Gather();
            }
            else if (_current == this)
            {
                HintSystem.ClearPrompt();
                _current = null;
            }
        }

        bool IsAimedAt()
        {
            if (UIInputGate.Block || item == null) return false;
            var cam = Cam;
            if (cam == null) return false;

            // Distance to the EDGE of the collider (via bounds — safe on any type), not the
            // pivot: a stretched-out zone (a riverbank) is correctly cut off by distance along its whole length.
            Vector3 playerPos = PlayerPos;
            Vector3 nearest = _col != null ? _col.bounds.ClosestPoint(playerPos) : transform.position;
            float toPlayer = Vector3.Distance(playerPos, nearest);
            if (toPlayer > reach) return false;   // too far regardless

            // A RAY IS REQUIRED: the player has to aim at the node. Without it a
            // stretched-out zone could be gathered from any point inside the box (and the
            // box runs along the whole bank) — "water from anywhere".
            //
            // IMPORTANT: try a THIN Raycast first, then a THICK SphereCast only if it
            // misses. Reason: SphereCast does NOT register a collider it starts INSIDE — and
            // near the target (within reach) a sphere of radius aimRadius almost always
            // starts intersecting the collider, so a lone SphereCast returned false
            // EVERYWHERE ("harvest stopped working"). The thin ray always catches a
            // point-blank target; the thick one only picks up small/thin targets when the thin one misses.
            Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));
            float dist = reach + 30f;

            if (HitsThis(Physics.Raycast(ray, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Collide), hit))
                return true;

            if (aimRadius > 0f &&
                HitsThis(Physics.SphereCast(ray, aimRadius, out hit, dist, ~0, QueryTriggerInteraction.Collide), hit))
                return true;

            return false;
        }

        // true if the ray hit precisely THIS node (or its child collider).
        bool HitsThis(bool didHit, RaycastHit hit)
        {
            if (!didHit || hit.collider == null) return false;
            var owner = hit.collider.GetComponentInParent<Harvestable>();
            return owner == this;
        }

        void Gather()
        {
            // The total amount (local × global multiplier) is computed once.
            int baseAmount = Mathf.Max(1, Mathf.RoundToInt(amountPerHarvest * Mathf.Max(0f, yieldMultiplier)));
            int amount = Settings.Current != null
                ? Settings.Current.ApplyHarvestMultiplier(item, baseAmount)
                : baseAmount;
            if (amount <= 0) { MarkHarvested(); return; }

            // "Straight to inventory" mode: no ground drop (water/well). dropPrefab not needed.
            if (giveToInventory)
            {
                var inv = InventoryProvider.Current;
                if (inv == null || !inv.TryAdd(item, amount))
                    return;   // nowhere to put it (no inventory/full/overweight) — doesn't count, come back later
                GameEvents.RaiseResourceHarvested(item, amount);
                MarkHarvested();
                return;
            }

            // Otherwise — like a tree: drop a WorldItem via dropPrefab.
            GameObject prefab = dropPrefabOverride != null ? dropPrefabOverride : item.dropPrefab;
            if (prefab == null)
            {
                Debug.LogWarning($"[Harvestable] \"{name}\": item \"{item.name}\" has no dropPrefab " +
                                 "and dropPrefabOverride is empty — nothing to drop.", this);
                return;
            }

            GameEvents.RaiseResourceHarvested(item, amount);   // "dropped", same as a tree

            if (dropMode == DropMode.Stacked)
                SpawnDrop(prefab, amount);
            else
                foreach (int qty in SplitQuantity(amount, clusterSize, maxPhysicalDrops))
                    SpawnDrop(prefab, qty);

            MarkHarvested();
        }

        // Splits total into clusters of clusterSize, capped at maxItems items. The same
        // algorithm as Hittable — so the bush and the tree behave the same way.
        static System.Collections.Generic.IEnumerable<int> SplitQuantity(int total, int clusterSize, int maxItems)
        {
            clusterSize = Mathf.Max(1, clusterSize);
            maxItems = Mathf.Max(1, maxItems);

            int count = Mathf.CeilToInt((float)total / clusterSize);
            count = Mathf.Min(count, maxItems);
            if (count < 1) count = 1;

            int baseQty = total / count;
            int remainder = total - baseQty * count;

            for (int i = 0; i < count; i++)
                yield return baseQty + (i < remainder ? 1 : 0);
        }

        void SpawnDrop(GameObject prefab, int quantity)
        {
            Vector2 r = Random.insideUnitCircle * dropScatter;
            // A bit above the bush: dropping right at ground level while standing over the
            // bush spawns the drop right inside the pickup zone, and it gets sucked up instantly despite the delay.
            Vector3 pos = transform.position + new Vector3(r.x, 1.0f, r.y);

            GameObject go = Instantiate(prefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var wi = go.GetComponent<WorldItem>() ?? go.AddComponent<WorldItem>();
            wi.itemData = item;
            wi.quantity = quantity;
            wi.addRigidbody = true;
            wi.dropEndTime = Time.time + Mathf.Max(0.1f, pickupDelay);   // guards against an instant pickup
            wi.initialImpulse = Vector3.up * dropPopForce + new Vector3(r.x, 0f, r.y) * 1.5f;
        }

        void MarkHarvested()
        {
            EnsureCharges();
            _chargesLeft--;

            if (_chargesLeft > 0)
                return;   // charges remain — the node stays available, no delay

            // Depleted: long cooldown, all charges will be restored at once.
            _harvested = true;
            _respawnLeft = EffectiveCooldown();
            if (hideOnHarvest) SetVisual(false);
            if (_current == this) { HintSystem.ClearPrompt(); _current = null; }
        }

        void Respawn()
        {
            _harvested = false;
            _chargesLeft = Mathf.Max(1, charges);
            SetVisual(true);
        }

        // ── Save ─────────────────────────────────────────────────────────────
        /// <summary>Seconds until regrowth; 0 — intact or already regrown.</summary>
        public float SecondsUntilRespawn()
            => _harvested ? Mathf.Max(0f, _respawnLeft) : 0f;

        /// <summary>
        /// Restore state from the save. The remainder is recomputed from the CURRENT moment,
        /// not restored as an absolute value: the saved time belongs to that session, and in
        /// a new one it would mean either instant regrowth or an endless wait.
        /// </summary>
        public void RestoreHarvested(bool harvested, float secondsLeft)
        {
            _harvested = harvested;
            _respawnLeft = harvested ? Mathf.Max(0f, secondsLeft) : 0f;
            _chargesLeft = harvested ? 0 : Mathf.Max(1, charges);
            SetVisual(!harvested || !hideOnHarvest);
        }

        void SetVisual(bool visible)
        {
            if (visualRoot != null) visualRoot.SetActive(visible);
            else gameObject.SetActive(visible);
        }

        /// <summary>
        /// Gather hint. Goes through Loc, not through InventoryUILocalization: those assets
        /// no longer exist in the project, the reference was always null, and the hint
        /// silently showed the built-in English string, never reacting to a language change.
        ///
        /// The name comes from DisplayName — the translated one, not the raw authoring field.
        /// </summary>
        void ShowPrompt()
        {
            string fmt = Text("ui.survival.harvest.format", "{0}  \u2014  gather  [{1}]");
            HintSystem.SetPrompt(string.Format(fmt,
                item != null ? item.DisplayName : "", gatherKey.ToString()));
        }

        /// <summary>
        /// A string from the active dictionary, with a built-in fallback. Loc.T returns the
        /// key itself when there's no translation — that's the sign of a miss: showing the
        /// player "ui.survival.harvest.format" is worse than an English phrase.
        /// </summary>
        static string Text(string key, string fallback)
        {
            string value = Loc.T(key);
            return string.IsNullOrEmpty(value) || value == key ? fallback : value;
        }

        static string L(string localized, string fallback)
            => string.IsNullOrEmpty(localized) ? fallback : localized;

        static bool GetKeyDown(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;
            if (key == KeyCode.E) return kb.eKey.wasPressedThisFrame;
            if (key == KeyCode.F) return kb.fKey.wasPressedThisFrame;
            return false;
#else
            return Input.GetKeyDown(key);
#endif
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            _saveId.EnsureAssigned();
            if (hideOnHarvest && EffectiveCooldown() > 0f && visualRoot == null)
                Debug.LogWarning($"[Harvestable] \"{name}\": hides visualRoot when depleted, but it's empty — " +
                                 "the whole object will be hidden and won't recover (a disabled object doesn't tick). " +
                                 "Set visualRoot, or disable hideOnHarvest (for water/gathering points).", this);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, reach);
        }
#endif
    }
}