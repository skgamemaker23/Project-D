using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// A simple right-click popup menu: a list of (label, action) entries shown
    /// near the cursor, with a click-anywhere-else-to-close overlay. Used by any
    /// window that needs a context menu (InventoryUI's slot right-click,
    /// CraftWindow's recipe right-click, ...) so the menu UI/positioning logic
    /// lives in one place instead of being duplicated per window.
    /// </summary>
    public class ContextMenu
    {
        GameObject _root;
        GameObject _overlay;
        GameObject _menu;

        Color _menuBgColor, _entryBgColor, _entryHighlightColor, _labelColor;
        int _labelFontSize;
        Font _font;

        public bool IsOpen => _menu != null || _root != null;

        public void Configure(Color menuBgColor, Color entryBgColor, Color entryHighlightColor,
            Color labelColor, int labelFontSize, Font font)
        {
            _menuBgColor = menuBgColor;
            _entryBgColor = entryBgColor;
            _entryHighlightColor = entryHighlightColor;
            _labelColor = labelColor;
            _labelFontSize = labelFontSize;
            _font = font;
        }

        /// <summary>
        /// Opens the menu near the current mouse position (clamped to stay on
        /// screen), under [canvas]. Closes any previously open instance first.
        /// </summary>
        public void Open(Transform canvas, List<(string lbl, System.Action act)> entries)
        {
            Close();
            if (entries == null || entries.Count == 0) return;

            // ── Its own INDEPENDENT canvas: reference 1920×1080 → the menu's
            // size is the same from any window (the parent's scale isn't inherited).
            // The canvas parameter is no longer used as a parent (kept for compatibility).
            _root = new GameObject("CtxRoot");
            var rootCanvas = _root.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 32000;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            _root.AddComponent<GraphicRaycaster>();
            var canvasRT = _root.GetComponent<RectTransform>();

            _overlay = new GameObject("CtxOverlay");
            _overlay.transform.SetParent(_root.transform, false);
            var oRT = _overlay.AddComponent<RectTransform>();
            oRT.anchorMin = Vector2.zero; oRT.anchorMax = Vector2.one;
            oRT.offsetMin = oRT.offsetMax = Vector2.zero;
            var oImg = _overlay.AddComponent<Image>();
            oImg.color = Color.clear;
            oImg.raycastTarget = true;
            var oBtn = _overlay.AddComponent<Button>();
            oBtn.transition = Selectable.Transition.None;
            oBtn.onClick.AddListener(Close);

            _menu = new GameObject("CtxMenu");
            _menu.transform.SetParent(_root.transform, false);

            const float btnW = 250f, btnH = 42f, gap = 3f, pad = 5f;
            float totalH = entries.Count * (btnH + gap) + pad * 2f;

            Canvas.ForceUpdateCanvases();   // fresh canvas: rect is still zero until this update
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRT, DemoInput.GetMousePosition(), null, out Vector2 cPos);

            float hw = canvasRT.rect.width * 0.5f;
            float hh = canvasRT.rect.height * 0.5f;
            float mW = btnW + pad * 2f;
            cPos.x = Mathf.Clamp(cPos.x, -hw, hw - mW);
            cPos.y = Mathf.Clamp(cPos.y, -hh + totalH, hh);

            var mRT = _menu.AddComponent<RectTransform>();
            mRT.anchorMin = mRT.anchorMax = new Vector2(0.5f, 0.5f);
            mRT.pivot = new Vector2(0f, 1f);
            mRT.sizeDelta = new Vector2(mW, totalH);
            mRT.anchoredPosition = cPos;

            // Opaque background + thin frame (otherwise the menu shows the world/window through it).
            Color bgBase = _menuBgColor; bgBase.a = 1f;
            Color bgTop = Color.Lerp(bgBase, Color.white, 0.06f); bgTop.a = 1f;
            Color bdCol = Color.Lerp(bgBase, Color.white, 0.22f); bdCol.a = 1f;
            UIBuilderHelpers.MakeCardBg(_menu, bgTop, bgBase, bdCol, 1.5f, true);

            for (int i = 0; i < entries.Count; i++)
            {
                var (lbl, act) = entries[i];
                var bGO = new GameObject($"CtxBtn_{i}");
                bGO.transform.SetParent(_menu.transform, false);
                var bRT = bGO.AddComponent<RectTransform>();
                bRT.anchorMin = bRT.anchorMax = new Vector2(0f, 1f);
                bRT.pivot = new Vector2(0f, 1f);
                bRT.sizeDelta = new Vector2(btnW, btnH);
                bRT.anchoredPosition = new Vector2(pad, -(pad + i * (btnH + gap)));
                var bImg = bGO.AddComponent<Image>();
                Color entryC = _entryBgColor; entryC.a = 1f;
                bImg.color = entryC;
                bImg.raycastTarget = true;
                var txt = UIBuilderHelpers.MakeText(bGO.transform, "L", lbl,
                    new Vector2(0.04f, 0f), Vector2.one,
                    _labelFontSize + 2, FontStyle.Normal, _labelColor, _font);
                txt.alignment = TextAnchor.MiddleLeft;
                txt.raycastTarget = false;
                var btn = bGO.AddComponent<Button>();
                btn.targetGraphic = bImg;
                var cb = btn.colors;
                cb.highlightedColor = _entryHighlightColor;
                btn.colors = cb;
                var captured = act;
                btn.onClick.AddListener(() => captured());
            }
        }

        public void Close()
        {
            if (_overlay != null) { UIBuilderHelpers.SafeDestroy(_overlay); _overlay = null; }
            if (_menu != null) { UIBuilderHelpers.SafeDestroy(_menu); _menu = null; }
            if (_root != null) { UIBuilderHelpers.SafeDestroy(_root); _root = null; }
        }
    }
}