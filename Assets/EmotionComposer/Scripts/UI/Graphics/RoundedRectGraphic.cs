using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI.Graphics
{
    /// <summary>角丸四角形を描く uGUI グラフィック(画像不要)。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoundedRectGraphic : MaskableGraphic
    {
        [SerializeField] private float radius = 16f;
        [Tooltip("0なら塗りつぶし、0より大きいと枠線のみ")]
        [SerializeField] private float borderWidth;
        [SerializeField, Range(1, 16)] private int cornerSegments = 6;

        public float Radius
        {
            get => radius;
            set { radius = value; SetVerticesDirty(); }
        }

        public float BorderWidth
        {
            get => borderWidth;
            set { borderWidth = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0f || r.height <= 0f) return;
            if (borderWidth > 0f) MeshShapes.RoundedRectBorder(vh, r, radius, borderWidth, color, cornerSegments);
            else MeshShapes.FilledRoundedRect(vh, r, radius, color, cornerSegments);
        }
    }
}
