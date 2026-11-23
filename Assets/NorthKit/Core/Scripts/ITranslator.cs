using System.Collections.Generic;

namespace BuilderSystem
{
    /// <summary>
    /// Editor-time translation provider used by the asset tables' "Auto-translate" button.
    /// The package ships an echo stub (copies the source text) so the button works with zero
    /// dependencies and no bundled online API; a buyer plugs in a real service (Google, DeepL, …)
    /// by implementing this and assigning it to <see cref="TranslationService.Active"/>.
    /// </summary>
    public interface ITranslator
    {
        /// <summary>Translate [text] into language [languageId]; return null/empty to skip.</summary>
        string Translate(string text, string languageId);
    }

    /// <summary>
    /// An OPTIONAL extension: batch translation in one request (much faster).
    /// Implemented by Google/OpenAI/LibreTranslate. Anything that doesn't implement it translates line by line.
    /// The result MUST match the input in length and order (null/"" = skip).
    /// </summary>
    public interface IBatchTranslator
    {
        IList<string> TranslateBatch(IList<string> texts, string languageId);
    }

    /// <summary>Default translator: returns the source unchanged (a fill-in you then edit by hand).</summary>
    public class EchoTranslator : ITranslator
    {
        public string Translate(string text, string languageId) => text;
    }

    /// <summary>Holds the active translator for the asset tables. Defaults to <see cref="EchoTranslator"/>.</summary>
    public static class TranslationService
    {
        static ITranslator _active;

        public static ITranslator Active
        {
            get => _active ??= new EchoTranslator();
            set => _active = value ?? new EchoTranslator();
        }

        /// <summary>How many lines to send per request.</summary>
        public const int BatchSize = 20;

        /// <summary>
        /// Translate a batch. If the active translator supports batches, one request;
        /// otherwise, line by line. The result's length and order always match the input.
        /// </summary>
        public static IList<string> TranslateBatch(IList<string> texts, string languageId)
        {
            if (texts == null || texts.Count == 0) return new string[0];

            var tr = Active;
            if (tr is IBatchTranslator batch)
            {
                try
                {
                    var res = batch.TranslateBatch(texts, languageId);
                    if (res != null && res.Count == texts.Count) return res;
                    UnityEngine.Debug.LogWarning("[Translate] Batch response size mismatch — falling back to line by line.");
                }
                catch (System.Exception e)
                {
                    UnityEngine.Debug.LogWarning("[Translate] Batch mode failed (" + e.Message + ") — falling back to line by line.");
                }
            }

            var one = new string[texts.Count];
            for (int i = 0; i < texts.Count; i++) one[i] = tr.Translate(texts[i], languageId);
            return one;
        }
    }
}