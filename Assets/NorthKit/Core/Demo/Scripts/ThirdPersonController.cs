using UnityEngine;

namespace BuilderSystem
{
    public class ThirdPersonController : MonoBehaviour
    {
        [Header("References")]
        public Camera tpsCamera;
        public Transform cameraTarget;

        [Header("Movement")]
        public float walkSpeed = 5f;
        public float runSpeed = 9f;
        public float gravity = -20f;
        public float turnSpeed = 10f;

        [Header("Camera Orbit")]
        public float mouseSensitivity = 2f;
        public float minPitch = -30f;
        public float maxPitch = 60f;
        public float cameraDistance = 5f;
        public float minCameraDistance = 1.5f;
        public float maxCameraDistance = 18f;
        public float zoomSpeed = 2.5f;

        [Header("Collision")]
        [Tooltip("What the camera collides with. Empty/Nothing = everything except the player (see useEverythingExceptPlayer).")]
        public LayerMask cameraCollisionMask;
        [Tooltip("Ignore the mask and collide with ALL colliders except the player. Reliable " +
                 "out of the box — the camera won't pass through terrain/buildings even if the mask isn't configured.")]
        public bool useEverythingExceptPlayer = true;
        [Tooltip("Camera radius for collision (thickness). Higher — the camera pulls back from walls sooner.")]
        public float cameraCollisionRadius = 0.3f;
        [Tooltip("Gap from the surface, so you don't see through it.")]
        public float cameraCollisionBuffer = 0.2f;
        [Tooltip("Speed of the camera's smooth return to distance after an obstacle.")]
        public float cameraReturnSpeed = 8f;

        private CharacterController cc;
        private float yaw;
        private float pitch;
        private Vector3 velocity;
        private float _currentCamDist;   // the smoothed actual distance (for the smooth return)

        void Awake()
        {
            cc = GetComponent<CharacterController>();
        }

        void OnEnable()
        {
            yaw = transform.eulerAngles.y;
            pitch = 20f;
            LockCursor(true);
        }

        void Update()
        {
            HandleInventoryCursor();
            HandleMouseLook();
            HandleZoom();
            HandleMovement();
            UpdateCameraPosition();
        }

        void HandleInventoryCursor()
        {
            if (InventoryUI.BlockGameInput)
            {
                if (Cursor.lockState != CursorLockMode.None)
                    LockCursor(false);
            }
            else
            {
                if (Cursor.lockState != CursorLockMode.Locked)
                    LockCursor(true);
            }
        }

        void HandleMouseLook()
        {
            if (InventoryUI.BlockGameInput) return;
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 mouseDelta = DemoInput.GetMouseDelta() * mouseSensitivity;
            yaw += mouseDelta.x;
            pitch -= mouseDelta.y;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        void HandleMovement()
        {
            if (cc == null) return;

            if (InventoryUI.BlockGameInput)
            {
                if (cc.isGrounded && velocity.y < 0f)
                    velocity.y = -2f;
                velocity.y += gravity * Time.deltaTime;
                cc.Move(Vector3.up * velocity.y * Time.deltaTime);
                OnMove(0f);
                return;
            }

            Vector2 moveInput = DemoInput.GetMoveAxis();
            float h = moveInput.x;
            float v = moveInput.y;

            bool isRunning = DemoInput.GetSprint() && SprintGate.CanSprint;   // stamina may forbid running
            float currentSpeed = isRunning ? runSpeed : walkSpeed;
            currentSpeed *= LoadGate.MoveSpeedMultiplier;   // overweight: slower; 0 = full block (weight at the ceiling)

            Vector3 camForward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 camRight = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            Vector3 moveDir = (camForward * v + camRight * h).normalized;

            Vector3 move = moveDir * currentSpeed;

            if (cc.isGrounded && velocity.y < 0f)
                velocity.y = -2f;
            velocity.y += gravity * Time.deltaTime;
            move.y = velocity.y;

            cc.Move(move * Time.deltaTime);

            // Turn the character to face the movement direction
            if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, targetRot, Time.deltaTime * turnSpeed);
            }

            float horizontalSpeed = new Vector3(
                cc.velocity.x, 0f, cc.velocity.z).magnitude;
            OnMove(horizontalSpeed);
        }

        void HandleZoom()
        {
            if (InventoryUI.BlockGameInput) return;

            float scroll = DemoInput.GetScrollDelta();
            if (Mathf.Abs(scroll) > 0.01f)
                cameraDistance = Mathf.Clamp(
                    cameraDistance - scroll * zoomSpeed,
                    minCameraDistance, maxCameraDistance);
        }

        void UpdateCameraPosition()
        {
            if (cameraTarget == null || tpsCamera == null) return;

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = cameraTarget.position;
            Vector3 dir = rotation * new Vector3(0f, 0f, -1f);   // direction from the player to the camera

            // Desired distance — cameraDistance. Actual — shorter if there's an obstacle in the way.
            float desiredDist = cameraDistance;
            float allowedDist = desiredDist;

            // SphereCast from the player along the camera direction: accounts for the
            // camera's THICKNESS (Linecast didn't — the camera's corners poked through the
            // wall). Radius = cameraCollisionRadius.
            int mask = useEverythingExceptPlayer ? BuildAllExceptPlayerMask() : cameraCollisionMask.value;
            var ray = new Ray(pivot, dir);
            if (Physics.SphereCast(ray, cameraCollisionRadius, out RaycastHit hit,
                    desiredDist + cameraCollisionRadius, mask, QueryTriggerInteraction.Ignore))
            {
                allowedDist = Mathf.Max(minCameraDistance, hit.distance - cameraCollisionBuffer);
            }

            // Smooth RETURN to distance (pulls back instantly on collision, returns gently).
            if (_currentCamDist <= 0f) _currentCamDist = allowedDist;   // first frame
            if (allowedDist < _currentCamDist)
                _currentCamDist = allowedDist;   // hit something — pull in immediately, to avoid clipping through
            else
                _currentCamDist = Mathf.MoveTowards(_currentCamDist, allowedDist, cameraReturnSpeed * Time.deltaTime);

            tpsCamera.transform.position = pivot + dir * _currentCamDist;
            tpsCamera.transform.LookAt(pivot);
        }

        // Every layer except the player's own layer (this.gameObject.layer) — so the
        // camera doesn't collide with the character itself, but does collide with
        // everything else (terrain, buildings) with no manual mask setup.
        int BuildAllExceptPlayerMask()
        {
            int playerLayerBit = 1 << gameObject.layer;
            return ~playerLayerBit;
        }

        void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        protected virtual void OnMove(float speed) { }
    }
}