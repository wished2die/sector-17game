using System;
using System.Collections.Generic;
using System.IO;
using Sector17;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Runtime uses the same asset via WorldLookReference. Never substitutes URP or modifies package files.
public static class RustGraphicsPipelineSetup
{
    const string UndoLabel = "Apply Rust graphics";
    public const string ProfilePath = "Assets/Settings/RustVolume.asset";
    const string HandlePath = "Assets/Resources/Sector17/WorldLook.asset";

    public static VolumeProfile Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Apply the graphics preset in Edit Mode.");
        var selected = QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
        var pipeline = selected as HDRenderPipelineAsset;
        if (!pipeline)
            throw new InvalidOperationException("Expected the active HDRP asset; no pipeline was replaced.");
        EnsurePipeline(pipeline);
        if (PlayerSettings.colorSpace != ColorSpace.Linear)
        {
            foreach (var settings in AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset"))
                if (settings) Undo.RecordObject(settings, UndoLabel);
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }
        var look = CheckedLoad<VolumeProfile>(ProfilePath);
        var handle = CheckedLoad<WorldLookReference>(HandlePath);
        if (!look)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
            // If an artist moved the previous asset, preserve all their overrides when creating the requested path.
            if (handle && handle.Profile)
            {
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(handle.Profile), ProfilePath))
                    throw new InvalidOperationException("Could not copy the existing HDRP profile to " + ProfilePath);
                look = CheckedLoad<VolumeProfile>(ProfilePath);
                if (!look) throw new InvalidOperationException("Copied HDRP profile could not be loaded.");
            }
            else
            {
                look = ScriptableObject.CreateInstance<VolumeProfile>();
                look.name = "RustVolume";
                AssetDatabase.CreateAsset(look, ProfilePath);
            }
        }
        bool lookChanged = EnsureLook(look);
        if (!handle)
        {
            handle = ScriptableObject.CreateInstance<WorldLookReference>();
            handle.name = "WorldLook";
            AssetDatabase.CreateAsset(handle, HandlePath);
        }
        if (handle.Profile != look)
        {
            Undo.RecordObject(handle, UndoLabel);
            var serialized = new SerializedObject(handle);
            var reference = Required(serialized, "profile");
            reference.objectReferenceValue = look;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(handle);
            AssetDatabase.SaveAssetIfDirty(handle);
        }
        // Flush only when this operation touched this profile (including its subassets).
        if (lookChanged)
        {
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssetIfDirty(look);
        }
        return look;
    }

    static T CheckedLoad<T>(string path) where T : UnityEngine.Object
    {
        var main = AssetDatabase.LoadMainAssetAtPath(path);
        if ((main && !(main is T)) || (!main && File.Exists(path)))
            throw new InvalidOperationException("Refusing to overwrite an unrelated or unreadable asset: " + path);
        return main as T;
    }

    static SerializedProperty Required(SerializedObject obj, string name) =>
        obj.FindProperty(name) ?? throw new InvalidOperationException("Missing HDRP 17 field: " + name);

    static void EnsurePipeline(HDRenderPipelineAsset pipeline)
    {
        const string root = "m_RenderPipelineSettings.";
        const string shadow = root + "hdShadowInitParams.";
        var asset = new SerializedObject(pipeline);
        var ao = Required(asset, root + "supportSSAO");
        var ceiling = Required(asset, shadow + "maxDirectionalShadowMapResolution");
        var mapSizes = Required(asset, shadow + "shadowResolutionDirectional.m_Values");
        if (!mapSizes.isArray || mapSizes.arraySize < 3)
            throw new InvalidOperationException("Unrecognised HDRP 17 shadow resolution table.");
        var near = mapSizes.GetArrayElementAtIndex(2);
        // Keep existing higher values; don't turn the low-spec tier into the Ultra tier.
        int wanted = pipeline.name.IndexOf("Performant", StringComparison.OrdinalIgnoreCase) >= 0 ? 512 :
            pipeline.name.IndexOf("High Fidelity", StringComparison.OrdinalIgnoreCase) >= 0 ? 2048 : 1024;
        if (ao.boolValue && near.intValue >= wanted && ceiling.intValue >= wanted) return;
        if (!AssetDatabase.GetAssetPath(pipeline).StartsWith("Assets/", StringComparison.Ordinal))
            throw new InvalidOperationException("The selected HDRP asset is read-only; it wasn't replaced.");
        Undo.RecordObject(pipeline, UndoLabel);
        ao.boolValue = true;
        near.intValue = Mathf.Max(near.intValue, wanted);
        ceiling.intValue = Mathf.Max(ceiling.intValue, wanted);
        asset.ApplyModifiedProperties();
        EditorUtility.SetDirty(pipeline);
        AssetDatabase.SaveAssetIfDirty(pipeline);
    }

    // Keep a per-pass change flag so an idempotent run never saves unrelated pending edits.
    static bool EnsureLook(VolumeProfile p)
    {
        bool changed = false;
        T Component<T>(VolumeProfile look) where T : VolumeComponent
    {
        if (!look.TryGet(out T value))
        {
            Undo.RecordObject(look, UndoLabel);
            changed = true; value = look.Add<T>();
            value.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(value, look);
            EditorUtility.SetDirty(look);
        }
        if (!value.active)
        {
            Undo.RecordObject(value, UndoLabel);
            changed = true; value.active = true; EditorUtility.SetDirty(value);
        }
        return value;
    }

        void Set<T>(VolumeComponent component, VolumeParameter<T> parameter, T value)
    {
        if (parameter.overrideState && EqualityComparer<T>.Default.Equals(parameter.value, value)) return;
        Undo.RecordObject(component, UndoLabel);
        changed = true; parameter.Override(value);
        EditorUtility.SetDirty(component);
    }

    // Only the requested grading/occlusion fields are normalized. Existing weather, exposure,
    // artist curves, material authoring and the private inventory/portrait studios stay intact.

        var tone = Component<Tonemapping>(p); Set(tone, tone.mode, TonemappingMode.ACES);
        var grade = Component<ColorAdjustments>(p); Set(grade, grade.contrast, 12f); Set(grade, grade.saturation, -8f);
        var bloom = Component<Bloom>(p); Set(bloom, bloom.intensity, .15f); Set(bloom, bloom.threshold, 1.1f);
        var vignette = Component<Vignette>(p); Set(vignette, vignette.intensity, .22f); Set(vignette, vignette.smoothness, .62f);
        var ao = Component<ScreenSpaceAmbientOcclusion>(p);
        Set(ao, ao.rayTracing, false); Set(ao, ao.intensity, .67f); Set(ao, ao.radius, .35f);
        var contact = Component<ContactShadows>(p); Set(contact, contact.enable, true);
        Set(contact, contact.length, .14f); Set(contact, contact.maxDistance, 27f); Set(contact, contact.opacity, .58f);
        var shadows = Component<HDShadowSettings>(p);
        Set(shadows, shadows.maxShadowDistance, 144f); Set(shadows, shadows.cascadeShadowSplitCount, 4);
        Set(shadows, shadows.cascadeShadowSplit0, .06f); Set(shadows, shadows.cascadeShadowSplit1, .19f); Set(shadows, shadows.cascadeShadowSplit2, .47f);
        return changed;
    }

    public static void ConfigureGameCamera(Camera camera)
    {
        if (!camera || EditorApplication.isPlayingOrWillChangePlaymode || camera.targetTexture || camera.orthographic ||
            camera.cameraType != CameraType.Game || !camera.isActiveAndEnabled || !camera.CompareTag("MainCamera") ||
            !camera.gameObject.scene.IsValid() || EditorSceneManager.IsPreviewScene(camera.gameObject.scene)) return;
        var hd = camera.GetComponent<HDAdditionalCameraData>();
        if (!hd) hd = Undo.AddComponent<HDAdditionalCameraData>(camera.gameObject);
        bool frameOverride = hd.customRenderingSettings && hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.SSAO] &&
            !hd.renderingPathCustomFrameSettings.IsEnabled(FrameSettingsField.SSAO);
        if (hd.antialiasing == HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing && hd.TAAQuality == HDAdditionalCameraData.TAAQualityLevel.Medium &&
            Mathf.Approximately(hd.taaSharpenStrength, .16f) && !frameOverride) return;
        Undo.RecordObject(hd, UndoLabel);
        hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
        hd.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.Medium;
        hd.taaSharpenStrength = .16f;
        if (frameOverride) hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.SSAO, true);
        EditorUtility.SetDirty(hd);
        if (PrefabUtility.IsPartOfPrefabInstance(hd)) PrefabUtility.RecordPrefabInstancePropertyModifications(hd);
    }
}
