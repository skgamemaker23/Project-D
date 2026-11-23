using UnityEngine;

namespace BuilderSystem
{
    [RequireComponent(typeof(CharacterController))]
    public class SimpleFPS : MonoBehaviour
    {
        [Header("Movement")]
        public float moveSpeed = 5f;
        public float sprintMultiplier = 1.8f;

        [Header("Look")]
        public float mouseSensitivity = 1.5f;
        public bool invertY = false;
        public Transform playerCamera;
        [Tooltip("Maximum look-up angle (degrees).")]
        public float maxLookUp = 85f;
        [Tooltip("Maximum look-down angle (degrees).")]
        public float maxLookDown = 85f;

        [Header("Physics")]
        public float gravity = -9.81f;

        private CharacterController controller;
        private float xRotation;
        private float verticalVelocity;
        private bool _playerUnlockedCursor = false;

        void Start()
        {
            controller = GetComponent<CharacterController>();

            if (playerCamera == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) playerCamera = cam.transform;
            }

            xRotation = 0f;
            if (playerCamera != null)
                playerCamera.localRotation = Quaternion.identity;

            LockCursor(true);
        }

        void Update()
        {
            HandleInventoryCursor();
            HandleCursorToggle();
            HandleLook();
            HandleMovement();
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
                if (Cursor.lockState != CursorLockMode.Locked && !_playerUnlockedCursor)
                    LockCursor(true);
            }
        }

        void HandleCursorToggle()
        {
            if (InventoryUI.BlockGameInput) return;

            if (DemoInput.GetCancelDown())
            {
                _playerUnlockedCursor = true;
                LockCursor(false);
            }
            else if (_playerUnlockedCursor
                     && Cursor.lockState != CursorLockMode.Locked
                     && DemoInput.GetMouseButtonDown(0))
            {
                _playerUnlockedCursor = false;
                LockCursor(true);
            }
        }

        void HandleLook()
        {
            if (InventoryUI.BlockGameInput) return;
            if (Cursor.lockState != CursorLockMode.Locked || playerCamera == null) return;

            Vector2 mouse = DemoInput.GetMouseDelta() * mouseSensitivity;

            transform.Rotate(Vector3.up * mouse.x);

            float pitch = invertY ? mouse.y : -mouse.y;
            xRotation = Mathf.Clamp(xRotation + pitch, -maxLookUp, maxLookDown);
            playerCamera.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }

        void HandleMovement()
        {
            if (InventoryUI.BlockGameInput)
            {
                if (controller.isGrounded && verticalVelocity < 0f)
                    verticalVelocity = -2f;
                verticalVelocity += gravity * Time.deltaTime;
                controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);
                OnMove(0f);
                return;
            }

            Vector2 input = DemoInput.GetMoveAxis();
            bool sprint = DemoInput.GetSprint() && SprintGate.CanSprint;   // stamina can forbid sprinting
            float speed = moveSpeed * (sprint ? sprintMultiplier : 1f);
            speed *= LoadGate.MoveSpeedMultiplier;   // overload: slower; 0 = fully blocked (weight at the cap)

            Vector3 move = transform.right * input.x + transform.forward * input.y;
            if (move.sqrMagnitude > 1f) move.Normalize();

            if (controller.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = move * speed + Vector3.up * verticalVelocity;
            controller.Move(velocity * Time.deltaTime);

            float horizontalSpeed = new Vector3(
                controller.velocity.x, 0f, controller.velocity.z).magnitude;
            OnMove(horizontalSpeed);
        }

        void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        protected virtual void OnMove(float speed) { }
    }
}