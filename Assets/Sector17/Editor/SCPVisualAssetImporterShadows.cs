using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17.Editor
{
    public static partial class SCPVisualAssetImporter049
    {
        /// <summary>Actual licensed mesh-derived shadow layers; eyes only display during 280 retreat.
        /// No generated particle images or generic primitive fallback are introduced.</summary>
        static void ApplyShadowMaterialMode(Material m,Slot s)
        {
            if(string.IsNullOrEmpty(s.ShadowMode))return;
            if(s.ShadowMode=="RetreatEyes")
            {
                var unlit=Shader.Find("HDRP/Unlit");Require(unlit&&unlit.isSupported,"native HDRP white-eye shader");m.shader=unlit;
                if(m.HasProperty("_UnlitColor"))m.SetColor("_UnlitColor",new Color(.92f,.93f,.95f,1));
                if(m.HasProperty("_UnlitColorMap"))m.SetTexture("_UnlitColorMap",null);
                SetFloat(m,"_SurfaceType",0);SetFloat(m,"_AlphaCutoffEnable",0);
                if(m.HasProperty("_EmissiveColor"))m.SetColor("_EmissiveColor",Color.black);
                return; // Eyes read white in darkness without creating a light source.
            }
            Require(s.ShadowMode=="Core"||s.ShadowMode=="Shroud","known authored shadow material mode "+s.slot);
            SetFloat(m,"_Smoothness",.035f);SetFloat(m,"_Metallic",0);SetFloat(m,"_ReceivesSSR",0);SetFloat(m,"_ReceivesSSRTransparent",0);
            SetFloat(m,"_SpecularOcclusionMode",0);SetFloat(m,"_EnableBlendModePreserveSpecularLighting",0);
            bool transparent=s.ShadowMode=="Shroud";
            SetFloat(m,"_SurfaceType",transparent?1f:0f);SetFloat(m,"_BlendMode",0);SetFloat(m,"_DoubleSidedEnable",transparent?1f:0f);
            SetFloat(m,"_TransparentZWrite",0);SetFloat(m,"_AlphaCutoffEnable",0);
            var col=m.GetColor("_BaseColor");col.a=transparent?Mathf.Clamp(s.ShadowAlpha,.05f,.75f):1f;m.SetColor("_BaseColor",col);
        }
        static void ConfigureShadowRenderers(string code,GameObject vis,SCPVisualActor actor)
        {
            if(code!="017"&&code!="280")return;
            foreach(var renderer in vis.GetComponentsInChildren<Renderer>(true))
            {
                // The anomalous shadow is not a physical additional light blocker.
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            }
            if(code=="280")
            {
                actor.retreatEyeRenderers=vis.GetComponentsInChildren<Renderer>(true).Where(r=>r.sharedMaterials.Any(m=>m&&m.name.EndsWith("__RetreatEyes",StringComparison.Ordinal))).ToArray();
                Require(actor.retreatEyeRenderers.Length==1,"280 has exactly one authored paired-eye mesh renderer");
                foreach(var eyes in actor.retreatEyeRenderers)eyes.enabled=false;
                Require(actor.hasRetreat,"real authored 280 Retreat action exists");
            }
        }
        [MenuItem("Sector17/SCP/Import verified shadow entities")]
        public static void BuildShadows()
        {
            var bank=AssetDatabase.LoadAssetAtPath<SCPVisualRegistry>(BankPath);
            Require(bank&&bank.entries!=null&&Codes.Concat(new[]{"682","1048","1048-A"}).All(code=>bank.Find(code)!=null&&bank.Find(code).prefab),"existing eight-model SCP bank must be present");
            var entries=new List<SCPVisualRegistry.Entry>();
            var child=Prefab("017",.80f,22700);child.preserveAuthoredSize=true;entries.Add(child);
            var shade=Prefab("280",1.90f,56454);shade.preserveAuthoredSize=true;entries.Add(shade);
            entries.AddRange(bank.entries.Where(e=>e!=null&&e.code!="017"&&e.code!="280"));
            bank.entries=entries.ToArray();EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();
            Debug.Log("SCP shadow extension ready: real 017/280 visuals, source-derived transparent shrouds, gliding bone clips and 280 paired retreat-only eyes; earlier bank retained.");
        }
    }
}
