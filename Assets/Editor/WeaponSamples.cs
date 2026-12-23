using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sector17.Editor
{
    // Poly Haven's FBXs are presentation layouts. Select only the pieces for one held prop.
    public static class WeaponSamples
    {
        const string Pistol = "service_pistol", Rifle = "bolt_action_rifle_7_62";
        internal const string Preview = WeaponPrefabMigrator.Destination + "Preview/";
        const string Toggle = "Sector 17/Weapons/Preview in Play Mode";

        [MenuItem(Toggle)]
        static void TogglePreview() => WeaponViewmodel.EditorPreview = !WeaponViewmodel.EditorPreview;

        [MenuItem(Toggle, true)]
        static bool PreviewAvailable()
        {
            Menu.SetChecked(Toggle, WeaponViewmodel.EditorPreview);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
        static string PathFor(string id) => WeaponMaskPacker.Root + "/" + id + "/";
        static T Load<T>(string file) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(file) ?? throw new FileNotFoundException(file);

        [MenuItem("Sector 17/Weapons/Prepare Poly Haven previews")]
        public static void Prepare()
        {
            WeaponMaskPacker.PackFolder(PathFor(Pistol).TrimEnd('/'));
            WeaponMaskPacker.PackFolder(PathFor(Rifle).TrimEnd('/'));
            if (!AssetDatabase.IsValidFolder(Preview.TrimEnd('/')))
            {
                Directory.CreateDirectory(Preview);
                AssetDatabase.Refresh();
            }
            Make(Pistol, "pistol_service", ConfigurePistol);
            Make(Rifle, "sniper_field", ConfigureRifle);
            AssetDatabase.SaveAssets();
            Verify();
        }

        static void Make(string id, string code, Action<WeaponViewmodel,Transform> configure)
        {
            string path = Preview + code + ".prefab";
            if (File.Exists(path)) return; // Do not overwrite tuned points.
            var model = Load<GameObject>(PathFor(id) + id + "_2k.fbx");
            var material = Load<Material>(PathFor(id) + "Generated/" + id + "_2k.mat");
            WeaponPrefabMigrator.Create(null, null, model, material, path, (view, art) =>
            {
                PrefabUtility.UnpackPrefabInstance(art.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                art.localRotation = Quaternion.Euler(0, 90, 0);
                configure(view, art);
            });
        }

        static void ConfigurePistol(WeaponViewmodel view, Transform art)
        {
            const float size = 1.55f;
            art.localScale = Vector3.one * size;
            foreach (var t in art.Cast<Transform>().ToArray())
                if (!(t.name.EndsWith("_a") || t.name.EndsWith("_loaded"))) Object.DestroyImmediate(t.gameObject);
            view.Slide = art.Find(Pistol + "_slide_a");
            view.Magazine = art.Find(Pistol + "_magazine_loaded");
            view.Magazine.localPosition = Vector3.zero;
            view.magazineOffset = new Vector3(-.055f, -.205f, -.04f);
            view.slideTravel = .041f;
            view.gripRadius = .019f;
            view.MuzzlePoint.localPosition = size * new Vector3(0, .061f, .175f);
            view.ShellEjection.localPosition = size * new Vector3(.014f, .061f, .058f);
            view.AimPoint.localPosition = size * new Vector3(0, .080f, .149f);
            view.RightHandGrip.localPosition = size * new Vector3(0, -.006f, 0);
            view.RightHandGrip.localRotation = Quaternion.Euler(15, 0, 0);
            FitSupport(view, true);
        }

        static void ConfigureRifle(WeaponViewmodel view, Transform art)
        {
            const float size = 2.38f;
            art.localScale = Vector3.one * size;
            Object.DestroyImmediate(art.Find(Rifle + "_bullet_54mm").gameObject);
            var trim = Load<Material>(PathFor(Rifle) + "Generated/" + Rifle + "_accesories_1k.mat");
            art.Find(Rifle + "_wrap").GetComponent<Renderer>().sharedMaterial = trim;
            var optic = art.Find(Rifle + "_scope").GetComponent<Renderer>();
            optic.sharedMaterials = new[] { trim, trim };
            view.Slide = new GameObject("Bolt").transform;
            view.Slide.SetParent(art, false);
            art.Find(Rifle + "_bolt_a").SetParent(view.Slide, false);
            art.Find(Rifle + "_bolt_b").SetParent(view.Slide, false);
            view.slideTravel = .15f;
            view.gripRadius = .021f;
            view.MuzzlePoint.localPosition = size * new Vector3(0, .051f, .597f);
            view.ShellEjection.localPosition = size * new Vector3(.018f, .055f, -.191f);
            view.AimPoint.localPosition = size * new Vector3(0, .086f, -.211f);
            view.RightHandGrip.localPosition = size * new Vector3(0, .002f, -.337f);
            view.RightHandGrip.localRotation = Quaternion.Euler(43, 0, 0);
            FitSupport(view, false);
        }

        static void FitSupport(WeaponViewmodel view, bool pistol)
        {
            // Orient fingers across the support surface and curl them towards it.
            var neutral = Quaternion.LookRotation(new Vector3(.34f,0,1), new Vector3(.17f,-1,0));
            var hand = pistol ? Quaternion.LookRotation(new Vector3(.83f,0,.56f), new Vector3(-.56f,0,.83f)) :
                Quaternion.LookRotation(new Vector3(.92f,.18f,.34f), Vector3.down);
            view.LeftHandGrip.localRotation = hand * Quaternion.Inverse(neutral);
            view.supportRadius = pistol ? .032f : .020f;
            view.LeftHandGrip.localPosition = pistol ? new Vector3(-.008f, -.028f, .021f) : new Vector3(0, .068f, .12f);
        }

        [MenuItem("Sector 17/Weapons/Verify previews")]
        public static void Verify()
        {
            foreach (string code in new[] { "pistol_service", "sniper_field" })
            {
                var view = Load<GameObject>(Preview + code + ".prefab").GetComponent<WeaponViewmodel>();
                if (!view.Valid() || !view.Slide || (code == "pistol_service" && !view.Magazine))
                    throw new InvalidDataException(code);
                foreach (var r in view.GetComponentsInChildren<MeshRenderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || m.shader.name != "HDRP/Lit" || !m.GetTexture("_BaseColorMap") ||
                        !m.GetTexture("_NormalMap") || !m.IsKeywordEnabled("_NORMALMAP") ||
                        !m.GetTexture("_MaskMap") || !m.IsKeywordEnabled("_MASKMAP") || m.GetTexture("_MaskMap").isDataSRGB)
                        throw new InvalidDataException("HDRP · " + r.name);
                }
                Debug.Log("FPS preview verified · " + code);
            }
            CheckMigration();
        }

        static void CheckMigration()
        {
            string scratch = "Assets/WeaponTest_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(scratch));
            try
            {
                string file = scratch + "/Old.prefab";
                if (!AssetDatabase.CopyAsset(Preview + "pistol_service.prefab", file)) throw new IOException(file);
                using (var scope = new PrefabUtility.EditPrefabContentsScope(file))
                {
                    var root = scope.prefabContentsRoot;
                    root.transform.Find("Visual").gameObject.AddComponent<AudioSource>().volume = .37f;
                    root.GetComponent<WeaponViewmodel>().MuzzlePoint.localPosition = Vector3.up;
                }
                var source = Load<GameObject>(file);
                var copy = WeaponPrefabMigrator.Create(source, "Visual", Load<GameObject>(PathFor(Rifle) + Rifle + "_2k.fbx"),
                    Load<Material>(PathFor(Rifle) + "Generated/" + Rifle + "_2k.mat"), scratch + "/New.prefab", null);
                var oldArt = copy.transform.Find("Visual");
                var data = copy.GetComponent<WeaponViewmodel>();
                if (!data || !data.Valid() || data.MuzzlePoint.localPosition != Vector3.up ||
                    !Mathf.Approximately(oldArt.GetComponent<AudioSource>().volume, .37f) ||
                    oldArt.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled) ||
                    !source.GetComponentsInChildren<MeshRenderer>().All(r => r.enabled) ||
                    !copy.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled))
                    throw new InvalidDataException("FPS prefab migration");
                using (var scope = new PrefabUtility.EditPrefabContentsScope(file))
                {
                    var root = scope.prefabContentsRoot;
                    var anchors = root.GetComponent<WeaponViewmodel>();
                    anchors.MuzzlePoint.name = "Muzzle";
                    anchors.AimPoint.name = "ADS";
                    Object.DestroyImmediate(anchors.ShellEjection.gameObject);
                    Object.DestroyImmediate(anchors);
                }
                var legacy = WeaponPrefabMigrator.Create(Load<GameObject>(file), "Visual",
                    Load<GameObject>(PathFor(Pistol) + Pistol + "_2k.fbx"),
                    Load<Material>(PathFor(Pistol) + "Generated/" + Pistol + "_2k.mat"), scratch + "/Legacy.prefab", null);
                var converted = legacy.GetComponent<WeaponViewmodel>();
                if (!converted.Valid() || converted.MuzzlePoint.parent.name != "Muzzle" ||
                    converted.AimPoint.parent.name != "ADS" || !converted.ShellEjection)
                    throw new InvalidDataException("FPS legacy markers");
                Debug.Log("FPS migration verified · references / audio / source renderers / legacy markers");
            }
            finally { AssetDatabase.DeleteAsset(scratch); }
        }
    }
}
