using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Authoring asset that lists every <see cref="ItemData"/> the game knows about and builds a
    /// fast id → item lookup for the runtime. Saves store items by their stable string
    /// <see cref="ItemData.id"/>; on load the <see cref="ItemRegistry"/> resolves those ids back
    /// to the assets through this database.
    ///
    /// Fill the list with the inspector "Scan project for items" button (auto-collects all
    /// ItemData assets) or by hand. A buyer keeps one database and re-scans after adding items —
    /// no Resources folder and no external dependencies required.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ItemDatabase",
        menuName = "NorthKit/Core/Data/Item Database")]
    public class ItemDatabase : ScriptableObject
    {
        [Tooltip("Every item known to the registry. Use the inspector 'Scan project for " +
                 "items' button to auto-fill, or edit the list by hand.")]
        public List<ItemData> items = new List<ItemData>();

        Dictionary<string, ItemData> _byId;

        /// <summary>(Re)builds the id → item lookup. Called lazily and on Initialize.</summary>
        public void Build()
        {
            _byId = new Dictionary<string, ItemData>();
            if (items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                // Last entry wins on a duplicate id; the editor scan flags duplicates.
                _byId[item.id] = item;
            }
        }

        /// <summary>Returns the item for an id, or null if unknown.</summary>
        public ItemData Resolve(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null) Build();
            return _byId.TryGetValue(id, out var item) ? item : null;
        }
    }

    /// <summary>
    /// Neutral, layer-agnostic access point that turns a stable item id into an
    /// <see cref="ItemData"/> and back. The save system writes ids; on load it asks the registry
    /// to resolve them. One active source (an <see cref="ItemDatabase"/>) set once at startup via
    /// <see cref="Initialize"/>. A buyer can swap the database (e.g. a per-level item set) by
    /// calling Initialize with their own database; nothing else changes.
    /// </summary>
    public static class ItemRegistry
    {
        static ItemDatabase _active;

        /// <summary>True once a database has been registered.</summary>
        public static bool IsReady => _active != null;

        /// <summary>Registers the active database and builds its lookup. Call once at startup.</summary>
        public static void Initialize(ItemDatabase database)
        {
            _active = database;
            if (_active != null) _active.Build();
        }

        /// <summary>Item for the given id, or null if no database is set / id is unknown.</summary>
        public static ItemData Resolve(string id) => _active != null ? _active.Resolve(id) : null;

        /// <summary>Stable id for an item (its <see cref="ItemData.id"/>), or null.</summary>
        public static string GetId(ItemData item) => item != null ? item.id : null;
    }
}
