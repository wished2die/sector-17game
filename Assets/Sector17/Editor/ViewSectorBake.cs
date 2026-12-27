using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sector17
{
    public static class ViewSectorBake
    {
        const string Range = "Assets/Scenes/RustEnvironmentQA.unity";
        const string Source = "Assets/Sector17/RustEnvironment048/Generated/Prefabs/";
        const string Proxies = "Assets/Sector17/RustEnvironment048/Generated/Physics/";
        const string ResourcesRoot = "Assets/Resources/";
        const string Models = "Sector17/ViewSectors/";
        static readonly string[] Roots = {"rt_Forest_Real_Pines_And_Spruce", "rt_Roadside_Rocks_And_Logs"};

        [MenuItem("Sector 17/View streaming/Bake and validate")]
        public static void Bake() => Run(true);

        [MenuItem("Sector 17/View streaming/Validate scenes")]
        public static void Validate() => Run(false);

        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidDataException(message);
        }

        static void Run(bool bake)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop Play Mode before baking");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "Save edited scenes before baking");
            try
            {
                if (bake)
                {
                    var scene = EditorSceneManager.OpenScene(Range);
                    Convert(scene);
                }
                Audit();
                PortBuild.ValidateProductionSettings();
            }
            finally
            {
                if (setup.Length > 0 && setup.All(s => !string.IsNullOrEmpty(s.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static Transform[] Groups(Scene scene) => Roots.Select(name =>
            scene.GetRootGameObjects().Single(go => go.name == name).transform).ToArray();

        internal static void Convert(Scene scene)
        {
            if(!AssetDatabase.IsValidFolder(Proxies.TrimEnd('/')) ||
               !AssetDatabase.IsValidFolder((ResourcesRoot+Models).TrimEnd('/')))
            {
                Directory.CreateDirectory(Proxies);
                Directory.CreateDirectory(ResourcesRoot + Models);
                AssetDatabase.Refresh();
            }
            var groups = Groups(scene);
            var anchors = groups.SelectMany(g => g.Cast<Transform>()).ToArray();
            var models = new Dictionary<string, ViewSectorModel>();
            var proxies = new Dictionary<string, GameObject>();
            int initial = groups.Sum(g => g.GetComponentsInChildren<Collider>(true).Length);
            foreach (var tr in anchors)
            {
                var old = tr.gameObject;
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old);
                string id = Path.GetFileNameWithoutExtension(path);
                Require(path == Source + id + ".prefab" || path == Proxies + id + ".prefab", "Unknown range placement " + path);
                if (!proxies.TryGetValue(id, out var proxy))
                {
                    proxy = MakeGroup(id, out var model);
                    proxies.Add(id, proxy);
                    models.Add(id, model);
                }
                if (path.StartsWith(Proxies, StringComparison.Ordinal)) continue;
                Require(old.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                        old.GetComponentsInChildren<Collider>(true).All(c => !c.isTrigger),
                        "Refusing to replace gameplay placement " + old.name);
                var placed = (GameObject)PrefabUtility.InstantiatePrefab(proxy, tr.parent);
                placed.name = old.name;
                placed.transform.SetLocalPositionAndRotation(tr.localPosition, tr.localRotation);
                placed.transform.localScale = tr.localScale;
                placed.transform.SetSiblingIndex(tr.GetSiblingIndex());
                placed.SetActive(old.activeSelf);
                PrefabUtility.RecordPrefabInstancePropertyModifications(placed.transform);
                Object.DestroyImmediate(old);
            }
            Require(initial > 0 && initial == groups.Sum(g => g.GetComponentsInChildren<Collider>(true).Length),
                "Collider count changed during conversion");
            Require(EditorSceneManager.SaveScene(scene), "Cannot save converted range");
            AssetDatabase.SaveAssets();
            // The player can also reach assets through manually assigned scene and Resources references.
            // Never unload a collider mesh or an asset that another group / gameplay scene may still use.
            var entries = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") &&
                (p.EndsWith(".unity") || p.Contains("/Resources/") && !p.StartsWith(ResourcesRoot + Models)) &&
                !AssetDatabase.IsValidFolder(p)).ToArray();
            var shared = new HashSet<string>(AssetDatabase.GetDependencies(entries, true));
            var owners = new Dictionary<string, int>();
            foreach (var model in models.Values)
                foreach (string dep in AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(model), true))
                    owners[dep] = owners.TryGetValue(dep, out var count) ? count + 1 : 1;
            foreach (var model in models.Values)
            {
                var assets = model.parts.Select(p => (Object)p.mesh)
                    .Concat(model.parts.SelectMany(p => p.materials))
                    .Concat(model.parts.SelectMany(p => p.materials).SelectMany(m =>
                        m.GetTexturePropertyNames().Select(prop => m.GetTexture(prop))));
                model.exclusive = assets.Where(a => a && AssetDatabase.GetAssetPath(a).StartsWith("Assets/"))
                    .Distinct().Where(a => !shared.Contains(AssetDatabase.GetAssetPath(a)) &&
                        owners.TryGetValue(AssetDatabase.GetAssetPath(a), out var count) && count == 1).ToArray();
                EditorUtility.SetDirty(model);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"VIEW_BAKE groups={models.Count} placements={anchors.Length} colliders={initial} exclusive={models.Values.Sum(m => m.exclusive.Length)}");
        }

        static GameObject MakeGroup(string id, out ViewSectorModel model)
        {
            string key = Models + id;
            string file = ResourcesRoot + key + ".asset";
            model = AssetDatabase.LoadAssetAtPath<ViewSectorModel>(file);
            if (!model)
            {
                model = ScriptableObject.CreateInstance<ViewSectorModel>();
                AssetDatabase.CreateAsset(model, file);
            }
            var go = PrefabUtility.LoadPrefabContents(Source + id + ".prefab");
            try
            {
                var lod = go.GetComponent<LODGroup>();
                var levels = lod ? lod.GetLODs() : null;
                var renderers = lod ? levels.Select(l => l.renderers.Single()).ToArray() : go.GetComponentsInChildren<Renderer>(true);
                Require(renderers.Length > 0 && renderers.Length == go.GetComponentsInChildren<Renderer>(true).Length, id);
                var bounds = renderers[0].bounds;
                model.parts = new ViewSectorModel.Part[renderers.Length];
                model.hasLods = lod;
                model.exclusive = Array.Empty<Object>();
                if (lod) Object.DestroyImmediate(lod);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    var filter = r.GetComponent<MeshFilter>();
                    Require(filter && filter.sharedMesh && r.sharedMaterials.All(m => m), id + " invalid visual");
                    bounds.Encapsulate(r.bounds);
                    model.parts[i] = new ViewSectorModel.Part {
                        position = r.transform.position, rotation = r.transform.rotation, scale = r.transform.lossyScale,
                        transition = levels == null ? 0 : levels[i].screenRelativeTransitionHeight,
                        mesh = filter.sharedMesh, materials = r.sharedMaterials
                    };
                    Object.DestroyImmediate(r);
                    Object.DestroyImmediate(filter);
                }
                foreach (var t in go.GetComponentsInChildren<Transform>(true).Reverse())
                    if (t != go.transform && t.childCount == 0 && t.GetComponents<Component>().Length == 1)
                        Object.DestroyImmediate(t.gameObject);
                var marker = go.AddComponent<ViewSectorAnchor>();
                marker.resource = key;
                marker.localBounds = bounds;
                EditorUtility.SetDirty(model);
                AssetDatabase.SetLabels(model, new[] {"ViewSector"});
                return PrefabUtility.SaveAsPrefabAsset(go, Proxies + id + ".prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(go); }
        }

        static void Audit()
        {
            var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/")).ToArray();
            var inventory = new List<string>();
            foreach (string path in paths.Where(p => p.EndsWith(".prefab")))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(prefab, path);
                inventory.Add($"prefab\t{path}\tcameras={prefab.GetComponentsInChildren<Camera>(true).Length}");
            }
            foreach (string path in paths.Where(p => p.EndsWith(".unity")))
            {
                var scene = EditorSceneManager.OpenScene(path);
                var roots = scene.GetRootGameObjects();
                var nodes = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
                int missing = nodes.Sum(n => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(n.gameObject));
                var cameras = roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true));
                string info = $"scene\t{path}\tobjects={nodes.Length} cameras={string.Join(",", cameras.Select(c => c.name))} missing={missing}";
                Debug.Log("VIEW_AUDIT " + info);
                inventory.Add(info);
                Require(missing == 0, info);
                if (path != Range) continue;
                var groups = Groups(scene);
                var anchors = groups.SelectMany(g => g.GetComponentsInChildren<ViewSectorAnchor>()).ToArray();
                Require(anchors.Length == groups.Sum(g => g.childCount) && anchors.Length > 0 &&
                    groups.All(g => g.GetComponentsInChildren<Renderer>(true).Length == 0), "Unbaked visuals in range");
                foreach (var anchor in anchors)
                {
                    var model = Resources.Load<ViewSectorModel>(anchor.resource);
                    Require(anchor.localBounds.size.sqrMagnitude > 0 && model && model.parts.Length > 0 &&
                        model.parts.All(p => p.mesh && p.materials.All(m => m)) &&
                        anchor.GetComponentInChildren<Collider>(), "Broken binding " + anchor.name);
                }
                Require(!AssetDatabase.GetDependencies(path, true).Any(p => p.StartsWith(ResourcesRoot + Models)),
                        "Direct reference to a streaming model");
                Debug.Log($"VIEW_VALIDATED anchors={anchors.Length} proxies={groups.Sum(g => g.GetComponentsInChildren<Collider>().Length)}");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/ViewStreamingInventory.tsv", inventory);
        }
    }
}
