using System.Collections.Generic;
using EmotionComposer.Emotion;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI.Graphics
{
    /// <summary>
    /// SAMの考え方に沿った独自ピクトグラムをコードで描く。
    /// 形は「丸い頭+台形の体」。
    /// ・Valence  : 口の形(への字 → 笑顔)
    /// ・Arousal  : 体の中の星の大きさ(小 → 大)と目の大きさ
    /// ・Dominance: キャラクター全体の大きさ(小 → 大)
    /// level は 0(左端・回答値1)〜1(右端・回答値9)。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SamPictogramGraphic : MaskableGraphic
    {
        [SerializeField] private SamAxis axis = SamAxis.Valence;
        [SerializeField, Range(0f, 1f)] private float level = 0.5f;

        [Header("形の調整")]
        [Tooltip("線の太さ(図形サイズに対する割合)")]
        [SerializeField] private float lineWidthRatio = 0.035f;
        [Tooltip("塗りの不透明度(線に対する割合)")]
        [SerializeField, Range(0f, 1f)] private float fillAlpha = 0.28f;
        [Tooltip("Dominance以外のときの全体サイズ")]
        [SerializeField] private float defaultFigureScale = 0.86f;
        [Tooltip("Dominanceの最小/最大サイズ")]
        [SerializeField] private Vector2 dominanceScaleRange = new Vector2(0.42f, 1f);
        [Tooltip("Arousalの星の大きさ(体に対する割合)の最小/最大")]
        [SerializeField] private Vector2 arousalStarRange = new Vector2(0.03f, 0.17f);

        private static readonly List<Vector2> MouthPoints = new List<Vector2>(16);
        private static readonly List<Vector2> BodyPoints = new List<Vector2>(4);

        public SamAxis Axis => axis;
        public float Level => level;

        public void Set(SamAxis newAxis, float newLevel, Color newColor)
        {
            axis = newAxis;
            level = Mathf.Clamp01(newLevel);
            color = newColor;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float s = Mathf.Min(r.width, r.height);
            if (s <= 0f) return;

            Color32 line = color;
            Color fillC = color;
            fillC.a *= fillAlpha;
            Color32 fill = fillC;

            float scale = axis == SamAxis.Dominance
                ? Mathf.Lerp(dominanceScaleRange.x, dominanceScaleRange.y, level)
                : defaultFigureScale;
            float u = s * scale;                      // キャラクターの高さ
            float baseY = r.center.y - s * 0.5f + s * 0.03f; // 足元(下揃え)
            float cx = r.center.x;
            float lw = Mathf.Max(1.5f, s * lineWidthRatio * Mathf.Lerp(0.8f, 1f, scale));

            // 体(台形。頭の下に置く)
            float bodyH = u * 0.58f;
            float baseHalf = u * 0.31f, topHalf = u * 0.05f;
            BodyPoints.Clear();
            BodyPoints.Add(new Vector2(cx - baseHalf, baseY));
            BodyPoints.Add(new Vector2(cx + baseHalf, baseY));
            BodyPoints.Add(new Vector2(cx + topHalf, baseY + bodyH));
            BodyPoints.Add(new Vector2(cx - topHalf, baseY + bodyH));
            MeshShapes.FilledConvexPolygon(vh, BodyPoints, fill);
            MeshShapes.ClosedPolyline(vh, BodyPoints, lw, line);
            var bodyC = new Vector2(cx, baseY + bodyH * 0.34f); // 星を置く位置(台形の重心付近)

            // 頭(Valenceは表情を見せるため少し大きく)
            float headR = u * (axis == SamAxis.Valence ? 0.23f : 0.2f);
            var headC = new Vector2(cx, baseY + bodyH + headR * 0.8f);
            MeshShapes.FilledEllipse(vh, headC, headR, headR, fill);
            MeshShapes.EllipseRing(vh, headC, headR, headR, lw, line);

            // 目(Arousalでは高いほど大きく見開く)
            float eyeR = headR * 0.12f * (axis == SamAxis.Arousal ? Mathf.Lerp(0.7f, 1.5f, level) : 1f);
            float eyeDx = headR * 0.38f, eyeY = headC.y + headR * 0.12f;
            MeshShapes.FilledEllipse(vh, new Vector2(cx - eyeDx, eyeY), eyeR, eyeR, line, 16);
            MeshShapes.FilledEllipse(vh, new Vector2(cx + eyeDx, eyeY), eyeR, eyeR, line, 16);

            // 口(Valenceは -1:への字 〜 +1:笑顔、他の軸はまっすぐ寄り)
            float curve = axis == SamAxis.Valence ? level * 2f - 1f : 0.15f;
            float mouthW = headR * 0.5f;
            float mouthY = headC.y - headR * 0.38f;
            const int mouthSegs = 10;
            MouthPoints.Clear();
            for (int i = 0; i <= mouthSegs; i++)
            {
                float t = (float)i / mouthSegs * 2f - 1f; // -1〜1
                float y = mouthY + curve * headR * 0.28f * (t * t - 0.5f);
                MouthPoints.Add(new Vector2(cx + t * mouthW, y));
            }
            MeshShapes.Polyline(vh, MouthPoints, lw * 0.9f, line);

            // Arousal: 体の中の星
            if (axis == SamAxis.Arousal)
            {
                float starR = u * Mathf.Lerp(arousalStarRange.x, arousalStarRange.y, level);
                MeshShapes.Star(vh, bodyC, starR, starR * 0.45f, 8, 0f, line);
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif
    }
}
