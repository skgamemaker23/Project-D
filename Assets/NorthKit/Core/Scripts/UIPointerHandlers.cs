using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BuilderSystem
{
    /// <summary>
    /// Neutral pointer-event handlers, shared by every layer's UI.
    ///
    /// They live in CORE (split out of the Inventory-side UIEventHelpers) because they
    /// carry NO inventory concepts at all — just "the pointer entered / the user
    /// right-clicked". Inventory uses them for slot cells, Builder for craft and build
    /// rows. The slot-aware markers (SlotInfo / EquipSlotInfo) reference InventorySlot
    /// and EquipSlot, so they stay in Inventory — see UIEventHelpers.cs there.
    /// </summary>

    // ── Right-click handler ───────────────────────────────────────────────────

    /// <summary>
    /// Fires OnRightClick when the user right-clicks (pointer button 1) this element.
    /// Attach to slot cells / recipe rows to open the context menu.
    /// </summary>
    public class RightClickHandler : MonoBehaviour, IPointerClickHandler
    {
        public Action OnRightClick;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Right)
                OnRightClick?.Invoke();
        }
    }

    // ── Hover handler ─────────────────────────────────────────────────────────

    /// <summary>
    /// Fires OnEnter / OnExit when the pointer enters or leaves this element.
    /// Used by build-piece and craft-recipe cells to show/hide the cost tooltip.
    /// </summary>
    public class HoverHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action OnEnter;
        public Action OnExit;

        public void OnPointerEnter(PointerEventData e) => OnEnter?.Invoke();
        public void OnPointerExit(PointerEventData e) => OnExit?.Invoke();
    }
}
