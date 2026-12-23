using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sector17.EditorTools
{
    // Both methods intentionally use distinct real Editor launches and the production
    // delayCall/menu. Invoke without -quit; update exits success/failure itself.
    public static partial class AutoApplyRustGraphics
    {
        public static void VerifyFirstBoot() => BeginQA(false);
        public static void VerifySecondBoot() => BeginQA(true);

        static void BeginQA(bool second)
        {
            if (!Application.isBatchMode || QAToken == null)
                throw new InvalidOperationException("Run in batchmode with -sector17-rust-qa-key <unique GUID>.");
            var old = SceneManager.GetActiveScene();
            if (old.IsValid() && old.isDirty) throw new InvalidOperationException("Unexpected dirty startup scene; QA cancelled.");
            if (EditorPrefs.GetBool(PrefKey, false) != second)
                throw new InvalidOperationException("Use a fresh GUID for run 1, the same GUID for run 2.");
            var scene = EditorSceneManager.OpenScene(FixtureScene, OpenSceneMode.Single);
            byte[] initial = System.IO.File.ReadAllBytes(FixtureScene);
            var timeout = EditorApplication.timeSinceStartup + 100;
            void Observe()
            {
                if (lastError == null && (second ? skippedRuns : successfulRuns) < 1
                    && EditorApplication.timeSinceStartup < timeout) return;
                EditorApplication.update -= Observe;
                int code = 0;
                try
                {
                    if (lastError != null) throw new InvalidOperationException(lastError);
                    if (!EditorPrefs.GetBool(PrefKey, false) || !Configured(scene) || scene.isDirty)
                        throw new InvalidOperationException("Missing persisted auto settings or first-open flag.");
                    if (!second)
                    {
                        if (successfulRuns != 1) throw new InvalidOperationException("Expected one real first-open application.");
                        GraphicsAutoMaterialPass.CheckPolicy();
                        Debug.Log("S17_RUST_FIRST_BOOT_OK real delayCall applied once; scene saved; QA-only EditorPrefs flag set");
                    }
                    else
                    {
                        if (skippedRuns < 1 || successfulRuns != 0 ||
                            !System.Linq.Enumerable.SequenceEqual(initial, System.IO.File.ReadAllBytes(FixtureScene)))
                            throw new InvalidOperationException("Second open changed the scene instead of skipping.");
                        if (!EditorApplication.ExecuteMenuItem(Command) || lastError != null ||
                            successfulRuns != 1 || !Configured(scene) || scene.isDirty)
                            throw new InvalidOperationException("Manual reapply through Tools did not complete. " + lastError);
                        int owned = 0;
                        foreach (var root in scene.GetRootGameObjects()) if (root.GetComponent<GraphicsMorningRig>()) owned++;
                        if (owned != 1) throw new InvalidOperationException("Preset rig was duplicated.");
                        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                        UnityEngine.Rendering.VolumeProfile unrelated = null;
                        try
                        {
                            SceneManager.SetActiveScene(temp);
                            var marker = new GameObject("Unrelated unsaved edit");
                            unrelated = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                            var unrelatedVolume = marker.AddComponent<UnityEngine.Rendering.Volume>();
                            unrelatedVolume.isGlobal = false;
                            unrelatedVolume.sharedProfile = unrelated;
                            var artistSun = new GameObject("Existing authored sun").AddComponent<Light>();
                            artistSun.type = LightType.Directional;
                            artistSun.transform.rotation = Quaternion.Euler(43f, 137f, 12f);
                            artistSun.intensity = 15432f;
                            artistSun.color = new Color(.2f, .6f, .8f);
                            artistSun.shadows = LightShadows.None;
                            float oldIntensity = artistSun.intensity;
                            Color oldColor = artistSun.color;
                            RenderSettings.sun = artistSun;
                            RenderSettings.fog = false;
                            RenderSettings.fogDensity = .052f;
                            RenderSettings.ambientIntensity = .91f;
                            if (Configured(temp)) throw new InvalidOperationException("Misconfigured scene fixture unexpectedly passes.");
                            EditorSceneManager.MarkSceneDirty(temp);
                            if (!EditorApplication.ExecuteMenuItem(Command) || lastError != null ||
                                successfulRuns != 2 || !Configured(temp) || !temp.isDirty ||
                                !string.IsNullOrEmpty(temp.path) || !marker || !unrelatedVolume || unrelatedVolume.isGlobal || unrelatedVolume.sharedProfile != unrelated)
                                throw new InvalidOperationException("Dirty, unnamed scene was not preserved. " + lastError);
                            var kept = artistSun.transform.eulerAngles;
                            if (RenderSettings.sun != artistSun || Mathf.Abs(Mathf.DeltaAngle(kept.y, 137f)) > .01f ||
                                Mathf.Abs(Mathf.DeltaAngle(kept.z, 12f)) > .01f || artistSun.color != oldColor ||
                                !Mathf.Approximately(artistSun.intensity, oldIntensity) || artistSun.shadows != LightShadows.None)
                                throw new InvalidOperationException("Authored sun yaw/roll, intensity, colour or shadows were overwritten.");
                        }
                        finally
                        {
                            SceneManager.SetActiveScene(scene);
                            EditorSceneManager.CloseScene(temp, true);
                            if (unrelated) UnityEngine.Object.DestroyImmediate(unrelated);
                            SessionState.EraseString(PendingKey);
                        }
                        Debug.Log("S17_RUST_SECOND_BOOT_OK real reopen skipped; menu reapplied with one rig; unrelated unsaved scene preserved");
                    }
                }
                catch (Exception ex) { code = 1; Debug.LogException(ex); }
                finally
                {
                    if (second) EditorPrefs.DeleteKey(PrefKey); // QA suffix only
                    EditorApplication.Exit(code);
                }
            }
            // InitializeOnLoad registered Delayed already (sceneOpened also queues
            // it). The observer never calls Apply, Delayed or Queue directly.
            EditorApplication.update += Observe;
        }
    }
}
