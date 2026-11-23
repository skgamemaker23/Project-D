using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A neutral Core marker: "I'm an object of type X, building nearby is allowed."
    ///
    /// <b>Why.</b> A cauldron should only be placeable near a campfire. BuildingPiece had
    /// nothing for this: surfaceFilter only distinguishes surface orientation
    /// (wall/floor), and supportTargetMask only Terrain/Building.
    ///
    /// <b>How it works — and why NOT via a collider.</b> The check is by DISTANCE
    /// between pivots, horizontally (XZ). The campfire's ray and collider play no part
    /// at all: the cauldron is placed freely — on the ground, on a floor, on a rock —
    /// all that matters is that the campfire is nearby.
    /// If we required the ray to hit the campfire, the player would have to aim
    /// precisely at its geometry, and ABOVE the campfire — exactly where the cauldron
    /// is supposed to hover — the ray goes into empty space. That's exactly what didn't work.
    ///
    /// <b>Why a registry, not Physics.OverlapSphere.</b> OverlapSphere only finds the
    /// campfire if it has a collider of the right size in the right place — so we'd run
    /// into geometry again. Active tags register themselves; a list search doesn't
    /// depend on colliders at all.
    ///
    /// <b>Why not a layer.</b> Unity has 32 layers, they're global, the buyer has to
    /// configure them — forget to, and everything silently breaks. A tag is a string
    /// on the object itself, nothing to configure.
    ///
    /// <b>Why not pieceId.</b> It lives in Builder and only exists on building pieces. A
    /// campfire could well be a plain scene object or (later) a Survival object.
    ///
    /// <b>Setup.</b>
    ///   • On the campfire — this component, surfaceTag = "Fire".
    ///   • On the cauldron's BuildingPiece: requiredSurfaceTag = "Fire", requiredSurfaceRadius = 0.5.
    ///   • The cauldron settles anywhere within half a metre of the campfire; beyond that — the ghost turns red.
    /// </summary>
    public class SurfaceTag : MonoBehaviour
    {
        [Tooltip("A free-form text tag: \"Fire\", \"Anvil\", \"Table\"... A piece with " +
                 "requiredSurfaceTag = this value will be placeable near this object.")]
        public string surfaceTag = "";

        // Active tags in the scene. Searched by list, not physics: the campfire's
        // collider is irrelevant, and its shape shouldn't affect where the cauldron settles.
        static readonly List<SurfaceTag> _active = new List<SurfaceTag>();

        void OnEnable()
        {
            if (!_active.Contains(this)) _active.Add(this);
        }

        void OnDisable() => _active.Remove(this);

        /// <summary>
        /// Whether the tag matches. An empty one matches nothing.
        ///
        /// LEADING/TRAILING SPACES ARE TRIMMED. This isn't cosmetic: "Fire " with an
        /// invisible trailing space isn't equal to "Fire", the piece silently stops
        /// finding its target, and there's no way to spot that by eye in the
        /// inspector. We've been caught by this once already.
        /// </summary>
        public bool Is(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(surfaceTag)) return false;
            return surfaceTag.Trim() == tag.Trim();
        }

#if UNITY_EDITOR
        // Clean it right in the asset, not just at comparison time — so the inspector
        // also shows the tag normalized, and other code reading the field directly never hits a stray space.
        void OnValidate()
        {
            if (surfaceTag != null && surfaceTag != surfaceTag.Trim())
                surfaceTag = surfaceTag.Trim();
        }
#endif

        /// <summary>
        /// Is there an active object with tag [tag] near [worldPos]?
        ///
        /// Distance is HORIZONTAL (XZ). The cauldron hovers ABOVE the campfire, they
        /// always differ in height; if we counted Y, the cauldron over the fire would count as "far".
        /// </summary>
        public static bool AnyNear(string tag, Vector3 worldPos, float radius)
            => FindNearest(tag, worldPos, radius) != null;

        /// <summary>The closest active object with tag [tag] within radius (by XZ), or null.</summary>
        public static SurfaceTag FindNearest(string tag, Vector3 worldPos, float radius)
        {
            if (string.IsNullOrEmpty(tag) || radius <= 0f) return null;

            SurfaceTag best = null;
            float bestSqr = radius * radius;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var t = _active[i];
                if (t == null) { _active.RemoveAt(i); continue; }   // destroyed without OnDisable
                if (!t.Is(tag)) continue;

                Vector3 d = t.transform.position - worldPos;
                d.y = 0f;                                            // XZ only
                float sqr = d.sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = t;
                }
            }
            return best;
        }

        /// <summary>
        /// Whether the tag is on the object itself or its parents. For cases needing a
        /// "hit THIS object" check specifically, not "it's nearby".
        /// </summary>
        public static bool HasTag(GameObject go, string tag)
        {
            if (go == null || string.IsNullOrEmpty(tag)) return false;
            foreach (var t in go.GetComponentsInParent<SurfaceTag>())
                if (t != null && t.Is(tag)) return true;
            return false;
        }

#if UNITY_EDITOR
        [Tooltip("For editor visualization only: the radius drawn around the object. " +
                 "Has no effect on logic — the actual radius is set by the piece (requiredSurfaceRadius).")]
        public float gizmoRadius = 0.5f;

        void OnDrawGizmosSelected()
        {
            if (string.IsNullOrEmpty(surfaceTag)) return;
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, gizmoRadius);
        }
#endif
    }
}