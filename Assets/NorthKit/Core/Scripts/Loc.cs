using System.Collections.Generic;

namespace BuilderSystem
{
    /// <summary>
    /// A runtime dictionary of UI strings. Chunks (LocStrings, step 2) register their
    /// key→value pairs by languageId; Loc merges the current language's chunks into one
    /// dictionary and rebuilds it on a language switch. No key → returns the key itself
    /// (a visible miss marker). LocalizationManager's public API is unaffected.
    /// </summary>
    public static class Loc
    {
        // languageId → (key → value), accumulated from every chunk
        static readonly Dictionary<string, Dictionary<string, string>> _byLang = new();
        // the merge for the current language
        static readonly Dictionary<string, string> _active = new();
        static bool _hooked;

        /// <summary>The string for a key in the active language; if missing, the key itself.</summary>
        public static string T(string key) =>
            !string.IsNullOrEmpty(key) && _active.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v)
                ? v : key;

        /// <summary>A chunk contributes its strings for one language (called in step 2).</summary>
        public static void Register(string languageId, IEnumerable<KeyValuePair<string, string>> entries)
        {
            if (string.IsNullOrEmpty(languageId) || entries == null) return;
            if (!_byLang.TryGetValue(languageId, out var map))
                _byLang[languageId] = map = new Dictionary<string, string>();
            foreach (var e in entries)
                if (!string.IsNullOrEmpty(e.Key)) map[e.Key] = e.Value;

            EnsureHooked();
            Rebuild();
        }

        /// <summary>Clear every registered string (before a reload).</summary>
        public static void Clear() { _byLang.Clear(); _active.Clear(); }

        /// <summary>Every language that has registered chunks (id).</summary>
        public static System.Collections.Generic.IEnumerable<string> Languages => _byLang.Keys;

        /// <summary>Rebuild the active dictionary for the current language.</summary>
        public static void Rebuild()
        {
            _active.Clear();
            string lang = LocalizationManager.CurrentLanguageId;
            if (!string.IsNullOrEmpty(lang) && _byLang.TryGetValue(lang, out var map))
                foreach (var kv in map) _active[kv.Key] = kv.Value;
        }

        static void EnsureHooked()
        {
            if (_hooked) return;
            LocalizationManager.OnLanguageChanged += Rebuild;  // language changed → rebuild
            _hooked = true;
        }
    }
}