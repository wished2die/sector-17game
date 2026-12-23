using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Sector17.EditorTools
{
    // One authoring pass per project and installed user; never in a built player,
    // a package-import worker, an ordinary CI build or a prefab editing stage.
    [InitializeOnLoad]
    public static partial class AutoApplyRustGraphics
    {
        const string Command = "Tools/Re-apply Rust Graphics";
        const string FixtureScene = "Assets/Scenes/Expedition.unity";
        const float SunPitch = 18f, FogDensity = .008f;
        static bool queued, running;
        static int successfulRuns, skippedRuns;
        static string lastError;
        static string PrefKey => "Sector17.AutoApplyRustGraphics.v1." + PlayerSettings.productGUID +
            (QAToken == null ? "" : ".qa." + QAToken);
        static string PendingKey => PrefKey + ".pendingScene";
        // A batch verification must not consume the owner's first actual interactive open.
        static string QAToken
        {
            get
            {
                if (!Application.isBatchMode) return null;
                string[] args = Environment.GetCommandLineArgs();
                int n = Array.IndexOf(args, "-sector17-rust-qa-key");
                return n >= 0 && n + 1 < args.Length && Guid.TryParse(args[n + 1], out var id)
                    ? id.ToString("N") : null;
            }
        }

        static AutoApplyRustGraphics()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess() || (Application.isBatchMode && QAToken == null)) return;
            EditorSceneManager.sceneOpened += (_, __) => Queue();
            EditorSceneManager.sceneSaved += OnSceneSaved;
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) Queue(); };
            Queue(); // after asset import/domain reload; not inside an importer or static-constructor mutation
        }

        static void Queue()
        {
            if (running || queued) return;
            queued = true;
            EditorApplication.delayCall += Delayed;
        }

        static void Delayed()
        {
            queued = false;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Queue(); return; }
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode ||
                PrefabStageUtility.GetCurrentPrefabStage() != null || AssetDatabase.IsAssetImportWorkerProcess()) return;
            var scene = SceneManager.GetActiveScene();
            if (!Editable(scene) || (QAToken != null && scene.path != FixtureScene)) return;
            if (EditorPrefs.GetBool(PrefKey, false)) { skippedRuns++; return; }
            if (SessionState.GetString(PendingKey, "") == PendingId(scene)) return;
            try { Apply(scene, false); } catch (Exception ex) { lastError = ex.ToString(); Debug.LogException(ex); }
        }

        [MenuItem(Command)]
        public static void Reapply()
        {
            var scene = SceneManager.GetActiveScene();
            if (!Editable(scene)) { Debug.LogWarning("Sector 17: откройте обычную сцену вне Play Mode."); return; }
            try { Apply(scene, true); } catch (Exception ex) { lastError = ex.ToString(); Debug.LogException(ex); }
        }

        [MenuItem(Command, true)]
        static bool CanReapply() => !running && !EditorApplication.isUpdating && !EditorApplication.isCompiling &&
            !BuildPipeline.isBuildingPlayer && !EditorApplication.isPlayingOrWillChangePlaymode &&
            PrefabStageUtility.GetCurrentPrefabStage() == null && Editable(SceneManager.GetActiveScene());
        static bool Editable(Scene s) => s.IsValid() && s.isLoaded && !EditorSceneManager.IsPreviewScene(s);
        static string PendingId(Scene s) => s.handle.ToString();

        static void Apply(Scene scene, bool manual)
        {
            if (running || !CanReapply()) return;
            bool maySave = !scene.isDirty && !string.IsNullOrEmpty(scene.path)
                && scene.path.StartsWith("Assets/", StringComparison.Ordinal) && AssetDatabase.IsOpenForEdit(scene.path);
            running = true;
            try
            {
                // Both helpers are idempotent. Include the scene and project edits in the
                // same Undo group; do not close or replace any user's open editing scene.
                int changed = GraphicsUpgraderWindow.Edit("Apply Rust Graphics", () =>
                {
                    // The pipeline helper first detects HDRP, then sets Linear with an Undo record when needed.
                    VolumeProfile profile = RustGraphicsPipelineSetup.Apply();
                    if (!profile || AssetDatabase.GetAssetPath(profile) != RustGraphicsPipelineSetup.ProfilePath)
                        throw new InvalidOperationException("HDRP profile was not created at " + RustGraphicsPipelineSetup.ProfilePath);
                    GraphicsUpgraderWindow.ApplyMorning(profile, SunPitch, FogDensity);
                    foreach (var root in scene.GetRootGameObjects())
                        foreach (var c in root.GetComponentsInChildren<Camera>(false))
                            RustGraphicsPipelineSetup.ConfigureGameCamera(c);
                    int n = GraphicsAutoMaterialPass.ApplyAndSave();
                    if (!Configured(scene)) throw new InvalidOperationException("Не удалось проверить солнце, HDRP Volume или туман сцены.");
                    return n;
                });

                if (maySave && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Не удалось сохранить сцену " + scene.path);
                if (maySave)
                {
                    EditorPrefs.SetBool(PrefKey, true);
                    SessionState.EraseString(PendingKey);
                }
                else
                {
                    // Preset is visible in the user's dirty/unwritten scene now. Don't
                    // save their unrelated changes and don't claim durable success yet.
                    SessionState.SetString(PendingKey, PendingId(scene));
                }
                successfulRuns++;
                lastError = null;
                Debug.Log($"S17_RUST_AUTO_OK source={(manual ? "menu" : "delayCall")}; HDRP; Linear; materials changed={changed}; " +
                    $"scene={scene.name}; fog Exp2 {FogDensity}; sun X={SunPitch}; ambient=0.65; " +
                    (maySave ? "saved; first-open flag set." : "visible, not auto-saved; save this scene to finish."));
                SceneView.RepaintAll();
            }
            finally { running = false; }
        }

        static void OnSceneSaved(Scene scene)
        {
            if (running || SessionState.GetString(PendingKey, "") != PendingId(scene) ||
                SceneManager.GetActiveScene() != scene || !Configured(scene)) return;
            EditorPrefs.SetBool(PrefKey, true);
            SessionState.EraseString(PendingKey);
            Debug.Log("S17_RUST_AUTO_SAVED: verified after the user's scene save.");
        }

        static bool Configured(Scene scene)
        {
            if (SceneManager.GetActiveScene() != scene || PlayerSettings.colorSpace != ColorSpace.Linear) return false;
            var sun = RenderSettings.sun;
            if (!RenderSettings.fog || RenderSettings.fogMode != FogMode.ExponentialSquared ||
                !Mathf.Approximately(RenderSettings.fogDensity, FogDensity) ||
                !Mathf.Approximately(RenderSettings.ambientIntensity, RustMorningLight.Ambient) ||
                !sun || sun.gameObject.scene != scene || Mathf.Abs(Mathf.DeltaAngle(sun.transform.eulerAngles.x, SunPitch)) > .01f) return false;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(RustGraphicsPipelineSetup.ProfilePath);
            if (!profile) return false;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var v in root.GetComponentsInChildren<Volume>(false))
                    if (v.isActiveAndEnabled && v.isGlobal && v.weight > .99f && v.sharedProfile == profile) return true;
            return false;
        }
    }
}
