namespace BuilderSystem
{
    /// <summary>
    /// Core flag raised while a blocking modal window (e.g. the settings window) is open.
    ///
    /// Windows that process their OWN pointer input outside the EventSystem — the inventory
    /// reads raw mouse for drag / split-carry — must check this and stand down. The modal's
    /// dimmer only blocks EventSystem raycasts; raw Input reads slip "through" it otherwise,
    /// so clicks land on the inventory under the settings window.
    ///
    /// Distinct from <see cref="UIInputGate"/>.Block (which a window raises for ITSELF to
    /// suppress gameplay): UIModalGate means "even open windows should stop reacting".
    /// </summary>
    public static class UIModalGate
    {
        public static bool Open;
    }
}
