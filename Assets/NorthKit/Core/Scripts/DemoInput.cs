using UnityEngine;

// The new Input System is referenced only when it is active in the project.
// Unity defines ENABLE_INPUT_SYSTEM / ENABLE_LEGACY_INPUT_MANAGER automatically
// based on Project Settings > Player > Active Input Handling (Old / New / Both).
// This file is the only place that contains #if directives, which keeps every
// gameplay script clean and readable.
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BuilderSystem
{
    /// <summary>
    /// Thin wrapper over both of Unity's input back-ends (legacy Input Manager and
    /// the new Input System). Works in any Active Input Handling mode, so the demo
    /// scenes run for every buyer without extra setup. All methods are static.
    /// </summary>
    public static class DemoInput
    {
        /// <summary>Movement axis (WASD / arrows). x = strafe, y = forward/back.</summary>
        public static Vector2 GetMoveAxis()
        {
            float x = 0f, y = 0f;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    y += 1f;
            }
#else
            x = Input.GetAxisRaw("Horizontal");
            y = Input.GetAxisRaw("Vertical");
#endif
            return new Vector2(x, y);
        }

        /// <summary>Per-frame mouse delta, normalized so sensitivity matches across both back-ends.</summary>
        public static Vector2 GetMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            // The new Input System reports raw pixel delta, roughly 20x larger than
            // Input.GetAxis("Mouse X"). The 0.05 factor brings it to the legacy scale.
            var mouse = Mouse.current;
            return mouse != null ? mouse.delta.ReadValue() * 0.05f : Vector2.zero;
#else
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
#endif
        }

        /// <summary>Cursor position in screen space (used for click-to-move).</summary>
        public static Vector2 GetMousePosition()
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        /// <summary>Mouse scroll wheel delta (used for camera zoom).</summary>
        public static float GetScrollDelta()
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            return mouse != null ? mouse.scroll.ReadValue().y / 120f : 0f;
#else
            return Input.GetAxis("Mouse ScrollWheel");
#endif
        }

        /// <summary>Mouse button held. button: 0 = left, 1 = right, 2 = middle.</summary>
        public static bool GetMouseButton(int button)
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null) return false;
            switch (button)
            {
                case 0: return mouse.leftButton.isPressed;
                case 1: return mouse.rightButton.isPressed;
                case 2: return mouse.middleButton.isPressed;
                default: return false;
            }
#else
            return Input.GetMouseButton(button);
#endif
        }

        /// <summary>Mouse button pressed this frame. button: 0 = left, 1 = right, 2 = middle.</summary>
        public static bool GetMouseButtonDown(int button)
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null) return false;
            switch (button)
            {
                case 0: return mouse.leftButton.wasPressedThisFrame;
                case 1: return mouse.rightButton.wasPressedThisFrame;
                case 2: return mouse.middleButton.wasPressedThisFrame;
                default: return false;
            }
#else
            return Input.GetMouseButtonDown(button);
#endif
        }

        /// <summary>Sprint modifier (Left Shift).</summary>
        public static bool GetSprint()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.leftShiftKey.isPressed;
#else
            return Input.GetKey(KeyCode.LeftShift);
#endif
        }

        /// <summary>Jump pressed this frame (Space).</summary>
        public static bool GetJumpDown()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.spaceKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Space);
#endif
        }

        /// <summary>Interact key pressed this frame (F). E is reserved for camera rotation.</summary>
        public static bool GetInteractDown()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.fKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F);
#endif
        }

        /// <summary>Camera rotate axis (Q/E): -1 counter-clockwise, +1 clockwise, 0 idle.</summary>
        public static float GetCameraRotateAxis()
        {
            float r = 0f;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.isPressed) r -= 1f;
                if (kb.eKey.isPressed) r += 1f;
            }
#else
            if (Input.GetKey(KeyCode.Q)) r -= 1f;
            if (Input.GetKey(KeyCode.E)) r += 1f;
#endif
            return r;
        }

        /// <summary>Cancel / release cursor (Esc), pressed this frame.</summary>
        public static bool GetCancelDown()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }
    }
}