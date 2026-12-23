using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Editor-only. Do not blanket-convert the 0.5 you see in the Inspector:
// HDRP uses mask alpha + remap for textured surfaces. A single rifle atlas, for
// example, contains very different finishes; it must retain its authored mask.
public static class GraphicsMaterialCalibrator
{
    const string Port = "Assets/Resources/PortMaterials/Generated/";
    const string Maps = "Assets/Resources/PortMaterials/Maps/";
    const string Survey = "Assets/Resources/FieldSurvey/";
    const string Ground = "Assets/Resources/Sector17/GroundSurvey/";
    public const string HandPath = "Assets/Resources/Sector17/DClassHandSurface.mat";

    readonly struct Rule
    {
        public readonly string group, path;
        public readonly float smooth, lo, hi;
        public Rule(string group,string path,float smooth,float lo,float hi)
        { this.group=group; this.path=path; this.smooth=smooth; this.lo=lo; this.hi=hi; }
    }

    // Small auditable allowlist: no subassets, Packages, imported model materials,
    // water, nails, windows, decals, enamel, or clean/burnished metal.
    static readonly Rule[] Rules = {
        new Rule("concrete",Port+"Concrete.mat",.13f,.06f,.18f),
        new Rule("concrete",Port+"Rock.mat",.16f,.09f,.22f),
        new Rule("concrete",Port+"Asphalt.mat",.14f,.09f,.22f),
        new Rule("concrete",Port+"Dirt.mat",.12f,.07f,.19f),
        new Rule("concrete",Survey+"SurveyRock.mat",.16f,.09f,.22f),
        new Rule("wood",Port+"Wood.mat",.16f,.09f,.24f),
        new Rule("wood",Port+"Bark.mat",.13f,.075f,.21f),
        new Rule("wood",Port+"Grass.mat",.15f,.10f,.21f),
        new Rule("wood",Survey+"SurveyBark.mat",.15f,.08f,.22f),
        new Rule("wood",Survey+"BirchBark.mat",.16f,.09f,.24f),
        new Rule("wood",Survey+"SurveyFoliage.mat",.15f,.105f,.21f),
        new Rule("wood",Survey+"BirchLeaves.mat",.15f,.10f,.20f),
        new Rule("wood",Survey+"SparseEvergreen.mat",.09f,.06f,.16f),
        new Rule("wood",Ground+"FieldMeadow.mat",.10f,.06f,.16f),
        new Rule("wood",Ground+"DuneSedge.mat",.12f,.08f,.18f),
        new Rule("cloth",Port+"Cloth.mat",.12f,.05f,.18f),
        new Rule("metal",Port+"RustSteel.mat",.32f,.25f,.45f),
        new Rule("skin",HandPath,.23f,.18f,.28f)
    };
    public static int Apply(string category,bool addMaps)
    {
        int count=0;
        foreach(var r in Rules) {
            if(r.group!=category) continue;
            Material m=AssetDatabase.LoadAssetAtPath<Material>(r.path);
            if(!m || !m.HasProperty("_Smoothness") || AssetDatabase.IsSubAsset(m)) continue;
            bool changed=false;
            void Touch() {
                if(changed) return;
                Undo.RecordObject(m,"Sector 17: калибровка PBR");
                changed=true;
            }
            void Scalar(string property,float value) {
                if(m.HasProperty(property) && Mathf.Abs(m.GetFloat(property)-value)>.0001f) { Touch(); m.SetFloat(property,value); }
            }
            Scalar("_Smoothness",r.smooth);
            // Without a mask HDRP evaluates _Smoothness, not these remap values.
            if(m.HasProperty("_MaskMap") && m.GetTexture("_MaskMap")!=null) {
                Scalar("_SmoothnessRemapMin",r.lo); Scalar("_SmoothnessRemapMax",r.hi);
            }
            if(addMaps && r.group!="skin") {
                string baseName=Path.GetFileNameWithoutExtension(r.path);
                string root=r.path.StartsWith(Port,StringComparison.Ordinal) ? Maps : Path.GetDirectoryName(r.path).Replace('\\','/')+"/";
                if(m.HasProperty("_NormalMap") && !m.GetTexture("_NormalMap")) {
                    var normal=FindMap(root,baseName+"_Normal",true);
                    if(normal) { Touch(); m.SetTexture("_NormalMap",normal); m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_NORMALMAP_TANGENT_SPACE"); }
                }
                // HDRP detail is packed (R albedo, G/A normal Y/X, B smoothness).
                // Never assign a generic albedo, tangent normal or URP detail map here.
                if(m.HasProperty("_DetailMap") && !m.GetTexture("_DetailMap")) {
                    var detail=FindMap(root,baseName+"_DetailHDRP",false);
                    if(detail) {
                        Touch(); m.SetTexture("_DetailMap",detail); m.EnableKeyword("_DETAIL_MAP");
                        m.SetTextureScale("_DetailMap",new Vector2(4,4));
                        Scalar("_DetailAlbedoScale",.18f); Scalar("_DetailNormalScale",.27f);
                        Scalar("_DetailSmoothnessScale",.08f);
                    }
                }
            }
            if(changed) { EditorUtility.SetDirty(m); count++; }
        }
        return count;
    }

    static Texture2D FindMap(string folder,string stem,bool normal)
    {
        Texture2D match=null;
        foreach(string ext in new[]{".png",".jpg",".tga",".tif",".exr"}) {
            string path=folder+stem+ext;
            if(!File.Exists(path)) continue;
            var imp=AssetImporter.GetAtPath(path) as TextureImporter;
            if(!imp || (normal ? imp.textureType!=TextureImporterType.NormalMap :
                       imp.textureType!=TextureImporterType.Default || imp.sRGBTexture)) continue;
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(match && tex) return null; // ambiguous source: keep the current binding untouched
            if(tex) match=tex;
        }
        return match;
    }

    // One-time project provisioning for automated builds of this patch. The
    // normal editor buttons never create/delete assets or force-save a scene.
    public static void ApplyReleaseCalibration()
    {
        if(!AssetDatabase.LoadAssetAtPath<Material>(HandPath)) {
            if(File.Exists(HandPath)) throw new InvalidOperationException("Existing hand material could not be loaded.");
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/Sector17/HandSkin.shadergraph");
            if(!shader) throw new InvalidOperationException("HDRP hand shader was not imported.");
            var m=new Material(shader){name="DClassHandSurface"};
            if(!m.HasProperty("_Smoothness")) throw new InvalidOperationException("Missing hand shader smoothness.");
            m.SetFloat("_Smoothness",.23f);
            AssetDatabase.CreateAsset(m,HandPath);
        }
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Sector 17: калибровка PBR");
        try {
            int changes=0;
            foreach(string k in new[]{"concrete","wood","cloth","skin","metal"}) changes+=Apply(k,true);
            Undo.FlushUndoRecordObjects();
            foreach(var r in Rules) {
                var m=AssetDatabase.LoadAssetAtPath<Material>(r.path);
                if(!m || !m.HasProperty("_Smoothness") || Mathf.Abs(m.GetFloat("_Smoothness")-r.smooth)>.0001f)
                    throw new InvalidOperationException("PBR calibration missing: "+r.path);
                AssetDatabase.SaveAssetIfDirty(m);
            }
            Debug.Log("Sector17 HDRP PBR: "+changes+" changed, "+Rules.Length+" materials verified.");
        } finally { Undo.CollapseUndoOperations(group); }
    }
}
