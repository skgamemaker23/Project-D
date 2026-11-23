using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BuilderSystem
{
    // ── Data structures ───────────────────────────────────────────────────────


    // CraftStation and CraftRecipe were moved to Core (CraftRecipe.cs): the recipe type and its
    // string station tag are shared by every layer (hand-craft here, workbench/cooking elsewhere).

    /// <summary>
    /// Inventory UI — two main tabs:
    ///   [Inventory]     Pocket/Bag sub-tabs, weight bar, equipped label.
    ///   [Building]      Per-category sub-tabs + a Tools (craft) sub-tab.
    ///                   Building requires hammer; crafting only needs materials.
    ///
    /// Open/close: Tab key. OnValidate rebuilds live in Play Mode.
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        // ── References ────────────────────────────────────────────────────────

        [Header("References")]
        public InputConfig inputConfig;
        [Tooltip("When managed by UIWindowManager, leave this on so the window " +
                 "doesn't also toggle itself on the hotkey (the manager does it).")]
        public bool externallyManaged = true;
        [Tooltip("Optional. Set so selecting a build piece closes all windows together.")]
        public UIWindowManager windowManager;
        [Tooltip("Optional skin asset. Leave null to use built-in default colours at runtime.")]
        public CoreBaseSkin skin;
        [Tooltip("Optional localization. Leave null for built-in English strings.")]
        public InventoryUILocalization localization;

        // ── Grid ──────────────────────────────────────────────────────────────

        [Header("Grid")]
        public int inventoryColumns = 8;
        public Vector2 cellSpacing = new Vector2(4f, 4f);
        [Tooltip("Cell height = width × this value. 1 = square.")]
        public float cellAspect = 1f;
        [Tooltip("Icon inset within the cell (fraction 0..0.45).")]
        [Range(0f, 0.45f)] public float iconInset = 0.08f;
        [Tooltip("Section inner padding (px).")]
        public float sectionPad = 12f;

        // ── Font sizes ────────────────────────────────────────────────────────

        [Header("Font sizes")]
        public int titleFontSize = 22;
        public int tabFontSize = 16;
        public int labelSize = 14;
        public int costFontSize = 13;

        // ── Layout ────────────────────────────────────────────────────────────

        [Header("Layout")]
        [Range(0.02f, 0.12f)] public float titleHeightFraction = 0.05f;
        [Range(0f, 0.04f)] public float titleTabGap = 0.004f;
        [Range(0.03f, 0.10f)] public float subTabHeightFraction = 0.048f;

        // ── Fixed-pixel window (StationWindow-style: centred, size-independent) ──
        [Header("Window (fixed-pixel)")]
        [Tooltip("Inventory on the left; room remains on the right for Storage/Craft.")]
        public float windowWidth = 1200f;
        public float windowHeight = 960f;
        public Vector2 windowAnchorMin = new Vector2(0f, 0.5f);   // left-middle
        public Vector2 windowAnchorMax = new Vector2(0f, 0.5f);
        public Vector2 windowPivot = new Vector2(0f, 0.5f);       // pivot at left edge
        public Vector2 windowOffset = new Vector2(30f, 0f);       // left margin
        [Tooltip("Content scale multiplier. 1 = content laid out in real px.")]
        public float uiScaleMul = 1f;

        // ── Layout (px) — spec defaults; tune in inspector ──────────────────────
        [Header("Layout (px)")]
        public float headerHeight = 58f;
        public float footerHeight = 48f;
        public float sidebarWidth = 142f;
        public float bodyPadding = 10f;
        public float sectionGap = 9f;

        // ── Colours ───────────────────────────────────────────────────────────
        // All visual styling now lives in CoreBaseSkin (single source of truth).
        // These proxy properties read from ActiveSkin so existing call sites keep
        // working unchanged. ActiveSkin returns the assigned skin, or a runtime
        // default skin created on first access (so the UI works with no skin set).

        Color tabNormal => ActiveSkin.tabColors.normal;
        Color tabActive => ActiveSkin.tabColors.active;
        Color tabDisabled => ActiveSkin.tabColors.disabled;
        Color tabTextNormal => ActiveSkin.tabColors.textNormal;
        Color tabTextActive => ActiveSkin.tabColors.textActive;
        Color tabTextDisabled => ActiveSkin.tabColors.textDisabled;

        // Variant A palette — the same blocks the Station/Craft windows use, so the
        // inventory actually FOLLOWS the chosen skin. (The flat inventoryColors block
        // is identical in every skin asset, which is why it never changed anything.)
        Color slotEmpty => ActiveSkin.slotStates.cellEmptyBottom;
        Color slotFilled => ActiveSkin.slotStates.cellFilledBottom;
        Color slotEquipped => ActiveSkin.slotStates.cellEquippedBorder;
        Color slotHover => ActiveSkin.slotStates.hoverBorder;
        Color labelColor => ActiveSkin.accentColors.textPrimary;
        Color weightFull => ActiveSkin.progressBar.fillStart;
        Color weightHeavy => ActiveSkin.accentColors.textWarning;
        Color contextMenuColor => ActiveSkin.surfaceCard.gradientBottom;
        Color titleColor => ActiveSkin.accentColors.accentBright;
        Color countColor => ActiveSkin.accentColors.accentBright;
        Color hoverTintColor => ActiveSkin.slotStates.hoverBorder;
        Color dragTintColor => ActiveSkin.accentColors.accent;
        Color contextEntryColor => ActiveSkin.recipeRow.normalTop;
        Color contextEntryHiColor => ActiveSkin.recipeRow.hoverTop;

        Color affordColor => ActiveSkin.costColors.afford;
        Color unaffordColor => ActiveSkin.costColors.unafford;
        Color cellBgColor => ActiveSkin.costColors.cellBg;
        Color cellBgUnaffordableColor => ActiveSkin.costColors.cellBgUnafford;
        Color cellDimColor => ActiveSkin.costColors.cellDim;
        Color cellHighlightColor => ActiveSkin.costColors.cellHighlight;

        // ── Public state ──────────────────────────────────────────────────────

        public bool IsOpen { get; private set; }
        // Forwards to the neutral Core gate so gameplay systems no longer
        // depend on InventoryUI just to ask "is a blocking window open?".
        public static bool BlockGameInput
        {
            get => UIInputGate.Block;
            private set => UIInputGate.Block = value;
        }


        // ── Localization helper ───────────────────────────────────────────────

        string L(string locValue, string fallback) =>
            string.IsNullOrEmpty(locValue) ? fallback : locValue;

        // (SafeDestroy now lives in UIBuilderHelpers — call sites use it directly.)

        // ── Private enums ─────────────────────────────────────────────────────

        private enum MainTab { Inventory }   // craft moved out to its own CraftWindow

        // ── Private state ─────────────────────────────────────────────────────

        private bool _rebuildScheduled;
        private MainTab _activeMain = MainTab.Inventory;

        [Header("Filter tabs")]
        [Tooltip("Bag tabs as data. Add an element — a tab appears (no code). Empty allowedTypes = all.")]
        public InventoryCategory[] categories = new InventoryCategory[0];

#if UNITY_EDITOR
        void Reset() => FillDefaultCategories();

        /// <summary>
        /// Fills the tab list when it is EMPTY, so a fresh scene already sorts the bag
        /// instead of showing one undifferentiated pile. Only when empty: re-filling it
        /// later would undo every tab the buyer deleted, and an emptied list is a
        /// deliberate "no tabs at all".
        /// </summary>
        void FillDefaultCategories()
        {
            if (categories != null && categories.Length > 0) return;
            categories = InventoryCategory.Defaults();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
        private InventoryCategory _activeCat = null;   // null = "All"
        // Sidebar cards are GradientImage (Variant A), not plain Image.
        private readonly System.Collections.Generic.List<(GradientImage img, Text txt, InventoryCategory cat)> _filterTabs
            = new System.Collections.Generic.List<(GradientImage, Text, InventoryCategory)>();
        private bool _inventorySubscribed;
        private ItemData _lastEquipped;   // tracks equip changes to auto-close on equip

        private Canvas _canvas;
        private GameObject _panel;

        private Image _invTabImg;
        private Text _invTabTxt;

        private GameObject _invPanel;

        private InputField _searchField;
        private string _searchText = "";

        private Text _autoPickupBtnTxt;
        private GradientImage _weightFill;
        private Text _weightLabel;
        private RectTransform _slotGrid;


        private List<GameObject> _slotCells = new();


        private bool _dragging;
        private bool _wasDragging;
        private ISlotLike _dragSrc;
        private GameObject _dragGhost;
        private bool _suppressAutoCloseOnEquipChange;

        // ── Split-stack carry mode ───────────────────────────────────────────
        // After confirming the split slider, the chosen quantity is detached
        // into _splitCarry (a free-floating slot, not part of any List) and
        // follows the cursor like a drag-ghost until the player clicks a
        // destination cell or right-clicks to cancel (returning it to source).
        private InventorySlot _splitCarry;
        private InventorySlot _splitCarrySource;     // slot it was split FROM, for cancel
        private List<InventorySlot> _splitCarrySourceList;
        private GameObject _splitCarryGhost;
        private readonly SplitSliderDialog _splitDialog = new();

        private InventorySlot _ctxSlot;
        private List<InventorySlot> _ctxList;
        private int _ctxIdx;
        private ContextMenu _ctxMenu = new();

        // Hover tooltip (item name + quantity + weight + description) for the square cards.
        Text _itemTipWeight;
        Text _itemTipEffect;
        private GameObject _itemTip;
        private RectTransform _itemTipRT;
        private Text _itemTipName, _itemTipQty, _itemTipDesc;
        private bool _itemTipShown;


        public Font customFont;

        // Runtime fallback skin, created on demand when no skin asset is assigned.

        /// <summary>
        /// The skin actually used for styling. Returns the assigned skin, or a
        /// default skin instantiated at runtime so the UI is never unstyled.
        /// </summary>
        /// <summary>Palette: Settings override → the asset assigned here → global Core.</summary>
        public CoreBaseSkin ActiveSkin => CoreBaseSkin.Resolve(skin);

        Font TitleFont => ActiveSkin.titleFont != null ? ActiveSkin.titleFont
                        : customFont != null ? customFont
                        : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Font BodyFont => ActiveSkin.bodyFont != null ? ActiveSkin.bodyFont
                        : customFont != null ? customFont
                        : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // ── Geometry — ONE source: this component. ────────────────────────────
        // The skin no longer carries layout numbers (columns / anchors / padding /
        // cell size). Rule: STYLE (colours, sprites, fonts) lives in the skin;
        // GEOMETRY of a window lives on the window. Tune these in the inspector.
        float CellAspect => Mathf.Max(0.1f, cellAspect);
        float IconInset => Mathf.Clamp(iconInset, 0f, 0.45f);
        Vector2 CellGap => cellSpacing;
        int InvColumns => Mathf.Max(1, inventoryColumns);
        float Pad => sectionPad;

        // ── Unity lifecycle ───────────────────────────────────────────────────

        /// <summary>The active inventory window instance — so other windows (e.g.
        /// storage) can trigger the shared split-carry (a ghost following the mouse).</summary>
        public static InventoryUI Instance { get; private set; }


        /// <summary>Starts split-carry for a slot (used by storage).
        /// Only works while the inventory window is open (its Update drives the ghost).</summary>
        public void StartSplitCarry(InventorySlot slot, int amount) => BeginSplitCarry(slot, amount);

        void Awake()
        {
            Instance = this;
            // Clean the Canvas of objects created in Edit Mode
            EnsureCanvas();
            if (_canvas != null)
            {
                for (int i = _canvas.transform.childCount - 1; i >= 0; i--)
                {
                    var child = _canvas.transform.GetChild(i).gameObject;
                    var n = child.name;
                    if (n == "InventoryPanel" || n == "BuildTooltip" ||
                        n == "CtxMenu" || n == "CtxOverlay" ||
                        n == "DragGhost")
                        Destroy(child);
                }
            }
        }

        void Start()
        {
            EnsureCanvas();
            if (LocalizationManager.Current != null) localization = LocalizationManager.Current;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            BuildUI();
            _panel.SetActive(false);
        }

        // Swap to the active language and rebuild so every label re-reads strings.
        void HandleLanguageChanged()
        {
            if (LocalizationManager.Current != null) localization = LocalizationManager.Current;
            RebuildAll();
        }


        void ClearAll()
        {
            // Destroy ALL children of canvas — catches orphaned objects
            // even if _panel reference was lost
            if (_canvas != null)
            {
                for (int i = _canvas.transform.childCount - 1; i >= 0; i--)
                {
                    var child = _canvas.transform.GetChild(i).gameObject;
                    // Keep EventSystem and other non-UI children
                    var name = child.name;
                    if (name == "InventoryPanel" || name == "BuildTooltip" ||
                        name == "CtxMenu" || name == "CtxOverlay" ||
                        name == "DragGhost")
                        UIBuilderHelpers.SafeDestroy(child);
                }
            }

            // Also destroy by reference in case names differ
            if (_panel != null) { UIBuilderHelpers.SafeDestroy(_panel); }
            _ctxMenu.Close();
            if (_dragGhost != null) { UIBuilderHelpers.SafeDestroy(_dragGhost); }

            // Reset all references
            _panel = null;
            _dragGhost = null;

            _slotCells.Clear();

            _slotGrid = null;
            _invPanel = null;
            _invTabImg = null;
            _invTabTxt = null;
            _weightLabel = _autoPickupBtnTxt = null;
            _weightFill = null;
        }

        void OnEnable() => CoreBaseSkin.OnSkinChanged += OnSkinChanged;
        void OnDisable() => CoreBaseSkin.OnSkinChanged -= OnSkinChanged;

        void OnSkinChanged()
        {
            // The skin picked in Settings changed → rebuild with the new palette.
            if (_panel != null) RebuildAll();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged -= OnInventoryChanged;
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        void OnValidate()
        {
#if UNITY_EDITOR
            FillDefaultCategories();
            if (!Application.isPlaying) return;
#endif
            _rebuildScheduled = true;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (!_inventorySubscribed && PlayerInventory.Instance != null)
            {
                PlayerInventory.Instance.OnInventoryChanged += OnInventoryChanged;
                _inventorySubscribed = true;
            }

            if (!UIModalGate.Open && !externallyManaged && GetInventoryToggle())
            {
                // If the build parts menu is open, Tab closes IT (via Core flag),
                // instead of opening the inventory underneath it.
                if (BuildModeState.MenuOpen) BuildModeState.CloseMenuRequested = true;
                else Toggle();
            }

            // Escape closes by priority: split dialog → context menu →
            // carry ghost → the window itself. A consumed Escape is marked, so
            // settings don't also open on the same press.
            // Esc: the window closes itself (there's also a stack in settings —
            // double protection, whoever gets there first closes it; the other sees IsOpen=false).
            if (!UIModalGate.Open && IsOpen
                && !UIBuilderHelpers.EscapeClaimedThisFrame && GetEscapePressed())
            {
                HandleEscape();
                UIBuilderHelpers.ClaimEscape();
            }

            if (_rebuildScheduled)
            {
                _rebuildScheduled = false;
                RebuildAll();
            }

            if (IsOpen)
            {
                // While a blocking modal (settings) is open, the inventory's raw-mouse
                // handling must stand down — the modal dimmer only blocks EventSystem
                // clicks, not these manual reads.
                if (!UIModalGate.Open)
                {
                    // Drag must be serviced regardless of active tab, otherwise a drag
                    // that ends after switching tabs never calls EndDrag and the ghost
                    // stays stuck to the cursor.
                    HandleDragUpdate();
                    HandleSplitCarryUpdate();
                }

                if (_itemTipShown)
                {
                    if (_dragging || _splitCarry != null) HideItemTooltip();
                    else PositionItemTooltip();
                }

                if (_activeMain == MainTab.Inventory)
                {
                    RefreshWeightBar();
                }
            }
            else if (_dragging || _dragGhost != null || _splitDialog.IsOpen || _splitCarry != null)
            {
                // Window closed (e.g. Tab) mid-drag or mid-split — clean everything
                // up so no drag ghost, split slider or split overlay is left hanging.
                CancelDrag();
                CloseSplitSlider();
                CancelSplitCarry();
            }
        }

        // ── Public API ────────────────────────────────────────────────────────

        public void Toggle()
        {
            CloseContextMenu();
            IsOpen = !IsOpen;
            if (IsOpen) { UIBuilderHelpers.NotifyWindowOpened(); UIBuilderHelpers.PushEscapeHandler(HandleEscape); }
            else { UIBuilderHelpers.NotifyWindowClosed(); UIBuilderHelpers.RemoveEscapeHandler(HandleEscape); }
            _panel.SetActive(IsOpen);

            if (IsOpen)
            {
                BlockGameInput = true;
                _lastEquipped = PlayerInventory.Instance?.EquippedItem; // baseline so only NEW equips close the window
                ShowMainTab(MainTab.Inventory);   // inventory is the only tab now
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                CancelDrag();   // never leave a drag ghost behind when closing
                StartCoroutine(UnblockNextFrame());
                var modeProvider = PlayerInventory.Instance?.GetComponent<ICameraModeProvider>();
                modeProvider?.RefreshState();
            }
        }


        System.Collections.IEnumerator UnblockNextFrame()
        {
            yield return null;
            BlockGameInput = false;
        }

        // ── Rebuild ───────────────────────────────────────────────────────────

        void RebuildAll()
        {
            if (_panel == null) return;
            bool wasOpen = IsOpen;
            var savedMain = _activeMain;

            // BuildUI() creates a FRESH "InventoryPanel"; destroying only the children
            // would leave the old (now empty) panel behind as a dark rectangle. Destroy
            // the whole panel — and any strays from earlier rebuilds — for a clean slate.
            if (_canvas != null)
            {
                for (int i = _canvas.transform.childCount - 1; i >= 0; i--)
                {
                    var child = _canvas.transform.GetChild(i).gameObject;
                    if (child.name == "InventoryPanel")
                        DestroyImmediate(child);
                }
            }
            _panel = null;

            _slotCells.Clear();
            _slotGrid = null;
            _invPanel = null;
            _invTabImg = null;
            _invTabTxt = null;
            _weightLabel = _autoPickupBtnTxt = null;
            _weightFill = null;

            BuildUI();
            _panel.SetActive(wasOpen);

            if (wasOpen)
            {
                IsOpen = true;
                BlockGameInput = true;
                ShowMainTab(savedMain);
                if (savedMain == MainTab.Inventory) RebuildItemsList();
            }
        }

        // ── UI construction ───────────────────────────────────────────────────

        void EnsureCanvas()
        {
            _canvas = GetComponentInParent<Canvas>();
            if (_canvas == null)
            {
                _canvas = gameObject.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 500;   // above the hotbar / world UI; own overlays (tooltip 900, ghost 1000) stay on top
            }
            if (!_canvas.GetComponent<GraphicRaycaster>())
                _canvas.gameObject.AddComponent<GraphicRaycaster>();

            // EventSystem only in Play Mode — not needed in the Editor
            if (Application.isPlaying && !FindAnyObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        void BuildUI()
        {
            if (_canvas == null) { EnsureCanvas(); if (_canvas == null) return; }

            // Root window panel — FIXED pixel size, centred (StationWindow-style),
            // so the window is independent of screen size / resolution.
            _panel = new GameObject("InventoryPanel");
            _panel.transform.SetParent(_canvas.transform, false);
            var prt = _panel.AddComponent<RectTransform>();
            prt.anchorMin = windowAnchorMin;
            prt.anchorMax = windowAnchorMax;
            prt.pivot = windowPivot;
            prt.sizeDelta = new Vector2(windowWidth, windowHeight);
            prt.anchoredPosition = windowOffset;
            // Window background — Variant A surface (matches Station/Storage/Workbench).
            // Falls back to the inventory sprite/panel if one is set on the skin.
            var invPanelStyle = (ActiveSkin?.inventoryWindowBackground != null && ActiveSkin.inventoryWindowBackground.HasSprite)
                ? ActiveSkin.inventoryWindowBackground
                : ActiveSkin?.panel;
            if (invPanelStyle != null && invPanelStyle.HasSprite)
            {
                var panelImg = _panel.AddComponent<Image>();
                panelImg.raycastTarget = true;
                invPanelStyle.Apply(panelImg);
            }
            else
            {
                UIBuilderHelpers.ApplyWindowSurface(_panel, ActiveSkin.surfaceWindow, true);
            }

            // Own sorting so the window draws above the hotbar / world UI (invariant
            // from the handoff note). Tooltip (900) and drag ghosts (1000) stay higher.
            var panelCanvas = _panel.AddComponent<Canvas>();
            panelCanvas.overrideSorting = true;
            panelCanvas.sortingOrder = 500;
            if (!_panel.GetComponent<GraphicRaycaster>())
                _panel.AddComponent<GraphicRaycaster>();

            // Virtual content: laid out in (size / ui) units then scaled back by ui,
            // so everything is uiScaleMul× larger yet fits the fixed frame exactly.
            float ui = Mathf.Max(0.1f, uiScaleMul);
            var contentGO = new GameObject("Content");
            contentGO.transform.SetParent(_panel.transform, false);
            var crt = contentGO.AddComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = new Vector2(0f, 1f);   // top-left of frame
            crt.pivot = new Vector2(0f, 1f);
            crt.sizeDelta = new Vector2(windowWidth / ui, windowHeight / ui);
            crt.anchoredPosition = Vector2.zero;
            crt.localScale = Vector3.one * ui;
            var content = contentGO.transform;

            float W = windowWidth / ui, H = windowHeight / ui;
            float P = bodyPadding, gap = sectionGap;

            // ── Header (shared chrome — identical across all windows) ────────────
            _invTabImg = null; _invTabTxt = null;
            var hsc = ActiveSkin.surfaceCard;
            UIBuilderHelpers.BuildWindowHeader(content, headerHeight,
                L(localization?.tabInventory, "Inventory"), hsc, ActiveSkin.accentColors,
                TitleFont, () => Toggle());

            // ── Footer (surfaceCard bar; auto-pickup toggle lives here) ──────────
            var footer = MakePixelPanel(content, "Footer", 0f, H - footerHeight, W, footerHeight, hsc.gradientBottom);
            AddCardChild(footer, hsc.gradientTop, hsc.gradientBottom, hsc.borderColor);
            BuildFooter(footer.transform);

            // ── Body region (between header and footer), split: sidebar | content ─
            float bodyTop = headerHeight + gap;
            float bodyH = H - footerHeight - gap - bodyTop;

            var sidebar = MakePixelPanel(content, "Sidebar", P, bodyTop, sidebarWidth, bodyH, Color.clear);
            BuildSidebar(sidebar.transform, bodyH);

            float bodyX = P + sidebarWidth + gap;
            float bodyW = W - P - bodyX;
            _invPanel = MakePixelPanel(content, "InvPanel", bodyX, bodyTop, bodyW, bodyH, Color.clear);
            BuildInventoryPanel(_invPanel.transform);
        }

        /// <summary>Footer: auto-pickup toggle (kept from the old top button).</summary>
        void BuildFooter(Transform footer)
        {
            var sc = ActiveSkin.surfaceCard;
            var apGO = MakePixelPanel(footer, "AutoPickupBtn", 8f, 6f,
                260f, footerHeight - 12f, sc.gradientBottom);
            if (ActiveSkin.autoPickupBackground != null && ActiveSkin.autoPickupBackground.HasSprite)
                ActiveSkin.autoPickupBackground.Apply(apGO.GetComponent<Image>());
            else
                AddCardChild(apGO, sc.gradientTop, sc.gradientBottom, sc.borderColor);
            _autoPickupBtnTxt = MakeText(apGO.transform, "Lbl", L(localization?.autoPickupOn, "Auto-pickup: ON"),
                new Vector2(0f, 0f), new Vector2(1f, 1f), labelSize - 1, FontStyle.Normal,
                ActiveSkin.accentColors.accentBright);
            _autoPickupBtnTxt.alignment = TextAnchor.MiddleCenter;
            var apb = apGO.AddComponent<Button>();
            apb.targetGraphic = apGO.GetComponent<Image>();
            apb.onClick.AddListener(() =>
            {
                Settings.Current.AutoPickupEnabled = !Settings.Current.AutoPickupEnabled;
                RefreshAutoPickupLabel();
            });
        }

        // ── Sidebar (vertical filter tabs + Sort) ─────────────────────────────
        // Same filter logic as before (category tabs + Sort) — only the layout
        // moved from a horizontal bar to the left sidebar. _filterTabs / _activeCat
        // / PaintFilterTabs / SortBag are untouched.

        void BuildSidebar(Transform parent, float bodyH)
        {
            _filterTabs.Clear();
            var tabs = new System.Collections.Generic.List<InventoryCategory> { null };   // «All Items»
            if (categories != null)
                foreach (var c in categories) if (c != null && c.enabled) tabs.Add(c);

            const float btnH = 44f, btnGap = 6f;
            var ssc = ActiveSkin.surfaceCard;
            float y = 0f;
            for (int i = 0; i < tabs.Count; i++)
            {
                var cat = tabs[i];
                string label = cat == null ? L(localization?.tabAll, "All Items") : cat.Label;
                var go = MakePixelPanel(parent, "Filter_" + i, 0f, y, sidebarWidth, btnH, ssc.gradientBottom);
                var img = go.GetComponent<Image>();
                var card = AddCardChild(go, ssc.gradientTop, ssc.gradientBottom, ssc.borderColor);
                var txt = MakeText(go.transform, "Lbl", label, new Vector2(0f, 0f), new Vector2(1f, 1f),
                    Mathf.Max(8, labelSize - 1), FontStyle.Bold, ActiveSkin.accentColors.textSecondary);
                txt.alignment = TextAnchor.MiddleCenter;
                var captured = cat;
                var b = go.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = img;
                b.onClick.AddListener(() => { _activeCat = captured; PaintFilterTabs(); RebuildItemsList(); });
                _filterTabs.Add((card, txt, cat));
                y += btnH + btnGap;
            }

            // Sort — pinned just below the tabs (same card look).
            var sGO = MakePixelPanel(parent, "SortBtn", 0f, y + btnGap, sidebarWidth, btnH, ssc.gradientBottom);
            AddCardChild(sGO, ssc.gradientTop, ssc.gradientBottom, ssc.borderColor);
            var sTxt = MakeText(sGO.transform, "Lbl", L(localization?.sortButton, "Sort"),
                new Vector2(0f, 0f), new Vector2(1f, 1f), Mathf.Max(8, labelSize - 1), FontStyle.Bold,
                ActiveSkin.accentColors.textSecondary);
            sTxt.alignment = TextAnchor.MiddleCenter;
            var sb = sGO.AddComponent<Button>();
            sb.transition = Selectable.Transition.None;
            sb.targetGraphic = sGO.GetComponent<Image>();
            sb.onClick.AddListener(SortBag);

            PaintFilterTabs();
        }

        // ── Body: Search + Weight on top, then the Pocket+Bag scroll grid ──────

        void BuildInventoryPanel(Transform parent)
        {
            // Search field (top).
            var searchGO = UIBuilderHelpers.MakePanel(parent, "SearchField",
                new Vector2(0f, 0.945f), new Vector2(1f, 0.995f),
                ActiveSkin.surfaceCard.gradientBottom, true);
            var searchImg = searchGO.GetComponent<Image>();
            var placeholder = MakeText(searchGO.transform, "Placeholder",
                "Search…",
                new Vector2(0f, 0f), new Vector2(1f, 1f), labelSize - 1, FontStyle.Italic,
                ActiveSkin.accentColors.textDisabled);
            placeholder.alignment = TextAnchor.MiddleLeft;
            var searchText = MakeText(searchGO.transform, "Text", "",
                new Vector2(0f, 0f), new Vector2(1f, 1f), labelSize - 1, FontStyle.Normal, labelColor);
            searchText.alignment = TextAnchor.MiddleLeft;
            searchText.supportRichText = false;
            _searchField = searchGO.AddComponent<InputField>();
            _searchField.targetGraphic = searchImg;
            _searchField.textComponent = searchText;
            _searchField.placeholder = placeholder;
            _searchField.onValueChanged.AddListener(s => { _searchText = s ?? ""; RebuildItemsList(); });

            // Weight bar (below search) — track styled from surfaceCard so it
            // matches the other cards; the fill keeps the weight colour.
            var wsc = ActiveSkin.surfaceCard;
            var wBg = UIBuilderHelpers.MakePanel(parent, "WeightBg",
                new Vector2(0f, 0.888f), new Vector2(1f, 0.935f),
                wsc.gradientBottom);
            if (ActiveSkin.weightBarBackground != null && ActiveSkin.weightBarBackground.HasSprite)
                ActiveSkin.weightBarBackground.Apply(wBg.GetComponent<Image>());
            else
                UIBuilderHelpers.MakeCardBg(wBg, wsc.gradientTop, wsc.gradientBottom, wsc.borderColor, 1.5f, false);
            var fillGO = new GameObject("WeightFill");
            fillGO.transform.SetParent(wBg.transform, false);
            var fillRT = fillGO.AddComponent<RectTransform>();
            fillRT.anchorMin = Vector2.zero;
            fillRT.anchorMax = new Vector2(0f, 1f);
            fillRT.offsetMin = fillRT.offsetMax = Vector2.zero;
            fillGO.AddComponent<CanvasRenderer>();
            _weightFill = fillGO.AddComponent<GradientImage>();
            _weightFill.Configure(weightFull, Color.Lerp(weightFull, Color.white, 0.35f),
                GradientImage.Direction.Horizontal, Color.clear, 0f);
            _weightFill.raycastTarget = false;
            _weightLabel = MakeText(wBg.transform, "WeightTxt", "0.0 / 50.0 kg",
                Vector2.zero, Vector2.one, labelSize, FontStyle.Normal,
                labelColor);
            _weightLabel.raycastTarget = false;

            // Items grid (Pocket + Bag stacked — Stage 2 splits them into 8×1 / 8×5).
            _slotGrid = UIBuilderHelpers.MakeScrollGrid(parent, "SlotGrid",
                new Vector2(0f, 0.01f), new Vector2(1f, 0.875f));
        }

        /// <summary>Top-left placed pixel panel: x from left, y from TOP of parent.</summary>
        GameObject MakePixelPanel(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = color.a > 0.001f;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return go;
        }

        // ── Build panel ───────────────────────────────────────────────────────




        // ── Tab switching ─────────────────────────────────────────────────────

        void ShowMainTab(MainTab tab)
        {
            // Only the Inventory tab remains — craft lives in its own CraftWindow.
            _activeMain = MainTab.Inventory;

            if (_invTabImg != null)
                SetTabVisual(_invTabImg, _invTabTxt, true, false,
                    ActiveSkin?.tabButton, ActiveSkin?.tabActive, ActiveSkin?.tabDisabled);

            _invPanel.SetActive(true);
            RebuildItemsList();
            RefreshAutoPickupLabel();
        }

        // ── Items list (Equipped + Pocket + Bag, one continuous scroll) ────────

        /// <summary>
        /// Rebuilds the single scrolling Items list: a short header, the equip
        /// row, a header, Pocket, a header, Bag — all stacked in _slotGrid.
        /// Section headers are skipped when localization explicitly blanks them
        /// out (empty string), so a buyer who wants a flatter look can do that
        /// without touching code.
        /// </summary>
        void PaintFilterTabs()
        {
            // Variant A: cards stay surfaceCard; the ACTIVE one gets an accent border
            // and accent-bright label. (No flat tabColors here anymore.)
            var acc = ActiveSkin.accentColors;
            var sc = ActiveSkin.surfaceCard;
            foreach (var t in _filterTabs)
            {
                bool active = t.cat == _activeCat;
                if (t.img != null)
                    t.img.Configure(sc.gradientTop, sc.gradientBottom,
                        GradientImage.Direction.Vertical,
                        active ? acc.accent : sc.borderColor, active ? 2f : 1.5f);
                if (t.txt != null)
                    t.txt.color = active ? acc.accentBright : acc.textSecondary;
            }
        }

        void SortBag()
        {
            var inv = PlayerInventory.Instance;
            if (inv == null) return;
            inv.BagSlots.Sort();
            RebuildItemsList();
        }

        void RebuildItemsList()
        {
            foreach (var c in _slotCells) if (c) UIBuilderHelpers.SafeDestroy(c);
            _slotCells.Clear();
            var inv = PlayerInventory.Instance;
            if (inv == null || _slotGrid == null) return;

            float y = 0f;
            // Equip row intentionally not shown: equipping is done by "taking in hand"
            // (context menu / use), so a dedicated equip row would be redundant. The
            // EquipRow data itself is untouched — only its UI row is omitted here.
            y = LayoutSection(L(localization?.sectionPocket, "Pocket"), inv.PocketSlots.Slots, y, InvColumns, null, _searchText);
            y = LayoutSection(L(localization?.sectionBag, "Bag"), inv.BagSlots.Slots, y, InvColumns, _activeCat, _searchText);

            _slotGrid.sizeDelta = new Vector2(0f, y);
        }

        /// <summary>
        /// Lays out the equip row using EquipSlot directly (real references —
        /// no copy), so clicks/drag mutate PlayerInventory.EquipRow itself.
        /// </summary>
        float LayoutEquipSection(string title, List<EquipSlot> slots, float startY, int columns)
        {
            const float HEADER_H = 22f;
            const float SECTION_GAP = 8f;
            float PAD = Pad;

            float y = startY;
            if (!string.IsNullOrEmpty(title))
            {
                MakeAbsText(_slotGrid, $"Header_{title}", title, 12f, y, labelSize, FontStyle.Bold, ActiveSkin.accentColors.textSecondary);
                y += HEADER_H;
            }

            float cW = GridCellWidth(columns);
            float cH = cW * CellAspect;
            int cols = Mathf.Max(1, columns);
            int rows = slots.Count > 0 ? Mathf.CeilToInt((float)slots.Count / cols) : 0;

            for (int idx = 0; idx < slots.Count; idx++)
            {
                int col = idx % cols;
                int row = idx / cols;
                MakeEquipSlotCell(slots[idx], col, row, y, cW, cH, PAD);
            }

            float gridH = rows > 0
                ? PAD * 2 + rows * cH + Mathf.Max(0, rows - 1) * CellGap.y
                : 0f;
            return y + gridH + SECTION_GAP;
        }

        /// <summary>
        /// Lays out one labelled section (header + grid of cells) starting at
        /// vertical offset [startY] inside _slotGrid. Returns the Y offset for
        /// the NEXT section. Headers are skipped (no gap added) if [title] is
        /// empty — lets a buyer hide a section's header without code.
        /// </summary>
        float LayoutSection(string title, List<InventorySlot> slots, float startY, int columns, InventoryCategory filter = null, string search = null)
        {
            const float HEADER_H = 22f;
            const float SECTION_GAP = 8f;
            float PAD = Pad;

            float y = startY;

            if (!string.IsNullOrEmpty(title))
            {
                MakeAbsText(_slotGrid, $"Header_{title}", title, 12f, y, labelSize, FontStyle.Bold, ActiveSkin.accentColors.textSecondary);
                y += HEADER_H;
            }

            float cW = GridCellWidth(columns);
            float cH = cW * CellAspect;
            int cols = Mathf.Max(1, columns);

            // [shown] compacts matching items into the grid while each cell stays bound to its
            // REAL slot + index, so drag / context menu / sort still target the right slot.
            bool hasSearch = !string.IsNullOrEmpty(search);
            int shown = 0;
            for (int idx = 0; idx < slots.Count; idx++)
            {
                if (filter != null)
                {
                    var it = slots[idx].item;
                    if (it == null || !filter.Matches(it)) continue;
                }
                if (hasSearch)
                {
                    var it = slots[idx].item;
                    if (it == null || it.DisplayName == null ||
                        it.DisplayName.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                }
                int col = shown % cols;
                int row = shown / cols;
                MakeSlotCell(slots[idx], slots, idx, col, row, y, cW, cH, PAD);
                shown++;
            }

            int rows = shown > 0 ? Mathf.CeilToInt((float)shown / cols) : 0;
            float gridH = rows > 0
                ? PAD * 2 + rows * cH + Mathf.Max(0, rows - 1) * CellGap.y
                : 0f;
            y += gridH + SECTION_GAP;
            return y;
        }

        /// <summary>
        /// Creates one equip-row cell. Visually identical to a Pocket/Bag cell
        /// (icon + qty + name) but click/right-click route to EquipSlot-specific
        /// handlers (un-equip / context menu for hand slots; nothing special for
        /// plain gear slots beyond drag-out, handled in the drag system).
        /// </summary>
        void MakeEquipSlotCell(EquipSlot slot, int col, int row, float sectionTop, float cW, float cH, float PAD)
        {
            var cell = new GameObject("EquipSlot");
            cell.transform.SetParent(_slotGrid, false);
            var cellRT = cell.AddComponent<RectTransform>();
            cellRT.anchorMin = cellRT.anchorMax = new Vector2(0f, 1f);
            cellRT.pivot = new Vector2(0f, 1f);
            cellRT.sizeDelta = new Vector2(cW, cH);
            cellRT.anchoredPosition = new Vector2(
                PAD + col * (cW + CellGap.x),
                -(sectionTop + PAD + row * (cH + CellGap.y)));

            bool disabled = string.IsNullOrEmpty(slot.tag);
            var bg = cell.AddComponent<Image>();
            bg.raycastTarget = !disabled;
            var eqStyle = disabled || slot.IsEmpty ? ActiveSkin?.slotEmpty : ActiveSkin?.slotEquipped;
            if (eqStyle != null && eqStyle.HasSprite)
            {
                if (disabled) UIBuilderHelpers.ApplyImageStyle(bg, ActiveSkin?.slotEmpty, new Color(0f, 0f, 0f, 0.15f));
                else if (slot.IsEmpty) UIBuilderHelpers.ApplyImageStyle(bg, ActiveSkin?.slotEmpty, slotEmpty);
                else UIBuilderHelpers.ApplyImageStyle(bg, ActiveSkin?.slotEquipped, slotEquipped);
            }
            else
            {
                bg.color = new Color(0f, 0f, 0f, 0.001f);
                AddVariantACard(cell, disabled ? SlotVisual.Disabled
                                    : slot.IsEmpty ? SlotVisual.Empty : SlotVisual.Equipped);
            }

            if (!slot.IsEmpty && slot.item?.icon != null)
            {
                var iconGO = new GameObject("Icon");
                iconGO.transform.SetParent(cell.transform, false);
                var iRT = iconGO.AddComponent<RectTransform>();
                iRT.anchorMin = new Vector2(IconInset, IconInset);
                iRT.anchorMax = new Vector2(1f - IconInset, 1f - IconInset);
                iRT.offsetMin = iRT.offsetMax = Vector2.zero;
                var img = iconGO.AddComponent<Image>();
                img.sprite = slot.item.icon;
                img.preserveAspect = true;
                img.raycastTarget = false;

                if (slot.quantity > 1)
                {
                    var q = MakeText(cell.transform, "Qty", slot.quantity.ToString(),
                        new Vector2(0.50f, 0.65f), new Vector2(0.97f, 0.98f),
                        labelSize - 1, FontStyle.Bold, countColor);
                    q.alignment = TextAnchor.UpperRight;
                    q.raycastTarget = false;
                }
            }

            if (!slot.IsEmpty && slot.item != null)
                AddSlotHover(cell, slot.item, slot.quantity);

            if (disabled) return;   // no interaction on a disabled (untagged) slot

            var btn = cell.AddComponent<Button>();
            btn.targetGraphic = bg;
            var cbtn = btn.colors;
            cbtn.normalColor = bg.color;
            cbtn.highlightedColor = slotHover;
            cbtn.selectedColor = slotEquipped;
            btn.colors = cbtn;

            var ei = cell.AddComponent<EquipSlotInfo>();
            ei.slot = slot;

            btn.onClick.AddListener(() => OnEquipSlotClicked(slot));
            var rch = cell.AddComponent<RightClickHandler>();
            rch.OnRightClick = () => OnEquipSlotRightClicked(slot);
            _slotCells.Add(cell);
        }

        /// <summary>
        /// Creates one Pocket/Bag slot cell at the given grid position, offset
        /// down by [sectionTop] so multiple sections can share one scroll content.
        /// </summary>
        // ── Variant A: gradient card-cell (like the slots in the station window) ──────
        private enum SlotVisual { Empty, Filled, Equipped, Disabled }

        /// <summary>
        /// Places a Variant A gradient card (vertical gradient + border) as a child
        /// behind the icon and adds hover border highlighting. The cell's own bg
        /// stays an invisible raycast target (drag/click/menu are untouched).
        /// </summary>
        private void AddVariantACard(GameObject cell, SlotVisual v)
        {
            var S = ActiveSkin.slotStates;
            Color top, bot, bd;
            switch (v)
            {
                case SlotVisual.Filled: top = S.cellFilledTop; bot = S.cellFilledBottom; bd = S.cellFilledBorder; break;
                case SlotVisual.Equipped: top = S.cellEquippedTop; bot = S.cellEquippedBottom; bd = S.cellEquippedBorder; break;
                case SlotVisual.Disabled: top = S.cellDisabledTop; bot = S.cellDisabledBottom; bd = S.cellDisabledBorder; break;
                default: top = S.cellEmptyTop; bot = S.cellEmptyBottom; bd = S.cellEmptyBorder; break;
            }

            var card = new GameObject("Card");
            card.transform.SetParent(cell.transform, false);
            var rt = card.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var g = UIBuilderHelpers.MakeCardBg(card, top, bot, bd, 1.5f, false);
            card.transform.SetAsFirstSibling();   // behind the icon/quantity

            if (v != SlotVisual.Disabled)
            {
                Color normalBd = bd;
                Color hoverBd = S.hoverBorder;
                var relay = cell.AddComponent<PointerStateRelay>();
                relay.onEnter = () => g.BorderColor = hoverBd;
                relay.onExit = () => g.BorderColor = normalBd;
            }
        }

        /// <summary>A Variant A gradient card as a full-parent child (behind the
        /// content) — for panels like auto-pickup. No hover.</summary>
        private GradientImage AddCardChild(GameObject parent, Color top, Color bottom, Color border, float bw = 1.5f)
        {
            var go = new GameObject("Card");
            go.transform.SetParent(parent.transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var g = UIBuilderHelpers.MakeCardBg(go, top, bottom, border, bw, false);
            go.transform.SetAsFirstSibling();
            return g;
        }

        void MakeSlotCell(InventorySlot slot, List<InventorySlot> ownerList, int idxInList,
            int col, int row, float sectionTop, float cW, float cH, float PAD)
        {
            var equipped = PlayerInventory.Instance?.EquippedItem;

            var cell = new GameObject("Slot");
            cell.transform.SetParent(_slotGrid, false);
            var cellRT = cell.AddComponent<RectTransform>();
            cellRT.anchorMin = cellRT.anchorMax = new Vector2(0f, 1f);
            cellRT.pivot = new Vector2(0f, 1f);
            cellRT.sizeDelta = new Vector2(cW, cH);
            cellRT.anchoredPosition = new Vector2(
                PAD + col * (cW + CellGap.x),
                -(sectionTop + PAD + row * (cH + CellGap.y)));

            bool isEquippedVisual = !slot.IsEmpty && slot.item == equipped;
            var bg = cell.AddComponent<Image>();
            bg.raycastTarget = true;
            var slotStyle = slot.IsEmpty ? ActiveSkin?.slotEmpty
                          : isEquippedVisual ? ActiveSkin?.slotEquipped : ActiveSkin?.slotFilled;
            if (slotStyle != null && slotStyle.HasSprite)
            {
                UIBuilderHelpers.ApplyImageStyle(bg, slotStyle,
                    slot.IsEmpty ? slotEmpty : isEquippedVisual ? slotEquipped : slotFilled);
            }
            else
            {
                bg.color = new Color(0f, 0f, 0f, 0.001f);   // invisible raycast target; the card provides the look
                AddVariantACard(cell, slot.IsEmpty ? SlotVisual.Empty
                                    : isEquippedVisual ? SlotVisual.Equipped : SlotVisual.Filled);
            }

            if (!slot.IsEmpty)
            {
                if (slot.item?.icon != null)
                {
                    var iconGO = new GameObject("Icon");
                    iconGO.transform.SetParent(cell.transform, false);
                    var iRT = iconGO.AddComponent<RectTransform>();
                    iRT.anchorMin = new Vector2(IconInset, IconInset);
                    iRT.anchorMax = new Vector2(1f - IconInset, 1f - IconInset);
                    iRT.offsetMin = iRT.offsetMax = Vector2.zero;
                    var img = iconGO.AddComponent<Image>();
                    img.sprite = slot.item.icon;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                }

                if (slot.quantity > 1)
                {
                    var q = MakeText(cell.transform, "Qty", slot.quantity.ToString(),
                        new Vector2(0.50f, 0.65f), new Vector2(0.97f, 0.98f),
                        labelSize - 1, FontStyle.Bold, countColor);
                    q.alignment = TextAnchor.UpperRight;
                    q.raycastTarget = false;
                }

                // Durability bar — a thin line at the bottom of the cell, only for tools
                // with durability. Shared with StorageWindow so a chest slot matches.
                UIBuilderHelpers.AddDurabilityBar(cell, slot.item, slot.currentDurability);

                // Name + description moved to a hover tooltip (square cards).
                AddSlotHover(cell, slot.item, slot.quantity);
            }

            var btn = cell.AddComponent<Button>();
            btn.targetGraphic = bg;
            var cbtn = btn.colors;
            cbtn.normalColor = bg.color;
            cbtn.highlightedColor = slotHover;
            cbtn.selectedColor = slotEquipped;
            btn.colors = cbtn;

            var si = cell.AddComponent<SlotInfo>();
            si.slots = ownerList;
            si.index = idxInList;

            var captSlot = slot;
            var captList = ownerList;
            var captIdx = idxInList;
            btn.onClick.AddListener(() => OnSlotClicked(captSlot));
            var rch = cell.AddComponent<RightClickHandler>();
            rch.OnRightClick = () => OnSlotRightClicked(captList, captIdx);
            _slotCells.Add(cell);
        }

        // ── Build grid ────────────────────────────────────────────────────────



        void SetGridHeight(RectTransform grid, int count, int cols, float cH) =>
            UIBuilderHelpers.SetGridHeight(grid, count, cols, cH, CellGap.y);

        // ── Item hover tooltip ────────────────────────────────────────────────

        /// <summary>Public: attach the same hover tooltip (name/weight/effect/description) that
        /// bag slots have, to ANY cell — e.g. a chest slot in StorageWindow. This keeps the
        /// popup as one shared thing, no duplication: the chest calls InventoryUI.Instance.AttachItemTooltip(cell, item, qty).</summary>
        public void AttachItemTooltip(GameObject cell, ItemData item, int quantity)
            => AddSlotHover(cell, item, quantity);

        void AddSlotHover(GameObject cell, ItemData item, int quantity)
        {
            if (cell == null || item == null) return;
            var h = cell.AddComponent<SlotHover>();
            h.onEnter = () => ShowItemTooltip(item, quantity);
            h.onExit = HideItemTooltip;
        }

        void EnsureItemTooltip()
        {
            if (_itemTip != null || _canvas == null) return;

            _itemTip = new GameObject("ItemTooltip");
            _itemTip.transform.SetParent(_canvas.transform, false);
            var tc = _itemTip.AddComponent<Canvas>();
            tc.overrideSorting = true;
            tc.sortingOrder = 900;   // above storage (100), below the drag ghost (1000)
            _itemTip.AddComponent<GraphicRaycaster>();
            _itemTipRT = _itemTip.GetComponent<RectTransform>();
            _itemTipRT.anchorMin = _itemTipRT.anchorMax = new Vector2(0.5f, 0.5f);
            _itemTipRT.pivot = new Vector2(0f, 1f);
            _itemTipRT.sizeDelta = new Vector2(240f, 10f);

            // The tooltip hangs off the canvas rather than off the window Content, so the
            // content scale never reached it: the window grew and the tooltip stayed small.
            // Scaling it here keeps it in proportion. The pivot is the top-left corner, so it
            // still grows away from the cursor and lands in the same place.
            _itemTipRT.localScale = Vector3.one * Mathf.Max(0.1f, uiScaleMul);

            var bg = _itemTip.AddComponent<Image>();
            bg.color = contextMenuColor;
            bg.raycastTarget = false;

            var vlg = _itemTip.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 8, 8);
            vlg.spacing = 3f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fit = _itemTip.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            _itemTipName = MakeTipLine("Name", labelSize + 1, FontStyle.Bold, titleColor);
            _itemTipQty = MakeTipLine("Qty", labelSize - 1, FontStyle.Normal, labelColor);
            _itemTipWeight = MakeTipLine("Weight", labelSize - 1, FontStyle.Normal, labelColor);
            _itemTipEffect = MakeTipLine("Effect", labelSize - 1, FontStyle.Normal, labelColor);
            _itemTipDesc = MakeTipLine("Desc", labelSize - 1, FontStyle.Normal, labelColor);

            _itemTip.SetActive(false);
        }

        Text MakeTipLine(string name, int size, FontStyle style, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_itemTip.transform, false);
            var t = go.AddComponent<Text>();
            t.font = BodyFont;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        void ShowItemTooltip(ItemData item, int quantity)
        {
            if (item == null || _dragging || _splitCarry != null) return;   // not while dragging/splitting
            EnsureItemTooltip();
            if (_itemTip == null) return;

            _itemTipName.text = item.DisplayName;
            _itemTipQty.text = quantity > 1 ? $"×{quantity}" : "";
            _itemTipQty.gameObject.SetActive(quantity > 1);

            // Weight of the whole stack, with the arithmetic left visible for stacks. Written
            // with digits and signs only — no words to translate, and the player can see WHY
            // the number is what it is instead of having to trust it.
            float per = item.weightPerUnit;
            _itemTipWeight.text = quantity > 1
                ? $"⚖ {per:0.##} × {quantity} = {per * quantity:0.##}"
                : $"⚖ {per:0.##}";
            _itemTipWeight.gameObject.SetActive(per > 0f);

            // What eating or drinking this gives, built by the SAME code the station window
            // uses — the description a dish shows in the bag has to match the one it showed
            // while cooking, and sharing the builder is the only way that stays true. Empty
            // for anything that is not consumed.
            // Asked through Core, not Survival directly: the inventory must not reference a
            // peer package. Without Survival there is no provider and this is simply empty.
            var effLines = ItemDescriptionRegistry.Describe(item);
            if (effLines.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < effLines.Count; i++)
                {
                    if (i > 0) sb.Append("\n");
                    sb.Append(effLines[i]);
                }
                _itemTipEffect.text = sb.ToString();
                _itemTipEffect.gameObject.SetActive(true);
            }
            else _itemTipEffect.gameObject.SetActive(false);

            string desc = item.DisplayDescription;
            _itemTipDesc.text = desc;
            _itemTipDesc.gameObject.SetActive(!string.IsNullOrEmpty(desc));

            // Re-applied on show: the scale can be changed in the Inspector while playing, and
            // the tooltip is built once and reused.
            _itemTipRT.localScale = Vector3.one * Mathf.Max(0.1f, uiScaleMul);

            _itemTip.SetActive(true);
            _itemTip.transform.SetAsLastSibling();
            _itemTipShown = true;
            PositionItemTooltip();
        }

        void HideItemTooltip()
        {
            _itemTipShown = false;
            if (_itemTip != null) _itemTip.SetActive(false);
        }

        void PositionItemTooltip()
        {
            if (_itemTipRT == null || _canvas == null) return;
            var crt = _canvas.GetComponent<RectTransform>();
            if (crt == null) return;
            var mp = DemoInput.GetMousePosition();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, mp, null, out Vector2 lp);

            // Flip into the cursor quadrant so the box stays on-screen.
            Vector2 size = _itemTipRT.sizeDelta;
            float w = crt.rect.width, h = crt.rect.height;
            float px = lp.x + 18f, py = lp.y - 18f;
            if (px + size.x > w / 2f) px = lp.x - 18f - size.x;
            if (py - size.y < -h / 2f) py = lp.y + 18f + size.y;
            _itemTipRT.anchoredPosition = new Vector2(px, py);
        }


        // ── Click handlers ────────────────────────────────────────────────────


        void OnSlotClicked(InventorySlot slot)
        {
            if (_wasDragging) { _wasDragging = false; return; }
            CloseContextMenu();
            if (slot.IsEmpty || slot.item == null) return;
            if (slot.item.handPlacement == HandPlacement.RightHandOnly)
            {
                PlayerInventory.Instance?.Equip(slot.item);
                ShowMainTab(_activeMain);
            }
            else if (slot.item.handPlacement == HandPlacement.EitherHand)
            {
                PlayerInventory.Instance?.ToggleTorch(slot.item);
                ShowMainTab(_activeMain);
            }
        }

        /// <summary>
        /// Left-click on an equip-row cell. Hand slots toggle (tool -> unequip
        /// via Equip(null)/Equip(same item); torch -> ToggleTorch). Plain gear
        /// slots have no click action here — drag it out, or use the context
        /// menu's "Unequip" entry.
        /// </summary>
        void OnEquipSlotClicked(EquipSlot slot)
        {
            if (_wasDragging) { _wasDragging = false; return; }
            CloseContextMenu();
            if (slot.IsEmpty || slot.item == null) return;

            if (slot.isHandSlot && slot.item.handPlacement == HandPlacement.RightHandOnly)
            {
                PlayerInventory.Instance?.Equip(slot.item);   // toggles off (same item)
                ShowMainTab(_activeMain);
            }
            else if (slot.isHandSlot && slot.item.handPlacement == HandPlacement.EitherHand)
            {
                PlayerInventory.Instance?.ToggleTorch(slot.item);
                ShowMainTab(_activeMain);
            }
        }

        /// <summary>
        /// Right-click on an equip-row cell: a single "Unequip" (un-equip / return
        /// to Pocket/Bag) entry. Routes through Equip(null)/ToggleTorch for hand
        /// slots so the same Pocket/Bag-return logic applies; plain gear slots
        /// are returned directly.
        /// </summary>
        void OnEquipSlotRightClicked(EquipSlot slot)
        {
            CloseContextMenu();
            if (slot.IsEmpty || slot.item == null) return;

            var entries = new List<(string lbl, System.Action act)>();
            entries.Add((L(localization?.ctxUnequip, "Unequip"), () =>
            {
                var inv = PlayerInventory.Instance;
                if (slot.isHandSlot && slot.item.handPlacement == HandPlacement.RightHandOnly)
                    inv?.Equip(null);
                else if (slot.isHandSlot && slot.item.handPlacement == HandPlacement.EitherHand)
                    inv?.ToggleTorch(slot.item);
                else
                {
                    // Plain gear slot — return directly to Pocket/Bag.
                    var item = slot.item; int qty = slot.quantity; float dur = slot.currentDurability;
                    slot.Clear();
                    int rem = inv?.PocketSlots.TryAddPreservingDurability(item, qty, dur) ?? qty;
                    if (rem > 0) inv?.BagSlots.TryAddPreservingDurability(item, rem, dur);
                    inv?.NotifyChanged();
                }
                CloseContextMenu();
            }
            ));

            BuildContextMenu(entries);
        }

        void OnInventoryChanged()
        {
            // Auto-close whenever the equipped item changes to a non-null item.
            // Covers picking up into an empty hand AND swapping tool A -> tool B.
            var nowEquipped = PlayerInventory.Instance?.EquippedItem;
            bool equipChanged = nowEquipped != null && nowEquipped != _lastEquipped;
            _lastEquipped = nowEquipped;
            if (equipChanged && IsOpen && !_suppressAutoCloseOnEquipChange)
            {
                // Equipping dismisses the whole UI (like selecting a build piece),
                // so Craft/Storage close too. Fall back to self-close if unmanaged.
                if (windowManager != null) windowManager.CloseAll();
                else Toggle();
                return;
            }

            if (!IsOpen) return;
            if (_activeMain == MainTab.Inventory)
            { RebuildItemsList(); RefreshAutoPickupLabel(); }
        }

        // ── Tooltips ──────────────────────────────────────────────────────────





        // ── Refresh helpers ───────────────────────────────────────────────────

        void RefreshAutoPickupLabel()
        {
            RefreshAutoPickupButton();
        }

        void RefreshAutoPickupButton()
        {
            if (_autoPickupBtnTxt == null) return;
            bool on = Settings.Current.AutoPickupEnabled;
            _autoPickupBtnTxt.text = on
                ? L(localization?.autoPickupOn, "Auto-pickup: ON")
                : L(localization?.autoPickupOff, "Auto-pickup: OFF");
            _autoPickupBtnTxt.color = on
                ? ActiveSkin.accentColors.accentBright
                : ActiveSkin.accentColors.textDisabled;
            var bg = _autoPickupBtnTxt.transform.parent.GetComponent<Image>();
            if (bg != null && !(ActiveSkin.autoPickupBackground != null && ActiveSkin.autoPickupBackground.HasSprite))
            {
                // ON uses the configured colour; OFF uses a dimmed reddish variant.
                bg.color = on
                    ? ActiveSkin.surfaceCard.gradientBottom
                    : new Color(0.28f, 0.12f, 0.10f, 0.95f);
            }
        }

        void RefreshWeightBar()
        {
            if (_weightFill == null || PlayerInventory.Instance == null) return;
            float cur = PlayerInventory.Instance.CurrentWeight;
            float max = PlayerInventory.Instance.maxWeight;
            float t = Mathf.Clamp01(cur / Mathf.Max(max, 0.001f));
            _weightFill.rectTransform.anchorMax = new Vector2(t, 1f);
            _weightFill.rectTransform.offsetMin =
            _weightFill.rectTransform.offsetMax = Vector2.zero;
            Color fillA = Color.Lerp(weightFull, weightHeavy, t);
            Color fillB = Color.Lerp(Color.Lerp(weightFull, Color.white, 0.35f), weightHeavy, t);
            _weightFill.Configure(fillA, fillB, GradientImage.Direction.Horizontal, Color.clear, 0f);
            if (_weightLabel != null)
                _weightLabel.text = string.Format(L(localization?.weightFormat, "{0:F1} / {1:F1} kg"), cur, max);
        }

        // ── Preview generation ────────────────────────────────────────────────


        // ── Context menu ──────────────────────────────────────────────────────

        void OnSlotRightClicked(List<InventorySlot> list, int idx)
        {
            CloseContextMenu();
            if (idx < 0 || idx >= list.Count) return;
            var slot = list[idx];
            if (slot.IsEmpty) return;

            _ctxSlot = slot; _ctxList = list; _ctxIdx = idx;

            bool isPocket = list == PlayerInventory.Instance?.PocketSlots.Slots;

            var entries = new List<(string lbl, System.Action act)>();

            // Only when a chest is open: move this whole stack into it.
            if (StorageWindow.Active != null)
                entries.Add((L(localization?.ctxMoveToStorage, "Move to storage"), () =>
                {
                    MoveSlotToStorage(slot);
                    CloseContextMenu();
                }
                ));

            // Eat / drink. The entry exists only while a use handler is registered, i.e.
            // only when the Survival package is installed — without it there is no such
            // action in the menu at all, rather than a dead entry.
            if (ItemUseRegistry.CanUse(slot.item))
            {
                var useItem = slot.item;
                entries.Add((ItemUseRegistry.UseLabel(useItem), () =>
                {
                    ItemUseRegistry.TryUse(useItem);
                    CloseContextMenu(); ShowMainTab(_activeMain);
                }
                ));
            }

            if (slot.item.handPlacement == HandPlacement.RightHandOnly)
                entries.Add((L(localization?.ctxEquip, "Equip"), () =>
                {
                    PlayerInventory.Instance?.Equip(slot.item);
                    CloseContextMenu(); ShowMainTab(_activeMain);
                }
                ));
            else if (slot.item.handPlacement == HandPlacement.EitherHand)
                entries.Add((L(localization?.ctxToggleTorch, "Toggle torch"), () =>
                {
                    PlayerInventory.Instance?.ToggleTorch(slot.item);
                    CloseContextMenu(); ShowMainTab(_activeMain);
                }
                ));
            entries.Add((isPocket ? L(localization?.ctxToBag, "To bag") : L(localization?.ctxToPocket, "To pocket"),
                () => { MoveSlotBetweenBags(list, idx); CloseContextMenu(); }
            ));
            if (slot.quantity > 1)
            {
                entries.Add((L(localization?.ctxSplit, "Split"),
                    () => { CloseContextMenu(); OpenSplitSlider(slot); }
                ));
                entries.Add((L(localization?.ctxDropOne, "Drop 1"),
                    () => { DropFromSlot(list, idx, 1); CloseContextMenu(); }
                ));
            }
            entries.Add((string.Format(L(localization?.ctxDropAll, "Drop all  x{0}"), slot.quantity),
                () => { DropFromSlot(list, idx, slot.quantity); CloseContextMenu(); }
            ));

            BuildContextMenu(entries);
        }

        /// <summary>
        /// Moves a whole stack from the player inventory into the currently-open
        /// chest. Whatever doesn't fit stays in the inventory slot.
        /// </summary>
        void MoveSlotToStorage(InventorySlot slot)
        {
            if (slot == null || slot.IsEmpty) return;
            var store = StorageWindow.Active;
            if (store == null) return;

            int leftover = store.AddFromInventory(slot.item, slot.quantity, slot.currentDurability);
            int moved = slot.quantity - leftover;
            if (moved <= 0) return;

            slot.quantity -= moved;
            if (slot.quantity <= 0) slot.Clear();
            PlayerInventory.Instance?.NotifyChanged();
            OnSlotsMutated?.Invoke();
        }

        // ── Split stack ───────────────────────────────────────────────────────

        /// <summary>
        /// Opens the split-stack slider window for [slot] (must have quantity > 1).
        /// Default value is half the stack (rounded down, minimum 1).
        /// </summary>
        void OpenSplitSlider(InventorySlot slot)
        {
            if (slot == null || slot.IsEmpty || slot.quantity <= 1) return;
            CloseSplitSlider();

            int maxSplit = slot.quantity - 1;   // can't split off the whole stack
            int defaultVal = Mathf.Clamp(slot.quantity / 2, 1, maxSplit);
            var core = ActiveSkin;   // the window IS the Core skin now
            _splitDialog.Open(_canvas.transform, core, BodyFont,
                maxSplit, defaultVal,
                L(localization?.splitTitle, "Split stack"),
                L(localization?.splitConfirm, "Confirm"),
                L(localization?.splitCancel, "Cancel"),
                amount => BeginSplitCarry(slot, amount));
        }

        void CloseSplitSlider()
        {
            _splitDialog.Close();
        }

        /// <summary>
        /// Detaches [amount] from [slot] into the free-floating _splitCarry,
        /// which then follows the cursor (like a drag-ghost) until the player
        /// clicks a destination or right-clicks to cancel.
        /// </summary>
        void BeginSplitCarry(InventorySlot slot, int amount)
        {
            if (slot == null || slot.IsEmpty || amount <= 0 || amount >= slot.quantity) return;

            // ownerList exists for pocket/bag slots; for external slots (a chest,
            // triggered from StorageWindow) it doesn't — that's fine, carry works
            // the same way: the source remembers _splitCarrySource for cancellation.
            var ownerList = FindOwnerList(slot);

            slot.quantity -= amount;
            _splitCarry = new InventorySlot { item = slot.item, quantity = amount, currentDurability = slot.currentDurability };
            _splitCarrySource = slot;
            _splitCarrySourceList = ownerList;
            OnSlotsMutated?.Invoke();

            _splitCarryGhost = new GameObject("SplitCarryGhost");
            _splitCarryGhost.transform.SetParent(_canvas.transform, false);
            // Own Canvas on top of everything (inventory=10, storage=100) so the
            // ghost is always visible, even while the cursor is over the chest.
            var ghostCanvas = _splitCarryGhost.AddComponent<Canvas>();
            ghostCanvas.overrideSorting = true;
            ghostCanvas.sortingOrder = 1000;
            var gRT = _splitCarryGhost.GetComponent<RectTransform>();
            gRT.anchorMin = gRT.anchorMax = new Vector2(0.5f, 0.5f);
            gRT.pivot = new Vector2(0.5f, 0.5f);
            gRT.sizeDelta = new Vector2(120f, 120f);   // ×2 — easier to see while carrying a split stack
            var gImg = _splitCarryGhost.AddComponent<Image>();
            gImg.raycastTarget = false;
            if (_splitCarry.item?.icon != null)
            {
                gImg.sprite = _splitCarry.item.icon;
                gImg.preserveAspect = true;
                gImg.color = hoverTintColor;
            }
            else
            {
                gImg.color = dragTintColor;
            }
            var q = MakeText(_splitCarryGhost.transform, "Qty", $"x{amount}",
                new Vector2(0.5f, 0f), new Vector2(1f, 0.4f),
                labelSize - 2, FontStyle.Bold, countColor);
            q.raycastTarget = false;
            q.alignment = TextAnchor.LowerRight;

            RefreshActiveItemsListIfVisible();
        }

        /// <summary>Just rebuilds the visible grid (slot quantities changed without a full inventory event).</summary>
        void RefreshActiveItemsListIfVisible()
        {
            if (_activeMain == MainTab.Inventory)
                RebuildItemsList();
        }

        void HandleSplitCarryUpdate()
        {
            if (_splitCarry == null) return;

            var mp = DemoInput.GetMousePosition();
            if (_splitCarryGhost != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _canvas.GetComponent<RectTransform>(), mp, null, out Vector2 lp);
                ((RectTransform)_splitCarryGhost.transform).anchoredPosition = lp;
            }

            // Right-click anywhere cancels and returns the carried amount to its source.
            if (DemoInput.GetMouseButtonDown(1))
            {
                CancelSplitCarry();
                return;
            }

            if (!DemoInput.GetMouseButtonDown(0)) return;

            var dest = FindSlotUnderPointer(mp, out bool destIsEquip);
            if (dest is InventorySlot destSlot)
            {
                if (ReferenceEquals(destSlot, _splitCarrySource))
                {
                    // Clicked the same slot it came from — just merge back.
                    CancelSplitCarry();
                    return;
                }
                int rem = destSlot.IsEmpty || destSlot.item == _splitCarry.item
                    ? PlaceIntoMatchingOrEmpty(destSlot, _splitCarry.item, _splitCarry.quantity)
                    : _splitCarry.quantity;   // occupied by a different item — can't place
                if (rem < _splitCarry.quantity)
                {
                    EndSplitCarryGhost();
                    PlayerInventory.Instance?.NotifyChanged();
                    OnSlotsMutated?.Invoke();   // refresh storage window if the dest was a chest slot
                }
                else
                {
                }
                return;
            }

            // Clicked outside any known slot but still inside the panel — ignore
            // (don't accidentally drop). Outside the panel entirely -> drop on ground.
            bool overPanel = RectTransformUtility.RectangleContainsScreenPoint(
                _panel.GetComponent<RectTransform>(), mp, null);
            if (!overPanel)
            {
                var inv = PlayerInventory.Instance;
                if (inv != null)
                {
                    inv.DropItem(_splitCarry.item.dropPrefab ?? inv.worldItemDropPrefab,
                                 _splitCarry.item, _splitCarry.quantity, inv.dropImmunityDuration);
                }
                EndSplitCarryGhost();
            }
        }

        /// <summary>Stacks onto [dest] if it matches/empty; returns leftover that didn't fit.</summary>
        int PlaceIntoMatchingOrEmpty(InventorySlot dest, ItemData item, int amount)
        {
            if (dest.IsEmpty)
            {
                int cap = item.maxStackSize;
                int add = Mathf.Min(cap, amount);
                dest.item = item;
                dest.quantity = add;
                return amount - add;
            }
            int space = item.maxStackSize - dest.quantity;
            int move = Mathf.Min(space, amount);
            dest.quantity += move;
            return amount - move;
        }

        /// <summary>Cancels the split carry, merging the detached amount back into its source slot.</summary>
        void CancelSplitCarry()
        {
            if (_splitCarry == null) return;
            if (_splitCarrySource != null)
            {
                if (_splitCarrySource.IsEmpty)
                {
                    _splitCarrySource.item = _splitCarry.item;
                    _splitCarrySource.quantity = _splitCarry.quantity;
                }
                else
                {
                    _splitCarrySource.quantity += _splitCarry.quantity;
                }
            }
            EndSplitCarryGhost();
            PlayerInventory.Instance?.NotifyChanged();
        }

        void EndSplitCarryGhost()
        {
            if (_splitCarryGhost != null) { UIBuilderHelpers.SafeDestroy(_splitCarryGhost); _splitCarryGhost = null; }
            _splitCarry = null;
            _splitCarrySource = null;
            _splitCarrySourceList = null;
            OnSlotsMutated?.Invoke();
        }

        void BuildContextMenu(List<(string lbl, System.Action act)> entries)
        {
            _ctxMenu.Configure(
                menuBgColor: contextMenuColor,
                entryBgColor: contextEntryColor,
                entryHighlightColor: contextEntryHiColor,
                labelColor: labelColor,
                labelFontSize: labelSize,
                font: BodyFont);
            _ctxMenu.Open(_canvas.transform, entries);
        }

        void CloseContextMenu()
        {
            _ctxMenu.Close();
            _ctxSlot = null; _ctxList = null;
        }

        void MoveSlotBetweenBags(List<InventorySlot> src, int idx)
        {
            var inv = PlayerInventory.Instance;
            if (inv == null) return;
            var slot = src[idx];
            if (slot.IsEmpty) return;
            var item = slot.item;
            int qty = slot.quantity;
            float dur = slot.currentDurability;
            slot.Clear();
            bool isPocket = src == inv.PocketSlots.Slots;
            var dest = isPocket ? inv.BagSlots : inv.PocketSlots;
            int rem = dest.TryAddPreservingDurability(item, qty, dur);
            if (rem > 0) { slot.item = item; slot.quantity = rem; slot.currentDurability = dur; }   // dest full — put back what didn't fit
            inv.NotifyChanged();
        }

        void DropFromSlot(List<InventorySlot> list, int idx, int amount)
        {
            var inv = PlayerInventory.Instance;
            if (inv == null) return;
            if (idx < 0 || idx >= list.Count) return;
            var slot = list[idx];
            if (slot.IsEmpty) return;
            int drop = Mathf.Min(amount, slot.quantity);
            inv.DropItem(slot.item.dropPrefab ?? inv.worldItemDropPrefab,
                         slot.item, drop, inv.dropImmunityDuration);
        }

        /// <summary>
        /// Finds the ISlotLike (InventorySlot via SlotInfo, or EquipSlot via
        /// EquipSlotInfo) under the given screen position, if any. Used by drag
        /// start/end so Pocket, Bag, and the equip row all participate in the
        /// same drag-and-drop pipeline.
        /// </summary>
        ISlotLike FindSlotUnderPointer(Vector2 screenPos, out bool isEquip)
        {
            isEquip = false;
            var results = new List<RaycastResult>();
            var ped = new PointerEventData(EventSystem.current) { position = screenPos };
            EventSystem.current.RaycastAll(ped, results);

            foreach (var r in results)
            {
                var si = r.gameObject.GetComponent<SlotInfo>()
                      ?? r.gameObject.GetComponentInParent<SlotInfo>();
                if (si?.Slot != null) return si.Slot;

                var ei = r.gameObject.GetComponent<EquipSlotInfo>()
                      ?? r.gameObject.GetComponentInParent<EquipSlotInfo>();
                if (ei?.slot != null) { isEquip = true; return ei.slot; }
            }
            return null;
        }

        // ── Drag & drop ───────────────────────────────────────────────────────

        private const float DRAG_THRESHOLD_PX = 8f;
        private bool _dragPending;
        private Vector2 _dragPendingStartPos;
        private ISlotLike _dragPendingSlot;

        void HandleDragUpdate()
        {
            // While the split-stack slider is open, or a split stack is being
            // carried, the manual mouse-poll must NOT also start a cell drag:
            // the slider handle sits over a slot, so dragging it would raycast
            // through to that slot and begin dragging its item too.
            if (_splitDialog.IsOpen || _splitCarry != null) return;

            var mp = DemoInput.GetMousePosition();

            if (!_dragging && !_dragPending)
            {
                if (!DemoInput.GetMouseButtonDown(0)) return;
                var slot = FindSlotUnderPointer(mp, out _);
                if (slot == null || slot.IsEmpty) return;
                // Don't start the visible drag yet — just remember we MIGHT be
                // dragging. A plain click (press+release without moving past
                // the threshold) should reach Button.onClick normally.
                _dragPending = true;
                _dragPendingStartPos = mp;
                _dragPendingSlot = slot;
                return;
            }

            bool releasedNow;
#if ENABLE_INPUT_SYSTEM
            var mouseDev = UnityEngine.InputSystem.Mouse.current;
            releasedNow = mouseDev != null && mouseDev.leftButton.wasReleasedThisFrame;
#else
            releasedNow = Input.GetMouseButtonUp(0);
#endif

            if (_dragPending && !_dragging)
            {
                if (releasedNow)
                {
                    // Released before crossing the threshold — this was a plain
                    // click. Let Button.onClick handle it; don't touch _wasDragging.
                    _dragPending = false;
                    _dragPendingSlot = null;
                    return;
                }
                if (Vector2.Distance(mp, _dragPendingStartPos) >= DRAG_THRESHOLD_PX)
                {
                    BeginDrag(_dragPendingSlot);
                    _dragPending = false;
                    _dragPendingSlot = null;
                }
                return;
            }

            if (_dragGhost != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _canvas.GetComponent<RectTransform>(), mp, null, out Vector2 lp);
                ((RectTransform)_dragGhost.transform).anchoredPosition = lp;
            }

            if (releasedNow) EndDrag(mp);
        }

        void BeginDrag(ISlotLike slot)
        {
            if (slot == null || slot.IsEmpty) return;
            _dragging = true;
            _dragSrc = slot;

            _dragGhost = new GameObject("DragGhost");
            _dragGhost.transform.SetParent(_canvas.transform, false);
            // Own Canvas on top of everything (inventory=10, storage=100) so the
            // drag ghost stays visible over the chest window too.
            var dragCanvas = _dragGhost.AddComponent<Canvas>();
            dragCanvas.overrideSorting = true;
            dragCanvas.sortingOrder = 1000;
            var gRT = _dragGhost.GetComponent<RectTransform>();
            gRT.anchorMin = gRT.anchorMax = new Vector2(0.5f, 0.5f);
            gRT.pivot = new Vector2(0.5f, 0.5f);
            gRT.sizeDelta = new Vector2(120f, 120f);   // ×2 — matches the split ghost
            var gImg = _dragGhost.AddComponent<Image>();
            gImg.raycastTarget = false;
            if (slot.item?.icon != null)
            {
                gImg.sprite = slot.item.icon;
                gImg.preserveAspect = true;
                gImg.color = hoverTintColor;
            }
            else
            {
                gImg.color = dragTintColor;
            }
            if (slot.quantity > 1)
            {
                var q = MakeText(_dragGhost.transform, "Qty", $"x{slot.quantity}",
                    new Vector2(0.5f, 0f), new Vector2(1f, 0.4f),
                    labelSize - 2, FontStyle.Bold, countColor);
                q.raycastTarget = false;
                q.alignment = TextAnchor.LowerRight;
            }

            // Disable scrolling while dragging so ScrollRect doesn't intercept
            // the gesture as a scroll instead of an item move.
            SetGridScrollEnabled(false);
        }

        void SetGridScrollEnabled(bool enabled)
        {
            var sr1 = UIBuilderHelpers.FindOwningScrollRect(_slotGrid);
            if (sr1 != null) sr1.enabled = enabled;
            // External windows (Storage/Craft) register their scrolls in the Core gate — mute them in sync.
            ItemDragScrollGate.SetEnabled(enabled);
        }

        /// <summary>Aborts an in-progress drag and removes the ghost without moving anything.</summary>
        void CancelDrag()
        {
            _dragging = false;
            _dragPending = false;
            _dragPendingSlot = null;
            _wasDragging = false;
            if (_dragGhost != null) { UIBuilderHelpers.SafeDestroy(_dragGhost); _dragGhost = null; }
            _dragSrc = null;
            HideItemTooltip();
            SetGridScrollEnabled(true);
        }

        void EndDrag(Vector2 mousePos)
        {
            _dragging = false;
            _wasDragging = true;
            if (_dragGhost != null) { UIBuilderHelpers.SafeDestroy(_dragGhost); _dragGhost = null; }
            SetGridScrollEnabled(true);

            var dest = FindSlotUnderPointer(mousePos, out bool destIsEquip);

            if (dest != null)
            {
                if (ReferenceEquals(dest, _dragSrc)) { _dragSrc = null; return; }

                if (destIsEquip)
                {
                    var equipDest = (EquipSlot)dest;

                    // Reference model: hand slots no longer STORE the held item.
                    // Dropping a wearable on a hand slot just equips it (the item
                    // stays in its pocket slot). Gear slots still store gear.
                    if (equipDest.isHandSlot)
                    {
                        var it = _dragSrc.item;
                        if (it != null && it.handPlacement == HandPlacement.RightHandOnly)
                            PlayerInventory.Instance?.Equip(it);
                        else if (it != null && it.handPlacement == HandPlacement.EitherHand)
                            PlayerInventory.Instance?.ToggleTorch(it);
                        _dragSrc = null;
                        ShowMainTab(_activeMain);
                        return;
                    }

                    if (!equipDest.AcceptsByTag(_dragSrc.item))
                    {
                        _dragSrc = null;
                        return;
                    }
                }

                SwapSlots(_dragSrc, dest);
                _dragSrc = null;
                return;
            }

            bool overPanel = RectTransformUtility.RectangleContainsScreenPoint(
                _panel.GetComponent<RectTransform>(), mousePos, null);
            if (!overPanel)
            {
                if (_dragSrc is InventorySlot srcSlot)
                {
                    var ownerList = FindOwnerList(srcSlot);
                    if (ownerList != null)
                        DropFromSlot(ownerList, ownerList.IndexOf(srcSlot), srcSlot.quantity);
                }
                else if (_dragSrc is EquipSlot equipSrc)
                {
                    DropFromEquipSlot(equipSrc);
                }
            }
            _dragSrc = null;
        }

        /// <summary>
        /// Drops everything in an equip-row slot (hand or gear) onto the ground
        /// and clears that EXACT slot — used when an item is dragged out of the
        /// equip row and released outside the inventory window.
        /// </summary>
        void DropFromEquipSlot(EquipSlot slot)
        {
            var inv = PlayerInventory.Instance;
            if (inv == null || slot.IsEmpty) return;
            inv.DropFromEquipSlot(slot, slot.item.dropPrefab ?? inv.worldItemDropPrefab, inv.dropImmunityDuration);
        }

        /// <summary>
        /// True if [item] may be dropped into [handSlot] by the hand-placement
        /// rules (RightHandOnly -> RightHand tag only; EitherHand/torch ->
        /// LeftHand tag only). Only relevant for slots marked isHandSlot —
        /// AcceptsByTag already handles ordinary tagged gear slots.
        /// </summary>
        bool IsHandSlotAccepting(EquipSlot handSlot, ItemData item)
        {
            if (!handSlot.isHandSlot || item == null) return false;
            if (item.handPlacement == HandPlacement.NotHandheld) return false;
            if (item.handPlacement == HandPlacement.RightHandOnly)
                return handSlot.tag == EquipGrid.RightHandTag;
            return handSlot.tag == EquipGrid.LeftHandTag;   // EitherHand (torch) — left hand only
        }

        /// <summary>Finds which of PocketSlots/BagSlots owns [slot] (for drop-on-ground).</summary>
        List<InventorySlot> FindOwnerList(InventorySlot slot)
        {
            var inv = PlayerInventory.Instance;
            if (inv == null) return null;
            if (inv.PocketSlots.Slots.Contains(slot)) return inv.PocketSlots.Slots;
            if (inv.BagSlots.Slots.Contains(slot)) return inv.BagSlots.Slots;
            return null;
        }

        /// <summary>
        /// Swaps (or stacks) the contents of two ISlotLike slots — works for any
        /// combination of InventorySlot/EquipSlot, so Pocket, Bag, and the equip
        /// row all drag-and-drop through the same code path.
        /// </summary>
        void SwapSlots(ISlotLike a, ISlotLike b)
        {
            if (!a.IsEmpty && !b.IsEmpty && a.item == b.item)
            {
                int space = b.item.maxStackSize - b.quantity;
                int move = Mathf.Min(space, a.quantity);
                b.quantity += move;
                a.quantity -= move;
                if (a.quantity <= 0) a.Clear();
            }
            else
            {
                (a.item, b.item) = (b.item, a.item);
                (a.quantity, b.quantity) = (b.quantity, a.quantity);
                (a.currentDurability, b.currentDurability) = (b.currentDurability, a.currentDurability);
                if (a.IsEmpty || a.quantity <= 0) a.Clear();
                if (b.IsEmpty || b.quantity <= 0) b.Clear();
            }
            _suppressAutoCloseOnEquipChange = true;
            PlayerInventory.Instance?.NotifyChanged();
            _suppressAutoCloseOnEquipChange = false;
            OnSlotsMutated?.Invoke();
        }

        /// <summary>
        /// Raised after any drag/swap mutates slot contents. The storage window
        /// listens to this so chest contents on screen refresh when items are
        /// dragged into/out of it, without InventoryUI referencing StorageWindow.
        /// </summary>
        public static event System.Action OnSlotsMutated;

        /// <summary>
        /// The inventory window's top edge in SCREEN pixels (y-up, 0 — bottom of screen).
        /// Published to the Core channel <see cref="InventoryWindowLayout"/>, from which
        /// windows in other assemblies (Craft/Storage) read it — their top edge follows
        /// the inventory across different canvases/scalers. Value < 0 — the panel isn't
        /// built/closed.
        /// </summary>
        public float WindowTopEdgeScreenY
        {
            get
            {
                if (_panel == null) return -1f;
                var rt = _panel.GetComponent<RectTransform>();
                if (rt == null) return -1f;
                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);   // 0=BL 1=TL 2=TR 3=BR; overlay canvas → screen pixels
                return corners[1].y;            // the top edge
            }
        }

        void LateUpdate()
        {
            // Publish the window's vertical span to the Core channel: windows from OTHER
            // assemblies (CraftWindow in Builder doesn't see InventoryUI directly) line
            // up with the inventory at the top and bottom. A closed window → -1, readers fall back on their own.
            if (_panel != null && _panel.activeInHierarchy)
            {
                var rt = _panel.GetComponent<RectTransform>();
                if (rt != null)
                {
                    var corners = new Vector3[4];
                    rt.GetWorldCorners(corners);   // 0=BL 1=TL 2=TR 3=BR; overlay → screen pixels
                    InventoryWindowLayout.PublishRect(corners[1].y, corners[0].y);
                }
            }
            else
            {
                InventoryWindowLayout.PublishRect(-1f, -1f);
            }
        }

        // ── UI helpers ────────────────────────────────────────────────────────

        bool HammerAllowed() =>
            PlayerInventory.Instance == null
            || PlayerInventory.Instance.IsHammerEquipped;

        float GridCellWidth(int cols) =>
            UIBuilderHelpers.GridCellWidth(_slotGrid != null ? _slotGrid : _panel?.GetComponent<RectTransform>(), cols, CellGap);

        // (MakeScrollGrid and FindOwningScrollRect now live in UIBuilderHelpers —
        // call sites use them directly with identical signatures.)

        // (MakePanel now lives in UIBuilderHelpers — call sites use it directly
        // with an identical signature.)

        Text MakeText(Transform parent, string name, string content,
            Vector2 anchorMin, Vector2 anchorMax,
            int fontSize, FontStyle style, Color color) =>
            UIBuilderHelpers.MakeText(parent, name, content, anchorMin, anchorMax, fontSize, style, color, BodyFont);

        Text MakeAbsText(Transform parent, string name, string content,
            float xPad, float yFromTop, int fontSize, FontStyle style, Color color) =>
            UIBuilderHelpers.MakeAbsText(parent, name, content, xPad, yFromTop, fontSize, style, color, BodyFont);

        // (ApplyImageStyle now lives in UIBuilderHelpers — call sites use it
        // directly with an identical signature.)

        /// <summary>
        /// Adds a dim overlay to a cell if cellDimColor has any alpha.
        /// Skipped entirely when alpha is 0 (no wasted Image / draw call).
        /// </summary>
        void AddDimOverlay(GameObject cell)
        {
            if (cellDimColor.a <= 0f) return;

            var dimGO = new GameObject("Dim");
            dimGO.transform.SetParent(cell.transform, false);
            var dimRT = dimGO.AddComponent<RectTransform>();
            dimRT.anchorMin = Vector2.zero;
            dimRT.anchorMax = Vector2.one;
            dimRT.offsetMin = dimRT.offsetMax = Vector2.zero;
            var dimImg = dimGO.AddComponent<Image>();
            dimImg.color = cellDimColor;
            dimImg.raycastTarget = false;
        }

        void SetTabVisual(Image img, Text txt, bool active, bool disabled,
            CoreBaseSkin.ButtonStyle btnStyle = null,
            CoreBaseSkin.ImageStyle activeStyle = null,
            CoreBaseSkin.ImageStyle disabledStyle = null) =>
            UIBuilderHelpers.SetTabVisual(img, txt, active, disabled, btnStyle, activeStyle, disabledStyle,
                tabNormal, tabActive, tabDisabled, tabTextNormal, tabTextActive, tabTextDisabled);

        /// <summary>Esc handler for the router: closes by priority split →
        /// menu → carry → the window itself. True — Esc was consumed.</summary>
        bool HandleEscape()
        {
            if (!IsOpen) return false;
            if (_splitDialog.IsOpen) CloseSplitSlider();
            else if (_ctxMenu.IsOpen) CloseContextMenu();
            else if (_splitCarry != null) CancelSplitCarry();
            else Toggle();
            return true;
        }

        bool GetEscapePressed()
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

        bool GetInventoryToggle()
        {
            if (inputConfig != null)
                return inputConfig.GetKeyDown(inputConfig.openInventory);
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.tabKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Tab);
#endif
        }
    }

    /// <summary>Fires onEnter/onExit when the pointer hovers a slot cell — drives the item tooltip.</summary>
    public class SlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public System.Action onEnter;
        public System.Action onExit;
        public void OnPointerEnter(PointerEventData e) => onEnter?.Invoke();
        public void OnPointerExit(PointerEventData e) => onExit?.Invoke();
    }
}