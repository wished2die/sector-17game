using System;
using Sector17.WorldMap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sector17.EditorTools
{
    /// <summary>Creates reusable assets without saving the open scene or replacing existing assets.</summary>
    public static class WorldMapPrefabSetup
    {
        const string Folder = "Assets/Prefabs/WorldMap";
        public const string ConfigPath = "Assets/Resources/Sector17/WorldMapConfig.asset";
        public const string PrefabPath = Folder + "/WorldMap.prefab";
        const string Menu = "Sector 17/World Map/Create reusable prefab";

        [MenuItem(Menu, true)]
        static bool CanCreate() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        [MenuItem(Menu)]
        public static void Create()
        {
            var existing = AssetDatabase.LoadMainAssetAtPath(PrefabPath);
            if (existing)
            {
                if (!(existing is GameObject go) || !go.GetComponent<WorldMapUIController>())
                    throw new InvalidOperationException("The prefab path is occupied: " + PrefabPath);
                Select(existing);
                return;
            }

            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "Sector17");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "WorldMap");
            var config = AssetDatabase.LoadAssetAtPath<WorldMapConfig>(ConfigPath);
            if (!config)
            {
                if (AssetDatabase.LoadMainAssetAtPath(ConfigPath))
                    throw new InvalidOperationException("The config path is occupied: " + ConfigPath);
                config = ScriptableObject.CreateInstance<WorldMapConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            var preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = EditorUtility.CreateGameObjectWithHideFlags("WorldMap", HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(root, preview);
                root.hideFlags = HideFlags.None;
                var fog = root.AddComponent<MapFogOfWar>();
                var markers = root.AddComponent<MapMarkerSystem>();
                var image = root.AddComponent<MapBackgroundCapture>();
                var ui = root.AddComponent<WorldMapUIController>();
                SetReferences(fog, ("config", config));
                SetReferences(markers, ("config", config));
                SetReferences(image, ("config", config));
                SetReferences(ui, ("config", config), ("fog", fog), ("markers", markers), ("background", image));
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
                if (!ok || !prefab) throw new InvalidOperationException("Could not save " + PrefabPath);
                Select(prefab);
            }
            finally
            {
                if (root) Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        static void SetReferences(Object component, params (string name, Object value)[] references)
        {
            using var obj = new SerializedObject(component);
            foreach (var (name, value) in references)
            {
                var field = obj.FindProperty(name);
                if (field == null || field.propertyType != SerializedPropertyType.ObjectReference)
                    throw new MissingFieldException(component.GetType().FullName, name);
                field.objectReferenceValue = value;
            }
            obj.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder(string parent, string leaf)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + leaf) &&
                string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, leaf)))
                throw new InvalidOperationException("Could not create " + parent + "/" + leaf);
        }

        static void Select(Object asset)
        {
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
    }
}
