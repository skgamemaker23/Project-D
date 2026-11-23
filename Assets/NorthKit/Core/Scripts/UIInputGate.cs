namespace BuilderSystem
{
    /// <summary>
    /// Neutral, UI-agnostic gate that tells gameplay systems to ignore input
    /// because a blocking window is open.
    ///
    /// Lives in Core so Builder systems (BuildingSystem, HarvestSystem,
    /// PickupManager, StorageChest) no longer depend on InventoryUI just to ask
    /// "is a window open?". The Inventory UI WRITES <see cref="Block"/> when it
    /// opens/closes; gameplay systems READ it.
    ///
    /// Replaces the old <c>InventoryUI.BlockGameInput</c> static. InventoryUI
    /// keeps a thin forwarder for its own internal reads, but the system flag
    /// itself no longer lives on a UI class.
    /// </summary>
    public static class UIInputGate
    {
        /// <summary>True while a blocking UI window is open; gameplay ignores input.</summary>
        public static bool Block { get; set; }
    }
}
