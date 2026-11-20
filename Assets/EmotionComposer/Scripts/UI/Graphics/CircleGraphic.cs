using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI.Graphics
{
    /// <summary>円(塗り/輪)を描く uGUI グラフィック。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CircleGraphic : MaskableGraphic
    {
        [Tooltip("0なら塗りつぶし、0より大きいと輪")]
        [SerializeField] private float ringThickness;
        [SerializeField, Range(8, 128)] private int segments = 48;

        public float RingThickness
        {
            get => ringThickness;
            set { ringThickness = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float rx = r.width * 0.5f, ry = r.height * 0.5f;
            if (ringThickness > 0f)
            {
                float h = ringThickness * 0.5f;
                MeshShapes.EllipseRing(vh, r.center, rx - h, ry - h, ringThickness, color, segments);
            }
            else
            {
                MeshShapes.FilledEllipse(vh, r.center, rx, ry, color, segments);
            }
        }
    }
}
