using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// A reusable "split stack" modal window with the Variant A visual style
    /// (gradient window + frame, slider, numeric input, gradient buttons).
    /// Lives in Core, so it's used by the inventory, storage, and any
    /// other layer — all logic is handed off via the onConfirm(amount) callback.
    ///
    /// Opens above everything (its own canvas with a high sortingOrder),
    /// clicking the dimmed backdrop closes it. Style comes from the passed CoreBaseSkin.
    /// </summary>
    public class SplitSliderDialog
    {
        GameObject _overlay;
        public bool IsOpen => _overlay != null;

        public void Close()
        {
            if (_overlay != null) { UIBuilderHelpers.SafeDestroy(_overlay); _overlay = null; }
        }

        /// <summary>
        /// Shows the window. max — the max amount to split off (usually quantity-1),
        /// defaultVal — the starting value, onConfirm — what to do with the chosen
        /// amount. Texts are passed pre-built (localize at the call site).
        /// </summary>
        public void Open(Transform canvas, CoreBaseSkin core, Font font,
            int max, int defaultVal, string title, string confirmLbl, string cancelLbl,
            System.Action<int> onConfirm)
        {
            Close();
            if (max < 1) return;
            if (core == null) core = CoreBaseSkin.Fallback;
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            defaultVal = Mathf.Clamp(defaultVal, 1, max);

            var chrome = core.windowChrome;
            var accent = core.accentColors;

            // ── Its own INDEPENDENT canvas: reference 1920×1080, so the window
            // size is the same from the inventory, storage, or any other window
            // (the parent canvas's scale isn't inherited). The canvas parameter isn't
            // used as a parent — kept only for call-site compatibility.
            _overlay = new GameObject("SplitDialog_Canvas");
            var rootCanvas = _overlay.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 30000;   // above windows, below context menu (32000)
            var scaler = _overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            _overlay.AddComponent<GraphicRaycaster>();
            var oImg = _overlay.AddComponent<Image>();
            oImg.color = new Color(0f, 0f, 0f, 0.45f);
            oImg.raycastTarget = true;
            var oBtn = _overlay.AddComponent<Button>();
            oBtn.transition = Selectable.Transition.None;
            oBtn.onClick.AddListener(Close);

            // ── Window ───────────────────────────────────────────────────────────
            var win = new GameObject("SplitWindow");
            win.transform.SetParent(_overlay.transform, false);
            var wRT = win.AddComponent<RectTransform>();
            wRT.anchorMin = wRT.anchorMax = new Vector2(0.5f, 0.5f);
            wRT.pivot = new Vector2(0.5f, 0.5f);
            wRT.sizeDelta = new Vector2(420f, 220f);
            win.AddComponent<Image>().raycastTarget = true;   // swallow clicks
            var wBtn = win.AddComponent<Button>();
            wBtn.transition = Selectable.Transition.None;
            UIBuilderHelpers.ApplyWindowSurface(win, core.surfaceWindow, true);

            MakeText(win.transform, "Title", title, font, 18, FontStyle.Bold, chrome.title,
                new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.98f), TextAnchor.MiddleCenter);

            // ── Slider ──
            var sliderGO = new GameObject("Slider");
            sliderGO.transform.SetParent(win.transform, false);
            var sRT = sliderGO.AddComponent<RectTransform>();
            sRT.anchorMin = new Vector2(0.07f, 0.46f);
            sRT.anchorMax = new Vector2(0.93f, 0.62f);
            sRT.offsetMin = sRT.offsetMax = Vector2.zero;
            var slider = sliderGO.AddComponent<Slider>();
            slider.minValue = 1; slider.maxValue = max; slider.wholeNumbers = true;

            var trackGO = new GameObject("Track");
            trackGO.transform.SetParent(sliderGO.transform, false);
            var tRT = trackGO.AddComponent<RectTransform>();
            tRT.anchorMin = new Vector2(0f, 0.35f); tRT.anchorMax = new Vector2(1f, 0.65f);
            tRT.offsetMin = tRT.offsetMax = Vector2.zero;
            UIBuilderHelpers.MakeCardBg(trackGO, core.progressBar.background, core.progressBar.background,
                core.progressBar.border, 1f, true);

            var handleAreaGO = new GameObject("HandleArea");
            handleAreaGO.transform.SetParent(sliderGO.transform, false);
            var haRT = handleAreaGO.AddComponent<RectTransform>();
            haRT.anchorMin = Vector2.zero; haRT.anchorMax = Vector2.one;
            haRT.offsetMin = haRT.offsetMax = Vector2.zero;

            var handleGO = new GameObject("Handle");
            handleGO.transform.SetParent(handleAreaGO.transform, false);
            var hRT = handleGO.AddComponent<RectTransform>();
            hRT.sizeDelta = new Vector2(36f, 36f);
            var hImg = handleGO.AddComponent<Image>();
            hImg.color = accent.accent;
            slider.targetGraphic = hImg;
            slider.handleRect = hRT;
            slider.direction = Slider.Direction.LeftToRight;

            // ── Value label + numeric input ──
            var valueLbl = MakeText(win.transform, "ValueLbl", $"{defaultVal} / {max}", font,
                20, FontStyle.Bold, chrome.title,
                new Vector2(0.05f, 0.66f), new Vector2(0.45f, 0.82f), TextAnchor.MiddleLeft);
            valueLbl.raycastTarget = false;

            var inputGO = new GameObject("Input");
            inputGO.transform.SetParent(win.transform, false);
            var iRT = inputGO.AddComponent<RectTransform>();
            iRT.anchorMin = new Vector2(0.55f, 0.66f); iRT.anchorMax = new Vector2(0.95f, 0.82f);
            iRT.offsetMin = iRT.offsetMax = Vector2.zero;
            var iImg = inputGO.AddComponent<Image>();
            iImg.color = core.progressBar.background;
            var input = inputGO.AddComponent<InputField>();
            var iText = MakeText(inputGO.transform, "Text", "", font, 18, FontStyle.Normal, chrome.label,
                Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            iText.rectTransform.offsetMin = new Vector2(6f, 0f);
            iText.rectTransform.offsetMax = new Vector2(-6f, 0f);
            input.textComponent = iText;
            input.contentType = InputField.ContentType.IntegerNumber;
            input.text = defaultVal.ToString();

            slider.value = defaultVal;
            bool syncing = false;
            slider.onValueChanged.AddListener(v =>
            {
                if (syncing) return;
                syncing = true;
                int iv = Mathf.RoundToInt(v);
                input.text = iv.ToString();
                valueLbl.text = $"{iv} / {max}";
                syncing = false;
            });
            input.onValueChanged.AddListener(str =>
            {
                if (syncing) return;
                syncing = true;
                if (int.TryParse(str, out int v))
                {
                    int clamped = Mathf.Clamp(v, 1, max);
                    slider.value = clamped;
                    valueLbl.text = $"{clamped} / {max}";
                }
                syncing = false;
            });

            int CurrentValue() => Mathf.Clamp(Mathf.RoundToInt(slider.value), 1, max);
            void Confirm()
            {
                int amount = CurrentValue();
                Close();
                onConfirm?.Invoke(amount);
            }
            input.onSubmit.AddListener(_ => Confirm());

            // ── Confirm / Cancel (gradient) ──
            var confirmGO = new GameObject("Confirm");
            confirmGO.transform.SetParent(win.transform, false);
            var cRT = confirmGO.AddComponent<RectTransform>();
            cRT.anchorMin = new Vector2(0.10f, 0.06f); cRT.anchorMax = new Vector2(0.55f, 0.30f);
            cRT.offsetMin = cRT.offsetMax = Vector2.zero;
            var cLabel = MakeText(confirmGO.transform, "L", confirmLbl, font, 17, FontStyle.Bold,
                chrome.label, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            cLabel.raycastTarget = false;
            var cBtn = confirmGO.AddComponent<Button>();
            var cGrad = UIBuilderHelpers.ApplyGradientButton(confirmGO, core.gradientButton, cBtn, cLabel,
                default, default, default, false);
            cBtn.targetGraphic = cGrad;
            cBtn.onClick.AddListener(Confirm);

            var cancelGO = new GameObject("Cancel");
            cancelGO.transform.SetParent(win.transform, false);
            var xRT = cancelGO.AddComponent<RectTransform>();
            xRT.anchorMin = new Vector2(0.57f, 0.06f); xRT.anchorMax = new Vector2(0.90f, 0.30f);
            xRT.offsetMin = xRT.offsetMax = Vector2.zero;
            var xLabel = MakeText(cancelGO.transform, "L", cancelLbl, font, 17, FontStyle.Bold,
                chrome.label, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            xLabel.raycastTarget = false;
            var xBtn = cancelGO.AddComponent<Button>();
            var xGrad = UIBuilderHelpers.ApplyGradientButton(cancelGO, core.gradientButton, xBtn, xLabel,
                default, default, default, false);
            xBtn.targetGraphic = xGrad;
            xBtn.onClick.AddListener(Close);
        }

        static Text MakeText(Transform parent, string name, string content, Font font,
            int fontSize, FontStyle style, Color color, Vector2 aMin, Vector2 aMax, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var txt = go.AddComponent<Text>();
            txt.text = content; txt.font = font; txt.fontSize = fontSize;
            txt.fontStyle = style; txt.color = color; txt.alignment = align;
            return txt;
        }
    }
}