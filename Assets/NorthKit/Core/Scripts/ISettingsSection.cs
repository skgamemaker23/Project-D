using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// A registrable settings sub-tab. Layers (Building, Survival, …) add their own
    /// settings (debug toggles, survival options) by implementing this on a component
    /// and registering it with <see cref="SettingsWindow"/> — WITHOUT touching the
    /// window's code. The settings window is a neutral Core frame; the sections come
    /// from the layers.
    /// </summary>
    public interface ISettingsSection
    {
        /// <summary>Sub-tab label (consider routing it through localization).</summary>
        string SettingsTabTitle { get; }

        /// <summary>Lower = earlier in the sub-tab order. The built-in Localization tab is 0.</summary>
        int SettingsOrder { get; }

        /// <summary>
        /// Build this section's UI into the given content area. Called when the window
        /// (re)builds. Use <paramref name="skin"/> for a consistent look.
        /// </summary>
        void BuildSettings(RectTransform content, CoreBaseSkin skin);
    }

    /// <summary>
    /// OPTIONAL companion to <see cref="ISettingsSection"/>: which group the section is filed
    /// under in the settings window's side list ("Game", "Interface", "System", or anything a
    /// buyer invents).
    ///
    /// <para>A separate interface rather than a member on ISettingsSection, so every existing
    /// section keeps compiling untouched — one that says nothing simply lands in the default
    /// group. Grouping is presentation, not part of the contract for having settings.</para>
    /// </summary>
    public interface ISettingsGrouped
    {
        /// <summary>Group label. Empty → the window's default group.</summary>
        string SettingsGroup { get; }
    }

    /// <summary>
    /// Shared raw-UI helpers for settings sections, so each section stays tiny and
    /// consistent instead of re-declaring the same builders. Lives next to the section
    /// contract because every section (in any layer) already depends on this file.
    /// </summary>
    public static class SettingsUI
    {
        /// <summary>Localized value, or the fallback when it's empty.</summary>
        public static string L(string value, string fallback) =>
            string.IsNullOrEmpty(value) ? fallback : value;

        public static RectTransform MakeRect(Transform parent, string name, Vector2 aMin, Vector2 aMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image MakeImage(Transform parent, string name, Vector2 aMin, Vector2 aMax, Color color)
        {
            var img = MakeRect(parent, name, aMin, aMax).gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text MakeText(Transform parent, string name, string text, Vector2 aMin, Vector2 aMax,
            int size, FontStyle style, Color color, Font font)
        {
            var rt = MakeRect(parent, name, aMin, aMax);
            var t = rt.gameObject.AddComponent<Text>();
            t.text = text;
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A full-width row pinned to the top of the content area, offset down by <paramref name="y"/>.</summary>
        public static Image Row(RectTransform content, CoreBaseSkin skin, float y, float height)
        {
            var row = MakeImage(content, "Row", new Vector2(0f, 1f), new Vector2(1f, 1f), skin.tabColors.normal);
            row.rectTransform.pivot = new Vector2(0.5f, 1f);
            row.rectTransform.sizeDelta = new Vector2(0f, height);
            row.rectTransform.anchoredPosition = new Vector2(0f, -y);
            return row;
        }

        public static Button Button(Transform parent, string name, string glyph, Vector2 aMin, Vector2 aMax,
            CoreBaseSkin skin, UnityEngine.Events.UnityAction onClick)
        {
            var img = MakeImage(parent, name, aMin, aMax, skin.tabColors.active);
            var btn = img.gameObject.AddComponent<Button>();
            if (skin.controlButton != null && skin.controlButton.HasSprites)
                skin.controlButton.ApplyToButton(btn, img);
            else
                btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var t = MakeText(img.transform, "Lbl", glyph, Vector2.zero, Vector2.one,
                22, FontStyle.Bold, skin.chrome.label, skin.bodyFont);
            t.alignment = TextAnchor.MiddleCenter;
            return btn;
        }

        /// <summary>
        /// A button of a FIXED pixel width, pinned to the right edge of its row and stacked
        /// right-to-left by <paramref name="rightOffset"/>.
        ///
        /// <para>Fraction-anchored buttons (0.44–0.62 of a row and so on) shrink with the panel,
        /// while their labels do not: a longer localized label (e.g. a translated "Save") then spills
        /// straight out of its own box and over the neighbour. A word needs the width a word needs.</para>
        /// </summary>
        public static Button ButtonRight(Transform parent, string name, string label,
            float width, float height, float rightOffset, CoreBaseSkin skin,
            UnityEngine.Events.UnityAction onClick, bool primary = true, Color labelOverride = default)
        {
            var img = MakeImage(parent, name, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                primary ? skin.tabColors.active : skin.tabColors.normal);
            var rt = img.rectTransform;
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(-rightOffset, 0f);

            var btn = img.gameObject.AddComponent<Button>();
            if (skin.controlButton != null && skin.controlButton.HasSprites)
                skin.controlButton.ApplyToButton(btn, img);
            else
                btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            Color c = labelOverride.a > 0.01f ? labelOverride
                : (primary ? skin.chrome.label : skin.accentColors.textSecondary);
            var t = MakeText(img.transform, "Lbl", label, Vector2.zero, Vector2.one,
                15, FontStyle.Bold, c, skin.bodyFont);
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;   // never spill past the frame
            return btn;
        }

        /// <summary>
        /// Builds a draggable UI slider (background + fill + handle), mirroring Unity's
        /// DefaultControls layout so it drags correctly. Configure range/value on the result.
        /// </summary>
        public static Slider MakeSlider(Transform parent, Vector2 aMin, Vector2 aMax, CoreBaseSkin skin)
        {
            var rootRt = MakeRect(parent, "Slider", aMin, aMax);
            var slider = rootRt.gameObject.AddComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;

            MakeImage(rootRt, "Background", new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), skin.tabColors.normal);

            var fillArea = MakeRect(rootRt, "Fill Area", new Vector2(0f, 0.35f), new Vector2(1f, 0.65f));
            fillArea.anchoredPosition = new Vector2(-5f, 0f);
            fillArea.sizeDelta = new Vector2(-20f, 0f);
            var fill = MakeImage(fillArea, "Fill", new Vector2(0f, 0f), new Vector2(1f, 1f), skin.tabColors.active);
            fill.rectTransform.sizeDelta = new Vector2(10f, 0f);

            var handleArea = MakeRect(rootRt, "Handle Slide Area", new Vector2(0f, 0f), new Vector2(1f, 1f));
            handleArea.sizeDelta = new Vector2(-20f, 0f);
            var handle = MakeImage(handleArea, "Handle", new Vector2(0f, 0f), new Vector2(1f, 1f), skin.chrome.label);
            handle.rectTransform.sizeDelta = new Vector2(18f, 0f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            return slider;
        }

        /// <summary>
        /// Name on top, optional grey explanation under it — the pattern every settings row
        /// uses. A bare label like "Harvest yield" says nothing about what the number does; the
        /// second line is where a player finds out without opening documentation.
        /// </summary>
        public static void LabelWithHint(Transform row, CoreBaseSkin skin, string label, string hint,
            float xMin, float xMax)
        {
            bool hasHint = !string.IsNullOrEmpty(hint);

            var lbl = MakeText(row, "Lbl", label,
                new Vector2(xMin, hasHint ? 0.44f : 0f), new Vector2(xMax, 1f),
                27, FontStyle.Bold, skin.chrome.label, skin.bodyFont);
            lbl.alignment = hasHint ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft;
            lbl.horizontalOverflow = HorizontalWrapMode.Wrap;   // long labels wrap, never clip
            lbl.verticalOverflow = VerticalWrapMode.Overflow;
            if (!hasHint) return;

            var sub = MakeText(row, "Hint", hint,
                new Vector2(xMin, 0f), new Vector2(xMax, 0.46f),
                20, FontStyle.Normal, skin.accentColors.textSecondary, skin.bodyFont);
            sub.alignment = TextAnchor.UpperLeft;
            sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            sub.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>
        /// Section heading: accent title with a hairline under it. Groups a run of rows so a
        /// long page reads as sections rather than one undifferentiated list.
        /// Returns the next y offset.
        /// </summary>
        public static float SectionHeader(RectTransform content, CoreBaseSkin skin, float y, string title)
        {
            const float h = 46f, gap = 8f;

            var rt = MakeRect(content, "Section", new Vector2(0f, 1f), new Vector2(1f, 1f));
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, h);
            rt.anchoredPosition = new Vector2(0f, -y);

            var t = MakeText(rt, "Lbl", title, new Vector2(0f, 0f), new Vector2(1f, 1f),
                27, FontStyle.Bold, skin.accentColors.accent, skin.titleFont != null ? skin.titleFont : skin.bodyFont);
            t.alignment = TextAnchor.LowerLeft;

            var line = MakeImage(rt, "Rule", new Vector2(0f, 0f), new Vector2(1f, 0f),
                skin.surfaceCard.borderColor);
            line.rectTransform.pivot = new Vector2(0.5f, 0f);
            line.rectTransform.sizeDelta = new Vector2(0f, 1f);

            return y + h + gap;
        }

        /// <summary>
        /// A "label + hint + slider + live value" row bound to a float get/set pair.
        /// The number matters: a bare handle tells the player they changed something, not what
        /// to. Returns the next y offset.
        /// </summary>
        public static float SliderRow(RectTransform content, CoreBaseSkin skin, float y,
            string label, string hint, float min, float max,
            System.Func<float> get, System.Action<float> set,
            string format = "0.0", string suffix = "")
        {
            bool hasHint = !string.IsNullOrEmpty(hint);
            float rowH = hasHint ? 84f : 68f;
            const float gap = 8f;

            var row = Row(content, skin, y, rowH);
            LabelWithHint(row.transform, skin, label, hint, 0.04f, 0.52f);

            var value = MakeText(row.transform, "Val", "",
                new Vector2(0.87f, 0f), new Vector2(0.97f, 1f),
                26, FontStyle.Bold, skin.accentColors.accentBright, skin.bodyFont);
            value.alignment = TextAnchor.MiddleRight;

            var slider = MakeSlider(row.transform, new Vector2(0.55f, 0.30f),
                new Vector2(0.86f, 0.70f), skin);
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = Mathf.Clamp(get(), min, max);
            value.text = slider.value.ToString(format) + suffix;

            slider.onValueChanged.AddListener(v =>
            {
                set(v);
                value.text = v.ToString(format) + suffix;
            });

            return y + rowH + gap;
        }

        /// <summary>
        /// Builds one "label + ON/OFF toggle button" row bound to a bool get/set pair.
        /// Returns the next y offset so callers can stack rows.
        /// </summary>
        public static float ToggleRow(RectTransform content, CoreBaseSkin skin, float y,
            string label, System.Func<bool> get, System.Action<bool> set, string onText, string offText,
            string hint = null)
        {
            bool hasHint = !string.IsNullOrEmpty(hint);
            float rowH = hasHint ? 84f : 68f;
            const float gap = 8f;

            var row = Row(content, skin, y, rowH);

            LabelWithHint(row.transform, skin, label, hint, 0.04f, 0.70f);

            var img = MakeImage(row.transform, "Toggle", new Vector2(0.74f, 0.18f), new Vector2(0.96f, 0.82f), skin.tabColors.normal);
            var btn = img.gameObject.AddComponent<Button>();
            var state = MakeText(img.transform, "State", "", Vector2.zero, Vector2.one,
                24, FontStyle.Bold, skin.chrome.label, skin.bodyFont);
            state.alignment = TextAnchor.MiddleCenter;

            void Refresh()
            {
                bool on = get();
                img.color = on ? skin.tabColors.active : skin.tabColors.normal;
                state.text = on ? onText : offText;
            }

            if (skin.controlButton != null && skin.controlButton.HasSprites)
                skin.controlButton.ApplyToButton(btn, img);
            else
                btn.targetGraphic = img;
            btn.onClick.AddListener(() => { set(!get()); Refresh(); });
            Refresh();

            return y + rowH + gap;
        }
    }
}