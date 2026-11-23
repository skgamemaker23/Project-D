using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Core-level global settings (authoring defaults). Holds the neutral, cross-layer values
    /// that belong to no single layer. Runtime code reads the live values through
    /// <see cref="Settings"/>, which copies these defaults on Initialize and lets the demo
    /// settings section change them in play WITHOUT mutating this asset — so authored defaults
    /// and shipped builds stay clean.
    /// Create via: Assets ▶ Create ▶ BuilderSystem ▶ Core Global Settings.
    /// </summary>
    [CreateAssetMenu(
        fileName = "CoreGlobalSettings",
        menuName = "NorthKit/Core/Settings/Core Global Settings")]
    public class CoreGlobalSettings : ScriptableObject
    {
        [Header("Resource harvesting")]
        [Tooltip("Multiplier applied to the amount of a resource added to the inventory when " +
                 "harvesting. 2 = double yield; 0.5 = half — fractions accumulate, so you gain a " +
                 "unit every other harvest instead of nothing. Range 0.5–3.")]
        [Range(0.5f, 3f)]
        public float harvestAmountMultiplier = 1f;

        [Header("Auto-pickup")]
        [Tooltip("Grab nearby items automatically.")]
        public bool autoPickupEnabled = true;

        [Tooltip("Radius (metres) within which items are grabbed automatically.")]
        [Range(0.5f, 10f)]
        public float autoPickupRadius = 1.5f;

        [Header("Crafting")]
        [Tooltip("Master switch for manual (hand) crafting. Off → the inventory's crafting " +
                 "tab is hidden, for games that don't use hand-crafting.")]
        public bool enableManualCrafting = true;
    }

    /// <summary>
    /// Live, runtime-mutable copy of the Core settings. Systems read values here (e.g.
    /// <c>Settings.Current.HarvestAmountMultiplier</c>); the demo settings section writes here.
    /// The authoring asset (<see cref="CoreGlobalSettings"/>) is never mutated at runtime, so
    /// authored defaults stay intact and nothing has to persist between sessions.
    /// </summary>
    public class CoreRuntimeSettings
    {
        /// <summary>Live harvest yield multiplier (see <see cref="ApplyHarvestMultiplier"/>).</summary>
        public float HarvestAmountMultiplier = 1f;
        public bool EnableManualCrafting = true;

        /// <summary>Live auto-pickup toggle + radius (metres). Read by the pickup system.</summary>
        public bool AutoPickupEnabled = true;
        public float AutoPickupRadius = 1.5f;

        // Fractional-yield carry per dropped item: a <1 multiplier accumulates the remainder so
        // it grants a whole unit every few harvests instead of always rounding down to zero.
        readonly Dictionary<ItemData, float> _harvestCarry = new Dictionary<ItemData, float>();

        /// <summary>
        /// Applies <see cref="HarvestAmountMultiplier"/> to a base harvest amount, carrying the
        /// fractional remainder per item so sub-1 multipliers yield whole units over several
        /// harvests (e.g. 0.5 → one unit every second harvest). Returns whole units to grant.
        /// </summary>
        public int ApplyHarvestMultiplier(ItemData item, int baseAmount)
        {
            if (baseAmount <= 0) return 0;

            float scaled = baseAmount * HarvestAmountMultiplier;

            if (item != null)
            {
                _harvestCarry.TryGetValue(item, out float carry);
                scaled += carry;
                int whole = Mathf.FloorToInt(scaled);
                _harvestCarry[item] = scaled - whole;
                return whole;
            }

            // No item key to carry against: round, but never drop a positive harvest to 0.
            return Mathf.Max(1, Mathf.RoundToInt(scaled));
        }

        /// <summary>Clears accumulated fractional carry (e.g. on a new game / load).</summary>
        public void ResetHarvestCarry() => _harvestCarry.Clear();
    }

    /// <summary>
    /// Static access point to the live Core settings. Read anywhere via <see cref="Current"/>;
    /// initialize once at startup from a <see cref="CoreGlobalSettings"/> asset to seed defaults.
    /// </summary>
    public static class Settings
    {
        static CoreRuntimeSettings _current;

        /// <summary>Live runtime settings. Auto-creates neutral defaults if not initialized yet.</summary>
        public static CoreRuntimeSettings Current => _current ??= new CoreRuntimeSettings();

        /// <summary>Copies authoring defaults from the asset into the runtime layer. Call once at startup.</summary>
        public static void Initialize(CoreGlobalSettings source)
        {
            _current = new CoreRuntimeSettings();
            if (source != null)
            {
                _current.HarvestAmountMultiplier = source.harvestAmountMultiplier;
                _current.EnableManualCrafting = source.enableManualCrafting;
                _current.AutoPickupEnabled = source.autoPickupEnabled;
                _current.AutoPickupRadius = source.autoPickupRadius;
            }
        }
    }
}