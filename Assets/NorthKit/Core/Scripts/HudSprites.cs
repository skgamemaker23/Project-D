using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Rounded UI shapes, generated at runtime and cached.
    ///
    /// <b>Lives in Core on purpose.</b> Rounded corners are part of the project's shape
    /// language, and every layer needs them: the hotbar and inventory slots (Inventory), the
    /// build cost panel (Builder), the stat bars (Survival). Had this stayed in Survival, its
    /// peers could not reference it and each layer would have re-invented its own corners —
    /// or, worse, stayed square while Survival was round. It names no layer type, so it is a
    /// neutral Core utility, exactly like UIBuilderHelpers.
    ///
    /// <b>Why generated instead of shipped as textures.</b> The HUD needs pill-shaped bars and
    /// round icon wells; Unity's default UI quad cannot round a corner, and a set of .png files
    /// is one more thing a buyer can delete, re-import at the wrong compression or lose in an
    /// upgrade — and the HUD would silently fall back to squares. A few dozen tiny textures
    /// built on first use cost nothing and cannot go missing.
    ///
    /// <b>Slicing.</b> Pills are generated at their FINAL height and 9-sliced horizontally only
    /// (left/right caps fixed, a 2 px stretchable centre). That way the vertical gradient is
    /// never stretched — it is drawn once at the right height and stays exact however wide the
    /// bar becomes.
    /// </summary>
    public static class HudSprites
    {
        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        static string Key(string kind, int a, int b, Color t, Color bo, Color br, int bw)
            => $"{kind}|{a}|{b}|{t}|{bo}|{br}|{bw}";

        /// <summary>Horizontal pill / rounded bar with a vertical gradient and optional border.</summary>
        public static Sprite Pill(int height, int radius, Color top, Color bottom, Color border, int borderPx)
        {
            height = Mathf.Max(4, height);
            radius = Mathf.Clamp(radius, 0, height / 2);
            string k = Key("pill", height, radius, top, bottom, border, borderPx);
            if (_cache.TryGetValue(k, out var cached) && cached != null) return cached;

            int w = radius * 2 + 2;                    // 2 px stretchable centre
            var tex = NewTex(w, height, $"HUD_Pill_{height}_{radius}");
            Paint(tex, w, height, radius, top, bottom, border, borderPx);
            tex.Apply();

            var sp = Sprite.Create(tex, new Rect(0, 0, w, height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, 0f, radius, 0f));
            _cache[k] = sp;
            return sp;
        }

        /// <summary>Round well used behind stat icons.</summary>
        public static Sprite Circle(int size, Color top, Color bottom, Color border, int borderPx)
        {
            size = Mathf.Max(6, size);
            string k = Key("circle", size, 0, top, bottom, border, borderPx);
            if (_cache.TryGetValue(k, out var cached) && cached != null) return cached;

            var tex = NewTex(size, size, $"HUD_Circle_{size}");
            Paint(tex, size, size, size / 2, top, bottom, border, borderPx);
            tex.Apply();

            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _cache[k] = sp;
            return sp;
        }

        /// <summary>Diagonal stripes for the "food raised your ceiling" stretch of a bar.</summary>
        public static Sprite Hatch()
        {
            const string k = "hatch";
            if (_cache.TryGetValue(k, out var cached) && cached != null) return cached;

            const int S = 12;
            var tex = NewTex(S, S, "HUD_Hatch");
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool line = ((x + y) % S) < 4;
                    tex.SetPixel(x, y, line ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            tex.Apply();

            var sp = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
            _cache[k] = sp;
            return sp;
        }

        // ── Internals ─────────────────────────────────────────────────────────
        static Texture2D NewTex(int w, int h, string name) => new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = name,
        };

        /// <summary>
        /// Fills a rounded rectangle. The edge is antialiased by coverage rather than snapped to
        /// whole pixels — a hard-edged circle at 34 px reads as a jagged octagon on screen.
        /// </summary>
        static void Paint(Texture2D tex, int w, int h, int radius,
                          Color top, Color bottom, Color border, int borderPx)
        {
            var clear = new Color(0f, 0f, 0f, 0f);
            float r = Mathf.Max(0.0001f, radius);

            for (int y = 0; y < h; y++)
            {
                float t = h > 1 ? (float)y / (h - 1) : 1f;     // 0 = bottom row
                Color body = Color.Lerp(bottom, top, t);

                for (int x = 0; x < w; x++)
                {
                    // Distance outside the rounded shape: 0 inside, grows past the edge.
                    float cx = Mathf.Clamp(x + 0.5f, r, w - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, h - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));

                    float coverage = Mathf.Clamp01(r - d + 0.5f);
                    if (coverage <= 0f) { tex.SetPixel(x, y, clear); continue; }

                    Color c = (borderPx > 0 && d > r - borderPx) ? border : body;
                    c.a *= coverage;
                    tex.SetPixel(x, y, c);
                }
            }
        }
    }
}