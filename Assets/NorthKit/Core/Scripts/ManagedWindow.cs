using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// The minimal contract a UI window exposes to <c>UIWindowManager</c>, so the manager can
    /// orchestrate a window WITHOUT referencing its concrete type. Derived from the ACTUAL calls
    /// the manager makes — nothing more.
    ///
    /// This exists because the manager lives in Inventory but must drive CraftWindow, which lives
    /// in the paid Builder: a direct field would be an Inventory → Builder edge and break the
    /// Peer-DAG. Windows the manager owns within its own module (InventoryUI, StorageWindow) keep
    /// their concrete fields — no need to abstract what doesn't cross a module boundary.
    /// </summary>
    public interface IManagedWindow
    {
        /// <summary>True while the window is showing.</summary>
        bool IsOpen { get; }

        /// <summary>Show the window.</summary>
        void Open();

        /// <summary>Hide the window.</summary>
        void Close();

        /// <summary>
        /// Set by the manager on startup: stop reacting to the hotkey yourself, the manager
        /// owns opening/closing from now on.
        /// </summary>
        bool ExternallyManaged { get; set; }
    }

    /// <summary>
    /// Single point through which <c>UIWindowManager</c> reaches the craft window, decoupled from
    /// the concrete <c>CraftWindow</c> type (same inverted dependency as <see cref="InventoryProvider"/>:
    /// the window registers itself on Awake).
    ///
    /// The payoff is exactly the product rule: crafting is a PAID feature. With the Builder module
    /// installed, CraftWindow registers and Tab opens Inventory + Craft. Without it,
    /// <see cref="Current"/> is null, the manager skips the craft window, and the free build still
    /// runs — no compile error, no missing reference, no crash.
    /// </summary>
    public static class CraftWindowProvider
    {
        /// <summary>The active craft window, or null when the Builder module isn't present.</summary>
        public static IManagedWindow Current { get; private set; }

        /// <summary>Register the craft window (CraftWindow does this itself on Awake).</summary>
        public static void Register(IManagedWindow window)
        {
            if (Current != null && !ReferenceEquals(Current, window))
            {
                // Two craft windows in one scene: the second would silently replace the first
                // and the manager would drive the wrong one. Keep the first, shout about it.
                Debug.LogWarning("[CraftWindowProvider] A CraftWindow is already registered — " +
                                 "there are two in the scene. Keeping the first; remove the extra " +
                                 "component, or the window manager may drive the wrong one.",
                                 window as Object);
                return;
            }
            Current = window;
        }

        /// <summary>Clear the registration (no-op if it isn't the current one).</summary>
        public static void Unregister(IManagedWindow window)
        {
            if (Current == window) Current = null;
        }
    }
}
