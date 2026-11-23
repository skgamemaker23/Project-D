using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Data-driven inventory tab. A category is authored in the Inspector — no code — and filters
    /// the bag by item type. Add a tab by adding an entry to InventoryUI.categories and choosing
    /// which ItemTypes it accepts. Empty allowedTypes = accepts everything.
    ///
    /// <b>Titles come from the shared dictionary first.</b> Set <see cref="titleLocKey"/> and the
    /// tab is translated wherever every other string is, in one place. The inline
    /// <see cref="title"/> is kept as the fallback for a buyer who wants a one-off label without
    /// touching the dictionary — but typing translations per tab, per language, was the only
    /// corner of the project still doing localization by hand.
    /// </summary>
    [System.Serializable]
    public class InventoryCategory
    {
        [Tooltip("Stable id — your own reference; also the tab-label fallback if nothing else is set.")]
        public string id = "category";

        [Tooltip("Localization key for the tab label (ui.inventory.tab.*). Preferred: translated " +
                 "with the rest of the UI. Empty → the inline translations below are used.")]
        public string titleLocKey = "";

        [Tooltip("Inline tab label per language. Only used when no localization key is set.")]
        public LocalizedText title;

        [Tooltip("Item types this tab shows. Empty = show every type.")]
        public ItemType[] allowedTypes;

        [Tooltip("Uncheck to hide this tab without deleting the entry.")]
        public bool enabled = true;

        /// <summary>
        /// Label to draw on the tab: dictionary key, then the inline text, then the id. Loc.T
        /// returns the key itself when there is no translation — that is the miss, and showing
        /// "ui.inventory.tab.food" on a tab is worse than showing "Food".
        /// </summary>
        public string Label
        {
            get
            {
                if (!string.IsNullOrEmpty(titleLocKey))
                {
                    string translated = Loc.T(titleLocKey);
                    if (!string.IsNullOrEmpty(translated) && translated != titleLocKey)
                        return translated;
                }
                return title != null ? title.Get(id) : id;
            }
        }

        /// <summary>True if [item] belongs in this category (empty allowedTypes ≡ any type).</summary>
        public bool Matches(ItemData item)
        {
            if (item == null) return false;
            if (allowedTypes == null || allowedTypes.Length == 0) return true;
            for (int i = 0; i < allowedTypes.Length; i++)
                if (item.type == allowedTypes[i]) return true;
            return false;
        }

        /// <summary>
        /// The tabs a project gets without configuring anything. Filled in by InventoryUI when the
        /// list is left empty, so a fresh scene already sorts the bag instead of showing one
        /// undifferentiated pile — and every entry stays editable afterwards.
        ///
        /// There is no "All" entry here: InventoryUI always puts one in front, and an item that
        /// matches no tab is still reachable there.
        /// </summary>
        public static InventoryCategory[] Defaults() => new[]
        {
            Make("Resources", "ui.inventory.tab.resources", ItemType.Resource),
            Make("Tools",     "ui.inventory.tab.tools",     ItemType.Tool),
            Make("Food",      "ui.inventory.tab.food",      ItemType.Consumable),
            Make("Potions",   "ui.inventory.tab.potions",   ItemType.Potion),
            Make("Books",     "ui.inventory.tab.books",     ItemType.Book),
            Make("Other",     "ui.inventory.tab.other",     ItemType.Misc),
        };

        static InventoryCategory Make(string id, string locKey, params ItemType[] types)
            => new InventoryCategory
            {
                id = id,
                titleLocKey = locKey,
                allowedTypes = types,
                enabled = true,
                title = new LocalizedText(),
            };
    }
}