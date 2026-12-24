using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17.WorldMap
{
    /// <summary>A surveyed polyline in world XZ. A single position denotes a station/entrance dot.
    /// The input is never modified. Treat its contents as immutable while this path is in use.</summary>
    public sealed class MapRoutePath
    {
        public Vector2[] Points { get; }
        public Color32 Color { get; }
        public float Width { get; }
        public bool Glow { get; }
        /// <summary>Signed perpendicular presentation offset in screen pixels. Nodes always remain centred.</summary>
        public float OffsetPixels { get; }

        public MapRoutePath(Vector2[] points, Color32 color, float width, bool glow = false, float offsetPixels = 0f)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            if (!Finite(width) || width <= 0f) throw new ArgumentOutOfRangeException(nameof(width));
            if (!Finite(offsetPixels)) throw new ArgumentOutOfRangeException(nameof(offsetPixels));
            int n = 0;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 p = points[i];
                if (!Finite(p.x) || !Finite(p.y)) throw new ArgumentException("Non-finite route coordinate.", nameof(points));
                if (i == 0 || !p.Equals(points[i - 1])) n++;
            }
            if (n != points.Length)
            {
                var compact = new Vector2[n];
                for (int i = 0, j = 0; i < points.Length; i++)
                    if (i == 0 || !points[i].Equals(points[i - 1])) compact[j++] = points[i];
                points = compact;
            }
            Points = points; Color = color; Width = width; Glow = glow; OffsetPixels = offsetPixels;
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }

    /// <summary>Renders the original route vertices, never a bitmap or a shortcut spline.
    /// All diameters and the AA feather stay in physical screen pixels. Meshes are rebuilt only on
    /// data, layout, canvas scale, or zoom changes; panning moves the parent RectTransform for free.</summary>
    [RequireComponent(typeof(RectMask2D))]
    public sealed class MapSplineRenderer : MaskableGraphic
    {
        // Leave headroom below VertexHelper.FillMesh's strict 65,000 vertex limit.
        const int VertexBudget = 60000;
        const int HalfSteps = 8, FullSteps = HalfSteps * 2;
        static readonly Vector2[] circle = MakeCircle();
        readonly List<Part> parts = new List<Part>();
        readonly List<MapSplinePage> pages = new List<MapSplinePage>(2);
        WorldMapConfig config;
        float zoom = 1f, scaleFactor = 1f;
        int batches, pageBudget;

        public int PathCount { get; private set; }
        public int SegmentCount { get; private set; }
        public int NodeCount { get; private set; }
        public int BatchCount => batches;
        /// <summary>Actual uploaded vertex count, after the next Canvas geometry pass.</summary>
        public int GeometryVertexCount
        {
            get { int sum = 0; for (int i = 0; i < batches; i++) sum += pages[i].VertexCount; return sum; }
        }

        struct Part
        {
            public MapRoutePath path;
            public int start, end; // half-open segment indices; nodes use [0,1).
        }

        /// <summary>Replace data atomically. Inactive overflow pages are pooled for reuse.</summary>
        public void Configure(WorldMapConfig config, IReadOnlyList<MapRoutePath> paths)
        {
            this.config = config;
            Canvas currentCanvas = canvas;
            scaleFactor = currentCanvas != null ? Mathf.Max(.001f, currentCanvas.scaleFactor) : 1f;
            raycastTarget = false;
            parts.Clear(); batches = pageBudget = PathCount = SegmentCount = NodeCount = 0;
            if (config != null && paths != null)
            {
                for (int k = 0; k < paths.Count; k++)
                {
                    MapRoutePath p = paths[k];
                    if (p == null || p.Points.Length == 0) continue;
                    PathCount++;
                    int segments = p.Points.Length - 1;
                    if (segments == 0) NodeCount++; else SegmentCount += segments;
                    int first = 0, count = Math.Max(1, segments);
                    bool closed = segments > 2 && p.Points[0].Equals(p.Points[segments]);
                    for (int i = 0; i < count; i++)
                    {
                        // Each radial sample uses three rings; nodes have an extra ring for the inset centre.
                        int needed = segments == 0 ? 1 + (FullSteps + 1) * 4 : 12;
                        if (segments > 0 && !closed)
                        {
                            const int cap = 1 + (HalfSteps + 1) * 3;
                            if (i == 0) needed += cap;
                            if (i == segments - 1) needed += cap;
                        }
                        if (batches == 0 || pageBudget + needed > VertexBudget)
                        {
                            if (first < i) AddPart(p, first, i);
                            StartPage();
                            first = i;
                        }
                        pageBudget += needed;
                    }
                    AddPart(p, first, count);
                }
            }
            for (int i = 0; i < pages.Count; i++)
            {
                bool active = i < batches;
                if (pages[i].gameObject.activeSelf != active) pages[i].gameObject.SetActive(active);
                if (active) pages[i].SetVerticesDirty();
            }
        }

        /// <summary>Pass the actual uniform scale of the map content, not a scroll-wheel delta.</summary>
        public void SetZoom(float zoom)
        {
            if (float.IsNaN(zoom) || float.IsInfinity(zoom)) return;
            zoom = Mathf.Max(.001f, zoom);
            if (Mathf.Approximately(this.zoom, zoom)) return;
            this.zoom = zoom;
            DirtyPages();
        }

        void LateUpdate()
        {
            Canvas c = canvas;
            float s = c != null ? Mathf.Max(.001f, c.scaleFactor) : 1f;
            if (Mathf.Approximately(scaleFactor, s)) return;
            scaleFactor = s;
            DirtyPages();
        }

        void DirtyPages()
        {
            for (int i = 0; i < batches; i++) pages[i].SetVerticesDirty();
        }

        void AddPart(MapRoutePath p, int start, int end)
        {
            parts.Add(new Part { path = p, start = start, end = end });
            pages[batches - 1].EndPart = parts.Count;
        }

        void StartPage()
        {
            if (batches == pages.Count)
            {
                var go = new GameObject("Vector page " + (batches + 1), typeof(RectTransform), typeof(CanvasRenderer));
                go.layer = gameObject.layer;
                var r = (RectTransform)go.transform;
                r.SetParent(rectTransform, false);
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
                r.pivot = rectTransform.pivot; r.offsetMin = r.offsetMax = Vector2.zero;
                var page = go.AddComponent<MapSplinePage>();
                page.raycastTarget = false; page.Owner = this;
                pages.Add(page);
            }
            pages[batches].StartPart = pages[batches].EndPart = parts.Count;
            batches++; pageBudget = 0;
        }

        // All geometry lives in child graphics: both the map boundary mask on this object and the
        // ancestor viewport RectMask2D then clip every page, including paths extending outside the world.
        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();

        internal void PopulatePage(VertexHelper vh, Rect rect, int start, int end)
        {
            vh.Clear();
            if (config == null || rect.width <= 0 || rect.height <= 0) return;
            Vector2 min = config.WorldMin, size = config.WorldSize;
            if (size.x <= 0 || size.y <= 0) return;
            Vector2 mapping = new Vector2(rect.width / size.x, rect.height / size.y);
            float pixel = 1f / (scaleFactor * zoom);
            for (int k = start; k < end; k++)
            {
                Part part = parts[k]; MapRoutePath path = part.path; Vector2[] points = path.Points;
                float core = Mathf.Max(.05f, path.Width * .5f - .5f) * pixel;
                float edge = core + pixel;
                float halo = path.Glow ? edge + 2.4f * pixel : edge;
                Color32 c = path.Color, mid = WithAlpha(c, path.Glow ? .27f : 0f), clear = WithAlpha(c, 0f);
                if (points.Length == 1)
                {
                    Disc(vh, rect.min + Vector2.Scale(points[0] - min, mapping), Vector2.right,
                        core, edge, halo, c, mid, clear, true);
                    continue;
                }
                bool closed = points.Length > 3 && points[0].Equals(points[points.Length - 1]);
                for (int i = part.start; i < part.end; i++)
                {
                    Vector2 a = rect.min + Vector2.Scale(points[i] - min, mapping);
                    Vector2 b = rect.min + Vector2.Scale(points[i + 1] - min, mapping);
                    Vector2 dir = Unit(Vector2.Scale(points[i + 1] - points[i], mapping));
                    if (dir == Vector2.zero) continue;
                    Vector2 n = Perp(dir), na = n, nb = n;
                    if (i > 0 || closed)
                    {
                        int prev = i > 0 ? i - 1 : points.Length - 2;
                        na = Join(Perp(Unit(Vector2.Scale(points[i] - points[prev], mapping))), n);
                    }
                    if (i + 2 < points.Length || closed)
                    {
                        int next = i + 2 < points.Length ? i + 2 : 1;
                        nb = Join(n, Perp(Unit(Vector2.Scale(points[next] - points[i + 1], mapping))));
                    }
                    float offset = path.OffsetPixels * pixel;
                    a += na * offset; b += nb * offset;
                    int v = vh.currentVertCount;
                    Slice(vh, a, na, core, edge, halo, c, mid, clear);
                    Slice(vh, b, nb, core, edge, halo, c, mid, clear);
                    for (int j = 0; j < 5; j++) Quad(vh, v + j, v + j + 1, v + j + 7, v + j + 6);
                    if (!closed && i == 0) Disc(vh, a, n, core, edge, halo, c, mid, clear, false);
                    if (!closed && i == points.Length - 2) Disc(vh, b, -n, core, edge, halo, c, mid, clear, false);
                }
            }
        }

        static Vector2 Unit(Vector2 v)
        {
            float m = v.magnitude;
            return m > 1e-10f ? v / m : Vector2.zero;
        }
        static Vector2 Perp(Vector2 v) => new Vector2(-v.y, v.x);
        static Vector2 Join(Vector2 a, Vector2 b)
        {
            Vector2 v = Unit(a + b);
            // Bound miters at tight turns. Both neighbouring spans share precisely the same join,
            // even when a page boundary splits a route.
            return v == Vector2.zero ? b : v / Mathf.Max(.45f, Vector2.Dot(v, b));
        }
        static Color32 WithAlpha(Color32 c, float alpha)
        {
            c.a = (byte)Mathf.RoundToInt(c.a * alpha);
            return c;
        }
        static void V(VertexHelper vh, Vector2 p, Color32 c) => vh.AddVert(p, c, Vector2.zero);
        static void Quad(VertexHelper vh, int a, int b, int c, int d)
        {
            vh.AddTriangle(a, b, c); vh.AddTriangle(a, c, d);
        }
        static void Slice(VertexHelper vh, Vector2 p, Vector2 n, float core, float edge, float halo,
            Color32 c, Color32 mid, Color32 clear)
        {
            V(vh, p - n * halo, clear); V(vh, p - n * edge, mid); V(vh, p - n * core, c);
            V(vh, p + n * core, c); V(vh, p + n * edge, mid); V(vh, p + n * halo, clear);
        }
        static Vector2[] MakeCircle()
        {
            var result = new Vector2[FullSteps + 1];
            for (int i = 0; i < FullSteps; i++)
            {
                float a = i * (Mathf.PI / HalfSteps);
                result[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            result[HalfSteps] = Vector2.left; result[FullSteps] = result[0];
            return result;
        }
        // Caps share the same AA/halo profile as the ribbon. Stations add a dark inset, making
        // entrances readable on top of a line even when their colour matches the route.
        static void Disc(VertexHelper vh, Vector2 p, Vector2 axis, float core, float edge, float halo,
            Color32 c, Color32 mid, Color32 clear, bool node)
        {
            int steps = node ? FullSteps : HalfSteps, rings = node ? 4 : 3;
            int center = vh.currentVertCount;
            Color32 inset = new Color32((byte)(c.r / 4), (byte)(c.g / 4), (byte)(c.b / 4), c.a);
            V(vh, p, node ? inset : c);
            Vector2 left = Perp(axis);
            for (int i = 0; i <= steps; i++)
            {
                Vector2 d = axis * circle[i].x + left * circle[i].y;
                int v = vh.currentVertCount;
                if (node) V(vh, p + d * (core * .48f), inset);
                V(vh, p + d * core, c); V(vh, p + d * edge, mid); V(vh, p + d * halo, clear);
                if (i == 0) continue;
                int last = v - rings;
                vh.AddTriangle(center, last, v);
                for (int j = 0; j < rings - 1; j++) Quad(vh, last + j, last + j + 1, v + j + 1, v + j);
            }
        }
    }

    // Runtime-only geometry page, never a prefab or a serialized component. Kept in this assembly
    // so callers configure one map graphic, rather than managing the UI mesh index-format limit.
    [AddComponentMenu("")]
    internal sealed class MapSplinePage : MaskableGraphic
    {
        internal MapSplineRenderer Owner;
        internal int StartPart, EndPart, VertexCount;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            if (Owner == null) vh.Clear();
            else Owner.PopulatePage(vh, rectTransform.rect, StartPart, EndPart);
            VertexCount = vh.currentVertCount;
        }
    }
}
