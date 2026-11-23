using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A table of one module's UI strings: row = key, column = language.
    /// An empty cell (highlighted) = untranslated. Auto-translate fills
    /// empty cells via TranslationService.Active. Clear wipes a language entirely.
    /// The .asset chunks are storage; the buyer should edit them ONLY from here.
    /// </summary>
    public abstract class LocStringsTableWindow : EditorWindow
    {
        protected abstract string Module { get; }         // "core" / "inventory" / "builder" / "survival"

        const string OutFolder = "Assets/Resources/Localization";
        const float KeyW = 240f, ColW = 170f, DelW = 22f;

        readonly Dictionary<string, LocStrings> _chunks = new();
        List<string> _langs = new();
        List<string> _keys = new();
        Vector2 _scroll;
        string _newKey = "", _newLang = "", _filter = "";

        protected virtual void OnEnable() => Reload();

        void Reload()
        {
            _chunks.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:LocStrings"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(path);
                if (!name.StartsWith("LocStrings_")) continue;

                var rest = name.Substring("LocStrings_".Length);
                int us = rest.IndexOf('_');
                if (us < 0) continue;
                string mod = rest.Substring(0, us);
                string lang = rest.Substring(us + 1);
                if (mod != Module) continue;

                var chunk = AssetDatabase.LoadAssetAtPath<LocStrings>(path);
                if (chunk != null) _chunks[lang] = chunk;
            }

            _langs = _chunks.Keys.OrderBy(l => l).ToList();

            var keys = new SortedSet<string>();
            foreach (var c in _chunks.Values)
                if (c.entries != null)
                    foreach (var p in c.entries)
                        if (!string.IsNullOrEmpty(p.key)) keys.Add(p.key);
            _keys = keys.ToList();
        }

        void OnGUI()
        {
            DrawToolbar();
            DrawGrid();
        }

        void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(60))) Reload();
            if (GUILayout.Button("Auto-translate", EditorStyles.toolbarButton, GUILayout.Width(100))) AutoTranslate();
            if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(50))) AssetDatabase.SaveAssets();

            GUILayout.Space(12);
            GUILayout.Label("Filter", GUILayout.Width(38));
            _filter = GUILayout.TextField(_filter, EditorStyles.toolbarTextField, GUILayout.Width(140));

            GUILayout.FlexibleSpace();
            GUILayout.Label($"base: {BaseLang() ?? "—"}");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            _newKey = EditorGUILayout.TextField(_newKey);
            if (GUILayout.Button("+ key (type: trade)", GUILayout.Width(150)) && !string.IsNullOrEmpty(_newKey))
            {
                string full = _newKey.Trim();
                if (!full.StartsWith("ui.")) full = $"ui.{Module}.{full}";
                if (!_keys.Contains(full)) { _keys.Add(full); _keys.Sort(); }
                _newKey = "";
            }
            _newLang = EditorGUILayout.TextField(_newLang, GUILayout.Width(90));
            if (GUILayout.Button("+ language", GUILayout.Width(90)) && !string.IsNullOrEmpty(_newLang))
            {
                GetOrCreateChunk(_newLang.Trim());
                _newLang = "";
                GUI.FocusControl(null);
                Repaint();
            }
            EditorGUILayout.EndHorizontal();
        }

        void DrawGrid()
        {
            if (_langs.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    $"No chunks for module \"{Module}\". Add a language with the \"+ language\" button " +
                    "or run the monolith converter.", MessageType.Info);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Key", EditorStyles.boldLabel, GUILayout.Width(KeyW));

            string clearLang = null;
            foreach (var lang in _langs)
            {
                int filled = _keys.Count(k => !string.IsNullOrEmpty(GetVal(_chunks[lang], k)));
                EditorGUILayout.BeginHorizontal(GUILayout.Width(ColW));
                GUILayout.Label($"{lang}  {filled}/{_keys.Count}", EditorStyles.boldLabel);
                if (GUILayout.Button("Clear", EditorStyles.miniButton, GUILayout.Width(42))) clearLang = lang;
                EditorGUILayout.EndHorizontal();
            }
            GUILayout.Label("", GUILayout.Width(DelW));
            EditorGUILayout.EndHorizontal();

            if (clearLang != null &&
                EditorUtility.DisplayDialog("Clear language",
                    $"Clear every string for language \"{clearLang}\" in module \"{Module}\"?", "Clear", "Cancel"))
            {
                var chunk = _chunks[clearLang];
                Undo.RecordObject(chunk, "Clear Language");
                chunk.entries = new LocStrings.Pair[0];
                EditorUtility.SetDirty(chunk);
                AssetDatabase.SaveAssets();
            }

            string f = _filter?.Trim() ?? "";
            int removeRow = -1;
            for (int r = 0; r < _keys.Count; r++)
            {
                string key = _keys[r];
                if (f.Length > 0 && key.IndexOf(f, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(key, EditorStyles.miniLabel, GUILayout.Width(KeyW));

                foreach (var lang in _langs)
                {
                    var chunk = _chunks[lang];
                    string val = GetVal(chunk, key);

                    var prev = GUI.backgroundColor;
                    if (string.IsNullOrEmpty(val)) GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);

                    EditorGUI.BeginChangeCheck();
                    string nv = EditorGUILayout.TextField(val, GUILayout.Width(ColW));
                    if (EditorGUI.EndChangeCheck())
                    {
                        var target = GetOrCreateChunk(lang);
                        Undo.RecordObject(target, "Edit Loc String");
                        SetVal(target, key, nv);
                    }
                    GUI.backgroundColor = prev;
                }

                if (GUILayout.Button("\u2212", GUILayout.Width(DelW))) removeRow = r;
                EditorGUILayout.EndHorizontal();
            }

            if (removeRow >= 0)
            {
                string key = _keys[removeRow];
                foreach (var c in _chunks.Values) { Undo.RecordObject(c, "Remove Loc Key"); SetVal(c, key, ""); }
                _keys.RemoveAt(removeRow);
            }

            EditorGUILayout.EndScrollView();
        }

        void AutoTranslate()
        {
            string baseLang = BaseLang();
            if (baseLang == null) return;
            var baseChunk = _chunks[baseLang];

            // Build work per language: only empty cells with a non-empty source.
            var jobs = new List<(string lang, List<string> keys, List<string> src)>();
            int total = 0;
            foreach (var lang in _langs)
            {
                if (lang == baseLang) continue;
                var chunk = _chunks[lang];
                var keys = new List<string>();
                var src = new List<string>();
                foreach (var key in _keys)
                {
                    string s = GetVal(baseChunk, key);
                    if (string.IsNullOrEmpty(s)) continue;
                    if (!string.IsNullOrEmpty(GetVal(chunk, key))) continue;   // don't touch manual entries
                    keys.Add(key); src.Add(s);
                }
                if (keys.Count > 0) { jobs.Add((lang, keys, src)); total += keys.Count; }
            }

            if (total == 0)
            {
                EditorUtility.DisplayDialog("Auto-translate",
                    "No empty cells. To retranslate, first hit Clear on the language column.", "OK");
                return;
            }

            int done = 0;
            bool cancelled = false;

            try
            {
                foreach (var job in jobs)
                {
                    if (cancelled) break;
                    var chunk = _chunks[job.lang];
                    Undo.RecordObject(chunk, "Auto-translate");

                    for (int i = 0; i < job.keys.Count; i += TranslationService.BatchSize)
                    {
                        int n = Mathf.Min(TranslationService.BatchSize, job.keys.Count - i);
                        var slice = job.src.GetRange(i, n);

                        if (EditorUtility.DisplayCancelableProgressBar(
                                "Auto-translate",
                                $"{job.lang}: {done}/{total} — {slice[0]}",
                                (float)done / total))
                        { cancelled = true; break; }

                        var res = TranslationService.TranslateBatch(slice, job.lang);
                        for (int k = 0; k < n; k++)
                            if (!string.IsNullOrEmpty(res[k])) SetVal(chunk, job.keys[i + k], res[k]);

                        done += n;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            AssetDatabase.SaveAssets();
            Repaint();

            if (cancelled) Debug.Log($"[Translate] Cancelled. Translated {done} of {total}, saved.");
        }

        string BaseLang() => _langs.Contains("ru") ? "ru" : (_langs.Contains("en") ? "en" : (_langs.Count > 0 ? _langs[0] : null));

        LocStrings GetOrCreateChunk(string lang)
        {
            if (_chunks.TryGetValue(lang, out var c) && c != null) return c;

            string path = $"{OutFolder}/LocStrings_{Module}_{lang}.asset";
            c = AssetDatabase.LoadAssetAtPath<LocStrings>(path);
            if (c == null)
            {
                Directory.CreateDirectory(OutFolder);
                c = CreateInstance<LocStrings>();
                c.languageId = lang;
                AssetDatabase.CreateAsset(c, path);
            }
            _chunks[lang] = c;
            if (!_langs.Contains(lang)) { _langs.Add(lang); _langs.Sort(); }
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return c;
        }

        static string GetVal(LocStrings c, string key)
        {
            if (c?.entries == null) return "";
            for (int i = 0; i < c.entries.Length; i++)
                if (c.entries[i].key == key) return c.entries[i].value ?? "";
            return "";
        }

        static void SetVal(LocStrings c, string key, string val)
        {
            var list = new List<LocStrings.Pair>(c.entries ?? new LocStrings.Pair[0]);
            int i = list.FindIndex(p => p.key == key);
            if (string.IsNullOrEmpty(val)) { if (i >= 0) list.RemoveAt(i); }
            else { var p = new LocStrings.Pair { key = key, value = val }; if (i >= 0) list[i] = p; else list.Add(p); }
            c.entries = list.ToArray();
            EditorUtility.SetDirty(c);
        }
    }

    public class CoreLocTableWindow : LocStringsTableWindow
    {
        [MenuItem("Tools/NorthKit/Localization/UI Strings - Core")]
        static void Open() => GetWindow<CoreLocTableWindow>("Loc: Core");
        protected override string Module => "core";
    }

    public class InventoryLocTableWindow : LocStringsTableWindow
    {
        [MenuItem("Tools/NorthKit/Localization/UI Strings - Inventory")]
        static void Open() => GetWindow<InventoryLocTableWindow>("Loc: Inventory");
        protected override string Module => "inventory";
    }

}