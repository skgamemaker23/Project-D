using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Flickering light for torches, lanterns and other dungeon ambience.
    /// Uses Perlin noise for a smooth, organic intensity wobble.
    ///
    /// Each instance gets a random time offset (and optional speed variation) so
    /// many lights in a scene flicker independently instead of in unison.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class FlickeringLight : MonoBehaviour
    {
        [Header("Flicker Settings")]
        [Tooltip("Minimum light intensity.")]
        public float minIntensity = 0.4f;
        [Tooltip("Maximum light intensity.")]
        public float maxIntensity = 3f;
        [Tooltip("Smoothing - lower is sharper, higher is calmer.")]
        public float smoothing = 0.1f;

        [Header("Randomization")]
        [Tooltip("Give each light a random phase so they don't flicker in sync.")]
        public bool randomizePhase = true;
        [Tooltip("Random per-light speed variation. 0 = all same speed, 0.3 = +/-30%.")]
        [Range(0f, 1f)] public float speedVariation = 0.3f;

        private Light targetLight;
        private float lastIntensity;
        private float timeOffset;   // unique per light - shifts the noise sample
        private float speedMul = 1f; // unique per light - varies flicker speed

        void Start()
        {
            targetLight = GetComponent<Light>();
            lastIntensity = targetLight.intensity;

            // A large random offset moves each light to a different part of the
            // noise field, so their flicker patterns are uncorrelated.
            if (randomizePhase)
                timeOffset = Random.Range(0f, 1000f);

            // Optional per-light speed so they also drift at slightly different rates.
            speedMul = 1f + Random.Range(-speedVariation, speedVariation);
        }

        void Update()
        {
            if (smoothing <= 0f) smoothing = 0.0001f; // guard against divide-by-zero
            float rate = 1f / smoothing;

            // Perlin noise gives a smooth flicker signal; timeOffset desyncs lights.
            float t = Time.time * rate * speedMul + timeOffset;
            float noise = Mathf.PerlinNoise(t, timeOffset);
            float newIntensity = Mathf.Lerp(minIntensity, maxIntensity, noise);

            // Ease toward the new value for a soft transition.
            targetLight.intensity = Mathf.Lerp(lastIntensity, newIntensity, Time.deltaTime * rate);
            lastIntensity = targetLight.intensity;
        }
    }
}
