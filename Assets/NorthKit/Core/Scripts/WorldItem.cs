using UnityEngine;
using System.Collections;

namespace BuilderSystem
{
    /// <summary>
    /// Pickup item in the world.
    /// Automatically assigns PickupItem layer on Start if configured by Setup Wizard.
    /// Drop immunity prevents auto-pickup immediately after dropping.
    /// </summary>
    public class WorldItem : MonoBehaviour
    {
        [Header("Item")]
        public ItemData itemData;
        [Min(1)]
        public int quantity = 1;

        [Header("Physics")]
        public bool addRigidbody = true;
        public CollisionDetectionMode collisionMode =
            CollisionDetectionMode.ContinuousDynamic;

        [HideInInspector] public float dropEndTime = 0f;
        [HideInInspector] public Vector3 initialImpulse;

        public bool IsImmune => Time.time < dropEndTime;

        void Start()
        {
            // Auto-assign PickupItem layer — only root, not children
            // (children keep their layer so renderers stay visible to cameras)
            int pickupLayer = LayerMask.NameToLayer("PickupItem");
            if (pickupLayer != -1)
                gameObject.layer = pickupLayer;

            // Fallback collider
            if (GetComponentInChildren<Collider>() == null)
            {
                var col = gameObject.AddComponent<SphereCollider>();
                col.radius = 0.18f;
            }

            // MeshCollider must be convex to work with Rigidbody
            foreach (var mc in GetComponentsInChildren<MeshCollider>())
                if (!mc.convex) mc.convex = true;

            Rigidbody rb = GetComponent<Rigidbody>();
            if (addRigidbody && rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            if (rb != null)
            {
                rb.collisionDetectionMode = collisionMode;
                rb.constraints = RigidbodyConstraints.None;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            if (initialImpulse != Vector3.zero && rb != null)
                StartCoroutine(ApplyImpulseNextFrame(rb, initialImpulse));
        }

        IEnumerator ApplyImpulseNextFrame(Rigidbody rb, Vector3 impulse)
        {
            yield return new WaitForFixedUpdate();
            if (rb != null)
                rb.AddForce(impulse, ForceMode.Impulse);
        }

        bool _taken;

        /// <summary>
        /// Picks the item up. Runs at most ONCE per object, whatever calls it.
        ///
        /// The guard is not paranoia: Destroy is deferred to the end of the frame, so the
        /// object is still alive and still answers calls after being taken. Auto-pickup
        /// walks every collider an OverlapSphere returns and resolves each one to its
        /// WorldItem through GetComponentInParent — so a prefab with a collider on the root
        /// AND on its meshes was found several times in a single sweep and added its
        /// contents once per collider. Guarding here covers every caller at once instead of
        /// asking each of them to de-duplicate.
        /// </summary>
        public bool Interact()
        {
            if (_taken) return false;
            if (itemData == null) return false;
            var inv = InventoryProvider.Current;
            if (inv == null) return false;
            if (!inv.TryAdd(itemData, quantity)) return false;

            _taken = true;
            GameEvents.RaiseItemPickedUp(itemData, quantity);
            Destroy(gameObject);
            return true;
        }
    }
}