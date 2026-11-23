using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Well-known crafting-station tags. The value on a recipe is a free string, so a buyer adds
    /// custom stations ("Smoking", "Distill", …) with no enum or code change; these constants
    /// just guard against typos and match the station tags on <see cref="StationMarker"/>.
    /// </summary>
    public static class CraftStations
    {
        /// <summary>Manual crafting from the inventory — no station required.</summary>
        public const string Hand = "Hand";
        public const string Workbench = "Workbench";
        public const string Cooking = "Cooking";
        public const string Baking = "Baking";
        public const string Fermentation = "Fermentation";
    }

    /// <summary>
    /// A craftable item: a result produced from a set of material costs at a given station.
    /// Neutral Core data — it references only <see cref="ItemData"/>, amounts, and a station tag,
    /// so every layer can read it (manual crafting in Inventory, workbench in Builder, cooking in
    /// Survival). The crafting mechanic (check / deduct / grant) runs against the IInventory
    /// contract, never a concrete inventory.
    /// </summary>
    [System.Serializable]
    public class CraftRecipe
    {
        [Tooltip("Display name of the recipe.")]
        public string recipeName = "Recipe";
        [Tooltip("ItemData produced on craft.")]
        public ItemData result;
        [Tooltip("How many items are produced.")]
        public int resultCount = 1;

        [Tooltip("An optional BYPRODUCT — granted alongside the main result (e.g. seawater → " +
                 "fresh water + SALT; ore → metal + slag). Empty = a regular single-output recipe.")]
        public ItemData byproduct;
        [Tooltip("How much of the byproduct to grant.")]
        public int byproductCount = 1;

        [Tooltip("Materials required.")]
        public BuildingCost[] costs;
        [Tooltip("Optional icon override. Leave null to use result.icon.")]
        public Sprite icon;
        [Tooltip("Where it is crafted, as a station tag. \"Hand\" (or empty) = manual crafting in " +
                 "the inventory; other tags (\"Workbench\", \"Cooking\", …) match a StationMarker. " +
                 "See CraftStations for the built-in constants.")]
        public string station = CraftStations.Hand;
        [Tooltip("Seconds the craft takes (progress bar over the row). 0 = instant.")]
        public float craftSeconds = 4f;

        [Header("Progression")]
        [Tooltip("Optional unlock gate. Empty → always available. Assign your own IUnlockCondition " +
                 "(SerializeReference) to lock this recipe behind progression.")]
        [SerializeReference] public IUnlockCondition unlockCondition;

        /// <summary>True if this is a manual (hand) recipe — station empty or "Hand".</summary>
        public bool IsHand => string.IsNullOrEmpty(station) || station == CraftStations.Hand;

        /// <summary>True if currently available per its unlock condition (null = open).</summary>
        public bool IsUnlocked => unlockCondition.IsUnlockedOrOpen();

        /// <summary>True if this recipe belongs to the given station tag (empty station ≡ "Hand").</summary>
        public bool IsStation(string stationTag)
        {
            string s = string.IsNullOrEmpty(station) ? CraftStations.Hand : station;
            string f = string.IsNullOrEmpty(stationTag) ? CraftStations.Hand : stationTag;
            return s == f;
        }
    }
}