using UnityEngine;

namespace BuilderSystem.Demo
{
    /// <summary>
    /// DEMO script: a single configuration point for the ENVIRONMENT by time of day.
    /// Reads the time from <see cref="GameClock"/> (Core) and hands consistent
    /// parameters to three demo components:
    /// <see cref="DayNightLighting"/>, <see cref="TimeOfDayFog"/>, <see cref="WindManager"/>.
    ///
    /// WHY. The day phase (noonTime01/twilight) used to be duplicated in the light and
    /// the fog — fix one, forget the other, and they drift apart (that's how the
    /// "white fog at night" bug happened). The manager keeps the phase in ONE place
    /// and syncs both components. It also drives wind strength by time: night/morning
    /// — calm, day — strong, evening — tapering off.
    ///
    /// PRINCIPLE (don't break what works): the manager only WRITES fields on existing
    /// components, it doesn't touch their logic. The components work fine without the
    /// manager (on their own fields) — it's optional. Base wind values are captured
    /// and restored on disable: remove the manager, the scene is as it was.
    ///
    /// Execution order: it's best to place this BEFORE the light/fog (Project Settings
    /// ▶ Script Execution Order, a negative value), so they read the fresh phase in
    /// their own Update. Even without this it drifts by at most a frame — unnoticeable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnvironmentManager : MonoBehaviour
    {
        [Header("Environment components (empty — found nearby/in the scene)")]
        public DayNightLighting lighting;
        public TimeOfDayFog fog;
        public WindManager wind;

        [Header("Day phase (a single source for light and fog)")]
        [Tooltip("Fraction of the day at which noon falls. Handed to BOTH the light and fog — edit it here.")]
        [Range(0f, 1f)] public float noonTime01 = 0.5f;
        [Tooltip("Width of the twilight at the horizon. Handed to the light and fog.")]
        [Range(0.01f, 0.5f)] public float twilight = 0.15f;
        [Tooltip("Sync the light's and fog's phase from this manager.")]
        public bool drivePhase = true;

        [Header("Wind by time of day")]
        [Tooltip("Drive wind strength/gusts by time of day from this manager.")]
        public bool driveWind = true;
        [Tooltip("Wind strength multiplier by fraction of the day (0/1 midnight, 0.5 noon). " +
                 "Night/morning — calm, day — maximum, evening — tapering off. Multiplies WindManager's base strength and gustAmount.")]
        public AnimationCurve windByTimeOfDay = DefaultWind();
        [Tooltip("How strongly the curve dampens GUSTS (0 = gusts untouched, 1 = they fade together with the strength).")]
        [Range(0f, 1f)] public float gustFollow = 1f;

        // Base wind values — captured and restored on disable (the "scene stays intact" invariant).
        float _baseStrength, _baseGust;
        bool _windCaptured;

        void OnEnable()
        {
            AutoBind();
            CaptureWind();
        }

        void OnDisable() => RestoreWind();

        void AutoBind()
        {
            if (lighting == null) lighting = GetComponentInChildren<DayNightLighting>()
                ?? Object.FindAnyObjectByType<DayNightLighting>(FindObjectsInactive.Include);
            if (fog == null) fog = GetComponentInChildren<TimeOfDayFog>()
                ?? Object.FindAnyObjectByType<TimeOfDayFog>(FindObjectsInactive.Include);
            if (wind == null) wind = GetComponentInChildren<WindManager>()
                ?? Object.FindAnyObjectByType<WindManager>(FindObjectsInactive.Include);
        }

        void CaptureWind()
        {
            if (wind == null) { _windCaptured = false; return; }
            _baseStrength = wind.strength;
            _baseGust = wind.gustAmount;
            _windCaptured = true;
        }

        void RestoreWind()
        {
            if (_windCaptured && wind != null)
            {
                wind.strength = _baseStrength;
                wind.gustAmount = _baseGust;
            }
            _windCaptured = false;
        }

        void Update()
        {
            var clock = GameClock.Instance;

            // Phase: hand one source to both the light and fog. Even if there's no clock
            // yet — the fields can still be synced (they're static), so the phase is written unconditionally.
            if (drivePhase)
            {
                if (lighting != null) { lighting.noonTime01 = noonTime01; lighting.twilight = twilight; }
                if (fog != null)      { fog.noonTime01 = noonTime01;      fog.twilight = twilight; }
            }

            // Wind by time — needs the clock (otherwise we don't know the time of day; base values are kept).
            if (driveWind && wind != null && _windCaptured && clock != null)
            {
                float t = Mathf.Repeat(clock.TimeOfDay01, 1f);
                float k = Mathf.Clamp01(windByTimeOfDay.Evaluate(t));   // 0..1 multiplier

                wind.strength = _baseStrength * k;
                // Gusts are dampened only by the gustFollow fraction: at 0 gustiness stays at its daytime level.
                wind.gustAmount = _baseGust * Mathf.Lerp(1f, k, gustFollow);
            }
        }

        // If the base wind values were changed in the inspector during Play — pick them up as the new base.
        void OnValidate()
        {
            if (Application.isPlaying && _windCaptured && wind != null)
            {
                // Don't recapture automatically (otherwise we'd overwrite what we just set
                // ourselves); recapture only if wind isn't currently driven by the manager.
                if (!driveWind) CaptureWind();
            }
        }

        // Night/morning ~calm → day maximum → evening tapering off. (0/1 midnight, 0.5 noon.)
        static AnimationCurve DefaultWind()
        {
            var c = new AnimationCurve(
                new Keyframe(0.00f, 0.15f),   // midnight — nearly calm
                new Keyframe(0.25f, 0.20f),   // morning — weak
                new Keyframe(0.50f, 1.00f),   // noon — maximum
                new Keyframe(0.72f, 0.55f),   // evening — tapering off
                new Keyframe(1.00f, 0.15f));  // toward midnight — calm
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0.4f);
            return c;
        }
    }
}
