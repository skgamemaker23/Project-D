using System.IO;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// WHERE the save file is stored. Collecting the state (SaveSystem) is deliberately
    /// separate from writing it (this): the engine gathers, the provider persists.
    ///
    /// A buyer who wants Steam Cloud / their own backend implements this interface and
    /// assigns it via <c>SaveSystem.SetProvider</c> — no other code changes.
    /// </summary>
    public interface ISaveProvider
    {
        /// <summary>Persist [contents] under [slot]. Return false on failure (already logged).</summary>
        bool Write(string slot, string contents);

        /// <summary>Read the contents of [slot]. Returns null if the slot doesn't exist.</summary>
        string Read(string slot);

        /// <summary>True if [slot] exists.</summary>
        bool Exists(string slot);

        /// <summary>Delete [slot]. No-op if it doesn't exist.</summary>
        void Delete(string slot);

        /// <summary>
        /// Every slot that currently exists, in no particular order.
        ///
        /// A save UI cannot exist without this: to draw "Slot 1 / Slot 2 / Slot 3" it has to
        /// know which of them are actually there. Read/Exists only answer about a slot you
        /// already know the name of.
        /// </summary>
        System.Collections.Generic.IEnumerable<string> ListSlots();
    }

    /// <summary>
    /// The header of a save file: enough to draw a slot in a menu, without loading the game.
    /// </summary>
    public struct SaveInfo
    {
        /// <summary>Slot name.</summary>
        public string slot;

        /// <summary>File-format version this slot was written with.</summary>
        public int version;

        /// <summary>When it was saved (Unix seconds, UTC). 0 if unknown.</summary>
        public long savedAtUnix;

        /// <summary>Module keys present in the file ("core", "builder", ...). Handy for debugging.</summary>
        public string[] blockKeys;

        /// <summary>Local time of the save, for display.</summary>
        public System.DateTime SavedAtLocal =>
            System.DateTimeOffset.FromUnixTimeSeconds(savedAtUnix).LocalDateTime;
    }

    /// <summary>
    /// Default provider: one JSON file per slot under Application.persistentDataPath.
    /// </summary>
    public class JsonFileSaveProvider : ISaveProvider
    {
        private readonly string _folder;
        private readonly string _extension;

        public JsonFileSaveProvider(string subFolder = "Saves", string extension = ".json")
        {
            _folder = Path.Combine(Application.persistentDataPath, subFolder);
            _extension = extension;
        }

        /// <summary>Full path of a slot's file (public so a buyer can point users at it).</summary>
        public string PathFor(string slot)
            => Path.Combine(_folder, SanitizeSlot(slot) + _extension);

        public bool Write(string slot, string contents)
        {
            try
            {
                Directory.CreateDirectory(_folder);
                File.WriteAllText(PathFor(slot), contents);
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Save] Could not write slot \"{slot}\": {e.Message}");
                return false;
            }
        }

        public string Read(string slot)
        {
            try
            {
                string path = PathFor(slot);
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Save] Could not read slot \"{slot}\": {e.Message}");
                return null;
            }
        }

        public bool Exists(string slot) => File.Exists(PathFor(slot));

        public void Delete(string slot)
        {
            try
            {
                string path = PathFor(slot);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Save] Could not delete slot \"{slot}\": {e.Message}");
            }
        }

        public System.Collections.Generic.IEnumerable<string> ListSlots()
        {
            var slots = new System.Collections.Generic.List<string>();
            try
            {
                if (!Directory.Exists(_folder)) return slots;
                foreach (string path in Directory.GetFiles(_folder, "*" + _extension))
                    slots.Add(Path.GetFileNameWithoutExtension(path));
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Save] Could not list slots: {e.Message}");
            }
            return slots;
        }

        /// <summary>Keeps a slot name usable as a file name (no path escapes).</summary>
        private static string SanitizeSlot(string slot)
        {
            if (string.IsNullOrWhiteSpace(slot)) return "save";
            var sb = new System.Text.StringBuilder(slot.Length);
            foreach (char c in slot)
                sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            return sb.ToString();
        }
    }
}