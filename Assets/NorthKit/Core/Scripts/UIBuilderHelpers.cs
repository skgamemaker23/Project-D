using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// Shared, stateless UI-construction helpers used by every inventory-related
    /// window (InventoryUI, CraftWindow, StorageWindow, ...). Pulled out of
    /// InventoryUI so all windows build their UI the same way and pick up skin
    /// changes consistently, without each window re-implementing the same
    /// panel/text/grid-cell code.
    ///
    /// These are intentionally plain static functions, not a base class to
    /// inherit from — each window stays a fully independent MonoBehaviour, free
    /// to be customized or replaced without affecting the others. A buyer who
    /// only wants to change CraftWindow can do so without touching anything
    /// InventoryWindow-related, and vice versa.
    /// </summary>
    public static class UIBuilderHelpers
    {
        // ── Escape priority ─────────────────────────────────────────────────
        // A window that closes on Escape "claims" Escape for the current frame, so
        // the settings window (or another one) doesn't react to the same press. The
        // Update order between windows isn't guaranteed, so settings check both this
        // flag and UIInputGate.Block (the window is still open and will close later).
        static int _escapeClaimFrame = -1;

        /// <summary>Marks Escape as consumed this frame (a window closed).</summary>
        public static void ClaimEscape() => _escapeClaimFrame = Time.frameCount;

        /// <summary>True if Escape has already been consumed this frame.</summary>
        public static bool EscapeClaimedThisFrame => _escapeClaimFrame == Time.frameCount;

        // ── Open game window counter ────────────────────────────────────
        // UIInputGate.Block doesn't work as an "a window is open" signal: the
        // inventory's IsOpen is tied to Block, but storage never sets Block at all.
        // Windows call NotifyWindowOpened/Closed; settings don't open while the
        // counter > 0 (Escape closes windows first).
        static int _openWindows;
        public static int OpenWindowCount => _openWindows;
        public static void NotifyWindowOpened() => _openWindows++;
        public static void NotifyWindowClosed() { if (_openWindows > 0) _openWindows--; }

        // ── Escape router (deterministic Esc handling) ─────────────────
        // The only listener for Esc is the settings window. Every window registers
        // a "close yourself/your popup" handler (LIFO) on open, and removes it on
        // close. Settings call TryHandleEscape() first on Esc: the top handler
        // closes its own window → Esc consumed; if the stack is empty — settings
        // open themselves. Update order no longer matters.
        // If there's no settings window in the scene (EscapeRouterActive ==
        // false), windows handle Esc themselves, as before.
        static readonly System.Collections.Generic.List<System.Func<bool>> _escapeHandlers = new();

        /// <summary>Whether an Esc router (the settings window) is in the scene. Set by settings.</summary>
        public static bool EscapeRouterActive { get; set; }

        public static void PushEscapeHandler(System.Func<bool> handler)
        {
            if (handler != null && !_escapeHandlers.Contains(handler)) _escapeHandlers.Add(handler);
        }

        public static void RemoveEscapeHandler(System.Func<bool> handler)
        {
            _escapeHandlers.Remove(handler);
        }

        /// <summary>Closes the top window/popup. True — Esc consumed.</summary>
        public static bool TryHandleEscape()
        {
            for (int i = _escapeHandlers.Count - 1; i >= 0; i--)
            {
                var h = _escapeHandlers[i];
                if (h == null) { _escapeHandlers.RemoveAt(i); continue; }
                if (h()) return true;
            }
            return false;
        }


        /// <summary>Destroys [obj] immediately in Edit Mode (so Inspector-driven
        /// rebuilds work outside Play Mode), or normally during Play Mode.</summary>
        public static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                Object.DestroyImmediate(obj);
            else
#endif
            Object.Destroy(obj);
        }

        /// <summary>Creates a plain colored panel with an Image, anchored within [parent].</summary>
        public static GameObject MakePanel(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Color color, bool raycast = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return go;
        }

        /// <summary>Creates a Text element filling the given anchor rect, centered.</summary>
        public static Text MakeText(Transform parent, string name, string content,
            Vector2 anchorMin, Vector2 anchorMax,
            int fontSize, FontStyle style, Color color, Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var txt = go.AddComponent<Text>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = TextAnchor.MiddleCenter;
            // A null font renders NOTHING — fall back to the built-in one so text
            // never silently disappears when a skin has no font assigned.
            txt.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return txt;
        }

        /// <summary>
        /// Creates a Text element positioned by absolute offset from the top-left
        /// of [parent] — used for section headers inside a scrolling content
        /// area, where rows stack vertically by pixel offset rather than anchors.
        /// </summary>
        public static Text MakeAbsText(Transform parent, string name, string content,
            float xPad, float yFromTop, int fontSize, FontStyle style, Color color, Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(xPad, -(yFromTop + fontSize + 6f));
            rt.offsetMax = new Vector2(-xPad, -yFromTop);
            var txt = go.AddComponent<Text>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return txt;
        }

        /// <summary>
        /// Puts a Variant A gradient "card" on the GameObject (vertical gradient
        /// top→bottom + border) instead of a flat Image — for card-cells like in
        /// the station window. A flat Image, if present, is removed (one Graphic per GO).
        /// Returns the GradientImage (BorderColor can be changed on hover).
        /// </summary>
        public static GradientImage MakeCardBg(GameObject go, Color top, Color bottom,
            Color border, float borderWidth = 1.5f, bool raycast = true)
        {
            var flat = go.GetComponent<Image>();
            if (flat != null) Object.DestroyImmediate(flat);
            if (go.GetComponent<CanvasRenderer>() == null) go.AddComponent<CanvasRenderer>();
            var g = go.GetComponent<GradientImage>();
            if (g == null) g = go.AddComponent<GradientImage>();
            g.Configure(top, bottom, GradientImage.Direction.Vertical, border, borderWidth);
            g.raycastTarget = raycast;
            return g;
        }

        /// <summary>
        /// Turns a button into a Variant A gradient one: puts a GradientImage
        /// (gb.normal*) on its GameObject, colours the label and enables ColorTint
        /// transitions (a slight dimming at rest → brighter on hover → darker on
        /// press). Works in Core (without PointerStateRelay). Removes a flat Image, if present.
        /// </summary>
        public static GradientImage ApplyGradientButton(GameObject go,
            CoreBaseSkin.GradientButtonStyle gb, Button btn, Text label,
            Color topOverride, Color bottomOverride, Color borderOverride, bool useOverride = false)
        {
            Color top = useOverride ? topOverride : gb.normalTop;
            Color bot = useOverride ? bottomOverride : gb.normalBottom;
            Color bd = useOverride ? borderOverride : gb.borderColor;
            var g = MakeCardBg(go, top, bot, bd, gb.borderWidth, true);
            if (label != null) label.color = gb.textNormal;
            if (btn != null)
            {
                btn.transition = Selectable.Transition.ColorTint;
                btn.targetGraphic = g;
                var cb = btn.colors;
                cb.normalColor = new Color(0.90f, 0.90f, 0.90f, 1f);
                cb.highlightedColor = Color.white;
                cb.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
                cb.selectedColor = new Color(0.90f, 0.90f, 0.90f, 1f);
                cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 1f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0.08f;
                btn.colors = cb;
            }
            return g;
        }

        /// <summary>
        /// Builds the wear/durability bar for a tool slot cell — a thin bg+fill bar anchored
        /// to the bottom of [cell]. No-op if the item has no durability. Shared by InventoryUI
        /// and StorageWindow so a chest slot renders tool wear identically to the inventory
        /// window and the hotbar. Convention: currentDurability &lt; 0 means "not yet
        /// initialized" → treated as full (matches InventorySlot/EquipSlot/HotbarHUD).
        /// </summary>
        public static void AddDurabilityBar(GameObject cell, ItemData item, float currentDurability)
        {
            if (cell == null || item == null || !item.HasDurability) return;

            float cur = currentDurability < 0f ? item.maxDurability : currentDurability;
            float frac = item.maxDurability > 0f ? Mathf.Clamp01(cur / item.maxDurability) : 1f;

            var barBg = new GameObject("DurBar");
            barBg.transform.SetParent(cell.transform, false);
            var bgRT = barBg.AddComponent<RectTransform>();
            bgRT.anchorMin = new Vector2(0.08f, 0.05f);
            bgRT.anchorMax = new Vector2(0.92f, 0.12f);
            bgRT.offsetMin = bgRT.offsetMax = Vector2.zero;
            var barBgImg = barBg.AddComponent<Image>();
            barBgImg.color = new Color(0f, 0f, 0f, 0.55f);
            barBgImg.raycastTarget = false;

            var fillGO = new GameObject("Fill");
            fillGO.transform.SetParent(barBg.transform, false);
            var fRT = fillGO.AddComponent<RectTransform>();
            fRT.anchorMin = new Vector2(0f, 0f);
            fRT.anchorMax = new Vector2(frac, 1f);
            fRT.offsetMin = fRT.offsetMax = Vector2.zero;
            var fillImg = fillGO.AddComponent<Image>();
            fillImg.color = Color.Lerp(new Color(0.85f, 0.2f, 0.15f), new Color(0.3f, 0.8f, 0.3f), frac);
            fillImg.raycastTarget = false;
        }

        /// <summary>Applies a skin ImageStyle if it has a sprite assigned, else falls back to a flat color.</summary>
        public static void ApplyImageStyle(Image img, CoreBaseSkin.ImageStyle style, Color fallback)
        {
            if (style != null && style.HasSprite) style.Apply(img);
            else img.color = fallback;
        }

        /// <summary>
        /// Applies a Variant A "surface" (Flat/Sprite/Gradient + border) to a
        /// window's root panel. For Sprite — reuses the existing Image; for
        /// Gradient/Flat — replaces the flat Image with a GradientImage (UGUI GOs
        /// have one Graphic). Returns the resulting Graphic. One shared path for
        /// every window, so a consistent look is set in one line and without 7 skin scripts.
        /// </summary>
        public static MaskableGraphic ApplyWindowSurface(GameObject panel,
            CoreBaseSkin.SurfaceStyle surf, bool raycast = true)
        {
            if (panel == null || surf == null) return null;

            if (surf.mode == CoreBaseSkin.SurfaceStyle.Mode.Sprite && surf.sprite != null)
            {
                var img = panel.GetComponent<Image>();
                if (img == null) img = panel.AddComponent<Image>();
                img.sprite = surf.sprite;
                img.type = surf.imageType;
                img.color = surf.spriteTint;
                img.raycastTarget = raycast;
                return img;
            }

            // Gradient / Flat needs a GradientImage — remove the flat Image right
            // away (can't have two Graphics on one GameObject).
            var flat = panel.GetComponent<Image>();
            if (flat != null) Object.DestroyImmediate(flat);

            if (panel.GetComponent<CanvasRenderer>() == null) panel.AddComponent<CanvasRenderer>();
            var g = panel.GetComponent<GradientImage>();
            if (g == null) g = panel.AddComponent<GradientImage>();
            surf.ApplyTo(g);
            g.raycastTarget = raycast;
            return g;
        }

        /// <summary>
        /// Applies tab visuals (background sprite/color + text color) for one of
        /// three states: active, disabled, or normal — using skin sprites when
        /// available, otherwise the given flat fallback colors.
        /// </summary>
        public static void SetTabVisual(Image img, Text txt, bool active, bool disabled,
            CoreBaseSkin.ButtonStyle btnStyle, CoreBaseSkin.ImageStyle activeStyle,
            CoreBaseSkin.ImageStyle disabledStyle,
            Color tabNormal, Color tabActive, Color tabDisabled,
            Color tabTextNormal, Color tabTextActive, Color tabTextDisabled)
        {
            if (btnStyle != null && btnStyle.HasSprites)
            {
                if (disabled && disabledStyle?.HasSprite == true) disabledStyle.Apply(img);
                else if (active && activeStyle?.HasSprite == true) activeStyle.Apply(img);
                else { img.sprite = btnStyle.normal; img.color = btnStyle.tint; }
            }
            else
            {
                img.color = disabled ? tabDisabled : active ? tabActive : tabNormal;
            }
            txt.color = disabled ? tabTextDisabled
                      : active ? tabTextActive
                      : tabTextNormal;
        }

        /// <summary>
        /// Computes a grid cell's width so [cols] columns (with cellSpacing.x gaps)
        /// fill the panel's width. Falls back to a fraction of screen width if
        /// [panel] is null (e.g. called before the panel RectTransform exists).
        /// </summary>
        public static float GridCellWidth(RectTransform panel, int cols, Vector2 cellSpacing)
        {
            float panelW = panel != null ? panel.rect.width : Screen.width * 0.90f;
            float gridW = panelW * 0.98f;
            return Mathf.Max(20f,
                (gridW - 10f - cellSpacing.x * (Mathf.Max(1, cols) - 1))
                / Mathf.Max(1, cols));
        }

        /// <summary>
        /// Builds a standard ScrollRect (vertical only, clamped, masked viewport)
        /// anchored within [parent], and returns its Content RectTransform —
        /// the place to parent grid cells / list items into.
        /// </summary>
        public static RectTransform MakeScrollGrid(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax)
        {
            var scrollGO = new GameObject(name + "_Scroll");
            scrollGO.transform.SetParent(parent, false);
            var scrollRT = scrollGO.AddComponent<RectTransform>();
            scrollRT.anchorMin = anchorMin;
            scrollRT.anchorMax = anchorMax;
            scrollRT.offsetMin = scrollRT.offsetMax = Vector2.zero;

            var scroll = scrollGO.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 40f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var viewGO = new GameObject("Viewport");
            viewGO.transform.SetParent(scrollGO.transform, false);
            var viewRT = viewGO.AddComponent<RectTransform>();
            viewRT.anchorMin = Vector2.zero;
            viewRT.anchorMax = Vector2.one;
            viewRT.offsetMin = viewRT.offsetMax = Vector2.zero;
            var viewImg = viewGO.AddComponent<Image>();
            viewImg.color = new Color(0f, 0f, 0f, 0.002f);
            viewImg.raycastTarget = false;   // Mask needs the Graphic, not raycast; let clicks reach the cells
            viewGO.AddComponent<Mask>().showMaskGraphic = false;
            scroll.viewport = viewRT;

            var contentGO = new GameObject("Content");
            contentGO.transform.SetParent(viewGO.transform, false);
            var contentRT = contentGO.AddComponent<RectTransform>();
            contentRT.anchorMin = new Vector2(0f, 1f);
            contentRT.anchorMax = new Vector2(1f, 1f);
            contentRT.pivot = new Vector2(0.5f, 1f);
            contentRT.offsetMin = contentRT.offsetMax = Vector2.zero;
            scroll.content = contentRT;
            return contentRT;
        }

        /// <summary>
        /// Finds the ScrollRect that owns [content] (Content -> Viewport ->
        /// ScrollRoot, as built by MakeScrollGrid). Used to temporarily disable
        /// scrolling while the player is dragging an item, so ScrollRect doesn't
        /// intercept the drag gesture as a scroll instead of an item move.
        /// </summary>
        public static ScrollRect FindOwningScrollRect(RectTransform content)
        {
            if (content == null) return null;
            var root = content.parent?.parent;
            return root != null ? root.GetComponent<ScrollRect>() : null;
        }
        /// <summary>
        /// Sets a grid Content's height to fit [count] cells laid out in [cols]
        /// columns of height [cellHeight], with [cellSpacingY] gaps between rows.
        /// No-op if [grid] is null or [count] is 0 (avoids collapsing a grid that
        /// legitimately has zero rows shown for an unrelated reason).
        /// </summary>
        public static void SetGridHeight(RectTransform grid, int count, int cols, float cellHeight, float cellSpacingY)
        {
            if (grid == null || count == 0) return;
            int rows = Mathf.CeilToInt((float)count / Mathf.Max(1, cols));
            float h = 10f + rows * cellHeight + Mathf.Max(0, rows - 1) * cellSpacingY;
            grid.sizeDelta = new Vector2(0f, h);
        }

        // ── Shared window chrome ──────────────────────────────────────────────

        /// <summary>Canonical title size for every window's header (Variant A).</summary>
        public const int WindowTitleSize = 24;

        /// <summary>
        /// Builds ONE consistent window header so every window matches: a surfaceCard
        /// bar pinned to the top of [parent] (full width, [heightPx] tall), the title
        /// left-aligned in the accent colour, and a ✕ close button (gradient card +
        /// accent border) wired to [onClose]. Coordinate-agnostic — works in any
        /// parent that has a real-sized RectTransform. Returns the header bar GO;
        /// place content starting [heightPx] below the parent's top.
        /// </summary>
        public static GameObject BuildWindowHeader(Transform parent, float heightPx,
            string title, CoreBaseSkin.SurfaceStyle card, CoreBaseSkin.AccentColors accent,
            Font titleFont, System.Action onClose, int titleSize = WindowTitleSize)
        {
            var bar = new GameObject("Header");
            bar.transform.SetParent(parent, false);
            var brt = bar.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 1f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.sizeDelta = new Vector2(0f, heightPx);
            brt.anchoredPosition = Vector2.zero;
            MakeCardBg(bar, card.gradientTop, card.gradientBottom, card.borderColor, 1.5f, true);

            var titleTxt = MakeText(bar.transform, "Title", title, Vector2.zero, Vector2.one,
                titleSize, FontStyle.Bold, accent.accentBright, titleFont);
            titleTxt.alignment = TextAnchor.MiddleLeft;
            titleTxt.rectTransform.offsetMin = new Vector2(18f, 0f);
            titleTxt.rectTransform.offsetMax = new Vector2(-(heightPx + 6f), 0f);   // room for ✕
            titleTxt.raycastTarget = false;

            if (onClose != null)
            {
                float s = Mathf.Max(16f, heightPx - 14f);
                var close = new GameObject("Close");
                close.transform.SetParent(bar.transform, false);
                var crt = close.AddComponent<RectTransform>();
                crt.anchorMin = crt.anchorMax = new Vector2(1f, 0.5f);
                crt.pivot = new Vector2(1f, 0.5f);
                crt.sizeDelta = new Vector2(s, s);
                crt.anchoredPosition = new Vector2(-7f, 0f);
                var cg = MakeCardBg(close, card.gradientTop, card.gradientBottom, accent.accent, 1.5f, true);
                var x = MakeText(close.transform, "X", "✕", Vector2.zero, Vector2.one,
                    Mathf.Max(12, titleSize - 6), FontStyle.Bold, accent.textPrimary, titleFont);
                x.raycastTarget = false;
                var btn = close.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.targetGraphic = cg;
                btn.onClick.AddListener(() => onClose());
            }
            return bar;
        }

        /// <summary>
        /// A self-contained dropdown (no Unity Dropdown template prefab needed):
        /// a card-styled button showing the current option, which opens a popup list
        /// of options below it. Calls [onSelect] with the chosen index and closes.
        /// Styled from the Core palette so it matches every other window.
        /// </summary>
        public static GameObject MakeDropdown(Transform parent, string name,
            string[] options, int currentIndex,
            CoreBaseSkin.SurfaceStyle card, CoreBaseSkin.AccentColors accent, Font font,
            System.Action<int> onSelect, int fontSize = 18, float rowHeight = 40f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var rrt = root.AddComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.sizeDelta = new Vector2(0f, rowHeight);

            // Closed state: current value + ▼
            string current = (options != null && currentIndex >= 0 && currentIndex < options.Length)
                ? options[currentIndex] : "—";
            var head = MakeCardBg(root, card.gradientTop, card.gradientBottom, card.borderColor, 1.5f, true);
            var headTxt = MakeText(root.transform, "Value", current, Vector2.zero, Vector2.one,
                fontSize, FontStyle.Bold, accent.accentBright, font);
            headTxt.alignment = TextAnchor.MiddleLeft;
            headTxt.rectTransform.offsetMin = new Vector2(12f, 0f);
            headTxt.raycastTarget = false;
            var arrow = MakeText(root.transform, "Arrow", "▼", Vector2.zero, Vector2.one,
                Mathf.Max(10, fontSize - 4), FontStyle.Normal, accent.textSecondary, font);
            arrow.alignment = TextAnchor.MiddleRight;
            arrow.rectTransform.offsetMax = new Vector2(-12f, 0f);
            arrow.raycastTarget = false;

            // Popup list (built once, toggled).
            var list = new GameObject("Options");
            list.transform.SetParent(root.transform, false);
            var lrt = list.AddComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(1f, 0f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -2f);
            int n = options != null ? options.Length : 0;
            lrt.sizeDelta = new Vector2(0f, n * rowHeight + 4f);
            MakeCardBg(list, card.gradientBottom, card.gradientBottom, accent.accent, 1.5f, true);
            list.SetActive(false);

            for (int i = 0; i < n; i++)
            {
                var opt = new GameObject("Opt" + i);
                opt.transform.SetParent(list.transform, false);
                var ort = opt.AddComponent<RectTransform>();
                ort.anchorMin = new Vector2(0f, 1f);
                ort.anchorMax = new Vector2(1f, 1f);
                ort.pivot = new Vector2(0.5f, 1f);
                ort.sizeDelta = new Vector2(-4f, rowHeight);
                ort.anchoredPosition = new Vector2(0f, -(2f + i * rowHeight));

                bool sel = i == currentIndex;
                var og = MakeCardBg(opt, sel ? card.gradientTop : card.gradientBottom,
                    card.gradientBottom, sel ? accent.accent : card.borderColor, 1f, true);
                var ot = MakeText(opt.transform, "Lbl", options[i], Vector2.zero, Vector2.one,
                    fontSize, sel ? FontStyle.Bold : FontStyle.Normal,
                    sel ? accent.accentBright : accent.textPrimary, font);
                ot.alignment = TextAnchor.MiddleLeft;
                ot.rectTransform.offsetMin = new Vector2(12f, 0f);
                ot.raycastTarget = false;

                var ob = opt.AddComponent<Button>();
                ob.transition = Selectable.Transition.None;
                ob.targetGraphic = og;
                int idx = i;
                ob.onClick.AddListener(() => { list.SetActive(false); onSelect?.Invoke(idx); });
            }

            var headBtn = root.AddComponent<Button>();
            headBtn.transition = Selectable.Transition.None;
            headBtn.targetGraphic = head;
            headBtn.onClick.AddListener(() =>
            {
                list.SetActive(!list.activeSelf);
                if (list.activeSelf) list.transform.SetAsLastSibling();
                root.transform.SetAsLastSibling();   // draw above sibling rows
            });
            return root;
        }
    }
}