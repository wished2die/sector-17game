using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    /// <summary>
    /// Local camera render partition of the imported survivor. The derived meshes retain
    /// the original FBX vertices, UV, normals, bone indices and bind poses. The original
    /// artist-created complete meshes are still used by external cameras and shadows.
    /// No item socket, Animator pose, controller, collision or network avatar is altered.
    /// </summary>
    [DefaultExecutionOrder(140)]
    internal sealed class ExpeditionFirstPersonParts : MonoBehaviour
    {
        internal const string ResourceRoot="Sector17/Player/";
        const int ActorLayer=28, ViewLayer=11;
        SectorGame game;
        SkinnedMeshRenderer originalBody,originalArms,originalHead;
        SkinnedMeshRenderer legs,arms;
        BoneMirror legRig,armRig;
        bool ready;
        internal float LegClearance=>legRig==null?0:Mathf.Abs(legRig.Root.localPosition.z);

        // Independent local visual copy of the exact source hierarchy. Original bones
        // are never repositioned by the view-model clearance or support-hand reach.
        sealed class BoneMirror
        {
            readonly Transform sourceRoot;
            readonly Dictionary<Transform,Transform> nodes=new Dictionary<Transform,Transform>();
            readonly List<KeyValuePair<Transform,Transform>> ordered=new List<KeyValuePair<Transform,Transform>>();
            internal readonly Transform Root;
            internal BoneMirror(Transform source,string name){
                sourceRoot=source;Root=new GameObject(name).transform;Root.SetParent(source,false);
            }
            internal Transform Get(Transform src){
                if(!src)return null;if(src==sourceRoot)return Root;
                if(!src.IsChildOf(sourceRoot))return null;
                if(nodes.TryGetValue(src,out var dst))return dst;
                var parent=Get(src.parent);if(!parent)return null;
                dst=new GameObject(src.name+" | local skin bone").transform;dst.SetParent(parent,false);
                dst.SetLocalPositionAndRotation(src.localPosition,src.localRotation);dst.localScale=src.localScale;
                nodes.Add(src,dst);ordered.Add(new KeyValuePair<Transform,Transform>(src,dst));return dst;
            }
            internal Transform Existing(Transform src){
                if(!src)return null;if(src==sourceRoot)return Root;
                return nodes.TryGetValue(src,out var dst)?dst:null;
            }
            internal Transform[] Map(Transform[] source){
                var mapped=new Transform[source.Length];
                for(int i=0;i<mapped.Length;i++){mapped[i]=Get(source[i]);if(!mapped[i])return null;}
                return mapped;
            }
            internal void CopyPose(){
                foreach(var pair in ordered)if(pair.Key&&pair.Value){
                    pair.Value.SetLocalPositionAndRotation(pair.Key.localPosition,pair.Key.localRotation);
                    pair.Value.localScale=pair.Key.localScale;
                }
            }
        }
        internal bool Ready=>ready;
        internal bool LocalPartsVisible=>ready&&legs&&legs.enabled&&arms&&arms.enabled;
        internal bool FullPartsHiddenForEye=>ready&&originalBody.gameObject.layer==ActorLayer&&
            originalArms.gameObject.layer==ActorLayer&&originalHead.gameObject.layer==ActorLayer;
        internal SkinnedMeshRenderer Legs=>legs;
        internal SkinnedMeshRenderer Arms=>arms;

        internal bool Bind(SectorGame owner,Camera camera)
        {
            game=owner;
            foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                switch(r.name){
                    case "Body_Mesh":originalBody=r;break;
                    case "Arms_Mesh":originalArms=r;break;
                    case "Head_Mesh":originalHead=r;break;
                }
            }
            if(!originalBody||!originalArms||!originalHead)return false;
            var legMesh=Resources.Load<Mesh>(ResourceRoot+"RustSurvivorFPLegs");
            var armMesh=Resources.Load<Mesh>(ResourceRoot+"RustSurvivorFPArms");
            bool Compatible(Mesh mesh,SkinnedMeshRenderer source)=>mesh&&mesh.vertexCount>0&&
                mesh.subMeshCount==source.sharedMesh.subMeshCount;
            if(!Compatible(legMesh,originalBody)||!Compatible(armMesh,originalArms)){
                Debug.LogError("Sector17: local survivor subset is absent or incompatible with source skin.");
                return false;
            }
            // Child origin exactly equals the imported renderer origin; source skinning
            // matrices and bones remain in the same armature and pose.
            legRig=new BoneMirror(transform,"Local FP legs rig");
            armRig=new BoneMirror(transform,"Local FP forearms rig");
            var legBones=legRig.Map(originalBody.bones);var armBones=armRig.Map(originalArms.bones);
            if(legBones==null||armBones==null){Debug.LogError("Sector17: local rig source contains an unmapped bone.");return false;}
            legs=Replica(originalBody,legMesh,"LocalFPLegs",false);
            arms=Replica(originalArms,armMesh,"LocalFPArms",true);
            legs.bones=legBones;legs.rootBone=legRig.Get(originalBody.rootBone);
            arms.bones=armBones;arms.rootBone=armRig.Get(originalArms.rootBone);
            originalBody.gameObject.layer=ActorLayer;originalArms.gameObject.layer=ActorLayer;originalHead.gameObject.layer=ActorLayer;
            camera.cullingMask|=1<<ViewLayer;
            ready=true;SyncPose();RefreshVisibility();
            return true;
        }

        static SkinnedMeshRenderer Replica(SkinnedMeshRenderer source,Mesh mesh,string name,bool hand)
        {
            var node=new GameObject(name){layer=ViewLayer};
            node.transform.SetParent(source.transform,false);
            var part=node.AddComponent<SkinnedMeshRenderer>();
            part.sharedMesh=mesh;part.sharedMaterials=source.sharedMaterials;
            part.bones=source.bones;part.rootBone=source.rootBone;part.quality=source.quality;
            part.localBounds=source.localBounds;part.updateWhenOffscreen=true;
            part.renderingLayerMask=source.renderingLayerMask;
            part.shadowCastingMode=ShadowCastingMode.Off;part.receiveShadows=!hand;
            part.skinnedMotionVectors=false;part.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            if(hand)HdrpWorldLighting.MarkHeld(part);
            return part;
        }

        internal Transform LocalArmBone(Transform original)=>ready&&armRig!=null?armRig.Get(original):null;
        internal Transform LocalLegJointForCheck(Transform original)=>ready&&legRig!=null?legRig.Existing(original):null;
        internal void SyncPose(){
            if(!ready||!game)return;
            legRig.CopyPose();armRig.CopyPose();
            // The same effect as a forward eye clearance but for local skin only:
            // no movement of camera, weapon, interaction ray, physics or external actor.
            legRig.Root.localPosition=Vector3.back*game.ExpeditionLegClearance;
        }

        internal void RefreshVisibility()
        {
            if(!ready||!game)return;
            bool show=game.ExpeditionLocalSkinView;
            if(legs.enabled!=show)legs.enabled=show;
            if(arms.enabled!=show)arms.enabled=show;
        }
        // Only the explicit isolated FPS QA calls this to attribute pixels to each local
        // skin subset; production visibility is immediately restored afterwards.
        internal void DiagnosticParts(bool showArms,bool showLegs){
            if(!ready)return;
            legs.enabled=showLegs;arms.enabled=showArms;
        }
        void LateUpdate(){RefreshVisibility();}
    }

    internal sealed partial class SectorGame
    {
        internal bool ExpeditionLocalSkinView=>started&&panel!=Panel.Inventory&&
            (driving?!outsideDriverView:viewArms&&viewArms.gameObject.activeInHierarchy);
        internal float ExpeditionLegClearance
        {
            get {
                if(!ExpeditionLocalSkinView||driving||!eye)return 0;
                float down=Mathf.Asin(Mathf.Clamp(-eye.transform.forward.y,-1,1))*Mathf.Rad2Deg;
                return .46f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(35,75,down));
            }
        }
    }
}
