using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// Demo layer: popup lines for picking up/spending items — "Added: Mushroom ×3",
    /// "Removed: Wood ×2". Subscribed to the neutral Core events
    /// <see cref="GameEvents.ItemAdded"/> / <see cref="GameEvents.ItemRemoved"/> —
    /// no direct references to the inventory or other layers (Peer-DAG respected).
    ///
    /// Behaviour (per the agreed design): a line pops up on the LEFT in the middle
    /// vertical THIRD of the screen, smoothly RISES from the bottom of that third to
    /// the top while FADING OUT at the same time. Identical items in the same
    /// direction STACK into one toast (the counter grows, the lifetime refreshes).
    /// Multiple toasts don't overlap — they stack with auto-shift upward.
    ///
    /// Look comes from <see cref="CoreBaseSkin"/> (font + colours): additions use
    /// normal text (accentColors.textPrimary), removals use warning text
    /// (accentColors.textWarning). Text goes through
    /// <see cref="InventoryUILocalization.Tr"/> (static access to Loc.T, the live
    /// language; keys ui.pickup.added / ui.pickup.removed); the item name is
    /// <see cref="ItemData.DisplayName"/> (also the game's language).
    ///
    /// One such component in the Demo scene is enough — it creates its own canvas.
    /// </summary>
    [DisallowMultipleComponent]
    public class PickupToastFeed : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Skin: font and colours come from here. Empty → the global Core skin/default.")]
        public CoreBaseSkin skin;

        [Header("Placement")]
        [Tooltip("Margin from the left edge of the screen, px.")]
        public float leftMarginPx = 60f;
        [Tooltip("Centre of the vertical rise band (fraction of height, 0 — bottom, 1 — top).")]
        [Range(0f, 1f)] public float bandCenterY = 0.5f;
        [Tooltip("Band height as a fraction of the screen. 0.33 = the middle third.")]
        [Range(0.05f, 1f)] public float bandHeightFraction = 0.33f;

        [Header("Timing / look")]
        [Tooltip("Toast lifetime in seconds: how long it takes to rise and fade out.")]
        public float toastLifetime = 2.2f;
        public int fontSize = 26;
        [Tooltip("Minimum gap between toasts in the stack, px (auto-shift upward).")]
        public float lineGapPx = 34f;
        [Tooltip("Maximum simultaneous toasts; the oldest ones are dropped past the limit.")]
        public int maxToasts = 6;
        [Tooltip("Stack identical items in the same direction into one toast.")]
        public bool stackIdentical = true;

        // ── Skin / loc shortcuts ────────────────────────────────────────────────

        CoreBaseSkin ActiveSkin => CoreBaseSkin.Resolve(skin);
        Font BodyFont => ActiveSkin.bodyFont != null ? ActiveSkin.bodyFont
                        : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // ── Runtime state ───────────────────────────────────────────────────────

        class Toast
        {
            public ItemData item;
            public bool added;      // true — Added, false — Removed
            public int amount;
            public float born;      // Time.unscaledTime of birth/refresh
            public RectTransform rt;
            public Text text;
            public CanvasGroup group;
            public float y;         // computed position (this frame)
            public float alpha;     // computed opacity (this frame)
        }

        Canvas _canvas;
        RectTransform _root;
        readonly List<Toast> _toasts = new List<Toast>();   // insertion order: [0] — the oldest
        readonly List<Toast> _layout = new List<Toast>();   // reusable buffer for layout

        // ── Bootstrap (so the feature can't be "forgotten" in a scene) ─────────

        static PickupToastFeed _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (_instance != null) return;
            // If the developer ALREADY placed the component in the scene — don't create a second one.
            if (FindAnyObjectByType<PickupToastFeed>() != null) return;
            var go = new GameObject("PickupToastFeed (auto)");
            go.AddComponent<PickupToastFeed>();
            DontDestroyOnLoad(go);
        }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
        }

        void OnDestroy() { if (_instance == this) _instance = null; }

        // ── Subscription ────────────────────────────────────────────────────────

        void OnEnable()
        {
            GameEvents.ItemAdded += OnItemAdded;
            GameEvents.ItemRemoved += OnItemRemoved;
        }

        void OnDisable()
        {
            GameEvents.ItemAdded -= OnItemAdded;
            GameEvents.ItemRemoved -= OnItemRemoved;
        }

        void OnItemAdded(ItemData item, int amount, int newTotal) => Push(item, amount, true);
        void OnItemRemoved(ItemData item, int amount, int newTotal) => Push(item, amount, false);

        // ── Feed logic ──────────────────────────────────────────────────────────

        void Push(ItemData item, int amount, bool added)
        {
            if (item == null || amount <= 0) return;
            EnsureCanvas();

            // Stack: same item and same direction, still alive — increase the counter and
            // refresh the lifetime, so a run of consecutive pickups stays one line.
            if (stackIdentical)
            {
                for (int i = 0; i < _toasts.Count; i++)
                {
                    var t = _toasts[i];
                    if (t.item == item && t.added == added)
                    {
                        t.amount += amount;
                        t.born = Time.unscaledTime;
                        Apply(t);
                        return;
                    }
                }
            }

            _toasts.Add(Build(item, amount, added));

            // Cap: drop the oldest ones (the head of the list) past the limit.
            int cap = Mathf.Max(1, maxToasts);
            while (_toasts.Count > cap)
            {
                var old = _toasts[0];
                _toasts.RemoveAt(0);
                if (old.rt != null) Destroy(old.rt.gameObject);
            }
        }

        Toast Build(ItemData item, int amount, bool added)
        {
            var go = new GameObject(added ? "Toast_Added" : "Toast_Removed");
            go.transform.SetParent(_root, false);

            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);   // anchor at the bottom-left corner; position in px
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(720f, fontSize + 10f);

            var group = go.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var txt = go.AddComponent<Text>();
            txt.font = BodyFont;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            txt.supportRichText = true;

            // A thin dark outline — readability over any background.
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var toast = new Toast
            {
                item = item,
                added = added,
                amount = amount,
                born = Time.unscaledTime,
                rt = rt,
                text = txt,
                group = group
            };
            Apply(toast);
            return toast;
        }

        void Apply(Toast t)
        {
            var acc = ActiveSkin.accentColors;
            Color c = t.added ? acc.textPrimary : acc.textWarning;
            // Fallback if the skin's colour is nearly transparent: warm light / alarmed.
            if (c.a < 0.2f)
                c = t.added ? new Color(0.90f, 0.95f, 0.85f, 1f) : new Color(0.95f, 0.72f, 0.55f, 1f);
            t.text.color = new Color(c.r, c.g, c.b, 1f);

            string fmt = t.added
                ? InventoryUILocalization.Tr("ui.pickup.added", "Added: {0} \u00d7{1}")
                : InventoryUILocalization.Tr("ui.pickup.removed", "Removed: {0} \u00d7{1}");
            t.text.text = string.Format(fmt, t.item.DisplayName, t.amount);
        }

        // ── Canvas ──────────────────────────────────────────────────────────────

        void EnsureCanvas()
        {
            if (_canvas != null) return;

            var canvasGO = new GameObject("PickupToastCanvas");
            canvasGO.transform.SetParent(transform, false);
            _canvas = canvasGO.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 4000;   // above the HUD, below HintSystem's hints (5000)
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;   // work in screen px

            var rootGO = new GameObject("Root");
            rootGO.transform.SetParent(_canvas.transform, false);
            _root = rootGO.AddComponent<RectTransform>();
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;
        }

        // ── Animation ───────────────────────────────────────────────────────────

        void LateUpdate()
        {
            if (_toasts.Count == 0) return;

            float now = Time.unscaledTime;
            float life = Mathf.Max(0.2f, toastLifetime);

            float half = Mathf.Clamp01(bandHeightFraction) * 0.5f;
            float bottom = Mathf.Clamp01(bandCenterY - half) * Screen.height;
            float top = Mathf.Clamp01(bandCenterY + half) * Screen.height;

            // 1) remove expired ones (the list is in insertion order — walk from the end)
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                if (now - _toasts[i].born >= life)
                {
                    if (_toasts[i].rt != null) Destroy(_toasts[i].rt.gameObject);
                    _toasts.RemoveAt(i);
                }
            }
            if (_toasts.Count == 0) return;

            // 2) natural position by progress + opacity
            foreach (var t in _toasts)
            {
                float p = Mathf.Clamp01((now - t.born) / life);
                float e = p * p * (3f - 2f * p);   // smoothstep — a smooth rise
                t.y = Mathf.Lerp(bottom, top, e);
                t.alpha = 1f - (p * p);            // a smooth fade-out toward the end of life
            }

            // 3) stack without overlap: bottom to top, minimum gap (auto-shift)
            _layout.Clear();
            _layout.AddRange(_toasts);
            _layout.Sort((a, b) => a.y.CompareTo(b.y));

            float prevY = float.NegativeInfinity;
            float gap = Mathf.Max(8f, lineGapPx);
            foreach (var t in _layout)
            {
                float y = Mathf.Max(t.y, prevY + gap);
                prevY = y;
                if (t.rt == null) continue;
                t.rt.anchoredPosition = new Vector2(leftMarginPx, y);
                if (t.group != null) t.group.alpha = Mathf.Clamp01(t.alpha);
            }
        }
    }
}