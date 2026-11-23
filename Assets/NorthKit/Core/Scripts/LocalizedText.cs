using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A piece of authorable text with optional per-language overrides that live RIGHT ON
    /// the asset (item, building piece, ...). There are no separate key tables to maintain:
    /// the asset's own field is the default/fallback, and this list overrides it per language.
    ///
    /// The active language comes from <see cref="LocalizationManager"/> (asset-based and open:
    /// a buyer adds a language by creating a new localization asset, no code). Each override
    /// targets a language by its string id — see <see cref="InventoryUILocalization.LanguageId"/> —
    /// e.g. "en", "ru", "es".
    ///
    /// Usage in code:  myField.Get(fallbackText)  → the override for the current language,
    /// or [fallback] when that language has no entry.
    /// </summary>
    [System.Serializable]
    public class LocalizedText
    {
        [System.Serializable]
        public struct Entry
        {
            [Tooltip("Language id this text targets. Must match a language's id " +
                     "(InventoryUILocalization.languageId), e.g. \"en\", \"ru\", \"es\".")]
            public string languageId;
            [TextArea(1, 3)] public string text;
        }

        [Tooltip("Per-language overrides. Where a language has no entry, the default text is shown.")]
        public Entry[] translations;

        /// <summary>Override for the current language, else [fallback].</summary>
        public string Get(string fallback)
        {
            if (translations != null)
            {
                string active = LocalizationManager.CurrentLanguageId;
                if (!string.IsNullOrEmpty(active))
                {
                    for (int i = 0; i < translations.Length; i++)
                        if (translations[i].languageId == active &&
                            !string.IsNullOrEmpty(translations[i].text))
                            return translations[i].text;
                }
            }
            return fallback;
        }

        /// <summary>Override for the current language, else empty string.</summary>
        public string Get() => Get(string.Empty);

        /// <summary>Raw override text for a specific language id (empty string if none).</summary>
        public string GetFor(string languageId)
        {
            if (translations != null)
                for (int i = 0; i < translations.Length; i++)
                    if (translations[i].languageId == languageId)
                        return translations[i].text ?? string.Empty;
            return string.Empty;
        }

        /// <summary>Sets (or clears, when text is empty) the override for a language id.</summary>
        public void SetFor(string languageId, string text)
        {
            var list = new List<Entry>(translations ?? new Entry[0]);
            int idx = list.FindIndex(e => e.languageId == languageId);
            if (string.IsNullOrEmpty(text))
            {
                if (idx >= 0) list.RemoveAt(idx);
            }
            else if (idx >= 0)
            {
                var e = list[idx]; e.text = text; list[idx] = e;
            }
            else
            {
                list.Add(new Entry { languageId = languageId, text = text });
            }
            translations = list.ToArray();
        }
    }
}