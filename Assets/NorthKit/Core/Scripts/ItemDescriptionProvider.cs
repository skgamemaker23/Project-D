using System.Collections.Generic;

namespace BuilderSystem
{
    /// <summary>
    /// One extra line of description a layer can add to an item — "what eating this gives you",
    /// supplied by Survival, shown by the inventory tooltip.
    ///
    /// <b>Why this indirection.</b> The tooltip lives in Inventory and the effect data lives in
    /// Survival, and a peer may not reference another peer. So Core owns this contract, Survival
    /// registers a provider, and the tooltip asks Core. Without Survival nothing registers and the
    /// tooltip simply shows no effect lines — the same inverted dependency as InventoryProvider
    /// and ItemUseRegistry.
    /// </summary>
    public interface IItemDescriptionProvider
    {
        /// <summary>Extra lines for [item], or an empty list. Never null.</summary>
        IReadOnlyList<string> DescribeItem(ItemData item);
    }

    /// <summary>The single point the inventory asks for layer-supplied item description lines.</summary>
    public static class ItemDescriptionRegistry
    {
        static IItemDescriptionProvider _provider;

        public static void Register(IItemDescriptionProvider provider) => _provider = provider;

        public static void Unregister(IItemDescriptionProvider provider)
        {
            if (ReferenceEquals(_provider, provider)) _provider = null;
        }

        /// <summary>Description lines for [item] from whatever layer provides them, else empty.</summary>
        public static IReadOnlyList<string> Describe(ItemData item)
        {
            if (_provider == null || item == null) return System.Array.Empty<string>();
            return _provider.DescribeItem(item) ?? System.Array.Empty<string>();
        }
    }
}
