using UnityEngine;
using UnityEngine.EventSystems;

namespace BuilderSystem
{
    /// <summary>
    /// A small pointer-state helper for gradient buttons/cards
    /// (UGUI's color Transition doesn't apply to GradientImage). Lives in this same
    /// file to avoid spawning extra scripts.
    /// </summary>
    public class PointerStateRelay : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action onEnter, onExit, onDown, onUp;
        public void OnPointerEnter(PointerEventData e) => onEnter?.Invoke();
        public void OnPointerExit(PointerEventData e) => onExit?.Invoke();
        public void OnPointerDown(PointerEventData e) => onDown?.Invoke();
        public void OnPointerUp(PointerEventData e) => onUp?.Invoke();
    }
}