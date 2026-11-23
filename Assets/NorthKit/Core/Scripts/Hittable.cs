using UnityEngine;

namespace BuilderSystem
{
    /// <summary>How drops are spawned in the world.</summary>
    public enum DropMode
    {
        /// <summary>One WorldItem carrying the full quantity (cheap, fast pickup).</summary>
        Stacked,
        /// <summary>Several WorldItems so the drop is visible as a pile (pricier).</summary>
        Scattered
    }

    /// <summary>
    /// The single "damageable / destructible" component — the project's ONE damage model.
    /// Attach to ANYTHING that can be hit and destroyed: trees, rocks, ore, building pieces,
    /// and (Survival) static food sources like a carcass or a fishing spot.
    ///
    /// Lives in CORE, so one axe behaves the same way whether it hits a tree or a boar. A
    /// second, parallel health system in another module would be the real disaster here: a
    /// buyer owning both packages would end up with two damage systems and two sets of rules.
    ///
    /// Damage model (one place for everything):
    ///   • Each Hittable has a resourceType (Wood / Stone / Metal / custom).
    ///   • A list of vulnerabilities {toolType, multiplier} decides which tools hurt
    ///     it and how much. Final hit = tool.harvestDamage × multiplier.
    ///   • If the vulnerabilities list is empty, falls back to: any tool whose
    ///     canHarvest contains this resourceType deals full (×1) damage.
    ///
    /// On destruction:
    ///   • If an <see cref="IHitReceiver"/> companion is present (BuildingPiece is the one in
    ///     Builder), it OWNS the outcome — refund of build materials, support-graph unregister,
    ///     cascade — and Hittable spawns NO drops of its own and destroys nothing.
    ///   • Otherwise (tree, rock, carcass) Hittable spawns its own `drops` and destroys itself.
    ///
    /// Core never names BuildingPiece: the dependency is INVERTED through IHitReceiver, so this
    /// component works with the paid Builder present or absent.
    ///
    /// So a tree and a wooden wall are configured the SAME way (resourceType=Wood,
    /// same tool vulnerability) — no per-object duplication.
    /// </summary>
    public class Hittable : MonoBehaviour, ISaveIdentified
    {
        [System.Serializable]
        public class DamageVulnerability
        {
            [Tooltip("Tool category (ResourceType) that can damage this object.")]
            public ResourceType toolType;
            [Tooltip("Damage multiplier. Final = tool.harvestDamage × multiplier.")]
            public float multiplier = 1f;
        }
        // ── Save identity ────────────────────────────────────────────
        // Set automatically in the editor. A runtime copy gets its own via
        // SaveIdUtil.RegenerateAll. Hidden: this is a mechanism, not a setting.
        [HideInInspector, SerializeField] private SaveId _saveId;

        /// <summary>Stable object id between saves (ISaveIdentified).</summary>
        public string SaveId => _saveId.Value;

        /// <summary>Overwrite the id (when restoring a saved object).</summary>
        public void SetSaveId(string id) => _saveId.Assign(id);

        void OnValidate() => _saveId.EnsureAssigned();
        [Header("Type")]
        [Tooltip("Material/category of this object (Wood, Stone, Metal, ...).")]
        public ResourceType resourceType;

        [Header("Vulnerabilities")]
        [Tooltip("Which tool categories damage this object and how strongly.\n" +
                 "Final damage = tool.harvestDamage × multiplier.\n" +
                 "Leave empty to fall back to: any tool whose canHarvest contains " +
                 "this object's resourceType deals ×1 damage.")]
        public DamageVulnerability[] vulnerabilities;

        [Header("Stats")]
        public float maxHp = 75f;
        [System.NonSerialized] public float currentHp;

        [Header("Drops (ignored if an IHitReceiver companion, e.g. BuildingPiece, is attached)")]
        [Tooltip("What drops on destruction (material + amount). For building pieces " +
                 "this is ignored — refund comes from BuildingPiece build cost.")]
        public BuildingCost[] drops;
        [Tooltip("WorldItem prefab for drops. If unset, taken from ItemData.dropPrefab.")]
        public GameObject dropPrefabOverride;
        public DropMode dropMode = DropMode.Stacked;
        [Min(1)] public int clusterSize = 1;
        [Min(1)] public int maxPhysicalDrops = 12;
        public float dropScatter = 0.4f;
        public float dropPopForce = 2.5f;

        // Hit feedback now comes from data, not per-object fields:
        //   • delay  → from the tool's ItemData.hitDelay (animation contact frame)
        //   • shake  → from this object's ResourceType (shakeDuration/Strength/axes)

        // Optional companion that takes over damage visuals + destruction (BuildingPiece
        // implements it). Held as the IHitReceiver contract, NOT as BuildingPiece: Core must
        // not name a Builder type. Null on a plain resource object (tree, rock, carcass).
        private IHitReceiver _receiver;
        private bool _destroyed;

        /// <summary>
        /// Cut down/harvested, but NOT destroyed: the object stays in the scene, disabled.
        ///
        /// A plain resource (tree, rock) is a SCENE object: there's no prefab it could be
        /// respawned from. Destroy it for real, and loading a save made BEFORE it was cut
        /// down couldn't bring it back — there'd be nothing to restore. So instead of
        /// Destroy it's disabled. Loading simply turns it back on.
        ///
        /// As a bonus this enables resource respawning (Stage 3): just call Respawn().
        /// Objects with no SaveId (spawned at runtime, absent from the save) are still
        /// destroyed for real — otherwise they'd pile up in memory forever.
        /// </summary>
        public bool Harvested { get; private set; }
        void Awake()
        {
            currentHp = maxHp;
            _receiver = GetComponent<IHitReceiver>();
        }

        // ── Damage queries ────────────────────────────────────────────────────

        /// <summary>Damage multiplier for a tool, or 0 if it can't damage this object.</summary>
        public float GetDamageMultiplier(ItemData tool)
        {
            if (tool == null) return 0f;

            // Explicit vulnerability list takes priority.
            if (vulnerabilities != null && vulnerabilities.Length > 0)
            {
                foreach (var v in vulnerabilities)
                {
                    if (v == null || v.toolType == null) continue;
                    if (tool.CanHarvest(v.toolType))
                        return Mathf.Max(0f, v.multiplier);
                }
                return 0f;
            }

            // Fallback: any tool that can harvest this resourceType deals full damage.
            if (!tool.IsHarvestTool) return 0f;
            if (resourceType == null) return 1f;          // untyped: any harvest tool
            return tool.CanHarvest(resourceType) ? 1f : 0f;
        }

        public bool CanBeDamagedBy(ItemData tool) => GetDamageMultiplier(tool) > 0f;

        // ── Damage entry points ───────────────────────────────────────────────

        /// <summary>Apply damage from a tool hit (multiplier + hit delay from the tool).</summary>
        public void TakeToolDamage(ItemData tool)
        {
            float mult = GetDamageMultiplier(tool);
            if (mult <= 0f) return;
            ApplyDamage(tool.harvestDamage * mult, tool.hitDelay);
        }

        /// <summary>Apply a raw amount of damage (no tool delay).</summary>
        public void TakeDamage(float damage)
        {
            ApplyDamage(damage, 0f);
        }

        void ApplyDamage(float damage, float delay)
        {
            if (_destroyed || damage <= 0f) return;

            // Apply after the tool's hitDelay so the hit lands on the animation's
            // contact frame, in sync with the shake. Delay 0 = immediate.
            if (delay > 0f)
                StartCoroutine(ApplyDamageDelayed(damage, delay));
            else
                DoDamage(damage);
        }

        System.Collections.IEnumerator ApplyDamageDelayed(float damage, float delay)
        {
            yield return new WaitForSeconds(delay);
            DoDamage(damage);
        }

        void DoDamage(float damage)
        {
            if (_destroyed) return;

            currentHp -= damage;

            // Hit sound comes from this object's ResourceType.
            if (resourceType != null)
                resourceType.PlayHitSound(transform.position);

            if (_receiver != null && maxHp > 0f)
            {
                // SetDamageVisual: instantaneous wear tied to current HP, doesn't touch
                // CurrentAging (so a mid-fight dip in HP alone never moves the refund).
                _receiver.SetDamageVisual(1f - Mathf.Clamp01(currentHp / maxHp));

                // SetDamageAging: HP-based aging (how beaten the piece currently is),
                // combined with the receiver's other aging sources (e.g. time) via max —
                // this DOES feed CurrentAging/refund, deliberately, as persistent wear.
                // Null-safe: with no IHitReceiver (a tree, a rock), _receiver is null and
                // this whole block is skipped.
                _receiver.SetDamageAging(currentHp, maxHp);
            }

            // Shake characteristics come from this object's ResourceType.
            if (resourceType != null && resourceType.shakeDuration > 0f && resourceType.shakeStrength > 0f)
                StartCoroutine(ShakeNow());

            if (currentHp <= 0f)
                Die(DestroyReason.Damage);
        }

        // ── Destruction ───────────────────────────────────────────────────────

        public enum DestroyReason { Damage, Collapse, Decay }

        /// <summary>Current condition 0..1 (1 = full HP). Used for refund-by-state.</summary>
        public float Condition => maxHp > 0f ? Mathf.Clamp01(currentHp / maxHp) : 0f;

        /// <summary>
        /// Destroy this object. If an <see cref="IHitReceiver"/> companion is attached
        /// (BuildingPiece), it owns the outcome — refund + support graph + cascade — and we
        /// spawn NO drops of our own. Otherwise we spawn our own `drops` (trees, rocks, carcasses).
        ///
        /// Destroy effect + sound follow the same ownership rule. The receiver plays them from
        /// ITS single destruction funnel, because a building can also be demolished by the player
        /// without ever taking damage (the hammer calls the receiver directly, never Die) — if we
        /// played them here, that path would be silent and the damage path would play twice.
        /// </summary>
        public void Die(DestroyReason reason)
        {
            if (_destroyed) return;
            _destroyed = true;

            if (_receiver != null)
            {
                _receiver.HandleDestroyed(reason);   // owns FX + refund + unregister + destroy GO
            }
            else
            {
                // Plain resource object (tree, rock, carcass): we own everything.
                if (resourceType != null)
                {
                    resourceType.SpawnDestroyEffect(transform.position);
                    resourceType.PlayDestroySound(transform.position);
                }
                SpawnDrops();

                if (string.IsNullOrEmpty(SaveId))
                {
                    // No id → the object doesn't go into the save (spawned at runtime). Destroy it.
                    Destroy(gameObject);
                }
                else
                {
                    // Has an id → it's in the save too. Disable it so loading can bring it back.
                    Harvested = true;
                    gameObject.SetActive(false);
                }
            }
        }

        // ── Restore (SaveSystem / resource respawn) ────────────────────

        /// <summary>Brings a cut-down object back into the world with the given HP (loading a save).</summary>
        public void RestoreAlive(float hp)
        {
            Harvested = false;
            _destroyed = false;
            currentHp = hp > 0f ? hp : maxHp;
            if (_receiver != null && maxHp > 0f)
                _receiver.SetDamageVisual(1f - Mathf.Clamp01(currentHp / maxHp));
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        /// <summary>Marks the object as cut down, WITHOUT drops or effects (loading a save).</summary>
        public void RestoreHarvested()
        {
            Harvested = true;
            _destroyed = true;
            currentHp = 0f;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>Full respawn: whole and enabled again. A groundwork for resource respawning.</summary>
        public void Respawn() => RestoreAlive(maxHp);

        // ── Drops (resource objects only) ─────────────────────────────────────

        void SpawnDrops()
        {
            if (drops == null) return;

            foreach (var drop in drops)
            {
                if (drop.material == null || drop.amount <= 0) continue;

                GameObject prefab = dropPrefabOverride != null
                    ? dropPrefabOverride
                    : drop.material.dropPrefab;
                if (prefab == null) continue;

                // Core harvest multiplier: scale yield (fractions carry over per item, so a
                // <1 multiplier drops a unit every few harvests — see Settings). Applied only
                // here, i.e. only for resource objects; building refunds go through BuildingPiece.
                int amount = Settings.Current.ApplyHarvestMultiplier(drop.material, drop.amount);
                if (amount <= 0) continue;

                GameEvents.RaiseResourceHarvested(drop.material, amount);

                if (dropMode == DropMode.Stacked)
                    SpawnOne(prefab, drop.material, amount);
                else
                    foreach (int qty in SplitQuantity(amount, clusterSize, maxPhysicalDrops))
                        SpawnOne(prefab, drop.material, qty);
            }
        }

        static System.Collections.Generic.IEnumerable<int> SplitQuantity(
            int total, int clusterSize, int maxItems)
        {
            clusterSize = Mathf.Max(1, clusterSize);
            maxItems = Mathf.Max(1, maxItems);

            int count = Mathf.CeilToInt((float)total / clusterSize);
            count = Mathf.Min(count, maxItems);

            int baseQty = total / count;
            int remainder = total - baseQty * count;

            for (int i = 0; i < count; i++)
                yield return baseQty + (i < remainder ? 1 : 0);
        }

        void SpawnOne(GameObject prefab, ItemData item, int quantity)
        {
            Vector2 r = Random.insideUnitCircle * dropScatter;
            Vector3 pos = transform.position + new Vector3(r.x, 0.5f, r.y);

            GameObject go = Instantiate(prefab, pos,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var wi = go.GetComponent<WorldItem>() ?? go.AddComponent<WorldItem>();
            wi.itemData = item;
            wi.quantity = quantity;
            wi.addRigidbody = true;
            wi.dropEndTime = 0f;
            wi.initialImpulse = Vector3.up * dropPopForce
                              + new Vector3(r.x, 0f, r.y) * 1.5f;
        }

        // ── Feedback ──────────────────────────────────────────────────────────

        System.Collections.IEnumerator ShakeNow()
        {
            var rt = resourceType;
            if (rt == null) yield break;

            // Rotational shake AROUND THE PIVOT instead of a uniform position offset:
            // points move proportionally to their distance from the pivot, so the
            // pivot stays ~still and the extremities swing the most (e.g. a tree top
            // swaying from its base). shakeStrength is the max angle in DEGREES, and
            // shakeX/Y/Z select the rotation axes (X/Z = tilt, Y = twist).
            Quaternion origin = transform.localRotation;
            float elapsed = 0f;

            while (elapsed < rt.shakeDuration)
            {
                float ax = rt.shakeX ? Random.Range(-rt.shakeStrength, rt.shakeStrength) : 0f;
                float ay = rt.shakeY ? Random.Range(-rt.shakeStrength, rt.shakeStrength) : 0f;
                float az = rt.shakeZ ? Random.Range(-rt.shakeStrength, rt.shakeStrength) : 0f;
                transform.localRotation = origin * Quaternion.Euler(ax, ay, az);
                elapsed += Time.deltaTime;
                yield return null;
            }
            transform.localRotation = origin;
        }
    }
}