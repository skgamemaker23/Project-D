using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Identifies a harvestable resource category (e.g. Wood, Stone, Crystal).
    /// Create one asset per resource type via:
    ///   Assets ▶ Create ▶ BuilderSystem ▶ Resource Type
    ///
    /// Wiring (no code required):
    ///   • Tool ItemData → list which ResourceType(s) it can harvest (canHarvest).
    ///   • Hittable object → set its single ResourceType.
    ///   • A tool damages a Hittable only if the object's type is in the tool's list.
    ///
    /// Effects and sounds live HERE, in the data — not hard-coded in a component and not as
    /// fields on each object's Inspector. Set them once per resource type and every object of
    /// that type (a wooden wall, a wooden floor, a tree) inherits them. A buyer adds their own
    /// wood/stone/thatch sounds by filling in a ResourceType asset, with no code at all:
    ///   • placeSound   → a building piece of this type is placed
    ///   • destroySound → an object of this type is destroyed or demolished
    ///   • hitSound     → an object of this type takes a hit
    /// </summary>
    [CreateAssetMenu(
        fileName = "NewResourceType",
        menuName = "NorthKit/Core/Data/Resource Type")]
    public class ResourceType : ScriptableObject
    {
        [Tooltip("Display name (for tooltips / UI). Optional.")]
        public string displayName = "Resource";

        [Tooltip("Optional icon for UI.")]
        public Sprite icon;

        [Tooltip("Optional color for UI accents.")]
        public Color color = Color.white;

        [Header("Effects (optional)")]
        [Tooltip("Particle prefab spawned when an object of this type is destroyed. " +
                 "Set once here — applies to all objects of this resource type.")]
        public GameObject destroyEffect;
        [Tooltip("Particle prefab spawned when a building piece of this type is placed.")]
        public GameObject placeEffect;
        [Tooltip("Lifetime (seconds) after which the spawned effect is auto-destroyed. " +
                 "Set 0 to leave it (e.g. if the prefab self-destroys).")]
        public float effectLifetime = 3f;

        [Header("Sound (optional)")]
        [Tooltip("Played when a building piece of this type is PLACED. Empty → silent.")]
        public AudioClip placeSound;
        [Tooltip("Played when an object of this type is hit. Empty → silent.")]
        public AudioClip hitSound;
        [Tooltip("Played when an object of this type is destroyed or demolished. Empty → silent.")]
        public AudioClip destroySound;
        [Range(0f, 1f)]
        [Tooltip("Volume for the place / hit / destroy sounds.")]
        public float soundVolume = 1f;
        [Range(0f, 0.5f)]
        [Tooltip("Random pitch variation (±) so repeated hits don't sound identical. 0 = fixed pitch.")]
        public float pitchVariation = 0.1f;

        [Header("Hit Shake (applied to objects of this type)")]
        [Tooltip("Shake duration on hit, seconds. 0 = no shake.")]
        public float shakeDuration = 0.2f;
        [Tooltip("Shake amplitude — now an ANGLE of rotation around the pivot, in DEGREES " +
                 "(near-zero at the pivot, max at the extremities). 1–4° is reasonable.")]
        public float shakeStrength = 0.05f;
        [Tooltip("Shake ROTATION axes. X/Z = tilt (swaying), Y = twist.")]
        public bool shakeX = true;
        public bool shakeY = false;
        public bool shakeZ = false;

        [Header("Aging (building pieces of this type only)")]
        [Tooltip("How much GAME time (seconds) it takes condition to go 0→1, after which the " +
                 "piece decays. 0 = this type never ages.\n" +
                 "Affects ONLY objects with BuildingPiece — trees/rocks never age.\n" +
                 "Reference: with the default GameClock, a game day = 86400 game-seconds.")]
        [Min(0f)]
        public float agingLifetimeGameSeconds = 0f;
        [Tooltip("Aging cap (0..1) — mode switch:\n" +
                 "1 = ages to FULL destruction (Decay, as now).\n" +
                 "<1 = reaches this wear level and STOPS without collapsing.\n" +
                 "E.g. 0.2 = ages 20% then stops; 0.5 = wear threshold, not decay.")]
        [Range(0f, 1f)]
        public float maxAging = 1f;

        /// <summary>Spawns the destroy effect at a position (if this type has one).</summary>
        public void SpawnDestroyEffect(Vector3 position) => Spawn(destroyEffect, position);

        /// <summary>Spawns the place effect at a position (if this type has one).</summary>
        public void SpawnPlaceEffect(Vector3 position) => Spawn(placeEffect, position);

        /// <summary>Plays the place sound at a position (if this type has one).</summary>
        public void PlayPlaceSound(Vector3 position) => PlaySound(placeSound, position);

        /// <summary>Plays the hit sound at a position (if this type has one).</summary>
        public void PlayHitSound(Vector3 position) => PlaySound(hitSound, position);

        /// <summary>Plays the destroy sound at a position (if this type has one).</summary>
        public void PlayDestroySound(Vector3 position) => PlaySound(destroySound, position);

        void PlaySound(AudioClip clip, Vector3 position)
        {
            if (clip == null) return;
            var go = new GameObject("ResourceSound") { transform = { position = position } };
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = soundVolume;
            src.spatialBlend = 1f;   // 3D positional
            src.pitch = pitchVariation > 0f
                ? 1f + Random.Range(-pitchVariation, pitchVariation)
                : 1f;
            src.Play();
            Destroy(go, clip.length / Mathf.Max(0.01f, src.pitch) + 0.1f);
        }

        void Spawn(GameObject prefab, Vector3 position)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, position, Quaternion.identity);
            if (effectLifetime > 0f) Destroy(go, effectLifetime);
        }
    }
}