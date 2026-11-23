#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

namespace BuilderSystem
{
    /// <summary>
    /// First-time setup wizard for Builder System.
    /// Opens automatically on import (once per project). Reopen via:
    /// Tools → BuilderSystem → Setup → Setup Wizard
    ///
    /// SAFETY GUARANTEES (Asset Store):
    /// • Layers are only written into EMPTY user slots (8–31). Existing layers are reused, never renamed.
    /// • The collision matrix is modified ONLY through the public Physics.IgnoreLayerCollision API.
    ///   No direct serialization of DynamicsManager.asset — version-safe, touches only our pairs.
    /// • Only prefabs containing a WorldItem component and objects with a CharacterController
    ///   are re-layered. Nothing else in the buyer's project is modified.
    /// </summary>
    public class BuilderSystemSetup : EditorWindow
    {
        private const string PICKUP_LAYER_NAME  = "PickupItem";
        private const string PLAYER_LAYER_NAME  = "Player";
        private const string PREVIEW_LAYER_NAME = "BuildPreview";

        // Per-project flag (EditorUserSettings.asset), NOT EditorPrefs:
        // EditorPrefs is machine-wide and would suppress the wizard in the buyer's other projects.
        private const string SHOWN_KEY = "BuilderSystem.SetupShown.v4";

        public static string PickupLayerName  => PICKUP_LAYER_NAME;
        public static string PlayerLayerName  => PLAYER_LAYER_NAME;
        public static string PreviewLayerName => PREVIEW_LAYER_NAME;

        private enum SetupState { Welcome, Layers, Assign, Done }
        private SetupState _state = SetupState.Welcome;

        private int  _pickupLayerIndex  = -1;
        private int  _playerLayerIndex  = -1;
        private int  _previewLayerIndex = -1;
        private bool _pickupExists, _playerExists, _previewExists;
        private bool _matrixApplied;

        private string      _statusMessage = "";
        private MessageType _statusType    = MessageType.Info;

        private int _assignedPickup;
        private int _assignedPlayer;

        private Vector2  _scroll;
        private GUIStyle _titleStyle, _headerStyle, _bodyStyle;
        private bool     _stylesInit;

        // ── Auto-open on import ───────────────────────────────────────────────

        [InitializeOnLoadMethod]
        static void AutoOpen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorUserSettings.GetConfigValue(SHOWN_KEY) == "1") return;
            EditorApplication.delayCall += OpenWindow;
        }

        [MenuItem("Tools/NorthKit/Setup/Setup Wizard")]
        public static void OpenWindow()
        {
            var win = GetWindow<BuilderSystemSetup>(true, "Builder System Setup", true);
            win.minSize = new Vector2(500, 560);
            win.maxSize = new Vector2(500, 560);
            win.Show();
        }

        /// <summary>
        /// Recovery tool: restores the default collision matrix (everything collides),
        /// then re-applies Builder System rules. For projects where the matrix was
        /// previously corrupted by other tools or by hand.
        /// </summary>
        [MenuItem("Tools/NorthKit/Setup/Repair Collision Matrix")]
        public static void RepairCollisionMatrix()
        {
            bool ok = EditorUtility.DisplayDialog(
                "Repair Collision Matrix",
                "This will:\n\n" +
                "1. Enable collisions between ALL layers (Unity default state).\n" +
                "2. Re-apply Builder System rules:\n" +
                $"     • {PICKUP_LAYER_NAME} ↔ {PLAYER_LAYER_NAME} = no collision\n" +
                $"     • {PREVIEW_LAYER_NAME} ↔ everything = no collision\n\n" +
                "WARNING: any custom \"ignore collision\" pairs you configured " +
                "for other layers will be reset and must be re-disabled manually.\n\n" +
                "Continue?",
                "Repair", "Cancel");
            if (!ok) return;

            for (int i = 0; i < 32; i++)
                for (int j = i; j < 32; j++)
                    Physics.IgnoreLayerCollision(i, j, false);

            ApplyCollisionRules(verbose: false);
            SaveProjectSettings();

            Debug.Log("[BuilderSystem] Collision matrix restored to defaults, Builder System rules re-applied.");
            EditorUtility.DisplayDialog(
                "Repair Collision Matrix",
                "Done. Matrix restored to Unity defaults,\nBuilder System rules re-applied.",
                "OK");
        }

        void OnEnable() => RefreshLayerStatus();

        void InitStyles()
        {
            if (_stylesInit) return;
            _stylesInit  = true;
            _titleStyle  = new GUIStyle(EditorStyles.boldLabel) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, wordWrap = true };
            _bodyStyle   = new GUIStyle(EditorStyles.label)     { wordWrap = true, fontSize = 12, richText = true };
        }

        void OnGUI()
        {
            InitStyles();
            switch (_state)
            {
                case SetupState.Welcome: DrawWelcome(); break;
                case SetupState.Layers:  DrawLayers();  break;
                case SetupState.Assign:  DrawAssign();  break;
                case SetupState.Done:    DrawDone();    break;
            }
        }

        // ── Pages ─────────────────────────────────────────────────────────────

        void DrawWelcome()
        {
            DrawHeader("Welcome to Builder System");
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(
                "Thank you for purchasing Builder System!\n\n" +
                "This wizard will configure your project in 3 steps:\n",
                _bodyStyle);

            DrawCheckItem("Step 1 — Create physics layers (PickupItem, Player, BuildPreview)");
            DrawCheckItem("Step 2 — Auto-assign layers to Builder System objects");
            DrawCheckItem("Step 3 — Future WorldItem prefabs get the layer automatically on import");

            EditorGUILayout.Space(12);
            EditorGUILayout.HelpBox(
                "Safe for existing projects:\n" +
                "• No existing layers are renamed or overwritten.\n" +
                "• Only two specific collision-matrix rules are changed — the rest of the matrix is untouched.\n" +
                "• Reopen anytime: Tools → BuilderSystem → Setup → Setup Wizard",
                MessageType.Info);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space(8);
            DrawFooterButtons(
                ("Next →",       () => { _state = SetupState.Layers; RefreshLayerStatus(); }),
                ("Skip & Close", () => { MarkShown(); Close(); })
            );
        }

        void DrawLayers()
        {
            DrawHeader("Step 1 — Physics Layers");
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Current layer status:", _headerStyle);
            EditorGUILayout.Space(4);
            DrawLayerStatus(PICKUP_LAYER_NAME,  _pickupExists,  _pickupLayerIndex);
            DrawLayerStatus(PLAYER_LAYER_NAME,  _playerExists,  _playerLayerIndex);
            DrawLayerStatus(PREVIEW_LAYER_NAME, _previewExists, _previewLayerIndex);
            DrawMatrixStatus();
            EditorGUILayout.Space(10);

            int freeSlots = CountFreeUserLayers();
            int needed    = (!_pickupExists ? 1 : 0) + (!_playerExists ? 1 : 0) + (!_previewExists ? 1 : 0);

            if (freeSlots < needed)
                EditorGUILayout.HelpBox(
                    $"Not enough free layer slots ({freeSlots} free, {needed} needed).\n" +
                    "Free up layers in: Edit → Project Settings → Tags and Layers",
                    MessageType.Error);
            else if (needed == 0 && _matrixApplied)
                EditorGUILayout.HelpBox("Layers and collision rules are already configured!", MessageType.Info);
            else
                EditorGUILayout.HelpBox(
                    needed > 0
                        ? $"Will create {needed} layer(s) in free slot(s). No existing layers will be modified."
                        : "Layers exist — only collision rules will be applied.",
                    MessageType.Info);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Will apply:", _headerStyle);
            EditorGUILayout.Space(4);
            DrawCheckItem(!_pickupExists  ? $"Create \"{PICKUP_LAYER_NAME}\" in free slot"  : $"\"{PICKUP_LAYER_NAME}\" exists — will reuse");
            DrawCheckItem(!_playerExists  ? $"Create \"{PLAYER_LAYER_NAME}\" in free slot"  : $"\"{PLAYER_LAYER_NAME}\" exists — will reuse");
            DrawCheckItem(!_previewExists ? $"Create \"{PREVIEW_LAYER_NAME}\" in free slot" : $"\"{PREVIEW_LAYER_NAME}\" exists — will reuse");
            DrawCheckItem($"Matrix: {PICKUP_LAYER_NAME} ↔ {PLAYER_LAYER_NAME} = no collision (items don't push the player)");
            DrawCheckItem($"Matrix: {PREVIEW_LAYER_NAME} ↔ everything = no collision (render-only layer)");
            DrawCheckItem("All other matrix cells remain exactly as they are now");

            if (!string.IsNullOrEmpty(_statusMessage))
            { EditorGUILayout.Space(4); EditorGUILayout.HelpBox(_statusMessage, _statusType); }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space(8);

            bool canApply = freeSlots >= needed;
            DrawFooterButtons(
                ("← Back", () => _state = SetupState.Welcome),
                (canApply ? "Apply & Next →" : "Skip Layers", () =>
                {
                    if (canApply && !ApplyLayerSetup()) return;
                    _state = SetupState.Assign;
                }),
                ("Skip & Close", () => { MarkShown(); Close(); })
            );
        }

        void DrawAssign()
        {
            DrawHeader("Step 2 — Auto-Assign Layers");
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(8);

            RefreshLayerStatus();
            bool ready = _pickupExists && _playerExists;

            if (!ready)
            {
                EditorGUILayout.HelpBox(
                    "Layers not configured yet. Go back to Step 1 first.",
                    MessageType.Warning);
            }
            else
            {
                EditorGUILayout.LabelField("What will be assigned:", _headerStyle);
                EditorGUILayout.Space(4);
                DrawCheckItem($"All prefabs with a WorldItem component → layer \"{PICKUP_LAYER_NAME}\"");
                DrawCheckItem($"All scene objects with a CharacterController → layer \"{PLAYER_LAYER_NAME}\"");
                DrawCheckItem("Future WorldItem prefabs get the layer automatically on import");
                DrawCheckItem("All other prefabs and objects are not touched");

                EditorGUILayout.Space(10);
                EditorGUILayout.HelpBox(
                    "This scans all prefabs in the project.\n" +
                    "Only prefabs with WorldItem and scene objects with CharacterController are affected.",
                    MessageType.Info);

                if (_assignedPickup > 0 || _assignedPlayer > 0)
                {
                    EditorGUILayout.Space(6);
                    EditorGUILayout.HelpBox(
                        "Done! Assigned:\n" +
                        $"  • {_assignedPickup} prefab(s) → {PICKUP_LAYER_NAME}\n" +
                        $"  • {_assignedPlayer} object(s) → {PLAYER_LAYER_NAME}",
                        MessageType.Info);
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space(8);
            DrawFooterButtons(
                ("← Back", () => _state = SetupState.Layers),
                (ready ? "Auto-Assign Now" : "Skip", () =>
                {
                    if (ready) AutoAssignLayers();
                    _state = SetupState.Done;
                }),
                ("Skip & Close", () => { MarkShown(); Close(); })
            );
        }

        void DrawDone()
        {
            DrawHeader("Setup Complete!");
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(8);

            EditorGUILayout.HelpBox(
                "Builder System is ready to use!\n\n" +
                "New WorldItem prefabs will automatically receive the PickupItem layer " +
                "when imported into your project.",
                MessageType.Info);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("If you add new objects manually:", _headerStyle);
            EditorGUILayout.Space(4);
            DrawCheckItem($"WorldItem prefabs → Layer: {PICKUP_LAYER_NAME}");
            DrawCheckItem($"Player GameObject → Layer: {PLAYER_LAYER_NAME}");
            DrawCheckItem("Terrain / environment → Layer: Default (unchanged)");

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Quick Reference", _headerStyle);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(
                "• Reopen wizard:    Tools → BuilderSystem → Setup → Setup Wizard\n" +
                "• Fix broken physics: Tools → BuilderSystem → Setup → Repair Collision Matrix\n" +
                "• Physics Matrix:   Edit → Project Settings → Physics\n" +
                "• Layer Manager:    Edit → Project Settings → Tags and Layers",
                _bodyStyle);

            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space(8);
            DrawFooterButtons(
                ("← Back", () => _state = SetupState.Assign),
                ("Close",  () => { MarkShown(); Close(); })
            );
        }

        // ── Layer logic ───────────────────────────────────────────────────────

        void RefreshLayerStatus()
        {
            _pickupLayerIndex  = LayerMask.NameToLayer(PICKUP_LAYER_NAME);
            _playerLayerIndex  = LayerMask.NameToLayer(PLAYER_LAYER_NAME);
            _previewLayerIndex = LayerMask.NameToLayer(PREVIEW_LAYER_NAME);
            _pickupExists      = _pickupLayerIndex  != -1;
            _playerExists      = _playerLayerIndex  != -1;
            _previewExists     = _previewLayerIndex != -1;

            _matrixApplied = _pickupExists && _playerExists &&
                             Physics.GetIgnoreLayerCollision(_pickupLayerIndex, _playerLayerIndex);
        }

        bool ApplyLayerSetup()
        {
            // 1. Create missing layers in TagManager (public, stable format: array of 32 strings).
            var tagAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagAssets == null || tagAssets.Length == 0)
            {
                _statusMessage = "Could not load TagManager.asset.";
                _statusType    = MessageType.Error;
                return false;
            }

            var tagManager = new SerializedObject(tagAssets[0]);
            var layers     = tagManager.FindProperty("layers");
            if (layers == null || !layers.isArray || layers.arraySize < 32)
            {
                _statusMessage = "Unexpected TagManager format — create layers manually:\n" +
                                 "Edit → Project Settings → Tags and Layers.";
                _statusType    = MessageType.Error;
                return false;
            }

            if (!EnsureLayer(layers, PICKUP_LAYER_NAME,  ref _pickupLayerIndex,  ref _pickupExists))  return Fail(PICKUP_LAYER_NAME);
            if (!EnsureLayer(layers, PLAYER_LAYER_NAME,  ref _playerLayerIndex,  ref _playerExists))  return Fail(PLAYER_LAYER_NAME);
            if (!EnsureLayer(layers, PREVIEW_LAYER_NAME, ref _previewLayerIndex, ref _previewExists)) return Fail(PREVIEW_LAYER_NAME);

            tagManager.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();

            // 2. Apply collision rules on the next editor tick — freshly created layers
            //    need one frame before LayerMask.NameToLayer resolves them.
            EditorApplication.delayCall += () =>
            {
                RefreshLayerStatus();
                ApplyCollisionRules(verbose: true);
                SaveProjectSettings();
            };

            _statusMessage = "Layers created, collision rules applied.";
            _statusType    = MessageType.Info;
            return true;

            bool Fail(string layerName)
            {
                _statusMessage = $"No free layer slot for \"{layerName}\".";
                _statusType    = MessageType.Error;
                return false;
            }
        }

        static bool EnsureLayer(SerializedProperty layers, string name, ref int index, ref bool exists)
        {
            if (exists) return true;

            for (int i = 8; i < 32; i++)
            {
                var slot = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = name;
                    index  = i;
                    exists = true;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The ONLY place the collision matrix is changed.
        /// Uses exclusively the public Physics.IgnoreLayerCollision API:
        /// it modifies exactly the requested pair and is stable across Unity versions.
        /// Never serialize DynamicsManager.asset by hand — its internal format is
        /// undocumented and writing it directly can corrupt the whole matrix.
        /// </summary>
        static void ApplyCollisionRules(bool verbose)
        {
            int pickup  = LayerMask.NameToLayer(PICKUP_LAYER_NAME);
            int player  = LayerMask.NameToLayer(PLAYER_LAYER_NAME);
            int preview = LayerMask.NameToLayer(PREVIEW_LAYER_NAME);

            if (pickup == -1 || player == -1)
            {
                Debug.LogWarning("[BuilderSystem] Layers not found — collision rules skipped. Run the Setup Wizard.");
                return;
            }

            // Rule 1: items must not push the player.
            Physics.IgnoreLayerCollision(pickup, player, true);

            // Rule 2: BuildPreview is render-only (PreviewRenderer culling) — no physics at all.
            if (preview != -1)
                for (int i = 0; i < 32; i++)
                    Physics.IgnoreLayerCollision(preview, i, true);

            if (verbose)
                Debug.Log($"[BuilderSystem] Collision rules applied: " +
                          $"{PICKUP_LAYER_NAME} ↔ {PLAYER_LAYER_NAME} off, {PREVIEW_LAYER_NAME} ↔ all off. " +
                          "All other matrix cells untouched.");
        }

        static void SaveProjectSettings()
        {
            // Persists the DynamicsManager changes made via Physics.IgnoreLayerCollision.
            AssetDatabase.SaveAssets();
        }

        // ── Auto-assign ───────────────────────────────────────────────────────

        void AutoAssignLayers()
        {
            _assignedPickup = 0;
            _assignedPlayer = 0;

            int pickupLayer = LayerMask.NameToLayer(PICKUP_LAYER_NAME);
            int playerLayer = LayerMask.NameToLayer(PLAYER_LAYER_NAME);
            if (pickupLayer == -1 || playerLayer == -1) return;

            // 1. PickupItem layer → all prefab assets containing WorldItem.
            string[] guids = AssetDatabase.FindAssets("t:Prefab");
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    EditorUtility.DisplayProgressBar("Builder System", $"Scanning prefabs… {i + 1}/{guids.Length}", (float)i / guids.Length);

                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null) continue;
                    if (prefab.GetComponentInChildren<WorldItem>(true) == null) continue;

                    if (SetLayerRecursive(prefab, pickupLayer))
                    {
                        PrefabUtility.SavePrefabAsset(prefab);
                        _assignedPickup++;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            // 2. Player layer → root objects with CharacterController in open scenes.
            //    Root only: children (camera, weapon sockets, etc.) keep their layers.
            var controllers = Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include);
            foreach (var cc in controllers)
            {
                if (cc.gameObject.layer != playerLayer)
                {
                    Undo.RecordObject(cc.gameObject, "Assign Player layer");
                    cc.gameObject.layer = playerLayer;
                    EditorUtility.SetDirty(cc.gameObject);
                    _assignedPlayer++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[BuilderSystem] Auto-assign: {_assignedPickup} WorldItem prefab(s) → {PICKUP_LAYER_NAME}, " +
                      $"{_assignedPlayer} CharacterController object(s) → {PLAYER_LAYER_NAME}");
        }

        /// <summary>Sets the layer on the whole hierarchy. Returns true if anything changed.</summary>
        internal static bool SetLayerRecursive(GameObject go, int layer)
        {
            bool changed = false;
            if (go.layer != layer) { go.layer = layer; changed = true; }
            foreach (Transform child in go.transform)
                changed |= SetLayerRecursive(child.gameObject, layer);
            return changed;
        }

        int CountFreeUserLayers()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return 0;

            var layers = new SerializedObject(assets[0]).FindProperty("layers");
            if (layers == null || !layers.isArray || layers.arraySize < 32) return 0;

            int count = 0;
            for (int i = 8; i < 32; i++)
                if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
                    count++;
            return count;
        }

        // ── UI helpers ────────────────────────────────────────────────────────

        void DrawHeader(string title)
        {
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField(title, _titleStyle ?? EditorStyles.boldLabel, GUILayout.Height(28));
            EditorGUILayout.Space(4);
            EditorGUI.DrawRect(EditorGUILayout.GetControlRect(false, 1f), new Color(0.4f, 0.4f, 0.4f, 0.5f));
            EditorGUILayout.Space(4);
        }

        void DrawCheckItem(string text)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("✓", GUILayout.Width(20));
            EditorGUILayout.LabelField(text, _bodyStyle ?? EditorStyles.label);
            EditorGUILayout.EndHorizontal();
        }

        void DrawLayerStatus(string layerName, bool exists, int index)
        {
            EditorGUILayout.BeginHorizontal();
            var old = GUI.color;
            GUI.color = exists ? new Color(0.3f, 0.8f, 0.3f) : new Color(0.9f, 0.5f, 0.2f);
            GUILayout.Label(exists ? "●" : "○", GUILayout.Width(20));
            GUI.color = old;
            EditorGUILayout.LabelField(
                exists ? $"\"{layerName}\" — found at index {index}"
                       : $"\"{layerName}\" — not found, will be created",
                _bodyStyle ?? EditorStyles.label);
            EditorGUILayout.EndHorizontal();
        }

        void DrawMatrixStatus()
        {
            if (!_pickupExists || !_playerExists) return;

            EditorGUILayout.BeginHorizontal();
            var old = GUI.color;
            GUI.color = _matrixApplied ? new Color(0.3f, 0.8f, 0.3f) : new Color(0.9f, 0.5f, 0.2f);
            GUILayout.Label(_matrixApplied ? "●" : "○", GUILayout.Width(20));
            GUI.color = old;
            EditorGUILayout.LabelField(
                _matrixApplied
                    ? $"Matrix rule {PICKUP_LAYER_NAME} ↔ {PLAYER_LAYER_NAME} — already applied"
                    : $"Matrix rule {PICKUP_LAYER_NAME} ↔ {PLAYER_LAYER_NAME} — will be applied",
                _bodyStyle ?? EditorStyles.label);
            EditorGUILayout.EndHorizontal();
        }

        void DrawFooterButtons(params (string label, System.Action action)[] buttons)
        {
            EditorGUI.DrawRect(EditorGUILayout.GetControlRect(false, 1f), new Color(0.4f, 0.4f, 0.4f, 0.5f));
            EditorGUILayout.Space(8);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            foreach (var (label, action) in buttons)
            {
                if (GUILayout.Button(label, GUILayout.Height(30), GUILayout.MinWidth(120)))
                    action?.Invoke();
                GUILayout.Space(4);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(8);
        }

        void MarkShown() => EditorUserSettings.SetConfigValue(SHOWN_KEY, "1");
    }

    // ── Auto-assign on import ─────────────────────────────────────────────────

    /// <summary>
    /// Automatically assigns the PickupItem layer to any newly imported
    /// prefab that contains a WorldItem component.
    /// Modification is deferred to the next editor tick — changing assets
    /// inside OnPostprocessAllAssets can trigger re-import loops.
    /// </summary>
    public class WorldItemPostprocessor : AssetPostprocessor
    {
        static readonly List<string> _pending = new List<string>();

        static void OnPostprocessAllAssets(
            string[] imported, string[] deleted,
            string[] moved,    string[] movedFrom)
        {
            if (LayerMask.NameToLayer(BuilderSystemSetup.PickupLayerName) == -1) return; // setup not done yet

            bool queued = false;
            foreach (string path in imported)
            {
                if (!path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (!_pending.Contains(path)) { _pending.Add(path); queued = true; }
            }

            if (queued) EditorApplication.delayCall += ProcessPending;
        }

        static void ProcessPending()
        {
            int pickupLayer = LayerMask.NameToLayer(BuilderSystemSetup.PickupLayerName);
            if (pickupLayer == -1) { _pending.Clear(); return; }

            foreach (string path in _pending)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                if (prefab.GetComponentInChildren<WorldItem>(true) == null) continue;

                if (BuilderSystemSetup.SetLayerRecursive(prefab, pickupLayer))
                {
                    PrefabUtility.SavePrefabAsset(prefab);
                    Debug.Log($"[BuilderSystem] Auto-assigned {BuilderSystemSetup.PickupLayerName} layer to: {prefab.name}");
                }
            }
            _pending.Clear();
        }
    }
}
#endif