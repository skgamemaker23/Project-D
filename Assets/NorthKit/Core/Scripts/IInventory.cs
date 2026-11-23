namespace BuilderSystem
{
    /// <summary>
    /// The minimal player-inventory contract that Builder systems depend on,
    /// so the paid Builder can run against PlayerInventory OR a buyer's own
    /// inventory. Derived from the ACTUAL cross-system calls, not an idealized
    /// list:
    ///
    ///   • TryAdd        — WorldItem pickup, refund drops back into the bag.
    ///   • TryRemove     — BuildingSystem pays build costs (loops per material).
    ///   • CountOf       — BuildingSystem affordability check (loops per material).
    ///   • EquippedItem  — HarvestSystem reads the held tool; BuildingSystem
    ///                     checks EquippedItem?.isHammer to gate build mode.
    ///
    /// Deliberately NOT here:
    ///   • CanAfford/Consume(BuildingCost[]) — would drag the Builder type
    ///     BuildingCost into the inventory contract (wrong direction). The
    ///     cost loop lives in BuildingSystem and calls CountOf + TryRemove.
    ///   • IsHammerEquipped — "hammer" is a Builder concept; callers compute
    ///     EquippedItem?.isHammer themselves (isHammer is a field on the shared
    ///     ItemData).
    ///   • Auto-pickup config — PickupManager is an Inventory-side system and
    ///     talks to PlayerInventory directly; it never goes through this contract.
    ///
    /// Inherits <see cref="ISlotSnapshot"/> so the upcoming save block persists
    /// the player through the same contract (no rework needed later).
    /// </summary>
    public interface IInventory : ISlotSnapshot
    {
        /// <summary>Add [amount] of [item]. True only if ALL units were stored.</summary>
        bool TryAdd(ItemData item, int amount);

        /// <summary>Remove [amount] of [item]. False if not enough available.</summary>
        bool TryRemove(ItemData item, int amount);

        /// <summary>Total count of [item] across all the player's slots.</summary>
        int CountOf(ItemData item);

        /// <summary>
        /// Deduct durability from the equipped tool (per-instance wear). Returns false
        /// if the tool is BROKEN (0 durability) — the caller then doesn't apply the hit. A tool
        /// with no durability (maxDurability = 0) always returns true and spends nothing.
        /// </summary>
        bool TrySpendEquippedDurability(float amount);

        /// <summary>Whether the equipped tool can currently be repaired (exists, has durability, is repairable, and is damaged).</summary>
        bool CanRepairEquipped();

        /// <summary>Fully restore the equipped tool's durability. Returns true if something was actually restored.</summary>
        bool RepairEquipped();

        /// <summary>Whether there's at least one damaged, repairable tool anywhere in the inventory (pocket/bag), regardless of what's held.</summary>
        bool CanRepairAny();

        /// <summary>Repair EVERY damaged, repairable tool to full durability (across slots). True if anything was restored.</summary>
        bool RepairAll();

        /// <summary>The tool currently held in the right hand (null if none/non-tool).</summary>
        ItemData EquippedItem { get; }

        /// <summary>Weight relative to maxWeight: 1.0 = exactly the limit, &gt;1 = overloaded. For stamina/UI.</summary>
        float WeightRatio { get; }

        /// <summary>Equip [item] into the right hand (pass null to unequip). Item must already be carried.</summary>
        void Equip(ItemData item);

        /// <summary>First carried item matching [predicate] (e.g. a hammer), or null. Used for auto-equip.</summary>
        ItemData FindEquippable(System.Func<ItemData, bool> predicate);

        /// <summary>
        /// The item held in the OFF hand (left hand — a torch in PlayerInventory), or null.
        ///
        /// Why it's here: the save system must round-trip BOTH hands. EquippedItem covers the
        /// main hand; without this, a buyer's own IInventory would silently lose whatever it
        /// holds in the off hand on every load. An inventory with no off-hand concept simply
        /// returns null and implements SetOffHand as a no-op — nothing breaks.
        /// </summary>
        ItemData OffHandItem { get; }

        /// <summary>
        /// Put [item] into the off hand (null = clear it). Called on load to restore the off
        /// hand. Item is already back in the bag by then. An inventory without an off hand
        /// implements this as an empty method.
        /// </summary>
        void SetOffHand(ItemData item);
    }
}