using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// Single, layer-neutral on-screen hint system (uGUI). Two channels:
    ///
    ///   • PROMPT — a held hint shown while something is relevant: "pick up [E]",
    ///     "open door [E]", "use station [E]". Call <see cref="SetPrompt"/> every frame it
    ///     applies and <see cref="ClearPrompt"/> when it no longer does.
    ///   • TOAST — a one-shot message that fades on its own: "Equip a hammer to build",
    ///     "Inventory full", "Locked". Call <see cref="Toast"/> once.
    ///
    /// Any layer or a buyer calls these statically — no reference needed. The visual (font,
    /// text colour, background sprite) comes from <see cref="CoreBaseSkin"/>, so hints match
    /// the rest of the UI and can be reskinned. A hidden instance auto-creates itself on first
    /// use, so nothing needs to be placed in the scene.
    /// </summary>
    [DisallowMultipleComponent]
    public class HintSystem : MonoBehaviour
    {
        [Tooltip("Optional skin for the hint's font / colour / background sprite. " +
                 "Empty → CoreBaseSkin.Fallback defaults.")]
        public CoreBaseSkin skin;

        [Header("Prompt")]
        [Tooltip("Master toggle for the interaction prompt (\"Open [E]\"). Off → the prompt " +
                 "doesn't show. Toasts are NOT affected by this.")]
        public bool showPrompt = true;

        [Header("Layout")]
        [Range(0f, 1f)] public float promptScreenY = 0.6f;
        public int fontSize = 30;
        [Tooltip("Absolute cap on the panel's width (px).")]
        public float maxWidth = 720f;
        [Tooltip("Width cap as a fraction of the screen (0..1). Final width = min(maxWidth, screen × this fraction).")]
        [Range(0.1f, 1f)] public float hintWidthFraction = 0.5f;
        public float padding = 14f;

        [Header("Timing")]
        [Tooltip("Default seconds a toast stays fully visible before fading.")]
        public float toastSeconds = 1.6f;
        [Tooltip("Fade in/out duration (seconds) for toasts.")]
        public float fadeSeconds = 0.25f;

        // ── Static entry points ────────────────────────────────────────────────

        static HintSystem _instance;

        static HintSystem Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("HintSystem");
                    _instance = go.AddComponent<HintSystem>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        /// <summary>Show/refresh the held prompt this frame (e.g. "pick up [E]"). Optional
        /// screen position (pixels) places it there — e.g. near the cursor — else centre band.</summary>
        public static void SetPrompt(string text, Vector2? screenPos = null) =>
            Instance.SetPromptInternal(text, screenPos);

        /// <summary>Hide the held prompt (call when nothing is targeted).</summary>
        public static void ClearPrompt() { if (_instance != null) _instance.SetPromptInternal(null); }

        /// <summary>Flash a one-shot message that fades on its own.</summary>
        public static void Toast(string text, float seconds = -1f) => Instance.ToastInternal(text, seconds);

        // ── Runtime UI ─────────────────────────────────────────────────────────

        Canvas _canvas;
        RectTransform _promptRoot, _toastRoot;
        Image _promptBg, _toastBg;
        Text _promptText, _toastText;

        string _prompt;
        Vector2? _promptPos;
        bool _promptShownThisFrame;
        float _toastUntil, _toastFadeFrom;

        // Active skin (player's choice, restored across sessions) rather than only the
        // inspector field — empty after the rig move, which dropped the prompt to fallback.
        CoreBaseSkin Skin => CoreBaseSkin.Resolve(skin);

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            BuildUI();
        }

        void OnDestroy() { if (_instance == this) _instance = null; }

        void SetPromptInternal(string text, Vector2? screenPos = null)
        {
            // A non-empty request wins; an empty one (ClearPrompt) doesn't erase a prompt
            // set in the same frame by another source. If nobody set a prompt this
            // frame, auto-hide in LateUpdate takes care of it.
            if (!string.IsNullOrEmpty(text))
            {
                _prompt = text;
                _promptPos = screenPos;
                _promptShownThisFrame = true;
            }
        }

        void ToastInternal(string text, float seconds)
        {
            if (_toastText == null) return;
            _toastText.text = text;
            _toastUntil = Time.unscaledTime + (seconds > 0f ? seconds : toastSeconds);
            _toastFadeFrom = _toastUntil + Mathf.Max(0.01f, fadeSeconds);
        }

        void LateUpdate()
        {
            // Prompt: visible only while something set it this frame AND the channel is enabled.
            bool promptVisible = showPrompt && _promptShownThisFrame && !string.IsNullOrEmpty(_prompt);
            if (_promptRoot != null && _promptRoot.gameObject.activeSelf != promptVisible)
                _promptRoot.gameObject.SetActive(promptVisible);
            if (promptVisible)
            {
                _promptText.text = _prompt;
                if (_promptPos.HasValue) PlaceAtScreenPoint(_promptRoot, _promptText, _promptPos.Value);
                else PositionAndSize(_promptRoot, _promptBg, _promptText, promptScreenY);
            }
            _promptShownThisFrame = false;

            // Toast: fade out after its lifetime.
            if (_toastRoot != null)
            {
                float now = Time.unscaledTime;
                bool active = now < _toastFadeFrom;
                if (_toastRoot.gameObject.activeSelf != active)
                    _toastRoot.gameObject.SetActive(active);
                if (active)
                {
                    float alpha = now <= _toastUntil
                        ? 1f
                        : Mathf.InverseLerp(_toastFadeFrom, _toastUntil, now); // 1→0 across fade
                    SetGroupAlpha(_toastBg, _toastText, Mathf.Clamp01(alpha));
                    PositionAndSize(_toastRoot, _toastBg, _toastText, promptScreenY - 0.10f);
                }
            }
        }

        // ── Build + style ──────────────────────────────────────────────────────

        void BuildUI()
        {
            // The hint canvas must be a ROOT object, never parented to another Canvas.
            // A ScreenSpaceOverlay canvas nested inside another canvas is drawn in the
            // parent's space and ignores its own sortingOrder — which is exactly what made
            // the prompt invisible once HintSystem was moved under the UI Canvas. Kept at the
            // scene root (and surviving loads) it overlays everything as intended, wherever
            // the HintSystem component itself happens to live.
            var canvasGO = new GameObject("HintCanvas");
            _canvas = canvasGO.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5000;   // above gameplay HUD
            canvasGO.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            if (Application.isPlaying) DontDestroyOnLoad(canvasGO);

            (_promptRoot, _promptBg, _promptText) = BuildPanel("Prompt");
            (_toastRoot, _toastBg, _toastText) = BuildPanel("Toast");
            _promptRoot.gameObject.SetActive(false);
            _toastRoot.gameObject.SetActive(false);
        }

        (RectTransform root, Image bg, Text text) BuildPanel(string name)
        {
            var rootGO = new GameObject(name);
            rootGO.transform.SetParent(_canvas.transform, false);
            var root = rootGO.AddComponent<RectTransform>();
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);

            var bg = rootGO.AddComponent<Image>();
            var panel = Skin.panel;
            bg.sprite = panel != null ? panel.sprite : null;
            bg.type = Image.Type.Sliced;
            // Always a visible backing: skinned colour if it has a sprite, else a dark plate.
            bg.color = (panel != null && bg.sprite != null)
                ? panel.color
                : new Color(0.06f, 0.05f, 0.04f, 0.62f);
            bg.raycastTarget = false;

            var textGO = new GameObject("Text");
            textGO.transform.SetParent(root, false);
            var trt = textGO.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(padding, padding * 0.5f);
            trt.offsetMax = new Vector2(-padding, -padding * 0.5f);

            var text = textGO.AddComponent<Text>();
            text.font = Skin.bodyFont != null ? Skin.bodyFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            // Guarantee readability: if the skin colour is missing/near-transparent, use a warm off-white.
            // Hint text colour comes from the skin (reacts to reskins); forced readable if near-transparent.
            Color label = Skin.accentColors.textPrimary;
            text.color = label.a < 0.2f ? new Color(1f, 0.95f, 0.65f, 1f) : new Color(label.r, label.g, label.b, 1f);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = true;   // lets callers accent part of the line, e.g. the item name

            return (root, bg, text);
        }

        /// <summary>Preferred width of the VISIBLE text: rich-text tags like &lt;color&gt; must not
        /// count toward the box, or the frame grows by the length of the markup, not the words.</summary>
        static float VisibleWidth(Text text)
        {
            // Measure with the tags removed, using Unity's own preferredWidth. Swapping the
            // string in and back is more reliable than the layout generator, whose units
            // differ on an overlay canvas and gave a short, clipped box.
            string full = text.text;
            text.text = StripTags(full);
            float w = text.preferredWidth;
            text.text = full;   // restore the coloured version for display
            return w;
        }

        static string StripTags(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            bool inTag = false;
            foreach (char c in s)
            {
                if (c == '<') inTag = true;
                else if (c == '>') inTag = false;
                else if (!inTag) sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Width cap for the panel: min(absolute maxWidth, hintWidthFraction of the screen),
        /// never wider than the screen itself. Previously maxWidth was never read — width was clamped straight to the screen.</summary>
        float WidthCap()
        {
            float cap = Mathf.Min(maxWidth, Screen.width * Mathf.Clamp01(hintWidthFraction));
            return Mathf.Min(cap, Screen.width - 24f);
        }

        void PositionAndSize(RectTransform root, Image bg, Text text, float screenY)
        {
            // Width is bounded by WidthCap() (maxWidth + screen fraction): a long item name
            // gets room, while a single-line prompt has nowhere to wrap anyway.
            float w = Mathf.Clamp(VisibleWidth(text) + padding * 2f, 120f, WidthCap());
            float h = fontSize + padding;
            root.sizeDelta = new Vector2(w, h);
            root.anchoredPosition = new Vector2(0f, (screenY - 0.5f) * Screen.height);
        }

        void PlaceAtScreenPoint(RectTransform root, Text text, Vector2 screenPoint)
        {
            float w = Mathf.Clamp(VisibleWidth(text) + padding * 2f, 120f, WidthCap());
            float h = fontSize + padding;
            root.sizeDelta = new Vector2(w, h);
            // Offset from screen centre; clamp so the box stays fully on-screen.
            float x = Mathf.Clamp(screenPoint.x, w * 0.5f, Screen.width - w * 0.5f) - Screen.width * 0.5f;
            float y = Mathf.Clamp(screenPoint.y, h * 0.5f, Screen.height - h * 0.5f) - Screen.height * 0.5f;
            root.anchoredPosition = new Vector2(x, y);
        }

        static void SetGroupAlpha(Image bg, Text text, float a)
        {
            if (bg != null) { var c = bg.color; c.a = (bg.sprite != null ? bg.color.a : 0.62f) * a; bg.color = new Color(bg.color.r, bg.color.g, bg.color.b, c.a); }
            if (text != null) { var c = text.color; c.a = a; text.color = c; }
        }
    }
}