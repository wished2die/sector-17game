using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Called by the one-shot Editor initializer, never at runtime or per frame.
public static class GraphicsAutoMaterialPass
{
    const float Threshold=.5f, Target=.15f;
    const string Smooth="_Smoothness", Gloss="_Glossiness";
    static readonly string[] Maps={
        // HDRP Lit / Layered Lit; alpha holds smoothness, red holds metallic.
        "_MaskMap","_MaskMap0","_MaskMap1","_MaskMap2","_MaskMap3",
        // Standard/URP and common custom PBR shaders.
        "_MetallicGlossMap","_SpecGlossMap","_SmoothnessMap","_SmoothnessTexture",
        "_GlossMap","_GlossinessMap","_MetallicMap","_MetallicTexture",
        "_RoughnessMap","_RoughnessTexture","_MetallicRoughnessMap",
        "_MetallicRoughnessTexture","_OcclusionRoughnessMetallicMap","_ORMMap"
    };

    static bool HasMap(Material m,string slot)
    {
        int i=m.shader.FindPropertyIndex(slot);
        return i>=0 && m.shader.GetPropertyType(i)==ShaderPropertyType.Texture && m.GetTexture(slot);
    }

    static bool AuthoredMap(Material m)
    {
        foreach(string slot in Maps) if(HasMap(m,slot)) return true;
        // Don't confuse an ordinary albedo with a source of smoothness:
        // only its explicit alpha-channel mode counts.
        bool alpha=m.IsKeywordEnabled("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A") ||
                   (m.HasProperty("_SmoothnessTextureChannel") && m.GetFloat("_SmoothnessTextureChannel")>.5f);
        if(alpha && (HasMap(m,"_BaseMap") || HasMap(m,"_MainTex") || HasMap(m,"_BaseColorMap"))) return true;
        // Packed HDRP detail B can also modulate smoothness.
        return HasMap(m,"_DetailMap") && m.HasProperty("_DetailSmoothnessScale") && m.GetFloat("_DetailSmoothnessScale")>0;
    }

    static bool EligibleScalar(Material m,string slot)
    {
        int i=m.shader.FindPropertyIndex(slot);
        if(i<0) return false;
        var t=m.shader.GetPropertyType(i);
        return (t==ShaderPropertyType.Float || t==ShaderPropertyType.Range)
            && m.GetFloat(slot)>=Threshold && (!m.isVariant || !m.IsPropertyLockedByAncestor(slot));
    }
    static bool IntentionalTransparentSurface(Material m)
    {
        // Alpha-tested leaves remain eligible; glass/water keeps intentional highlights.
        return m.GetTag("RenderType",false,"")=="Transparent"
            || (m.HasProperty("_SurfaceType") && m.GetFloat("_SurfaceType")>.5f)
            || (m.HasProperty("_Surface") && m.GetFloat("_Surface")>.5f)
            || m.shader.name.IndexOf("Water",StringComparison.OrdinalIgnoreCase)>=0;
    }
    enum Status { NotEligible, Mapped, Special, Changed }

    static Status Calibrate(Material m)
    {
        if(!m || !m.shader) return Status.NotEligible;
        bool smooth=EligibleScalar(m,Smooth),gloss=EligibleScalar(m,Gloss);
        if(!smooth && !gloss) return Status.NotEligible;
        if(AuthoredMap(m)) return Status.Mapped;
        if(IntentionalTransparentSurface(m)) return Status.Special;
        Undo.RecordObject(m,"Sector 17: матовая поверхность без карты");
        if(smooth) m.SetFloat(Smooth,Target);
        if(gloss) m.SetFloat(Gloss,Target);
        EditorUtility.SetDirty(m);
        return Status.Changed;
    }

    public static int ApplyAndSave()
    {
        int visited=0, changed=0, mapped=0, special=0, alreadyDirty=0;
        var edited=new List<Material>();
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Sector 17: матовые PBR-материалы");
        try {
            foreach(string path in AssetDatabase.GetAllAssetPaths()) {
                // A ModelImporter/FBX may contain materials; it is not a .mat in Assets.
                if(!path.StartsWith("Assets/",StringComparison.Ordinal)
                   || !path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)) continue;
                visited++;
                var m=AssetDatabase.LoadMainAssetAtPath(path) as Material;
                if(!m) { Debug.LogWarning("Sector17: unreadable material, skipped: "+path); continue; }
                // Do not save an artist's existing uncommitted Inspector edits together with ours.
                if(EditorUtility.IsDirty(m)) { alreadyDirty++; continue; }
                switch(Calibrate(m)) {
                    case Status.Changed: edited.Add(m); changed++; break;
                    case Status.Mapped: mapped++; break;
                    case Status.Special: special++; Debug.Log("Sector17 PBR: kept transparent/water "+path); break;
                }
            }
            Undo.FlushUndoRecordObjects();
            // A domain reload can happen mid-edit. Never flush every dirty project asset.
            // In particular a no-op scan performs no disk writes or save callbacks.
            foreach(var m in edited) AssetDatabase.SaveAssetIfDirty(m);
        } finally { Undo.CollapseUndoOperations(group); }
        Debug.Log($"S17_AUTO_MATERIALS scanned={visited}, changed={changed}, mappedBright={mapped}, protectedBright={special}, alreadyDirty={alreadyDirty}");
        return changed;
    }

    // Isolated DCC policy test. No test assets, no ProjectSettings nor scene modifications.
    public static void CheckPolicy()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Run the material undo test in batch mode.");
        var shader=Shader.Find("HDRP/Lit");
        if(!shader) throw new InvalidOperationException("HDRP/Lit missing.");
        var m=new Material(shader){name="Unmapped PBR test"};
        try {
            m.SetTexture("_MaskMap",null); m.SetFloat("_SurfaceType",0);
            m.SetFloat(Smooth,.4999f); Require(Calibrate(m)==Status.NotEligible,"below threshold");
            m.SetFloat(Smooth,Threshold); m.SetTexture("_MaskMap",Texture2D.whiteTexture);
            Require(Calibrate(m)==Status.Mapped && m.GetFloat(Smooth)==Threshold,"authored packed mask preserved");
            m.SetTexture("_MaskMap",null); m.SetFloat("_SurfaceType",1);
            Require(Calibrate(m)==Status.Special && m.GetFloat(Smooth)==Threshold,"transparent surface preserved");
            m.SetFloat("_SurfaceType",0);
            Undo.IncrementCurrentGroup();
            Require(Calibrate(m)==Status.Changed && Mathf.Approximately(m.GetFloat(Smooth),Target),"threshold applied");
            Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
            Require(Mathf.Approximately(m.GetFloat(Smooth),Threshold),"undo");
            Undo.PerformRedo();
            Require(Mathf.Approximately(m.GetFloat(Smooth),Target) && Calibrate(m)==Status.NotEligible,"redo/idempotence");
        } finally { Undo.ClearUndo(m); UnityEngine.Object.DestroyImmediate(m); }
        Debug.Log("S17_AUTO_MATERIAL_POLICY_OK");
    }

    static void Require(bool ok,string detail)
    { if(!ok) throw new InvalidOperationException("Auto material policy failed: "+detail); }
}
