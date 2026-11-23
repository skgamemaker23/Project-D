using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Single point through which gameplay systems reach the active player
    /// inventory, decoupled from the concrete <c>PlayerInventory</c>.
    ///
    /// The dependency is INVERTED: <c>PlayerInventory</c> registers itself on
    /// Awake (and unregisters on destroy), so the sample scenes work with zero
    /// setup. A buyer who brings their own inventory calls <see cref="Register"/>
    /// with any <see cref="IInventory"/> instead.
    ///
    /// Core never references <c>PlayerInventory</c>, so Core/Builder compile with
    /// no Inventory module present — <see cref="Current"/> is then simply null and
    /// every consumer already null-checks (Builder builds for free, no crash).
    /// </summary>
    public static class InventoryProvider
    {
        /// <summary>The active inventory, or null if none is registered yet.</summary>
        public static IInventory Current { get; private set; }

        /// <summary>Register the active inventory (PlayerInventory does this itself).</summary>
        public static void Register(IInventory inventory)
        {
            if (Current != null && !ReferenceEquals(Current, inventory))
            {
                // Two inventories in one scene. Silently replacing the first would send every
                // consumer (crafting, building costs, pickup) to the wrong bag, with no error to
                // explain it. Keep the first and say so.
                Debug.LogWarning("[InventoryProvider] An inventory is already registered — there " +
                                 "are two in the scene. Keeping the first; remove the extra one, " +
                                 "or crafting and build costs may read the wrong inventory.",
                                 inventory as Object);
                return;
            }
            Current = inventory;
        }

        /// <summary>Clear the registration (no-op if it isn't the current one).</summary>
        public static void Unregister(IInventory inventory)
        {
            if (Current == inventory) Current = null;
        }
    }
}