using UnityEngine;

namespace BuilderSystem.Core.Demo
{
    /// <summary>
    /// Demo component: sends player position to global shader variables
    /// for InteractiveFoliage shader. No physics, GPU-only visual interaction.
    /// </summary>
    [AddComponentMenu("BuilderSystem/Demo/Foliage Interaction Source")]
    public class FoliageInteractionSource : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private float radius = 1.5f;
        [SerializeField] private float strength = 0.4f;
        [SerializeField] private float pushDown = 0.3f;
        [SerializeField] private bool updateEveryFrame = true;

        private static readonly int PlayerPosID = Shader.PropertyToID("_FoliagePlayerPos");
        private static readonly int RadiusID = Shader.PropertyToID("_FoliageRadius");
        private static readonly int StrengthID = Shader.PropertyToID("_FoliageStrength");
        private static readonly int PushDownID = Shader.PropertyToID("_FoliagePushDown");

        private void Awake()
        {
            if (player == null)
            {
                GameObject go = GameObject.FindGameObjectWithTag("Player");

                if (go != null)
                {
                    player = go.transform;
                }
                else if (Camera.main != null)
                {
                    player = Camera.main.transform;
                }
            }

            PushGlobals();
        }

        private void OnValidate()
        {
            radius = Mathf.Max(0f, radius);
            strength = Mathf.Max(0f, strength);
            pushDown = Mathf.Clamp01(pushDown);
        }

        private void PushGlobals()
        {
            Shader.SetGlobalFloat(RadiusID, radius);
            Shader.SetGlobalFloat(StrengthID, strength);
            Shader.SetGlobalFloat(PushDownID, pushDown);
        }

        private void LateUpdate()
        {
            if (player == null)
                return;

            if (updateEveryFrame)
                PushGlobals();

            Shader.SetGlobalVector(PlayerPosID, player.position);
        }
    }
}
