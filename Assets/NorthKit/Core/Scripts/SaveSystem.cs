using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// One block in the save file: a module's opaque JSON under its key.
    /// <para><b>Why a string and not a nested object?</b> JsonUtility cannot serialize
    /// dictionaries or polymorphic types. Keeping each block as an already-serialized
    /// STRING sidesteps both — and enforces the architecture physically: Core literally
    /// cannot look inside a block, because to Core it is just text.</para>
    /// </summary>
    [System.Serializable]
    public class SaveBlock
    {
        public string key;
        public int version;
        public string json;
    }

    /// <summary>
    /// The on-disk shape. A flat class with a List of flat classes — the only thing
    /// JsonUtility is actually good at.
    /// </summary>
    [System.Serializable]
    public class SaveFile
    {
        /// <summary>File-format version. Bumped only when the CONTAINER changes, not a module.</summary>
        public int version = SaveSystem.FileVersion;

        /// <summary>Unix seconds, for save-slot UI. Not used by loading.</summary>
        public long savedAtUnix;

        public List<SaveBlock> blocks = new List<SaveBlock>();
    }

    /// <summary>
    /// The save engine. Add ONE of these to a persistent manager object in the scene.
    ///
    /// It walks <see cref="SaveRegistry"/>, asks every participant for its block, and
    /// hands the assembled file to an <see cref="ISaveProvider"/>. It never knows what
    /// any block contains.
    ///
    /// No autosave — that is a policy decision, and it belongs to the buyer. Call
    /// <see cref="Save"/> / <see cref="Load"/> from your own code (or use SaveDemoHotkey
    /// to try it out).
    /// </summary>
    [DisallowMultipleComponent]
    public class SaveSystem : MonoBehaviour
    {
        /// <summary>Version of the FILE CONTAINER (not of any module's block).</summary>
        public const int FileVersion = 1;

        public static SaveSystem Instance { get; private set; }

        [Tooltip("Default slot name used by Save()/Load() with no argument.")]
        public string defaultSlot = "save1";

        private ISaveProvider _provider;

        private static int _loadDepth;

        /// <summary>
        /// True while a load is in progress (and until the end of the frame — Unity
        /// defers Destroy, and OnDestroy hooks fire only after Load has already returned control).
        ///
        /// Systems that react to destruction MUST check this and stay silent: tearing
        /// down the scene for a load isn't gameplay. StorageChest, for instance, must
        /// not spill its contents onto the ground while it's being replaced.
        /// </summary>
        public static bool IsLoading => _loadDepth > 0;

        /// <summary>
        /// Raise the loading flag from FOREIGN code.
        ///
        /// Needed by a buyer who threw out SaveSystem and drives ISaveParticipant from
        /// their own save framework: without this, chests would spill items onto the
        /// ground while the scene is torn down, and it would look like a package bug rather than a missed call.
        ///
        ///     using (SaveSystem.LoadScope())
        ///     {
        ///         foreach (var p in SaveRegistry.Participants)
        ///             p.Restore(myFramework.Read(p.Key), myFramework.VersionOf(p.Key));
        ///     }
        ///
        /// The flag isn't cleared immediately, but at the end of the frame — for the
        /// same reason as above. Nested scopes are counted, so calls can be safely nested.
        /// </summary>
        public static System.IDisposable LoadScope() => new LoadScopeHandle();

        private sealed class LoadScopeHandle : System.IDisposable
        {
            public LoadScopeHandle() => _loadDepth++;

            public void Dispose()
            {
                var runner = Instance;
                if (runner != null && runner.isActiveAndEnabled)
                    runner.StartCoroutine(runner.ReleaseLoadDepthAtEndOfFrame());
                else
                    _loadDepth = Mathf.Max(0, _loadDepth - 1);
            }
        }

        IEnumerator ReleaseLoadDepthAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            _loadDepth = Mathf.Max(0, _loadDepth - 1);
        }

        /// <summary>Raised after a load has fully completed.</summary>
        public static event System.Action OnLoaded;

        /// <summary>Raised after a save has fully completed.</summary>
        public static event System.Action OnSaved;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Save] A SaveSystem already exists — destroying this duplicate.", this);
                Destroy(this);
                return;
            }
            Instance = this;

            // The registry check moved to Load(): Awake order between separate rigs is not
            // guaranteed, so warning here fired whenever CoreSettingsSection had not run its
            // own Awake yet — a false alarm, since the registry is only needed at load time,
            // by when every Awake has finished.
            _provider ??= new JsonFileSaveProvider();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Swap the storage backend (cloud, Steam, encrypted file, ...).</summary>
        public void SetProvider(ISaveProvider provider)
        {
            if (provider == null) return;
            _provider = provider;
        }

        /// <summary>The active provider (JsonFileSaveProvider unless replaced).</summary>
        public ISaveProvider Provider => _provider ??= new JsonFileSaveProvider();

        // ── Save ──────────────────────────────────────────────────────────────

        public bool Save() => Save(defaultSlot);

        /// <summary>Collect every participant's block and hand the file to the provider.</summary>
        public bool Save(string slot)
        {
            var file = new SaveFile
            {
                version = FileVersion,
                savedAtUnix = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            };

            foreach (var p in SaveRegistry.Participants)
            {
                string json;
                try
                {
                    json = p.Capture();
                }
                catch (System.Exception e)
                {
                    // One broken module must not cost the player the rest of the save.
                    Debug.LogError($"[Save] Participant \"{p.Key}\" threw while capturing — " +
                                   $"its block is omitted. {e}");
                    continue;
                }
                if (string.IsNullOrEmpty(json)) continue;

                file.blocks.Add(new SaveBlock { key = p.Key, version = p.Version, json = json });
            }

            string contents = JsonUtility.ToJson(file, prettyPrint: true);
            bool ok = Provider.Write(slot, contents);
            if (ok)
            {
                OnSaved?.Invoke();
            }
            return ok;
        }

        // ── Load ──────────────────────────────────────────────────────────────

        public bool Load() => Load(defaultSlot);

        /// <summary>Read the file and hand each block to whoever claims its key.</summary>
        public bool Load(string slot)
        {
            if (!ItemRegistry.IsReady)
                Debug.LogWarning("[Save] ItemRegistry is not initialized — items will be " +
                                 "skipped. Assign an ItemDatabase to CoreSettingsSection.database.", this);

            string contents = Provider.Read(slot);
            if (string.IsNullOrEmpty(contents))
            {
                return false;
            }

            SaveFile file;
            try
            {
                file = JsonUtility.FromJson<SaveFile>(contents);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Save] Slot \"{slot}\" is corrupt and was not loaded: {e.Message}");
                return false;
            }
            if (file == null || file.blocks == null)
            {
                Debug.LogError($"[Save] Slot \"{slot}\" is empty or malformed — not loaded.");
                return false;
            }

            if (file.version > FileVersion)
            {
                Debug.LogWarning($"[Save] Slot \"{slot}\" was written by a NEWER version of the " +
                                 $"save format (file {file.version} > supported {FileVersion}). " +
                                 "Loading anyway; some data may be ignored.");
            }

            using (LoadScope())
            {
                // Participants first, in Order: Core (world) → Builder (chests exist) →
                // Inventory (chests get filled).
                var participants = SaveRegistry.Participants;
                var claimed = new HashSet<string>();

                foreach (var p in participants)
                {
                    SaveBlock block = null;
                    foreach (var b in file.blocks)
                    {
                        if (b != null && b.key == p.Key) { block = b; break; }
                    }

                    if (block == null)
                    {
                        // The module is installed but the file has no block for it (e.g. saved
                        // before that module existed). Not an error — it just stays at defaults.
                        continue;
                    }

                    claimed.Add(p.Key);
                    try
                    {
                        p.Restore(block.json, block.version);
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"[Save] Participant \"{p.Key}\" threw while restoring — " +
                                       $"the rest of the save still loaded. {e}");
                    }
                }

                // Blocks nobody claimed: the buyer removed that package. Skip quietly (a log,
                // not an exception) — a missing module must never cost the player their file.
                foreach (var b in file.blocks)
                {
                    if (b == null || claimed.Contains(b.key)) continue;
                    Debug.LogWarning($"[Save] Block \"{b.key}\" has no module to receive it " +
                              "(package not installed?) — skipped.");
                }
            }

            OnLoaded?.Invoke();
            return true;
        }

        // ── Inspector buttons (right-click on the SaveSystem component) ────────────────
        // Bypass input: if this works but F5 doesn't, blame the hotkey, not the save.
        // Full name UnityEngine.ContextMenu: the project has its own BuilderSystem.ContextMenu.

#if UNITY_EDITOR
        [UnityEngine.ContextMenu("Save (default slot)")]
        void ContextSave()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Save] Play Mode only."); return; }
            Debug.Log($"[Save] Manual save. Participants registered: " +
                      $"{SaveRegistry.Participants.Count}");
            Save(defaultSlot);
            if (Provider is JsonFileSaveProvider json)
                Debug.Log($"[Save] File: {json.PathFor(defaultSlot)}");
        }
#endif

        [UnityEngine.ContextMenu("Load (default slot)")]
        void ContextLoad()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Save] Play Mode only."); return; }
            Load(defaultSlot);
        }

#if UNITY_EDITOR
        [UnityEngine.ContextMenu("Diagnose")]
        void ContextDiagnose()
        {
            Debug.Log($"[Save] Instance: {(Instance != null ? Instance.name : "NONE")}");
            Debug.Log($"[Save] ItemRegistry ready: {ItemRegistry.IsReady}" +
                      (ItemRegistry.IsReady ? "" : "  ← assign an ItemDatabase to CoreSettingsSection"));
            var ps = SaveRegistry.Participants;
            Debug.Log($"[Save] Participants: {ps.Count}");
            foreach (var p in ps)
                Debug.Log($"[Save]   • \"{p.Key}\" (Order {p.Order}, v{p.Version}) — {p.GetType().Name}");
            if (ps.Count == 0)
                Debug.LogError("[Save] NO participants at all. *SaveParticipant components " +
                               "aren't added to the scene, or their object is disabled (registration happens in OnEnable).");
            if (Provider is JsonFileSaveProvider json)
                Debug.Log($"[Save] Slot path \"{defaultSlot}\": {json.PathFor(defaultSlot)}");
        }
#endif

        /// <summary>True if [slot] exists on the active provider.</summary>
        public bool HasSave(string slot) => Provider.Exists(slot);

        /// <summary>All existing slots, newest first. For a save/load menu.</summary>
        public List<SaveInfo> ListSaves()
        {
            var list = new List<SaveInfo>();
            foreach (string slot in Provider.ListSlots())
            {
                var info = GetInfo(slot);
                if (info.HasValue) list.Add(info.Value);
            }
            list.Sort((a, b) => b.savedAtUnix.CompareTo(a.savedAtUnix));
            return list;
        }

        /// <summary>
        /// The header of a slot — version, timestamp, which modules are inside — WITHOUT
        /// restoring anything. A menu must be able to draw "Slot 2 — yesterday 21:14" without
        /// teleporting the player into that save first.
        ///
        /// Returns null if the slot is missing or corrupt (a corrupt slot is reported, not thrown).
        /// </summary>
        public SaveInfo? GetInfo(string slot)
        {
            string contents = Provider.Read(slot);
            if (string.IsNullOrEmpty(contents)) return null;

            SaveFile file;
            try
            {
                file = JsonUtility.FromJson<SaveFile>(contents);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Save] Slot \"{slot}\" is corrupt: {e.Message}");
                return null;
            }
            if (file == null) return null;

            var keys = new List<string>();
            if (file.blocks != null)
                foreach (var b in file.blocks)
                    if (b != null && !string.IsNullOrEmpty(b.key)) keys.Add(b.key);

            return new SaveInfo
            {
                slot = slot,
                version = file.version,
                savedAtUnix = file.savedAtUnix,
                blockKeys = keys.ToArray(),
            };
        }

        /// <summary>Delete [slot] on the active provider.</summary>
        public void DeleteSave(string slot) => Provider.Delete(slot);
    }
}