using System.Collections.Generic;

namespace BuilderSystem
{
    /// <summary>
    /// Whoever knows how to "use" an item — eat it, drink it, read it. Implemented by the
    /// Survival layer; Core only knows this shape.
    ///
    /// <b>Why this exists.</b> Using an item STARTS in the inventory (a hotbar key, a context
    /// menu) but its EFFECT belongs to Survival. A direct call would be an Inventory → Survival
    /// edge and break the Peer-DAG, so the handler registers itself here and the inventory asks
    /// Core. Same inverted dependency as <see cref="InventoryProvider"/> and
    /// <see cref="CraftWindowProvider"/>.
    ///
    /// <b>Without Survival there is no "use" at all.</b> Nothing registers, <see cref="CanUse"/>
    /// is false for every item, and the inventory shows no Eat entry and no hotbar behaviour —
    /// not a disabled button, not an error. The feature simply is not there, which is exactly
    /// what a buyer of the free package should see.
    /// </summary>
    public interface IItemUseHandler
    {
        /// <summary>True if this item can be used at all (it is food, a potion, …).</summary>
        bool CanUse(ItemData item);

        /// <summary>
        /// Menu label for the action — "Eat", "Drink", … Comes from the handler because only it
        /// knows what the item is; Core must not carry a list of verbs.
        /// </summary>
        string UseLabel(ItemData item);

        /// <summary>
        /// Uses the item: applies its effect and consumes it from the inventory. False when the
        /// action was refused (still full, no free slot) — the caller must NOT consume anything,
        /// the handler has already explained the refusal on screen.
        /// </summary>
        bool TryUse(ItemData item);
    }

    /// <summary>
    /// The single point through which the inventory reaches item usage without naming the layer
    /// that implements it. The handler registers itself on Awake; if the Survival package is not
    /// installed, <see cref="CanUse"/> stays false and callers skip the feature entirely.
    /// </summary>
    public static class ItemUseRegistry
    {
        // Several handlers coexist — "Eat" (consumables), "Read" (recipe books), … — each
        // claiming only its own items via CanUse. A single slot would let one shadow the
        // others silently (food stops working with no error), so we keep a list and route
        // each item to the FIRST handler that claims it (registration order).
        static readonly List<IItemUseHandler> _handlers = new List<IItemUseHandler>();

        /// <summary>True once at least one handler is registered (i.e. Survival is present).</summary>
        public static bool HasHandler => _handlers.Count > 0;

        public static void Register(IItemUseHandler handler)
        {
            if (handler == null) return;
            if (_handlers.Contains(handler)) return;   // idempotent: OnEnable may run more than once
            _handlers.Add(handler);
        }

        public static void Unregister(IItemUseHandler handler)
        {
            _handlers.Remove(handler);
        }

        /// <summary>First registered handler that claims [item], or null if none can use it.</summary>
        static IItemUseHandler HandlerFor(ItemData item)
        {
            if (item == null) return null;
            for (int i = 0; i < _handlers.Count; i++)
            {
                var h = _handlers[i];
                if (h != null && h.CanUse(item)) return h;
            }
            return null;
        }

        /// <summary>True if something can be done with this item right now.</summary>
        public static bool CanUse(ItemData item) => HandlerFor(item) != null;

        /// <summary>Action label, or null when the item cannot be used.</summary>
        public static string UseLabel(ItemData item) => HandlerFor(item)?.UseLabel(item);

        /// <summary>Uses the item. False if it cannot be used or the handler refused.</summary>
        public static bool TryUse(ItemData item)
        {
            var h = HandlerFor(item);
            return h != null && h.TryUse(item);
        }
    }
}