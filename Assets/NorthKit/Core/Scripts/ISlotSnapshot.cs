using System.Collections.Generic;

namespace BuilderSystem
{
    /// <summary>
    /// One container slot, captured for persistence. A plain transfer object —
    /// the in-memory hand-off between a container and the save layer. It is NOT
    /// the on-disk JSON shape: the save block maps <see cref="item"/> to/from a
    /// stable string id (via its own item catalog) at the serialization boundary,
    /// because <c>ItemData</c> itself currently carries no stable id.
    ///
    /// <para><see cref="section"/> and <see cref="tag"/> let a single
    /// <see cref="ISlotSnapshot.GetSnapshot"/> faithfully describe a multi-grid
    /// container. They are container-defined keys the save layer treats opaquely:
    /// it stores and returns them unchanged, never interpreting them.</para>
    ///
    /// <para>PlayerInventory uses section = "Pocket" / "Bag" / "Equip", and
    /// for the equip row also sets tag = the slot tag (RightHand / LeftHand /
    /// Legs / ...). A StorageChest has a single grid and leaves both empty.</para>
    /// </summary>
    [System.Serializable]
    public struct InventorySlotSnapshot
    {
        /// <summary>The stored item (null = empty; empty slots are normally omitted).</summary>
        public ItemData item;

        /// <summary>Stack size in this slot.</summary>
        public int quantity;

        /// <summary>Slot index within its section's grid.</summary>
        public int index;

        /// <summary>Container-defined sub-grid key (e.g. "Pocket"/"Bag"/"Equip"); "" if single-grid.</summary>
        public string section;

        /// <summary>Container-defined extra key (equip slot tag); "" when not applicable.</summary>
        public string tag;

        /// <summary>Per-instance durability (-1 = full/not set). Meaningful when ItemData.maxDurability > 0.</summary>
        public float durability;

        public InventorySlotSnapshot(ItemData item, int quantity, int index,
                                     string section = "", string tag = "", float durability = -1f)
        {
            this.item = item;
            this.quantity = quantity;
            this.index = index;
            this.section = section ?? "";
            this.tag = tag ?? "";
            this.durability = durability;
        }
    }

    /// <summary>
    /// Capture / restore the full contents of a slot-based container. Implemented
    /// by PlayerInventory and StorageChest so the save block can persist either
    /// through ONE contract, without knowing each container's internal grid
    /// layout (the container encapsulates that via section/tag in the snapshot).
    /// </summary>
    public interface ISlotSnapshot
    {
        /// <summary>All non-empty slots, with enough keys to round-trip the layout.</summary>
        IReadOnlyList<InventorySlotSnapshot> GetSnapshot();

        /// <summary>Replace current contents with the given slots (clears first).</summary>
        void LoadSnapshot(IReadOnlyList<InventorySlotSnapshot> slots);
    }
}