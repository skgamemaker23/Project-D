namespace BuilderSystem
{
    /// <summary>
    /// A Core overload gate (an inversion, like <see cref="SprintGate"/>). The source is the inventory
    /// (<see cref="PlayerInventory.UpdateLoadGate"/> feeds weight facts in here), the consumers are
    /// movement controllers (which read the multiplier/block).
    ///
    /// Why a gate instead of a direct call: overload speed and blocking are needed in EVERY scene
    /// (inventory / builder / survival), while weight lives in Core. The gate keeps weight unaware of
    /// sprinting/stamina: the inventory only sets numbers, controllers read them — no
    /// Core→Survival edge. Stamina (Survival only) separately reads PlayerInventory.WeightRatio.
    /// </summary>
    public static class LoadGate
    {
        /// <summary>Movement speed multiplier: 1 — normal, &lt;1 — overloaded, 0 — blocked.</summary>
        public static float MoveSpeedMultiplier = 1f;

        /// <summary>Movement is fully blocked (weight at the absolute cap).</summary>
        public static bool MovementBlocked = false;

        /// <summary>Reset to "unloaded" — for scenes with no inventory.</summary>
        public static void Reset()
        {
            MoveSpeedMultiplier = 1f;
            MovementBlocked = false;
        }
    }
}