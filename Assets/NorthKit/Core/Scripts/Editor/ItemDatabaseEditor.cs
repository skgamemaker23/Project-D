using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Inspector for <see cref="ItemDatabase"/>: adds a project scan that auto-collects every
    /// ItemData asset, and surfaces id problems (duplicates / empty) so saves stay reliable.
    /// Editor-only — lives in the BuilderSystem.Core.Editor assembly and ships as tooling.
    /// </summary>
    [CustomEditor(typeof(ItemDatabase))]
    public class ItemDatabaseEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var db = (ItemDatabase)target;

            EditorGUILayout.Space();
            if (GUILayout.Button("Scan project for items"))
                Scan(db);

            EditorGUILayout.HelpBox(
                "The list updates AUTOMATICALLY when an ItemData is created/deleted/renamed " +
                "(ItemDatabaseAutoScan). The button above is for a manual rescan.",
                MessageType.None);

            ReportIdIssues(db);
        }

        /// <summary>Rebuilds one database's list from every ItemData in the project. Public —
        /// called by both the button and the auto-postprocessor, so the logic stays in one place.</summary>
        public static void Scan(ItemDatabase db)
        {
            if (db == null) return;

            string[] guids = AssetDatabase.FindAssets("t:ItemData");
            var found = new List<ItemData>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (item != null) found.Add(item);
            }

            // Nothing changed — don't touch the asset (so auto-scan doesn't spawn extra edits/commits).
            if (SameList(db.items, found)) return;

            Undo.RecordObject(db, "Scan items");
            db.items = found;
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssetIfDirty(db);
        }

        /// <summary>Rescans EVERY ItemDatabase in the project (there can be several — per-level).</summary>
        public static void RescanAll()
        {
            string[] dbGuids = AssetDatabase.FindAssets("t:ItemDatabase");
            for (int i = 0; i < dbGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(dbGuids[i]);
                var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(path);
                if (db != null) Scan(db);
            }
        }

        static bool SameList(List<ItemData> a, List<ItemData> b)
        {
            if (a == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        static void ReportIdIssues(ItemDatabase db)
        {
            if (db.items == null) return;

            var seen = new HashSet<string>();
            var duplicates = new HashSet<string>();
            int emptyCount = 0;

            for (int i = 0; i < db.items.Count; i++)
            {
                var item = db.items[i];
                if (item == null) continue;
                if (string.IsNullOrEmpty(item.id)) { emptyCount++; continue; }
                if (!seen.Add(item.id)) duplicates.Add(item.id);
            }

            if (emptyCount > 0)
                EditorGUILayout.HelpBox(
                    emptyCount + " item(s) have an empty id. Select each asset once to auto-fill it.",
                    MessageType.Warning);

            if (duplicates.Count > 0)
                EditorGUILayout.HelpBox(
                    "Duplicate ids (only the last wins at runtime): " + string.Join(", ", duplicates),
                    MessageType.Warning);
        }
    }

    /// <summary>
    /// Keeps every ItemDatabase up to date WITHOUT a manual "Scan": when an ItemData
    /// asset is created / deleted / moved / renamed in the project, it rescans the
    /// databases automatically. So a buyer just creates items and the database fills
    /// itself in — critical for the package's UX.
    ///
    /// Filtered by ItemData: if none of the changed paths relate to ItemData/ItemDatabase,
    /// do nothing (no slowdown on importing textures, models, etc.).
    /// </summary>
    class ItemDatabaseAutoScan : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(
            string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!TouchesItems(imported) && !TouchesItems(deleted)
                && !TouchesItems(moved) && !TouchesItems(movedFrom))
                return;

            // Deferred: assets can't be changed/saved directly during OnPostprocess.
            EditorApplication.delayCall += () =>
            {
                ItemDatabaseEditor.RescanAll();
                ItemRegistry.Initialize(FindActiveDatabase());
            };
        }

        // Does the path relate to ItemData or ItemDatabase? Cheap — by the .asset
        // extension + the type check already happens in the scan; this is just a coarse filter to avoid running a scan on unrelated imports.
        static bool TouchesItems(string[] paths)
        {
            if (paths == null) return false;
            foreach (var p in paths)
            {
                if (string.IsNullOrEmpty(p) || !p.EndsWith(".asset")) continue;
                var t = AssetDatabase.GetMainAssetTypeAtPath(p);
                if (t == typeof(ItemData) || t == typeof(ItemDatabase)) return true;
                // A deleted asset no longer reports its type — we react to any .asset just in case.
                if (t == null) return true;
            }
            return false;
        }

        static ItemDatabase FindActiveDatabase()
        {
            string[] g = AssetDatabase.FindAssets("t:ItemDatabase");
            if (g.Length == 0) return null;
            // The first one found — if there are several databases, its own runtime start
            // point calls Initialize anyway; here we're only refreshing the lookup so editor checks stay accurate.
            return AssetDatabase.LoadAssetAtPath<ItemDatabase>(AssetDatabase.GUIDToAssetPath(g[0]));
        }
    }
}