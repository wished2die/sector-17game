using UnityEngine;
using System.Collections.Generic;
namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        const string PortRoot="PortMaterials/Generated/";
        static readonly Dictionary<string,Material> portTemplates=new Dictionary<string,Material>();
        internal static Material PortTemplate(string name){
            if(!portTemplates.TryGetValue(name,out var value)||!value){
                value=Resources.Load<Material>(PortRoot+name);
                if(!value)throw new System.InvalidOperationException("Missing HDRP PBR material: "+name);
                portTemplates[name]=value;
            }
            return value;
        }
        // Only procedural props require vertex pigments, moving branches and emissive stock IDs.
        internal static Material StockInstance(string set,string label){
            var m=new Material(PortTemplate(set)){name=label,enableInstancing=true};
            m.shader=Resources.Load<Shader>("Sector17/Industrial");
            m.shaderKeywords=System.Array.Empty<string>();
            // The field template also supplies bark and road surfaces. These are solid.
            m.SetFloat("_AlphaCutoffEnable",0);
            m.SetFloat("_DoubleSidedEnable",0);
            m.SetFloat("_MaterialID",1);
            m.SetFloat("_CullMode",2);
            m.SetFloat("_CullModeForward",2);
            m.renderQueue=2225;
            return m;
        }
        static string PortKind(Stock kind,float wear){
            switch(kind){
                case Stock.Steel:return wear>.51f?"RustSteel":"Steel";
                case Stock.Masonry:case Stock.Plaster:return "Concrete";
                case Stock.Timber:return "Wood"; case Stock.Field:return "Grass";
                case Stock.Rubber:case Stock.Hide:case Stock.Canvas:return "Cloth";
                case Stock.Window:return "Paint";default:return "Paint";
            }
        }
        Material CreatePortStock(string hex,Color tint,float wear,float glow,Stock kind){
            string set=PortKind(kind,wear);
            var m=StockInstance(set,hex);
            m.SetColor("_BaseColor",tint);m.SetColor("_Color",tint);m.SetFloat("_Wear",Mathf.Clamp01(wear));
            m.SetFloat("_Stock",(int)kind);m.SetFloat("_Glow",Mathf.Max(0,glow));m.SetTexture("_StockMap",stockMask);
            FinishStock(m,kind,wear);return m;
        }
        // A cloned Soil becomes asphalt; a cloned Soil also becomes wind-bent bark.
        // Match native HDRP bindings, not only the old diagnostic slot names.
        static void BindPortFinish(Material m,string scan){
            if(!m||m.shader.name!="Sector17/Industrial")return;
            if((Stock)(int)m.GetFloat("_Stock")==Stock.Window){
                // Street facades are backed panes, not transparent cut-through collision windows.
                // Keep their authored tint/opacity; do not bind the clean-steel R=1 mask.
                m.SetTexture("_BaseColorMap",Texture2D.whiteTexture);
                m.SetTexture("_MaskMap",Texture2D.whiteTexture);
                m.SetFloat("_Metallic",0);m.SetFloat("_MetallicRemapMin",0);m.SetFloat("_MetallicRemapMax",0);
                m.SetFloat("_Smoothness",.81f);m.SetFloat("_SmoothnessRemapMin",.72f);m.SetFloat("_SmoothnessRemapMax",.84f);
                m.SetFloat("_NormalScale",0);m.SetFloat("_PortGain",1);return;
            }
            string set=scan=="worn_asphalt"?"Asphalt":scan=="bark_brown_02"?"Bark":
                scan=="rock_face_03"?"Rock":scan=="forest_ground_04"?"Dirt":scan=="grass_ground"?"Grass":
                scan=="rough_concrete"||scan=="rough_plaster_brick_02"?"Concrete":scan=="rough_wood"?"Wood":
                scan=="fabric_leather_01"?"Cloth":scan=="rusty_painted_metal"?"RustSteel":
                ((Stock)(int)m.GetFloat("_Stock")==Stock.Enamel?"Paint":"Steel");
            var source=PortTemplate(set);
            foreach(string k in new[]{"_BaseColorMap","_NormalMap","_MaskMap"})m.SetTexture(k,source.GetTexture(k));
            float gain=set=="Steel"?2.0f:set=="RustSteel"?2.7f:set=="Wood"?2.6f:set=="Bark"?2.25f:
                set=="Grass"||set=="Dirt"?1.65f:set=="Asphalt"?2.5f:set=="Cloth"?2.1f:1.45f;
            m.SetFloat("_PortGain",gain);m.SetFloat("_TexWorldScale",source.GetFloat("_TexWorldScale"));
            m.SetFloat("_NormalScale",source.GetFloat("_NormalScale"));
            // Rebinding the photograph also rebinds its roughness. The packed alpha holds
            // local variation; do not inherit another surface's range from the cloned Soil.
            m.SetFloat("_Smoothness",source.GetFloat("_Smoothness"));
            m.SetFloat("_SmoothnessRemapMin",source.GetFloat("_SmoothnessRemapMin"));
            m.SetFloat("_SmoothnessRemapMax",source.GetFloat("_SmoothnessRemapMax"));
            if(source.IsKeywordEnabled("_DETAIL_MAP") && source.GetTexture("_DetailMap")!=null){
                m.SetTexture("_DetailMap",source.GetTexture("_DetailMap"));
                m.SetTextureScale("_DetailMap",source.GetTextureScale("_DetailMap"));
                m.SetTextureOffset("_DetailMap",source.GetTextureOffset("_DetailMap"));
                m.SetFloat("_DetailAlbedoScale",source.GetFloat("_DetailAlbedoScale"));
                m.SetFloat("_DetailNormalScale",source.GetFloat("_DetailNormalScale"));
                m.SetFloat("_DetailSmoothnessScale",source.GetFloat("_DetailSmoothnessScale"));
            } else m.SetTexture("_DetailMap",Texture2D.grayTexture);
            if(scan=="rough_plaster_brick_02"){
                // Preserve the brick relief's photographed colour; its authored 0.17 relief is stored as linear RGB, not Unity NormalMap.
                m.SetTexture("_BaseColorMap",m.GetTexture("_Finish"));
                m.SetFloat("_TexWorldScale",.29f);m.SetFloat("_NormalScale",.37f);
            }
        }
    }
}
