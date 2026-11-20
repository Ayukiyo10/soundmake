using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI.Graphics
{
    /// <summary>
    /// 音符バーの「たまった部分」を描く。
    /// 回答ごとの色を区切りの中心に置き、その間をなめらかにグラデーションでつなぐ。
    /// 両端は丸い(カプセル形)。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NoteBarGraphic : MaskableGraphic
    {
        [Tooltip("全体の区切り数(質問数)")]
        [SerializeField] private int segmentCount = 9;
        [Tooltip("たまっている割合(0〜1)")]
        [SerializeField, Range(0f, 1f)] private float fill;

        private readonly List<Color> _colors = new List<Color>(16);
        private static readonly List<float> SampleXs = new List<float>(32);

        public float Fill => fill;

        public void SetSegmentCount(int count)
        {
            segmentCount = Mathf.Max(1, count);
            SetVerticesDirty();
        }

        /// <summary>回答済みの色を差し替える(先頭から順に区切り0,1,2…)</summary>
        public void SetColors(IReadOnlyList<Color> colors)
        {
            _colors.Clear();
            for (int i = 0; i < colors.Count; i++) _colors.Add(colors[i]);
            SetVerticesDirty();
        }

        public void SetFill(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, fill)) return;
            fill = value;
            SetVerticesDirty();
        }

        /// <summary>バー上の x 位置での色(区切りの中心どうしを線形補間)</summary>
        private Color ColorAt(float x, float segW)
        {
            if (_colors.Count == 0) return color;
            float t = x / segW - 0.5f; // 区切り中心のインデックス空間
            if (t <= 0f) return _colors[0] * color;
            int i = Mathf.FloorToInt(t);
            if (i >= _colors.Count - 1) return _colors[_colors.Count - 1] * color;
            return Color.Lerp(_colors[i], _colors[i + 1], t - i) * color;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float h = r.height, rad = h * 0.5f;
            float fillW = r.width * fill;
            if (fillW <= 0.5f || h <= 0f) return;

            float segW = r.width / Mathf.Max(1, segmentCount);
            // 短いときは丸が潰れないよう半径を縮める
            float capR = Mathf.Min(rad, fillW * 0.5f);
            float x0 = capR, x1 = fillW - capR; // ローカル(左端=0)での胴体部分
            float yTop = r.center.y + rad, yBot = r.center.y - rad;
            float capScaleY = rad; // 縦の半径は常にバーの高さの半分

            // 胴体の分割位置(区切りの中心で色が切り替わるように)
            SampleXs.Clear();
            SampleXs.Add(x0);
            for (int i = 0; i < segmentCount; i++)
            {
                float cx = (i + 0.5f) * segW;
                if (cx > x0 && cx < x1) SampleXs.Add(cx);
            }
            SampleXs.Add(Mathf.Max(x0, x1));

            for (int i = 0; i < SampleXs.Count - 1; i++)
            {
                float a = SampleXs[i], b = SampleXs[i + 1];
                if (b - a <= 0.01f) continue;
                Color ca = ColorAt(a, segW), cb = ColorAt(b, segW);
                int v = vh.currentVertCount;
                vh.AddVert(new Vector3(r.xMin + a, yBot), ca, Vector4.zero);
                vh.AddVert(new Vector3(r.xMin + a, yTop), ca, Vector4.zero);
                vh.AddVert(new Vector3(r.xMin + b, yTop), cb, Vector4.zero);
                vh.AddVert(new Vector3(r.xMin + b, yBot), cb, Vector4.zero);
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v, v + 2, v + 3);
            }

            // 両端の丸(横半径 capR、縦半径 rad の半楕円)
            AddCap(vh, new Vector2(r.xMin + x0, r.center.y), capR, capScaleY, 90f, ColorAt(x0, segW));
            AddCap(vh, new Vector2(r.xMin + Mathf.Max(x0, x1), r.center.y), capR, capScaleY, -90f, ColorAt(Mathf.Max(x0, x1), segW));
        }

        private static void AddCap(VertexHelper vh, Vector2 c, float rx, float ry, float startDeg, Color32 col)
        {
            const int segs = 14;
            int center = vh.currentVertCount;
            vh.AddVert(new Vector3(c.x, c.y), col, Vector4.zero);
            for (int i = 0; i <= segs; i++)
            {
                float a = (startDeg + 180f * i / segs) * Mathf.Deg2Rad;
                vh.AddVert(new Vector3(c.x + Mathf.Cos(a) * rx, c.y + Mathf.Sin(a) * ry), col, Vector4.zero);
            }
            for (int i = 0; i < segs; i++) vh.AddTriangle(center, center + 1 + i, center + 2 + i);
        }
    }
}
