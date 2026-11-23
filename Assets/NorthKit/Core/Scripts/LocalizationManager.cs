using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Core, layer-neutral language manager. The single source of truth for the active language.
    /// The list of available languages is BUILT FROM LocStrings CHUNKS (by their languageId) —
    /// the buyer adds a language just by dropping chunks into Resources/Localization/.
    ///
    /// The public API (Current / CurrentLanguageId / SetLanguage / NextLanguage /
    /// OnLanguageChanged / CurrentIndex / LanguageCount / DisplayName) has NOT changed.
    /// Current returns a lightweight runtime adapter for the active language; its
    /// strings come from Loc for the current language.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    public class LocalizationManager : MonoBehaviour
    {
        const string PrefKey = "BuilderSystem.LanguageId";

        public static LocalizationManager Instance { get; private set; }

        [Tooltip("Default language index (in the built list), if nothing is saved " +
                 "and the system language isn't available.")]
        public int defaultLanguage = 0;

        // The built list of language ids (from LocStrings chunks).
        List<string> _languageIds = new List<string>();

        // The active language's runtime adapter (recreated on change).
        InventoryUILocalization _activeAdapter;

        // Dropdown order: large audiences first, then the rest alphabetically.
        static readonly string[] PreferredOrder = { "en", "ru", "es", "de", "zh-Hans", "pt-BR", "fr", "ja" };

        public int CurrentIndex { get; private set; }

        public int LanguageCount => _languageIds != null ? _languageIds.Count : 0;

        /// <summary>The active language as InventoryUILocalization (an adapter to Loc). null if there are no languages.</summary>
        public InventoryUILocalization Active
        {
            get
            {
                if (_languageIds == null || _languageIds.Count == 0) return null;
                string id = _languageIds[Mathf.Clamp(CurrentIndex, 0, _languageIds.Count - 1)];
                if (_activeAdapter == null || _activeAdapter.LanguageId != id)
                {
                    DestroyAdapter();
                    _activeAdapter = ScriptableObject.CreateInstance<InventoryUILocalization>();
                    _activeAdapter.languageId = id;
                    _activeAdapter.name = "Lang_" + id;
                }
                return _activeAdapter;
            }
        }

        public static InventoryUILocalization Current => Instance != null ? Instance.Active : null;

        /// <summary>The active language id ("en"/"ru"/...). LocalizedText checks its translations against it.</summary>
        public static string CurrentLanguageId =>
            Instance != null && Instance._languageIds.Count > 0
                ? Instance._languageIds[Mathf.Clamp(Instance.CurrentIndex, 0, Instance._languageIds.Count - 1)]
                : null;

        /// <summary>Raised AFTER the language changes. Subscribers re-read their strings.</summary>
        public static event System.Action OnLanguageChanged;

        /// <summary>Dropdown label: the built-in display name for the id, else the id itself.</summary>
        public string DisplayName(int i)
        {
            if (_languageIds == null || i < 0 || i >= _languageIds.Count) return "—";
            return BuiltInName(_languageIds[i]);
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            RebuildLanguageList();
            CurrentIndex = ResolveStartIndex();
            Loc.Rebuild();   // build the active dictionary for the chosen language
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroyAdapter();
        }

        /// <summary>Builds the language list from LocStrings chunks, in the preferred order.</summary>
        void RebuildLanguageList()
        {
            LocStringsLoader.LoadAll();   // ensure the chunks are loaded into Loc

            var ids = new HashSet<string>();
            foreach (var id in Loc.Languages)
                if (!string.IsNullOrEmpty(id)) ids.Add(id);

            _languageIds = ids
                .OrderBy(id =>
                {
                    int idx = System.Array.IndexOf(PreferredOrder, id);
                    return idx < 0 ? int.MaxValue : idx;
                })
                .ThenBy(id => id)
                .ToList();
        }

        /// <summary>Switches language by index; saves it and raises OnLanguageChanged if it changed.</summary>
        public void SetLanguage(int index)
        {
            if (_languageIds == null || index < 0 || index >= _languageIds.Count) return;
            if (index == CurrentIndex) return;
            CurrentIndex = index;
            Persist();
            Loc.Rebuild();                 // strings ready BEFORE notifying subscribers
            OnLanguageChanged?.Invoke();
        }

        /// <summary>Next language (cycles around).</summary>
        public void NextLanguage()
        {
            if (LanguageCount <= 1) return;
            SetLanguage((CurrentIndex + 1) % LanguageCount);
        }

        int ResolveStartIndex()
        {
            if (LanguageCount == 0) return 0;

            if (PlayerPrefs.HasKey(PrefKey))
            {
                int saved = IndexOfLanguageId(PlayerPrefs.GetString(PrefKey));
                if (saved >= 0) return saved;
            }

            int guessed = GuessSystemLanguageIndex();
            if (guessed >= 0) return guessed;

            return Mathf.Clamp(defaultLanguage, 0, LanguageCount - 1);
        }

        int IndexOfLanguageId(string id)
        {
            if (string.IsNullOrEmpty(id) || _languageIds == null) return -1;
            for (int i = 0; i < _languageIds.Count; i++)
                if (_languageIds[i] == id) return i;
            return -1;
        }

        int GuessSystemLanguageIndex()
        {
            string code = Application.systemLanguage switch
            {
                SystemLanguage.Russian => "ru",
                SystemLanguage.Spanish => "es",
                SystemLanguage.English => "en",
                SystemLanguage.German => "de",
                SystemLanguage.ChineseSimplified => "zh-Hans",
                _ => null,
            };
            return code != null ? IndexOfLanguageId(code) : -1;
        }

        static string BuiltInName(string id) => id switch
        {
            "en" => "English",
            "ru" => "Русский",
            "es" => "Español",
            "de" => "Deutsch",
            "zh-Hans" => "简体中文",
            "pt-BR" => "Português (BR)",
            "fr" => "Français",
            "ja" => "日本語",
            _ => id,
        };

        void Persist()
        {
            string id = CurrentLanguageId;
            if (string.IsNullOrEmpty(id)) return;
            PlayerPrefs.SetString(PrefKey, id);
            PlayerPrefs.Save();
        }

        void DestroyAdapter()
        {
            if (_activeAdapter == null) return;
            if (Application.isPlaying) Destroy(_activeAdapter);
            else DestroyImmediate(_activeAdapter);
            _activeAdapter = null;
        }
    }
}