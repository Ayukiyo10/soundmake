using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI.Graphics
{
    /// <summary>上下2色の縦グラデーションを描く uGUI グラフィック(背景用)。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GradientGraphic : MaskableGraphic
    {
        [SerializeField] private Color topColor = Color.black;
        [SerializeField] private Color bottomColor = Color.black;

        public Color TopColor => topColor;
        public Color BottomColor => bottomColor;

        /// <summary>色を変える(値が同じなら再描画しない)。</summary>
        public void SetColors(Color top, Color bottom)
        {
            if (top == topColor && bottom == bottomColor) return;
            topColor = top;
            bottomColor = bottom;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            Color32 top = topColor * color;
            Color32 bottom = bottomColor * color;
            vh.AddVert(new Vector3(r.xMin, r.yMin), bottom, Vector4.zero);
            vh.AddVert(new Vector3(r.xMin, r.yMax), top, Vector4.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMax), top, Vector4.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMin), bottom, Vector4.zero);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
        }
    }
}
