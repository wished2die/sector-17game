using System;
using System.Collections;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal const int SurveyTerrainLongEdge = 1536;
        const int SurveyPreviewEdge = 128;

        /// <summary>A small first paint of the same seeded terrain, not a resampled legacy chart.</summary>
        Texture2D BuildSurveyTerrainPreview()
        {
            var raster = new MapTerrainRaster(world, surveyConfig.WorldMin, surveyConfig.WorldSize, SurveyPreviewEdge, 4);
            while (!raster.Advance(512)) { }
            return raster.Upload("Survey | terrain preview");
        }

        /// <summary>Yields only null. No Unity texture exists before transfer; disposing early drops managed scratch.</summary>
        IEnumerator RefineSurveyTerrain(Action<Texture2D> completed)
        {
            if (completed == null || world == null || !surveyConfig) yield break;
            var owner = world;
            var config = surveyConfig;
            int edge = Mathf.Min(SurveyTerrainLongEdge, Mathf.Max(1, SystemInfo.maxTextureSize));
            var raster = new MapTerrainRaster(owner, config.WorldMin, config.WorldSize, edge, 5);
            // Budget before the one-time texture upload. No sampling or Update runs once complete.
            long began = Stopwatch.GetTimestamp();
            long budget = Math.Max(1, Stopwatch.Frequency * 3 / 1000);
            while (ReferenceEquals(world, owner) && surveyConfig == config && config)
            {
                long start = Stopwatch.GetTimestamp();
                do
                {
                    if (raster.Advance(24))
                    {
                        var texture = raster.Upload("Survey | terrain, north up");
                        try {
                            completed(texture);
                            Debug.Log("Survey terrain ready: " + raster.Width + "x" + raster.Height + ", " + ((Stopwatch.GetTimestamp() - began) * 1000 / Stopwatch.Frequency) + " ms elapsed (frame-sliced)");
                        }
                        catch { Destroy(texture); throw; }
                        yield break;
                    }
                } while (Stopwatch.GetTimestamp() - start < budget);
                yield return null;
            }
        }
    }

    /// <summary>
    /// Terrain-only cartography. Samples the authoritative height/biome fields on a metric survey lattice.
    /// Each output texel independently resolves the game's soil, canopy, shoreline and roof footprints at
    /// its own world position. Watercourses, roads, stations, grid and player markers are never drawn here.
    /// </summary>
    internal sealed class MapTerrainRaster
    {
        struct Control { public float Height, East, North; public Vector4 Biomes; }
        static readonly Color Meadow = new Color(.345f, .429f, .225f);
        static readonly Color Woods = new Color(.17f, .27f, .19f);
        static readonly Color Rock = new Color(.55f, .54f, .49f);
        static readonly Color Roof = new Color(.51f, .48f, .43f);
        static readonly Color Shallows = new Color(.19f, .37f, .40f);
        static readonly Color Deep = new Color(.09f, .22f, .28f);

        readonly ZoneWorld world;
        readonly SketchRegion sketch;
        readonly Vector2 min;
        readonly int w, h, nx, nz;
        readonly float dx, dz, gridX, gridZ;
        readonly Color32[] pixels;
        readonly Control[] controls;
        // Only old, pre-island maps use the hand-drawn coastal polygon. Once per scan line.
        readonly float[] intersections;
        int nCrossings, crossing, control, normal, next;
        internal int Width => w;
        internal int Height => h;

        internal MapTerrainRaster(ZoneWorld world, Vector2 min, Vector2 size, int edge, int stride)
        {
            this.world = world;
            this.min = min;
            sketch = world.Sketch;
            edge = Mathf.Max(1, edge);
            float scale = edge / Mathf.Max(size.x, size.y);
            w = Mathf.Max(1, Mathf.RoundToInt(size.x * scale));
            h = Mathf.Max(1, Mathf.RoundToInt(size.y * scale));
            dx = size.x / w; dz = size.y / h;
            nx = Mathf.Max(2, Mathf.CeilToInt((float)w / stride) + 1);
            nz = Mathf.Max(2, Mathf.CeilToInt((float)h / stride) + 1);
            gridX = size.x / (nx - 1); gridZ = size.y / (nz - 1);
            controls = new Control[nx * nz];
            pixels = new Color32[w * h];
            if (sketch != null && sketch.Island == null && sketch.Coast != null)
                intersections = new float[sketch.Coast.Length];
        }

        /// <summary>Bounded work unit; performs no engine object creation and makes no scene/seed changes.</summary>
        internal bool Advance(int count)
        {
            if (control < controls.Length)
            {
                int limit = Math.Min(controls.Length, control + count);
                for (; control < limit; ++control)
                {
                    int z = control / nx, x = control - z * nx;
                    var p = new Vector2(min.x + x * gridX, min.y + z * gridZ);
                    controls[control] = new Control {
                        Height = world.Height(p.x, p.y),
                        Biomes = sketch != null && sketch.TerrainVersion >= 2 ? sketch.BiomeWeights(p) : default
                    };
                }
                return false;
            }
            if (normal < controls.Length)
            {
                // Shared, continuous normals prevent rectangular seams on steep slopes.
                int limit = Math.Min(controls.Length, normal + count);
                for (; normal < limit; ++normal)
                {
                    int z = normal / nx, x = normal - z * nx;
                    int west = x > 0 ? 1 : 0, east = x + 1 < nx ? 1 : 0;
                    int south = z > 0 ? 1 : 0, north = z + 1 < nz ? 1 : 0;
                    controls[normal].East = (controls[normal + east].Height - controls[normal - west].Height) / ((east + west) * gridX);
                    controls[normal].North = (controls[normal + north * nx].Height - controls[normal - south * nx].Height) / ((north + south) * gridZ);
                }
                return false;
            }
            int end = Math.Min(pixels.Length, next + count);
            while (next < end)
            {
                int y = next / w, x = next - y * w;
                float z = min.y + (y + .5f) * dz;
                if (x == 0) StartCoastRow(z);
                float sz = (y + .5f) * (nz - 1) / h;
                int iz = Mathf.Min((int)sz, nz - 2);
                float fz = sz - iz;
                int row = iz * nx, lastX = Math.Min(w, x + end - next);
                for (; x < lastX; ++x)
                {
                    float sx = (x + .5f) * (nx - 1) / w;
                    int ix = Mathf.Min((int)sx, nx - 2);
                    float fx = sx - ix;
                    var a = controls[row + ix]; var b = controls[row + ix + 1];
                    var c = controls[row + nx + ix]; var d = controls[row + nx + ix + 1];
                    float e0 = Mathf.LerpUnclamped(a.Height, b.Height, fx);
                    float e1 = Mathf.LerpUnclamped(c.Height, d.Height, fx);
                    float elevation = Mathf.LerpUnclamped(e0, e1, fz);
                    float east = Mathf.LerpUnclamped(Mathf.LerpUnclamped(a.East, b.East, fx), Mathf.LerpUnclamped(c.East, d.East, fx), fz);
                    float north = Mathf.LerpUnclamped(Mathf.LerpUnclamped(a.North, b.North, fx), Mathf.LerpUnclamped(c.North, d.North, fx), fz);
                    Vector4 weights = Vector4.LerpUnclamped(Vector4.LerpUnclamped(a.Biomes, b.Biomes, fx),
                        Vector4.LerpUnclamped(c.Biomes, d.Biomes, fx), fz);
                    pixels[next++] = Shade(new Vector2(min.x + (x + .5f) * dx, z), elevation, east, north, weights);
                }
            }
            return next == pixels.Length;
        }

        void StartCoastRow(float z)
        {
            nCrossings = crossing = 0;
            if (intersections == null) return;
            var coast = sketch.Coast;
            for (int i = 1; i < coast.Length; ++i)
            {
                var a = coast[i - 1]; var b = coast[i];
                if ((a.y > z) != (b.y > z)) intersections[nCrossings++] = a.x + (z - a.y) * (b.x - a.x) / (b.y - a.y);
            }
            Array.Sort(intersections, 0, nCrossings);
        }

        float StillWater(Vector2 p)
        {
            // Derive the lake from its source ellipse; do not call Sketch.Water, which includes surface-layer rivers.
            float x = (p.x - sketch.Lake.x) / sketch.LakeRadii.x, z = (p.y - sketch.Lake.y) / sketch.LakeRadii.y;
            float lake = (1 - Mathf.Sqrt(x * x + z * z)) * Mathf.Min(sketch.LakeRadii.x, sketch.LakeRadii.y);
            if (sketch.Island != null) return Mathf.Max(lake, sketch.Island.StandingWater(p));
            while (crossing < nCrossings && p.x >= intersections[crossing]) ++crossing;
            return (crossing & 1) != 0 ? 50 : lake;
        }

        Color32 Shade(Vector2 p, float elevation, float east, float north, Vector4 weights)
        {
            Color ground;
            if (sketch == null) ground = world.SurveyLegacySoil(p);
            else
            {
                float water = StillWater(p);
                if (water >= 0)
                    return (Color32)Color.Lerp(Shallows, Deep, Mathf.SmoothStep(0, 1, water / 95f));
                float forest = sketch.Forest(p);
                if (sketch.TerrainVersion >= 2)
                    ground = Color.Lerp(sketch.ReliefSoil(p, elevation, weights), Woods, .26f * forest);
                else
                    ground = Color.Lerp(Color.Lerp(Meadow, Woods, forest), Rock, sketch.Mountain(p));
                if (world.UrbanPlan != null && world.UrbanPlan.Footprint(p))
                    ground = Color.Lerp(ground, Roof, .78f);
            }
            // Oblique NW cartographic lighting from the actual slope, independent of in-game sun/time.
            float light = Mathf.Clamp(1f + .61f * east - .48f * north, .64f, 1.33f);
            ground.r *= light; ground.g *= light; ground.b *= light; ground.a = 1f;
            return (Color32)ground;
        }

        /// <summary>Single final transfer. Filtered mip chain; CPU texture copy released immediately.</summary>
        internal Texture2D Upload(string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false) {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
                anisoLevel = 1, hideFlags = HideFlags.DontSave
            };
            try
            {
                tex.SetPixelData(pixels, 0);
                tex.Apply(true, true);
                return tex;
            }
            catch { UnityEngine.Object.Destroy(tex); throw; }
        }
    }

    internal sealed partial class ZoneWorld
    {
        // Used only by saves that predate the sketch generator. Same biome field/palette as the world.
        internal Color SurveyLegacySoil(Vector2 p) => SoilColors[BiomeIndex(p.x, p.y)];
    }
}
