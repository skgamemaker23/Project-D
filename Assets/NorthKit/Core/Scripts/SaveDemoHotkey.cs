using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// "Save / load" hotkeys, for testing. NOT an autosave: when the game saves is the
    /// buyer's decision, not the package's. The component can be deleted, calling
    /// SaveSystem.Instance.Save() from your own menu instead.
    ///
    /// Keys are read DIRECTLY, bypassing InputConfig and UIInputGate. This is
    /// deliberate: F5/F9 are debug keys, they shouldn't depend on whether a UI window
    /// is open or whether the key is mapped in the config. Those exact dependencies
    /// used to mute the hotkey before.
    /// </summary>
    [DisallowMultipleComponent]
    public class SaveDemoHotkey : MonoBehaviour
    {
        [Tooltip("Save key.")]
        public KeyCode saveKey = KeyCode.F5;

        [Tooltip("Load key.")]
        public KeyCode loadKey = KeyCode.F9;

        [Tooltip("Slot. Empty = the default slot from SaveSystem.")]
        public string slot = "";

        [Tooltip("Print to the console on every press — so it's visible that input is getting through.")]
        public bool verbose = false;

        void Update()
        {
            if (KeyDown(saveKey))
            {
                if (verbose) Debug.Log($"[Save] {saveKey} pressed.");
                Run(save: true);
            }
            else if (KeyDown(loadKey))
            {
                if (verbose) Debug.Log($"[Save] {loadKey} pressed.");
                Run(save: false);
            }
        }

        void Run(bool save)
        {
            var system = SaveSystem.Instance;
            if (system == null)
            {
                Debug.LogError("[Save] SaveSystem.Instance == null. The SaveSystem component isn't " +
                               "in the scene, or its object is disabled.");
                return;
            }
            string target = string.IsNullOrEmpty(slot) ? system.defaultSlot : slot;
            if (save) system.Save(target); else system.Load(target);
        }

        /// <summary>
        /// Reads the key under ANY Active Input Handling setting. The legacy
        /// Input.GetKeyDown THROWS if the project has only the new Input System
        /// enabled — so the branches are split by directives, not picked at random.
        /// </summary>
        static bool KeyDown(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;

            var control = kb[ToKey(key)];
            return control != null && control.wasPressedThisFrame;
#else
            return Input.GetKeyDown(key);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>KeyCode → Key for the new Input System (only function keys are needed).</summary>
        static UnityEngine.InputSystem.Key ToKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.F1: return UnityEngine.InputSystem.Key.F1;
                case KeyCode.F2: return UnityEngine.InputSystem.Key.F2;
                case KeyCode.F3: return UnityEngine.InputSystem.Key.F3;
                case KeyCode.F4: return UnityEngine.InputSystem.Key.F4;
                case KeyCode.F5: return UnityEngine.InputSystem.Key.F5;
                case KeyCode.F6: return UnityEngine.InputSystem.Key.F6;
                case KeyCode.F7: return UnityEngine.InputSystem.Key.F7;
                case KeyCode.F8: return UnityEngine.InputSystem.Key.F8;
                case KeyCode.F9: return UnityEngine.InputSystem.Key.F9;
                case KeyCode.F10: return UnityEngine.InputSystem.Key.F10;
                case KeyCode.F11: return UnityEngine.InputSystem.Key.F11;
                case KeyCode.F12: return UnityEngine.InputSystem.Key.F12;
                default: return UnityEngine.InputSystem.Key.None;
            }
        }
#endif
    }
}