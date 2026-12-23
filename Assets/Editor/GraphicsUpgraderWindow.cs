// Editor-only authoring; the game weather system uses the same profile and morning constants.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Sector17;
using Object = UnityEngine.Object;

namespace Sector17.EditorTools
{
    public sealed class GraphicsUpgraderWindow : EditorWindow
    {
        const string ProfilePath = RustGraphicsPipelineSetup.ProfilePath;
        const string ApplyLabel = "Применить утренний пресет Rust (07:14)";
        const string RigName = "Sector 17 • утро 07:14";
        static readonly string[] Categories = { "concrete", "wood", "cloth", "skin", "metal" };
        static readonly string[] Titles = { "Бетон, камень и грунт", "Дерево и хвоя", "Ткань", "Кожа рук", "Металл" };
        bool addMaps = true;
        Vector2 scroll;
        string status;
        MessageType severity;

        [MenuItem("Tools/Sector 17/Графика и утро 07:14")]
        static void Open() => GetWindow<GraphicsUpgraderWindow>("Графика Sector 17");

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            try
            {
                EditorGUILayout.LabelField("Калибровка PBR-материалов", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("Кнопка меняет только известные материалы выбранной группы. Шейдеры, префабы и уже назначенные карты не заменяются.", MessageType.Info);
                addMaps = EditorGUILayout.ToggleLeft("Подключать доступные совместимые карты", addMaps);
                bool editing = !EditorApplication.isPlayingOrWillChangePlaymode;
                bool hdrp = GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset;
                using (new EditorGUI.DisabledScope(!editing || !hdrp))
                {
                    for (int i = 0; i < Categories.Length; ++i)
                    {
                        if (!GUILayout.Button(Titles[i])) continue;
                        int index = i;
                        Run("Калибровка: " + Titles[index], () =>
                        {
                            int changed = GraphicsMaterialCalibrator.Apply(Categories[index], addMaps);
                            return changed > 0 ? $"Изменено материалов: {changed}. Ctrl+Z отменяет всю группу." : "Все найденные материалы уже настроены либо нет подходящих ресурсов.";
                        });
                    }
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Активная сцена: " + SceneManager.GetActiveScene().name, EditorStyles.boldLabel);
                    using (new EditorGUI.DisabledScope(PrefabStageUtility.GetCurrentPrefabStage() != null))
                    {
                        if (GUILayout.Button(ApplyLabel)) Run(ApplyLabel, () => { ApplyMorning(); return "Утро 07:14 применено. Ctrl+Z отменяет пресет целиком. Сцена не сохранена автоматически."; });
                    }
                }
                if (!hdrp) EditorGUILayout.HelpBox("Этот инструмент рассчитан на активный HDRP проекта.", MessageType.Warning);
                if (!editing) EditorGUILayout.HelpBox("Выйдите из Play Mode, чтобы редактировать ресурсы и сцену.", MessageType.Info);
                if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, severity);
            }
            finally { EditorGUILayout.EndScrollView(); }
        }

        void Run(string label, Func<string> action)
        {
            try { status = Edit(label, action); severity = MessageType.Info; SceneView.RepaintAll(); }
            catch (Exception ex) { status = ex.GetBaseException().Message; severity = MessageType.Error; Debug.LogException(ex); }
        }

        // All changes (including newly-created scene objects and prefab overrides) are a single Undo.
        internal static T Edit<T>(string label, Func<T> action)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(label);
            try
            {
                T result = action();
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                return result;
            }
            catch
            {
                Undo.FlushUndoRecordObjects();
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static VolumeProfile LoadProfile() =>
            AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);

        // RenderSettings exposes only static setters. Record the active scene's native
        // backing object, not project GraphicsSettings or the saved profile. Fail before
        // editing if a future Unity version removes this editor bridge.
        static Object SceneRenderSettings()
        {
            var method = typeof(RenderSettings).GetMethod("GetRenderSettings",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
            var settings = method?.Invoke(null, null) as Object;
            if (!settings) throw new InvalidOperationException("Не удалось зарегистрировать Undo для RenderSettings. Сцена не изменена.");
            return settings;
        }

        static void Dirty(Object target)
        {
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        static GameObject NewObject(Scene scene, string name, Transform parent = null)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            if (parent) go.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(go, ApplyLabel);
            return go;
        }

        internal static void ApplyMorning(VolumeProfile supplied = null, float pitch = RustMorningLight.SunPitch, float density = RustMorningLight.LegacyFogDensity)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Откройте обычную сцену вне Play Mode.");
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || EditorSceneManager.IsPreviewScene(scene))
                throw new InvalidOperationException("Нет активной сцены для настройки.");
            if (!(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset))
                throw new InvalidOperationException("Для этого пресета требуется HDRP.");
            var profile = supplied ? supplied : LoadProfile();
            if (!profile) throw new InvalidOperationException("Не найден профиль " + ProfilePath);
            var settings = SceneRenderSettings();

            GraphicsMorningRig rig = null;
            var directional = new List<Light>();
            Volume matchingVolume = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var v in root.GetComponentsInChildren<Volume>(false))
                    if (v.isActiveAndEnabled && v.isGlobal && v.sharedProfile == profile && !matchingVolume) matchingVolume = v;
                var known = root.GetComponent<GraphicsMorningRig>();
                if (known)
                {
                    if (rig) throw new InvalidOperationException("В активной сцене больше одного объекта утреннего пресета. Оставьте один.");
                    rig = known;
                }
                foreach (var light in root.GetComponentsInChildren<Light>(false))
                    if (light && light.enabled && light.type == LightType.Directional) directional.Add(light);
            }
            Light sun = RenderSettings.sun;
            if (!sun || sun.gameObject.scene != scene || sun.type != LightType.Directional || !sun.isActiveAndEnabled) sun = null;
            if (!sun && directional.Count > 1)
                throw new InvalidOperationException("В активной сцене несколько направленных источников. Укажите нужное солнце в Sun Source.");
            if (!sun && directional.Count == 1) sun = directional[0];

            if (!rig)
            {
                var host = NewObject(scene, RigName);
                rig = Undo.AddComponent<GraphicsMorningRig>(host);
                if (scene.name == "Expedition") host.tag = "EditorOnly";
            }
            if (!sun)
            {
                var go = NewObject(scene, "Солнце 07:14", rig.transform);
                sun = Undo.AddComponent<Light>(go);
            }

            // Register all structural operations first. Creating an undoable object can
            // end pending property tracking on unrelated objects in the same group.
            bool fullSunSetup = !supplied || sun.transform.IsChildOf(rig.transform);
            var hd = sun.GetComponent<HDAdditionalLightData>();
            if (fullSunSetup && !hd) hd = Undo.AddComponent<HDAdditionalLightData>(sun.gameObject);
            var volume = rig.GetComponent<Volume>();
            if (!volume) volume = matchingVolume;
            if (!volume) volume = Undo.AddComponent<Volume>(rig.gameObject);
            Undo.RecordObject(sun.transform, ApplyLabel);
            if (fullSunSetup)
            {
                Undo.RecordObject(sun, ApplyLabel);
                Undo.RecordObject(hd, ApplyLabel);
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(pitch, RustMorningLight.SunYaw, 0f);
                sun.lightUnit = LightUnit.Lux;
                sun.useColorTemperature = false;
                sun.color = RustMorningLight.SunColor;
                sun.intensity = RustMorningLight.SunLux;
                sun.shadows = LightShadows.Soft;
                hd.interactsWithSky = true;
                hd.angularDiameter = .65f;
                hd.SetShadowResolutionOverride(false);
                hd.SetShadowResolutionLevel(3);
                hd.useContactShadow.useOverride = true;
                hd.useContactShadow.@override = true;
                Dirty(sun); Dirty(hd);
            }
            else
            {
                // In the automatic pass an existing artist-owned light keeps its
                // azimuth, roll, physical units, colour, intensity and shadow tuning.
                var angles = sun.transform.eulerAngles;
                sun.transform.rotation = Quaternion.Euler(pitch, angles.y, angles.z);
            }
            Dirty(sun.transform);
            // Never replace an unrelated scene or prefab volume, or modify its profile.
            Undo.RecordObject(volume, ApplyLabel);
            volume.isGlobal = true;
            volume.weight = 1;
            volume.priority = 35; // production day/night and room overrides are applied above the baseline
            volume.sharedProfile = profile;
            Dirty(volume);

            // Edit the actual native serialized scene settings in one transaction.
            // Static setters alone bypass the editor's redo delta for several fields.
            var serialized = new SerializedObject(settings);
            SerializedProperty Property(string n) => serialized.FindProperty(n)
                ?? throw new InvalidOperationException("No scene RenderSettings property " + n);
            Property("m_Sun").objectReferenceValue = sun;
            Property("m_AmbientIntensity").floatValue = RustMorningLight.Ambient;
            Property("m_Fog").boolValue = true;
            Property("m_FogMode").intValue = (int)FogMode.ExponentialSquared;
            Property("m_FogDensity").floatValue = density;
            Property("m_FogColor").colorValue = RustMorningLight.HazeColor;
            serialized.ApplyModifiedProperties();
            Dirty(settings);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void CheckMaterialUndo()
        {
            const string asset = "Assets/Resources/PortMaterials/Generated/Concrete.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(asset);
            if (!material || !material.HasProperty("_Smoothness")) throw new InvalidOperationException("Missing concrete calibration fixture.");
            float original = material.GetFloat("_Smoothness");
            const float injected = .79f;
            // Keep the entire QA change temporary, even if a test assertion fails.
            Undo.IncrementCurrentGroup();
            int probeGroup = Undo.GetCurrentGroup();
            try
            {
                Undo.RecordObject(material, "Temporary PBR regression fixture");
                material.SetFloat("_Smoothness", injected);
                EditorUtility.SetDirty(material);
                Undo.FlushUndoRecordObjects();
                int count = Edit("PBR test", () => GraphicsMaterialCalibrator.Apply("concrete", true));
                if (count < 1 || !Mathf.Approximately(material.GetFloat("_Smoothness"), .13f))
                    throw new InvalidOperationException("Concrete calibration did not apply.");
                Undo.PerformUndo();
                if (!Mathf.Approximately(material.GetFloat("_Smoothness"), injected))
                    throw new InvalidOperationException("PBR Undo did not restore the authored value.");
                Undo.PerformRedo();
                if (!Mathf.Approximately(material.GetFloat("_Smoothness"), .13f))
                    throw new InvalidOperationException("PBR Redo did not restore the calibration.");
            }
            finally
            {
                Undo.RevertAllDownToGroup(probeGroup);
                if (!Mathf.Approximately(material.GetFloat("_Smoothness"), original))
                    throw new InvalidOperationException("Temporary PBR probe was not restored.");
            }
            Debug.Log("S17_MATERIAL_UNDO_OK: calibration, single Undo, Redo and original value restored");
        }

        // Batch QA on an unsaved additive scene, including a real Unity Undo and
        // idempotency; does not open or save over the user's working scene.
        public static void CheckMorningUndo()
        {
            CheckMaterialUndo();
            var previous = SceneManager.GetActiveScene();
            // Unity refuses NewScene(Additive) beside an untitled startup scene.
            // A clean one-scene batch process is disposable; never replace any
            // interactive, saved, modified, or multi-scene editing session.
            if (Application.isBatchMode && SceneManager.sceneCount == 1 && previous.IsValid()
                && previous.isLoaded && !previous.isDirty && string.IsNullOrEmpty(previous.path))
            {
                const string bootstrap = "Assets/Scenes/Expedition.unity";
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(bootstrap))
                    throw new InvalidOperationException("Missing batch QA bootstrap: " + bootstrap);
                previous = EditorSceneManager.OpenScene(bootstrap, OpenSceneMode.Single);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                bool fog = RenderSettings.fog;
                float density = RenderSettings.fogDensity, ambient = RenderSettings.ambientIntensity;
                var prior = RenderSettings.sun;
                Edit(ApplyLabel, () => { ApplyMorning(); return true; });
                var roots = scene.GetRootGameObjects();
                var rig = Array.Find(roots, g => g.GetComponent<GraphicsMorningRig>());
                if (!rig || !RenderSettings.sun || !rig.GetComponent<Volume>() || rig.GetComponent<Volume>().sharedProfile != LoadProfile()
                    || Mathf.Abs(RenderSettings.ambientIntensity - RustMorningLight.Ambient) > .001f || !RenderSettings.fog)
                    throw new InvalidOperationException("Утренний пресет не применился к активной сцене.");
                Undo.PerformUndo();
                if (scene.rootCount != 0 || RenderSettings.sun != prior || RenderSettings.fog != fog
                    || !Mathf.Approximately(RenderSettings.ambientIntensity, ambient) || !Mathf.Approximately(RenderSettings.fogDensity, density))
                    throw new InvalidOperationException($"Scene Undo failed: roots={scene.rootCount} [{string.Join(", ", System.Array.ConvertAll(scene.GetRootGameObjects(), g => g.name))}], sun={RenderSettings.sun} / {prior}, fog={RenderSettings.fog} / {fog}, ambient={RenderSettings.ambientIntensity} / {ambient}, density={RenderSettings.fogDensity} / {density}.");
                Undo.PerformRedo();
                if (scene.rootCount != 1 || !RenderSettings.sun || !RenderSettings.fog
                    || !Mathf.Approximately(RenderSettings.ambientIntensity, RustMorningLight.Ambient))
                    throw new InvalidOperationException($"Scene Redo failed: roots={scene.rootCount}, sun={RenderSettings.sun}, fog={RenderSettings.fog}, ambient={RenderSettings.ambientIntensity}.");
                var sun = RenderSettings.sun;
                Edit(ApplyLabel, () => { ApplyMorning(); return true; });
                if (scene.rootCount != 1 || sun != RenderSettings.sun || scene.GetRootGameObjects()[0].GetComponentsInChildren<Light>(true).Length != 1)
                    throw new InvalidOperationException("Повторное применение дублирует объекты.");
                Debug.Log("S17_MORNING_UNDO_OK: preset, shared HDRP profile, single Undo and idempotent scene objects");
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
