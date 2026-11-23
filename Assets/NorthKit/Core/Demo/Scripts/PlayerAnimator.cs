using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Drives the character Animator from movement input and equipment state.
    /// Self-contained (Path 1): reads DemoInput and CharacterController directly,
    /// so it works with any of the movement controllers (FPS / TPS) without
    /// modifying them.
    ///
    /// Animator parameters expected on the controller:
    ///   • float  "Speed"          — 0 idle, 0.5 walk, 1.0 run (drives the 1D blend tree)
    ///   • trigger "AttackUnarmed" — fired on LMB when nothing is equipped (fists)
    ///   • trigger "AttackTool"    — fired on LMB when an item is equipped (axe/torch/…)
    ///
    /// Speed is set to discrete targets (0 / 0.5 / 1) based on INPUT, not raw
    /// velocity, so the blend tree lands exactly on idle/walk/run nodes instead of
    /// blending between them. A small damping keeps the transitions smooth.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CharacterController characterController;
        [SerializeField] private Animator animator;

        [Header("Torch Layer (left arm)")]
        [Tooltip("Name of the Animator layer holding the torch-idle pose. " +
                 "That layer must use an Avatar Mask limited to the left arm so " +
                 "it doesn't fight the base locomotion layer (Speed blend tree).")]
        [SerializeField] private string torchLayerName = "LeftHandLayer";
        [Tooltip("How fast the torch layer fades in/out when equipping/unequipping (weight/sec).")]
        [SerializeField] private float torchLayerBlendSpeed = 8f;

        private int _torchLayerIndex = -1;
        private float _torchLayerWeight;

        [Header("Blend smoothing")]
        [Tooltip("How quickly Speed eases toward its discrete target (idle/walk/run). Lower = snappier.")]
        [SerializeField] private float speedDamp = 0.05f;
        [Tooltip("Below this CharacterController speed the player counts as standing still.")]
        [SerializeField] private float moveThreshold = 0.1f;
        [Tooltip("At or above this actual speed the player is treated as running, even if the " +
                 "sprint key isn't held. Set near your runSpeed.")]
        [SerializeField] private float runSpeedThreshold = 6f;

        [Tooltip("Minimum seconds between attacks. Match to your attack animation length " +
                 "and to HarvestSystem.attackCooldown so swing + damage stay in sync.")]
        [SerializeField] private float attackCooldown = 0.6f;

        [Tooltip("Stamina per hit. Deducted at hit COMMIT via the Core provider Effort (the same " +
                 "pool sprint spends from). Not enough — the hit doesn't happen (nor the animation), like sprint. " +
                 "0 = the hit is free. Tune during playtesting.")]
        [SerializeField, Min(0f)] private float attackStaminaCost = 10f;

        private float _lastAttackTime = -999f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackToolHash = Animator.StringToHash("AttackTool");

        void Awake()
        {
            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();

            if (animator != null && !string.IsNullOrEmpty(torchLayerName))
            {
                _torchLayerIndex = animator.GetLayerIndex(torchLayerName);
                if (_torchLayerIndex < 0)
                    Debug.LogWarning($"[PlayerAnimator] Animator layer \"{torchLayerName}\" not found. " +
                                      "Torch idle pose will not play.");
            }
        }

        void Update()
        {
            if (animator == null || characterController == null) return;

            UpdateLocomotion();
            HandleAttack();
            UpdateTorchLayer();
        }

        // ── Locomotion: discrete idle / walk / run ───────────────────────────

        void UpdateLocomotion()
        {
            // Target Speed is decided by INPUT (not raw velocity), so we land on
            // the exact blend-tree nodes. While UI/build blocks input, force idle.
            float target;

            if (InventoryUI.BlockGameInput)
            {
                target = 0f;
            }
            else
            {
                // Drive locomotion from the controller's ACTUAL horizontal speed rather than
                // the raw input axis, so anything that moves the character (knockback, external
                // forces, a buyer's own controller) animates correctly.
                Vector3 horizontal = characterController.velocity;
                horizontal.y = 0f;
                float speed = horizontal.magnitude;

                if (speed <= moveThreshold)
                {
                    target = 0f;                                  // idle
                }
                else
                {
                    // Run if sprint is held OR the actual speed is already in the run band.
                    bool running = (DemoInput.GetSprint() && SprintGate.CanSprint) || speed >= runSpeedThreshold;
                    target = running ? 1f : 0.5f;                 // run : walk
                }
            }

            animator.SetFloat(SpeedHash, target, speedDamp, Time.deltaTime);
        }

        // ── Attack: unarmed vs tool, LMB ─────────────────────────────────────

        void HandleAttack()
        {
            if (InventoryUI.BlockGameInput) return;
            if (BuildModeState.Active) return;

            if (!DemoInput.GetMouseButtonDown(0)) return;

            // Hammer is a build tool, not a weapon — no attack animation while it's held.
            if (PlayerInventory.Instance != null && PlayerInventory.Instance.IsHammerEquipped)
                return;

            // Cooldown so spam-clicking can't replay the attack faster than it plays.
            if (Time.time < _lastAttackTime + attackCooldown) return;

            ItemData item = PlayerInventory.Instance != null
                          ? PlayerInventory.Instance.EquippedItem
                          : null;

            // Empty hands — there is NO hit (the project has no bare-fist animation/damage). The click is ignored:
            // no stamina, no trigger, no cooldown. Only a weapon/tool triggers stamina and a hit.
            if (item == null) return;

            // Committing a hit with a weapon/tool: stamina via the Core seam Effort (the same pool
            // sprint and building use). Not enough → the hit does NOT happen, cooldown is NOT consumed.
            // CanAfford+Spend kept separate, like in BuildingSystem — nothing changes stamina between them.
            if (!Effort.CanAfford(attackStaminaCost)) return;
            _lastAttackTime = Time.time;
            Effort.Spend(attackStaminaCost);

            if (!string.IsNullOrEmpty(item.attackTrigger))
            {
                // Data-driven: pickaxe / axe / … pick their own swing from ItemData.
                // Fired by name; if the controller has no such trigger, Unity warns
                // and plays nothing (safe / optional).
                animator.SetTrigger(item.attackTrigger);
            }
            else
            {
                animator.SetTrigger(AttackToolHash);             // generic tool (back-compat)
            }
        }

        // ── Torch layer: fade left-arm-only layer in/out based on left hand ──

        void UpdateTorchLayer()
        {
            if (_torchLayerIndex < 0) return;

            bool holdingLeft = PlayerInventory.Instance != null
                             && PlayerInventory.Instance.EquippedTorch != null;

            float target = holdingLeft ? 1f : 0f;
            _torchLayerWeight = Mathf.MoveTowards(
                _torchLayerWeight, target, torchLayerBlendSpeed * Time.deltaTime);

            animator.SetLayerWeight(_torchLayerIndex, _torchLayerWeight);
        }
    }
}