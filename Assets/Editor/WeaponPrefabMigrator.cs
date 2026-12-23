using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Sector17.Editor
{
    public sealed class WeaponPrefabMigrator : EditorWindow
    {
        internal const string Destination = "Assets/Resources/" + WeaponViewmodel.Folder;
        GameObject source, model;
        Material material;
        int visual;
        string[] paths;
        Vector3 offset, rotation;
        float scale = 1;

        [MenuItem("Sector 17/Weapons/Weapon Prefab Migrator")]
        static void Open() => GetWindow<WeaponPrefabMigrator>("FPS · Замена модели");

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Исходный префаб можно оставить пустым. В копии отключаются только MeshRenderer и SkinnedMeshRenderer выбранной ветки. Скрипты, звук и старые ссылки сохраняются.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            source = (GameObject)EditorGUILayout.ObjectField("Исходный префаб", source, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck() || paths == null)
            {
                visual = 0;
                if (source)
                {
                    paths = source.GetComponentsInChildren<Transform>(true)
                        .Where(t => t.GetComponentInChildren<MeshRenderer>(true) || t.GetComponentInChildren<SkinnedMeshRenderer>(true))
                        .Select(t => t == source.transform ? "." : AnimationUtility.CalculateTransformPath(t, source.transform))
                        .Prepend("Выберите ветку").ToArray();
                }
            }
            if (source) visual = EditorGUILayout.Popup("Ветка старого меша", visual, paths);
            model = (GameObject)EditorGUILayout.ObjectField("Новая модель", model, typeof(GameObject), false);
            material = (Material)EditorGUILayout.ObjectField("Единый материал", material, typeof(Material), false);
            offset = EditorGUILayout.Vector3Field("Смещение", offset);
            rotation = EditorGUILayout.Vector3Field("Поворот, градусы", rotation);
            scale = EditorGUILayout.FloatField("Масштаб", scale);
            EditorGUILayout.HelpBox("Ствол направлен по +Z, верх по +Y. После сохранения подправьте пять точек в Prefab Mode. Путь активации в игре — " + Destination + "<код>.prefab", MessageType.Info);
            using (new EditorGUI.DisabledScope(!model || scale <= 0 || (source && visual == 0)))
            {
                if (!GUILayout.Button("Сохранить новый префаб…")) return;
                string path = EditorUtility.SaveFilePanelInProject("Копия FPS", model.name + "_FPS", "prefab", "Выберите новое имя");
                if (string.IsNullOrEmpty(path)) return;
                Selection.activeObject = Create(source, source ? paths[visual] : null, model, material, path, (data, art) =>
                {
                    art.localPosition = offset;
                    art.localEulerAngles = rotation;
                    art.localScale = Vector3.one * scale;
                });
            }
        }

        static Transform Marker(Transform root, string name, Vector3 fallback, params string[] aliases)
        {
            var existing = root.GetComponentsInChildren<Transform>(true);
            Transform Find(string key) => existing.FirstOrDefault(t => t != root && t.name == key);
            var marker = Find(name);
            if (marker) return marker;
            var anchor = aliases.Select(Find).FirstOrDefault(t => t);
            marker = new GameObject(name).transform;
            marker.SetParent(anchor ? anchor : root, false);
            if (!anchor) marker.localPosition = fallback;
            return marker;
        }

        internal static GameObject Create(GameObject old, string path, GameObject model, Material material,
            string output, Action<WeaponViewmodel,Transform> configure)
        {
            if (File.Exists(output)) throw new IOException("Файл уже существует. Выберите новое имя · " + output);
            if (old && !AssetDatabase.GetAssetPath(old).EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("В качестве исходного объекта выберите .prefab");
            if (!model || !PrefabUtility.IsPartOfPrefabAsset(model)) throw new ArgumentException("Требуется импортированная модель или префаб");
            var root = old ? PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(old)) :
                new GameObject(Path.GetFileNameWithoutExtension(output));
            try
            {
                if (old)
                {
                    var branch = path == "." ? root.transform : root.transform.Find(path);
                    if (!branch) throw new ArgumentException("Не найдена ветка " + path);
                    foreach (var renderer in branch.GetComponentsInChildren<Renderer>(true))
                        if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer) renderer.enabled = false;
                }
                var data = root.GetComponent<WeaponViewmodel>() ?? root.AddComponent<WeaponViewmodel>();
                var art = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                art.name = GameObjectUtility.GetUniqueNameForSibling(root.transform, "Visual");
                if (material)
                    foreach (var r in art.GetComponentsInChildren<Renderer>(true))
                        if (r is MeshRenderer || r is SkinnedMeshRenderer)
                            r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();

                var t = root.transform;
                if (!data.MuzzlePoint) data.MuzzlePoint = Marker(t, "MuzzlePoint", new Vector3(0,.1f,.6f), "Дуло", "Muzzle");
                if (!data.ShellEjection) data.ShellEjection = Marker(t, "ShellEjection", new Vector3(.045f,.09f,.12f), "EjectionPort");
                if (!data.AimPoint) data.AimPoint = Marker(t, "AimPoint", new Vector3(0,.16f,.12f), "Линия визирования", "ADS");
                if (!data.LeftHandGrip) data.LeftHandGrip = Marker(t, "LeftHandGrip", new Vector3(-.03f,0,.32f), "Опора левой руки", "LeftGrip");
                if (!data.RightHandGrip) data.RightHandGrip = Marker(t, "RightHandGrip", Vector3.zero, "RightGrip", "Grip");
                var parts = art.GetComponentsInChildren<Transform>(true);
                data.Slide = parts.FirstOrDefault(p => p.name == "Slide" || p.name == "Bolt" || p.name == "Салазки");
                data.Magazine = parts.FirstOrDefault(p => p.name == "Magazine" || p.name == "Подача");
                configure?.Invoke(data, art.transform);
                if (PrefabUtility.IsPartOfPrefabInstance(art))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(art.transform);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(art);
                    foreach (var renderer in art.GetComponentsInChildren<Renderer>(true))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                var result = PrefabUtility.SaveAsPrefabAsset(root, output, out bool ok);
                if (!ok) throw new IOException("Не удалось сохранить " + output);
                return result;
            }
            finally
            {
                if (old) PrefabUtility.UnloadPrefabContents(root);
                else DestroyImmediate(root);
            }
        }
    }
}
