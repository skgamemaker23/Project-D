using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// A minimal UI graphic component: a quad fill with a VERTICAL or HORIZONTAL
    /// two-colour gradient + an optional thin border around the perimeter. Replaces
    /// the "Image + 1×N sprites" combo for Variant A windows: the same component for
    /// a window background, panels, cards, buttons, and a progress bar's fill. Lives
    /// in Core (used by CoreBaseSkin.SurfaceStyle).
    ///
    /// Attach to a FRESH GameObject: this is a plain Graphic, and UGUI doesn't allow a
    /// second Graphic (Image) on the same object. Usually added via code — through
    /// CoreBaseSkin.SurfaceStyle.Attach(go).
    /// </summary>
    [AddComponentMenu("BuilderSystem/Gradient Image")]
    [RequireComponent(typeof(CanvasRenderer))]
    public class GradientImage : MaskableGraphic
    {
        public enum Direction { Vertical, Horizontal }

        [Tooltip("Vertical: TOP colour. Horizontal: LEFT edge colour.")]
        [SerializeField] Color colorA = Color.white;
        [Tooltip("Vertical: BOTTOM colour. Horizontal: RIGHT edge colour.")]
        [SerializeField] Color colorB = Color.white;
        [SerializeField] Direction direction = Direction.Vertical;

        [Header("Border (borderWidth = 0 → no border)")]
        [SerializeField] Color borderColor = Color.clear;
        [SerializeField, Min(0f)] float borderWidth = 0f;

        public Color ColorA { get => colorA; set { colorA = value; SetVerticesDirty(); } }
        public Color ColorB { get => colorB; set { colorB = value; SetVerticesDirty(); } }
        public Direction GradientDirection { get => direction; set { direction = value; SetVerticesDirty(); } }
        public Color BorderColor { get => borderColor; set { borderColor = value; SetVerticesDirty(); } }
        public float BorderWidth { get => borderWidth; set { borderWidth = Mathf.Max(0f, value); SetVerticesDirty(); } }

        /// <summary>Set everything at once — the usual path from window/skin code.</summary>
        public void Configure(Color a, Color b, Direction dir, Color border, float borderPx)
        {
            colorA = a;
            colorB = b;
            direction = dir;
            borderColor = border;
            borderWidth = Mathf.Max(0f, borderPx);
            SetVerticesDirty();
        }

        /// <summary>A flat fill (no gradient), optionally with a border.</summary>
        public void SetFlat(Color fill, Color border, float borderPx) =>
            Configure(fill, fill, Direction.Vertical, border, borderPx);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0f || r.height <= 0f) return;

            // Graphic.color acts as an overall tint (CanvasGroup/fade animations).
            Color ca = colorA * color;   // top / left edge
            Color cb = colorB * color;   // bottom / right edge

            bool vertical = direction == Direction.Vertical;
            Color cBL = vertical ? cb : ca;
            Color cTL = ca;
            Color cTR = vertical ? ca : cb;
            Color cBR = cb;

            AddQuad(vh, r.xMin, r.yMin, r.xMax, r.yMax, cBL, cTL, cTR, cBR);

            float bw = Mathf.Min(borderWidth, Mathf.Min(r.width, r.height) * 0.5f);
            if (bw > 0f && borderColor.a > 0f)
            {
                Color bc = borderColor * color;
                // Top/bottom span the full width, the sides go between them (avoids
                // double alpha overlap at the corners).
                AddQuad(vh, r.xMin, r.yMax - bw, r.xMax, r.yMax, bc, bc, bc, bc);            // top
                AddQuad(vh, r.xMin, r.yMin, r.xMax, r.yMin + bw, bc, bc, bc, bc);            // bottom
                AddQuad(vh, r.xMin, r.yMin + bw, r.xMin + bw, r.yMax - bw, bc, bc, bc, bc);  // left
                AddQuad(vh, r.xMax - bw, r.yMin + bw, r.xMax, r.yMax - bw, bc, bc, bc, bc);  // right
            }
        }

        static void AddQuad(VertexHelper vh, float xMin, float yMin, float xMax, float yMax,
            Color cBL, Color cTL, Color cTR, Color cBR)
        {
            int i = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;

            v.position = new Vector3(xMin, yMin); v.color = cBL; v.uv0 = new Vector2(0f, 0f); vh.AddVert(v);
            v.position = new Vector3(xMin, yMax); v.color = cTL; v.uv0 = new Vector2(0f, 1f); vh.AddVert(v);
            v.position = new Vector3(xMax, yMax); v.color = cTR; v.uv0 = new Vector2(1f, 1f); vh.AddVert(v);
            v.position = new Vector3(xMax, yMin); v.color = cBR; v.uv0 = new Vector2(1f, 0f); vh.AddVert(v);

            vh.AddTriangle(i + 0, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i + 0);
        }
    }
}