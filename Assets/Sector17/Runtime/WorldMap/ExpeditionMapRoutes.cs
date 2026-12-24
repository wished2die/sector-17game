using System.Collections.Generic;
using Sector17.WorldMap;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        /// <summary>Extract immutable world-XZ survey geometry once for this expedition.
        /// No texture sampling, scene traversal, seed generation, or mutation of the transport plans.</summary>
        void BuildSurveyRoutes(out List<MapRoutePath> surface, out List<MapRoutePath> metro)
        {
            surface = new List<MapRoutePath>(128);
            metro = new List<MapRoutePath>(24);
            if (world == null || !surveyConfig) return;

            var land = new SurveyRouteWriter(surface, surveyConfig.WorldMin, surveyConfig.WorldMax);
            var tube = new SurveyRouteWriter(metro, surveyConfig.WorldMin, surveyConfig.WorldMax);
            var region = world.Sketch;
            if (region != null)
            {
                // Water first; roads and bridge decks should visibly cross over the river.
                for (int i = 0; i < region.Rivers.Length; i++)
                    land.Path(region.Rivers[i], new Color32(77, 157, 184, 245),
                        Mathf.Clamp(1.3f + region.RiverWidths[i] * .10f, 1.5f, 4.5f));

                // Only discard genuinely repeated, coincident segments (not junctions).
                var drawnRoads = new HashSet<(Vector2, Vector2)>();
                for (int i = 0; i < region.Roads.Length; i++)
                {
                    bool paved = i < 5 || region.IsPrototypeRoad(i);
                    land.Path(region.Roads[i], paved ? new Color32(205, 211, 210, 242) : new Color32(170, 161, 133, 216),
                        paved ? 2f : 1.35f, seen: drawnRoads);
                }
                var streets = world.UrbanPlan?.Streets;
                if (streets != null)
                    foreach (var st in streets)
                        land.Segment(st.A, st.B, st.Main ? new Color32(198, 205, 204, 239) : new Color32(151, 158, 155, 190),
                            st.Main ? 1.65f : st.Alley ? .75f : 1.05f, drawnRoads);

                foreach (var rail in region.Boundary)
                    land.Path(rail, new Color32(201, 140, 97, 242), 2f);
                foreach (var bridge in region.Crossings) AddSurveyDeck(land, bridge);

                if (BoundedAtlas)
                {
                    var lo = WorldBounds.Min;
                    var hi = WorldBounds.Max;
                    land.Path(new[] { lo, new Vector2(hi.x, lo.y), hi, new Vector2(lo.x, hi.y), lo },
                        new Color32(168, 164, 133, 212), 1.35f);
                }
            }

            // The oldest seed format has neither a transport plan nor metro; do not make up links.
            var network = world.Metro;
            if (network == null || network.Line.Length < 2) return;
            var track = network.Line;
            if (!network.HasSpine)
                tube.Path(track, MetroAtlasInk, 2.45f, true);
            else
            {
                int first = network.SpineFirst, last = network.SpineLast;
                tube.Path(track, MetroAtlasInk, 2.45f, true, 0, first);
                tube.Path(track, MetroAtlasInk, 2.45f, true, last, track.Length - 1);
                // Both services use exactly the same tunnel. Separate their ink in screen pixels,
                // never by offsetting world coordinates or inventing a second physical track.
                tube.Path(track, MetroYellow, 2.35f, true, first, last, 2.15f);
                tube.Path(track, MetroBlue, 2.35f, true, first, last, -2.15f);
            }

            foreach (int id in network.Stops)
            {
                // On the surface draw the entrance, below ground draw the actual rail/platform stop.
                if (world.TryMetroEntry(id, out var entrance))
                    land.Node(FlatPoint(entrance), new Color32(178, 181, 176, 205), 3.2f);
                tube.Node(FlatPoint(network.TrackAt(id)), new Color32(234, 239, 248, 255), 7f);
            }
        }

        static void AddSurveyDeck(SurveyRouteWriter writer, SketchRegion.Crossing c)
        {
            Color32 tint = c.broken ? new Color32(213, 122, 91, 255) : new Color32(229, 208, 164, 255);
            if (c.span == null)
            {
                // Legacy bridges are straight. Their authoring records contain only centre, axis and span.
                var d = c.dir * (c.length * .5f);
                writer.Segment(c.p - d, c.p + d, tint, 2.7f);
                return;
            }

            void Deck(float a, float b)
            {
                if (b <= a) return;
                // Same arc subdivision as BuildWideBridges, including curved road/rail decks.
                int count = Mathf.Max(1, Mathf.CeilToInt((b - a) / 9f));
                var points = new Vector2[count + 1];
                for (int i = 0; i <= count; i++) points[i] = c.span.At(Mathf.Lerp(a, b, (float)i / count));
                writer.Path(points, tint, 2.7f);
            }
            if (!c.broken) Deck(c.span.Low, c.span.High);
            else
            {
                float gap = c.gapHalf > 0 ? c.gapHalf : 3f;
                Deck(c.span.Low, c.midArc - gap);
                Deck(c.midArc + gap, c.span.High);
            }
        }

        /// <summary>Clips whole polylines without drawing a false chord when a route leaves
        /// and subsequently re-enters the map. All temporary buffers are setup-time only.</summary>
        sealed class SurveyRouteWriter
        {
            readonly List<MapRoutePath> routes;
            readonly List<Vector2> run = new List<Vector2>(64);
            readonly Vector2 lo, hi;
            const float Epsilon2 = 1e-8f;

            internal SurveyRouteWriter(List<MapRoutePath> routes, Vector2 lo, Vector2 hi)
            {
                this.routes = routes;
                this.lo = lo;
                this.hi = hi;
            }

            bool Inside(Vector2 p) => p.x >= lo.x && p.x <= hi.x && p.y >= lo.y && p.y <= hi.y;

            internal void Node(Vector2 p, Color32 color, float diameter)
            {
                if (Inside(p)) routes.Add(new MapRoutePath(new[] { p }, color, diameter));
            }

            internal void Segment(Vector2 a, Vector2 b, Color32 color, float width, HashSet<(Vector2, Vector2)> seen = null)
            {
                if (!Clip(ref a, ref b) || !Unique(a, b, seen)) return;
                routes.Add(new MapRoutePath(new[] { a, b }, color, width));
            }

            internal void Path(Vector2[] p, Color32 color, float width, bool glow = false,
                int first = 0, int last = -1, float offsetPixels = 0, HashSet<(Vector2, Vector2)> seen = null)
            {
                if (p == null || p.Length < 2) return;
                if (last < 0) last = p.Length - 1;
                void Flush()
                {
                    if (run.Count > 1) routes.Add(new MapRoutePath(run.ToArray(), color, width, glow, offsetPixels));
                    run.Clear();
                }
                for (int i = first + 1; i <= last; i++)
                {
                    Vector2 a = p[i - 1], b = p[i];
                    if ((b - a).sqrMagnitude <= Epsilon2) continue;
                    if (!Clip(ref a, ref b) || !Unique(a, b, seen)) { Flush(); continue; }
                    if (run.Count != 0 && (a - run[run.Count - 1]).sqrMagnitude > Epsilon2) Flush();
                    if (run.Count == 0) run.Add(a);
                    run.Add(b);
                    if (!Inside(p[i])) Flush();
                }
                Flush();
            }

            static bool Unique(Vector2 a, Vector2 b, HashSet<(Vector2, Vector2)> seen)
                => seen == null || seen.Add(a.x < b.x || (a.x == b.x && a.y <= b.y) ? (a, b) : (b, a));

            bool Clip(ref Vector2 a, ref Vector2 b)
            {
                Vector2 v = b - a;
                if (v.sqrMagnitude <= Epsilon2) return false;
                if (Inside(a) && Inside(b)) return true;
                float from = 0, to = 1;
                if (!Axis(a.x, v.x, lo.x, hi.x, ref from, ref to) ||
                    !Axis(a.y, v.y, lo.y, hi.y, ref from, ref to)) return false;
                b = Vector2.Max(lo, Vector2.Min(hi, a + v * to));
                a = Vector2.Max(lo, Vector2.Min(hi, a + v * from));
                return (b - a).sqrMagnitude > Epsilon2;
            }

            static bool Axis(float p, float v, float min, float max, ref float from, ref float to)
            {
                if (Mathf.Abs(v) < 1e-7f) return p >= min && p <= max;
                float a = (min - p) / v, b = (max - p) / v;
                if (a > b) { float t = a; a = b; b = t; }
                from = Mathf.Max(from, a);
                to = Mathf.Min(to, b);
                return from <= to;
            }
        }
    }
}
