using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17.Editor
{
    // One directory can contain several material sets. A resolution suffix is part of the key.
    public sealed class WeaponMaskPacker : EditorWindow
    {
        internal const string Root = "Assets/Models/NewWeapons";
        static readonly Regex Names = new Regex(
            @"^(?:(.+?)[_. -])?(metallic|metalness|metal|ao|ambient[ _-]?occlusion|roughness|rough|albedo|base[ _-]?color|diffuse|diff|normal|normalgl|nor_gl|alpha)([_. -]\d+k)?\.(png|jpe?g)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        DefaultAsset folder;
        [MenuItem("Sector 17/Weapons/HDRP Mask Map Packer")]
        static void Open() => GetWindow<WeaponMaskPacker>("HDRP Mask Map");

        void OnEnable() => folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(Root);

        void OnGUI()
        {
            folder = (DefaultAsset)EditorGUILayout.ObjectField("Папка наборов", folder, typeof(DefaultAsset), false);
            EditorGUILayout.HelpBox("PNG/JPG с общим именем и суффиксами Metallic, AO, Roughness, Albedo и Normal (OpenGL). " +
                "Поиск включает подпапки. Повторный запуск обновит только файлы в Generated и настройки импорта карт.", MessageType.Info);
            string path = AssetDatabase.GetAssetPath(folder);
            using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(path) || !(path == Root || path.StartsWith(Root + "/"))))
                if (GUILayout.Button("Собрать Mask Map и HDRP/Lit"))
                    Debug.Log($"HDRP/Lit: обработано наборов — {PackFolder(path)}");
        }

        static string Channel(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "metal": case "metalness": case "metallic": return "metal";
                case "roughness": case "rough": return "rough";
                case "nor_gl": case "normalgl": case "normal": return "normal";
                case "diff": case "diffuse": case "albedo": case "basecolor": case "base_color":
                case "base color": case "base-color": return "base";
                case "alpha": return "alpha";
                default: return "ao";
            }
        }

        internal static int PackFolder(string path)
        {
            var groups = new Dictionary<string, Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { path }))
            {
                string file = AssetDatabase.GUIDToAssetPath(guid);
                var m = Names.Match(Path.GetFileName(file));
                if (!m.Success || file.Contains("/Generated/")) continue;
                string prefix = m.Groups[1].Success ? m.Groups[1].Value : "Weapon";
                string key = file.Substring(0, file.LastIndexOf('/')) + "/Generated/" + prefix + m.Groups[3].Value;
                if (!groups.TryGetValue(key, out var set)) groups.Add(key, set = new Dictionary<string,string>());
                if (!set.TryAdd(Channel(m.Groups[2].Value), file))
                    throw new InvalidDataException("Повтор карты в наборе " + key + " · " + file);
            }
            int count = 0;
            foreach (var group in groups)
            {
                var files = group.Value;
                if (!files.ContainsKey("metal") || !files.ContainsKey("ao") || !files.ContainsKey("rough"))
                {
                    Debug.LogWarning("Пропущен неполный набор Metallic/AO/Roughness · " + group.Key);
                    continue;
                }
                Pack(group.Key, files);
                count++;
            }
            AssetDatabase.SaveAssets();
            return count;
        }

        // Decode the original bytes, independent of sRGB, GPU compression, mip limits and Read/Write.
        static Color32[] Read(string path, ref int width, ref int height)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!image.LoadImage(File.ReadAllBytes(path))) throw new InvalidDataException(path);
                if (width > 0 && (image.width != width || image.height != height))
                    throw new InvalidDataException("У карт разные размеры · " + path);
                width = image.width;
                height = image.height;
                return image.GetPixels32();
            }
            finally { DestroyImmediate(image); }
        }

        internal static Color32 Mask(byte metal, byte ao, byte rough) => new Color32(metal, ao, 255, (byte)(255 - rough));

        static Texture2D Import(string path, bool color, bool normal = false)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture != color ||
                importer.alphaIsTransparency || importer.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                importer.textureType = type;
                importer.sRGBTexture = color;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D Write(string path, Color32[] pixels, int width, int height, bool color)
        {
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false, !color);
            try
            {
                image.SetPixels32(pixels);
                image.Apply(false);
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { DestroyImmediate(image); }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return Import(path, color);
        }

        static void Pack(string key, Dictionary<string,string> files)
        {
            var shader = Shader.Find("HDRP/Lit");
            if (!shader) throw new InvalidOperationException("Не найден HDRP/Lit");
            int w = 0, h = 0;
            var packed = Read(files["metal"], ref w, ref h);
            var ao = Read(files["ao"], ref w, ref h);
            var rough = Read(files["rough"], ref w, ref h);
            for (int i = 0; i < packed.Length; i++) packed[i] = Mask(packed[i].r, ao[i].r, rough[i].r);
            string parent = key.Substring(0, key.LastIndexOf("/Generated/", StringComparison.Ordinal));
            if (!AssetDatabase.IsValidFolder(parent + "/Generated")) AssetDatabase.CreateFolder(parent, "Generated");
            foreach (var entry in files) Import(entry.Value, entry.Key == "base", entry.Key == "normal");
            Texture2D albedo = null;
            bool cutout = files.ContainsKey("alpha") && files.ContainsKey("base");
            if (cutout)
            {
                int cw = 0, ch = 0;
                var rgba = Read(files["base"], ref cw, ref ch);
                var alpha = Read(files["alpha"], ref cw, ref ch);
                for (int i = 0; i < rgba.Length; i++) rgba[i].a = alpha[i].r;
                albedo = Write(key + "_Cutout.png", rgba, cw, ch, true);
            }
            else if (files.TryGetValue("base", out string color)) albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(color);
            var mask = Write(key + "_MaskMap.png", packed, w, h, false);
            string path = key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseColorMap", albedo);
            mat.SetTexture("_MaskMap", mask);
            mat.SetTexture("_NormalMap", files.TryGetValue("normal", out string n) ? AssetDatabase.LoadAssetAtPath<Texture2D>(n) : null);
            mat.SetFloat("_AlphaCutoffEnable", cutout ? 1 : 0);
            if (!HDMaterial.ValidateMaterial(mat)) throw new InvalidOperationException("HDRP/Lit · " + path);
            EditorUtility.SetDirty(mat);
        }
    }
}
