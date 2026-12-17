using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Draws lines inside a UI rectangle, for charts. Points are given in normalised coordinates
    /// (0,0 = bottom-left, 1,1 = top-right of the rectangle), so the chart scales with the layout.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PolylineGraphic : MaskableGraphic
    {
        private readonly List<Line> _lines = new List<Line>();

        public void ClearLines()
        {
            _lines.Clear();
            SetVerticesDirty();
        }

        public void AddLine(IReadOnlyList<Vector2> normalisedPoints, Color lineColor, float thickness)
        {
            var points = new Vector2[normalisedPoints.Count];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = normalisedPoints[i];
            }

            _lines.Add(new Line(points, lineColor, thickness));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            Rect rect = GetPixelAdjustedRect();
            foreach (Line line in _lines)
            {
                for (int i = 1; i < line.Points.Length; i++)
                {
                    Vector2 from = ToLocal(rect, line.Points[i - 1]);
                    Vector2 to = ToLocal(rect, line.Points[i]);
                    AddSegment(vertexHelper, from, to, line.Thickness, line.Color);
                }
            }
        }

        private static Vector2 ToLocal(Rect rect, Vector2 normalised) =>
            new Vector2(rect.xMin + (normalised.x * rect.width), rect.yMin + (normalised.y * rect.height));

        private static void AddSegment(VertexHelper vertexHelper, Vector2 from, Vector2 to, float thickness, Color32 segmentColor)
        {
            Vector2 direction = to - from;
            if (direction.sqrMagnitude < 1e-6f)
            {
                return;
            }

            // Extend each end by half the thickness so consecutive segments overlap instead of leaving notches.
            direction.Normalize();
            Vector2 normal = new Vector2(-direction.y, direction.x) * (thickness * 0.5f);
            Vector2 extension = direction * (thickness * 0.5f);
            from -= extension;
            to += extension;

            int start = vertexHelper.currentVertCount;
            vertexHelper.AddVert(from - normal, segmentColor, Vector2.zero);
            vertexHelper.AddVert(from + normal, segmentColor, Vector2.zero);
            vertexHelper.AddVert(to + normal, segmentColor, Vector2.zero);
            vertexHelper.AddVert(to - normal, segmentColor, Vector2.zero);
            vertexHelper.AddTriangle(start, start + 1, start + 2);
            vertexHelper.AddTriangle(start, start + 2, start + 3);
        }

        private readonly struct Line
        {
            public Line(Vector2[] points, Color color, float thickness)
            {
                Points = points;
                Color = color;
                Thickness = thickness;
            }

            public Vector2[] Points { get; }

            public Color Color { get; }

            public float Thickness { get; }
        }
    }
}
