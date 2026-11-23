using UnityEngine;

namespace BuilderSystem.Demo
{
    /// <summary>
    /// DEMO script: ONE non-uniform wind for the whole scene. Hands out global shader
    /// properties that grass (S_InteractiveFoliage) reads, and then fog/particles too —
    /// so everything sways and drifts consistently, "by one wind".
    ///
    /// Non-uniformity is a GUST noise field: a tileable Perlin texture (self-generated
    /// if none is set), scrolled ALONG THE WIND. Sway amplitude = strength × (gust), so
    /// "stronger/weaker" waves ripple across the map instead of a uniform sine wave.
    ///
    /// Everything is in the inspector. One per scene; attach next to DayNightLighting.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WindManager : MonoBehaviour
    {
        [Header("Direction / strength")]
        [Tooltip("Wind direction, degrees (0 = +X, 90 = +Z).")]
        [Range(0f, 360f)] public float directionDegrees = 30f;
        [Tooltip("Sway strength (vertex displacement amplitude).")]
        [Min(0f)] public float strength = 0.06f;
        [Tooltip("Sway speed (base sine wave frequency).")]
        [Min(0f)] public float swaySpeed = 1.5f;

        [Header("Gusts (non-uniformity)")]
        [Tooltip("Gust size in metres: larger — wider \"stronger/weaker\" waves.")]
        [Min(1f)] public float gustScale = 25f;
        [Tooltip("How fast gusts travel along the wind, m/s.")]
        [Min(0f)] public float gustSpeed = 3f;
        [Tooltip("How much a gust changes the strength: 0 — steady wind, 1 — from calm to double strength.")]
        [Range(0f, 1f)] public float gustAmount = 0.6f;

        [Header("Gust texture")]
        [Tooltip("Tileable noise for the gusts. Empty — a Perlin texture is generated automatically.")]
        public Texture2D gustNoise;
        [Tooltip("Size of the auto-generated Perlin texture.")]
        public int generatedNoiseSize = 128;
        [Tooltip("Auto-Perlin frequency (higher — smaller blotches).")]
        public float generatedNoiseFrequency = 4f;
        public int noiseSeed = 12345;

        static readonly int WindDirId = Shader.PropertyToID("_WindDir");
        static readonly int WindParamsId = Shader.PropertyToID("_WindParams");
        static readonly int WindGustId = Shader.PropertyToID("_WindGust");
        static readonly int WindNoiseId = Shader.PropertyToID("_WindNoise");

        Texture2D _generated;
        float _scroll;   // accumulated noise scroll along the wind (in tiles)

        void OnEnable()
        {
            EnsureNoise();
            PushStatics();
        }

        void OnDisable()
        {
            // Zero out the wind, so a scene without the manager isn't left with stale globals.
            Shader.SetGlobalVector(WindParamsId, Vector4.zero);
        }

        void Update()
        {
            Vector2 dir = DirectionVector();
            // Noise scroll along the wind: tiles = (metres / scale). We move AGAINST the
            // direction, so gusts "advance" with the wind.
            _scroll += gustSpeed * Time.deltaTime / Mathf.Max(0.001f, gustScale);

            Shader.SetGlobalVector(WindDirId, new Vector4(dir.x, dir.y, 0f, 0f));
            Shader.SetGlobalVector(WindParamsId, new Vector4(strength, swaySpeed, gustAmount, 0f));
            Shader.SetGlobalVector(WindGustId, new Vector4(
                gustScale, -dir.x * _scroll, -dir.y * _scroll, 0f));
        }

        Vector2 DirectionVector()
        {
            float r = directionDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }

        void PushStatics()
        {
            var tex = gustNoise != null ? gustNoise : _generated;
            if (tex != null) Shader.SetGlobalTexture(WindNoiseId, tex);
        }

        void EnsureNoise()
        {
            if (gustNoise != null) return;
            if (_generated != null) return;

            int n = Mathf.Clamp(generatedNoiseSize, 16, 512);
            _generated = new Texture2D(n, n, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };

            var rng = new System.Random(noiseSeed);
            float ox = (float)rng.NextDouble() * 1000f, oy = (float)rng.NextDouble() * 1000f;
            float f = Mathf.Max(0.1f, generatedNoiseFrequency);

            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Tileable Perlin: sampled around a circle, so the edges meet without a seam.
                    float u = x / (float)n, v = y / (float)n;
                    float val = TileablePerlin(u, v, f, ox, oy);
                    byte b = (byte)(Mathf.Clamp01(val) * 255f);
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
            _generated.SetPixels32(px);
            _generated.Apply(false, false);
        }

        // Seamless Perlin: the 2D domain is wrapped onto a torus (4D-like, via two sine waves per axis).
        static float TileablePerlin(float u, float v, float freq, float ox, float oy)
        {
            float a = u * Mathf.PI * 2f, b = v * Mathf.PI * 2f;
            // Blend 4 samples across the "tile edges" — a simple seamless approximation.
            float s =
                Mathf.PerlinNoise(ox + Mathf.Cos(a) * freq, oy + Mathf.Cos(b) * freq) +
                Mathf.PerlinNoise(ox + Mathf.Sin(a) * freq, oy + Mathf.Cos(b) * freq) +
                Mathf.PerlinNoise(ox + Mathf.Cos(a) * freq, oy + Mathf.Sin(b) * freq) +
                Mathf.PerlinNoise(ox + Mathf.Sin(a) * freq, oy + Mathf.Sin(b) * freq);
            return s * 0.25f;
        }

        void OnValidate()
        {
            if (Application.isPlaying && isActiveAndEnabled)
            {
                // Rebuild the texture if the generation parameters were changed during Play.
                if (gustNoise == null) { _generated = null; EnsureNoise(); }
                PushStatics();
            }
        }
    }
}
