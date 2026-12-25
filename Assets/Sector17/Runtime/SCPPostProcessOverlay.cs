// SCPPostProcessOverlay.cs
// Select exactly one pipeline before compiling:
// HDRP (Sector17 / default): no scripting define required.
// URP: add SCP_MOOD_URP to Player > Scripting Define Symbols.
// Built-in + Post Processing Stack v2: add SCP_MOOD_PPSV2 instead.
// Only the selected branch is compiled. No scene assets are modified.

#if SCP_MOOD_URP && SCP_MOOD_PPSV2
#error Select only one SCP mood pipeline symbol.
#endif

using UnityEngine;
using UnityEngine.Rendering;
#if SCP_MOOD_URP
using UnityEngine.Rendering.Universal;
using MoodVolume = UnityEngine.Rendering.Volume;
using MoodProfile = UnityEngine.Rendering.VolumeProfile;
#elif SCP_MOOD_PPSV2
using UnityEngine.Rendering.PostProcessing;
using MoodVolume = UnityEngine.Rendering.PostProcessing.PostProcessVolume;
using MoodProfile = UnityEngine.Rendering.PostProcessing.PostProcessProfile;
#else
using UnityEngine.Rendering.HighDefinition;
using MoodVolume = UnityEngine.Rendering.Volume;
using MoodProfile = UnityEngine.Rendering.VolumeProfile;
#endif

/// <summary>
/// Runtime-only, reversible global horror color grade. Creates and owns its
/// own Volume/Profile; never writes to the original scene, lights or assets.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sector 17/Rendering/SCP Mood Overlay")]
public sealed class SCPPostProcessOverlay : MonoBehaviour
{
    [Header("Runtime toggle")]
    public bool enableSCPMood = true;
    [Range(0f, 1f)] public float strength = 1f;
    [Tooltip("Above the base lighting volumes; change only if another volume should take precedence.")]
    public float volumePriority = 100f;

    [Header("Volume routing")]
    [Tooltip("Optional. If unassigned, use this object's Camera or Camera.main.")]
    public Camera targetCamera;
    [Tooltip("-1 selects a layer already included by the camera. No camera layer masks are changed.")]
    [Range(-1, 31)] public int volumeLayer = -1;

    private GameObject overlayObject;
    private MoodVolume overlayVolume;
    private MoodProfile overlayProfile;
    private Camera attachedCamera;
    private bool warned;

    private static readonly Color VignetteColor = new Color(.014f, .022f, .033f, 1f);
    private static readonly Color BloomColor = new Color(.93f, .97f, 1f, 1f);
    private static readonly Vector4 CoolShadows = new Vector4(.93f, 1f, 1.07f, 0f);

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        attachedCamera = GetComponent<Camera>();
        SyncOverlay();
    }

    private void Update()
    {
        // Inspector changes take effect during Play Mode without a restart.
        SyncOverlay();
    }

    public void SetMoodEnabled(bool value)
    {
        enableSCPMood = value;
        if (isActiveAndEnabled && Application.isPlaying) SyncOverlay();
    }

    private Camera GetTargetCamera()
    {
        if (targetCamera) return targetCamera;
        if (attachedCamera && attachedCamera.isActiveAndEnabled) return attachedCamera;
        return Camera.main;
    }

    private bool TryGetVolumeMask(Camera camera, out int mask)
    {
        mask = 0;
        if (!camera || !camera.isActiveAndEnabled) return false;

#if SCP_MOOD_URP
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset) ||
            !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
            !data.renderPostProcessing)
            return false;
        mask = data.volumeLayerMask.value;
#elif SCP_MOOD_PPSV2
        if (GraphicsSettings.currentRenderPipeline != null ||
            !camera.TryGetComponent<PostProcessLayer>(out var layer) ||
            !layer.isActiveAndEnabled || !camera.allowHDR)
            return false;
        mask = layer.volumeLayer.value;
#else
        if (!(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset) ||
            !camera.TryGetComponent<HDAdditionalCameraData>(out var data))
            return false;
        mask = data.volumeLayerMask.value;
#endif
        return mask != 0;
    }

    private int ResolveLayer(int mask)
    {
        if (volumeLayer >= 0)
        {
            if (volumeLayer > 31) return -1;
            return (mask & (1 << volumeLayer)) != 0 ? volumeLayer : -1;
        }

#if !SCP_MOOD_URP && !SCP_MOOD_PPSV2
        // Sector17's existing weather and art volumes use layer 29.
        if ((mask & (1 << 29)) != 0) return 29;
#endif
        for (int i = 0; i < 32; ++i)
            if ((mask & (1 << i)) != 0) return i;
        return -1;
    }

    private void SyncOverlay()
    {
        if (!Application.isPlaying) return;

        if (!enableSCPMood || strength <= 0f)
        {
            DisableOverlay();
            return;
        }

        Camera camera = GetTargetCamera();
        int layer = TryGetVolumeMask(camera, out int mask) ? ResolveLayer(mask) : -1;
        if (layer < 0)
        {
            DisableOverlay();
            if (!warned)
            {
                warned = true;
                Debug.LogWarning("SCP Mood: no compatible active camera or Volume layer. " +
                    "Check the pipeline, camera post-processing and its Volume Layer Mask.", this);
            }
            return;
        }

        warned = false;
        if (!overlayVolume) CreateOverlay(layer);
        if (overlayObject.layer != layer) overlayObject.layer = layer;
        overlayVolume.priority = volumePriority;
        overlayVolume.weight = Mathf.Clamp01(strength);
        overlayVolume.enabled = true;
    }

    private void CreateOverlay(int layer)
    {
        overlayObject = new GameObject("SCP Mood — Runtime Global Volume");
        overlayObject.hideFlags = HideFlags.DontSave;
        overlayObject.SetActive(false);
        overlayObject.transform.SetParent(transform, false);
        overlayObject.layer = layer;

        overlayProfile = ScriptableObject.CreateInstance<MoodProfile>();
        overlayProfile.name = "SCP Mood (Runtime Only)";
        overlayProfile.hideFlags = HideFlags.DontSave;
        ConfigureProfile(overlayProfile);

        overlayVolume = overlayObject.AddComponent<MoodVolume>();
        overlayVolume.isGlobal = true;
        overlayVolume.priority = volumePriority;
        overlayVolume.weight = 0f;
        overlayVolume.sharedProfile = overlayProfile; // Our own ephemeral profile.
        overlayObject.SetActive(true);
    }

    private static void ConfigureProfile(MoodProfile profile)
    {
#if SCP_MOOD_PPSV2
        // BUILT-IN RP — POST PROCESSING STACK v2 (HDR color grading).
        var grade = profile.AddSettings<ColorGrading>();
        grade.active = true;
        grade.enabled.Override(true);
        grade.gradingMode.Override(GradingMode.HighDefinitionRange);
        grade.tonemapper.Override(Tonemapper.ACES);
        grade.saturation.Override(-30f);
        grade.contrast.Override(22f);
        grade.lift.Override(CoolShadows);

        var vignette = profile.AddSettings<Vignette>();
        vignette.active = true;
        vignette.enabled.Override(true);
        vignette.mode.Override(VignetteMode.Classic);
        vignette.color.Override(VignetteColor);
        vignette.intensity.Override(.42f);
        vignette.smoothness.Override(.40f);

        var bloom = profile.AddSettings<Bloom>();
        bloom.active = true;
        bloom.enabled.Override(true);
        bloom.intensity.Override(.50f);
        bloom.threshold.Override(1.15f);
        bloom.color.Override(BloomColor);

        var grain = profile.AddSettings<Grain>();
        grain.active = true;
        grain.enabled.Override(true);
        grain.intensity.Override(.30f);
        grain.lumContrib.Override(.80f); // PPSv2 counterpart of SRP response.
        grain.colored.Override(false);
        grain.size.Override(1f);

        var chromatic = profile.AddSettings<ChromaticAberration>();
        chromatic.active = true;
        chromatic.enabled.Override(true);
        chromatic.intensity.Override(.10f);
#else
        // URP or HDRP — Volume framework.
        // Add(false) + Override() affects only explicitly declared parameters.
        var tone = profile.Add<Tonemapping>(false);
        tone.mode.Override(TonemappingMode.ACES);

        var grade = profile.Add<ColorAdjustments>(false);
        grade.saturation.Override(-30f);
        grade.contrast.Override(22f);
        // Keep the existing exposure, midtones, highlight colors and fog.

        var shadows = profile.Add<ShadowsMidtonesHighlights>(false);
        shadows.shadows.Override(CoolShadows);
        shadows.shadowsStart.Override(0f);
        shadows.shadowsEnd.Override(.30f);

        var vignette = profile.Add<Vignette>(false);
#if !SCP_MOOD_URP
        // HDRP — use the procedural vignette without a mask texture.
        vignette.mode.Override(VignetteMode.Procedural);
#endif
        vignette.color.Override(VignetteColor);
        vignette.intensity.Override(.42f);
        vignette.smoothness.Override(.40f);

        var bloom = profile.Add<Bloom>(false);
        bloom.intensity.Override(.50f);
        bloom.threshold.Override(1.15f);
        bloom.tint.Override(BloomColor);

        var grain = profile.Add<FilmGrain>(false);
        grain.type.Override(FilmGrainLookup.Medium1);
        grain.intensity.Override(.30f);
        grain.response.Override(.80f);

        var chromatic = profile.Add<ChromaticAberration>(false);
        chromatic.intensity.Override(.10f);
#endif
    }

    private void DisableOverlay()
    {
        if (!overlayVolume) return;
        overlayVolume.weight = 0f;
        overlayVolume.enabled = false;
    }

    private void OnDisable()
    {
        DisableOverlay();
        if (overlayVolume) overlayVolume.sharedProfile = null;
        if (overlayObject) Destroy(overlayObject);

        if (overlayProfile)
        {
#if SCP_MOOD_PPSV2
            foreach (var setting in overlayProfile.settings)
                if (setting) Destroy(setting);
#else
            foreach (var component in overlayProfile.components)
                if (component) Destroy(component);
#endif
            Destroy(overlayProfile);
        }

        overlayVolume = null;
        overlayObject = null;
        overlayProfile = null;
        warned = false;
    }
}