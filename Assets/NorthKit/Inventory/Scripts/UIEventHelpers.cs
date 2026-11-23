using UnityEngine;
using System.Collections.Generic;

namespace BuilderSystem
{
    /// <summary>
    /// Inventory-side UI markers used by InventoryUI's drag-and-drop.
    ///
    /// These reference InventorySlot / EquipSlot, so they belong to the Inventory module
    /// and stay here. The neutral pointer handlers that used to share this file
    /// (RightClickHandler / HoverHandler) carry no inventory concepts and were moved to
    /// Core/UIPointerHandlers.cs, so the paid Builder can use them too without any
    /// Builder → Inventory reference.
    /// </summary>

    // ── Slot info marker ──────────────────────────────────────────────────────

    /// <summary>
    /// Tiny marker attached to each inventory slot cell by InventoryUI.
    /// Lets the drag-and-drop system identify which slot is under the cursor
    /// via EventSystem.RaycastAll — no physics or extra colliders needed.
    /// </summary>
    public class SlotInfo : MonoBehaviour
    {
        public List<InventorySlot> slots;
        public int index;

        public InventorySlot Slot =>
            slots != null && index >= 0 && index < slots.Count
                ? slots[index] : null;
    }

    // ── Equip slot info marker ────────────────────────────────────────────────

    /// <summary>
    /// Same role as SlotInfo, but for the equip row. Holds a direct EquipSlot
    /// reference (equip slots are addressed by tag/identity, not list position),
    /// so drag-and-drop can find the real slot under the cursor and the tag-based
    /// drop rules in EquipSlot.AcceptsByTag.
    /// </summary>
    public class EquipSlotInfo : MonoBehaviour
    {
        public EquipSlot slot;
    }
}