using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Spawns/positions the 3D hand model (ItemData.handPrefab) for whatever is
    /// equipped in EACH hand slot (right + left) independently. Right hand
    /// typically holds a tool; left hand typically holds the torch — but this
    /// just mirrors whatever EquipRow.RightHand / EquipRow.LeftHand contain, so
    /// it stays correct regardless of which item ends up where.
    ///
    /// The item sits at the socket's origin with zero local position/rotation —
    /// all fitting lives in the socket's own Transform, moved by hand in the
    /// scene (use "Preview item in hand" from the component's context menu).
    /// No assumptions about the character's rig: bone names, axes and scale
    /// don't matter. The item keeps its authored world size whatever scale the
    /// bone chain has. Limitation: non-uniform scale (x, y, z differ) anywhere
    /// in the socket's parent chain can't be compensated — the item skews when
    /// the bones rotate. A warning is logged if that's detected.
    /// </summary>
    public class EquipmentManager : MonoBehaviour
    {
        [Header("Hand Sockets")]
        [Tooltip("Empty object inside the right hand bone. The item sits at its origin — move/rotate " +
                 "this object in the scene to fit the grip. If a bone is assigned, an empty child is created.")]
        public Transform rightHandBone;
        [Tooltip("Empty object inside the left hand bone. The item sits at its origin — move/rotate " +
                 "this object in the scene to fit the grip. If a bone is assigned, an empty child is created.")]
        public Transform leftHandBone;

        [Header("Edit Mode Preview")]
        [Tooltip("Item shown in the right hand by the \"Preview item in hand\" context menu. Editor only.")]
        public ItemData previewRightItem;
        [Tooltip("Item shown in the left hand by the \"Preview item in hand\" context menu. Editor only.")]
        public ItemData previewLeftItem;

        const string PreviewPrefix = "[Preview] ";
        const float ScaleEpsilon = 1e-6f;
        const float UniformTolerance = 1e-3f;

        private PlayerInventory inventory;
        private GameObject currentRightHandObject;
        private GameObject currentLeftHandObject;
        private ItemData currentRightItem;
        private ItemData currentLeftItem;

        void Awake()
        {
            inventory = GetComponent<PlayerInventory>();

            // Runtime only (no ExecuteInEditMode). A bone assigned instead of a socket gets a
            // temporary empty child for this run; the persistent one is made by the preview.
            rightHandBone = ResolveSocket(rightHandBone, "Right");
            leftHandBone = ResolveSocket(leftHandBone, "Left");

#if UNITY_EDITOR
            // With "Enter Play Mode Options" (no scene reload) an edit-mode preview survives
            // into Play Mode — remove it so it doesn't double the real hand model.
            ClearPreviewIn(rightHandBone);
            ClearPreviewIn(leftHandBone);
#endif
        }

        void OnEnable()
        {
            if (inventory != null)
                inventory.OnInventoryChanged += OnInventoryChanged;
        }

        void OnDisable()
        {
            if (inventory != null)
                inventory.OnInventoryChanged -= OnInventoryChanged;
        }

        void Start()
        {
#if UNITY_EDITOR
            // One-time check at startup — doesn't spam on every change in the editor.
            WarnIfNonUniform(rightHandBone, "Right");
            WarnIfNonUniform(leftHandBone, "Left");
#endif
            OnInventoryChanged();
        }

        void OnInventoryChanged()
        {
            var rightItem = inventory?.EquippedItem;
            var leftItem = inventory?.EquippedTorch;

            RefreshHand(ref currentRightItem, rightItem, ref currentRightHandObject, rightHandBone, "Right");
            RefreshHand(ref currentLeftItem, leftItem, ref currentLeftHandObject, leftHandBone, "Left");
        }

        /// <summary>
        /// Destroys/respawns the hand model for one hand slot if its item
        /// changed since last time. Shared logic for right and left so both
        /// hands behave identically.
        /// </summary>
        void RefreshHand(ref ItemData currentItem, ItemData newItem, ref GameObject currentObject,
            Transform socket, string handLabel)
        {
            if (newItem == currentItem) return;
            currentItem = newItem;

            if (currentObject != null)
            {
                Destroy(currentObject);
                currentObject = null;
            }

            if (newItem != null && newItem.handPrefab != null && socket != null)
                currentObject = Attach(newItem.handPrefab, socket, handLabel);
        }

        /// <summary>
        /// Puts an instance of [prefab] at the socket's origin and compensates the
        /// bone chain's scale, so the item keeps the world size it was authored with.
        /// </summary>
        GameObject Attach(GameObject prefab, Transform socket, string handLabel)
        {
            var go = Instantiate(prefab, socket, false);
            var t = go.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;

            Vector3 prefabScale = prefab.transform.localScale;
            Vector3 parentScale = socket.lossyScale;
            if (Mathf.Abs(parentScale.x) < ScaleEpsilon ||
                Mathf.Abs(parentScale.y) < ScaleEpsilon ||
                Mathf.Abs(parentScale.z) < ScaleEpsilon)
            {
                Debug.LogWarning($"[EquipmentManager] {handLabel} socket \"{socket.name}\" has zero world scale " +
                                 $"{parentScale} — can't compensate, \"{prefab.name}\" keeps its prefab scale.", this);
                t.localScale = prefabScale;
            }
            else
            {
                t.localScale = new Vector3(prefabScale.x / parentScale.x,
                                           prefabScale.y / parentScale.y,
                                           prefabScale.z / parentScale.z);
            }
            return go;
        }

        /// <summary>
        /// Returns the transform to attach to. A socket is used as is; a bone of a
        /// SkinnedMeshRenderer gets an empty child (zero local transform) instead, so
        /// the fitting never moves the bone itself.
        /// </summary>
        Transform ResolveSocket(Transform assigned, string handLabel)
        {
            if (assigned == null || !IsSkinBone(assigned)) return assigned;

            var socket = new GameObject($"HandSocket_{handLabel[0]}").transform;
            socket.SetParent(assigned, false);
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.Undo.RegisterCreatedObjectUndo(socket.gameObject, "Create Hand Socket");
#endif
            Debug.Log($"[EquipmentManager] {handLabel} hand: \"{assigned.name}\" is a bone — created empty " +
                      $"child \"{socket.name}\" to attach to. Move it to fit the grip.", socket);
            return socket;
        }

        /// <summary>
        /// True if [t] is driven by a skinned mesh (listed in any SkinnedMeshRenderer's
        /// bones under the same root). Checked by reference — no assumptions about bone names.
        /// </summary>
        static bool IsSkinBone(Transform t)
        {
            foreach (var smr in t.root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.rootBone == t) return true;
                foreach (var b in smr.bones)
                    if (b == t) return true;
            }
            return false;
        }

        /// <summary>
        /// Non-uniform scale anywhere from the socket up to the root can't be compensated:
        /// the item skews as the bones rotate.
        /// </summary>
        void WarnIfNonUniform(Transform socket, string handLabel)
        {
            for (var t = socket; t != null; t = t.parent)
            {
                Vector3 s = t.localScale;
                float max = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                float min = Mathf.Min(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                if (max - min > UniformTolerance * max)
                {
                    Debug.LogWarning($"[EquipmentManager] {handLabel} socket \"{socket.name}\": non-uniform scale " +
                                     $"{s} on \"{t.name}\" in its parent chain. The hand item can't be compensated " +
                                     "correctly and will skew when the bones rotate.", t);
                    return;
                }
            }
        }

#if UNITY_EDITOR
        [UnityEngine.ContextMenu("Preview item in hand")]
        void PreviewItemInHand()
        {
            ClearPreview();
            if (previewRightItem == null && previewLeftItem == null)
            {
                Debug.LogWarning("[EquipmentManager] Assign Preview Right Item and/or Preview Left Item first.", this);
                return;
            }

            UnityEditor.Undo.RecordObject(this, "Preview item in hand");
            if (previewRightItem != null) rightHandBone = ResolveSocket(rightHandBone, "Right");
            if (previewLeftItem != null) leftHandBone = ResolveSocket(leftHandBone, "Left");
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);

            SpawnPreview(previewRightItem, rightHandBone, "Right");
            SpawnPreview(previewLeftItem, leftHandBone, "Left");
        }

        [UnityEngine.ContextMenu("Clear preview")]
        void ClearPreview()
        {
            ClearPreviewIn(rightHandBone);
            ClearPreviewIn(leftHandBone);
        }

        void SpawnPreview(ItemData item, Transform socket, string handLabel)
        {
            if (item == null) return;
            if (socket == null)
            {
                Debug.LogWarning($"[EquipmentManager] {handLabel} hand socket isn't assigned — nothing to preview in.", this);
                return;
            }
            if (item.handPrefab == null)
            {
                Debug.LogWarning($"[EquipmentManager] \"{item.name}\" has no Hand Prefab — nothing to preview.", item);
                return;
            }

            WarnIfNonUniform(socket, handLabel);
            var go = Attach(item.handPrefab, socket, handLabel);
            go.name = PreviewPrefix + item.handPrefab.name;
            // DontSave: never written to the scene/prefab, never in a build.
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.hideFlags = HideFlags.DontSave;
        }

        static void ClearPreviewIn(Transform socket)
        {
            if (socket == null) return;
            for (int i = socket.childCount - 1; i >= 0; i--)
            {
                var child = socket.GetChild(i).gameObject;
                if ((child.hideFlags & HideFlags.DontSaveInEditor) != 0 && child.name.StartsWith(PreviewPrefix))
                    DestroyImmediate(child);
            }
        }
#endif
    }
}
