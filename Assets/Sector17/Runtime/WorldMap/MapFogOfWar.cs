using System;
using Unity.Collections;
using UnityEngine;

namespace Sector17.WorldMap
{
    /// <summary>One persistent R8 texture. Red 0 = unknown, 255 = explored. Reveal never erases history.</summary>
    [DisallowMultipleComponent]
    public sealed class MapFogOfWar : MonoBehaviour
    {
        const int HeaderSize = 24;
        [SerializeField] WorldMapConfig config;
        [SerializeField] Transform player;

        Texture2D texture;
        Vector2 builtMin, builtMax, lastPosition;
        bool hasPosition, fullyRevealed;
        float nextUpdate;

        public Texture2D FogTexture => texture;
        public uint Revision { get; private set; }

        void Start()
        {
            if (config != null) Configure(config, player);
        }

        /// <summary>Does not erase existing exploration when rebinding a player to the same map.</summary>
        public void Configure(WorldMapConfig map, Transform target)
        {
            if (!map) throw new ArgumentNullException(nameof(map));
            bool rebuild = !texture || config != map || texture.width != map.FogResolution
                || builtMin != map.WorldMin || builtMax != map.WorldMax;
            config = map;
            player = target;
            hasPosition = false;
            if (!rebuild) return;
            DisposeTexture();
            builtMin = map.WorldMin;
            builtMax = map.WorldMax;
            int n = map.FogResolution;
            texture = new Texture2D(n, n, TextureFormat.R8, false, true)
            {
                name = "World map exploration (R8)", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            ResetFog();
        }

        void Update()
        {
            if (fullyRevealed || !texture || !player) return;
            Vector3 p = player.position;
            Vector2 xz = new Vector2(p.x, p.z);
            Vector2 delta = xz - lastPosition;
            float now = Time.unscaledTime;
            if (hasPosition && now < nextUpdate && delta.sqrMagnitude < config.MinMoveDelta * config.MinMoveDelta) return;
            nextUpdate = now + config.UpdateInterval;
            if (hasPosition && delta.sqrMagnitude < .000001f) return;
            lastPosition = xz;
            hasPosition = true;
            Reveal(p);
        }

        /// <summary>Burns a circle measured in world metres, even if a texel is not square in world space.</summary>
        public bool Reveal(Vector3 position)
        {
            if (fullyRevealed || !texture || !config.Contains(position)) return false;
            int n = texture.width;
            Vector2 size = builtMax - builtMin;
            float sx = size.x / n, sz = size.y / n;
            float px = (position.x - builtMin.x) / sx, pz = (position.z - builtMin.y) / sz;
            float r = config.RevealRadius, rr = r * r;
            float inner = r * (1f - config.SoftEdge);
            float innerSquared = inner * inner, invBand = 1f / Mathf.Max(.000001f, r - inner);
            int x0 = Mathf.Max(0, Mathf.CeilToInt(px - r / sx - .5f));
            int x1 = Mathf.Min(n - 1, Mathf.FloorToInt(px + r / sx - .5f));
            int z0 = Mathf.Max(0, Mathf.CeilToInt(pz - r / sz - .5f));
            int z1 = Mathf.Min(n - 1, Mathf.FloorToInt(pz + r / sz - .5f));
            // Borrow only for this call. Never cache the view across Apply/recreation.
            var pixels = texture.GetRawTextureData<byte>();
            bool dirty = false;
            for (int z = z0; z <= z1; ++z)
            {
                float dz = (z + .5f - pz) * sz;
                float dz2 = dz * dz;
                int row = z * n;
                for (int x = x0; x <= x1; ++x)
                {
                    if (pixels[row + x] == 255) continue;
                    float dx = (x + .5f - px) * sx, d2 = dz2 + dx * dx;
                    if (d2 > rr) continue;
                    byte v = d2 <= innerSquared ? (byte)255 :
                        (byte)Mathf.Clamp(Mathf.RoundToInt((r - Mathf.Sqrt(d2)) * invBand * 255f), 0, 255);
                    if (v <= pixels[row + x]) continue;
                    pixels[row + x] = v;
                    dirty = true;
                }
            }
            // Also covers radii smaller than one texel and points exactly on the north/east boundary.
            int center = Mathf.Clamp(Mathf.FloorToInt(pz), 0, n - 1) * n + Mathf.Clamp(Mathf.FloorToInt(px), 0, n - 1);
            if (pixels[center] != 255) { pixels[center] = 255; dirty = true; }
            if (dirty) Upload();
            return dirty;
        }

        /// <summary>Explores every texel at full opacity. Returns true only if the texture changed.</summary>
        public bool RevealAll()
        {
            if (fullyRevealed || !texture) return false;
            var pixels = texture.GetRawTextureData<byte>();
            int i = 0;
            while (i < pixels.Length && pixels[i] == 255) ++i;
            fullyRevealed = true;
            if (i == pixels.Length) return false;
            for (; i < pixels.Length; ++i) pixels[i] = 255;
            Upload();
            return true;
        }

        public bool IsExplored(Vector3 p)
        {
            if (!texture || !config.Contains(p)) return false;
            var uv = config.WorldToUV(p);
            int n = texture.width;
            int x = Mathf.Clamp(Mathf.FloorToInt(uv.x * n), 0, n - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(uv.y * n), 0, n - 1);
            return texture.GetRawTextureData<byte>()[z * n + x] != 0;
        }

        public void ResetFog()
        {
            if (!texture) return;
            var pixels = texture.GetRawTextureData<byte>();
            for (int i = 0; i < pixels.Length; ++i) pixels[i] = 0;
            fullyRevealed = false;
            hasPosition = false;
            Upload();
        }

        /// <summary>Versioned, little-endian header + R8 rows from south to north. Save in the current player's world slot.</summary>
        public byte[] SaveFogData()
        {
            if (!texture) return Array.Empty<byte>();
            var pixels = texture.GetRawTextureData<byte>();
            var data = new byte[HeaderSize + pixels.Length];
            WriteInt(data, 0, 0x01464D57); // WMF version 1
            WriteInt(data, 4, texture.width);
            WriteInt(data, 8, BitConverter.SingleToInt32Bits(builtMin.x));
            WriteInt(data, 12, BitConverter.SingleToInt32Bits(builtMin.y));
            WriteInt(data, 16, BitConverter.SingleToInt32Bits(builtMax.x));
            WriteInt(data, 20, BitConverter.SingleToInt32Bits(builtMax.y));
            NativeArray<byte>.Copy(pixels, 0, data, HeaderSize, pixels.Length);
            return data;
        }

        /// <summary>Returns false without touching the map for incompatible/truncated payloads.</summary>
        public bool LoadFogData(byte[] data)
        {
            if (!texture || data == null || data.Length != HeaderSize + texture.width * texture.height
                || ReadInt(data, 0) != 0x01464D57 || ReadInt(data, 4) != texture.width
                || ReadInt(data, 8) != BitConverter.SingleToInt32Bits(builtMin.x)
                || ReadInt(data, 12) != BitConverter.SingleToInt32Bits(builtMin.y)
                || ReadInt(data, 16) != BitConverter.SingleToInt32Bits(builtMax.x)
                || ReadInt(data, 20) != BitConverter.SingleToInt32Bits(builtMax.y)) return false;
            var pixels = texture.GetRawTextureData<byte>();
            NativeArray<byte>.Copy(data, HeaderSize, pixels, 0, pixels.Length);
            int i = HeaderSize;
            while (i < data.Length && data[i] == 255) ++i;
            fullyRevealed = i == data.Length;
            hasPosition = false;
            Upload();
            return true;
        }

        static int ReadInt(byte[] b, int i) => b[i] | b[i+1] << 8 | b[i+2] << 16 | b[i+3] << 24;
        static void WriteInt(byte[] b, int i, int v)
        {
            b[i] = (byte)v; b[i+1] = (byte)(v >> 8); b[i+2] = (byte)(v >> 16); b[i+3] = (byte)(v >> 24);
        }

        void Upload() { texture.Apply(false, false); ++Revision; }
        void DisposeTexture()
        {
            if (texture) { if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture); }
            texture = null;
        }
        void OnDestroy() => DisposeTexture();
    }
}
