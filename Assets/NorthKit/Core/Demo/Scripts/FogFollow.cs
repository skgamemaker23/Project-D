using UnityEngine;

namespace BuilderSystem.Demo
{
    /// <summary>
    /// DEMO: drives a SEPARATE fog particle system behind the player and colours it by
    /// time of day. Attach to the particle system's own object (not a child of the player).
    ///
    /// TWO JOBS:
    ///  1) Follow WITHOUT rotation — the object trails the player by POSITION only,
    ///     rotation is always world-space (identity). If the fog were made a child of
    ///     the player, it would spin with them and the puffs would "smear" when the
    ///     camera turns — that doesn't happen here.
    ///  2) Colour by time of day — startColor is overridden: dayTint by day, nightTint
    ///     by night (fixes "too white at night"). The day factor uses the SAME formula
    ///     as the light/fog (sun height from GameClock + noonTime01/twilight), so the
    ///     fog doesn't clash with the rest of the environment. Keep noonTime01/twilight equal to EnvironmentManager's.
    ///
    /// Density (alpha) comes from the _FogAmount global (written by TimeOfDayFog) — the
    /// same source the previous fog used: denser when foggy, thinner when clear.
    ///
    /// Cosmetic only: remove the script and the particle system stays as configured
    /// (follow/colour stop updating, but the fog itself remains in place).
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    [DisallowMultipleComponent]
    public sealed class FogFollow : MonoBehaviour
    {
        [Header("Follow the player (no rotation)")]
        [Tooltip("Target. Empty — Camera.main (or the player is found via InventoryProvider).")]
        public Transform follow;
        [Tooltip("Fog object offset relative to the target (world axes).")]
        public Vector3 offset = new Vector3(0f, 0.5f, 0f);
        [Tooltip("Follow smoothness (0 = instant, higher = softer catch-up).")]
        [Range(0f, 1f)] public float smooth = 0.15f;
        [Tooltip("Sit the fog at the terrain height under the target (a downward raycast) — settles onto the ground on hills.")]
        public bool stickToGround = false;

        [Header("Colour by time of day")]
        [Tooltip("Override the system's startColor by time (fixes white fog at night).")]
        public bool tintByTime = true;
        [Tooltip("Fog colour by day.")]
        public Color dayTint = new Color(0.85f, 0.88f, 0.92f);
        [Tooltip("Fog colour by night (darker/bluer, so it doesn't glow white).")]
        public Color nightTint = new Color(0.10f, 0.13f, 0.22f);
        [Tooltip("Day phase — keep it equal to EnvironmentManager.noonTime01.")]
        [Range(0f, 1f)] public float noonTime01 = 0.5f;
        [Range(0.01f, 0.5f)] public float twilight = 0.15f;

        [Header("Density from _FogAmount")]
        [Tooltip("Take opacity from the _FogAmount global (written by TimeOfDayFog). Off — constant alpha.")]
        public bool followFogAmount = true;
        [Tooltip("Alpha at _FogAmount=0 (clear).")]
        [Range(0f, 1f)] public float alphaAtClear = 0.04f;
        [Tooltip("Alpha at _FogAmount=1 (dense fog).")]
        [Range(0f, 1f)] public float alphaAtDense = 0.20f;

        ParticleSystem _ps;
        static readonly int FogAmountId = Shader.PropertyToID("_FogAmount");

        void Awake() => _ps = GetComponent<ParticleSystem>();

        void LateUpdate()
        {
            FollowTarget();
            if (tintByTime || followFogAmount) ApplyColor();
        }

        void FollowTarget()
        {
            Transform target = ResolveTarget();
            if (target == null) return;

            Vector3 want = target.position + offset;
            if (stickToGround)
            {
                Vector3 origin = new Vector3(target.position.x, target.position.y + 50f, target.position.z);
                if (Physics.Raycast(origin, Vector3.down, out RaycastHit gh, 200f))
                    want.y = gh.point.y + offset.y;
            }

            transform.position = smooth > 0f
                ? Vector3.Lerp(transform.position, want, 1f - Mathf.Pow(smooth, Time.deltaTime))
                : want;

            // Rotation is NOT inherited — always world-space, so the puffs don't spin with the player.
            transform.rotation = Quaternion.identity;
        }

        Transform ResolveTarget()
        {
            if (follow != null) return follow;
            // The player via the inventory (like Harvestable/the door), otherwise the camera.
            var inv = InventoryProvider.Current as MonoBehaviour;
            if (inv != null) return inv.transform;
            return Camera.main != null ? Camera.main.transform : null;
        }

        void ApplyColor()
        {
            var main = _ps.main;

            // Density from _FogAmount.
            float dense = followFogAmount ? Mathf.Clamp01(Shader.GetGlobalFloat(FogAmountId)) : 1f;
            float alpha = Mathf.Lerp(alphaAtClear, alphaAtDense, dense);

            // Colour by day (the same sun-height formula as the light/fog).
            Color tint = Color.white;
            if (tintByTime)
                tint = Color.Lerp(nightTint, dayTint, DayFactor01());

            tint.a = alpha;
            main.startColor = tint;
        }

        // 0 at night → 1 by day, by the sun's HEIGHT (as in TimeOfDayFog/DayNightLighting).
        float DayFactor01()
        {
            var clock = GameClock.Instance;
            if (clock == null) return 1f;
            float t = Mathf.Repeat(clock.TimeOfDay01, 1f);
            float dayPhase = Mathf.Repeat(t - noonTime01, 1f);
            float sunHeight = Mathf.Cos(dayPhase * 2f * Mathf.PI);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-twilight, twilight, sunHeight));
        }
    }
}
