using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// Survival-style on-screen hotbar. Mirrors the FIRST [slotCount] pocket slots
    /// (set the inventory's columns to [slotCount] so the first pocket row lines up
    /// with this bar). Always visible; number keys 1..N and clicks equip/un-equip
    /// the item in that slot when it's wearable:
    ///   • RightHandOnly tools → PlayerInventory.Equip (re-press to un-equip)
    ///   • EitherHand torch    → PlayerInventory.ToggleTorch
    ///   • anything else       → shown, but the key does nothing
    /// The slot of the currently-held item is highlighted.
    ///
    /// Lives in the Inventory layer (it talks to PlayerInventory directly). It is a
    /// pure HUD: it never references the building side.
    /// </summary>
    public class HotbarHUD : MonoBehaviour
    {
        [Header("Layout")]
        [Tooltip("How many pocket slots the bar shows (1..8). Match the inventory's column count.")]
        [Range(1, 8)] public int slotCount = 8;
        [Tooltip("Pixel size of each square cell (reference 1920x1080).")]
        public float cellSize = 96f;   // ×1.5
        [Tooltip("Gap between cells.")]
        public float spacing = 10f;
        [Tooltip("Corner radius. Shared with the survival bars and the build panel so the " +
                 "whole UI keeps one shape language.")]
        [Min(0)] public int cornerRadius = 17;
        [Tooltip("Offset from the top-left corner of the screen.")]
        public Vector2 margin = new Vector2(16f, 16f);

        [Header("Input")]
        [Tooltip("Optional. If set, number keys are read through it (works with both Input Systems).")]
        public InputConfig inputConfig;

        [Header("Skin")]
        [Tooltip("The master skin. Empty → the colors below are used (legacy).")]
        public CoreBaseSkin skin;

        CoreBaseSkin Skin => CoreBaseSkin.Resolve(skin);   // Settings override > inspector > global
        bool Skinned => Skin != null;

        [Header("Colours (fallback — used only if Skin is empty)")]
        public Color cellColor = new Color(0.12f, 0.12f, 0.15f, 0.85f);
        public Color equippedColor = new Color(0.30f, 0.55f, 0.85f, 1f);
        public Color numberColor = new Color(0.85f, 0.85f, 0.88f, 1f);
        public Color qtyColor = new Color(1f, 1f, 0.6f, 1f);

        // Skin-driven colours (Variant A) — same palette as the inventory slots.
        Color NumberCol => Skinned ? Skin.accentColors.textSecondary : numberColor;
        Color QtyCol => Skinned ? Skin.inventoryColors.count : qtyColor;   // now in Core

        Canvas _canvas;
        Font _font;
        Cell[] _cells;
        bool _subscribed;

        class Cell
        {
            public Graphic bg;    // flat Image (legacy) or rounded card (skinned)
            public Image card;    // non-null when skinned
            public Image icon;
            public Text number;
            public Text qty;
            public Image durBg;    // durability bar background (only on tools that have durability)
            public Image durFill;  // bar fill
        }

        void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        void OnEnable()
        {
            TrySubscribe();
            CoreBaseSkin.OnSkinChanged += RebuildForSkin;
            Refresh();
        }

        /// <summary>Skin changed in Settings → rebuild the cells with the new palette.</summary>
        void RebuildForSkin()
        {
            if (_canvas != null) UIBuilderHelpers.SafeDestroy(_canvas.gameObject);
            _canvas = null;
            _cells = null;
            Refresh();   // EnsureBuilt() re-creates the bar, styled from the new skin
        }

        void OnDisable()
        {
            CoreBaseSkin.OnSkinChanged -= RebuildForSkin;
            if (_subscribed && PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged -= Refresh;
            _subscribed = false;
        }

        void TrySubscribe()
        {
            if (_subscribed) return;
            var inv = PlayerInventory.Instance;
            if (inv == null) return;
            inv.OnInventoryChanged += Refresh;
            _subscribed = true;
        }

        void Update()
        {
            // Late-bind to the inventory if it spawned after us.
            if (!_subscribed) { TrySubscribe(); Refresh(); }

            for (int i = 0; i < slotCount; i++)
                if (NumberDown(i)) Activate(i);
        }

        // ── Input ────────────────────────────────────────────────────────────

        bool NumberDown(int i)
        {
            KeyCode key = KeyCode.Alpha1 + i;   // Alpha1 .. Alpha8
            if (inputConfig != null) return inputConfig.GetKeyDown(key);
            return Input.GetKeyDown(key);
        }

        void Activate(int index)
        {
            var inv = PlayerInventory.Instance;
            var slots = inv?.PocketSlots?.Slots;
            if (slots == null || index < 0 || index >= slots.Count) return;

            var slot = slots[index];
            if (slot == null || slot.IsEmpty || slot.item == null) return;

            var item = slot.item;

            // Usable items (food, potions) are consumed instead of equipped. Resolved
            // through Core: without the Survival package nothing is registered, CanUse is
            // false, and the key behaves exactly as it always did.
            if (ItemUseRegistry.CanUse(item)) { ItemUseRegistry.TryUse(item); return; }

            if (item.handPlacement == HandPlacement.RightHandOnly) inv.EquipSlot(slot);
            else if (item.handPlacement == HandPlacement.EitherHand) inv.ToggleTorch(item);
            // NotHandheld → nothing to equip; the slot just holds the item.
        }

        // ── Build + refresh ──────────────────────────────────────────────────

        void EnsureBuilt()
        {
            if (_canvas != null) return;

            var go = new GameObject("HotbarHUD_Canvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5;   // below the inventory windows (10+)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            _cells = new Cell[slotCount];
            for (int i = 0; i < slotCount; i++)
                _cells[i] = BuildCell(i);
        }

        Cell BuildCell(int i)
        {
            var cellGO = new GameObject($"Hotbar_{i + 1}");
            cellGO.transform.SetParent(_canvas.transform, false);
            var rt = cellGO.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);   // top-left
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(cellSize, cellSize);
            rt.anchoredPosition = new Vector2(margin.x + i * (cellSize + spacing), -margin.y);

            // Background: skinned → Variant A gradient card (same look as the
            // inventory slots); otherwise the legacy flat colour.
            Graphic bg;
            Image card = null;
            if (Skinned)
            {
                // Rounded cell from the shared Core generator — the same corners the stat
                // bars and the build cost panel use, so the HUD reads as one interface.
                card = cellGO.AddComponent<Image>();
                card.sprite = CellSprite(false, false);
                card.type = Image.Type.Sliced;
                bg = card;
            }
            else
            {
                var flat = cellGO.AddComponent<Image>();
                flat.color = cellColor;
                bg = flat;
            }

            var iconGO = new GameObject("Icon");
            iconGO.transform.SetParent(cellGO.transform, false);
            var iRT = iconGO.AddComponent<RectTransform>();
            iRT.anchorMin = new Vector2(0.08f, 0.08f);
            iRT.anchorMax = new Vector2(0.92f, 0.92f);
            iRT.offsetMin = iRT.offsetMax = Vector2.zero;
            var icon = iconGO.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;

            var number = MakeText(cellGO.transform, "Num", (i + 1).ToString(),
                new Vector2(0.08f, 0.55f), new Vector2(0.5f, 0.94f), TextAnchor.UpperLeft, NumberCol, 22, FontStyle.Bold);
            var qty = MakeText(cellGO.transform, "Qty", "",
                new Vector2(0.5f, 0.06f), new Vector2(0.92f, 0.45f), TextAnchor.LowerRight, QtyCol, 23, FontStyle.Bold);

            var btn = cellGO.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = bg;
            int captured = i;
            btn.onClick.AddListener(() => Activate(captured));

            // Durability bar — a thin line at the bottom of the cell, shown in Refresh only for
            // tools with durability. Tools are non-stackable, so it never overlaps the qty number.
            var durBgGO = new GameObject("DurBar");
            durBgGO.transform.SetParent(cellGO.transform, false);
            var durBgRT = durBgGO.AddComponent<RectTransform>();
            durBgRT.anchorMin = new Vector2(0.08f, 0.05f);
            durBgRT.anchorMax = new Vector2(0.92f, 0.12f);
            durBgRT.offsetMin = durBgRT.offsetMax = Vector2.zero;
            var durBg = durBgGO.AddComponent<Image>();
            durBg.color = new Color(0f, 0f, 0f, 0.55f);
            durBg.raycastTarget = false;
            durBg.enabled = false;

            var durFillGO = new GameObject("Fill");
            durFillGO.transform.SetParent(durBgGO.transform, false);
            var durFillRT = durFillGO.AddComponent<RectTransform>();
            durFillRT.anchorMin = Vector2.zero;
            durFillRT.anchorMax = Vector2.one;
            durFillRT.offsetMin = durFillRT.offsetMax = Vector2.zero;
            var durFill = durFillGO.AddComponent<Image>();
            durFill.raycastTarget = false;
            durFill.enabled = false;

            return new Cell { bg = bg, card = card, icon = icon, number = number, qty = qty, durBg = durBg, durFill = durFill };
        }

        /// <summary>
        /// Cell background for a slot state. Sprites are cached inside HudSprites, so the
        /// three variants are generated once and then only swapped.
        /// </summary>
        Sprite CellSprite(bool equipped, bool filled)
        {
            var ss = Skin.slotStates;
            int size = Mathf.RoundToInt(cellSize);
            int r = Mathf.Min(cornerRadius, size / 2);

            if (equipped)
                return HudSprites.Pill(size, r, ss.cellEquippedTop, ss.cellEquippedBottom,
                                       ss.cellEquippedBorder, 4);   // thicker ring = selected
            if (filled)
                return HudSprites.Pill(size, r, ss.cellFilledTop, ss.cellFilledBottom,
                                       ss.cellFilledBorder, 2);
            return HudSprites.Pill(size, r, ss.cellEmptyTop, ss.cellEmptyBottom,
                                   ss.cellEmptyBorder, 2);
        }

        Text MakeText(Transform parent, string name, string content,
            Vector2 anchorMin, Vector2 anchorMax, TextAnchor align, Color color, int size, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.text = content;
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;

            // The bar floats over the world with no panel behind it; on a bright scene the
            // slot numbers vanish without their own contrast.
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        void Refresh()
        {
            EnsureBuilt();

            var inv = PlayerInventory.Instance;
            var heldSlot = inv != null ? inv.EquippedSlot : null;
            var slots = inv != null && inv.PocketSlots != null ? inv.PocketSlots.Slots : null;

            for (int i = 0; i < _cells.Length; i++)
            {
                var cell = _cells[i];
                InventorySlot slot = (slots != null && i < slots.Count) ? slots[i] : null;
                bool has = slot != null && !slot.IsEmpty && slot.item != null;

                cell.icon.enabled = has && slot.item.icon != null;
                if (has && slot.item.icon != null) cell.icon.sprite = slot.item.icon;

                cell.qty.text = (has && slot.quantity > 1) ? slot.quantity.ToString() : "";

                bool isEquipped = has && slot == heldSlot;
                if (cell.card != null)
                {
                    // Variant A: empty / filled / equipped — same states as the
                    // inventory slots, so the bar reads as part of the same UI.
                    cell.card.sprite = CellSprite(isEquipped, has);
                }
                else if (cell.bg != null)
                {
                    cell.bg.color = isEquipped ? equippedColor : cellColor;
                }

                bool showDur = has && slot.item.HasDurability;
                if (cell.durBg != null) cell.durBg.enabled = showDur;
                if (cell.durFill != null)
                {
                    cell.durFill.enabled = showDur;
                    if (showDur)
                    {
                        float cur = slot.currentDurability < 0f ? slot.item.maxDurability : slot.currentDurability;
                        float frac = slot.item.maxDurability > 0f ? Mathf.Clamp01(cur / slot.item.maxDurability) : 1f;
                        cell.durFill.rectTransform.anchorMax = new Vector2(frac, 1f);
                        cell.durFill.color = Color.Lerp(new Color(0.85f, 0.2f, 0.15f), new Color(0.3f, 0.8f, 0.3f), frac);
                    }
                }
            }
        }
    }
}