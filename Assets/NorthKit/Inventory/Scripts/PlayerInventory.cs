using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Singleton. Manages player items: pocket slots, bag slots, weight, equip row.
    ///
    /// Setup: add this component to the Player GameObject (same object as BuildingSystem).
    ///
    /// Pocket  = quick-access slots (configurable count, default 20).
    /// Bag     = extra storage     (configurable count, default 40).
    /// Weight  = sum of all TotalWeight; adding items beyond maxWeight is refused.
    /// Equip   = configurable equip row (EquipGrid); two slots are hand slots
    ///           (RightHand/LeftHand) with tool-equip + torch-toggle behaviour,
    ///           the rest are plain tagged gear slots (Legs, Head, ...).
    /// </summary>
    public class PlayerInventory : MonoBehaviour, IInventory, IItemDropper
    {
        public static PlayerInventory Instance { get; private set; }

        // ── Inspector ─────────────────────────────────────────────────────────

        [Header("Input")]
        [Tooltip("Optional. If assigned, toggleTorch's remapped key is used; " +
                 "otherwise falls back to InputConfig's default (F).")]
        public InputConfig inputConfig;

        [Header("Drop")]
        [Tooltip("WorldItem prefab used when dropping items from inventory. Assign any prefab with a WorldItem component (or one will be added).")]
        public GameObject worldItemDropPrefab;
        [Tooltip("Drop immunity in seconds — prevents instant re-pickup of thrown items.")]
        public float dropImmunityDuration = 1.5f;

        [Header("Capacity")]
        [Tooltip("Number of pocket (quick-access) slots.")]
        public int pocketSlotCount = 20;
        [Tooltip("Number of extra bag slots.")]
        public int bagSlotCount = 40;
        [Tooltip("Maximum carry weight in kg.")]
        public float maxWeight = 50f;
        [Tooltip("Absolute ceiling: carrying is allowed up to maxWeight × cap, refused beyond that. 1.5 = up to 150%.")]
        [Min(1f)] public float overweightCap = 1.5f;
        [Tooltip("Speed multiplier at the weight ceiling (maxWeight × cap). Up to maxWeight — 1.0, " +
                 "then falls linearly to this value; at the ceiling movement is fully blocked.")]
        [Range(0f, 1f)] public float overweightMinSpeed = 0.35f;

        [Header("Equip Row")]
        [Tooltip("The torch item toggled by the F key (InputConfig.toggleTorch). " +
                 "Must have HandPlacement.EitherHand on its ItemData. Leave empty " +
                 "to disable the F hotkey (torch can still be toggled via the " +
                 "inventory's click/context-menu).")]
        public ItemData torchItem;

        [Tooltip("Configure each slot's tag and isHandSlot here. Exactly two " +
                 "slots should be marked isHandSlot with tag \"RightHand\" / " +
                 "\"LeftHand\" — those drive tool-equip and torch-toggle. Any " +
                 "other slot is a plain tagged gear slot (Legs, Head, ...). " +
                 "Add/remove array elements to resize; an empty tag disables a slot.")]
        [SerializeField] private EquipGrid equipRow = new();

        // ── Runtime state ─────────────────────────────────────────────────────

        public SlotGrid PocketSlots { get; private set; } = new();
        public SlotGrid BagSlots { get; private set; } = new();

        /// <summary>
        /// The equip row — configured directly in the Inspector (resize the
        /// array, set each slot's tag / isHandSlot). Exposed as a property so
        /// external code keeps using inv.EquipRow.* unchanged.
        /// </summary>
        public EquipGrid EquipRow => equipRow;

        /// <summary>
        /// Reference-based hand state (survival-style): the held tool / torch STAY
        /// in their Pocket/Bag slot — these fields just reference what is "in hand",
        /// so the hotbar cell keeps showing the item and highlights it. The equip-row
        /// hand slots are no longer used to store the held item (gear slots still are).
        /// </summary>
        // Right hand now references the exact SLOT that is held (not just the ItemData
        // type), so duplicate tools are distinguished: highlight and durability address
        // the held instance, not "the first slot of that type".
        InventorySlot _equippedRight;
        ItemData _equippedLeft;

        /// <summary>The exact slot currently held in the right hand (null if none / emptied).</summary>
        public InventorySlot EquippedSlot =>
            (_equippedRight != null && !_equippedRight.IsEmpty) ? _equippedRight : null;

        /// <summary>The tool currently held in the right hand (lives in Pocket/Bag).</summary>
        public ItemData EquippedItem =>
            (_equippedRight != null && !_equippedRight.IsEmpty) ? _equippedRight.item : null;

        /// <summary>The torch currently held in the left hand (lives in Pocket/Bag).</summary>
        public ItemData EquippedTorch => _equippedLeft;

        // ── IInventory contract: off hand ─────────────────────────────────────
        // The left hand is already implemented (EquippedTorch / ToggleTorch). These two
        // members are just its projection onto IInventory, so cross-module code (the save)
        // doesn't have to cast to PlayerInventory. A buyer's inventory with no off hand
        // returns null and makes SetOffHand a no-op — nothing breaks.

        /// <summary>IInventory: the item in the off hand (for us — the torch in the left hand).</summary>
        public ItemData OffHandItem => _equippedLeft;

        /// <summary>
        /// IInventory: put an item into the off hand (when loading a save).
        /// Reuses the existing torch logic; null — unequip.
        /// </summary>
        public void SetOffHand(ItemData item)
        {
            if (item == null)
            {
                // Unequip the torch, if any. ToggleTorch on the current torch removes it.
                if (_equippedLeft != null) ToggleTorch(_equippedLeft);
                return;
            }
            // ToggleTorch itself puts the torch in the left hand (the item is already in
            // the bag by the time of loading). If it's already this same item — leave it alone.
            if (_equippedLeft != item) ToggleTorch(item);
        }

        /// <summary>True when a hammer-type item is equipped — enables build mode.</summary>
        public bool IsHammerEquipped => EquippedItem != null && EquippedItem.isHammer;

        /// <summary>Current total carry weight across all slots (Pocket + Bag + Equip row).</summary>
        public float CurrentWeight => PocketSlots.TotalWeight() + BagSlots.TotalWeight() + EquipRow.TotalWeight();

        /// <summary>Weight relative to maxWeight: 1.0 = exactly the limit, &gt;1 = overweight. For UI/stamina.</summary>
        public float WeightRatio => maxWeight > 0.001f ? CurrentWeight / maxWeight : 0f;

        /// <summary>Overweight (weight above maxWeight).</summary>
        public bool IsOverweight => WeightRatio > 1f;

        /// <summary>Fired whenever inventory contents or equipped item change.</summary>
        public event Action OnInventoryChanged;

        // ── Unity lifecycle ───────────────────────────────────────────────────

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Two PlayerInventories in one scene. The duplicate used to vanish silently, which
                // is baffling from the outside — say why before destroying it.
                Debug.LogWarning("[PlayerInventory] A PlayerInventory already exists — there are " +
                                 "two in the scene. Destroying this duplicate component.", this);
                Destroy(this);
                return;
            }
            Instance = this;
            InventoryProvider.Register(this);
            ItemDropperProvider.Register(this);   // optional world-drop capability (see IItemDropper)
            InitSlots();
        }

        void OnDestroy()
        {
            InventoryProvider.Unregister(this);
            ItemDropperProvider.Unregister(this);
            if (Instance == this) { Instance = null; LoadGate.Reset(); }
        }

        void Update()
        {
            UpdateLoadGate();

            if (torchItem != null && KeyDown(KeyCode.F, inputConfig?.toggleTorch))
                ToggleTorch(torchItem);
        }

        // Feeds the weight facts into the Core gate LoadGate: speed drops from maxWeight to
        // the ceiling, at the ceiling movement is blocked. Movement controllers read this
        // gate (inversion, like with SprintGate) — so weight knows NOTHING about sprint/stamina, and it works in every scene.
        void UpdateLoadGate()
        {
            float cap = Mathf.Max(1f, overweightCap);
            float ratio = WeightRatio;
            if (ratio >= cap)
            {
                LoadGate.MovementBlocked = true;
                LoadGate.MoveSpeedMultiplier = 0f;
            }
            else
            {
                LoadGate.MovementBlocked = false;
                float t = Mathf.InverseLerp(1f, cap, ratio);   // 0 at weight ≤ maxWeight, 1 at the ceiling
                LoadGate.MoveSpeedMultiplier = Mathf.Lerp(1f, overweightMinSpeed, t);
            }
        }

        bool KeyDown(KeyCode defaultKey, KeyCode? remapped = null)
        {
            KeyCode key = remapped ?? defaultKey;
            if (inputConfig != null) return inputConfig.GetKeyDown(key);

            // No InputConfig assigned — this project uses the new Input System
            // package, where the legacy Input.GetKeyDown call throws. Without
            // InputConfig we can't safely read keys at all, so just disable
            // the hotkey rather than crash; warn once so it's easy to notice.
            if (!_warnedMissingInputConfig)
            {
                Debug.LogWarning("[Inventory] PlayerInventory.inputConfig is not assigned — " +
                                  "the torch hotkey is disabled. Assign an InputConfig asset to enable it.");
                _warnedMissingInputConfig = true;
            }
            return false;
        }
        private bool _warnedMissingInputConfig;

        void InitSlots()
        {
            PocketSlots.Resize(pocketSlotCount);
            BagSlots.Resize(bagSlotCount);
            // EquipRow is NOT resized here — its slots (tag, isHandSlot) are
            // configured directly in the Inspector and must survive untouched.
        }

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>
        /// Like <see cref="TryAdd"/>, but places ONLY into the bag (BagSlots), bypassing the
        /// pocket. Needed where items should go into main storage instead of taking up quick
        /// slots — e.g. the "Take All" button from a chest. Same weight check and the same
        /// ItemAdded event. Returns true only if EVERYTHING fit into the bag.
        /// </summary>
        public bool TryAddToBag(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return false;

            float addedWeight = item.weightPerUnit * amount;
            if (CurrentWeight + addedWeight > maxWeight * Mathf.Max(1f, overweightCap) + 0.001f)
                return false;

            int remaining = BagSlots.TryAdd(item, amount);   // bag only, pocket untouched

            int added = amount - remaining;
            if (added > 0)
            {
                OnInventoryChanged?.Invoke();
                GameEvents.RaiseItemAdded(item, added, CountOf(item));
            }
            return remaining == 0;
        }

        /// <summary>
        /// Try to add [amount] of [item]. Returns true only if ALL units were stored.
        /// Refuses if it would exceed maxWeight or if there are no free slots.
        /// </summary>
        public bool TryAdd(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return false;

            float addedWeight = item.weightPerUnit * amount;
            if (CurrentWeight + addedWeight > maxWeight * Mathf.Max(1f, overweightCap) + 0.001f)
            {
                return false;   // past the absolute ceiling (maxWeight × cap) — cannot pick up
            }

            int remaining = PocketSlots.TryAdd(item, amount);
            if (remaining > 0) remaining = BagSlots.TryAdd(item, remaining);

            int added = amount - remaining;
            if (added > 0)
            {
                OnInventoryChanged?.Invoke();

                // The item ACTUALLY landed in the bag. This is exactly what Survival waits
                // for: ate/gathered — not "dropped on the ground" (that's ResourceHarvested,
                // and it's about something else). The third argument is the resulting count:
                // a subscriber usually has no reference to the inventory and can't call CountOf itself.
                GameEvents.RaiseItemAdded(item, added, CountOf(item));
            }
            return remaining == 0;
        }

        /// <summary>
        /// Like <see cref="TryAddToBag"/>, but preserves per-instance durability — used by
        /// callers moving an already-worn tool into the bag (e.g. chest → inventory) instead
        /// of adding a fresh one. Same weight check and event as TryAddToBag.
        /// </summary>
        public bool TryAddToBagPreservingDurability(ItemData item, int amount, float durability)
        {
            if (item == null || amount <= 0) return false;

            float addedWeight = item.weightPerUnit * amount;
            if (CurrentWeight + addedWeight > maxWeight * Mathf.Max(1f, overweightCap) + 0.001f)
                return false;

            int remaining = BagSlots.TryAddPreservingDurability(item, amount, durability);

            int added = amount - remaining;
            if (added > 0)
            {
                OnInventoryChanged?.Invoke();
                GameEvents.RaiseItemAdded(item, added, CountOf(item));
            }
            return remaining == 0;
        }

        /// <summary>
        /// Like <see cref="TryAdd"/>, but preserves per-instance durability — used by callers
        /// moving an already-worn tool (e.g. chest → inventory "Move") instead of adding a
        /// fresh one. Same weight check and event as TryAdd.
        /// </summary>
        public bool TryAddPreservingDurability(ItemData item, int amount, float durability)
        {
            if (item == null || amount <= 0) return false;

            float addedWeight = item.weightPerUnit * amount;
            if (CurrentWeight + addedWeight > maxWeight * Mathf.Max(1f, overweightCap) + 0.001f)
            {
                return false;   // past the absolute ceiling (maxWeight × cap) — cannot pick up
            }

            int remaining = PocketSlots.TryAddPreservingDurability(item, amount, durability);
            if (remaining > 0) remaining = BagSlots.TryAddPreservingDurability(item, remaining, durability);

            int added = amount - remaining;
            if (added > 0)
            {
                OnInventoryChanged?.Invoke();
                GameEvents.RaiseItemAdded(item, added, CountOf(item));
            }
            return remaining == 0;
        }

        /// <summary>
        /// Try to remove [amount] of [item]. Returns false if not enough available.
        /// </summary>
        public bool TryRemove(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return false;
            if (CountOf(item) < amount) return false;

            int remaining = PocketSlots.TryRemove(item, amount);
            if (remaining > 0) remaining = BagSlots.TryRemove(item, remaining);
            if (remaining > 0) RemoveFromEquipRow(item, remaining);

            // Reference model: if the dropped/used item was the held tool/torch and
            // none remain, stop referencing it as equipped.
            if (_equippedRight != null && _equippedRight.IsEmpty) _equippedRight = null;
            if (_equippedLeft != null && CountOf(_equippedLeft) <= 0) _equippedLeft = null;

            OnInventoryChanged?.Invoke();

            // The item left the bag: ate bread, burned firewood, paid a build cost.
            GameEvents.RaiseItemRemoved(item, amount, CountOf(item));
            return true;
        }

        /// <summary>Removes [amount] of [item] from any equip-row slot that holds it.</summary>
        void RemoveFromEquipRow(ItemData item, int amount)
        {
            foreach (var s in EquipRow.Slots)
            {
                if (amount <= 0) break;
                if (s.item != item) continue;
                int take = Mathf.Min(s.quantity, amount);
                s.quantity -= take;
                amount -= take;
                if (s.quantity <= 0) s.Clear();
            }
        }

        /// <summary>Total count of [item] across Pocket, Bag, and the equip row.</summary>
        public int CountOf(ItemData item) =>
            PocketSlots.CountOf(item) + BagSlots.CountOf(item) + EquipRow.CountOf(item);

        /// <summary>
        /// First carried item matching [predicate] (Pocket → Bag → equip row), or null.
        /// Used for auto-equip (e.g. BuildingSystem picking up any item with isHammer on B).
        /// </summary>
        public ItemData FindEquippable(System.Func<ItemData, bool> predicate)
        {
            if (predicate == null) return null;
            ItemData found = FindInGrid(PocketSlots, predicate) ?? FindInGrid(BagSlots, predicate);
            if (found != null) return found;
            foreach (var s in EquipRow.Slots)
                if (s != null && !s.IsEmpty && predicate(s.item)) return s.item;
            return null;
        }

        static ItemData FindInGrid(SlotGrid grid, System.Func<ItemData, bool> predicate)
        {
            var slots = grid.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s != null && !s.IsEmpty && predicate(s.item)) return s.item;
            }
            return null;
        }

        /// <summary>Returns true if every cost entry can be fully paid.</summary>
        public bool CanAfford(BuildingCost[] costs)
        {
            if (costs == null || costs.Length == 0) return true;
            foreach (var c in costs)
            {
                if (c?.material == null) continue;
                if (CountOf(c.material) < c.amount) return false;
            }
            return true;
        }

        /// <summary>
        /// Deducts all costs from inventory. Call only after CanAfford() returns true.
        /// </summary>
        public void Consume(BuildingCost[] costs)
        {
            if (costs == null) return;
            foreach (var c in costs)
            {
                if (c?.material == null) continue;
                TryRemove(c.material, c.amount);
            }
        }

        /// <summary>
        /// Equip a right-hand tool. Reference model: the tool STAYS in its
        /// Pocket/Bag slot — we only remember it as "held". Equipping the same
        /// item again, or passing null, un-equips. Does nothing if [item] isn't
        /// HandPlacement.RightHandOnly or isn't actually owned.
        /// </summary>
        public void Equip(ItemData item)
        {
            // Type-based entry point (save restore, external callers): resolve the
            // ItemData to a concrete slot, then hand off to the slot-precise path.
            if (item == null || item == EquippedItem)
            {
                _equippedRight = null;
                OnInventoryChanged?.Invoke();
                return;
            }

            if (item.handPlacement != HandPlacement.RightHandOnly)
            {
                Debug.LogWarning($"[Inventory] {item.itemName} isn't HandPlacement.RightHandOnly — cannot equip into the right hand.");
                return;
            }

            var slot = FirstSlotHolding(item);
            if (slot == null)
            {
                return;
            }

            EquipSlot(slot);
        }

        /// <summary>
        /// Slot-precise equip: hold THIS exact slot (the hotbar knows which cell the
        /// player pressed). Re-pressing the held slot un-equips. This is what keeps
        /// highlight and durability tied to the held instance, not the first of its type.
        /// </summary>
        public void EquipSlot(InventorySlot slot)
        {
            if (slot == null || slot.IsEmpty || slot == _equippedRight)
            {
                _equippedRight = null;              // re-press / empty → un-equip
                OnInventoryChanged?.Invoke();
                return;
            }

            if (slot.item.handPlacement != HandPlacement.RightHandOnly)
            {
                Debug.LogWarning($"[Inventory] {slot.item.itemName} isn't HandPlacement.RightHandOnly — cannot equip into the right hand.");
                return;
            }

            _equippedRight = slot;                  // stays in Pocket/Bag; just referenced
            OnInventoryChanged?.Invoke();
        }

        // ── Durability (per-instance tool wear) ─────────────────────────────
        //
        // Equipping references a SPECIFIC slot (_equippedRight = InventorySlot). Durability
        // is deducted exactly from the instance that's in hand — duplicate copies of the
        // same tool wear independently.
        public bool TrySpendEquippedDurability(float amount)
        {
            var slot = EquippedSlot;
            if (slot == null) return true;

            ItemData item = slot.item;
            if (item == null || !item.HasDurability) return true;   // an ordinary tool

            if (slot.currentDurability < 0f) slot.currentDurability = item.maxDurability;   // lazy init
            if (slot.currentDurability <= 0f) return false;                                 // broken — cannot use

            slot.currentDurability = Mathf.Max(0f, slot.currentDurability - Mathf.Max(0f, amount));
            if (slot.currentDurability <= 0f)
            {
                // Broke. Non-repairable (e.g. hand-crafted) — destroyed and disappears;
                // repairable stays in the slot at 0 to be fixed at the workbench.
                bool repairable = item.repairable;
                _equippedRight = null;
                if (!repairable) slot.Clear();
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>Whether the equipped tool can be repaired: present, has durability, repairable, and damaged.</summary>
        public bool CanRepairEquipped()
        {
            var slot = EquippedSlot;
            if (slot == null || slot.item == null) return false;
            ItemData item = slot.item;
            if (!item.HasDurability || !item.repairable) return false;
            float cur = slot.currentDurability < 0f ? item.maxDurability : slot.currentDurability;
            return cur < item.maxDurability;   // damaged
        }

        /// <summary>Fully restores the equipped tool's durability. True if it actually restored anything.</summary>
        public bool RepairEquipped()
        {
            if (!CanRepairEquipped()) return false;
            var slot = EquippedSlot;
            slot.currentDurability = slot.item.maxDurability;
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Whether there's AT LEAST ONE damaged repairable tool in the pocket/bag — regardless
        /// of what's in hand. Backs the "Repair All" button.
        /// </summary>
        public bool CanRepairAny() => HasRepairable(PocketSlots) || HasRepairable(BagSlots);

        /// <summary>
        /// Repairs EVERY damaged repairable tool (pocket + bag) to full durability, by
        /// specific slot/instance. Independent of what's equipped, so it also repairs broken
        /// ones (0 durability) that got unequipped when they broke, and both copies of the
        /// same tool at once. True if anything was actually restored.
        /// </summary>
        public bool RepairAll()
        {
            bool any = RepairGrid(PocketSlots);
            any |= RepairGrid(BagSlots);
            if (any) OnInventoryChanged?.Invoke();
            return any;
        }

        static bool HasRepairable(SlotGrid grid)
        {
            if (grid == null) return false;
            foreach (var s in grid.Slots)
            {
                if (s == null || s.IsEmpty) continue;
                ItemData item = s.item;
                if (item == null || !item.HasDurability || !item.repairable) continue;
                float cur = s.currentDurability < 0f ? item.maxDurability : s.currentDurability;
                if (cur < item.maxDurability) return true;
            }
            return false;
        }

        static bool RepairGrid(SlotGrid grid)
        {
            if (grid == null) return false;
            bool any = false;
            foreach (var s in grid.Slots)
            {
                if (s == null || s.IsEmpty) continue;
                ItemData item = s.item;
                if (item == null || !item.HasDurability || !item.repairable) continue;
                float cur = s.currentDurability < 0f ? item.maxDurability : s.currentDurability;
                if (cur >= item.maxDurability) continue;   // not damaged
                s.currentDurability = item.maxDurability;
                any = true;
            }
            return any;
        }

        /// <summary>First slot (pocket → bag) holding this item; null if none.</summary>
        InventorySlot FirstSlotHolding(ItemData item)
        {
            foreach (var s in PocketSlots.Slots) if (!s.IsEmpty && s.item == item) return s;
            foreach (var s in BagSlots.Slots) if (!s.IsEmpty && s.item == item) return s;
            return null;
        }

        void UnequipRightHand()
        {
            _equippedRight = null;   // item never left Pocket/Bag — nothing to return
        }

        /// <summary>
        /// Toggle the torch (left hand). Reference model: the torch STAYS in its
        /// Pocket/Bag slot — toggling just remembers/forgets it as held. Does
        /// nothing if [torch] isn't HandPlacement.EitherHand or isn't owned.
        /// </summary>
        public void ToggleTorch(ItemData torch)
        {
            if (torch == null) return;

            if (torch == _equippedLeft)
            {
                _equippedLeft = null;
                OnInventoryChanged?.Invoke();
                return;
            }

            if (torch.handPlacement != HandPlacement.EitherHand)
            {
                Debug.LogWarning($"[Inventory] {torch.itemName} isn't HandPlacement.EitherHand — can't use in the left hand.");
                return;
            }

            if (CountOf(torch) <= 0)
            {
                return;
            }

            _equippedLeft = torch;   // stays in Pocket/Bag; just referenced
            OnInventoryChanged?.Invoke();
        }

        /// <summary>
        /// Spawns a WorldItem at the player's feet with the given item and quantity.
        /// The dropped item has drop immunity so it won't be instantly re-picked up.
        /// Calls TryRemove internally — call CanAfford / CountOf before if needed.
        /// </summary>
        /// <param name="prefab">WorldItem prefab to spawn (assign in PlayerInventory inspector).</param>
        /// <param name="item">ItemData to drop.</param>
        /// <param name="amount">How many to drop.</param>
        /// <param name="dropImmunity">Seconds before PickupManager can grab it again.</param>
        // ── IItemDropper ──────────────────────────────────────────────────────

        /// <summary>
        /// IItemDropper: spill items into the world that are NOT in the inventory — e.g. a craft
        /// refund that didn't fit back into a full bag.
        ///
        /// Deliberately does NOT go through <see cref="DropItem"/>: that one requires the item to
        /// already be carried (it checks CountOf and calls TryRemove first), which is exactly wrong
        /// here — the overflow never made it into the bag, so DropItem would refuse and the items
        /// would be lost. We go straight to the raw spawner instead.
        ///
        /// Uses this inventory's own worldItemDropPrefab and dropImmunityDuration, so the buyer
        /// configures the drop once, in the Inspector, with no code.
        /// </summary>
        public void Drop(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return;
            SpawnDroppedItem(worldItemDropPrefab, item, amount, dropImmunityDuration);
        }

        /// <summary>
        /// Spawn a WorldItem at the player's feet using an optional prefab.
        /// If prefab is null, creates a minimal GO with a SphereCollider.
        /// The item is removed from inventory before spawning.
        /// </summary>
        public bool DropItem(GameObject prefab, ItemData item, int amount,
                             float dropImmunity = 1.5f)
        {
            if (item == null || amount <= 0) return false;
            if (CountOf(item) < amount)
            {
                return false;
            }

            TryRemove(item, amount);
            SpawnDroppedItem(prefab, item, amount, dropImmunity);
            return true;
        }

        /// <summary>
        /// Drops the contents of a SPECIFIC equip-row slot (clearing exactly
        /// that slot, not the first match found by value) — used when an item
        /// is dragged out of the equip row. Avoids TryRemove's by-value search,
        /// which could otherwise remove a different stack of the same item
        /// sitting in Pocket/Bag and leave the equipped one untouched.
        /// </summary>
        public bool DropFromEquipSlot(EquipSlot slot, GameObject fallbackPrefab, float dropImmunity = 1.5f)
        {
            if (slot == null || slot.IsEmpty) return false;
            var item = slot.item;
            int amount = slot.quantity;
            slot.Clear();
            SpawnDroppedItem(fallbackPrefab, item, amount, dropImmunity);
            OnInventoryChanged?.Invoke();
            return true;
        }

        void SpawnDroppedItem(GameObject prefab, ItemData item, int amount, float dropImmunity)
        {
            // Per-item prefab takes priority over global fallback
            GameObject resolvedPrefab = item.dropPrefab != null ? item.dropPrefab : prefab;

            // Spawn slightly in front and above the player
            Vector3 pos = transform.position
                        + Vector3.up * 0.6f
                        + transform.forward * 0.5f;

            GameObject go;

            if (resolvedPrefab != null)
            {
                // Keep upright rotation (Y only) so items don't start sideways
                go = Instantiate(resolvedPrefab, pos, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            }
            else
            {
                // No prefab assigned — warn once and create minimal pickup GO.
                // Assign 'World Item Drop Prefab' in PlayerInventory inspector
                // to see a proper mesh when dropping items.
                Debug.LogWarning("[Inventory] worldItemDropPrefab is not assigned. " +
                                 "Dropping as invisible collider. Assign a prefab in PlayerInventory.");
                go = new GameObject($"Drop_{item.itemName}");
                go.transform.position = pos;
                var col = go.AddComponent<SphereCollider>();
                col.radius = 0.25f;
            }

            var wi = go.GetComponent<WorldItem>() ?? go.AddComponent<WorldItem>();
            wi.itemData = item;
            wi.quantity = amount;
            wi.dropEndTime = UnityEngine.Time.time + Mathf.Max(dropImmunity, 0.1f);
            wi.addRigidbody = true;
            // Force is applied in WorldItem.Start() once Rigidbody is ready
            wi.initialImpulse = transform.forward * 1.5f + Vector3.up * 2.5f;
        }

        /// <summary>
        /// Fires OnInventoryChanged. Use this from outside the class instead of
        /// invoking the event directly (events can only be invoked by their owner).
        /// </summary>
        public void NotifyChanged() => OnInventoryChanged?.Invoke();

        // Save snapshot (ISlotSnapshot). Captures Pocket + Bag + equip row as a flat
        // list keyed by section (and equip tag) so the layout round-trips. The save
        // layer maps each ItemData to/from a stable id on its side.

        public IReadOnlyList<InventorySlotSnapshot> GetSnapshot()
        {
            var list = new List<InventorySlotSnapshot>();
            CaptureGrid(PocketSlots, "Pocket", list);
            CaptureGrid(BagSlots, "Bag", list);
            var eq = EquipRow.Slots;
            for (int i = 0; i < eq.Count; i++)
            {
                var s = eq[i];
                if (s == null || s.IsEmpty) continue;
                list.Add(new InventorySlotSnapshot(s.item, s.quantity, i, "Equip", s.tag ?? "", s.currentDurability));
            }
            return list;
        }

        static void CaptureGrid(SlotGrid grid, string section, List<InventorySlotSnapshot> into)
        {
            var slots = grid.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s == null || s.IsEmpty) continue;
                into.Add(new InventorySlotSnapshot(s.item, s.quantity, i, section, "", s.currentDurability));
            }
        }

        public void LoadSnapshot(IReadOnlyList<InventorySlotSnapshot> slots)
        {
            PocketSlots.Clear();
            BagSlots.Clear();
            EquipRow.Clear();
            if (slots != null)
            {
                foreach (var snap in slots)
                {
                    if (snap.item == null || snap.quantity <= 0) continue;
                    switch (snap.section)
                    {
                        case "Pocket": PlaceInGrid(PocketSlots, snap); break;
                        case "Bag": PlaceInGrid(BagSlots, snap); break;
                        case "Equip": PlaceInEquip(snap); break;
                        default:
                            int rem = PocketSlots.TryAdd(snap.item, snap.quantity);
                            if (rem > 0) BagSlots.TryAdd(snap.item, rem);
                            break;
                    }
                }
            }
            OnInventoryChanged?.Invoke();
        }

        static void PlaceInGrid(SlotGrid grid, InventorySlotSnapshot snap)
        {
            var slots = grid.Slots;
            if (snap.index >= 0 && snap.index < slots.Count)
            {
                slots[snap.index].item = snap.item;
                slots[snap.index].quantity = snap.quantity;
                slots[snap.index].currentDurability = snap.durability;
            }
            else
            {
                grid.TryAdd(snap.item, snap.quantity);
            }
        }

        void PlaceInEquip(InventorySlotSnapshot snap)
        {
            foreach (var s in EquipRow.Slots)
            {
                if (s != null && s.tag != null && s.tag.Trim() == (snap.tag ?? "").Trim())
                {
                    s.item = snap.item;
                    s.quantity = snap.quantity;
                    return;
                }
            }
            var eq = EquipRow.Slots;
            if (snap.index >= 0 && snap.index < eq.Count)
            {
                eq[snap.index].item = snap.item;
                eq[snap.index].quantity = snap.quantity;
            }
        }


        // ── Private helpers ───────────────────────────────────────────────────
        // (Stack/fill/take logic now lives in SlotGrid — see PocketSlots/BagSlots.)
    }
}