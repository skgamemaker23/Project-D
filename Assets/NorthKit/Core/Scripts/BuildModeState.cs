namespace BuilderSystem
{
    /// <summary>
    /// Core mirror of "is build mode active", so non-build modules (e.g. the
    /// Inventory pickup system) can react to building without referencing the
    /// Builder module. BuildingSystem is the only writer; everyone else reads.
    /// </summary>
    public static class BuildModeState
    {
        public static bool Active;

        /// <summary>True while the build parts menu (BuildWindow) is open.</summary>
        public static bool MenuOpen;

        /// <summary>
        /// Set by the inventory when its toggle (Tab) is pressed while the build
        /// menu is open: the menu consumes it and closes, instead of the inventory
        /// opening underneath. BuildWindow clears it. Routed through Core so the
        /// Inventory layer never references the Builder layer.
        /// </summary>
        public static bool CloseMenuRequested;
    }
}