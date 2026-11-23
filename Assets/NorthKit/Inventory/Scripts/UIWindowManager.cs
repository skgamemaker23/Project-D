using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Central coordinator for the inventory-related windows. Owns the rules for
    /// which windows open together, so the windows themselves stay mutually
    /// unaware (InventoryUI doesn't know CraftWindow exists, etc.):
    ///
    ///   • Tab           → toggle Inventory + Craft together.
    ///   • OpenStorage() → Inventory + Storage (no Craft); call this from a chest.
    ///   • Esc / Tab     → close everything currently open.
    ///
    /// Assign the windows in the Inspector. Each window should have
    /// externallyManaged = true so it doesn't also handle the hotkey itself.
    ///
    /// NOTE — the craft window is NOT an Inspector field. It lives in the paid Builder
    /// module, and this manager lives in Inventory (free); a direct reference would be an
    /// Inventory → Builder edge and break the Peer-DAG. Instead CraftWindow registers itself
    /// with the Core <see cref="CraftWindowProvider"/> and the manager drives it through the
    /// <see cref="IManagedWindow"/> contract. That is also the product rule made literal: with
    /// Builder installed, Tab opens Inventory + Craft; without it, Craft is simply null and
    /// Tab opens the inventory alone — no crafting in the free package, and nothing breaks.
    /// </summary>
    public class UIWindowManager : MonoBehaviour
    {
        [Header("Windows")]
        public InventoryUI inventory;
        public StorageWindow storage;
        [Tooltip("The settings window (Core). Escape follows a hierarchy: close settings → close windows → open settings.")]
        public SettingsWindow settings;

        /// <summary>
        /// The craft window, if the paid Builder module is installed — otherwise null.
        /// Resolved through Core, never referenced by type. Read it fresh each time (a scene
        /// reload replaces the registration).
        /// </summary>
        IManagedWindow craft => CraftWindowProvider.Current;

        [Header("Input")]
        public InputConfig inputConfig;

        void Reset()
        {
            // Convenience: auto-wire from the scene when the component is added.
            // (Craft is not wired here — it registers itself with CraftWindowProvider.)
            inventory = FindAnyObjectByType<InventoryUI>();
            storage = FindAnyObjectByType<StorageWindow>();
            settings = FindAnyObjectByType<SettingsWindow>();
        }

        void Awake()
        {
            // Prefab-friendly: if refs weren't wired in the scene, find them now.
            if (inventory == null) inventory = FindAnyObjectByType<InventoryUI>();
            if (storage == null) storage = FindAnyObjectByType<StorageWindow>();
            if (settings == null) settings = FindAnyObjectByType<SettingsWindow>();

            // Make sure the windows don't fight the manager for the hotkey.
            if (inventory != null)
            {
                inventory.externallyManaged = true;
                inventory.windowManager = this;
            }
            if (settings != null) settings.externallyManaged = true;   // manager owns Escape
        }

        void Start()
        {
            // Craft is claimed in Start, not Awake: CraftWindow registers itself in ITS Awake,
            // and Unity gives no ordering guarantee between two Awakes. Every Awake has run by
            // the time Start does, so the registration is there. (CraftWindow also defaults to
            // externallyManaged = true, so this is a safety net rather than the only path.)
            if (craft != null) craft.ExternallyManaged = true;
        }

        void Update()
        {
            // Escape is hierarchical and single-purpose per press:
            //   settings open → close settings; else windows open → close them;
            //   else → open settings. (The settings window itself no longer reads
            //   Escape when externallyManaged, so there's no double-trigger.)
            if (GetCloseKey())
            {
                if (settings != null && settings.IsOpen) { settings.Close(); return; }
                if (AnyOpen()) { CloseAll(); return; }
                if (UIBuilderHelpers.EscapeClaimedThisFrame) return;   // a window (e.g. a station) already claimed Escape this frame — don't open settings
                if (settings != null) { settings.Open(); return; }
                return;
            }

            // While the settings modal is up, swallow Tab so windows don't toggle under it.
            if (settings != null && settings.IsOpen) return;

            if (GetToggleKey())
            {
                // If the build parts menu is open, Tab closes IT (via Core flag,
                // consumed by BuildWindow) instead of opening inventory underneath.
                if (BuildModeState.MenuOpen)
                {
                    BuildModeState.CloseMenuRequested = true;
                }
                else if (AnyOpen()) CloseAll();
                else OpenInventoryAndCraft();
            }
        }

        // ── Open combinations ──────────────────────────────────────────────────

        /// <summary>Tab default: the inventory together with the craft window.</summary>
        public void OpenInventoryAndCraft()
        {
            if (inventory != null && !inventory.IsOpen) inventory.Toggle();
            if (craft != null) craft.Open();
            if (storage != null) storage.Close();
        }

        /// <summary>
        /// Chest interaction: the inventory together with a storage window bound
        /// to [chest]'s contents (no craft window).
        /// </summary>
        public void OpenStorage(StorageChest chest)
        {
            if (inventory != null && !inventory.IsOpen) inventory.Toggle();
            if (craft != null) craft.Close();
            if (storage != null) storage.Open(chest);
        }

        /// <summary>Testing/manual overload: open an empty storage window of [slotCount].</summary>
        public void OpenStorage(int slotCount)
        {
            if (inventory != null && !inventory.IsOpen) inventory.Toggle();
            if (craft != null) craft.Close();
            if (storage != null) storage.Open(slotCount);
        }

        public void CloseAll()
        {
            if (inventory != null && inventory.IsOpen) inventory.Toggle();
            if (craft != null) craft.Close();
            if (storage != null) storage.Close();

            // Also close any other globally-registered window (a station/cauldron window,
            // the build parts menu, ...) that the manager doesn't hold a direct reference to.
            int guard = 0;
            while (UIBuilderHelpers.TryHandleEscape() && guard++ < 32) { }
        }

        public bool AnyOpen()
        {
            return (inventory != null && inventory.IsOpen)
                || (craft != null && craft.IsOpen)
                || (storage != null && storage.IsOpen)
                || UIBuilderHelpers.OpenWindowCount > 0;   // station/cauldron, build menu, etc.
        }

        // ── Input ──────────────────────────────────────────────────────────────

        bool GetToggleKey()
        {
            if (inputConfig != null)
                return inputConfig.GetKeyDown(inputConfig.openInventory);
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.tabKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        bool GetCloseKey()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }
    }
}