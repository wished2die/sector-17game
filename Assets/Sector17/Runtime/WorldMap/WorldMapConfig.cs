using System;
using UnityEngine;

namespace Sector17.WorldMap
{
    /// <summary>North is +Z, east is +X. UV (0,0) is the south-west corner.</summary>
    [CreateAssetMenu(menuName = "Sector 17/World Map/Configuration", fileName = "WorldMapConfig")]
    public sealed class WorldMapConfig : ScriptableObject
    {
        public enum MapBackground { StaticTexture, OrthographicSnapshot }

        [Header("World bounds (X, Z), metres")]
        [SerializeField] Vector2 worldMin = new Vector2(-1024f, -1024f);
        [SerializeField] Vector2 worldMax = new Vector2(1024f, 1024f);

        [Header("Exploration")]
        [SerializeField, Range(64, 2048)] int fogResolution = 512;
        [SerializeField, Min(.01f)] float revealRadius = 45f;
        [SerializeField, Range(0f, .9f)] float softEdge = .16f;
        [SerializeField, Min(.02f)] float updateInterval = .4f;
        [SerializeField, Min(.1f)] float minMoveDelta = 5f;

        [Header("Navigation")]
        [SerializeField, Min(1f)] float minZoom = 1f;
        [SerializeField, Min(1f)] float maxZoom = 8f;
        [SerializeField, Min(.01f)] float zoomSensitivity = .22f;
        [SerializeField, Min(.01f)] float panSpeed = 1f;
        [Tooltip("Draw coordinate lines and cell labels on the map. Off keeps the terrain continuous.")]
        [SerializeField] bool showGrid = false;
        [SerializeField, Range(1, 64)] int gridColumns = 12;
        [SerializeField, Range(1, 64)] int gridRows = 12;

        [Header("Background")]
        [SerializeField] MapBackground backgroundMode = MapBackground.OrthographicSnapshot;
        [SerializeField] Texture staticMap;
        [SerializeField, Range(128, 4096)] int captureResolution = 1024;
        [SerializeField] LayerMask captureLayers = ~(1 << 5); // Exclude the standard UI layer.
        [SerializeField] float captureTop = 1000f;
        [SerializeField] float captureBottom = -300f;
        [SerializeField] Color captureClearColor = new Color(.105f, .135f, .12f);

        public Vector2 WorldMin => worldMin;
        public Vector2 WorldMax => worldMax;
        public Vector2 WorldSize => worldMax - worldMin;
        public int FogResolution => Mathf.Clamp(fogResolution, 64, 2048);
        public float RevealRadius => Mathf.Max(.01f, revealRadius);
        public float SoftEdge => Mathf.Clamp(softEdge, 0f, .9f);
        public float UpdateInterval => Mathf.Max(.02f, updateInterval);
        public float MinMoveDelta => Mathf.Max(.1f, minMoveDelta);
        public float MinZoom => Mathf.Max(1f, minZoom);
        public float MaxZoom => Mathf.Max(MinZoom, maxZoom);
        public float ZoomSensitivity => Mathf.Max(.01f, zoomSensitivity);
        public float PanSpeed => Mathf.Max(.01f, panSpeed);
        /// <summary>Optional presentation only; cell lookup and saved exploration do not depend on it.</summary>
        public bool ShowGrid => showGrid;
        public int GridColumns => Mathf.Clamp(gridColumns, 1, 64);
        public int GridRows => Mathf.Clamp(gridRows, 1, 64);
        public MapBackground BackgroundMode => backgroundMode;
        public Texture StaticMap => staticMap;
        public int CaptureResolution => Mathf.Clamp(captureResolution, 128, 4096);
        public LayerMask CaptureLayers => captureLayers;
        public float CaptureTop => Mathf.Max(captureTop, captureBottom + 1f);
        public float CaptureBottom => captureBottom;
        public Color CaptureClearColor => captureClearColor;

        /// <summary>For generated worlds, set bounds on a per-world runtime instance of this asset.</summary>
        public void SetBounds(Vector2 min, Vector2 max)
        {
            if (!IsFinite(min.x) || !IsFinite(min.y) || !IsFinite(max.x) || !IsFinite(max.y)
                || max.x <= min.x || max.y <= min.y)
                throw new ArgumentOutOfRangeException(nameof(max), "Map extents must be finite and positive.");
            worldMin = min;
            worldMax = max;
        }

        public bool Contains(Vector3 p) => p.x >= worldMin.x && p.x <= worldMax.x
            && p.z >= worldMin.y && p.z <= worldMax.y;

        /// <summary>Unclamped: points outside the map remain outside [0,1].</summary>
        public Vector2 WorldToUV(Vector3 p) => new Vector2(
            (p.x - worldMin.x) / (worldMax.x - worldMin.x),
            (p.z - worldMin.y) / (worldMax.y - worldMin.y));

        public Vector3 UVToWorld(Vector2 uv, float y = 0f) => new Vector3(
            Mathf.LerpUnclamped(worldMin.x, worldMax.x, uv.x), y,
            Mathf.LerpUnclamped(worldMin.y, worldMax.y, uv.y));

        static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        void OnValidate()
        {
            if (!IsFinite(worldMin.x) || !IsFinite(worldMin.y)) worldMin = Vector2.zero;
            if (!IsFinite(worldMax.x) || worldMax.x <= worldMin.x) worldMax.x = worldMin.x + 1f;
            if (!IsFinite(worldMax.y) || worldMax.y <= worldMin.y) worldMax.y = worldMin.y + 1f;
        }
    }
}
