using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Broad item category, used for inventory filter tabs and buyer-side logic.
    ///
    /// <b>Consumable</b> covers food — anything eaten. <b>Potion</b> is split off from it
    /// because the two are different mechanics, not different flavours: potions run on their
    /// own slots and cooldowns, and a player hunting for a healing potion should not have to
    /// read past forty dishes to find it.
    ///
    /// Both are generic enough for Core: what a consumable actually DOES lives in Survival and
    /// is linked from that side. New values are appended at the END so existing assets keep
    /// their serialized values.
    /// </summary>
    public enum ItemType { Resource, Tool, Misc, Consumable, Potion, Book }

    /// <summary>
    /// Where this item is allowed to go when equipped into a hand slot.
    /// NotHandheld    — can't be equipped into a hand slot at all (e.g. raw materials).
    /// RightHandOnly  — tools (axe, pickaxe, hammer): only the right-hand slot.
    /// EitherHand     — flexible items (torch): right hand by default, left hand
    ///                  if right is occupied by a tool.
    /// </summary>
    public enum HandPlacement { NotHandheld, RightHandOnly, EitherHand }

    [CreateAssetMenu(fileName = "NewItem", menuName = "NorthKit/Core/Data/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable unique id used by saves and the item registry to reference this " +
                 "item. Auto-filled from the item name until you edit it by hand — after " +
                 "that it stops following the name. Keep it stable once items exist in " +
                 "saves — changing it breaks them.")]
        public string id;
        public string itemName = "Item";

        // ── Auto-id bookkeeping (editor-only concern; harmless if serialized in a build) ──
        [SerializeField, HideInInspector] bool idIsAuto = true;
        [SerializeField, HideInInspector] bool idMigrated;
        [SerializeField, HideInInspector] string autoIdShadow;

        /// <summary>True while id still tracks itemName automatically.</summary>
        public bool IdIsAuto => idIsAuto;
        [Tooltip("Per-language name overrides. Empty for a language → falls back to itemName above.")]
        public LocalizedText nameTranslations;
        [TextArea(1, 3)]
        public string description;
        [Tooltip("Per-language description overrides. Empty → falls back to description above.")]
        public LocalizedText descriptionTranslations;
        public Sprite icon;

        /// <summary>Localized name for the current language, falling back to <see cref="itemName"/>.</summary>
        public string DisplayName =>
            nameTranslations != null ? nameTranslations.Get(itemName) : itemName;

        /// <summary>Localized description for the current language, falling back to <see cref="description"/>.</summary>
        public string DisplayDescription =>
            descriptionTranslations != null ? descriptionTranslations.Get(description) : description;

        [Header("Properties")]
        public ItemType type = ItemType.Resource;
        [Min(0.01f)]
        public float weightPerUnit = 0.5f;
        [Min(1)]
        public int maxStackSize = 64;

        [Header("Equip")]
        [Tooltip("Where this item may be equipped into a hand slot. Tools should be " +
                 "RightHandOnly; flexible items like a torch should be EitherHand. " +
                 "Items that are never held (resources, materials) stay NotHandheld.")]
        public HandPlacement handPlacement = HandPlacement.NotHandheld;
        [Tooltip("Free-text tag this item can also go into for non-hand equip slots " +
                 "(e.g. \"Legs\", \"Head\"). Leave empty if this item is not wearable " +
                 "gear. Hand placement above is independent of this tag.")]
        public string equipSlotTag;

        [Header("Drop")]
        public GameObject dropPrefab;

        [Header("Tool")]
        [Tooltip("Enables build mode when this item is equipped.")]
        public bool isHammer = false;
        [Tooltip("3D prefab shown in the hand when this item is equipped.")]
        public GameObject handPrefab;

        [Header("Combat / Animation")]
        [Tooltip("The Animator trigger name played when THIS item hits something. " +
                 "Empty → the shared \"AttackTool\" trigger (backward compatible: existing " +
                 "items are unaffected). Set something like \"AttackPickaxe\" to give the " +
                 "pickaxe its own swing. The name must match a trigger parameter on the " +
                 "animator controller; if the trigger doesn't exist, Unity just plays nothing (no crash).")]
        public string attackTrigger;

        [Header("Harvesting (Tools)")]
        [Tooltip("Resource types this tool can harvest. Empty = not a harvesting tool. " +
                 "An axe might list [Wood]; a pickaxe [Stone]; a multi-tool [Wood, Stone].")]
        public ResourceType[] canHarvest;
        [Tooltip("Damage dealt per hit to a matching Hittable.")]
        [Min(0f)]
        public float harvestDamage = 25f;
        [Tooltip("Reach of the harvest raycast, in meters.")]
        [Min(0f)]
        public float harvestRange = 2.5f;
        [Tooltip("Delay (seconds) before a hit lands — tune to the contact frame of " +
                 "THIS tool's attack animation. The struck object reacts (damage + " +
                 "shake) after this delay, so it matches the swing. 0 = immediate.")]
        [Min(0f)]
        public float hitDelay = 0f;

        [Header("Durability (tools)")]
        [Tooltip("Max tool durability. 0 = indestructible (no durability — same as all " +
                 "existing items, no behavior change). >0 enables wear: it drops on " +
                 "hit/craft, and breaks at zero. Keep durable tools NON-stackable (Max Stack Size = 1), " +
                 "otherwise the per-instance durability is lost.")]
        [Min(0f)]
        public float maxDurability = 0f;

        [Tooltip("How much durability is spent per effective use (a hit on a matching " +
                 "object; later — building/crafting). Applies when maxDurability > 0.")]
        [Min(0f)]
        public float durabilityPerUse = 1f;

        [Tooltip("Whether it can be repaired at a workbench. Turn off for \"disposable\" " +
                 "tools (e.g. ones made by hand-crafting): when broken they're destroyed " +
                 "and disappear instead of being repaired. Applies when maxDurability > 0.")]
        public bool repairable = true;

        /// <summary>True if this item has per-instance durability (wear).</summary>
        public bool HasDurability => maxDurability > 0f;

        /// <summary>True if this item can harvest at least one resource type.</summary>
        public bool IsHarvestTool => canHarvest != null && canHarvest.Length > 0;

        /// <summary>Returns true if this tool can harvest the given resource type.</summary>
        public bool CanHarvest(ResourceType resource)
        {
            if (resource == null || canHarvest == null) return false;
            for (int i = 0; i < canHarvest.Length; i++)
                if (canHarvest[i] == resource) return true;
            return false;
        }

        void OnValidate()
        {
            SyncAutoId();
            attackTrigger = (attackTrigger ?? "").Trim();
        }

        /// <summary>
        /// Keeps <see cref="id"/> in step with <see cref="itemName"/> while it is still
        /// auto-managed, and flips to manual the moment <see cref="id"/> itself is edited by
        /// hand. Runs from <see cref="OnValidate"/> (inspector edits) and must also be called
        /// explicitly after any code path that sets itemName directly — a plain field
        /// assignment (as table cells and the prefab generator do) does not trigger
        /// OnValidate on its own.
        ///
        /// The first call on an asset that predates this field migrates it once: an asset that
        /// already has a non-empty id keeps it untouched forever (idIsAuto = false) instead of
        /// being silently rewritten from whatever its asset name happens to be.
        /// </summary>
        public void SyncAutoId()
        {
            if (!idMigrated)
            {
                idMigrated = true;
                if (!string.IsNullOrWhiteSpace(id)) idIsAuto = false;
            }

            if (!idIsAuto) return;

            // autoIdShadow is what WE last wrote; if id no longer matches it, someone typed
            // directly into the id field since — that's a manual override, not a rename.
            if (autoIdShadow != null && id != autoIdShadow)
            {
                idIsAuto = false;
                return;
            }

            string computed = UniqueId(MakeId(itemName));
            if (computed != id) id = computed;
            autoIdShadow = id;
        }

        /// <summary>Call after the id field itself is edited directly (e.g. a table cell), so
        /// auto-sync stops instead of overwriting the hand-typed value on the next pass.</summary>
        public void MarkIdManual() => idIsAuto = false;

        /// <summary>Turns a name into a stable lower-case id (letters/digits/underscore).</summary>
        static string MakeId(string source)
        {
            if (string.IsNullOrEmpty(source)) return string.Empty;
            var sb = new System.Text.StringBuilder(source.Length);
            foreach (char c in source.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c == ' ' || c == '-' || c == '_') sb.Append('_');
            }
            return sb.ToString();
        }

        /// <summary>
        /// [baseId], or [baseId]_1, _2, … — whichever is not already used by another ItemData
        /// asset in the project.
        /// </summary>
        string UniqueId(string baseId)
        {
            if (string.IsNullOrEmpty(baseId)) return baseId;
            string candidate = baseId;
            int n = 1;
            while (IsTakenByAnother(candidate)) candidate = $"{baseId}_{n++}";
            return candidate;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Scans every ItemData ASSET ON DISK, not just the ones Unity happens to have loaded —
        /// Resources.FindObjectsOfTypeAll would miss an item nobody has opened yet this session,
        /// letting a duplicate id slip through on a large project. Safe to call
        /// UnityEditor.AssetDatabase directly here: this whole method compiles out of player
        /// builds, and OnValidate (the only caller path) never runs outside the editor anyway.
        /// </summary>
        bool IsTakenByAnother(string candidate)
        {
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:ItemData"))
            {
                var other = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemData>(
                    UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (other == null || other == this) continue;
                if (other.id == candidate) return true;
            }
            return false;
        }
#else
        bool IsTakenByAnother(string candidate) => false;
#endif
    }
}