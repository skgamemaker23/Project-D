using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    public class PickupManager : MonoBehaviour
    {
        [Header("Localization")]
        [Tooltip("Leave null to use built-in English strings.")]
        public InventoryUILocalization localization;

        [Header("Input")]
        public InputConfig inputConfig;
        public KeyCode manualPickupKey = KeyCode.E;
        public KeyCode toggleAutoPickupKey = KeyCode.P;

        [Header("Pickup")]
        public float pickupRange = 3.5f;
        public LayerMask pickupLayerMask = ~0;
        [Tooltip("Radius (m) of the aim cast. 0 = thin ray (old behaviour). ~0.4 makes " +
                 "low/small dropped items easy to target without pixel-perfect aim.")]
        public float aimRadius = 0.4f;

        [Header("Camera overrides")]
        public Camera tpsCamera;

        [Header("Crosshair")]
        public bool showCrosshair = true;
        public float crosshairSize = 20f;
        public float crosshairThickness = 2f;
        public float crosshairGap = 4f;
        public Color crosshairColor = new Color(1f, 1f, 1f, 0.85f);
        public Color crosshairHoverColor = new Color(0.95f, 0.85f, 0.20f, 1f);
        public bool showCenterDot = true;


        private ICameraModeProvider _modeSwitcher;
        private WorldItem _targetItem;

        private Canvas _crosshairCanvas;
        private Image _crosshairLeft, _crosshairRight;
        private Image _crosshairUp, _crosshairDown;
        private Image _centerDot;


        string L(string locValue, string fallback) =>
            string.IsNullOrEmpty(locValue) ? fallback : locValue;

        void Awake()
        {
            _modeSwitcher = GetComponent<ICameraModeProvider>();
        }
        void Start() => BuildCrosshairUI();

        void OnEnable()
        {
            if (LocalizationManager.Current != null) localization = LocalizationManager.Current;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        }
        void OnDisable() => LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;

        // HUD hint text is formatted each frame, so swapping the reference is enough.
        void HandleLanguageChanged()
        {
            if (LocalizationManager.Current != null) localization = LocalizationManager.Current;
        }

        void Update()
        {
            DetectTarget();
            UpdateCrosshairVisual();
            UpdatePromptHint();
            HandleToggle();
            if (UIInputGate.Block) return;
            TryAutoPickup();
            HandleManualPickup();
        }

        void DetectTarget()
        {
            _targetItem = null;
            DetectTargetRaycast();
        }

        void DetectTargetRaycast()
        {
            Camera cam = GetActiveCameraForMode();
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(
                new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));

            // Raycast far enough to reach through the TPS camera distance, but
            // accept the item only if it's within pickupRange of the PLAYER (not
            // the camera). In TPS the camera sits behind/away and zooms, so a
            // camera-distance limit would make pickup depend on zoom. Measuring
            // from the player keeps pickupRange meaningful in every camera mode.
            float rayLength = pickupRange + 50f;   // generous; real check is player-distance
            // Fat aim: a sphere so low/small items don't need pixel-perfect aim. The scan
            // below is unchanged — it still sorts by distance, skips the player and any
            // non-item colliders, and accepts the item only within pickupRange of the player.
            var hits = (aimRadius > 0f)
                ? Physics.SphereCastAll(ray, aimRadius, rayLength, pickupLayerMask)
                : Physics.RaycastAll(ray, rayLength, pickupLayerMask);
            if (hits.Length == 0) return;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;   // skip player

                var wi = h.collider.GetComponent<WorldItem>()
                      ?? h.collider.GetComponentInParent<WorldItem>();
                if (wi != null)
                {
                    // NB: drop-immunity is NOT checked here — it only blocks
                    // AUTO-pickup (see TryAutoPickup). A just-dropped item must
                    // still be targetable so the hint shows and manual pickup works.
                    // Distance check is from the player, so TPS zoom doesn't matter.
                    float distToPlayer = Vector3.Distance(transform.position, wi.transform.position);
                    if (distToPlayer <= pickupRange)
                        _targetItem = wi;
                    return;
                }
                // keep scanning past non-item colliders (ground, etc.)
            }
        }

        void HandleToggle()
        {
            if (GetKeyDown(toggleAutoPickupKey))
                Settings.Current.AutoPickupEnabled = !Settings.Current.AutoPickupEnabled;
        }

        void TryAutoPickup()
        {
            if (!Settings.Current.AutoPickupEnabled) return;

            // Overloaded (weight above maxWeight) → auto-pickup is disabled. Manual (E) still
            // works, so you can deliberately grab what you need / sort things out. Via the
            // (Core) contract, not a concrete PlayerInventory.
            var inv = InventoryProvider.Current;
            if (inv != null && inv.WeightRatio > 1f) return;

            var hits = Physics.OverlapSphere(
                transform.position, Settings.Current.AutoPickupRadius, pickupLayerMask);
            foreach (var hit in hits)
            {
                var wi = hit.GetComponent<WorldItem>()
                      ?? hit.GetComponentInParent<WorldItem>();
                if (wi == null) continue;
                if (wi.IsImmune) continue;
                wi.Interact();
            }
        }

        void HandleManualPickup()
        {
            // Instant pickup on key press, in both camera modes.
            if (!GetKeyDown(manualPickupKey)) return;
            if (_targetItem == null) return;
            _targetItem.Interact();
            _targetItem = null;
        }

        Camera GetActiveCameraForMode()
        {
            // Explicit per-mode override set on this component takes priority.
            if (GetMode() == CameraMode.TPS && tpsCamera != null) return tpsCamera;
            // Otherwise defer to the mode provider's active camera (it owns the rig).
            var provided = _modeSwitcher?.ActiveCamera();
            if (provided != null) return provided;
            return Camera.main;
        }

        void BuildCrosshairUI()
        {
            var go = new GameObject("[Crosshair]");
            DontDestroyOnLoad(go);
            _crosshairCanvas = go.AddComponent<Canvas>();
            _crosshairCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _crosshairCanvas.sortingOrder = 99;
            go.AddComponent<CanvasScaler>();
            _crosshairLeft = MakeCrosshairBar(go.transform, "Left");
            _crosshairRight = MakeCrosshairBar(go.transform, "Right");
            _crosshairUp = MakeCrosshairBar(go.transform, "Up");
            _crosshairDown = MakeCrosshairBar(go.transform, "Down");
            var dotGO = new GameObject("Dot");
            dotGO.transform.SetParent(go.transform, false);
            var dotRT = dotGO.AddComponent<RectTransform>();
            dotRT.anchorMin = dotRT.anchorMax = new Vector2(0.5f, 0.5f);
            dotRT.pivot = new Vector2(0.5f, 0.5f);
            dotRT.sizeDelta = new Vector2(crosshairThickness, crosshairThickness);
            _centerDot = dotGO.AddComponent<Image>();
            _centerDot.color = crosshairColor;
            UpdateCrosshairVisual();
        }

        Image MakeCrosshairBar(Transform parent, string barName)
        {
            var go = new GameObject(barName);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return go.AddComponent<Image>();
        }

        void UpdateCrosshairVisual()
        {
            if (_crosshairCanvas == null) return;
            bool visible = showCrosshair && !UIInputGate.Block;
            _crosshairCanvas.gameObject.SetActive(visible);
            if (!visible) return;
            Color col = (_targetItem != null) ? crosshairHoverColor : crosshairColor;
            float arm = crosshairSize * 0.5f;
            float gap = crosshairGap;
            float t = crosshairThickness;
            SetBar(_crosshairLeft, new Vector2(-(gap + arm * 0.5f), 0f), new Vector2(arm, t), col);
            SetBar(_crosshairRight, new Vector2((gap + arm * 0.5f), 0f), new Vector2(arm, t), col);
            SetBar(_crosshairUp, new Vector2(0f, (gap + arm * 0.5f)), new Vector2(t, arm), col);
            SetBar(_crosshairDown, new Vector2(0f, -(gap + arm * 0.5f)), new Vector2(t, arm), col);
            if (_centerDot != null)
            {
                _centerDot.gameObject.SetActive(showCenterDot && _targetItem != null);
                _centerDot.color = col;
                _centerDot.rectTransform.sizeDelta =
                    new Vector2(crosshairThickness + 1f, crosshairThickness + 1f);
            }
        }

        void SetBar(Image img, Vector2 pos, Vector2 size, Color col)
        {
            if (img == null) return;
            img.color = col;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = size;
        }

        // Feeds the pickup prompt into the shared HintSystem (uGUI).
        // Cleared when nothing is targeted or input is gated.
        // Always show the manual "[key] pick up" prompt (even when auto-pickup is on — manual
        // pickup still works). Centred like the chest/station prompts via the shared HintSystem.
        void UpdatePromptHint()
        {
            if (UIInputGate.Block || _targetItem == null || _targetItem.itemData == null)
            {
                HintSystem.ClearPrompt();
                return;
            }

            string qty = _targetItem.quantity > 1 ? $" x{_targetItem.quantity}" : "";

            // DisplayName, not itemName: the raw field is the authoring string and never
            // changes with the language, so the prompt used to show the asset's English
            // name — "Baked_poultry" — while every other label was translated.
            // Accent the item name so it reads apart from the "pick up [E]" verb, the way the
            // old prompt did. HintSystem renders rich text; the colour is the skin accent.
            var accent = CoreBaseSkin.Resolve(null).accentColors.textPrimary;
            string hex = ColorUtility.ToHtmlStringRGB(accent);
            string nameQty = $"<color=#{hex}>{_targetItem.itemData.DisplayName}{qty}</color>";

            // Argument order was swapped against the format's own intent: "{0} — pick up {1}"
            // reads as ITEM first and the KEY in the brackets, but the key was passed first,
            // producing "E — pick up [Bread]".
            string fmt = Text("ui.inventory.pickup.manual", "{0}  \u2014  pick up  [{1}]");
            HintSystem.SetPrompt(string.Format(fmt, nameQty, manualPickupKey.ToString()));
        }

        /// <summary>
        /// A string from the active dictionary, with a built-in fallback. Loc.T returns the
        /// key itself when there's no translation — that's the miss signal: showing the player
        /// "ui.survival.harvest.format" is worse than showing the English phrase.
        /// </summary>
        static string Text(string key, string fallback)
        {
            string value = Loc.T(key);
            return string.IsNullOrEmpty(value) || value == key ? fallback : value;
        }

        CameraMode GetMode() =>
            _modeSwitcher != null
                ? _modeSwitcher.CurrentMode
                : CameraMode.FPS;

        bool GetKeyDown(KeyCode key)
        {
            if (inputConfig != null) return inputConfig.GetKeyDown(key);
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;
            return key switch
            {
                KeyCode.E => kb.eKey.wasPressedThisFrame,
                KeyCode.P => kb.pKey.wasPressedThisFrame,
                _         => false,
            };
#else
            return Input.GetKeyDown(key);
#endif
        }
    }
}