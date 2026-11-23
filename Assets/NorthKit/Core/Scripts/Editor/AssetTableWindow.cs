using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Generic spreadsheet-style editor window for bulk-editing a set of assets/components of
    /// type <typeparamref name="T"/>. A concrete window supplies the curated columns — only the
    /// fields worth editing in bulk — while everything else stays in the normal inspector (Ping a
    /// row to select it). Override <see cref="FindAssets"/> for types discovered differently
    /// (e.g. components on prefabs). Editor-only; never ships in a build.
    /// </summary>
    public abstract class AssetTableWindow<T> : EditorWindow where T : UnityEngine.Object
    {
        /// <summary>One table column: a header, a pixel width, and how to draw+edit its cell.</summary>
        protected class Column
        {
            public readonly string Header;
            public readonly float Width;
            public readonly Action<T> Draw;

            /// <summary>
            /// Empties this cell. Supply it to get a "×" in the header that clears the whole
            /// column at once — filling a column in bulk is easy, and undoing that by hand,
            /// row by row, is exactly the tedium the table exists to remove.
            /// Null means the column cannot be cleared (an id or an enum has no empty value).
            /// </summary>
            public readonly Action<T> Clear;

            /// <summary>
            /// Where this header was drawn last repaint. Cached because the clear button is
            /// painted over the header rather than laid out next to it, and the rect is only
            /// knowable while repainting — the layout is stable between frames, so last
            /// frame's rect is the right one to hit-test against.
            /// </summary>
            public Rect HeaderRect;

            public Column(string header, float width, Action<T> draw, Action<T> clear = null)
            {
                Header = header; Width = width; Draw = draw; Clear = clear;
            }
        }

        readonly List<T> _assets = new List<T>();
        readonly HashSet<T> _expanded = new HashSet<T>();
        List<Column> _columns;
        Vector2 _scroll;
        string _search = "";
        string _targetFolder;

        const float PingWidth = 44f;
        const float StatusWidth = 18f;

        /// <summary>The listed assets (read-only), for bulk operations in subclasses.</summary>
        protected IReadOnlyList<T> Assets => _assets;

        /// <summary>Columns for this table. Called on refresh; rebuild dynamic columns here.</summary>
        protected abstract List<Column> BuildColumns();

        /// <summary>Set true to show the "Auto-translate" button and enable <see cref="OnAutoTranslate"/>.</summary>
        protected virtual bool HasTranslations => false;

        /// <summary>
        /// Set true to show the target-folder field and the "+ New" button. Off by default:
        /// tables over COMPONENTS (building pieces) or over a fixed set of authoring assets
        /// (resource types) have nothing to create — the row exists because a prefab exists.
        /// Only tables whose rows ARE standalone assets turn this on.
        /// </summary>
        protected virtual bool CanCreateAssets => false;

        /// <summary>Default file name for a newly created asset (no extension).</summary>
        protected virtual string NewAssetName => $"New{typeof(T).Name}";

        /// <summary>
        /// Called right after an asset is created by the table. Override to finish wiring it —
        /// registering it in a database, stamping defaults, and so on.
        /// </summary>
        protected virtual void OnAssetCreated(T asset) { }

        /// <summary>
        /// Problem with this row, or null when it is fine. Shown as a warning marker at the
        /// start of the row with the text as its tooltip, so a broken asset is visible in the
        /// list instead of being found later at runtime.
        /// </summary>
        protected virtual string Validate(T asset) => null;

        /// <summary>Folder new assets are written to. Remembered per table between sessions.</summary>
        protected string TargetFolder
        {
            get
            {
                if (string.IsNullOrEmpty(_targetFolder))
                    _targetFolder = EditorPrefs.GetString(PrefKey("TargetFolder"), "Assets");
                return _targetFolder;
            }
            set
            {
                _targetFolder = value;
                EditorPrefs.SetString(PrefKey("TargetFolder"), value ?? "Assets");
            }
        }

        /// <summary>Preference key scoped to the concrete table, so tables do not share paths.</summary>
        protected string PrefKey(string name) => $"BuilderSystem.Table.{GetType().Name}.{name}";

        /// <summary>Fill empty translation columns via the active translator. Override per type.</summary>
        protected virtual void OnAutoTranslate() { }

        /// <summary>Discovers the assets to list. Default: all assets of type T in the project.</summary>
        protected virtual IEnumerable<T> FindAssets()
        {
            foreach (var guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
            {
                var a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) yield return a;
            }
        }

        protected void OnEnable() => Refresh();

        protected void Refresh()
        {
            _assets.Clear();
            _assets.AddRange(FindAssets());
            _assets.Sort((a, b) => string.Compare(a ? a.name : "", b ? b.name : "", StringComparison.OrdinalIgnoreCase));
            _columns = BuildColumns();
        }

        void OnGUI()
        {
            if (_columns == null) Refresh();
            DrawToolbar();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("", GUILayout.Width(StatusWidth));
            GUILayout.Label("", GUILayout.Width(PingWidth));
            foreach (var col in _columns) DrawHeaderCell(col);
            EditorGUILayout.EndHorizontal();

            foreach (var asset in VisibleAssets())
            {
                EditorGUILayout.BeginHorizontal();
                DrawStatus(asset);
                if (GUILayout.Button("Ping", EditorStyles.miniButton, GUILayout.Width(PingWidth)))
                {
                    Selection.activeObject = asset;
                    EditorGUIUtility.PingObject(asset);
                }
                foreach (var col in _columns) col.Draw(asset);
                EditorGUILayout.EndHorizontal();

                if (_expanded.Contains(asset))
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    DrawExpanded(asset);
                    EditorGUILayout.EndVertical();
                }
            }

            EditorGUILayout.EndScrollView();

            if (CanCreateAssets) DrawNewAssetBar();
        }

        static GUIStyle _clearButtonStyle;

        /// <summary>
        /// Style for the clear button. miniButton pads its content, and inside a 14 px box that
        /// padding left no room for the glyph at all — which is why the button rendered as an
        /// empty square. Padding is stripped so the character actually has space.
        /// </summary>
        static GUIStyle ClearButtonStyle
        {
            get
            {
                if (_clearButtonStyle == null)
                {
                    _clearButtonStyle = new GUIStyle(EditorStyles.miniButton)
                    {
                        padding = new RectOffset(0, 0, 0, 0),
                        margin = new RectOffset(0, 0, 0, 0),
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 10,
                        fixedHeight = 0f,
                    };
                }
                return _clearButtonStyle;
            }
        }

        /// <summary>
        /// Header cell. The label is laid out exactly like any other column header, and the
        /// clear button is painted INTO that rect right after the text.
        ///
        /// Two things are deliberate. Nothing extra is LAID OUT: a nested horizontal group or a
        /// GetRect reservation uses different margins than the plain Label the other headers
        /// use, and either one made clearable columns wider and pushed the rest out of line with
        /// the data. And the button sits next to the TEXT rather than at the far edge of the
        /// column: at the edge it ends up touching the next header and reads as belonging to it,
        /// while beside its own name there is no doubt what it clears.
        /// </summary>
        void DrawHeaderCell(Column col)
        {
            GUILayout.Label(col.Header, EditorStyles.miniBoldLabel, GUILayout.Width(col.Width));
            if (col.Clear == null) return;

            // The rect is only real while repainting; the layout is stable between frames, so
            // last repaint's rect is what the click should be tested against.
            if (Event.current.type == EventType.Repaint)
                col.HeaderRect = GUILayoutUtility.GetLastRect();

            Rect cell = col.HeaderRect;
            if (cell.width <= 1f) return;   // first frame: nothing measured yet

            const float size = 14f;
            float textWidth = EditorStyles.miniBoldLabel.CalcSize(new GUIContent(col.Header)).x;
            float x = Mathf.Min(cell.x + textWidth + 3f, cell.xMax - size);
            float h = Mathf.Min(size, cell.height);

            var button = new Rect(x, cell.y + (cell.height - h) * 0.5f, size, h);
            var label = new GUIContent("×", $"Clear the whole \"{col.Header}\" column");
            if (GUI.Button(button, label, ClearButtonStyle)) ClearColumn(col);
        }

        /// <summary>
        /// Empties a column across the rows currently listed. The search filter is respected
        /// on purpose: it turns the search box into the way to clear a subset instead of
        /// everything. Undo covers the whole operation as one step.
        /// </summary>
        void ClearColumn(Column col)
        {
            var rows = VisibleAssets();
            if (rows.Count == 0) return;

            string scope = string.IsNullOrEmpty(_search)
                ? $"all {rows.Count} row(s)"
                : $"{rows.Count} row(s) matching \"{_search}\"";
            if (!EditorUtility.DisplayDialog("Clear column",
                    $"Clear \"{col.Header}\" on {scope}?\n\nCtrl+Z undoes it.",
                    "Clear", "Cancel"))
                return;

            Undo.RecordObjects(rows.ConvertAll(a => (UnityEngine.Object)a).ToArray(), "Clear Column");
            foreach (var asset in rows)
            {
                col.Clear(asset);
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Rows passing the search filter, in display order.</summary>
        protected List<T> VisibleAssets()
        {
            var list = new List<T>();
            foreach (var asset in _assets)
            {
                if (asset == null) continue;
                if (!Include(asset)) continue;
                if (!string.IsNullOrEmpty(_search) &&
                    asset.name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                list.Add(asset);
            }
            return list;
        }

        /// <summary>
        /// Warning marker for a row that failed <see cref="Validate"/>. Always a Label, even
        /// when there is nothing to report: Space and Label reserve different margins, so
        /// mixing them made flagged rows sit a couple of pixels off from clean ones.
        /// </summary>
        void DrawStatus(T asset)
        {
            string problem = Validate(asset);
            GUIContent content = GUIContent.none;
            if (!string.IsNullOrEmpty(problem))
            {
                content = new GUIContent(EditorGUIUtility.IconContent("console.warnicon.sml"));
                content.tooltip = problem;
            }
            GUILayout.Label(content, GUILayout.Width(StatusWidth));
        }

        void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _search = GUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.Width(200));
            GUILayout.FlexibleSpace();
            GUILayout.Label($"{_assets.Count} rows", EditorStyles.miniLabel);
            if (HasTranslations &&
                   GUILayout.Button("Auto-translate", EditorStyles.toolbarButton, GUILayout.Width(100)))
            {
                TranslationBatcher.Begin();     // collect work
                OnAutoTranslate();              // subclass fills the queue
                TranslationBatcher.Flush();     // run in batches, with progress
            }
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60))) Refresh();
            if (GUILayout.Button("Save All", EditorStyles.toolbarButton, GUILayout.Width(64)))
                AssetDatabase.SaveAssets();
            EditorGUILayout.EndHorizontal();

            if (CanCreateAssets) DrawCreationBar();
            else if (HasExtraTools) DrawToolsBar();
        }

        /// <summary>
        /// Tools row for tables whose type cannot be created as an asset — a component that
        /// lives on a prefab, say. Without it those tables had nowhere to put their buttons:
        /// DrawExtraTools only ever ran on the creation bar, which they never show.
        /// </summary>
        void DrawToolsBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            DrawExtraTools();
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Target folder for new assets. Subclasses add their own tools next to it.
        /// The "+ New" button itself lives under the list — see <see cref="DrawNewAssetBar"/>.</summary>
        void DrawCreationBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Create in", EditorStyles.miniLabel, GUILayout.Width(56));
            TargetFolder = GUILayout.TextField(TargetFolder, EditorStyles.toolbarTextField,
                                               GUILayout.Width(240));
            if (GUILayout.Button("…", EditorStyles.toolbarButton, GUILayout.Width(24)))
            {
                string picked = PickFolder("Folder for new assets", TargetFolder);
                if (!string.IsNullOrEmpty(picked)) TargetFolder = picked;
            }
            DrawExtraTools();
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>
        /// "+ New" button, under the list rather than in the toolbar. It used to sit between
        /// "Create in" and the per-type tools (From prefabs, …), which put the single most-used
        /// action for a creation table in the middle of unrelated controls. Right-aligned and
        /// oversized here so it reads as acting on the table as a whole and is easy to hit.
        /// </summary>
        void DrawNewAssetBar()
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("+ New", GUILayout.Width(140), GUILayout.Height(28)))
            {
                var created = CreateAsset(NewAssetName);
                if (created != null)
                {
                    Refresh();
                    Selection.activeObject = created;
                    EditorGUIUtility.PingObject(created);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Extra buttons on the creation bar. Override to add per-type tools.</summary>
        protected virtual void DrawExtraTools() { }

        /// <summary>True when the subclass draws tools but creates no assets — gives it its own row.</summary>
        protected virtual bool HasExtraTools => false;

        /// <summary>Per-type row filter, applied on top of the search box. Default: keep all.</summary>
        protected virtual bool Include(T asset) => true;

        /// <summary>
        /// Creates one asset of type T in <see cref="TargetFolder"/> and runs
        /// <see cref="OnAssetCreated"/>. Returns null for component types (nothing to create).
        /// </summary>
        protected T CreateAsset(string assetName)
        {
            if (!typeof(ScriptableObject).IsAssignableFrom(typeof(T)))
            {
                Debug.LogWarning($"[Table] {typeof(T).Name} is not a ScriptableObject — " +
                                 "rows come from prefabs or scene objects, so there is nothing " +
                                 "for this table to create.");
                return null;
            }
            if (!EnsureFolder(TargetFolder)) return null;

            var instance = ScriptableObject.CreateInstance(typeof(T));
            string safe = string.IsNullOrWhiteSpace(assetName) ? NewAssetName : assetName.Trim();
            // GenerateUniqueAssetPath keeps a second run from overwriting the first result.
            string path = AssetDatabase.GenerateUniqueAssetPath($"{TargetFolder}/{safe}.asset");

            AssetDatabase.CreateAsset(instance, path);
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                OnAssetCreated(asset);
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>Opens a folder picker and returns a project-relative path (or null).</summary>
        protected static string PickFolder(string title, string startAt)
        {
            string abs = EditorUtility.OpenFolderPanel(title, startAt, "");
            if (string.IsNullOrEmpty(abs)) return null;

            // Only paths inside Assets/ can hold project assets; anything else is a mistake
            // worth reporting rather than silently writing outside the project.
            string root = Application.dataPath;
            if (!abs.StartsWith(root))
            {
                Debug.LogWarning("[Table] Pick a folder inside the project's Assets folder.");
                return null;
            }
            return "Assets" + abs.Substring(root.Length).Replace("\\", "/");
        }

        /// <summary>Creates the folder chain if it does not exist yet.</summary>
        protected static bool EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !folder.StartsWith("Assets"))
            {
                Debug.LogWarning("[Table] Target folder must be inside Assets.");
                return false;
            }
            if (AssetDatabase.IsValidFolder(folder)) return true;

            var parts = folder.Split('/');
            string path = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{path}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(path, parts[i]);
                path = next;
            }
            return AssetDatabase.IsValidFolder(folder);
        }

        /// <summary>
        /// Draws the panel that appears under a row when it's expanded (see <see cref="ExpandButton"/>).
        /// Override to show a mini-editor for a field that doesn't fit a single cell (a list, a
        /// multi-line/translated text, ...).
        /// </summary>
        protected virtual void DrawExpanded(T asset) { }

        /// <summary>
        /// A small button cell that toggles the row's expanded panel (see <see cref="DrawExpanded"/>).
        /// [label] is shown on the button, e.g. a live summary like "3 mat" or "EN: Old Wall".
        /// </summary>
        protected void ExpandButton(T asset, float w, string label)
        {
            bool isOpen = _expanded.Contains(asset);
            if (GUILayout.Button(label, EditorStyles.miniButton, GUILayout.Width(w)))
            {
                if (isOpen) _expanded.Remove(asset); else _expanded.Add(asset);
            }
        }

        // ── Cell helpers (Undo + dirty handled once, here) ─────────────────────

        protected static void TextCell(T a, float w, Func<T, string> get, Action<T, string> set)
        {
            EditorGUI.BeginChangeCheck();
            string v = EditorGUILayout.TextField(get(a) ?? "", GUILayout.Width(w));
            if (EditorGUI.EndChangeCheck()) Apply(a, () => set(a, v));
        }

        protected static void FloatCell(T a, float w, Func<T, float> get, Action<T, float> set)
        {
            EditorGUI.BeginChangeCheck();
            float v = EditorGUILayout.FloatField(get(a), GUILayout.Width(w));
            if (EditorGUI.EndChangeCheck()) Apply(a, () => set(a, v));
        }

        protected static void IntCell(T a, float w, Func<T, int> get, Action<T, int> set)
        {
            EditorGUI.BeginChangeCheck();
            int v = EditorGUILayout.IntField(get(a), GUILayout.Width(w));
            if (EditorGUI.EndChangeCheck()) Apply(a, () => set(a, v));
        }

        protected static void BoolCell(T a, float w, Func<T, bool> get, Action<T, bool> set)
        {
            EditorGUI.BeginChangeCheck();
            bool v = EditorGUILayout.Toggle(get(a), GUILayout.Width(w));
            if (EditorGUI.EndChangeCheck()) Apply(a, () => set(a, v));
        }

        protected static void ColorCell(T a, float w, Func<T, Color> get, Action<T, Color> set)
        {
            EditorGUI.BeginChangeCheck();
            Color v = EditorGUILayout.ColorField(get(a), GUILayout.Width(w));
            if (EditorGUI.EndChangeCheck()) Apply(a, () => set(a, v));
        }

        protected static void Vector2IntCell(T a, float w, Func<T, Vector2Int> get, Action<T, Vector2Int> set)
        {
            EditorGUI.BeginChangeCheck();
            Vector2Int v = EditorGUILayout.Vector2IntField(GUIContent.none, get(a), GUILayout.Width(w));
            if (EditorGUI.EndChangeCheck()) Apply(a, () => set(a, v));
        }

        protected static void ObjectCell<TObj>(T a, float w, Func<T, TObj> get, Action<T, TObj> set)
            where TObj : UnityEngine.Object
        {
            EditorGUI.BeginChangeCheck();
            var v = (TObj)EditorGUILayout.ObjectField(get(a), typeof(TObj), false, GUILayout.Width(w));
            if (EditorGUI.EndChangeCheck()) Apply(a, () => set(a, v));
        }

        protected static void EnumCell<TEnum>(T a, float w, Func<T, TEnum> get, Action<T, TEnum> set)
            where TEnum : Enum
        {
            EditorGUI.BeginChangeCheck();
            var v = (TEnum)EditorGUILayout.EnumPopup(get(a), GUILayout.Width(w));
            if (EditorGUI.EndChangeCheck()) Apply(a, () => set(a, v));
        }

        /// <summary>Read-only text cell (e.g. a summary). Not editable.</summary>
        protected static void LabelCell(T a, float w, Func<T, string> get)
            => EditorGUILayout.LabelField(get(a) ?? "", GUILayout.Width(w));

        static void Apply(T asset, Action change)
        {
            Undo.RecordObject(asset, "Edit Table Cell");
            change();
            EditorUtility.SetDirty(asset);
        }

        // ── Shared translation helpers ─────────────────────────────────────────

        /// <summary>
        /// Distinct language ids present in the project, read from LocStrings chunks.
        ///
        /// The language id is read through SerializedObject rather than by naming the type, so
        /// this keeps working whichever assembly the localization asset ends up in.
        /// </summary>
        protected static List<string> ProjectLanguageIds()
        {
            var ids = new List<string>();
            CollectLanguageIds("t:LocStrings", "languageId", ids);
            return ids;
        }

        static void CollectLanguageIds(string filter, string fieldName, List<string> into)
        {
            foreach (var guid in AssetDatabase.FindAssets(filter))
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                    AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null) continue;

                var prop = new SerializedObject(asset).FindProperty(fieldName);
                string id = prop != null ? (prop.stringValue ?? "").Trim() : "";
                if (!string.IsNullOrEmpty(id) && !into.Contains(id)) into.Add(id);
            }
        }

        /// <summary>
        /// Fills EMPTY per-language entries of [target] from [source] via the active translator.
        /// Never overwrites text you already typed, so manual edits win.
        /// </summary>
        protected static void FillEmptyTranslations(UnityEngine.Object asset, string source,
            LocalizedText target, List<string> languageIds)
        {
            if (target == null || string.IsNullOrEmpty(source) || languageIds == null) return;

            // Collection mode: queue up work, translate it in batches with progress (see TranslationBatcher).
            if (TranslationBatcher.Collecting)
            {
                TranslationBatcher.Enqueue(asset, source, target, languageIds);
                return;
            }

            var tr = TranslationService.Active;
            bool changed = false;
            foreach (var id in languageIds)
            {
                if (!string.IsNullOrEmpty(target.GetFor(id))) continue;   // keep manual edits
                string t = tr.Translate(source, id);
                if (!string.IsNullOrEmpty(t)) { target.SetFor(id, t); changed = true; }
            }
            if (changed) EditorUtility.SetDirty(asset);
        }
    }
}