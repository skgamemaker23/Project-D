using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A module's contribution to the save file.
    ///
    /// THIS IS THE WHOLE POINT OF THE SAVE ARCHITECTURE: Core does not know WHAT it
    /// saves. It asks every registered participant for an opaque string under a string
    /// key, writes the pairs to disk, and hands them back on load. Core never sees
    /// inside a block — no InventoryData field, no List&lt;BuildingData&gt;, no using of
    /// Inventory / Builder / Survival anywhere.
    ///
    /// Consequences that fall out for free:
    ///   • A module isn't installed → it registers no participant → its block is simply
    ///     absent from the file. The file is still valid.
    ///   • A file contains a block whose module is gone (buyer deleted the package) →
    ///     nobody claims that key → it is skipped with a console log, not an exception.
    ///   • Survival (Stage 3) adds a participant and works with ZERO changes to Core.
    ///     That is the test of whether this design is right.
    /// </summary>
    public interface ISaveParticipant
    {
        /// <summary>Module key, e.g. "core" / "inventory" / "builder". Must be unique and stable.</summary>
        string Key { get; }

        /// <summary>
        /// Restore order (ascending). Core = 0, Builder = 10, Inventory = 20 — chest
        /// GameObjects must exist (Builder) before their contents are poured in
        /// (Inventory). Core sorts by this number without knowing who is who.
        /// </summary>
        int Order { get; }

        /// <summary>Schema version of THIS block. Each module versions itself independently.</summary>
        int Version { get; }

        /// <summary>Serialize this module's state to a JSON string. Core treats it as opaque.</summary>
        string Capture();

        /// <summary>Restore from a JSON string previously produced by Capture, with its version.</summary>
        void Restore(string json, int version);
    }

    /// <summary>
    /// The list of participants Core walks on save/load. Participants register
    /// themselves (inverted dependency, exactly like <see cref="InventoryProvider"/>),
    /// so Core never has to reference a module to find it.
    /// </summary>
    public static class SaveRegistry
    {
        private static readonly List<ISaveParticipant> _participants = new List<ISaveParticipant>();

        /// <summary>All registered participants, sorted by Order (ascending).</summary>
        public static IReadOnlyList<ISaveParticipant> Participants
        {
            get
            {
                _participants.Sort((a, b) => a.Order.CompareTo(b.Order));
                return _participants;
            }
        }

        public static void Register(ISaveParticipant p)
        {
            if (p == null || _participants.Contains(p)) return;

            foreach (var existing in _participants)
            {
                if (existing.Key == p.Key)
                {
                    // Two participants claiming the same key would silently overwrite each
                    // other's block. Say so instead of losing data quietly.
                    Debug.LogWarning($"[Save] A participant with key \"{p.Key}\" is already " +
                                     "registered — ignoring the second one. Two save participants " +
                                     "must not share a key.");
                    return;
                }
            }
            _participants.Add(p);
        }

        public static void Unregister(ISaveParticipant p)
        {
            if (p != null) _participants.Remove(p);
        }
    }
}
