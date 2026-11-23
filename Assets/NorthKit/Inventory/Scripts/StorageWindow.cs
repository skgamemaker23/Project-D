using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// Storage (chest) window. Binds to a StorageChest and shows its contents in
    /// a grid whose height auto-fits the slot count (top-anchored, grows down).
    ///
    /// Item movement reuses InventoryUI's drag pipeline: each storage cell
    /// carries a SlotInfo pointing at the chest's grid, so InventoryUI's
    /// FindSlotUnderPointer (an EventSystem.RaycastAll across ALL canvases) finds
    /// these cells too — drag works inventory↔chest in both directions through
    /// the one engine. The window also refreshes on InventoryUI.OnSlotsMutated.
    /// Right-click offers "Move" (move the stack to the player inventory).
    /// </summary>
    public class StorageWindow : MonoBehaviour
    {
        [Header("References")]
        public CoreBaseSkin skin;
        public InventoryUILocalization localization;

        [Header("Grid")]
        public int columns = 4;
        public Vector2 cellSpacing = new Vector2(6f, 6f);
        public float cellRatio = 1.0f;

        [Header("Font sizes")]
        public int labelSize = 14;

        [Header("Input")]
        [Tooltip("Optional: key config (for Escape-close). Empty → Escape.")]
        public InputConfig inputConfig;

        [Header("Window Bounds")]
        [Tooltip("Left/right screen anchors (0-1). The vertical span (top AND bottom) " +
                 "follows the inventory window; content that doesn't fit scrolls.")]
        public Vector2 panelAnchorMin = new Vector2(0.66f, 0.60f);
        public Vector2 panelAnchorMax = new Vector2(0.97f, 0.95f);
        public float titleBarHeight = 40f;
        public float contentPadding = 30f;
        [Tooltip("Width of the visible scrollbar on the right, px.")]
        public float scrollbarWidth = 14f;
        [Range(0f, 1f)] public float bgAlpha = 0.93f;

        // ── Skin shortcuts ─────────────────────────────────────────────────────

        /// <summary>Palette: Settings override → the asset assigned here → global Core.</summary>
        public CoreBaseSkin ActiveSkin => CoreBaseSkin.Resolve(skin);

        // Grid columns / window anchors — skin-driven (fallback to the old fields).
        // Geometry — ONE source: this component (the skin no longer carries layout).
        int Cols => Mathf.Max(1, columns);
        Vector2 PanelAnchorMin => panelAnchorMin;
        Vector2 PanelAnchorMax => panelAnchorMax;

        // Variant A — follows the chosen skin (the flat storageColors block is the
        // same in every skin asset, so it never reflected the choice).
        Color bgColor => ActiveSkin.surfaceWindow.gradientBottom;
        Color titleColor => ActiveSkin.accentColors.accentBright;
        Color slotEmptyColor => ActiveSkin.slotStates.cellEmptyBottom;
        Color slotFilledColor => ActiveSkin.slotStates.cellFilledBottom;
        Color labelColor => ActiveSkin.accentColors.textPrimary;
        Color slotHover => ActiveSkin.slotStates.hoverBorder;
        Color contextMenuColor => ActiveSkin.inventoryColors.contextMenu;

        Font BodyFont => ActiveSkin.bodyFont != null ? ActiveSkin.bodyFont
                        : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        string L(string locValue, string fallback) =>
            string.IsNullOrEmpty(locValue) ? fallback : locValue;

        // ── State ─────────────────────────────────────────────────────────────

        public bool IsOpen { get; private set; }

        /// <summary>The currently-open storage window, or null. Lets InventoryUI
        /// offer a "move to storage" right-click action only while a chest is open.</summary>
        public static StorageWindow Active { get; private set; }

        GameObject _canvas;
        GameObject _panel;
        RectTransform _grid;
        List<GameObject> _cells = new();
        StorageChest _chest;          // bound chest (null when opened empty for testing)
        int _slotCount = 8;
        ContextMenu _ctxMenu = new();

        void Awake()
        {
            BuildCanvasAndPanel();
            if (_panel != null) _panel.SetActive(false);
        }

        void OnEnable()
        {
            InventoryUI.OnSlotsMutated += OnExternalSlotsChanged;
            CoreBaseSkin.OnSkinChanged += RebuildForSkin;
            if (LocalizationManager.Current != null) localization = LocalizationManager.Current;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        }
        void OnDisable()
        {
            CoreBaseSkin.OnSkinChanged -= RebuildForSkin;
            InventoryUI.OnSlotsMutated -= OnExternalSlotsChanged;
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        void HandleLanguageChanged()
        {
            if (LocalizationManager.Current != null) localization = LocalizationManager.Current;
            if (IsOpen) Rebuild();   // re-reads title + cells
        }

        /// <summary>Skin changed in Settings → rebuild the cached UI with the new palette.</summary>
        void RebuildForSkin()
        {
            bool wasOpen = IsOpen;
            var chest = _chest;

            // Destroying the canvas invalidates _panel/_grid/_cells too — rebuild them
            // right away, otherwise Open() would hit a destroyed _panel.
            if (_canvas != null) UIBuilderHelpers.SafeDestroy(_canvas);
            _canvas = null;
            _panel = null;
            _grid = null;
            _cells.Clear();

            BuildCanvasAndPanel();
            if (_panel != null) _panel.SetActive(wasOpen);
            if (wasOpen && chest != null) Rebuild();
        }

        void OnDestroy()
        {
            CoreBaseSkin.OnSkinChanged -= RebuildForSkin;
            if (_chest != null) _chest.OnStorageChanged -= Rebuild;
            if (_canvas != null) UIBuilderHelpers.SafeDestroy(_canvas);
        }

        void OnExternalSlotsChanged() { if (IsOpen) Rebuild(); }

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>Opens bound to [chest]'s contents.</summary>
        public void Open(StorageChest chest)
        {
            if (_chest != null) _chest.OnStorageChanged -= Rebuild;
            _chest = chest;
            if (_chest != null)
            {
                _chest.OnStorageChanged += Rebuild;
                _slotCount = Mathf.Max(1, _chest.slotCount);
            }
            if (!IsOpen) { UIBuilderHelpers.NotifyWindowOpened(); UIBuilderHelpers.PushEscapeHandler(HandleEscape); }
            IsOpen = true;
            Active = this;
            _panel.SetActive(true);
            Rebuild();
        }

        /// <summary>Testing/manual: open an empty window of [slotCount] (no chest bound).</summary>
        public void Open(int slotCount)
        {
            if (_chest != null) { _chest.OnStorageChanged -= Rebuild; _chest = null; }
            _slotCount = Mathf.Max(1, slotCount);
            if (!IsOpen) { UIBuilderHelpers.NotifyWindowOpened(); UIBuilderHelpers.PushEscapeHandler(HandleEscape); }
            IsOpen = true;
            Active = this;
            _panel.SetActive(true);
            Rebuild();
        }

        public void Close()
        {
            if (IsOpen) { UIBuilderHelpers.NotifyWindowClosed(); UIBuilderHelpers.RemoveEscapeHandler(HandleEscape); }
            IsOpen = false;
            if (Active == this) Active = null;
            _ctxMenu.Close();
            _splitDialog.Close();
            if (_chest != null) { _chest.OnStorageChanged -= Rebuild; _chest = null; }
            if (_panel != null) _panel.SetActive(false);
        }

        /// <summary>The window's top edge as a fraction of the screen: follows the inventory
        /// if it's open (via screen pixels → fraction, independent of the scaler), otherwise
        /// its own panelAnchorMax.y value.</summary>
        float TopAnchorY()
        {
            float top = InventoryWindowLayout.TopEdgeScreenY;
            if (top >= 0f && Screen.height > 0)
                return Mathf.Clamp01(top / Screen.height);
            return PanelAnchorMax.y;
        }

        /// <summary>The window's bottom edge as a fraction of the screen: follows the inventory, otherwise its own panelAnchorMin.y.</summary>
        float BottomAnchorY()
        {
            float bot = InventoryWindowLayout.BottomEdgeScreenY;
            if (bot >= 0f && Screen.height > 0)
                return Mathf.Clamp01(bot / Screen.height);
            return PanelAnchorMin.y;
        }

        /// <summary>Cheaply aligns the panel's TOP and BOTTOM to the inventory — without a
        /// full Rebuild, so resizing the inventory drags the storage window along live (the grid inside scrolls).</summary>
        void SyncRectToInventory()
        {
            if (_panel == null) return;
            var rt = _panel.GetComponent<RectTransform>();
            if (rt == null) return;
            float topY = TopAnchorY();
            float botY = BottomAnchorY();
            if (Mathf.Approximately(rt.anchorMax.y, topY) && Mathf.Approximately(rt.anchorMin.y, botY)) return;
            var mn = rt.anchorMin; var mx = rt.anchorMax;
            mn.y = botY; mx.y = topY;
            rt.anchorMin = mn; rt.anchorMax = mx;
        }

        void Update()
        {
            if (IsOpen) SyncRectToInventory();
            // Escape: popups first (the split window, the context menu), then the
            // window itself; a consumed Escape stops settings from opening on the same press.
            // Esc: the window closes itself (the stack in settings — a second line of defence).
            if (!IsOpen || UIModalGate.Open) return;
            if (UIBuilderHelpers.EscapeClaimedThisFrame) return;
            if (!EscapePressed()) return;
            HandleEscape();
            UIBuilderHelpers.ClaimEscape();
        }

        /// <summary>Esc handler for the router: popups → the window. True — consumed.</summary>
        bool HandleEscape()
        {
            if (!IsOpen) return false;
            if (_splitDialog.IsOpen) _splitDialog.Close();
            else if (_ctxMenu.IsOpen) _ctxMenu.Close();
            else Close();
            return true;
        }

        bool EscapePressed()
        {
            if (inputConfig != null)
                return inputConfig.GetKeyDown(inputConfig.openSettings);
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        /// <summary>
        /// Adds [item] x[amount] into this chest (used by InventoryUI's
        /// "move to storage" right-click). Returns the amount that didn't fit.
        /// </summary>
        public int AddFromInventory(ItemData item, int amount)
        {
            if (_chest != null) return _chest.AddItem(item, amount);
            return amount;   // no chest bound (testing window) — nothing to add to
        }

        /// <summary>
        /// Like <see cref="AddFromInventory(ItemData, int)"/>, but preserves per-instance
        /// durability — used when moving an already-worn tool into the chest instead of a
        /// fresh one.
        /// </summary>
        public int AddFromInventory(ItemData item, int amount, float durability)
        {
            if (_chest != null) return _chest.AddItem(item, amount, durability);
            return amount;   // no chest bound (testing window) — nothing to add to
        }

        // ── UI construction ──────────────────────────────────────────────────

        void BuildCanvasAndPanel()
        {
            _canvas = new GameObject("StorageWindow_Canvas");
            var canvas = _canvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = _canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            _canvas.AddComponent<GraphicRaycaster>();

            _panel = UIBuilderHelpers.MakePanel(_canvas.transform, "Panel",
                PanelAnchorMin, PanelAnchorMax,
                new Color(bgColor.r, bgColor.g, bgColor.b, bgAlpha), true);
            UIBuilderHelpers.ApplyWindowSurface(_panel, ActiveSkin.surfaceWindow, true);
        }

        SlotGrid CurrentGrid => _chest != null ? _chest.Grid : null;

        void Rebuild()
        {
            foreach (var c in _cells) if (c) UIBuilderHelpers.SafeDestroy(c);
            _cells.Clear();
            foreach (Transform child in _panel.transform) UIBuilderHelpers.SafeDestroy(child.gameObject);

            var panelRT = _panel.GetComponent<RectTransform>();

            // The window's vertical span — TOP and BOTTOM follow the inventory (otherwise their own fractions).
            float topY = TopAnchorY();
            float botY = BottomAnchorY();
            panelRT.anchorMin = new Vector2(PanelAnchorMin.x, botY);
            panelRT.anchorMax = new Vector2(PanelAnchorMax.x, topY);
            panelRT.pivot = new Vector2(0.5f, 1f);
            panelRT.anchoredPosition = Vector2.zero;
            panelRT.sizeDelta = Vector2.zero;   // height is set by anchors (= the inventory window's height)

            UIBuilderHelpers.BuildWindowHeader(_panel.transform, titleBarHeight,
                L(localization?.storageWindowTitle, "Storage"),
                ActiveSkin.surfaceCard, ActiveSkin.accentColors, BodyFont, Close);

            // The "Take All" button is nailed to the BOTTOM of the window, OUTSIDE the scroll; we reserve height for it.
            bool showTakeAll = _chest != null && !_chest.IsEmpty;
            float takeAllH = showTakeAll ? TakeAllButtonHeight + contentPadding : 0f;
            if (showTakeAll) BuildTakeAllButton();

            // Cells — by number of COLUMNS (fill the window's width), as it was before scrolling.
            // We reserve width accounting for the scrollbar, so cells don't change size
            // when the bar appears/disappears.
            int cols = Cols;
            float gw = Mathf.Max(20f, panelRT.rect.width - contentPadding * 2f - scrollbarWidth);
            float cw = Mathf.Max(20f, (gw - cellSpacing.x * (cols - 1)) / cols);
            float ch = cw * cellRatio;

            // The grid — inside the SCROLL between the header (top) and the button (bottom).
            // The panel's height is dynamic → a container with FIXED offsets (anchors 0..1 + offset, not fractions).
            var areaGO = new GameObject("ScrollArea");
            areaGO.transform.SetParent(_panel.transform, false);
            var areaRT = areaGO.AddComponent<RectTransform>();
            areaRT.anchorMin = Vector2.zero;
            areaRT.anchorMax = Vector2.one;
            areaRT.offsetMin = new Vector2(contentPadding, takeAllH + contentPadding);
            areaRT.offsetMax = new Vector2(-contentPadding, -(titleBarHeight + contentPadding));

            _grid = UIBuilderHelpers.MakeScrollGrid(areaRT, "Grid", Vector2.zero, Vector2.one);

            UIBuilderHelpers.SetGridHeight(_grid, _slotCount, cols, ch, cellSpacing.y);

            var grid = CurrentGrid;
            for (int i = 0; i < _slotCount; i++)
            {
                int col = i % cols;
                int row = i / cols;
                InventorySlot slot = (grid != null && i < grid.Count) ? grid[i] : null;
                MakeStorageCell(slot, grid, i, col, row, cw, ch);
            }

            AddVerticalScrollbar(_grid);   // the visible bar on the right
        }

        // "Take All" button height (like Start on a station — 58).
        const float TakeAllButtonHeight = 52f;

        // Button style from the skin — the same as "Create" on a station.
        CoreBaseSkin.GradientButtonStyle BtnStyle => ActiveSkin.gradientButton;

        // "Take All" button — a wide strip nailed to the BOTTOM of the window (outside the scroll).
        void BuildTakeAllButton()
        {
            var go = new GameObject("TakeAllButton");
            go.transform.SetParent(_panel.transform, false);
            var rt = go.AddComponent<RectTransform>();
            // Full content width, anchored to the panel's bottom edge.
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(-contentPadding * 2f, TakeAllButtonHeight);
            rt.anchoredPosition = new Vector2(0f, contentPadding);

            go.AddComponent<CanvasRenderer>();
            var bg = go.AddComponent<GradientImage>();
            BtnStyle.ApplyState(bg, CoreBaseSkin.GradientButtonStyle.State.Normal);
            bg.raycastTarget = true;

            var label = UIBuilderHelpers.MakeText(go.transform, "Label",
                L(localization?.takeAll, "Take All"),
                Vector2.zero, Vector2.one, labelSize + 3, FontStyle.Bold, BtnStyle.textNormal, BodyFont);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = bg;
            btn.onClick.AddListener(TakeAll);

            // Hover/pressed from the skin — the same as Start on a station.
            var relay = go.AddComponent<PointerStateRelay>();
            relay.onEnter = () => BtnStyle.ApplyState(bg, CoreBaseSkin.GradientButtonStyle.State.Hover);
            relay.onExit = () => BtnStyle.ApplyState(bg, CoreBaseSkin.GradientButtonStyle.State.Normal);
            relay.onDown = () => BtnStyle.ApplyState(bg, CoreBaseSkin.GradientButtonStyle.State.Pressed);
            relay.onUp = () => BtnStyle.ApplyState(bg, CoreBaseSkin.GradientButtonStyle.State.Hover);
        }

        /// <summary>The visible vertical bar on the right of the scroll rect owning [content].
        /// Auto-hide + viewport shrink, so cells don't run under the bar.</summary>
        void AddVerticalScrollbar(RectTransform content)
        {
            var sr = UIBuilderHelpers.FindOwningScrollRect(content);
            if (sr == null) return;

            var barGO = new GameObject("Scrollbar");
            barGO.transform.SetParent(sr.transform, false);
            var barRT = barGO.AddComponent<RectTransform>();
            barRT.anchorMin = new Vector2(1f, 0f);
            barRT.anchorMax = new Vector2(1f, 1f);
            barRT.pivot = new Vector2(1f, 1f);
            barRT.sizeDelta = new Vector2(scrollbarWidth, 0f);
            barRT.anchoredPosition = Vector2.zero;
            var barImg = barGO.AddComponent<Image>();
            barImg.color = new Color(0f, 0f, 0f, 0.28f);   // track

            var handleGO = new GameObject("Handle");
            handleGO.transform.SetParent(barGO.transform, false);
            var handleRT = handleGO.AddComponent<RectTransform>();
            handleRT.anchorMin = Vector2.zero;
            handleRT.anchorMax = Vector2.one;
            handleRT.offsetMin = handleRT.offsetMax = Vector2.zero;
            var handleImg = handleGO.AddComponent<Image>();
            Color h = ActiveSkin.accentColors.textPrimary;
            if (h.a < 0.3f) h = new Color(0.8f, 0.8f, 0.8f, 1f);
            handleImg.color = new Color(h.r, h.g, h.b, 0.75f);

            var bar = barGO.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = handleRT;
            bar.targetGraphic = handleImg;

            sr.verticalScrollbar = bar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            sr.verticalScrollbarSpacing = -3f;

            // Mute this scroll while dragging an item (otherwise it intercepts the gesture as scrolling).
            ItemDragScrollGate.Register(sr);
        }

        void MakeStorageCell(InventorySlot slot, SlotGrid grid, int index,
            int col, int row, float cw, float ch)
        {
            var cell = new GameObject("StorageSlot");
            cell.transform.SetParent(_grid, false);
            var cellRT = cell.AddComponent<RectTransform>();
            cellRT.anchorMin = cellRT.anchorMax = new Vector2(0f, 1f);
            cellRT.pivot = new Vector2(0f, 1f);
            cellRT.sizeDelta = new Vector2(cw, ch);
            cellRT.anchoredPosition = new Vector2(
                col * (cw + cellSpacing.x),
                -(row * (ch + cellSpacing.y)));

            bool empty = slot == null || slot.IsEmpty;
            // Variant A: a gradient card-cell with a border (colours from the skin).
            var S = ActiveSkin.slotStates;
            Color cTop = empty ? S.cellEmptyTop : S.cellFilledTop;
            Color cBot = empty ? S.cellEmptyBottom : S.cellFilledBottom;
            Color cBd = empty ? S.cellEmptyBorder : S.cellFilledBorder;
            var card = UIBuilderHelpers.MakeCardBg(cell, cTop, cBot, cBd, 1.5f, true);

            Color hoverBd = S.hoverBorder;
            var hoverRelay = cell.AddComponent<PointerStateRelay>();
            hoverRelay.onEnter = () => card.BorderColor = hoverBd;
            hoverRelay.onExit = () => card.BorderColor = cBd;

            if (!empty)
            {
                if (slot.item?.icon != null)
                {
                    var iconGO = new GameObject("Icon");
                    iconGO.transform.SetParent(cell.transform, false);
                    var iRT = iconGO.AddComponent<RectTransform>();
                    // No name label in storage — icon fills the cell with a small margin.
                    iRT.anchorMin = new Vector2(0.10f, 0.10f);
                    iRT.anchorMax = new Vector2(0.90f, 0.90f);
                    iRT.offsetMin = iRT.offsetMax = Vector2.zero;
                    var img = iconGO.AddComponent<Image>();
                    img.sprite = slot.item.icon;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                }

                if (slot.quantity > 1)
                {
                    var q = UIBuilderHelpers.MakeText(cell.transform, "Qty", slot.quantity.ToString(),
                        new Vector2(0.50f, 0.65f), new Vector2(0.97f, 0.98f),
                        labelSize - 1, FontStyle.Bold, new Color(1f, 1f, 0.6f), BodyFont);
                    q.alignment = TextAnchor.UpperRight;
                    q.raycastTarget = false;
                }

                // Durability bar — same shared helper InventoryUI uses, so a worn tool
                // shows its wear here too (previously this cell never built one at all).
                UIBuilderHelpers.AddDurabilityBar(cell, slot.item, slot.currentDurability);

                // The same hover tooltip (name/weight/effect/description) as bag slots —
                // through InventoryUI's public wrapper, so the popup is one shared thing.
                if (InventoryUI.Instance != null && slot.item != null)
                    InventoryUI.Instance.AttachItemTooltip(cell, slot.item, slot.quantity);
            }

            // SlotInfo lets InventoryUI's drag pipeline find this cell via
            // RaycastAll, so drag works inventory↔chest with no extra code here.
            if (grid != null)
            {
                var si = cell.AddComponent<SlotInfo>();
                si.slots = grid.Slots;
                si.index = index;
            }

            // Right-click: "Move" the whole stack to the player inventory.
            if (!empty)
            {
                var rch = cell.AddComponent<RightClickHandler>();
                var captSlot = slot;
                rch.OnRightClick = () => OpenMoveMenu(captSlot);
            }

            _cells.Add(cell);
        }

        // ── Right-click "Move" → move stack to player inventory ──────────

        void OpenMoveMenu(InventorySlot slot)
        {
            _ctxMenu.Close();
            if (slot == null || slot.IsEmpty) return;

            var entries = new List<(string lbl, System.Action act)>
            {
                (L(localization?.ctxMoveToInventory, "Move"), () =>
                {
                    MoveStackToInventory(slot);
                    _ctxMenu.Close();
                })
            };

            if (slot.quantity > 1)
            {
                entries.Add((L(localization?.ctxSplit, "Split"), () =>
                {
                    _ctxMenu.Close();
                    OpenSplitDialog(slot);
                }
                ));
            }

            _ctxMenu.Configure(contextMenuColor, new Color(0.20f, 0.14f, 0.07f, 1f),
                new Color(0.36f, 0.24f, 0.10f, 1f), labelColor, labelSize, BodyFont);
            _ctxMenu.Open(_canvas.transform, entries);
        }

        // ── Right-click "Split" → split stack within the chest grid ─────────

        readonly SplitSliderDialog _splitDialog = new();

        void OpenSplitDialog(InventorySlot slot)
        {
            if (slot == null || slot.IsEmpty || slot.quantity <= 1 || _canvas == null) return;
            var core = ActiveSkin;   // the window IS the Core skin now
            int max = slot.quantity - 1;
            _splitDialog.Open(_canvas.transform, core, BodyFont,
                max, Mathf.Clamp(slot.quantity / 2, 1, max),
                L(localization?.splitTitle, "Split stack"),
                L(localization?.splitConfirm, "Confirm"),
                L(localization?.splitCancel, "Cancel"),
                amount => SplitInChest(slot, amount));
        }

        void SplitInChest(InventorySlot slot, int amount)
        {
            if (_chest == null || slot == null || slot.IsEmpty) return;
            amount = Mathf.Clamp(amount, 1, slot.quantity - 1);
            if (amount <= 0) return;

            // Same as the inventory: if the inventory window is open — drag the ghost by
            // the mouse (the shared split-carry, dropped into the chosen cell, including a chest's).
            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
            {
                InventoryUI.Instance.StartSplitCarry(slot, amount);
                return;
            }

            // Fallback (inventory closed): split in place into a free chest cell.
            var slots = _chest.Grid.Slots;
            foreach (var s in slots)
            {
                if (s != null && s.IsEmpty)
                {
                    s.item = slot.item;
                    s.quantity = amount;
                    slot.quantity -= amount;
                    _chest.NotifyChanged();   // → OnStorageChanged → Rebuild
                    return;
                }
            }
            // No free cell — nowhere to split into, do nothing.
        }

        // ── "Take All": every chest stack → the inventory (what doesn't fit stays) ──

        void TakeAll()
        {
            if (_chest == null) return;
            var inv = PlayerInventory.Instance;
            if (inv == null) return;

            // Walk a copy of the slot list and move every non-empty stack. MoveStackToInventory
            // already respects weight/space: whatever doesn't fit stays in the chest. Order — as in the grid.
            var slots = _chest.Grid.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s != null && !s.IsEmpty) MoveStackToInventory(s, toBag: true);
            }
            // MoveStackToInventory itself calls NotifyChanged → Rebuild, but just in case — refresh.
            if (_chest != null) _chest.NotifyChanged(); else Rebuild();
        }

        void MoveStackToInventory(InventorySlot slot, bool toBag = false)
        {
            var inv = PlayerInventory.Instance;
            if (inv == null || slot == null || slot.IsEmpty) return;

            int amount = slot.quantity;
            var item = slot.item;
            float dur = slot.currentDurability;

            // toBag=true → puts into the BAG, bypassing the pocket (the "Take All" button).
            // toBag=false → regular TryAdd (pocket first) — for right-click "Move".
            // Routed through the durability-preserving wrappers so an already-worn tool
            // keeps its wear instead of coming back "repaired" (they delegate straight to
            // TryAddToBag/TryAdd for non-durable items, so behaviour there is unchanged).
            System.Func<ItemData, int, bool> add = toBag
                ? (i, a) => inv.TryAddToBagPreservingDurability(i, a, dur)
                : (i, a) => inv.TryAddPreservingDurability(i, a, dur);

            // Respect the player's weight/space — add what fits, keep the rest.
            bool added = add(item, amount);
            if (added)
            {
                slot.Clear();
            }
            else
            {
                // Couldn't add all — try one-by-one to move as many as fit.
                int moved = 0;
                for (int i = 0; i < amount; i++)
                {
                    if (!add(item, 1)) break;
                    moved++;
                }
                slot.quantity -= moved;
                if (slot.quantity <= 0) slot.Clear();
            }

            if (_chest != null) _chest.NotifyChanged(); else Rebuild();
        }
    }
}