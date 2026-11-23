using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// Central, layer-neutral game events. Any layer — or a buyer's own code — can subscribe
    /// from anywhere, with no references, to react to gameplay moments (achievements, quests,
    /// stats, tutorials, audio). Each event is raised by the system that owns that moment via the
    /// Raise* helpers below; this class only holds the subscription points and neutral payloads
    /// (Core types only, so the Core layer stays dependency-free).
    ///
    /// Subscribe:    GameEvents.ItemCrafted += OnCrafted;   // in OnEnable
    /// Unsubscribe:  GameEvents.ItemCrafted -= OnCrafted;   // in OnDisable/OnDestroy, to avoid leaks
    /// </summary>
    public static class GameEvents
    {
        // ── Items: WHERE they came from ────────────────────────────────────────
        // These fire at the SOURCE of an item. Note they do NOT mean "it is in the
        // player's bag now": ResourceHarvested fires when a log lands on the GROUND,
        // and the player may never pick it up. For "it entered / left my inventory",
        // use ItemAdded / ItemRemoved below.

        /// <summary>An item was crafted — (result item, amount produced).</summary>
        public static event System.Action<ItemData, int> ItemCrafted;

        /// <summary>An item was picked up from the world — (item, amount).</summary>
        public static event System.Action<ItemData, int> ItemPickedUp;

        /// <summary>A resource dropped from a harvested object into the world — (item, amount).</summary>
        public static event System.Action<ItemData, int> ResourceHarvested;

        // ── Items: WHAT THE PLAYER ACTUALLY HOLDS ──────────────────────────────
        //
        // Raised from the ONE place every item movement passes through: the player
        // inventory's TryAdd / TryRemove. Picking up, crafting, paying a build cost,
        // taking from a chest, dropping — all of it funnels through there.
        //
        // This is the pair Survival needs, and the source events above cannot serve it:
        //   • ate bread          → hunger drops        → ItemRemoved
        //   • burned firewood    → fuel gone           → ItemRemoved
        //   • picked a berry     → food gained         → ItemAdded
        //
        // The third argument is the NEW TOTAL the player holds of that item after the
        // change. Without it every subscriber would have to reach for the inventory and
        // call CountOf — and a subscriber generally has no reference to it.
        //
        // NOTE FOR BUYERS WITH THEIR OWN INVENTORY: these are raised by our
        // PlayerInventory. If you replace it with your own IInventory, raise
        // RaiseItemAdded / RaiseItemRemoved from your own TryAdd / TryRemove — one line
        // each — or anything listening (Survival, quests, achievements) will stay silent.

        /// <summary>Item entered the player's inventory — (item, amount, new total held).</summary>
        public static event System.Action<ItemData, int, int> ItemAdded;

        /// <summary>Item left the player's inventory — (item, amount, new total held).</summary>
        public static event System.Action<ItemData, int, int> ItemRemoved;

        // ── Building ───────────────────────────────────────────────────────────

        /// <summary>A building piece was placed — (piece object, world position).</summary>
        public static event System.Action<GameObject, Vector3> PiecePlaced;

        /// <summary>A building piece was destroyed / removed — (piece object, world position).</summary>
        public static event System.Action<GameObject, Vector3> PieceDestroyed;

        // ── Raise helpers (called by the owning systems) ───────────────────────
        // Events can only be invoked from the declaring type, so systems in other layers
        // fire them through these thin, null-safe methods.

        public static void RaiseItemCrafted(ItemData item, int amount) => ItemCrafted?.Invoke(item, amount);
        public static void RaiseItemPickedUp(ItemData item, int amount) => ItemPickedUp?.Invoke(item, amount);
        public static void RaiseResourceHarvested(ItemData item, int amount) => ResourceHarvested?.Invoke(item, amount);

        public static void RaiseItemAdded(ItemData item, int amount, int newTotal)
            => ItemAdded?.Invoke(item, amount, newTotal);

        public static void RaiseItemRemoved(ItemData item, int amount, int newTotal)
            => ItemRemoved?.Invoke(item, amount, newTotal);

        public static void RaisePiecePlaced(GameObject piece, Vector3 position) => PiecePlaced?.Invoke(piece, position);
        public static void RaisePieceDestroyed(GameObject piece, Vector3 position) => PieceDestroyed?.Invoke(piece, position);
    }

    /// <summary>
    /// A Core-neutral channel for the inventory window's geometry (in SCREEN pixels).
    /// The Inventory layer PUBLISHES, windows from OTHER assemblies (Craft in Builder,
    /// Storage) READ, to line up vertically and match slot size without direct
    /// references. Values &lt; 0 — the window is closed/not built.
    /// Peer-DAG respected (both sides depend only on Core).
    /// </summary>
    public static class InventoryWindowLayout
    {
        /// <summary>The inventory window's top edge, screen pixels (y-up); &lt; 0 — unavailable.</summary>
        public static float TopEdgeScreenY { get; private set; } = -1f;

        /// <summary>The inventory window's bottom edge, screen pixels (y-up); &lt; 0 — unavailable.</summary>
        public static float BottomEdgeScreenY { get; private set; } = -1f;

        /// <summary>Publishes the window's vertical span (top+bottom). Negative = "window closed".</summary>
        public static void PublishRect(float topScreenY, float bottomScreenY)
        {
            TopEdgeScreenY = topScreenY;
            BottomEdgeScreenY = bottomScreenY;
        }
    }

    /// <summary>
    /// A Core-neutral scroll "gate" for while an item is being dragged. Slots use a
    /// custom drag pipeline (not uGUI-drag), so window ScrollRects need to be DISABLED
    /// during a drag, otherwise the scroll intercepts the gesture as scrolling. The
    /// inventory calls <see cref="SetEnabled"/> at the start/end of a drag; windows
    /// from any assembly (Storage, Craft) REGISTER their ScrollRect here — so their
    /// scrolling is muted in sync, without direct references to InventoryUI (Peer-DAG).
    /// </summary>
    public static class ItemDragScrollGate
    {
        static readonly List<ScrollRect> _rects = new List<ScrollRect>();

        /// <summary>A window registers its ScrollRect (duplicates and null are ignored).</summary>
        public static void Register(ScrollRect sr)
        {
            if (sr != null && !_rects.Contains(sr)) _rects.Add(sr);
        }

        public static void Unregister(ScrollRect sr) => _rects.Remove(sr);

        /// <summary>Enables/disables every registered scroll; cleans up dead ones along the way.</summary>
        public static void SetEnabled(bool enabled)
        {
            for (int i = _rects.Count - 1; i >= 0; i--)
            {
                if (_rects[i] == null) { _rects.RemoveAt(i); continue; }
                _rects[i].enabled = enabled;
            }
        }
    }
}