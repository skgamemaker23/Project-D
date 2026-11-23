using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A component that carries a stable, persistent identity for its GameObject.
    ///
    /// Implemented by <c>Hittable</c> (Core), <c>BuildingPiece</c> (Builder) and
    /// <c>StorageChest</c> (Inventory) — i.e. by components that are ALREADY on the
    /// objects that need saving. No extra "PersistentId" script has to be dropped on
    /// anything by hand: the id rides along with a component that is there anyway.
    ///
    /// Several ISaveIdentified components can sit on ONE GameObject (a chest that is
    /// also a building piece and also hittable). They must all agree on the same id —
    /// see <see cref="SaveIdUtil.AssignAll"/>. That is what lets Builder stamp an id
    /// onto a chest it spawns without ever naming the Inventory type: it assigns
    /// through this interface, which lives in Core.
    /// </summary>
    public interface ISaveIdentified
    {
        /// <summary>Stable id of this object, or "" if never assigned.</summary>
        string SaveId { get; }

        /// <summary>Overwrite the id (used when restoring a saved object).</summary>
        void SetSaveId(string id);
    }

    /// <summary>
    /// The id itself: a serialized GUID string. Embed as a field in any component
    /// that implements <see cref="ISaveIdentified"/>:
    ///
    ///   [HideInInspector, SerializeField] SaveId _saveId;
    ///   public string SaveId => _saveId.Value;
    ///   public void SetSaveId(string id) => _saveId.Assign(id);
    ///   void OnValidate() { _saveId.EnsureAssigned(); }
    ///
    /// Scene objects (trees, rocks, hand-placed chests) get their id automatically
    /// the first time OnValidate runs in the editor — it is then baked into the scene
    /// file and survives forever. Objects spawned at runtime (built pieces) get a
    /// FRESH id from <see cref="SaveIdUtil.RegenerateAll"/>, because otherwise every
    /// wall would inherit the prefab's id.
    /// </summary>
    [System.Serializable]
    public struct SaveId
    {
        [SerializeField] private string guid;

        /// <summary>The id string ("" if unassigned).</summary>
        public string Value => guid ?? string.Empty;

        public bool IsAssigned => !string.IsNullOrEmpty(guid);

        /// <summary>Assign a fresh id only if there isn't one. Never overwrites.</summary>
        public void EnsureAssigned()
        {
            if (string.IsNullOrEmpty(guid)) guid = NewGuid();
        }

        /// <summary>Force a specific id (restoring a saved object).</summary>
        public void Assign(string id) => guid = id ?? string.Empty;

        /// <summary>Force a brand-new id (a runtime-spawned copy of a prefab).</summary>
        public void Regenerate() => guid = NewGuid();

        public static string NewGuid() => System.Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// Works on a GameObject's ISaveIdentified components as a group, so callers never
    /// need to know WHICH components carry the id (Builder must not name StorageChest).
    /// </summary>
    public static class SaveIdUtil
    {
        /// <summary>The object's id, taken from the first assigned ISaveIdentified; "" if none.</summary>
        public static string Resolve(GameObject go)
        {
            if (go == null) return string.Empty;
            foreach (var c in go.GetComponents<ISaveIdentified>())
            {
                if (c != null && !string.IsNullOrEmpty(c.SaveId)) return c.SaveId;
            }
            return string.Empty;
        }

        /// <summary>Stamp the SAME id onto every ISaveIdentified component of the object.</summary>
        public static void AssignAll(GameObject go, string id)
        {
            if (go == null || string.IsNullOrEmpty(id)) return;
            foreach (var c in go.GetComponents<ISaveIdentified>())
                c?.SetSaveId(id);
        }

        /// <summary>
        /// Give the object a brand-new id, shared by all its ISaveIdentified components.
        /// Called right after Instantiate, so runtime copies don't all share the prefab's id.
        /// </summary>
        public static string RegenerateAll(GameObject go)
        {
            string id = SaveId.NewGuid();
            AssignAll(go, id);
            return id;
        }
    }
}
