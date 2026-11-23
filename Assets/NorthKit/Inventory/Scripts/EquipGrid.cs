using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// The equip row: a configurable list of EquipSlots. Exactly two should be
    /// marked isHandSlot with tags "RightHand" / "LeftHand" (case-sensitive,
    /// matched against the constants below) — those two follow the tool-equip
    /// and torch-toggle rules. Any other slot is a plain tagged gear slot with
    /// no special logic.
    ///
    /// [System.Serializable] so the buyer configures slot count, tags and the
    /// hand-slot flag directly in the Inspector — no code required to add a
    /// "Legs" or "Head" slot.
    /// </summary>
    [System.Serializable]
    public class EquipGrid
    {
        public const string RightHandTag = "RightHand";
        public const string LeftHandTag = "LeftHand";

        [SerializeField] private List<EquipSlot> slots = DefaultSlots();

        static List<EquipSlot> DefaultSlots() => new()
        {
            new EquipSlot { tag = RightHandTag, isHandSlot = true },
            new EquipSlot { tag = LeftHandTag,  isHandSlot = true },
        };

        public List<EquipSlot> Slots => slots;
        public int Count => slots.Count;

        public void Resize(int slotCount)
        {
            slotCount = Mathf.Max(0, slotCount);
            if (slots.Count > slotCount)
                slots.RemoveRange(slotCount, slots.Count - slotCount);
            else
                while (slots.Count < slotCount)
                    slots.Add(new EquipSlot());
        }

        public EquipSlot RightHand => FindByTag(RightHandTag);
        public EquipSlot LeftHand => FindByTag(LeftHandTag);

        EquipSlot FindByTag(string t)
        {
            foreach (var s in slots)
                if (s.isHandSlot && s.tag != null && s.tag.Trim() == t) return s;
            return null;
        }

        /// <summary>Total count of [item] across every slot in the equip row.</summary>
        public int CountOf(ItemData item)
        {
            if (item == null) return 0;
            int n = 0;
            foreach (var s in slots)
                if (s.item == item) n += s.quantity;
            return n;
        }

        public float TotalWeight()
        {
            float w = 0f;
            foreach (var s in slots) w += s.TotalWeight;
            return w;
        }

        /// <summary>
        /// Equip a tool (HandPlacement.RightHandOnly) into the right hand,
        /// displacing whatever was there back to the caller (e.g. to stash into
        /// Pocket/Bag). The torch never occupies the right hand (it's left-hand
        /// only — see ToggleTorch), so nothing special happens here regarding it.
        /// Returns the displaced item/quantity (item == null if the hand was
        /// already empty, or this was a toggle-off of the same tool).
        /// </summary>
        public (ItemData item, int quantity) EquipTool(ItemData tool, int quantity = 1)
        {
            var right = RightHand;
            if (right == null || tool == null) return (null, 0);
            if (tool.handPlacement != HandPlacement.RightHandOnly)
                return (null, 0);   // not a right-hand tool — caller shouldn't have called this

            ItemData displacedItem = right.item;
            int displacedQty = right.quantity;

            right.item = tool;
            right.quantity = quantity;

            if (displacedItem == null) return (null, 0);

            // Same tool clicked again — unequip (toggle), nothing displaced to relocate.
            if (displacedItem == tool)
            {
                right.Clear();
                return (null, 0);
            }

            return (displacedItem, displacedQty);
        }

        /// <summary>
        /// Toggle the torch in the left hand only — equips if the left hand is
        /// free, un-equips (returns to the caller) if it's already worn there.
        /// Fails if the left hand is occupied by something else (caller can
        /// warn the player) or [torch] isn't HandPlacement.EitherHand.
        /// </summary>
        public bool ToggleTorch(ItemData torch, int quantity, out ItemData returnedItem, out int returnedQty)
        {
            returnedItem = null; returnedQty = 0;
            var left = LeftHand;
            if (torch == null || torch.handPlacement != HandPlacement.EitherHand || left == null)
                return false;

            if (left.item == torch)
            {
                returnedItem = left.item; returnedQty = left.quantity;
                left.Clear();
                return true;
            }

            if (left.IsEmpty)
            {
                left.item = torch; left.quantity = quantity;
                return true;
            }

            return false;   // left hand occupied by something else — caller can warn the player
        }

        public void Clear()
        {
            foreach (var s in slots) s.Clear();
        }
    }
}