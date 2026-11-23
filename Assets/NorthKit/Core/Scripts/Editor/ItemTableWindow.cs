using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Bulk editor for <see cref="ItemData"/> assets: a curated set of columns (id, icon, name,
    /// type, weight, stack, drop prefab) plus one name-translation column per project language.
    /// Everything else stays in the normal inspector — Ping a row to open the asset.
    /// Open via: Tools ▶ BuilderSystem ▶ Tables ▶ Items.
    ///
    /// <b>It creates items, not just edits them.</b> A survival pass needs roughly fifty items;
    /// making each one through Assets ▶ Create and wiring its prefab by hand is the slow half of
    /// the work. "Generate from prefabs" points at a folder of models and produces one item per
    /// prefab, with the drop prefab, the name and (when a sprite of the same name sits nearby)
    /// the icon already filled in.
    ///
    /// <b>Every new item is registered.</b> Registration in <see cref="ItemDatabase"/> used to be
    /// a separate "Scan project for items" click, and an item that missed it resolved to null on
    /// load — the save silently lost it. Creating through this table adds the item to the
    /// database in the same step, so that failure mode cannot happen.
    /// </summary>
    public class ItemTableWindow : AssetTableWindow<ItemData>
    {
        [MenuItem("Tools/NorthKit/Tables/Items")]
        static void Open() => GetWindow<ItemTableWindow>("Items");

        protected override bool HasTranslations => true;
        protected override bool CanCreateAssets => true;
        protected override string NewAssetName => "NewItem";

        /// <summary>
        /// The language <see cref="ItemData.itemName"/> is already written in. Its column is
        /// kept in step with the Name cell instead of being sent through the translator —
        /// translating English into English wastes a call and can come back subtly reworded.
        /// </summary>
        protected virtual string BaseLanguageId => "en";

        string _prefabFolder;

        /// <summary>Folder of models scanned by "Generate from prefabs". Remembered per session.</summary>
        string PrefabFolder
        {
            get
            {
                if (string.IsNullOrEmpty(_prefabFolder))
                    _prefabFolder = EditorPrefs.GetString(PrefKey("PrefabFolder"), "Assets");
                return _prefabFolder;
            }
            set
            {
                _prefabFolder = value;
                EditorPrefs.SetString(PrefKey("PrefabFolder"), value ?? "Assets");
            }
        }

        // ── Columns ───────────────────────────────────────────────────────────
        protected override List<Column> BuildColumns()
        {
            var cols = new List<Column>
            {
                new Column("Id", 90f, a => TextCell(a, 90f, x => x.id,
                    (x, v) => { x.id = (v ?? "").Trim(); x.MarkIdManual(); })),
                new Column("Icon", 42f, a => ObjectCell<Sprite>(a, 42f, x => x.icon, (x, v) => x.icon = v),
                    a => a.icon = null),
                new Column("Name", 130f, a => TextCell(a, 130f, x => x.itemName,
                    (x, v) => { MirrorBaseLanguage(x, x.itemName, v); x.itemName = v; x.SyncAutoId(); })),
                new Column("Type", 90f, a => EnumCell<ItemType>(a, 90f, x => x.type, (x, v) => x.type = v)),
                new Column("Weight", 62f, a => FloatCell(a, 62f, x => x.weightPerUnit, (x, v) => x.weightPerUnit = v)),
                new Column("Stack", 55f, a => IntCell(a, 55f, x => x.maxStackSize, (x, v) => x.maxStackSize = v)),
                new Column("Drop Prefab", 130f, a => ObjectCell<GameObject>(a, 130f, x => x.dropPrefab, (x, v) => x.dropPrefab = v),
                    a => a.dropPrefab = null),
                // The Hand Prefab column was removed from the UI on request. The handPrefab field on ItemData is KEPT —
                // the hand model keeps working in-game, it's just no longer editable from this table
                // (edit it in ItemData's own inspector if needed).
                new Column("More", 78f, a => ExpandButton(a, 78f, HarvestSummary(a))),
            };

            foreach (string id in ProjectLanguageIds())
            {
                string lang = id;
                cols.Add(new Column($"name·{lang}", 110f, a => TextCell(a, 110f,
                    x => x.nameTranslations != null ? x.nameTranslations.GetFor(lang) : "",
                    (x, v) =>
                    {
                        if (x.nameTranslations == null) x.nameTranslations = new LocalizedText();
                        x.nameTranslations.SetFor(lang, v);
                    }),
                    a =>
                    {
                        if (a.nameTranslations != null) a.nameTranslations.SetFor(lang, "");
                    }));
            }
            return cols;
        }

        /// <summary>
        /// Keeps the base-language column equal to the item name while nobody has overridden
        /// it. The old name is the test: if the column still holds it, it was following along
        /// and should keep following; anything else was typed by hand and is left alone.
        /// </summary>
        void MirrorBaseLanguage(ItemData item, string oldName, string newName)
        {
            if (item == null || string.IsNullOrEmpty(BaseLanguageId)) return;
            if (item.nameTranslations == null) item.nameTranslations = new LocalizedText();

            string current = item.nameTranslations.GetFor(BaseLanguageId) ?? "";
            if (current.Length == 0 || current == (oldName ?? ""))
                item.nameTranslations.SetFor(BaseLanguageId, newName ?? "");
        }

        static string HarvestSummary(ItemData item)
        {
            int n = item.canHarvest != null ? item.canHarvest.Length : 0;
            return n > 0 ? $"{n} res \u2192" : "Text \u2192";
        }

        // ── Validation ────────────────────────────────────────────────────────
        /// <summary>
        /// Problems worth catching in the list rather than at runtime. A duplicate id is the
        /// worst of them: <see cref="ItemDatabase"/> keeps only the last entry for an id, so two
        /// items sharing one silently become one item as far as the save file is concerned.
        /// </summary>
        protected override string Validate(ItemData item)
        {
            if (item == null) return null;
            var problems = new List<string>();

            string id = (item.id ?? "").Trim();
            if (string.IsNullOrEmpty(id)) problems.Add("id is empty — this item cannot be saved");
            else if (CountWithId(id) > 1) problems.Add($"id \"{id}\" is used by another item — the save file will only keep one of them");

            if (item.icon == null) problems.Add("No icon. If your image isn't offered in the picker, " +
                "select it and set Texture Type to Sprite (2D and UI). A single icon uses Sprite " +
                "Mode: Single; a sprite sheet uses Multiple and must be sliced.");
            if (item.dropPrefab == null) problems.Add("no drop prefab — it cannot be dropped into the world");
            if (item.handPlacement != HandPlacement.NotHandheld && item.handPrefab == null)
                problems.Add("equippable but has no hand prefab — nothing will appear in the hand");
            if (item.weightPerUnit <= 0f) problems.Add("weight is 0");
            if (item.maxStackSize <= 0) problems.Add("stack size is 0");
            if (!InDatabase(item)) problems.Add("not in the ItemDatabase — the save will not find it");

            return problems.Count > 0 ? string.Join("\n", problems) : null;
        }

        int CountWithId(string id)
        {
            int n = 0;
            foreach (var a in Assets)
                if (a != null && (a.id ?? "").Trim() == id) n++;
            return n;
        }

        // ── Creation tools ────────────────────────────────────────────────────
        protected override void DrawExtraTools()
        {
            GUILayout.Space(12f);
            GUILayout.Label("From prefabs", EditorStyles.miniLabel, GUILayout.Width(72));
            PrefabFolder = GUILayout.TextField(PrefabFolder, EditorStyles.toolbarTextField, GUILayout.Width(200));
            if (GUILayout.Button("…", EditorStyles.toolbarButton, GUILayout.Width(24)))
            {
                string picked = PickFolder("Folder with model prefabs", PrefabFolder);
                if (!string.IsNullOrEmpty(picked)) PrefabFolder = picked;
            }
            if (GUILayout.Button("Generate", EditorStyles.toolbarButton, GUILayout.Width(70)))
                GenerateFromPrefabs();

            if (GUILayout.Button("Register all", EditorStyles.toolbarButton, GUILayout.Width(80)))
                RegisterAll();

            if (GUILayout.Button($"Fill {BaseLanguageId}", EditorStyles.toolbarButton, GUILayout.Width(56)))
                FillBaseLanguage();
        }

        /// <summary>
        /// One <see cref="ItemData"/> per prefab in the chosen folder. Prefabs that already have
        /// an item pointing at them are skipped, so the same folder can be run again after new
        /// models are added without producing duplicates.
        /// </summary>
        void GenerateFromPrefabs()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                Debug.LogWarning($"[Items] \"{PrefabFolder}\" is not a project folder.");
                return;
            }

            var used = new HashSet<GameObject>();
            foreach (var a in Assets)
                if (a != null && a.dropPrefab != null) used.Add(a.dropPrefab);

            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
            int created = 0, skipped = 0;

            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null) continue;

                    if (used.Contains(prefab)) { skipped++; continue; }

                    EditorUtility.DisplayProgressBar("Generating items", prefab.name,
                        (float)i / Mathf.Max(1, guids.Length));

                    var item = CreateAsset(prefab.name);
                    if (item == null) continue;

                    Undo.RecordObject(item, "Generate Item");
                    item.itemName = Humanize(prefab.name);
                    item.SyncAutoId();   // id follows the human name, not the raw prefab name — plain field
                                         // assignment above does not trigger OnValidate on its own
                    MirrorBaseLanguage(item, null, item.itemName);
                    item.dropPrefab = prefab;
                    item.icon = FindIconNear(path, prefab.name);
                    EditorUtility.SetDirty(item);

                    LinkWorldItem(path, item);
                    created++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            AssetDatabase.SaveAssets();
            Refresh();
            Debug.Log($"[Items] Generated {created} item(s) from \"{PrefabFolder}\"" +
                      (skipped > 0 ? $"; {skipped} prefab(s) already had one." : "."));
        }

        /// <summary>
        /// Adds WorldItem to the model prefab if it doesn't have one yet and points it at the
        /// item just generated for it — closing the loop that used to be finished by hand on
        /// every one of 20-30 prefabs. Only GenerateFromPrefabs does this: creating an item via
        /// "+ New" or hand-swapping its drop prefab never touches a prefab asset, so re-pointing
        /// dropPrefab from the table can't silently leave a stray WorldItem behind.
        ///
        /// Runs only for prefabs that just produced a NEW item — the caller already skips any
        /// prefab that already has one (via its dropPrefab), so re-running generation on the
        /// same folder does not revisit prefabs already wired here.
        ///
        /// Adding a component to a prefab asset must go through LoadPrefabContents/
        /// SaveAsPrefabAsset rather than the loaded root (see BuildingPieceTableWindow, same
        /// codebase) — the root only supports editing existing data in place.
        /// </summary>
        static void LinkWorldItem(string prefabPath, ItemData item)
        {
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var worldItem = contents.GetComponent<WorldItem>();
                if (worldItem == null) worldItem = contents.AddComponent<WorldItem>();
                if (worldItem.itemData != item)
                {
                    worldItem.itemData = item;
                    PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>
        /// Turns a file name into a display name: word boundaries at '_', '-', whitespace, and
        /// lower→upper transitions (camelCase), each word capitalized. "iron_axe"/"ironAxe"/
        /// "iron-axe" all become "Iron Axe" — the same source ItemData.MakeId reads, so the
        /// generated item's Name and id agree with each other by construction.
        ///
        /// Unity's own ObjectNames.NicifyVariableName targets camelCase field names and does not
        /// title-case every word of a snake_case/kebab-case string, which is why it produced
        /// "Iron axe" instead of "Iron Axe" for prefabs named that way.
        /// </summary>
        static string Humanize(string source)
        {
            if (string.IsNullOrEmpty(source)) return string.Empty;

            var words = new List<string>();
            var current = new System.Text.StringBuilder();
            char prev = '\0';
            foreach (char c in source.Trim())
            {
                bool isSeparator = c == '_' || c == '-' || char.IsWhiteSpace(c);
                bool isCamelBoundary = char.IsUpper(c) && current.Length > 0 &&
                                       char.IsLetterOrDigit(prev) && !char.IsUpper(prev);

                if (isSeparator)
                {
                    if (current.Length > 0) { words.Add(current.ToString()); current.Clear(); }
                }
                else
                {
                    if (isCamelBoundary) { words.Add(current.ToString()); current.Clear(); }
                    current.Append(c);
                }
                prev = c;
            }
            if (current.Length > 0) words.Add(current.ToString());

            for (int i = 0; i < words.Count; i++)
            {
                string w = words[i];
                words[i] = w.Length <= 1
                    ? w.ToUpperInvariant()
                    : char.ToUpperInvariant(w[0]) + w.Substring(1).ToLowerInvariant();
            }
            return string.Join(" ", words);
        }

        /// <summary>
        /// Sprite whose name matches the prefab, looked for beside the prefab first and then
        /// project-wide. Art is usually exported next to the model, so the near case is the
        /// common one and the wide search is only a fallback.
        /// </summary>
        static Sprite FindIconNear(string prefabPath, string prefabName)
        {
            string folder = System.IO.Path.GetDirectoryName(prefabPath)?.Replace("\\", "/");
            if (!string.IsNullOrEmpty(folder))
            {
                var near = FindSprite(prefabName, new[] { folder });
                if (near != null) return near;
            }
            return FindSprite(prefabName, null);
        }

        static Sprite FindSprite(string spriteName, string[] folders)
        {
            var guids = folders != null
                ? AssetDatabase.FindAssets($"{spriteName} t:Sprite", folders)
                : AssetDatabase.FindAssets($"{spriteName} t:Sprite");

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null && sprite.name == spriteName) return sprite;
            }
            return null;
        }

        /// <summary>Fills every empty base-language name from the item name. For rows made
        /// before this table existed.</summary>
        void FillBaseLanguage()
        {
            int filled = 0;
            foreach (var item in Assets)
            {
                if (item == null) continue;
                string before = item.nameTranslations != null
                    ? item.nameTranslations.GetFor(BaseLanguageId) : "";
                if (!string.IsNullOrEmpty(before)) continue;

                Undo.RecordObject(item, "Fill Base Language Name");
                MirrorBaseLanguage(item, null, item.itemName);
                EditorUtility.SetDirty(item);
                filled++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log(filled > 0
                ? $"[Items] Filled {filled} empty \"{BaseLanguageId}\" name(s) from the item name."
                : $"[Items] Every \"{BaseLanguageId}\" name was already set.");
        }

        // ── Database registration ─────────────────────────────────────────────
        protected override void OnAssetCreated(ItemData asset) => Register(asset);

        /// <summary>Adds every listed item to the database — repairs items made before this table.</summary>
        void RegisterAll()
        {
            int added = 0;
            foreach (var a in Assets)
                if (a != null && Register(a)) added++;

            AssetDatabase.SaveAssets();
            Debug.Log(added > 0
                ? $"[Items] Added {added} item(s) to the ItemDatabase."
                : "[Items] Every item was already registered.");
        }

        static bool Register(ItemData item)
        {
            if (item == null) return false;
            var db = FindDatabase();
            if (db == null)
            {
                Debug.LogWarning("[Items] No ItemDatabase asset in the project — create one via " +
                                 "Assets ▶ Create ▶ BuilderSystem ▶ Item Database, or saves will " +
                                 "not be able to resolve items.");
                return false;
            }
            if (db.items == null) db.items = new List<ItemData>();
            if (db.items.Contains(item)) return false;

            Undo.RecordObject(db, "Register Item");
            db.items.Add(item);
            EditorUtility.SetDirty(db);
            return true;
        }

        static bool InDatabase(ItemData item)
        {
            var db = FindDatabase();
            return db != null && db.items != null && db.items.Contains(item);
        }

        static ItemDatabase _cachedDb;

        /// <summary>
        /// The project's item database. Cached because it is asked for once per row per repaint,
        /// and a project-wide asset search at that rate would make the window crawl.
        /// </summary>
        static ItemDatabase FindDatabase()
        {
            if (_cachedDb != null) return _cachedDb;

            var guids = AssetDatabase.FindAssets("t:ItemDatabase");
            if (guids.Length == 0) return null;
            if (guids.Length > 1)
                Debug.LogWarning($"[Items] {guids.Length} ItemDatabase assets found — using the " +
                                 "first. Keep one, or the registry and the save may disagree.");

            _cachedDb = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
            return _cachedDb;
        }

        // ── Expanded row: description (with translations) + harvest types ─────
        protected override void DrawExpanded(ItemData item)
        {
            DrawDescriptionEditor(item);
            EditorGUILayout.Space(4f);
            DrawHarvestEditor(item);
        }

        static void DrawDescriptionEditor(ItemData item)
        {
            EditorGUILayout.LabelField("Description", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            string desc = EditorGUILayout.TextArea(item.description ?? "", GUILayout.MinHeight(40));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(item, "Edit Description");
                item.description = desc;
                EditorUtility.SetDirty(item);
            }

            var languageIds = ProjectLanguageIds();
            if (languageIds.Count == 0) return;

            if (item.descriptionTranslations == null) item.descriptionTranslations = new LocalizedText();

            foreach (var languageId in languageIds)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(languageId, GUILayout.Width(36));
                EditorGUI.BeginChangeCheck();
                string t = EditorGUILayout.TextArea(
                    item.descriptionTranslations.GetFor(languageId), GUILayout.MinHeight(32));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(item, "Edit Description Translation");
                    item.descriptionTranslations.SetFor(languageId, t);
                    EditorUtility.SetDirty(item);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        static void DrawHarvestEditor(ItemData item)
        {
            EditorGUILayout.LabelField("Harvestable resource types", EditorStyles.boldLabel);

            var list = new List<ResourceType>(item.canHarvest ?? new ResourceType[0]);
            int removeAt = -1;

            for (int i = 0; i < list.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                var res = (ResourceType)EditorGUILayout.ObjectField(
                    list[i], typeof(ResourceType), false, GUILayout.Width(200));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(item, "Edit Harvest Type");
                    list[i] = res;
                    item.canHarvest = list.ToArray();
                    EditorUtility.SetDirty(item);
                }
                if (GUILayout.Button("\u2212", GUILayout.Width(22))) removeAt = i;
                EditorGUILayout.EndHorizontal();
            }

            if (removeAt >= 0)
            {
                Undo.RecordObject(item, "Remove Harvest Type");
                list.RemoveAt(removeAt);
                item.canHarvest = list.ToArray();
                EditorUtility.SetDirty(item);
            }

            if (GUILayout.Button("+ Add resource type", GUILayout.Width(150)))
            {
                Undo.RecordObject(item, "Add Harvest Type");
                list.Add(null);
                item.canHarvest = list.ToArray();
                EditorUtility.SetDirty(item);
            }

            // Harvest numbers only mean something once the tool can harvest something.
            if (item.canHarvest == null || item.canHarvest.Length == 0) return;

            EditorGUI.BeginChangeCheck();
            float dmg = EditorGUILayout.FloatField("Damage", item.harvestDamage);
            float range = EditorGUILayout.FloatField("Range", item.harvestRange);
            float delay = EditorGUILayout.FloatField("Hit delay", item.hitDelay);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(item, "Edit Harvest Values");
                item.harvestDamage = dmg;
                item.harvestRange = range;
                item.hitDelay = delay;
                EditorUtility.SetDirty(item);
            }
        }

        // ── Translations ──────────────────────────────────────────────────────
        protected override void OnAutoTranslate()
        {
            var langs = ProjectLanguageIds();
            if (langs.Count == 0)
            {
                Debug.LogWarning("[Items] No languages found — add LocStrings assets first.");
                return;
            }

            // The base language is filled from the name itself, never translated.
            var toTranslate = new List<string>(langs);
            toTranslate.Remove(BaseLanguageId);

            foreach (var item in Assets)
            {
                if (item == null) continue;
                if (item.nameTranslations == null) item.nameTranslations = new LocalizedText();
                MirrorBaseLanguage(item, null, item.itemName);
                FillEmptyTranslations(item, item.itemName, item.nameTranslations, toTranslate);

                if (!string.IsNullOrEmpty(item.description))
                {
                    if (item.descriptionTranslations == null) item.descriptionTranslations = new LocalizedText();
                    FillEmptyTranslations(item, item.description, item.descriptionTranslations, toTranslate);
                }
            }
            AssetDatabase.SaveAssets();
        }
    }
}