using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// Core settings component. Two jobs:
    ///   1. On Awake it seeds the runtime <see cref="Settings"/> from a
    ///      <see cref="CoreGlobalSettings"/> asset and registers an <see cref="ItemDatabase"/>
    ///      with the <see cref="ItemRegistry"/>.
    ///   2. It registers a "Gameplay" sub-tab in the <see cref="SettingsWindow"/> exposing the
    ///      Core-level controls (harvest yield multiplier). The tab appears automatically
    ///      wherever this component lives — no edits to the settings window.
    ///
    /// Put it on a persistent Core/manager object and assign the assets.
    /// </summary>
    [DisallowMultipleComponent]
    public class CoreSettingsSection : MonoBehaviour, ISettingsSection
    {
        [Tooltip("Core global settings asset. Seeds the runtime Settings layer (harvest multiplier, ...).")]
        public CoreGlobalSettings coreSettings;

        [Tooltip("Item database. Registered with ItemRegistry so saves can resolve item ids.")]
        public ItemDatabase database;

        // Harvest multiplier runs on a 0.5 grid: an integer slider 1..6 maps to ×0.5..×3.0.
        const int HarvestStops = 6;          // 1..6
        const float HarvestUnit = 0.5f;      // slider unit → multiplier

        void Awake()
        {
            Settings.Initialize(coreSettings);
            ItemRegistry.Initialize(database);
        }

        void OnEnable() => SettingsWindow.Register(this);
        void OnDisable() => SettingsWindow.Unregister(this);

        // ── ISettingsSection ──────────────────────────────────────────────────

        public int SettingsOrder => 10;   // after the built-in Language tab (0)

        public string SettingsTabTitle
        {
            get
            {
                var loc = LocalizationManager.Current;
                return SettingsUI.L(loc != null ? loc.settingsTabGameplay : null, "Gameplay");
            }
        }

        public void BuildSettings(RectTransform content, CoreBaseSkin skin)
        {
            var loc = LocalizationManager.Current;
            float y = 0f;

            y = SettingsUI.SectionHeader(content, skin, y,
                SettingsUI.L(loc != null ? loc.settingsTabGameplay : null, "Gameplay"));

            // Same look as the Survival tab: label + hint + slider + live value. The slider is
            // continuous here (0.5 steps handled by the format), so the ± buttons are gone —
            // dragging is the interaction every other row already uses.
            y = SettingsUI.SliderRow(content, skin, y,
                SettingsUI.L(loc != null ? loc.settingsHarvestYield : null, "Harvest yield"),
                SettingsUI.L(loc != null ? loc.settingsHarvestYieldHint : null,
                    "Multiplier on gathered resources."),
                HarvestUnit, HarvestStops * HarvestUnit,
                () => Settings.Current.HarvestAmountMultiplier,
                v => Settings.Current.HarvestAmountMultiplier = SnapHalf(v),
                "0.0", "\u00d7");

            // Auto-pickup — cross-layer gameplay config, so it lives in Core's Settings (the pickup
            // system reads Settings.Current). Keeps it on this page without Core referencing upward.
            y = SettingsUI.ToggleRow(content, skin, y,
                T("ui.settings.auto_pickup", "Auto-pickup"),
                () => Settings.Current.AutoPickupEnabled,
                v => Settings.Current.AutoPickupEnabled = v,
                T("ui.settings.on", "On"), T("ui.settings.off", "Off"),
                T("ui.settings.auto_pickup_hint", "Grab nearby items automatically."));

            y = SettingsUI.SliderRow(content, skin, y,
                T("ui.settings.auto_pickup_radius", "Auto-pickup radius"),
                T("ui.settings.auto_pickup_radius_hint", "How close items are picked up."),
                0.5f, 10f,
                () => Settings.Current.AutoPickupRadius,
                v => Settings.Current.AutoPickupRadius = SnapHalf(v),
                "0.0", " m");
        }

        /// <summary>Localized string by key with a fallback (Loc.T returns the key itself on a miss).</summary>
        static string T(string key, string fallback)
        {
            string v = Loc.T(key);
            return string.IsNullOrEmpty(v) || v == key ? fallback : v;
        }

        /// <summary>Rounds to the nearest 0.5 so the slider keeps its old half-step feel.</summary>
        static float SnapHalf(float v) => Mathf.Round(v / HarvestUnit) * HarvestUnit;
    }
}
