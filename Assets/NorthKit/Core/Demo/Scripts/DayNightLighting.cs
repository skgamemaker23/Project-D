using UnityEngine;

namespace BuilderSystem.Demo
{
    /// <summary>
    /// DEMO script (not part of the package core): day/night cosmetics driven by the time of
    /// day from <see cref="GameClock"/>. Reads only the clock (Core), no dependency on Survival.
    ///
    /// Model — by the sun's HEIGHT: brightness strictly follows how far the sun is above the
    /// horizon (cosine of the time of day). So there's no "flash of daylight in the middle of
    /// the night" — light and sun position can never drift apart. The moon smoothly takes over
    /// at sunset.
    ///
    /// The phase is set by a single field, <see cref="noonTime01"/> — the fraction of the day
    /// at which it's noon. No blind guessing: 0.5 = noon at the middle of the day.
    ///
    /// IMPORTANT: also dims AMBIENT (Environment Lighting) by the same day factor. Without this
    /// the night stays "bright and saturated" — the sun is at 0, but the background fill stays
    /// at its daytime level and lights up the grass/model. The original ambient is captured and
    /// restored when disabled.
    ///
    /// Demo assembly: if the Demo folder has an asmdef, give it a reference to BuilderSystem.Core.
    /// </summary>
    [DisallowMultipleComponent]
    public class DayNightLighting : MonoBehaviour
    {
        [Header("Light sources")]
        [Tooltip("Main directional light (the sun).")]
        public Light sun;
        [Tooltip("Second directional light (the moon). Empty — only the sun is used.")]
        public Light moon;

        [Tooltip("Find directional lights in the scene automatically (the moon — by name).")]
        public bool autoCollect = true;

        [Header("Time and position")]
        [Tooltip("Fraction of the day at which noon falls (sun at zenith). 0.5 — the middle of the day.")]
        [Range(0f, 1f)] public float noonTime01 = 0.5f;

        [Tooltip("Softness of the transition at the horizon (sunrise/sunset). Higher — longer twilight.")]
        [Range(0.01f, 0.5f)] public float twilight = 0.15f;

        [Tooltip("Azimuth (rotation around Y) — which side it shines from.")]
        public float yaw = 30f;

        [Header("Brightness and colour")]
        [Tooltip("Maximum sun brightness (at noon).")]
        public float maxSunIntensity = 1.2f;
        [Tooltip("Maximum moon brightness (at midnight). Keep it low (~0.2).")]
        public float maxMoonIntensity = 0.2f;
        [Tooltip("Sun colour by HEIGHT above the horizon: 0 = zenith (noon, white), " +
                 "0.5 = at the horizon (sunset/sunrise), 1 = nadir. Sunrise and sunset are symmetric.")]
        public Gradient sunColor = DefaultSunColor();
        [Tooltip("Moon colour (cool bluish).")]
        public Gradient moonColor = DefaultMoonColor();

        [Header("Ambient light")]
        [Tooltip("Dim the ambient (Environment Lighting) at night. The MAIN cause of a \"too bright/" +
                 "saturated night\" — the ambient stays at its daytime level while the sun dims. Here it " +
                 "rides the same day factor as the sun. Captured/restored on enable/disable.")]
        public bool driveAmbient = true;
        [Tooltip("Ambient multiplier by day (sun at zenith). 1 = exactly as set in Lighting.")]
        [Range(0f, 2f)] public float ambientDay = 1f;
        [Tooltip("Ambient multiplier by night (sun below the horizon). Lower — darker night. " +
                 "~0.12 = deep night; raise it if nothing is visible at all.")]
        [Range(0f, 1f)] public float ambientNight = 0.12f;

        [Header("Skybox")]
        [Tooltip("Rotate the skybox material. Needs a _Rotation property (6 Sided / Cubemap / " +
                 "Panoramic). Procedural doesn't have one — set Sun Source = the sun in the Lighting window instead.")]
        public bool rotateSkybox = false;
        [Tooltip("Full skybox rotations per in-game day.")]
        public float skyboxTurnsPerDay = 1f;

        static readonly int RotationId = Shader.PropertyToID("_Rotation");
        Material _sky;
        bool _skyHasRotation;
        float _skyOriginalRotation;

        // The captured original ambient — to put the scene back the way it was when the script is removed.
        UnityEngine.Rendering.AmbientMode _ambMode;
        Color _ambLight, _ambSky, _ambEquator, _ambGround;
        float _ambIntensity;
        bool _ambCaptured;

        LightShadows _sunShadows = LightShadows.Soft, _moonShadows = LightShadows.Soft;

        void OnEnable()
        {
            CaptureSkybox();
            CaptureAmbient();
            if (sun != null) _sunShadows = sun.shadows;
            if (moon != null) _moonShadows = moon.shadows;
        }

        void OnDisable()
        {
            RestoreSkybox();
            RestoreAmbient();
        }

        void Start()
        {
#if UNITY_EDITOR
            // One-time check at startup — doesn't spam on every change in the editor.
            if (sun == null && moon == null)
                Debug.LogWarning($"[DayNightLighting] No directional light assigned on \"{name}\" — " +
                                 "nothing to light.", this);

            if (rotateSkybox)
            {
                var sky = RenderSettings.skybox;
                if (sky != null && !sky.HasProperty(RotationId))
                    Debug.LogWarning($"[DayNightLighting] Skybox \"{sky.name}\" has no _Rotation — " +
                                     "nothing to rotate (Procedural?). Link Sun Source to the light instead.", this);
            }
#endif
        }

        void Update()
        {
            var clock = GameClock.Instance;
            if (clock == null) return;

            // Phase from noon: 0 at noon (sun at zenith), 0.5 at midnight.
            float dayPhase = Mathf.Repeat(clock.TimeOfDay01 - noonTime01, 1f);

            // Sun height above the horizon: +1 zenith, -1 nadir. One smooth sine wave per day.
            float sunHeight = Mathf.Cos(dayPhase * 2f * Mathf.PI);

            // Day fraction: a smooth transition across the horizon (0 → night, 1 → day).
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-twilight, twilight, sunHeight));

            // Colour is taken by the sun's HEIGHT, not linear time of day: otherwise the warm
            // "sunset" tint would start in the morning and last all day. Now 0 = zenith
            // (white noon), 0.5 = horizon (sunset/sunrise), 1 = nadir. Colour and brightness
            // ride the same value, so a "sunset day" is impossible.
            float sunColorT = (1f - sunHeight) * 0.5f;

            ApplyLight(sun, dayPhase, maxSunIntensity * day, sunColor, sunColorT, 0f, _sunShadows);
            ApplyLight(moon, dayPhase, maxMoonIntensity * (1f - day), moonColor, 0f, 180f, _moonShadows);

            ApplyAmbient(day);

            if (rotateSkybox && _sky != null && _skyHasRotation)
                _sky.SetFloat(RotationId, Mathf.Repeat(clock.TimeOfDay01 * skyboxTurnsPerDay * 360f, 360f));
        }

        // Position (by phase, continuous) + brightness + colour. colorT — the point on the
        // colour gradient (0=zenith … 1=nadir). pitchAdd=180 gives the moon the opposite arc.
        void ApplyLight(Light light, float dayPhase, float intensity, Gradient color, float colorT,
                        float pitchAdd, LightShadows originalShadows)
        {
            if (light == null) return;

            // dayPhase 0 → zenith (pitch 90, light pointing down); 0.5 → nadir (pitch -90). Continuous.
            float pitch = 90f - dayPhase * 360f + pitchAdd;
            light.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            light.intensity = intensity;
            if (color != null) light.color = color.Evaluate(colorT);

            // We do NOT disable the light: the procedural sky (Sun Source) needs to keep
            // reading its angle, otherwise it freezes on the last frame. At night the
            // intensity is simply 0 — the sky dims on its own. We remove double shadows by
            // turning off shadows on the dim source, not the light itself.
            light.enabled = true;
            light.shadows = intensity > 0.02f ? originalShadows : LightShadows.None;
        }

        // Dim the background fill by the day factor. All three ambient modes are supported,
        // so it works regardless of how Environment Lighting is set up in the buyer's scene.
        void ApplyAmbient(float day)
        {
            if (!driveAmbient || !_ambCaptured) return;

            float f = Mathf.Lerp(ambientNight, ambientDay, day);
            switch (_ambMode)
            {
                case UnityEngine.Rendering.AmbientMode.Flat:      // "Color" in the UI
                    RenderSettings.ambientLight = _ambLight * f;
                    break;
                case UnityEngine.Rendering.AmbientMode.Trilight:  // "Gradient" in the UI
                    RenderSettings.ambientSkyColor = _ambSky * f;
                    RenderSettings.ambientEquatorColor = _ambEquator * f;
                    RenderSettings.ambientGroundColor = _ambGround * f;
                    break;
                default:                                          // Skybox
                    RenderSettings.ambientIntensity = _ambIntensity * f;
                    break;
            }
        }

        void CaptureAmbient()
        {
            _ambMode = RenderSettings.ambientMode;
            _ambLight = RenderSettings.ambientLight;
            _ambSky = RenderSettings.ambientSkyColor;
            _ambEquator = RenderSettings.ambientEquatorColor;
            _ambGround = RenderSettings.ambientGroundColor;
            _ambIntensity = RenderSettings.ambientIntensity;
            _ambCaptured = true;
        }

        void RestoreAmbient()
        {
            if (!_ambCaptured) return;
            RenderSettings.ambientMode = _ambMode;
            RenderSettings.ambientLight = _ambLight;
            RenderSettings.ambientSkyColor = _ambSky;
            RenderSettings.ambientEquatorColor = _ambEquator;
            RenderSettings.ambientGroundColor = _ambGround;
            RenderSettings.ambientIntensity = _ambIntensity;
        }

        // Rotation changes the SHARED skybox material — we remember the angle and restore it on disable.
        void CaptureSkybox()
        {
            _sky = RenderSettings.skybox;
            _skyHasRotation = _sky != null && _sky.HasProperty(RotationId);
            if (_skyHasRotation) _skyOriginalRotation = _sky.GetFloat(RotationId);
        }

        void RestoreSkybox()
        {
            if (_sky != null && _skyHasRotation) _sky.SetFloat(RotationId, _skyOriginalRotation);
        }

        // ── Colour defaults (sun — by HEIGHT: 0 zenith, 0.5 horizon, 1 nadir) ──

        static Gradient DefaultSunColor()
        {
            var g = new Gradient();
            g.colorKeys = new[]
            {
                new GradientColorKey(new Color(1.0f, 0.98f, 0.9f), 0.0f),   // zenith (noon) — warm white
                new GradientColorKey(new Color(1.0f, 0.95f, 0.85f), 0.4f),  // high above the horizon — near white
                new GradientColorKey(new Color(1.0f, 0.5f, 0.25f), 0.5f),   // at the horizon — sunset/sunrise
                new GradientColorKey(new Color(0.5f, 0.35f, 0.35f), 0.65f), // below the horizon (light is already dimming)
                new GradientColorKey(new Color(0.15f, 0.2f, 0.45f), 1.0f),  // nadir (sun is off anyway)
            };
            g.alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
            return g;
        }

        static Gradient DefaultMoonColor()
        {
            var g = new Gradient();
            g.colorKeys = new[]
            {
                new GradientColorKey(new Color(0.6f, 0.72f, 1.0f), 0.0f),
                new GradientColorKey(new Color(0.6f, 0.72f, 1.0f), 1.0f),
            };
            g.alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
            return g;
        }

#if UNITY_EDITOR
        void Reset() => Collect();

        // OnValidate only quietly picks up the lights. Warnings are in runtime (Start),
        // once per run, so as not to spam the console on every change in the editor.
        void OnValidate()
        {
            if (autoCollect) Collect();
        }

        void Collect()
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l == null || l.type != LightType.Directional) continue;
                string n = l.name.ToLowerInvariant();
                bool isMoon = n.Contains("moon");
                if (isMoon) { if (moon == null) moon = l; }
                else        { if (sun  == null) sun  = l; }
            }
        }
#endif
    }
}