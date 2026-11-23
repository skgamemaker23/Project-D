using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BuilderSystem
{
    /// <summary>
    /// Neutral Core settings window. A centered modal with a dimmer behind it and a
    /// sub-tab bar. It ships with ONE built-in sub-tab — Localization (language picker)
    /// — and is extensible: layers register <see cref="ISettingsSection"/> implementers
    /// (debug toggles, survival options) which appear as extra sub-tabs WITHOUT editing
    /// this window.
    ///
    /// Opens/closes on InputConfig.openSettings. Layer-neutral: it does not reference
    /// any window; language switching goes through <see cref="LocalizationManager"/>.
    /// Add to a persistent Core object; assign a CoreBaseSkin + InputConfig.
    /// </summary>
    [DisallowMultipleComponent]
    public class SettingsWindow : MonoBehaviour
    {
        public CoreBaseSkin skin;

        [Header("Skins")]
        [Tooltip("Interface skins available to the player in the dropdown. The choice OVERRIDES " +
                 "whatever's assigned in the windows' inspectors, and is remembered between sessions.")]
        public CoreBaseSkin[] coreSkins = new CoreBaseSkin[0];

        [Header("Window (geometry — on the component, not in the skin)")]
        [Tooltip("Window size in pixels — like the rest of the package's windows. Screen fractions gave " +
                 "different sizes on different monitors, which made the column and buttons squeeze " +
                 "or sprawl inconsistently.")]
        public float windowWidth = 1280f;
        public float windowHeight = 880f;
        [Range(0.04f, 0.12f)] public float subTabHeightFraction = 0.07f;

        [Tooltip("Width of the side section column, in pixels. The column is fixed: the list of " +
                 "names shouldn't stretch along with the window.")]
        [Range(160f, 320f)] public float navWidth = 265f;

        /// <summary>Restore the skin the player picked last session, before any window builds.</summary>
        void Awake() => CoreBaseSkin.LoadSaved(coreSkins);
        public InputConfig input;
        [Tooltip("Optional localization for the window chrome (title / Apply / Language tab). " +
                 "Auto-uses LocalizationManager.Current when available; English defaults otherwise.")]
        public InventoryUILocalization localization;
        [Tooltip("If a UIWindowManager drives this window, keep this on so the window doesn't " +
                 "read the key itself (otherwise Escape conflicts with the manager).")]
        public bool externallyManaged = false;

        // ── Registry of layer-provided sections ──────────────────────────────────
        static readonly List<ISettingsSection> _sections = new List<ISettingsSection>();
        public static void Register(ISettingsSection s)
        {
            if (s != null && !_sections.Contains(s)) _sections.Add(s);
        }
        public static void Unregister(ISettingsSection s) => _sections.Remove(s);

        public bool IsOpen { get; private set; }

        /// <summary>Palette: Settings override → assigned asset → global Core.</summary>
        CoreBaseSkin Active => CoreBaseSkin.Resolve(skin);

        GameObject _root;
        RectTransform _content;
        int _activeTab;
        bool _prevCursorVisible;
        CursorLockMode _prevCursorLock;
        bool _gateWasBlocked;
        bool _modalWasOpen;

        // Built-in localization tab is index 0; registered sections follow (sorted).
        readonly List<ISettingsSection> _ordered = new List<ISettingsSection>();

        void Update()
        {
            // Close is handled here (responsive). The OPEN decision runs in LateUpdate, after
            // every window has processed Escape this frame — this avoids an Update-order race
            // that opened Settings while a window was still closing.
            if (!externallyManaged && input != null && input.GetKeyDown(input.openSettings) && IsOpen)
            {
                Close();
                UIBuilderHelpers.ClaimEscape();
            }

            if (IsOpen)
            {
                // Hold the modal state every frame: a per-frame camera controller may try
                // to re-capture the cursor (lock it) or resume look. Keep the gate up and
                // the cursor free so clicks land on the window and the camera stays put.
                UIInputGate.Block = true;
                UIModalGate.Open = true;
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
            }
        }

        // Open Settings only if NOTHING else consumed Escape this frame: no window escape
        // handler fired, no window claimed Escape, no modal gate, and no windows are open.
        void LateUpdate()
        {
            if (externallyManaged || input == null || IsOpen) return;
            if (!input.GetKeyDown(input.openSettings)) return;
            if (!UIBuilderHelpers.TryHandleEscape()
                && !UIBuilderHelpers.EscapeClaimedThisFrame
                && !UIInputGate.Block
                && UIBuilderHelpers.OpenWindowCount == 0)
                Open();
        }

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            _gateWasBlocked = UIInputGate.Block;
            UIInputGate.Block = true;          // stop camera/placement/pickup while open
            _modalWasOpen = UIModalGate.Open;
            UIModalGate.Open = true;           // stop windows that read raw mouse (inventory drag) under us
            _prevCursorVisible = Cursor.visible;
            _prevCursorLock = Cursor.lockState;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            EnsureEventSystem();
            Build();
        }

        /// <summary>
        /// UI clicks need an EventSystem with an input module. If the scene has none
        /// (e.g. the settings window is opened before any other UI created one), the
        /// window would render but ignore clicks. Create one, matching the project's
        /// input backend via reflection so there's no hard dependency on the Input
        /// System package and it works whether the project uses the old, new, or both.
        /// </summary>
        void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
#if UNITY_2023_1_OR_NEWER
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
#else
            if (Object.FindObjectOfType<EventSystem>() != null) return;
#endif
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var moduleType =
                System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem")
                ?? System.Type.GetType("UnityEngine.EventSystems.StandaloneInputModule, UnityEngine.UI");
            if (moduleType != null) go.AddComponent(moduleType);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            UIInputGate.Block = _gateWasBlocked;   // restore; don't stomp another window's gate
            UIModalGate.Open = _modalWasOpen;
            if (_root != null) Destroy(_root);
            _root = null;
            _content = null;
            Cursor.visible = _prevCursorVisible;
            Cursor.lockState = _prevCursorLock;
        }

        // ── Build ─────────────────────────────────────────────────────────────────

        void Build()
        {
            if (_root != null) Destroy(_root);

            var s = Active;
            if (LocalizationManager.Current != null) localization = LocalizationManager.Current;

            _ordered.Clear();
            _ordered.AddRange(_sections);
            _ordered.Sort((a, b) => a.SettingsOrder.CompareTo(b.SettingsOrder));

            // Root canvas — high sorting so the modal sits above the hotbar and windows.
            _root = new GameObject("SettingsWindow_Canvas");
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1100;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _root.AddComponent<GraphicRaycaster>();

            // Dimmer — full screen, blocks clicks to anything behind.
            var dim = MakePanel(_root.transform, "Dim", Vector2.zero, Vector2.one, s.dimColor);
            dim.raycastTarget = true;
            var dimBtn = dim.gameObject.AddComponent<Button>();   // click outside window = close
            dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(Close);

            // Window panel — centered, skin-driven background.
            var window = MakePanel(_root.transform, "Window",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.clear);
            var winRT = window.rectTransform;
            winRT.pivot = new Vector2(0.5f, 0.5f);
            winRT.sizeDelta = new Vector2(Mathf.Max(600f, windowWidth), Mathf.Max(400f, windowHeight));
            winRT.anchoredPosition = Vector2.zero;
            window.raycastTarget = true;   // swallow clicks so the dim-close doesn't fire through the window
            if (s.panel != null && s.panel.HasSprite)
            {
                ApplyPanelBg(window, s.panel, s.chrome.background);
            }
            else
            {
                // Variant A: gradient + frame as a child surface, the window's own Image
                // is left as a transparent raycast target (its .transform is needed below).
                window.color = new Color(0f, 0f, 0f, 0.001f);
                var winSurf = new GameObject("WindowSurface");
                winSurf.transform.SetParent(window.transform, false);
                var wsRT = winSurf.AddComponent<RectTransform>();
                wsRT.anchorMin = Vector2.zero; wsRT.anchorMax = Vector2.one;
                wsRT.offsetMin = wsRT.offsetMax = Vector2.zero;
                s.surfaceWindow.Attach(winSurf, false);
                winSurf.transform.SetAsFirstSibling();
            }

            float tabH = Mathf.Clamp(subTabHeightFraction, 0.04f, 0.12f);

            // Header bar (surfaceCard) behind the title — same chrome as the other windows,
            // built by hand ON PURPOSE.
            //
            // UIBuilderHelpers.BuildWindowHeader is the shared bar every other window uses, and
            // it lays out in PIXELS. This window is laid out in FRACTIONS of its own rect (see
            // tabH below and every anchor in this method), because its sub-tab strip and the
            // section content have to scale together with the window. Dropping a pixel-height
            // header in here would leave the strip beneath it anchored to the old fraction and
            // the two would separate at any other window size. The visual result is identical:
            // same card, same accent title, same framed close button.
            //
            // Do not "unify" this with the shared helper without converting the whole window
            // to pixel layout first.
            var headerBar = MakePanel(window.transform, "HeaderBar",
                new Vector2(0f, 1f - tabH), new Vector2(1f, 1f), s.surfaceCard.gradientBottom);
            UIBuilderHelpers.MakeCardBg(headerBar.gameObject, s.surfaceCard.gradientTop,
                s.surfaceCard.gradientBottom, s.surfaceCard.borderColor, 1.5f, false);

            // Title strip.
            var title = MakeText(window.transform, "Title", L(localization?.settingsTitle, "Settings"),
                new Vector2(0f, 1f - tabH), new Vector2(1f, 1f), UIBuilderHelpers.WindowTitleSize, FontStyle.Bold, s.accentColors.accentBright, s.titleFont);
            title.alignment = TextAnchor.MiddleLeft;
            title.rectTransform.offsetMin = new Vector2(18f, 0f);   // left padding, like the shared header
            title.raycastTarget = false;

            // Close [X] — top-right corner (accent-bordered card, like the shared header).
            var closeImg = MakePanel(window.transform, "Close",
                new Vector2(0.93f, 1f - tabH), new Vector2(0.99f, 0.995f), s.surfaceCard.gradientBottom);
            var closeBtn = closeImg.gameObject.AddComponent<Button>();
            var closeTxt = MakeText(closeImg.transform, "X", "\u2715",
                Vector2.zero, Vector2.one, 20, FontStyle.Bold, s.accentColors.textPrimary, s.bodyFont);
            closeTxt.alignment = TextAnchor.MiddleCenter;
            if (s.controlButton != null && s.controlButton.HasSprites) s.controlButton.ApplyToButton(closeBtn, closeImg);
            else UIBuilderHelpers.ApplyGradientButton(closeImg.gameObject, s.gradientButton, closeBtn, closeTxt,
                default, default, default, false);
            closeBtn.onClick.AddListener(Close);

            // Section list — a COLUMN on the left, not a strip along the top. A row of tabs
            // is bounded by the window's width, so every package that adds settings makes the
            // others narrower; a column simply gets longer, and its entries can be grouped.
            BuildSideNav(window.transform, s, tabH);

            // Apply button — bottom center (changes apply live; this confirms & closes).
            var applyImg = MakePanel(window.transform, "Apply",
                new Vector2(0.35f, 0.04f), new Vector2(0.65f, 0.04f + tabH), s.tabColors.active);
            var applyBtn = applyImg.gameObject.AddComponent<Button>();
            var applyTxt = MakeText(applyImg.transform, "Lbl", L(localization?.settingsApply, "Apply"),
                Vector2.zero, Vector2.one, 18, FontStyle.Bold, s.chrome.label, s.bodyFont);
            applyTxt.alignment = TextAnchor.MiddleCenter;
            if (s.controlButton != null && s.controlButton.HasSprites) s.controlButton.ApplyToButton(applyBtn, applyImg);
            else UIBuilderHelpers.ApplyGradientButton(applyImg.gameObject, s.gradientButton, applyBtn, applyTxt,
                default, default, default, false);
            applyBtn.onClick.AddListener(Close);

            // Content area: right of the nav column, between header and the Apply bar.
            var contentGO = new GameObject("Content");
            contentGO.transform.SetParent(window.transform, false);
            _content = contentGO.AddComponent<RectTransform>();
            _content.anchorMin = new Vector2(0f, 0.06f + tabH);
            _content.anchorMax = new Vector2(1f, 1f - tabH);
            _content.offsetMin = new Vector2(navWidth + 18f, 0f);
            _content.offsetMax = new Vector2(-18f, -14f);

            ShowTab(Mathf.Clamp(_activeTab, 0, _ordered.Count));   // 0..N (0 = localization)
        }

        /// <summary>Group a section belongs to, or the default one when it declares none.</summary>
        string GroupOf(int index)
        {
            if (index == 0) return L(localization?.settingsGroupInterface, "Interface");
            var section = _ordered[index - 1] as ISettingsGrouped;
            string g = section != null ? section.SettingsGroup : null;
            return string.IsNullOrEmpty(g) ? L(localization?.settingsGroupGame, "Game") : g;
        }

        void BuildSideNav(Transform parent, CoreBaseSkin s, float tabH)
        {
            int count = 1 + _ordered.Count;             // localization + registered

            // Group order is first-seen, so the built-in tabs anchor the top of the list and a
            // new package appends its group instead of pushing everything around.
            var groups = new List<string>();
            var members = new Dictionary<string, List<int>>();
            for (int i = 0; i < count; i++)
            {
                string g = GroupOf(i);
                if (!members.TryGetValue(g, out var list))
                {
                    members[g] = list = new List<int>();
                    groups.Add(g);
                }
                list.Add(i);
            }

            var navBg = MakePanel(parent, "Nav", new Vector2(0f, 0.06f + tabH), new Vector2(0f, 1f - tabH),
                s.surfaceCard.gradientBottom);

            // Hold the GameObject, not the Image: MakeCardBg REPLACES the Image with a
            // gradient one, so every later navBg.* would touch a destroyed component.
            var navGO = navBg.gameObject;
            var navRT = navGO.GetComponent<RectTransform>();
            navRT.pivot = new Vector2(0f, 0.5f);
            navRT.sizeDelta = new Vector2(navWidth, 0f);
            navRT.anchoredPosition = Vector2.zero;
            UIBuilderHelpers.MakeCardBg(navGO, s.surfaceCard.gradientTop,
                s.surfaceCard.gradientBottom, s.surfaceCard.borderColor, 1f, false);

            const float itemH = 40f, groupH = 26f, pad = 10f, gap = 2f;
            float y = pad;

            foreach (var group in groups)
            {
                var head = MakeText(navGO.transform, "Grp", group.ToUpperInvariant(),
                    new Vector2(0f, 1f), new Vector2(1f, 1f), 13, FontStyle.Bold,
                    s.accentColors.textSecondary, s.bodyFont);
                var hrt = head.rectTransform;
                hrt.pivot = new Vector2(0.5f, 1f);
                hrt.sizeDelta = new Vector2(-20f, groupH);
                hrt.anchoredPosition = new Vector2(0f, -y);
                head.alignment = TextAnchor.LowerLeft;
                y += groupH;

                foreach (int i in members[group])
                {
                    string label = i == 0
                        ? L(localization?.settingsTabInterface, "Interface")
                        : _ordered[i - 1].SettingsTabTitle;
                    bool active = i == _activeTab;

                    var img = MakePanel(navGO.transform, "NavItem", new Vector2(0f, 1f), new Vector2(1f, 1f),
                        Color.clear);
                    var irt = img.rectTransform;
                    irt.pivot = new Vector2(0.5f, 1f);
                    irt.sizeDelta = new Vector2(-16f, itemH);
                    irt.anchoredPosition = new Vector2(0f, -y);

                    var btn = img.gameObject.AddComponent<Button>();
                    var t = MakeText(img.transform, "Lbl", label, Vector2.zero, Vector2.one, 18,
                        FontStyle.Bold, s.chrome.label, s.bodyFont);
                    t.alignment = TextAnchor.MiddleLeft;
                    t.rectTransform.offsetMin = new Vector2(12f, 0f);

                    if (s.tabButton != null && s.tabButton.HasSprites) s.tabButton.ApplyToButton(btn, img);
                    else
                    {
                        var gb = s.gradientButton;
                        UIBuilderHelpers.ApplyGradientButton(img.gameObject, gb, btn, t,
                            active ? gb.hoverTop : s.surfaceCard.gradientTop,
                            active ? gb.hoverBottom : s.surfaceCard.gradientBottom,
                            active ? s.accentColors.accentBright : Color.clear, true);
                        t.color = active ? s.accentColors.accentBright : s.accentColors.textSecondary;
                    }

                    int idx = i;
                    btn.onClick.AddListener(() => { _activeTab = idx; Build(); });
                    y += itemH + gap;
                }
                y += 8f;
            }
        }

        void ShowTab(int index)
        {
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);

            var s = Active;
            if (index <= 0)
                BuildLocalizationSection(_content, s);
            else if (index - 1 < _ordered.Count)
                _ordered[index - 1].BuildSettings(_content, s);
        }

        // ── Built-in section: appearance (skin) + language ──────────────────────

        void BuildLocalizationSection(RectTransform content, CoreBaseSkin s)
        {
            float y = 0f;
            const float rowH = 56f, labelH = 34f, gap = 18f;

            // ── Skin picker ──────────────────────────────────────────────────
            if (coreSkins != null && coreSkins.Length > 0)
            {
                MakeSectionLabel(content, "SkinLbl",
                    L(localization?.settingsSkin, "Interface skin"), y, labelH, s);
                y += labelH + 4f;

                var names = new string[coreSkins.Length];
                int cur = -1;
                var active = CoreBaseSkin.Resolve(null);
                for (int i = 0; i < coreSkins.Length; i++)
                {
                    names[i] = coreSkins[i] != null ? coreSkins[i].name : "—";
                    if (coreSkins[i] == active) cur = i;
                }

                var dd = UIBuilderHelpers.MakeDropdown(content, "SkinDropdown", names, cur,
                    s.surfaceCard, s.accentColors, s.bodyFont,
                    idx =>
                    {
                        // Wins over whatever is wired up in the inspector, and is
                        // remembered across sessions.
                        CoreBaseSkin.Select(coreSkins[idx]);
                        Build();   // rebuild this window with the new palette
                    }, 26, 52f);
                dd.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -y);
                y += rowH + gap;
            }

            // ── Language picker ──────────────────────────────────────────────
            var mgr = LocalizationManager.Instance;
            if (mgr == null || mgr.LanguageCount == 0)
            {
                var none = MakeText(content, "None",
                    L(localization?.settingsNoLanguages, "No languages configured (LocalizationManager)."),
                    Vector2.zero, Vector2.one, 16, FontStyle.Normal, s.chrome.label, s.bodyFont);
                none.alignment = TextAnchor.MiddleCenter;
                return;
            }

            MakeSectionLabel(content, "LangLbl",
                L(localization?.settingsLanguageTab, "Language"), y, labelH, s);
            y += labelH + 4f;

            var langs = new string[mgr.LanguageCount];
            for (int i = 0; i < mgr.LanguageCount; i++) langs[i] = mgr.DisplayName(i);

            var ld = UIBuilderHelpers.MakeDropdown(content, "LangDropdown", langs, mgr.CurrentIndex,
                s.surfaceCard, s.accentColors, s.bodyFont,
                idx =>
                {
                    mgr.SetLanguage(idx);   // fires OnLanguageChanged → all subscribed UI re-reads
                    Build();                // rebuild so the chrome relocalizes too
                }, 26, 52f);
            ld.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -y);
        }

        /// <summary>Small caption above a dropdown.</summary>
        void MakeSectionLabel(RectTransform parent, string name, string text, float y, float h, CoreBaseSkin s)
        {
            var t = MakeText(parent, name, text, Vector2.zero, Vector2.one, 22, FontStyle.Bold,
                s.accentColors.accent, s.bodyFont);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, h);
            rt.anchoredPosition = new Vector2(0f, -y);
            t.alignment = TextAnchor.MiddleLeft;
            t.raycastTarget = false;
        }

        // ── Tiny raw-UI helpers (self-contained, no external deps) ────────────────

        static string L(string locValue, string fallback) =>
            string.IsNullOrEmpty(locValue) ? fallback : locValue;

        Image MakePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        void ApplyPanelBg(Image img, CoreBaseSkin.ImageStyle style, Color fallback)
        {
            if (style != null && style.HasSprite) style.Apply(img);
            else img.color = fallback;
        }

        Text MakeText(Transform parent, string name, string text, Vector2 aMin, Vector2 aMax,
            int size, FontStyle style, Color color, Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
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
    }
}