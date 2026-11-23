using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Shared contract between InventorySlot (Pocket/Bag) and EquipSlot (equip
    /// row), so drag-and-drop, swapping, and similar slot-to-slot operations
    /// can be written once and work across both � and across StorageContainer
    /// later, once it adopts the same interface.
    /// </summary>
    public interface ISlotLike
    {
        ItemData item { get; set; }
        int quantity { get; set; }
        float currentDurability { get; set; }
        bool IsEmpty { get; }
        void Clear();
    }

    /// <summary>
    /// One slot in the player inventory. Holds an ItemData reference + quantity.
    /// </summary>
    [System.Serializable]
    public class InventorySlot : ISlotLike
    {
        public ItemData item;
        public int quantity;

        [Tooltip("Current per-instance durability. -1 = not initialized → treated as full " +
                 "(= ItemData.maxDurability). Only meaningful on items with maxDurability > 0.")]
        public float currentDurability = -1f;

        public bool IsEmpty => item == null || quantity <= 0;
        public float TotalWeight => IsEmpty ? 0f : item.weightPerUnit * quantity;

        public void Clear() { item = null; quantity = 0; currentDurability = -1f; }

        ItemData ISlotLike.item { get => item; set => item = value; }
        int ISlotLike.quantity { get => quantity; set => quantity = value; }
        float ISlotLike.currentDurability { get => currentDurability; set => currentDurability = value; }
    }
}