using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17.Editor
{
    /// <summary>Explicit, repeatable import of the authored Items_Rust art only. Never creates a gameplay prefab or edits a scene.</summary>
    public static class ItemsRustArtImport
    {
        const string Models = "Assets/Models/Items_Rust/";
        const string Textures = "Assets/Textures/Items_Rust/";
        const string Mats = "Assets/Materials/Items_Rust";
        const string Source = "ArtSource/Items_Rust/";
        [Serializable] sealed class Palette { public Entry[] materials; }
        [Serializable] sealed class Entry { public string name, tile, tint; public float alpha, ior, glow, normal, smin, smax, metal; }
        [Serializable] sealed class Assembly { public Model[] items; }
        [Serializable] sealed class Model { public string model; public Piece[] pieces; }
        [Serializable] sealed class Piece { public string name; public string[] materials; }

        static T Json<T>(string filename) => JsonUtility.FromJson<T>(File.ReadAllText(Source + filename));
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException("Items_Rust: " + message); }
        static string MatPath(string name) => Mats + "/" + name + ".mat";
        static string TexturePath(string tile, string type)
        {
            string stem = Textures + tile + "_" + type;
            if (File.Exists(stem + ".png")) return stem + ".png";
            Need(type == "Base" && File.Exists(stem + ".jpg"), "missing " + stem);
            return stem + ".jpg";
        }
        static void FixTexture(string path, string role, bool repair)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            Need(ti != null, "not a texture: " + path);
            var expected = role == "Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool asColor = role == "Base";
            if (repair && (ti.textureType != expected || ti.sRGBTexture != asColor ||
                           (role == "Mask" && ti.alphaSource != TextureImporterAlphaSource.FromInput)))
            {
                ti.textureType = expected; ti.sRGBTexture = asColor;
                if (role == "Mask") ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.SaveAndReimport(); ti = (TextureImporter)AssetImporter.GetAtPath(path);
            }
            Need(ti.textureType == expected && ti.sRGBTexture == asColor &&
                (role != "Mask" || ti.alphaSource == TextureImporterAlphaSource.FromInput), "wrong import role: " + path);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Need(tex && tex.width > 0 && tex.height > 0, "could not import texture: " + path);
            // Imported resolution may be reduced by the Editor's active global mipmap setting.
            ti.GetSourceTextureWidthAndHeight(out var w, out var h);
            Need(w == 2048 && h == 2048, "expected 2K source: " + path);
        }
        static void MaterialPass(Entry e, Shader shader, bool repair)
        {
            string path=MatPath(e.name);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m && repair) { m = new Material(shader); m.name=e.name; AssetDatabase.CreateAsset(m,path); }
            Need(m && m.shader == shader, "missing or conflicting material: " + path);
            var bc = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(e.tile,"Base"));
            var nm = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(e.tile,"Normal"));
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(e.tile,"Mask"));
            Need(ColorUtility.TryParseHtmlString("#" + e.tint, out var tint),"bad authored tint " + e.name);
            if (repair)
            {
                // All UV densities and atlas regions are already authored in the FBX. Do not double-tile.
                tint.a=e.alpha;
                m.SetColor("_BaseColor",tint);
                m.SetTexture("_BaseColorMap",bc); m.SetTexture("_NormalMap",nm); m.SetTexture("_MaskMap",mask);
                m.SetFloat("_NormalScale",e.normal); m.SetFloat("_NormalMapSpace",0);
                m.SetFloat("_MetallicRemapMin",0); m.SetFloat("_MetallicRemapMax",e.metal);
                m.SetFloat("_SmoothnessRemapMin",e.smin); m.SetFloat("_SmoothnessRemapMax",e.smax);
                m.SetFloat("_SurfaceType",e.alpha < 1 ? 1 : 0); m.SetFloat("_BlendMode",0);
                m.SetFloat("_Ior",e.ior); m.SetFloat("_AlphaCutoffEnable",0);
                m.renderQueue = e.alpha < 1 ? (int)UnityEngine.Rendering.RenderQueue.Transparent : (int)UnityEngine.Rendering.RenderQueue.Geometry;
                HDMaterial.SetEmissiveColor(m, e.glow > 0 ? new Color(tint.linear.r,tint.linear.g,tint.linear.b)*e.glow : Color.black);
                Need(HDMaterial.ValidateMaterial(m),"invalid HDRP material " + e.name); EditorUtility.SetDirty(m);
            }
            Need(m.GetTexture("_BaseColorMap")==bc && m.GetTexture("_NormalMap")==nm && m.GetTexture("_MaskMap")==mask &&
                 Mathf.Approximately(m.GetFloat("_NormalScale"),e.normal) &&
                 Mathf.Approximately(m.GetFloat("_SurfaceType"),e.alpha<1?1:0) &&
                 Mathf.Approximately(m.GetFloat("_MetallicRemapMax"),e.metal) &&
                 Mathf.Approximately(m.GetFloat("_SmoothnessRemapMin"),e.smin) &&
                 Mathf.Approximately(m.GetFloat("_SmoothnessRemapMax"),e.smax),"material bindings " + e.name);
        }
        static void ModelPass(Model entry, Dictionary<string,Entry> palette, bool repair)
        {
            var path=Models+entry.model+".fbx";
            var mi=AssetImporter.GetAtPath(path) as ModelImporter; Need(mi!=null,"missing FBX " + path);
            var slotNames=entry.pieces.SelectMany(x=>x.materials).Distinct().ToArray();
            var remaps=mi.GetExternalObjectMap();
            bool changed=false;
            foreach(string slot in slotNames)
            {
                Need(palette.ContainsKey(slot),"unknown authored material " + slot);
                var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),slot);
                var mat=AssetDatabase.LoadAssetAtPath<Material>(MatPath(slot)); Need(mat,"absent material " + slot);
                if (remaps.TryGetValue(id,out var old) && old==mat) continue;
                Need(repair && !old,"conflicting external material remap or missing mapping: "+path+" / "+slot);
                mi.AddRemap(id,mat); changed=true;
            }
            if(changed) mi.SaveAndReimport();
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path); Need(asset,"missing Unity object: "+path);
            var renderers=asset.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("SM_",StringComparison.Ordinal)).ToArray();
            Need(renderers.Length==entry.pieces.Length,"unexpected renderable piece count "+path);
            foreach(var piece in entry.pieces)
            {
                var renderer=renderers.SingleOrDefault(r=>r.name==piece.name); Need(renderer,"missing "+piece.name);
                var mesh=renderer.GetComponent<MeshFilter>(); Need(mesh && mesh.sharedMesh && mesh.sharedMesh.vertexCount>0, "empty "+piece.name);
                // Unity may reorder original material slots; look each one up by its actual external material asset.
                var materials=renderer.sharedMaterials;
                Need(materials.Length>0 && materials.All(m=>m && piece.materials.Contains(m.name) &&
                    AssetDatabase.GetAssetPath(m)==MatPath(m.name)) && piece.materials.Distinct().All(n=>materials.Any(m=>m.name==n)),
                    "wrong external material on visible mesh "+piece.name);
            }
        }
        [MenuItem("Sector 17/Art/Import item art (no gameplay changes)")]
        public static void Apply(){ Run(true); }
        [MenuItem("Sector 17/Art/Validate item art (read only)")]
        public static void Verify(){ Run(false); }
        static void Run(bool repair)
        {
            var rows=Json<Palette>("materials.json").materials;
            var entries=Json<Assembly>("assembly.json").items;
            var shader=Shader.Find("HDRP/Lit"); Need(shader,"HDRP/Lit shader unavailable");
            var palette=rows.ToDictionary(x=>x.name,StringComparer.Ordinal);
            var tiles=rows.Select(x=>x.tile).Distinct().ToArray();
            Need(entries.Length>0 && tiles.Length>0,"empty source inventory");
            foreach(string tile in tiles)
                foreach(string role in new[]{"Base","Normal","Mask"}) FixTexture(TexturePath(tile,role),role,repair);
            if(repair && !AssetDatabase.IsValidFolder(Mats))
            { Need(AssetDatabase.IsValidFolder("Assets/Materials"),"missing Materials parent"); AssetDatabase.CreateFolder("Assets/Materials","Items_Rust"); }
            foreach(var entry in rows) MaterialPass(entry,shader,repair);
            if(repair) AssetDatabase.SaveAssets();
            foreach(var entry in entries) ModelPass(entry,palette,repair);
            Debug.LogFormat("ITEMS_RUST_ART_{0}_OK: {1} FBX, {2} HDRP/Lit materials, {3} maps; no runtime binding.",
                repair?"IMPORT":"VERIFY", entries.Length,rows.Length,3*tiles.Length);
        }
    }
}