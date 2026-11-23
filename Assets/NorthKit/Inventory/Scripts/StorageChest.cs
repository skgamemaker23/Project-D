using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Put this on a chest prefab. While the player looks at the chest (camera
    /// raycast) and is within [interactDistance] of it, a hint ("Open [E]")
    /// shows; pressing the interact key opens the storage window (Inventory +
    /// Storage, no Craft) sized for [slotCount] slots, via UIWindowManager.
    ///
    /// Distance is measured from the PLAYER, not the camera, so third-person
    /// (camera pulled back) behaves the same as first-person. The chest needs a
    /// Collider for the raycast to hit. Slot count is per-instance.
    ///
    /// The view ray comes from the scene's ICameraModeProvider (via CameraModeProvider), not from
    /// Camera.main — a chest is not on the player, so it can't GetComponent the provider itself.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class StorageChest : MonoBehaviour, ISlotSnapshot, ISaveIdentified
    {
        [HideInInspector, SerializeField] private SaveId _saveId;

        /// <summary>Stable chest id between saves (ISaveIdentified).</summary>
        public string SaveId => _saveId.Value;

        /// <summary>Overwrite the id. Called by Builder (via ISaveIdentified)
        /// when it recreates a chest built by the player.</summary>
        public void SetSaveId(string id) => _saveId.Assign(id);

        void OnValidate() => _saveId.EnsureAssigned();
        [Header("Storage")]
        [Tooltip("How many slots this chest has (8 / 12 / 16 / ...).")]
        public int slotCount = 12;

        [System.Serializable]
        public struct StartingItem
        {
            public ItemData item;
            [Min(1)] public int amount;
        }

        [Header("Starting Contents")]
        [Tooltip("Items the chest is filled with AT GAME START — set in the inspector in Edit " +
                 "mode (e.g. seeds in the demo scene, so they aren't scattered on the ground). " +
                 "Laid out in Awake via AddItem (respects stack/capacity). Not to be confused " +
                 "with edits made in Play — those roll back on Stop; this is SCENE DATA, so it " +
                 "loads on every run. NOT applied when loading a save (to avoid duplicating with the saved contents).")]
        public StartingItem[] startingItems;

        public enum DestroyBehavior
        {
            [Tooltip("Spill all contents onto the ground when the chest is destroyed.")]
            DropOnGround,
            [Tooltip("Destroy contents along with the chest (hardcore — items are lost).")]
            DestroyContents,
        }

        [Header("On Destroy")]
        [Tooltip("What happens to the items when the chest is destroyed.")]
        public DestroyBehavior onDestroy = DestroyBehavior.DropOnGround;
        [Tooltip("Optional. Prefab spawned per dropped item when spilling. " +
                 "If null, falls back to each item's own dropPrefab, then the player's worldItemDropPrefab.")]
        public GameObject dropPrefabOverride;
        [Tooltip("Scatter radius (m) for spilled items around the chest.")]
        public float dropScatterRadius = 0.6f;

        // The chest's contents. Embedded directly so a buyer only needs to drop
        // ONE component (StorageChest) on their prefab — data + interaction + hint
        // all live here. Hidden from the Inspector: it's runtime data, sized
        // automatically from slotCount, not meant to be edited by hand.
        [HideInInspector][SerializeField] private SlotGrid _grid = new SlotGrid();

        /// <summary>Raised whenever the chest contents change (for UI refresh).</summary>
        public event System.Action OnStorageChanged;

        /// <summary>The chest's slot grid (kept sized to slotCount).</summary>
        public SlotGrid Grid
        {
            get { EnsureGridSized(); return _grid; }
        }

        void EnsureGridSized()
        {
            if (_grid == null) _grid = new SlotGrid();
            if (_grid.Count != slotCount) _grid.Resize(slotCount);
        }

        /// <summary>Adds items to the chest; returns the amount that didn't fit.</summary>
        public int AddItem(ItemData item, int amount)
        {
            EnsureGridSized();
            int leftover = _grid.TryAdd(item, amount);
            if (leftover != amount) OnStorageChanged?.Invoke();
            return leftover;
        }

        /// <summary>
        /// Like <see cref="AddItem(ItemData, int)"/>, but preserves per-instance durability —
        /// used when moving an already-worn tool into the chest instead of a fresh one.
        /// </summary>
        public int AddItem(ItemData item, int amount, float durability)
        {
            EnsureGridSized();
            int leftover = _grid.TryAddPreservingDurability(item, amount, durability);
            if (leftover != amount) OnStorageChanged?.Invoke();
            return leftover;
        }

        /// <summary>Removes items from the chest; returns the amount not removed.</summary>
        public int RemoveItem(ItemData item, int amount)
        {
            EnsureGridSized();
            int leftover = _grid.TryRemove(item, amount);
            if (leftover != amount) OnStorageChanged?.Invoke();
            return leftover;
        }

        /// <summary>Notifies listeners that contents changed (after a direct slot edit).</summary>
        public void NotifyChanged() => OnStorageChanged?.Invoke();

        // Save snapshot (ISlotSnapshot).

        public IReadOnlyList<InventorySlotSnapshot> GetSnapshot()
        {
            EnsureGridSized();
            var list = new List<InventorySlotSnapshot>();
            var slots = _grid.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s == null || s.IsEmpty) continue;
                list.Add(new InventorySlotSnapshot(s.item, s.quantity, i, "", "", s.currentDurability));
            }
            return list;
        }

        public void LoadSnapshot(IReadOnlyList<InventorySlotSnapshot> slots)
        {
            EnsureGridSized();
            _grid.Clear();
            if (slots != null)
            {
                var g = _grid.Slots;
                foreach (var snap in slots)
                {
                    if (snap.item == null || snap.quantity <= 0) continue;
                    if (snap.index >= 0 && snap.index < g.Count)
                    {
                        g[snap.index].item = snap.item;
                        g[snap.index].quantity = snap.quantity;
                        g[snap.index].currentDurability = snap.durability;
                    }
                    else
                    {
                        _grid.TryAdd(snap.item, snap.quantity);
                    }
                }
            }
            OnStorageChanged?.Invoke();
        }


        /// <summary>True if the chest holds no items.</summary>
        public bool IsEmpty
        {
            get
            {
                EnsureGridSized();
                foreach (var s in _grid.Slots)
                    if (s != null && !s.IsEmpty) return false;
                return true;
            }
        }

        /// <summary>
        /// Spawns every stored stack as a world pickup scattered around the chest,
        /// then empties the chest. Called automatically on destroy when
        /// onDestroy = DropOnGround; can also be called manually.
        /// </summary>
        public void SpillContents()
        {
            EnsureGridSized();
            foreach (var slot in _grid.Slots)
            {
                if (slot == null || slot.IsEmpty) continue;
                SpawnPickup(slot.item, slot.quantity);
                slot.Clear();
            }
            OnStorageChanged?.Invoke();
        }

        void SpawnPickup(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return;

            GameObject prefab = dropPrefabOverride != null ? dropPrefabOverride
                              : (item.dropPrefab != null ? item.dropPrefab
                              : (PlayerInventory.Instance != null ? PlayerInventory.Instance.worldItemDropPrefab : null));

            Vector2 r = Random.insideUnitCircle * Mathf.Max(0f, dropScatterRadius);
            Vector3 pos = transform.position + Vector3.up * 0.5f + new Vector3(r.x, 0f, r.y);

            GameObject go;
            if (prefab != null)
                go = Instantiate(prefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            else
            {
                go = new GameObject($"Drop_{item.itemName}");
                go.transform.position = pos;
                var col = go.AddComponent<SphereCollider>();
                col.radius = 0.25f;
            }

            var wi = go.GetComponent<WorldItem>() ?? go.AddComponent<WorldItem>();
            wi.itemData = item;
            wi.quantity = amount;
            wi.dropEndTime = Time.time + 0.5f;
            wi.addRigidbody = true;
            wi.initialImpulse = Vector3.up * 2f + new Vector3(r.x, 0f, r.y);
        }

        void OnDestroy()
        {
            if (!Application.isPlaying) return;
            if (SaveSystem.IsLoading) return;

            // The scene is already unloading (Play Mode stopping, scene change, quitting).
            // Spawning from OnDestroy at this point isn't allowed — Unity complains
            // "Some objects were not cleaned up when closing the scene".
            // There's nowhere to spill the contents anyway: the world dies along with the chest.
            if (!gameObject.scene.isLoaded) return;

            if (onDestroy == DestroyBehavior.DropOnGround)
                SpillContents();
        }

        [Header("Interaction")]
        [Tooltip("Max distance (m) from the PLAYER at which the chest can be opened.")]
        public float interactDistance = 3.5f;
        [Tooltip("Max raycast length from the camera (should be >= camera-to-chest in 3rd person).")]
        public float maxRaycastDistance = 30f;
        [Tooltip("Optional. If assigned, uses its remapped interact key; else default E.")]
        public InputConfig inputConfig;
        [Tooltip("Optional explicit manager. If null, found automatically.")]
        public UIWindowManager windowManager;
        [Tooltip("Optional explicit camera. If null, uses the active camera from the scene's " +
                 "ICameraModeProvider (CameraModeSwitcher), falling back to Camera.main.")]
        public Camera interactionCamera;
        [Tooltip("Optional. Player transform for distance checks. If null, uses PlayerInventory.")]
        public Transform player;

        [Header("Hint")]
        [Tooltip("Show the on-screen interaction hint while looking at the chest.")]
        public bool showHint = true;
        [Tooltip("Prompt text before the key (e.g. \"Open\"). Shown via the shared HintSystem.")]
        public string interactPrompt = "Open";

        bool _isLookedAt;

        void Awake()
        {
            if (windowManager == null) windowManager = FindAnyObjectByType<UIWindowManager>();
            ApplyStartingItems();
        }

        // Fills the chest with its starting contents (Option 1: every run). Skipped when
        // loading a save — otherwise the starting items would duplicate with the saved
        // contents arriving via LoadSnapshot. For a demo scene with no saves, it just lays out the list at start.
        bool _startingApplied;
        void ApplyStartingItems()
        {
            if (_startingApplied) return;
            _startingApplied = true;
            if (SaveSystem.IsLoading) return;               // the save fills it itself via LoadSnapshot
            if (startingItems == null || startingItems.Length == 0) return;

            EnsureGridSized();
            foreach (var s in startingItems)
            {
                if (s.item == null || s.amount <= 0) continue;
                AddItem(s.item, s.amount);                  // respects stack/capacity; drops the excess
            }
        }

        void Update()
        {
            _isLookedAt = IsPlayerLookingAtChest();
            if (_isLookedAt && InteractPressed() && windowManager != null)
            {
                EnsureGridSized();
                windowManager.OpenStorage(this);
            }

            if (showHint && _isLookedAt && !UIInputGate.Block)
            {
                KeyCode key = inputConfig != null ? inputConfig.interact : KeyCode.E;
                string promptLabel = LocalizationManager.Current != null ? LocalizationManager.Current.interactOpen : null;
                if (string.IsNullOrEmpty(promptLabel)) promptLabel = interactPrompt;
                HintSystem.SetPrompt($"{promptLabel}  [{key}]");
            }
        }

        /// <summary>
        /// True if the camera's forward ray hits this chest first AND the player
        /// is within interactDistance of it.
        /// </summary>
        bool IsPlayerLookingAtChest()
        {
            // Explicit override wins; otherwise ask the mode provider which camera is actually
            // driving the view. Camera.main is the LAST resort, not the default: it resolves by
            // the MainCamera tag, so a stray tagged camera left in the scene would silently make
            // every chest un-openable, with no error to point at.
            var cam = interactionCamera != null ? interactionCamera : CameraModeProvider.ActiveCamera();
            if (cam == null) return false;

            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.Raycast(ray, out var hit, maxRaycastDistance)) return false;
            if (hit.collider == null) return false;
            if (hit.collider.gameObject != gameObject && !hit.collider.transform.IsChildOf(transform))
                return false;

            // Distance from the player (not the camera) so 3rd-person matches 1st.
            Transform p = player != null ? player
                        : (PlayerInventory.Instance != null ? PlayerInventory.Instance.transform : null);
            if (p == null) return true;   // no player ref — fall back to "looked at" only
            return Vector3.Distance(p.position, transform.position) <= interactDistance;
        }

        bool InteractPressed()
        {
            KeyCode key = inputConfig != null ? inputConfig.interact : KeyCode.E;
            if (inputConfig != null) return inputConfig.GetKeyDown(key);
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.E);
#endif
        }

    }
}