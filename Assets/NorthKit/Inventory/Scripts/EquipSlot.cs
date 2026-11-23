using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// One slot in the equip row. Like InventorySlot (item + quantity) but with a
    /// free-text tag restricting which items may go in it, and an optional
    /// "hand slot" flag for the two slots that participate in the hand-equip
    /// logic (right hand / left hand).
    ///
    /// An empty tag means the slot is disabled — nothing can be placed in it
    /// until the buyer fills in a tag in the Inspector. This lets the buyer
    /// add arbitrary gear slots (Legs, Head, Cape, ...) without any code.
    /// </summary>
    [System.Serializable]
    public class EquipSlot : ISlotLike
    {
        [Tooltip("Free-text tag for this slot, matched against ItemData.equipSlotTag " +
                 "(for non-hand items) or used as \"RightHand\"/\"LeftHand\" for hand " +
                 "slots. Empty = slot disabled, accepts nothing.")]
        public string tag;

        [Tooltip("Mark exactly the two hand slots with this. Hand slots follow the " +
                 "tool-equip / torch-toggle logic in PlayerInventory; ordinary gear " +
                 "slots (Legs, Head, ...) should leave this false.")]
        public bool isHandSlot;

        public ItemData item;
        public int quantity;

        // Part of the ISlotLike contract, so slot transfers carry durability along. For armor/clothing
        // (outside the current scope) it stays -1 and has no effect on anything.
        public float currentDurability = -1f;

        public bool IsEmpty => item == null || quantity <= 0;
        public float TotalWeight => IsEmpty ? 0f : item.weightPerUnit * quantity;

        public void Clear() { item = null; quantity = 0; currentDurability = -1f; }

        ItemData ISlotLike.item { get => item; set => item = value; }
        int ISlotLike.quantity { get => quantity; set => quantity = value; }
        float ISlotLike.currentDurability { get => currentDurability; set => currentDurability = value; }

        /// <summary>
        /// True if [candidate] is allowed to be placed in this slot by tag rules
        /// alone (hand-placement rules for hand slots are checked separately by
        /// the owner, since they depend on the OTHER hand slot's contents too).
        /// </summary>
        public bool AcceptsByTag(ItemData candidate)
        {
            if (string.IsNullOrEmpty(tag)) return false;   // disabled slot
            if (candidate == null) return false;
            if (isHandSlot) return true;   // hand-placement logic decides, not the tag
            return tag.Trim() == (candidate.equipSlotTag ?? "").Trim();
        }
    }
}