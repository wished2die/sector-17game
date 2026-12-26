using System;
using UnityEngine;

namespace Sector17
{
    /// <summary>
    /// Shared appearance assets derived from the released survivor. The original skeleton,
    /// body/arms meshes, animator, physics, save fields and LAN appearance IDs are unchanged.
    /// </summary>
    public sealed class SurvivorLooks088 : ScriptableObject
    {
        public const string ResourceKey="Sector17/Player/SurvivorLooks088";
        public const string HeadName="Head_Mesh";
        public const string BodyName="Body_Mesh";
        public const string ArmsName="Arms_Mesh";
        public static readonly string[] FaceKeys={"","FaceWide","FaceNarrow","FaceAdam"};

        [SerializeField] Mesh originalHead,variantHead;
        [SerializeField] Material originalHeadMaterial,originalBodyMaterial;
        [SerializeField] Material[] headTones,bodyTones;
        static SurvivorLooks088 bank;
        static bool warned;
        internal static SurvivorLooks088 Ready
        {
            get{if(!bank)bank=Resources.Load<SurvivorLooks088>(ResourceKey);return bank;}
        }

        // Used by the explicit import tool; all arrays refer to shared project assets.
        public void Configure(Mesh sourceHead,Mesh mappedHead,Material sourceHeadMaterial,
            Material sourceBodyMaterial,Material[] head,Material[] body)
        {
            originalHead=sourceHead;variantHead=mappedHead;originalHeadMaterial=sourceHeadMaterial;
            originalBodyMaterial=sourceBodyMaterial;headTones=head;bodyTones=body;
        }
        internal Mesh OriginalHead=>originalHead;
        internal Mesh VariantHead=>variantHead;
        internal Material HeadMaterial(int skin)=>headTones[Mathf.Clamp(skin,0,4)];
        internal Material BodyMaterial(int skin)=>bodyTones[Mathf.Clamp(skin,0,4)];
        internal static SkinnedMeshRenderer Part(GameObject root,string key)
        {
            SkinnedMeshRenderer result=null;
            foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(r.name==key){if(result)return null;result=r;}
            return result;
        }
        static bool Good(Material mat)
        {
            if(!mat||!mat.shader||mat.shader.name!="HDRP/Lit"||!mat.HasProperty("_BaseColorMap"))return false;
            var t=mat.GetTexture("_BaseColorMap");return t&&t.width==2048&&t.height==2048;
        }
        internal bool Valid()
        {
            if(!originalHead||!variantHead||originalHead==variantHead||
                variantHead.vertexCount!=originalHead.vertexCount||variantHead.subMeshCount!=originalHead.subMeshCount||
                !Good(originalHeadMaterial)||!Good(originalBodyMaterial)||headTones==null||bodyTones==null||
                headTones.Length!=5||bodyTones.Length!=5)return false;
            for(int i=1;i<FaceKeys.Length;i++)if(variantHead.GetBlendShapeIndex(FaceKeys[i])<0)return false;
            for(int s=0;s<5;s++)if(!Good(headTones[s])||!Good(bodyTones[s]))return false;
            return headTones[0]==originalHeadMaterial&&bodyTones[0]==originalBodyMaterial;
        }
        static bool Contains(Material[] slots,Material expected)
        {
            foreach(var slot in slots)if(slot==expected)return true;return false;
        }
        static void Replace(Material[] slots,Material from,Material to)
        {
            for(int i=0;i<slots.Length;i++)if(slots[i]==from)slots[i]=to;
        }
        internal static bool Apply(GameObject root,int face,int skin,int hair)
        {
            var b=Ready;
            if(!b||!b.Valid()||!root){
                Warn("appearance bank unavailable or invalid; unmodified released visual retained");return false;
            }
            var head=Part(root,HeadName);var body=Part(root,BodyName);var arms=Part(root,ArmsName);
            if(!head||!body||!arms||head.sharedMesh!=b.originalHead){
                Warn("released head/body/arms identity mismatch; no appearance changes made");return false;
            }
            // Validate every material slot before modifying any renderer. The original
            // tactical material references and both non-head meshes remain unchanged.
            var headSlots=head.sharedMaterials;var bodySlots=body.sharedMaterials;var armSlots=arms.sharedMaterials;
            if(!Contains(headSlots,b.originalHeadMaterial)||!Contains(bodySlots,b.originalBodyMaterial)||
                !Contains(armSlots,b.originalBodyMaterial)){
                Warn("released skin material mismatch; no appearance changes made");return false;
            }
            int f=Mathf.Clamp(face,0,3),s=Mathf.Clamp(skin,0,4),h=Mathf.Clamp(hair,0,3);
            // The generated head is a clone of the original Mesh with only new blend shapes.
            // Existing SkinRenderer.bones/rootBone and the humanoid graph are never assigned.
            head.sharedMesh=b.variantHead;
            for(int i=1;i<FaceKeys.Length;i++)
                head.SetBlendShapeWeight(b.variantHead.GetBlendShapeIndex(FaceKeys[i]),i==f?100f:0f);
            Replace(headSlots,b.originalHeadMaterial,b.headTones[s]);
            Replace(bodySlots,b.originalBodyMaterial,b.bodyTones[s]);
            Replace(armSlots,b.originalBodyMaterial,b.bodyTones[s]);
            Replace(headSlots,b.originalBodyMaterial,b.bodyTones[s]);
            Replace(bodySlots,b.originalHeadMaterial,b.headTones[s]);
            Replace(armSlots,b.originalHeadMaterial,b.headTones[s]);
            head.sharedMaterials=headSlots;body.sharedMaterials=bodySlots;arms.sharedMaterials=armSlots;
            var stamp=root.AddComponent<SurvivorLooksStamp>();
            stamp.Face=f;stamp.Skin=s;stamp.Hair=h; // selectable/saved index only; fused source hair stays unchanged
            return true;
        }
        static void Warn(string message)
        {
            if(warned)return;warned=true;Debug.LogWarning("Sector17 look 088: "+message);
        }
        internal bool Matches(GameObject root,int face,int skin,int hair)
        {
            if(!Valid()||!root)return false;
            var stamp=root.GetComponent<SurvivorLooksStamp>();
            var head=Part(root,HeadName);var body=Part(root,BodyName);var arms=Part(root,ArmsName);
            if(!stamp||stamp.Face!=face||stamp.Skin!=skin||stamp.Hair!=hair||!head||!body||!arms||
                head.sharedMesh!=variantHead||!Contains(head.sharedMaterials,HeadMaterial(skin))||
                !Contains(body.sharedMaterials,BodyMaterial(skin))||!Contains(arms.sharedMaterials,BodyMaterial(skin)))return false;
            for(int i=1;i<FaceKeys.Length;i++)
                if(Mathf.Abs(head.GetBlendShapeWeight(variantHead.GetBlendShapeIndex(FaceKeys[i]))-(i==face?100f:0f))>.001f)return false;
            return true;
        }
    }

    // Runtime-only inspection stamp, not a save component or network field.
    internal sealed class SurvivorLooksStamp : MonoBehaviour
    {
        internal int Face,Skin,Hair;
    }
}
