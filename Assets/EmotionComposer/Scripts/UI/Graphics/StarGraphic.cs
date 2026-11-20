using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI.Graphics
{
    /// <summary>星形(5つのとがり)を描く uGUI グラフィック。星の絵がないときの仮の星。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StarGraphic : MaskableGraphic
    {
        [SerializeField, Range(0.2f, 0.8f)] private float innerRatio = 0.48f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float outer = Mathf.Min(r.width, r.height) * 0.5f;
            // 星は上下の重心がずれるので、少し下げて見た目の中心をそろえる
            var c = r.center + new Vector2(0f, -outer * 0.06f);
            MeshShapes.Star(vh, c, outer, outer * innerRatio, 5, 0f, color);
        }
    }
}
