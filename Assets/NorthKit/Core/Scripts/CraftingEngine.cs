using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Neutral crafting mechanic in Core: checks ingredients, deducts them, and grants the
    /// result — all through the <see cref="IInventory"/> contract, so it works with
    /// PlayerInventory or any buyer inventory, from any layer (hand-craft in Inventory,
    /// workbench/station in Builder, cooking in Survival). Instant crafting uses
    /// <see cref="TryCraft"/>; station-style crafting (deduct at start, grant on completion)
    /// composes <see cref="CanCraft"/> + <see cref="DeductCosts"/> + <see cref="GrantResult"/>.
    /// </summary>
    public static class CraftingEngine
    {
        /// <summary>True if the recipe is unlocked and the inventory holds every material cost.</summary>
        public static bool CanCraft(CraftRecipe recipe, IInventory inventory)
            => CanCraft(recipe, inventory, 1);

        /// <summary>
        /// True if the recipe is unlocked and the inventory holds every material cost
        /// <paramref name="batches"/> times over.
        /// </summary>
        public static bool CanCraft(CraftRecipe recipe, IInventory inventory, int batches)
        {
            if (recipe == null || recipe.result == null || inventory == null) return false;
            if (batches <= 0) return false;
            if (!recipe.IsUnlocked) return false;

            if (recipe.costs != null)
                foreach (var c in recipe.costs)
                {
                    if (c == null || c.material == null) continue;
                    if (inventory.CountOf(c.material) < c.amount * batches) return false;
                }
            return true;
        }

        /// <summary>Removes all material costs from the inventory (no checks — call after CanCraft).</summary>
        public static void DeductCosts(CraftRecipe recipe, IInventory inventory)
            => DeductCosts(recipe, inventory, 1);

        /// <summary>Removes material costs ×[batches] (no checks — call after CanCraft).</summary>
        public static void DeductCosts(CraftRecipe recipe, IInventory inventory, int batches)
        {
            if (recipe == null || recipe.costs == null || inventory == null || batches <= 0) return;
            foreach (var c in recipe.costs)
                if (c != null && c.material != null && c.amount > 0)
                    inventory.TryRemove(c.material, c.amount * batches);
        }

        /// <summary>Refunds material costs ×[batches]. Used when the result can't be stored.</summary>
        public static void RefundCosts(CraftRecipe recipe, IInventory inventory, int batches)
        {
            if (recipe == null || recipe.costs == null || inventory == null || batches <= 0) return;
            foreach (var c in recipe.costs)
                if (c != null && c.material != null && c.amount > 0)
                    inventory.TryAdd(c.material, c.amount * batches);
        }

        /// <summary>Adds the recipe result to the inventory. Returns false if it couldn't be stored.</summary>
        public static bool GrantResult(CraftRecipe recipe, IInventory inventory)
            => GrantResult(recipe, inventory, 1);

        /// <summary>Adds result ×[batches] to the inventory. False if it couldn't be stored.</summary>
        public static bool GrantResult(CraftRecipe recipe, IInventory inventory, int batches)
        {
            if (recipe == null || recipe.result == null || inventory == null || batches <= 0) return false;

            bool mainStored = inventory.TryAdd(recipe.result, Mathf.Max(1, recipe.resultCount) * batches);

            // A byproduct (e.g. salt from seawater) — granted alongside the main result. We add
            // "as much as fits", WITHOUT rolling back the craft over it: success is decided by the MAIN result.
            // Otherwise processing would stall just because the salt slot is full.
            if (recipe.byproduct != null)
                inventory.TryAdd(recipe.byproduct, Mathf.Max(1, recipe.byproductCount) * batches);

            return mainStored;
        }

        /// <summary>
        /// Instant craft of ONE batch. Kept as-is so existing callers are untouched.
        /// </summary>
        public static bool TryCraft(CraftRecipe recipe, IInventory inventory)
            => TryCraft(recipe, inventory, 1);

        /// <summary>
        /// Instant craft of [batches] batches: deducts costs ×N and grants the result ×N,
        /// atomically. Returns false and changes nothing if <see cref="CanCraft"/> is false;
        /// if the result can't be stored, the deducted materials are refunded IN FULL so
        /// nothing is lost. Raises <see cref="GameEvents.ItemCrafted"/> once, with the total.
        ///
        /// <para><b>Why this overload exists.</b> The workbench used to do its own TryRemove /
        /// TryAdd loop, precisely because the engine had no batch form. Craft logic then lived in
        /// two places, and a fix to the engine never reached the workbench. This is the one
        /// implementation — hand-craft, workbench, and (later) Survival stations all call it.</para>
        /// </summary>
        public static bool TryCraft(CraftRecipe recipe, IInventory inventory, int batches)
        {
            if (batches <= 0) return false;
            if (!CanCraft(recipe, inventory, batches)) return false;

            DeductCosts(recipe, inventory, batches);

            if (!GrantResult(recipe, inventory, batches))
            {
                // Bag is full / overweight — put every material back. A craft that fails must
                // never cost the player anything.
                RefundCosts(recipe, inventory, batches);
                return false;
            }

            GameEvents.RaiseItemCrafted(recipe.result, Mathf.Max(1, recipe.resultCount) * batches);
            return true;
        }

        /// <summary>
        /// Seconds one craft of this recipe takes.
        ///
        /// The recipe owns the time; a station may only make it faster or slower via
        /// <paramref name="speedMultiplier"/> — it does not overwrite it. That way a simple nail
        /// and a complex tool don't take the same time just because they share a bench.
        ///
        /// <paramref name="fallbackSeconds"/> is used when the recipe leaves craftSeconds at 0.
        /// </summary>
        public static float CraftSeconds(CraftRecipe recipe, float fallbackSeconds, float speedMultiplier = 1f)
        {
            if (recipe == null) return Mathf.Max(0f, fallbackSeconds);

            float seconds = recipe.craftSeconds > 0f ? recipe.craftSeconds : Mathf.Max(0f, fallbackSeconds);
            float mult = speedMultiplier > 0f ? speedMultiplier : 1f;
            return Mathf.Max(0f, seconds / mult);
        }
    }
}