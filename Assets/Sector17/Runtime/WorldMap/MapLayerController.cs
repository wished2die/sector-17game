using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17.WorldMap
{
    /// <summary>The selected cartographic view, independent of fog, pins and the player's position.</summary>
    public enum MapViewMode { Surface, Metro, Combined }

    /// <summary>Composes terrain and vector groups below a shared exploration mask. No idle animation work.</summary>
    [DisallowMultipleComponent]
    public sealed class MapLayerController : MonoBehaviour
    {
        const float Duration = .24f;
        static readonly int MetroAmount = Shader.PropertyToID("_MetroAmount");
        static readonly MapRoutePath[] NoRoutes = Array.Empty<MapRoutePath>();
        WorldMapConfig config;
        RawImage terrain;
        Material terrainMaterial;
        CanvasGroup surfaceGroup, metroGroup;
        Vector3 start, goal;
        float elapsed;

        public event Action<MapViewMode> ModeChanged;
        public MapViewMode Mode { get; private set; }
        public MapSplineRenderer SurfaceRenderer { get; private set; }
        public MapSplineRenderer MetroRenderer { get; private set; }
        public float SurfaceAlpha => surfaceGroup ? surfaceGroup.alpha : 0f;
        public float MetroAlpha => metroGroup ? metroGroup.alpha : 0f;
        public float TerrainDim { get; private set; }

        /// <summary>Bind the terrain and two independent vector graphics, stretched to the same chart bounds.</summary>
        public void Configure(WorldMapConfig map, RawImage ground, MapSplineRenderer surface, MapSplineRenderer metro)
        {
            if (!map || !ground || !surface || !metro) throw new ArgumentException("All map layers are required.");
            config = map;
            terrain = ground;
            SurfaceRenderer = surface;
            MetroRenderer = metro;
            surfaceGroup = Group(surface);
            metroGroup = Group(metro);
            if (!terrainMaterial)
            {
                var shader = Resources.Load<Shader>("Sector17/WorldMapTerrain");
                if (shader && shader.isSupported) terrainMaterial = new Material(shader) { name = "World map terrain (runtime)" };
            }
            if (terrainMaterial) terrain.material = terrainMaterial;
            SetRoutes(null, null);
            SetMode(MapViewMode.Surface, true);
        }

        static CanvasGroup Group(MapSplineRenderer renderer)
        {
            var group = renderer.GetComponent<CanvasGroup>();
            if (!group) group = renderer.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            return group;
        }

        /// <summary>Supply distinct world-space datasets; never bake routes or station nodes into the underlay.</summary>
        public void SetRoutes(IReadOnlyList<MapRoutePath> surface, IReadOnlyList<MapRoutePath> metro)
        {
            if (!config) throw new InvalidOperationException("Configure the map layers before setting routes.");
            SurfaceRenderer.Configure(config, surface ?? NoRoutes);
            MetroRenderer.Configure(config, metro ?? NoRoutes);
        }

        public void SetZoom(float zoom)
        {
            SurfaceRenderer.SetZoom(zoom);
            MetroRenderer.SetZoom(zoom);
        }

        /// <summary>Crossfade to a view in unscaled time. Rapid changes continue from the current visible mix.</summary>
        public void SetMode(MapViewMode mode, bool immediate = false)
        {
            if (!surfaceGroup || !metroGroup || (uint)mode > (uint)MapViewMode.Combined) return;
            if (mode == Mode && !immediate) return;
            bool changed = mode != Mode;
            Mode = mode;
            start = new Vector3(SurfaceAlpha, MetroAlpha, TerrainDim);
            goal = mode == MapViewMode.Metro ? new Vector3(0, 1, 1)
                 : mode == MapViewMode.Combined ? new Vector3(.84f, 1, .2f) : new Vector3(1, 0, 0);
            elapsed = 0;
            if (immediate || !gameObject.activeInHierarchy || start == goal)
            {
                Apply(goal);
                enabled = false;
            }
            else
            {
                if (goal.x > 0) surfaceGroup.gameObject.SetActive(true);
                if (goal.y > 0) metroGroup.gameObject.SetActive(true);
                enabled = true;
            }
            if (changed) ModeChanged?.Invoke(mode);
        }

        void Update()
        {
            if (!surfaceGroup || !metroGroup) { enabled = false; return; }
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= Duration) { Apply(goal); enabled = false; return; }
            float t = elapsed / Duration;
            Apply(Vector3.LerpUnclamped(start, goal, t * t * (3 - 2 * t)));
        }

        void Apply(Vector3 value)
        {
            SetAlpha(surfaceGroup, value.x);
            SetAlpha(metroGroup, value.y);
            TerrainDim = value.z;
            if (terrainMaterial) terrainMaterial.SetFloat(MetroAmount, value.z);
            else terrain.color = Color.Lerp(Color.white, new Color(.22f, .34f, .46f), value.z);
        }

        static void SetAlpha(CanvasGroup group, float opacity)
        {
            bool visible = opacity > 0;
            if (group.gameObject.activeSelf != visible) group.gameObject.SetActive(visible);
            group.alpha = opacity;
        }

        void OnDestroy()
        {
            if (terrainMaterial) Destroy(terrainMaterial);
        }
    }
}
