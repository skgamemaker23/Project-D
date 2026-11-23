using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Collects auto-translate work from every row of the table, then runs it
    /// in batches (per language) with a progress bar and cancellation. Identical source
    /// texts are translated once. Cancelling still saves what's already been translated.
    /// </summary>
    public static class TranslationBatcher
    {
        class Job
        {
            public Object asset;
            public string source;
            public LocalizedText target;
            public List<string> langs;
        }

        static readonly List<Job> _queue = new List<Job>();

        /// <summary>While true — FillEmptyTranslations queues work here instead of translating immediately.</summary>
        public static bool Collecting { get; private set; }

        public static void Begin() { _queue.Clear(); Collecting = true; }

        public static void Enqueue(Object asset, string source, LocalizedText target, List<string> langs)
        {
            if (target == null || string.IsNullOrEmpty(source) || langs == null) return;
            _queue.Add(new Job { asset = asset, source = source, target = target, langs = new List<string>(langs) });
        }

        public static void Flush()
        {
            Collecting = false;
            if (_queue.Count == 0) return;

            // Language → list of jobs that need translation (empty cell).
            var byLang = new Dictionary<string, List<Job>>();
            foreach (var job in _queue)
                foreach (var lang in job.langs)
                {
                    if (!string.IsNullOrEmpty(job.target.GetFor(lang))) continue;   // don't touch manual entries
                    if (!byLang.TryGetValue(lang, out var list)) byLang[lang] = list = new List<Job>();
                    list.Add(job);
                }

            int total = 0;
            foreach (var kv in byLang) total += kv.Value.Count;
            if (total == 0) { _queue.Clear(); return; }

            int done = 0;
            bool cancelled = false;
            var dirty = new HashSet<Object>();

            try
            {
                foreach (var kv in byLang)
                {
                    if (cancelled) break;
                    string lang = kv.Key;
                    var jobs = kv.Value;

                    // Unique sources — translate each one once.
                    var uniq = new List<string>();
                    var index = new Dictionary<string, int>();
                    foreach (var j in jobs)
                        if (!index.ContainsKey(j.source)) { index[j.source] = uniq.Count; uniq.Add(j.source); }

                    var translated = new string[uniq.Count];

                    for (int i = 0; i < uniq.Count; i += TranslationService.BatchSize)
                    {
                        int n = Mathf.Min(TranslationService.BatchSize, uniq.Count - i);
                        var slice = uniq.GetRange(i, n);

                        if (EditorUtility.DisplayCancelableProgressBar(
                                "Auto-translate",
                                $"{lang}: {done}/{total} — {Short(slice[0])}",
                                total > 0 ? (float)done / total : 0f))
                        { cancelled = true; break; }

                        var res = TranslationService.TranslateBatch(slice, lang);
                        for (int k = 0; k < n; k++) translated[i + k] = res[k];
                        done += n;
                    }

                    if (cancelled) break;

                    foreach (var j in jobs)
                    {
                        string t = translated[index[j.source]];
                        if (string.IsNullOrEmpty(t)) continue;
                        j.target.SetFor(lang, t);
                        if (j.asset != null) dirty.Add(j.asset);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            foreach (var a in dirty) EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets();
            _queue.Clear();

            if (cancelled) Debug.Log($"[Translate] Cancelled. Translated {done} of {total}, saved.");
        }

        static string Short(string s) => s != null && s.Length > 40 ? s.Substring(0, 40) + "…" : s;
    }
}