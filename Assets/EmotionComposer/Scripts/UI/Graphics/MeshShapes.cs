using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI.Graphics
{
    /// <summary>
    /// uGUI の VertexHelper に図形を描き込むヘルパー。
    /// 画像素材を使わずに丸・輪・星・線などをコードで生成する。
    /// </summary>
    public static class MeshShapes
    {
        private static readonly List<Vector2> TempOuter = new List<Vector2>(128);
        private static readonly List<Vector2> TempInner = new List<Vector2>(128);

        private static int AddVert(VertexHelper vh, Vector2 p, Color32 c)
        {
            vh.AddVert(new Vector3(p.x, p.y, 0f), c, Vector4.zero);
            return vh.currentVertCount - 1;
        }

        /// <summary>塗りつぶした楕円</summary>
        public static void FilledEllipse(VertexHelper vh, Vector2 center, float rx, float ry, Color32 color, int segments = 48)
        {
            if (rx <= 0f || ry <= 0f) return;
            int c = AddVert(vh, center, color);
            int first = vh.currentVertCount;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                AddVert(vh, center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry), color);
            }
            for (int i = 0; i < segments; i++)
            {
                vh.AddTriangle(c, first + i, first + (i + 1) % segments);
            }
        }

        /// <summary>楕円の輪(太さ thickness)</summary>
        public static void EllipseRing(VertexHelper vh, Vector2 center, float rx, float ry, float thickness, Color32 color, int segments = 48)
        {
            if (rx <= 0f || ry <= 0f || thickness <= 0f) return;
            float h = thickness * 0.5f;
            int first = vh.currentVertCount;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                AddVert(vh, center + new Vector2(dir.x * (rx + h), dir.y * (ry + h)), color);
                AddVert(vh, center + new Vector2(dir.x * Mathf.Max(0f, rx - h), dir.y * Mathf.Max(0f, ry - h)), color);
            }
            for (int i = 0; i < segments; i++)
            {
                int o0 = first + i * 2, i0 = o0 + 1;
                int o1 = first + ((i + 1) % segments) * 2, i1 = o1 + 1;
                vh.AddTriangle(o0, o1, i1);
                vh.AddTriangle(o0, i1, i0);
            }
        }

        /// <summary>星形(points 個のとがり)</summary>
        public static void Star(VertexHelper vh, Vector2 center, float outer, float inner, int points, float rotation, Color32 color)
        {
            if (outer <= 0f || points < 2) return;
            int c = AddVert(vh, center, color);
            int first = vh.currentVertCount;
            int n = points * 2;
            for (int i = 0; i < n; i++)
            {
                float r = (i % 2 == 0) ? outer : inner;
                float a = rotation + i * Mathf.PI / points + Mathf.PI * 0.5f;
                AddVert(vh, center + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r), color);
            }
            for (int i = 0; i < n; i++)
            {
                vh.AddTriangle(c, first + i, first + (i + 1) % n);
            }
        }

        /// <summary>太さのある折れ線(線分ごとに四角形+つなぎ目に丸)</summary>
        public static void Polyline(VertexHelper vh, IList<Vector2> points, float thickness, Color32 color)
        {
            float h = thickness * 0.5f;
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 a = points[i], b = points[i + 1];
                Vector2 d = b - a;
                if (d.sqrMagnitude < 1e-6f) continue;
                Vector2 n = new Vector2(-d.y, d.x).normalized * h;
                int v0 = AddVert(vh, a + n, color);
                int v1 = AddVert(vh, b + n, color);
                int v2 = AddVert(vh, b - n, color);
                int v3 = AddVert(vh, a - n, color);
                vh.AddTriangle(v0, v1, v2);
                vh.AddTriangle(v0, v2, v3);
            }
            // 端とつなぎ目を丸くする
            for (int i = 0; i < points.Count; i++)
            {
                FilledEllipse(vh, points[i], h, h, color, 12);
            }
        }

        /// <summary>凸多角形(塗り)</summary>
        public static void FilledConvexPolygon(VertexHelper vh, IList<Vector2> points, Color32 color)
        {
            if (points.Count < 3) return;
            int first = vh.currentVertCount;
            for (int i = 0; i < points.Count; i++) AddVert(vh, points[i], color);
            for (int i = 1; i < points.Count - 1; i++) vh.AddTriangle(first, first + i, first + i + 1);
        }

        /// <summary>閉じた折れ線(多角形の輪郭)</summary>
        public static void ClosedPolyline(VertexHelper vh, IList<Vector2> points, float thickness, Color32 color)
        {
            if (points.Count < 2) return;
            TempOuter.Clear();
            for (int i = 0; i < points.Count; i++) TempOuter.Add(points[i]);
            TempOuter.Add(points[0]);
            Polyline(vh, TempOuter, thickness, color);
        }

        /// <summary>半円(中心から startDeg 方向に180度)</summary>
        public static void HalfDisc(VertexHelper vh, Vector2 center, float radius, float startDeg, Color32 color, int segments = 16)
        {
            if (radius <= 0f) return;
            int c = AddVert(vh, center, color);
            int first = vh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float a = (startDeg + 180f * i / segments) * Mathf.Deg2Rad;
                AddVert(vh, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, color);
            }
            for (int i = 0; i < segments; i++) vh.AddTriangle(c, first + i, first + i + 1);
        }

        /// <summary>角丸四角形の外周点を作る</summary>
        public static void RoundedRectPoints(List<Vector2> result, Rect r, float radius, int cornerSegments)
        {
            result.Clear();
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
            cornerSegments = Mathf.Max(1, cornerSegments);
            // 右上→左上→左下→右下 の順(反時計回り)
            AddCorner(result, new Vector2(r.xMax - radius, r.yMax - radius), radius, 0f, cornerSegments);
            AddCorner(result, new Vector2(r.xMin + radius, r.yMax - radius), radius, 90f, cornerSegments);
            AddCorner(result, new Vector2(r.xMin + radius, r.yMin + radius), radius, 180f, cornerSegments);
            AddCorner(result, new Vector2(r.xMax - radius, r.yMin + radius), radius, 270f, cornerSegments);
        }

        private static void AddCorner(List<Vector2> result, Vector2 c, float radius, float startDeg, int segs)
        {
            for (int i = 0; i <= segs; i++)
            {
                float a = (startDeg + 90f * i / segs) * Mathf.Deg2Rad;
                result.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }

        /// <summary>角丸四角形(塗り)</summary>
        public static void FilledRoundedRect(VertexHelper vh, Rect r, float radius, Color32 color, int cornerSegments = 6)
        {
            RoundedRectPoints(TempOuter, r, radius, cornerSegments);
            int c = AddVert(vh, r.center, color);
            int first = vh.currentVertCount;
            for (int i = 0; i < TempOuter.Count; i++) AddVert(vh, TempOuter[i], color);
            int n = TempOuter.Count;
            for (int i = 0; i < n; i++) vh.AddTriangle(c, first + i, first + (i + 1) % n);
        }

        /// <summary>角丸四角形(枠線のみ)</summary>
        public static void RoundedRectBorder(VertexHelper vh, Rect r, float radius, float border, Color32 color, int cornerSegments = 6)
        {
            RoundedRectPoints(TempOuter, r, radius, cornerSegments);
            var inner = new Rect(r.x + border, r.y + border, Mathf.Max(0f, r.width - border * 2f), Mathf.Max(0f, r.height - border * 2f));
            RoundedRectPoints(TempInner, inner, Mathf.Max(0f, radius - border), cornerSegments);
            int first = vh.currentVertCount;
            int n = TempOuter.Count;
            for (int i = 0; i < n; i++)
            {
                AddVert(vh, TempOuter[i], color);
                AddVert(vh, TempInner[i], color);
            }
            for (int i = 0; i < n; i++)
            {
                int o0 = first + i * 2, i0 = o0 + 1;
                int o1 = first + ((i + 1) % n) * 2, i1 = o1 + 1;
                vh.AddTriangle(o0, o1, i1);
                vh.AddTriangle(o0, i1, i0);
            }
        }
    }
}
