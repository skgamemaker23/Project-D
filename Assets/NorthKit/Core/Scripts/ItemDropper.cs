namespace BuilderSystem
{
    /// <summary>
    /// The optional "spill an item into the world" capability.
    ///
    /// Deliberately NOT part of <see cref="IInventory"/>: dropping into the world needs a world
    /// item prefab and a pickup-immunity window — concerns a plain bag has no business knowing
    /// about. Forcing them onto the inventory contract would make every buyer who brings their own
    /// inventory implement world-spawning they may not want, and would break the contract for
    /// buyers who already implement it.
    ///
    /// So it is a separate, OPTIONAL capability, registered through the same provider pattern as
    /// <see cref="InventoryProvider"/>. Callers use <c>ItemDropperProvider.Current?.Drop(...)</c>:
    /// a project that can drop (the sample <c>PlayerInventory</c> does) drops; a project that
    /// can't simply does nothing — no crash, no compile-time obligation.
    /// </summary>
    public interface IItemDropper
    {
        /// <summary>Spawn [amount] of [item] in the world near the player (e.g. inventory overflow).</summary>
        void Drop(ItemData item, int amount);
    }

    /// <summary>
    /// Single point through which Core/Builder systems reach the active world-drop implementation,
    /// decoupled from the concrete <c>PlayerInventory</c> (same inverted dependency as
    /// <see cref="InventoryProvider"/>: the implementation registers itself on Awake).
    ///
    /// <see cref="Current"/> is null when nothing is registered, and every consumer is expected to
    /// null-check (<c>Current?.Drop(...)</c>) — dropping is a nice-to-have, never a requirement.
    /// </summary>
    public static class ItemDropperProvider
    {
        /// <summary>The active dropper, or null if none is registered (dropping is then a no-op).</summary>
        public static IItemDropper Current { get; private set; }

        /// <summary>Register the active dropper (PlayerInventory does this itself).</summary>
        public static void Register(IItemDropper dropper)
        {
            if (Current != null && !ReferenceEquals(Current, dropper))
            {
                UnityEngine.Debug.LogWarning(
                    "[ItemDropperProvider] A dropper is already registered — there are two in the " +
                    "scene. Keeping the first; remove the extra one.",
                    dropper as UnityEngine.Object);
                return;
            }
            Current = dropper;
        }

        /// <summary>Clear the registration (no-op if it isn't the current one).</summary>
        public static void Unregister(IItemDropper dropper)
        {
            if (Current == dropper) Current = null;
        }
    }
}