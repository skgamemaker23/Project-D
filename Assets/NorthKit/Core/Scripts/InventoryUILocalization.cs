using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// An ADAPTER (migration step 4). Used to be a monolith with ~60 string fields.
    /// Now the strings live in LocStrings chunks (by module × language) and are
    /// fetched through <see cref="Loc"/>. Only the language fields (languageId/languageName)
    /// remain here, plus WRAPPER PROPERTIES: each returns Loc.T("key") with an English
    /// fallback, so old windows keep reading loc.workbenchTitle unchanged.
    ///
    /// Assets of this type are still needed in LocalizationManager.languages as the
    /// list of available languages (id + display name). They no longer hold string data.
    /// </summary>

    public class InventoryUILocalization : ScriptableObject
    {
        [Header("Language")]
        [Tooltip("A short, stable language id (\"en\", \"ru\", \"es\", \"de\", \"zh-Hans\"). " +
                 "LocStrings chunks and item translations are matched against it.")]
        public string languageId = "";

        [Tooltip("Display name in the settings dropdown (\"Русский\", \"English\").")]
        public string languageName = "";

        /// <summary>Stable language id: languageId, else derived from the name.</summary>
        public string LanguageId =>
            !string.IsNullOrEmpty(languageId)
                ? languageId
                : (!string.IsNullOrEmpty(languageName)
                    ? languageName.Trim().ToLowerInvariant()
                    : name.Trim().ToLowerInvariant());

        // ── Wrappers: the string = Loc.T(key), else the English fallback ──────────────
        // A local helper: the value from Loc, or the default (if the key/chunk is missing).
        static string V(string key, string fallback)
        {
            string v = Loc.T(key);
            return (string.IsNullOrEmpty(v) || v == key) ? fallback : v;
        }

        /// <summary>Translation by key with a fallback, WITHOUT a localization instance — for
        /// code that has no reference to the asset (e.g. auto-created Demo components like
        /// the pickup toasts). The same path as the wrapper properties: Loc.T(key) → fallback.</summary>
        public static string Tr(string key, string fallback) => V(key, fallback);

        // Main tabs
        public string tabInventory => V("ui.inventory.tab.inventory", "Inventory");
        public string tabBuild => V("ui.inventory.tab.build", "Building");
        public string titleLabel => V("ui.inventory.title", "INVENTORY");

        // Inventory sub-tabs
        public string subTabItems => V("ui.inventory.subtab.items", "Inventory");
        public string subTabPocket => V("ui.inventory.subtab.pocket", "Pocket");
        public string subTabBag => V("ui.inventory.subtab.bag", "Bag");
        public string subTabCraft => V("ui.inventory.subtab.craft", "Crafting");

        // Filter tabs
        public string tabAll => V("ui.inventory.filter.all", "All");
        public string sortButton => V("ui.inventory.sort", "Sort");

        // Items list sections
        public string sectionEquipped => V("ui.inventory.section.equipped", "In hands");
        public string sectionPocket => V("ui.inventory.section.pocket", "Pocket");
        public string sectionBag => V("ui.inventory.section.bag", "Bag");

        // Inventory labels
        public string equippedPrefix => V("ui.inventory.equipped_prefix", "In hands: ");
        public string equippedNone => V("ui.inventory.equipped_none", "\u2014");
        public string autoPickupOn => V("ui.inventory.autopickup_on", "Auto-pickup: ON");
        public string autoPickupOff => V("ui.inventory.autopickup_off", "Auto-pickup: OFF");
        public string weightFormat => V("ui.inventory.weight_format", "{0:F1} / {1:F1} kg");

        // Build tab
        public string craftTabName => V("ui.inventory.craft_tab", "Tools");
        public string noHammerMsg => V("ui.build.no_hammer", "Equip a hammer to build.");

        // Context menu
        public string ctxEquip => V("ui.ctx.equip", "Equip");
        public string ctxUnequip => V("ui.ctx.unequip", "Unequip");
        public string ctxToggleTorch => V("ui.ctx.toggle_torch", "Toggle torch");
        public string ctxToBag => V("ui.ctx.to_bag", "To bag");
        public string ctxToPocket => V("ui.ctx.to_pocket", "To pocket");
        public string ctxSplit => V("ui.ctx.split", "Split");
        public string ctxDropOne => V("ui.ctx.drop_one", "Drop 1");
        public string ctxDropAll => V("ui.ctx.drop_all", "Drop all  x{0}");
        public string ctxCraft => V("ui.ctx.craft", "Craft");
        public string ctxDisassemble => V("ui.ctx.disassemble", "Disassemble");
        public string ctxMoveToInventory => V("ui.ctx.move", "Move");
        public string ctxMoveToStorage => V("ui.ctx.move_to_storage", "Move to storage");

        // Split slider
        public string splitTitle => V("ui.split.title", "Split stack");
        public string splitConfirm => V("ui.split.confirm", "Confirm");
        public string splitCancel => V("ui.split.cancel", "Cancel");

        // Craft tooltip
        public string craftHeader => V("ui.craft.header", "{0}  x{1}");
        public string craftWindowTitle => V("ui.craft.window_title", "Crafting");
        public string craftButton => V("ui.craft.button", "Craft");
        public string storageWindowTitle => V("ui.storage.title", "Storage");
        public string takeAll => V("ui.storage.take_all", "Take All");

        // Interaction hints
        public string interactOpen => V("ui.interact.open", "Open");
        public string interactUse => V("ui.interact.use", "Use");
        public string harvestPrompt => V("ui.interact.harvest", "Harvest");

        // Workbench
        public string workbenchTitle => V("ui.workbench.title", "WORKBENCH CATALOG");
        public string workbenchCatalog => V("ui.workbench.catalog", "CRAFTABLE ITEMS");
        public string workbenchSelected => V("ui.workbench.selected", "SELECTED");
        public string workbenchRequired => V("ui.workbench.required", "REQUIRED");
        public string workbenchSearch => V("ui.workbench.search", "Search components, tools, kits...");
        public string workbenchFooter => V("ui.workbench.footer", "Catalog mode");
        public string workbenchBulkFmt => V("ui.workbench.bulk_fmt", "CRAFT \u00d7{0}");
        public string workbenchCraftTimeFmt => V("ui.workbench.craft_time_fmt", "Craft time: {0:0.#} sec");
        public string inventoryFull => V("ui.inventory.full", "Inventory full");

        // Pickup hint
        public string pickupManual => V("ui.pickup.manual", "{0}  \u2014  pick up  [{1}]");
        public string pickupAuto => V("ui.pickup.auto", "[{0}]");

        // Pickup / spend toasts (floating feed)
        public string pickupAdded => V("ui.pickup.added", "Added: {0} \u00d7{1}");
        public string pickupRemoved => V("ui.pickup.removed", "Removed: {0} \u00d7{1}");

        // Building HUD
        public string buildHudLine1 => V("ui.build.hud_line1", "[BUILD] {0}{1}");
        public string buildSnapLabel => V("ui.build.snap_label", "  [SNAP]");
        public string buildHudLine2 => V("ui.build.hud_line2", "R=rotate  Ctrl+R=back  V=snap  MMB=demolish");

        // Build window
        public string buildWindowTitle => V("ui.build.window_title", "BUILDING");
        public string buildCategoryFallback => V("ui.build.category_fallback", "Category {0}");

        // Settings window
        public string settingsTitle => V("ui.settings.title", "Settings");
        public string settingsApply => V("ui.settings.apply", "Apply");
        public string settingsLanguageTab => V("ui.settings.language", "Language");
        public string settingsNoLanguages => V("ui.settings.no_languages", "No languages configured (LocalizationManager).");
        public string settingsTabGameplay => V("ui.settings.tab.gameplay", "Gameplay");
        public string settingsHarvestYield => V("ui.settings.harvest_yield", "Harvest yield");
        public string settingsSkin => V("ui.settings.skin", "Interface skin");
        public string settingsGroupGame => V("ui.settings.group.game", "Game");
        public string settingsGroupInterface => V("ui.settings.group.interface", "Interface");
        public string settingsGroupSystem => V("ui.settings.group.system", "System");

        // Survival settings tab (garden)
        public string settingsTabInterface => V("ui.settings.tab.interface", "Interface");
        public string settingsHarvestYieldHint => V("ui.settings.harvest_yield_hint", "Multiplier on gathered resources.");
        public string settingsTabSurvival => V("ui.settings.tab.survival", "Survival");
        public string settingsGardenSection => V("ui.settings.garden", "Garden");
        public string settingsCropYield => V("ui.settings.crop_yield", "Crop yield");
        public string settingsCropYieldHint => V("ui.settings.crop_yield_hint", "Multiplier on everything a bed produces.");
        public string settingsSeedChance => V("ui.settings.seed_chance", "Seed return chance");
        public string settingsSeedChanceHint => V("ui.settings.seed_chance_hint", "Chance a harvest also returns a seed.");
        public string settingsGrowthSpeed => V("ui.settings.growth_speed", "Growth speed");
        public string settingsGrowthSpeedHint => V("ui.settings.growth_speed_hint", "Higher grows crops faster.");
        public string settingsWaterCost => V("ui.settings.water_cost", "Watering cost");
        public string settingsWaterCostHint => V("ui.settings.water_cost_hint", "Water spent to water the whole bed at once.");
        public string settingsDebugSection => V("ui.settings.debug", "Debug");
        public string settingsSkipIngredients => V("ui.settings.skip_ingredients", "Cook without ingredients");
        public string settingsSkipIngredientsHint => V("ui.settings.skip_ingredients_hint", "Stations craft even without the required items. Debug.");

        // Saves
        public string settingsTabSaves => V("ui.settings.tab.saves", "Saves");
        public string saveSlot => V("ui.save.slot", "Slot");
        public string saveEmpty => V("ui.save.empty", "Empty");
        public string saveSave => V("ui.save.save", "Save");
        public string saveLoad => V("ui.save.load", "Load");
        public string saveOverwriteConfirm => V("ui.save.overwrite_confirm", "Overwrite?");
        public string saveDeleteConfirm => V("ui.save.delete_confirm", "Delete?");
        public string craftNotEnough => V("ui.craft.not_enough", "Not enough materials");
        public string saveYes => V("ui.save.yes", "Yes");
        public string saveNo => V("ui.save.no", "No");

        // Settings — building
        public string settingsTabBuilding => V("ui.settings.tab.building", "Building");
        public string settingsSkipHammer => V("ui.settings.skip_hammer", "Build without hammer");
        public string settingsSkipResource => V("ui.settings.skip_resource", "Build without resources");
        public string settingsOn => V("ui.settings.on", "ON");
        public string settingsOff => V("ui.settings.off", "OFF");
    }
}