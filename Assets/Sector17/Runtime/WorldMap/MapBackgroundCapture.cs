using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17.WorldMap
{
    /// <summary>Uses the supplied north-up atlas, or one orthographic snapshot. Never renders a second camera per frame.</summary>
    [DisallowMultipleComponent]
    public sealed class MapBackgroundCapture : MonoBehaviour
    {
        [SerializeField] WorldMapConfig config;
        Texture atlasOverride;            // Borrowed; never release an externally supplied atlas.
        RenderTexture ownedSnapshot;
        bool attempted;

        public Texture BackgroundTexture => atlasOverride ? atlasOverride :
            config && config.BackgroundMode == WorldMapConfig.MapBackground.StaticTexture ? config.StaticMap : ownedSnapshot;

        /// <summary>Rebinding to a different world invalidates the previous camera capture.</summary>
        public void Configure(WorldMapConfig map)
        {
            if (config == map) return;
            ReleaseSnapshot();
            config = map;
            atlasOverride = null;
            attempted = false;
        }

        public void SetStaticTexture(Texture atlas)
        {
            if (atlasOverride == atlas) return;
            ReleaseSnapshot();
            atlasOverride = atlas;
            attempted = false;
        }

        IEnumerator Start()
        {
            // Let world generation and SRP setup finish their startup frame.
            yield return null;
            EnsureBackground();
        }

        /// <summary>Call once after procedural geometry is ready; returns null on an unsupported/failed capture.</summary>
        public Texture EnsureBackground()
        {
            if (!config || BackgroundTexture || attempted || config.BackgroundMode == WorldMapConfig.MapBackground.StaticTexture)
                return BackgroundTexture;
            // SupportsRenderRequest lazily creates the SRP when necessary. Do not require
            // a preceding screen render: an offscreen snapshot may be the first camera request.
            attempted = true;
            Vector2 size = config.WorldSize;
            float aspect = size.x / size.y;
            int edge = Mathf.Min(config.CaptureResolution, SystemInfo.maxTextureSize);
            int w = Mathf.Max(1, Mathf.RoundToInt(edge * Mathf.Min(1f, aspect)));
            int h = Mathf.Max(1, Mathf.RoundToInt(edge * Mathf.Min(1f, 1f / aspect)));
            GameObject rig = null;
            Camera cam = null;
            try
            {
                ownedSnapshot = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
                {
                    name = "World map orthographic snapshot", filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp, useMipMap = false, autoGenerateMips = false,
                    hideFlags = HideFlags.DontSave
                };
                if (!ownedSnapshot.Create()) { ReleaseSnapshot(); return null; }
                rig = new GameObject("World map snapshot camera") { hideFlags = HideFlags.HideAndDontSave };
                cam = rig.AddComponent<Camera>();
                cam.enabled = false;
                Vector2 c = (config.WorldMin + config.WorldMax) * .5f;
                cam.transform.SetPositionAndRotation(new Vector3(c.x, config.CaptureTop, c.y), Quaternion.Euler(90f, 0f, 0f));
                cam.orthographic = true;
                cam.orthographicSize = size.y * .5f;
                cam.aspect = aspect;
                cam.nearClipPlane = .03f;
                cam.farClipPlane = config.CaptureTop - config.CaptureBottom + 1f;
                cam.cullingMask = config.CaptureLayers.value;
                cam.useOcclusionCulling = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = config.CaptureClearColor;
                cam.targetTexture = ownedSnapshot;
                if (GraphicsSettings.currentRenderPipeline)
                {
                    if (GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset)
                    {
                        var hd = rig.AddComponent<HDAdditionalCameraData>();
                        hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
                        hd.backgroundColorHDR = config.CaptureClearColor;
                    }
                    var request = new RenderPipeline.StandardRequest { destination = ownedSnapshot };
                    if (!RenderPipeline.SupportsRenderRequest(cam, request))
                    {
                        Debug.LogWarning("World map: the active pipeline does not support a camera snapshot.", this);
                        cam.targetTexture = null;
                        ReleaseSnapshot();
                        return null;
                    }
                    RenderPipeline.SubmitRenderRequest(cam, request);
                }
                else cam.Render();
                return ownedSnapshot;
            }
            catch (System.Exception ex)
            {
                if (cam) cam.targetTexture = null;
                ReleaseSnapshot();
                Debug.LogWarning("World map: camera snapshot failed: " + ex.Message, this);
                return null;
            }
            finally
            {
                if (cam) cam.targetTexture = null;
                if (rig) DestroyOwned(rig);
            }
        }

        void ReleaseSnapshot()
        {
            if (!ownedSnapshot) return;
            ownedSnapshot.Release();
            DestroyOwned(ownedSnapshot);
            ownedSnapshot = null;
        }

        static void DestroyOwned(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        void OnDestroy() => ReleaseSnapshot();
    }
}
