using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Switches the player between two camera/controller modes: FPS and TPS. Press M to toggle.
    ///
    /// Setup:
    ///   Add to Player alongside SimpleFPS and ThirdPersonController.
    ///   Assign fpsCamera and tpsCameraTarget.
    ///   Anything on the same GameObject that implements ICameraModeListener is notified
    ///   automatically (BuildingSystem does — it rebuilds the ghost and the aim ray).
    ///
    /// This component knows NOTHING about building. It used to do
    /// GetComponent&lt;BuildingSystem&gt;() for a single call — and that one line dragged the
    /// whole paid Builder assembly into Demo, so a buyer of the free package could not compile
    /// the demo at all. The dependency is now INVERTED through ICameraModeListener (a Core
    /// contract): no Builder → no listeners → the camera just switches, silently.
    ///
    /// (A TopDown / click-to-move mode used to live here. It was removed: unused, and it forced
    /// a dead branch into pickup, ghost raycasting, demolish range, the animator and the input
    /// config. To add a third mode, extend CameraMode and mirror the pattern below.)
    /// </summary>
    public class CameraModeSwitcher : MonoBehaviour, ICameraModeProvider
    {
        [Header("Mode")]
        public CameraMode startMode = CameraMode.TPS;

        [Header("References")]
        [Tooltip("Child Camera for FPS mode.")]
        public Camera fpsCamera;

        [Tooltip("Parent GameObject of the TPS camera rig (TPSCameraTarget).")]
        public GameObject tpsCameraTarget;

        public CameraMode CurrentMode { get; private set; }

        private SimpleFPS fpsCon;
        private ThirdPersonController tpsCon;

        // Whoever cares about the mode. We never learn who they are — BuildingSystem is one of
        // them when the paid package is installed, and nothing at all when it isn't.
        private ICameraModeListener[] _modeListeners;

        void Awake()
        {
            // Announce ourselves so objects that aren't on the player (chests, stations) can reach
            // the active camera without guessing via Camera.main / the MainCamera tag.
            CameraModeProvider.Register(this);

            fpsCon = GetComponent<SimpleFPS>();
            tpsCon = GetComponent<ThirdPersonController>();
            // InChildren(true): BuildingSystem lives on a child BuilderRig, not on the player —
            // so the player prefab carries NOT A SINGLE Builder component (otherwise a buyer
            // without Builder would get missing scripts). true = including disabled objects.

            _modeListeners = GetComponentsInChildren<ICameraModeListener>(true);
        }

        void OnDestroy() => CameraModeProvider.Unregister(this);

        void Start() => ApplyMode(startMode);

        void Update()
        {
            if (GetModeToggleDown()) CycleMode();
        }

        static bool GetModeToggleDown()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.mKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.M);
#endif
        }

        // Two modes → this is a toggle. Kept as a modulo cycle so adding a third mode to
        // CameraMode needs only the count changed, not the control flow rewritten.
        void CycleMode()
        {
            int next = ((int)CurrentMode + 1) % 2;
            ApplyMode((CameraMode)next);
        }

        public void ApplyMode(CameraMode mode)
        {
            CurrentMode = mode;

            bool isFPS = mode == CameraMode.FPS;
            bool isTPS = mode == CameraMode.TPS;

            // Controllers
            if (fpsCon != null) fpsCon.enabled = isFPS;
            if (tpsCon != null) tpsCon.enabled = isTPS;

            // Cameras
            if (fpsCamera != null)
                fpsCamera.gameObject.SetActive(isFPS);

            if (tpsCameraTarget != null)
                tpsCameraTarget.SetActive(isTPS);

            // Cursor: both remaining modes are mouse-look, so the cursor is always locked.
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // Tell whoever is listening. Resolved late (not cached from Awake only) so a listener
            // added at runtime still hears about it.
            NotifyListeners(mode);
        }

        void NotifyListeners(CameraMode mode)
        {
            if (_modeListeners == null || _modeListeners.Length == 0)
            {
                _modeListeners = GetComponentsInChildren<ICameraModeListener>(true);
                if (_modeListeners == null || _modeListeners.Length == 0) return;
            }

            Camera cam = ActiveCamera();
            foreach (var listener in _modeListeners)
                listener?.OnModeChanged(mode, cam);
        }

        /// <summary>Re-apply the current mode (re-locks the cursor, re-activates
        /// the right cameras/controllers). Used by UI when a window closes.</summary>
        public void RefreshState() => ApplyMode(CurrentMode);

        public Camera ActiveCamera()
        {
            if (CurrentMode == CameraMode.FPS)
                return fpsCamera;

            if (CurrentMode == CameraMode.TPS && tpsCameraTarget != null)
            {
                Camera c = tpsCameraTarget.GetComponentInChildren<Camera>();
                if (c != null) return c;
            }

            return Camera.main;
        }
    }
}