using UnityEngine;

namespace BuilderSystem.Demo
{
    /// <summary>
    /// DEMO script: fully SCRIPTED time-of-day fog (built-in fog), Core-clean, no URP.
    /// This component drives everything from GameClock: distance and colour by time, so
    /// nights feel atmospheric (dark blue, not grey), and the fog recedes toward noon.
    ///
    /// MODE: Exponential Squared — the fog envelops FROM THE FIRST METRE (the character
    /// stands INSIDE the fog), density is highest at the camera and falls off with
    /// distance. Controlled NOT by raw density, but by VISIBILITY IN METRES:
    /// density = k / visibility. Want "visible to 20 m" — set 20, and the fog genuinely
    /// hugs the character. (Linear couldn't do this: it's always clear up close.)
    ///
    /// The <see cref="fogByTimeOfDay"/> profile = a CLOSENESS FACTOR (morning ~1 → close
    /// visibility, noon 0 → far visibility, rising in the evening, night ~0.55).
    /// Visibility is interpolated between nearVisibility and farVisibility by this
    /// factor. Closeness peaks in the morning (t≈0.27).
    ///
    /// IMPORTANT (the "white at night" fix): the HUE changes with time (milky morning /
    /// warm evening), but day/night BRIGHTNESS is tied to the sun's HEIGHT — like in
    /// DayNightLighting: at night the colour is pulled toward nightFogColor.
    ///
    /// TimeOfDay01: 0/1 = midnight, 0.5 = noon. Keep noonTime01/twilight EQUAL to DayNightLighting's.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TimeOfDayFog : MonoBehaviour
    {
        [Header("Closeness factor by time of day (0..1)")]
        [Tooltip("1 = close visibility (morning, a wall nearby, but the character IS in the " +
                 "fog), 0 = far visibility (noon). Closeness peaks in the morning ~t0.27, night ~0.55.")]
        public AnimationCurve fogByTimeOfDay = DefaultAmount();

        [Header("Visibility (metres) — exp², envelops from the first metre")]
        [Tooltip("Visibility at factor 1 (morning): the distance at which the fog is nearly " +
                 "opaque. Smaller — the wall is closer. ~20 = standing in dense fog, visible about 20 m.")]
        [Min(1f)] public float nearVisibility = 20f;
        [Tooltip("Visibility at factor 0 (noon): clear air into the distance. Keep ≤ the camera's Far Clip.")]
        [Min(1f)] public float farVisibility = 600f;

        [Header("Fog colour by time")]
        [Tooltip("The daytime HUE by fraction of day. Milky morning, bright day, warm evening. " +
                 "The night end doesn't matter much — at night the hue is pulled toward nightFogColor.")]
        public Gradient fogColorByTime = DefaultColor();

        [Tooltip("Night fog colour — what the hue is pulled toward when the sun is below the horizon (dark blue).")]
        public Color nightFogColor = new Color(0.10f, 0.14f, 0.24f);

        [Header("Phase sync (same as DayNightLighting)")]
        [Tooltip("Fraction of the day at which noon falls. MUST match DayNightLighting's noonTime01.")]
        [Range(0f, 1f)] public float noonTime01 = 0.5f;
        [Tooltip("Width of the twilight at the horizon — same as twilight in DayNightLighting. Keep it equal.")]
        [Range(0.01f, 0.5f)] public float twilight = 0.15f;

        [Header("Night colour exposure")]
        [Tooltip("Extra brightness multiplier for the colour at the densest phase. <1 — darker and not \"glowing\".")]
        [Range(0.2f, 1f)] public float nightColorDim = 0.7f;

        [Header("Sky: keep Sun Source = the sun")]
        [Tooltip("Sets RenderSettings.sun = this sun, so the procedural sky reacts ONLY to " +
                 "the sun, not to the added moon (otherwise the sky brightens at night). Empty — leave it alone.")]
        public Light skySunSource;

        [Header("Global for custom use")]
        [Tooltip("Writes the closeness factor into _FogAmount — for future particles/ground fog.")]
        public bool driveGlobalShaderAmount = true;

        /// <summary>The current closeness factor, 0..1.</summary>
        public float Amount { get; private set; }

        // k for exp²: at distance V opacity is ~95%. exp(-(d*V)^2)=0.05 → d = sqrt(-ln0.05)/V ≈ 1.73/V.
        const float ExpSqK = 1.7308f;

        static readonly int FogAmountId = Shader.PropertyToID("_FogAmount");

        bool _wasOn;
        FogMode _mode;
        Color _color;
        float _density;
        float _startDist, _endDist;
        Light _prevSun;

        void OnEnable()
        {
            _wasOn = RenderSettings.fog;
            _mode = RenderSettings.fogMode;
            _color = RenderSettings.fogColor;
            _density = RenderSettings.fogDensity;
            _startDist = RenderSettings.fogStartDistance;
            _endDist = RenderSettings.fogEndDistance;
            _prevSun = RenderSettings.sun;
            if (skySunSource != null) RenderSettings.sun = skySunSource;
        }

        void OnDisable()
        {
            RenderSettings.fog = _wasOn;
            RenderSettings.fogMode = _mode;
            RenderSettings.fogColor = _color;
            RenderSettings.fogDensity = _density;
            RenderSettings.fogStartDistance = _startDist;
            RenderSettings.fogEndDistance = _endDist;
            RenderSettings.sun = _prevSun;
            if (driveGlobalShaderAmount) Shader.SetGlobalFloat(FogAmountId, 0f);
            Amount = 0f;
        }

        void Update()
        {
            var clock = GameClock.Instance;
            if (clock == null) return;

            // Keep the sky on the sun every frame: if something reset Sun Source — restore it.
            if (skySunSource != null && RenderSettings.sun != skySunSource)
                RenderSettings.sun = skySunSource;

            float t = Mathf.Repeat(clock.TimeOfDay01, 1f);
            float a = Mathf.Clamp01(fogByTimeOfDay.Evaluate(t));   // the closeness factor
            Amount = a;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            // Visibility in metres: factor 1 → nearVisibility (close), 0 → farVisibility (far).
            // Density (exp²) is derived from visibility. The fog is already dense at the camera, the wall sits at ~visibility m.
            float visibility = Mathf.Lerp(farVisibility, nearVisibility, a);
            RenderSettings.fogDensity = ExpSqK / Mathf.Max(1f, visibility);

            // How much "day" it currently is by the sun's HEIGHT — the same model as in DayNightLighting.
            float dayPhase = Mathf.Repeat(t - noonTime01, 1f);
            float sunHeight = Mathf.Cos(dayPhase * 2f * Mathf.PI);
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-twilight, twilight, sunHeight));

            // The daytime hue by time; as the sun sets, pull it toward the night blue.
            Color dayHue = fogColorByTime.Evaluate(t);
            Color c = Color.Lerp(nightFogColor, dayHue, day);

            float dim = Mathf.Lerp(1f, nightColorDim, a);
            RenderSettings.fogColor = c * dim;

            if (driveGlobalShaderAmount)
                Shader.SetGlobalFloat(FogAmountId, a);
        }

        // Morning ~1 (close) → noon 0 (far) → rises in the evening → night ~0.55.
        static AnimationCurve DefaultAmount()
        {
            var c = new AnimationCurve(
                new Keyframe(0.00f, 0.55f),
                new Keyframe(0.22f, 0.95f),
                new Keyframe(0.27f, 1.00f),
                new Keyframe(0.42f, 0.15f),
                new Keyframe(0.50f, 0.00f),
                new Keyframe(0.70f, 0.35f),
                new Keyframe(0.82f, 0.60f),
                new Keyframe(1.00f, 0.55f));
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0.4f);
            return c;
        }

        // Daytime hue: dim pre-dawn → milky morning → bright day → warm evening.
        static Gradient DefaultColor()
        {
            var g = new Gradient();
            g.colorKeys = new[]
            {
                new GradientColorKey(new Color(0.10f, 0.14f, 0.24f), 0.00f),  // midnight — dark blue
                new GradientColorKey(new Color(0.55f, 0.55f, 0.62f), 0.22f),  // pre-dawn — dim
                new GradientColorKey(new Color(0.82f, 0.80f, 0.78f), 0.30f),  // morning — milky
                new GradientColorKey(new Color(0.88f, 0.90f, 0.94f), 0.50f),  // day — bright, cool
                new GradientColorKey(new Color(0.80f, 0.58f, 0.45f), 0.80f),  // evening — warm
                new GradientColorKey(new Color(0.10f, 0.14f, 0.24f), 1.00f),  // midnight
            };
            g.alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
            return g;
        }
    }
}