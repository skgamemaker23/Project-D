using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Central input configuration. All key bindings in one place.
    /// Create via Assets → Create → Building System → Input Config.
    /// Assign to BuildingSystem and CameraModeSwitcher.
    /// </summary>
    [CreateAssetMenu(fileName = "InputConfig", menuName = "NorthKit/Core/Settings/Input Config")]
    public class InputConfig : ScriptableObject
    {
        [Header("Camera")]
        public KeyCode switchCameraMode = KeyCode.M;

        [Header("Building")]
        public KeyCode toggleBuildMode = KeyCode.B;
        public KeyCode rotateCW = KeyCode.R;
        public KeyCode cycleSnapPoint = KeyCode.V;
        [Tooltip("Demolish modifier: hold it and press the place button (LMB) to demolish a piece. None = off.")]
        public KeyCode removeModifier = KeyCode.LeftControl;

        [Header("Building — piece selection")]
        [Tooltip("Mouse button: open/close the piece menu. 0=LMB, 1=RMB, 2=MMB.")]
        public int openBuildMenuButton = 1;
        [Tooltip("Mouse button: place a piece. 0=LMB, 1=RMB, 2=MMB.")]
        public int placeButton = 0;
        [Tooltip("Mouse button: demolish a piece. 0=LMB, 1=RMB, 2=MMB.")]
        public int removeButton = 2;
        public KeyCode prevCategory = KeyCode.Q;
        public KeyCode nextCategory = KeyCode.E;

        // Effective button for the current camera mode. FPS and TPS share one layout, so these
        // just return the common binding — but the per-mode signature is KEPT on purpose: it is
        // the hook a buyer needs to give a mode its own layout, and dropping the parameter would
        // churn every call site for no gain. (The TopDown-specific overrides that used to live
        // here went with the mode itself.)
        public int OpenBuildMenuButton(CameraMode mode) => openBuildMenuButton;
        public int PlaceButton(CameraMode mode) => placeButton;
        public int RemoveButton(CameraMode mode) => removeButton;

        [Header("UI")]
        public KeyCode openInventory = KeyCode.Tab;
        [Tooltip("Interact with world objects (open chests, etc.)")]
        public KeyCode interact = KeyCode.E;
        [Tooltip("Open/close the hand-crafting window (StationWindow in Hotkey mode).")]
        public KeyCode craftHandKey = KeyCode.C;
        [Tooltip("Open/close the settings window (language, debug, etc.).")]
        public KeyCode openSettings = KeyCode.Escape;

        [Header("Equip")]
        [Tooltip("Equips/un-equips the torch into a free hand slot (right hand " +
                 "first, then left). Does nothing if both hands are occupied.")]
        public KeyCode toggleTorch = KeyCode.F;

        // ── Input helpers — work with both Input Systems ──────────────────────

        public bool GetKeyDown(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            return GetNewSystemKeyDown(key);
#else
            return Input.GetKeyDown(key);
#endif
        }

        public bool GetKey(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            return GetNewSystemKey(key);
#else
            return Input.GetKey(key);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static bool GetNewSystemKeyDown(KeyCode key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;

            switch (key)
            {
                case KeyCode.A:      return kb.aKey.wasPressedThisFrame;
                case KeyCode.B:      return kb.bKey.wasPressedThisFrame;
                case KeyCode.C:      return kb.cKey.wasPressedThisFrame;
                case KeyCode.D:      return kb.dKey.wasPressedThisFrame;
                case KeyCode.E:      return kb.eKey.wasPressedThisFrame;
                case KeyCode.F:      return kb.fKey.wasPressedThisFrame;
                case KeyCode.G:      return kb.gKey.wasPressedThisFrame;
                case KeyCode.H:      return kb.hKey.wasPressedThisFrame;
                case KeyCode.I:      return kb.iKey.wasPressedThisFrame;
                case KeyCode.J:      return kb.jKey.wasPressedThisFrame;
                case KeyCode.K:      return kb.kKey.wasPressedThisFrame;
                case KeyCode.L:      return kb.lKey.wasPressedThisFrame;
                case KeyCode.M:      return kb.mKey.wasPressedThisFrame;
                case KeyCode.N:      return kb.nKey.wasPressedThisFrame;
                case KeyCode.O:      return kb.oKey.wasPressedThisFrame;
                case KeyCode.P:      return kb.pKey.wasPressedThisFrame;
                case KeyCode.Q:      return kb.qKey.wasPressedThisFrame;
                case KeyCode.R:      return kb.rKey.wasPressedThisFrame;
                case KeyCode.S:      return kb.sKey.wasPressedThisFrame;
                case KeyCode.T:      return kb.tKey.wasPressedThisFrame;
                case KeyCode.U:      return kb.uKey.wasPressedThisFrame;
                case KeyCode.V:      return kb.vKey.wasPressedThisFrame;
                case KeyCode.W:      return kb.wKey.wasPressedThisFrame;
                case KeyCode.X:      return kb.xKey.wasPressedThisFrame;
                case KeyCode.Y:      return kb.yKey.wasPressedThisFrame;
                case KeyCode.Z:      return kb.zKey.wasPressedThisFrame;
                case KeyCode.Tab:    return kb.tabKey.wasPressedThisFrame;
                case KeyCode.Space:  return kb.spaceKey.wasPressedThisFrame;
                case KeyCode.Escape: return kb.escapeKey.wasPressedThisFrame;
                case KeyCode.F1:     return kb.f1Key.wasPressedThisFrame;
                case KeyCode.F2:     return kb.f2Key.wasPressedThisFrame;
                case KeyCode.F3:     return kb.f3Key.wasPressedThisFrame;
                case KeyCode.F4:     return kb.f4Key.wasPressedThisFrame;
                case KeyCode.Alpha1: return kb.digit1Key.wasPressedThisFrame;
                case KeyCode.Alpha2: return kb.digit2Key.wasPressedThisFrame;
                case KeyCode.Alpha3: return kb.digit3Key.wasPressedThisFrame;
                case KeyCode.Alpha4: return kb.digit4Key.wasPressedThisFrame;
                case KeyCode.Alpha5: return kb.digit5Key.wasPressedThisFrame;
                case KeyCode.Alpha6: return kb.digit6Key.wasPressedThisFrame;
                case KeyCode.Alpha7: return kb.digit7Key.wasPressedThisFrame;
                case KeyCode.Alpha8: return kb.digit8Key.wasPressedThisFrame;
                default:             return false;
            }
        }

        static bool GetNewSystemKey(KeyCode key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;

            switch (key)
            {
                case KeyCode.LeftControl:  return kb.leftCtrlKey.isPressed;
                case KeyCode.RightControl: return kb.rightCtrlKey.isPressed;
                case KeyCode.LeftShift:    return kb.leftShiftKey.isPressed;
                case KeyCode.RightShift:   return kb.rightShiftKey.isPressed;
                case KeyCode.LeftAlt:      return kb.leftAltKey.isPressed;
                case KeyCode.RightAlt:     return kb.rightAltKey.isPressed;
                default:                   return false;
            }
        }
#endif
    }
}