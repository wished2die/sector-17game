using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // The local view and world avatar share the imported skins. Only the local
    // bone palette receives first-person pose corrections, never the source Animator.
    [DefaultExecutionOrder(140)]
    internal sealed class ExpeditionFirstPersonParts : MonoBehaviour
    {
        const int ActorLayer=28, ViewLayer=11;
        SectorGame game;
        Camera eye;
        SkinnedMeshRenderer originalBody,originalArms,originalHead;
        SkinnedMeshRenderer legs,arms;
        BoneMirror localRig;
        bool ready,armsAvailable;
        Transform leftHip,rightHip,spine,leftShoulder,rightShoulder,leftFoot,rightFoot,leftKnee,rightKnee;
        internal Vector3 PelvisInPawn=>leftHip&&rightHip?
            transform.InverseTransformPoint((leftHip.position+rightHip.position)*.5f):Vector3.positiveInfinity;
        internal float LegClearance=>Mathf.Abs(PelvisInPawn.z);

        sealed class BoneMirror
        {
            readonly Transform sourceRoot;
            readonly Dictionary<Transform,Transform> nodes=new Dictionary<Transform,Transform>();
            readonly List<KeyValuePair<Transform,Transform>> ordered=new List<KeyValuePair<Transform,Transform>>();
            internal readonly Transform Root;
            internal BoneMirror(Transform source){
                sourceRoot=source;Root=new GameObject("Local FPS visual skeleton").transform;Root.SetParent(source,false);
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
        internal bool LocalPartsVisible=>ready&&armsAvailable&&legs&&legs.enabled&&arms&&arms.enabled;
        internal bool FullPartsHiddenForEye=>ready&&eye&&(eye.cullingMask&(1<<ActorLayer))==0&&
            originalBody.gameObject.layer==ActorLayer&&originalArms.gameObject.layer==ActorLayer&&originalHead.gameObject.layer==ActorLayer;
        internal SkinnedMeshRenderer Legs=>legs;
        internal SkinnedMeshRenderer Arms=>arms;
        // Both sides are always part of the same visible surface, including the free hand.
        internal SkinnedMeshRenderer LeftArm=>arms;
        internal SkinnedMeshRenderer RightArm=>arms;
        internal bool SingleVisualSkeleton=>ready&&legs&&arms&&localRig!=null&&
            legs.sharedMesh==originalBody.sharedMesh&&arms.sharedMesh==originalArms.sharedMesh&&
            legs.rootBone&&legs.rootBone.IsChildOf(localRig.Root)&&
            arms.rootBone&&arms.rootBone.IsChildOf(localRig.Root);

        internal bool Bind(SectorGame owner,Camera camera)
        {
            game=owner;eye=camera;
            foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                switch(r.name){
                    case "Body_Mesh":originalBody=r;break;
                    case "Arms_Mesh":originalArms=r;break;
                    case "Head_Mesh":originalHead=r;break;
                }
            }
            if(!originalBody||!originalArms||!originalHead)return false;
            originalBody.gameObject.layer=ActorLayer;originalArms.gameObject.layer=ActorLayer;originalHead.gameObject.layer=ActorLayer;
            camera.cullingMask&=~(1<<ActorLayer);camera.cullingMask|=1<<ViewLayer;

            if(!originalBody.sharedMesh||!originalArms.sharedMesh)return false;
            localRig=new BoneMirror(transform);
            var legBones=localRig.Map(originalBody.bones);var armBones=localRig.Map(originalArms.bones);
            if(legBones==null||armBones==null){
                Destroy(localRig.Root.gameObject);localRig=null;
                Debug.LogError("Sector17: local rig source contains an unmapped bone.");return false;
            }
            var animator=GetComponentInChildren<Animator>(true);
            leftHip=localRig.Get(animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg));
            rightHip=localRig.Get(animator.GetBoneTransform(HumanBodyBones.RightUpperLeg));
            leftKnee=localRig.Get(animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg));
            rightKnee=localRig.Get(animator.GetBoneTransform(HumanBodyBones.RightLowerLeg));
            leftFoot=localRig.Get(animator.GetBoneTransform(HumanBodyBones.LeftFoot));
            rightFoot=localRig.Get(animator.GetBoneTransform(HumanBodyBones.RightFoot));
            spine=localRig.Get(animator.GetBoneTransform(HumanBodyBones.Spine));
            leftShoulder=localRig.Get(animator.GetBoneTransform(HumanBodyBones.LeftUpperArm));
            rightShoulder=localRig.Get(animator.GetBoneTransform(HumanBodyBones.RightUpperArm));
            legs=Replica(originalBody,"LocalFPBody",false,legBones,localRig.Get(originalBody.rootBone));
            arms=Replica(originalArms,"LocalFPArms",true,armBones,localRig.Get(originalArms.rootBone));
            ready=true;SyncPose();RefreshVisibility();
            return true;
        }

        static SkinnedMeshRenderer Replica(SkinnedMeshRenderer source,string name,bool hand,Transform[] bones,Transform root)
        {
            var node=new GameObject(name){layer=ViewLayer};node.transform.SetParent(source.transform,false);
            var part=node.AddComponent<SkinnedMeshRenderer>();
            part.sharedMesh=source.sharedMesh;part.sharedMaterials=source.sharedMaterials;
            part.bones=bones;part.rootBone=root;part.quality=source.quality;
            var bounds=source.localBounds;
            if(hand)bounds.Expand(bounds.size*1.25f);
            part.localBounds=bounds;part.updateWhenOffscreen=true;
            part.renderingLayerMask=source.renderingLayerMask;
            part.shadowCastingMode=ShadowCastingMode.Off;part.receiveShadows=!hand;
            part.skinnedMotionVectors=false;part.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            if(hand)HdrpWorldLighting.MarkHeld(part);
            return part;
        }
        internal Transform LocalArmBone(Transform original)=>ready&&localRig!=null?localRig.Get(original):null;
        internal Transform LocalLegJointForCheck(Transform original)=>ready&&localRig!=null?localRig.Existing(original):null;
        internal void SyncPose(){
            if(!ready||!game)return;
            localRig.CopyPose();
            // Resolve the animated pelvis in the pawn frame after Animator evaluation.
            // Retain vertical gait and small hip roll, never pitch the body with the eye.
            localRig.Root.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            if(!game.ExpeditionOnFoot||!leftHip||!rightHip)return;
            var across=transform.InverseTransformDirection(rightHip.position-leftHip.position);
            float twist=Mathf.Atan2(-across.z,across.x)*Mathf.Rad2Deg;
            localRig.Root.localRotation=Quaternion.AngleAxis(Mathf.Clamp(twist,-16,16)-twist,Vector3.up);
            var p=PelvisInPawn;
            localRig.Root.localPosition=new Vector3(Mathf.Clamp(p.x,-.025f,.025f)-p.x,0,
                Mathf.Clamp(p.z,-.20f,-.175f)-p.z);

            // The camera descends continuously while the imported crouch clip blends
            // independently. Fit the entire upper body to the current eye height,
            // not the crouch button. Keep the original sole positions as IK targets.
            if(spine&&leftShoulder&&rightShoulder&&leftFoot&&rightFoot){
                var lens=eye.transform.position;
                float low=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.96f,1.52f,transform.InverseTransformPoint(lens).y));
                float down=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.96f,-Vector3.Dot(eye.transform.forward,transform.up)));
                float clearance=Mathf.Max(low,down);
                var lf=leftFoot.position;
                var rf=rightFoot.position;
                // Keep the pelvis inside the 32 cm capsule. The upper chest needs
                // additional space for the front pouches, especially over bent knees.
                float behind=Mathf.Lerp(.175f,.265f,clearance);
                localRig.Root.localPosition+=Vector3.forward*Mathf.Min(0,-behind-PelvisInPawn.z);
                var mid=(leftShoulder.position+rightShoulder.position)*.5f;
                var axis=transform.right;
                var torso=Vector3.ProjectOnPlane(mid-spine.position,axis);
                if(torso.sqrMagnitude>.0001f){
                    float forward=Vector3.Dot(mid-lens,transform.forward);
                    float near=Mathf.Lerp(.215f,.305f,clearance)+.025f*low;
                    float intended=Mathf.Clamp(forward,-near-.04f,-near);
                    float z=Vector3.Dot(torso,transform.forward)+intended-forward;
                    float angle=Mathf.Asin(Mathf.Clamp(z/torso.magnitude,-.92f,.92f))*Mathf.Rad2Deg;
                    float current=Vector3.SignedAngle(transform.up,torso,axis);
                    spine.rotation=Quaternion.AngleAxis(Mathf.Clamp(Mathf.DeltaAngle(current,angle),-65,32),axis)*spine.rotation;
                }
                mid=(leftShoulder.position+rightShoulder.position)*.5f;
                float height=Vector3.Dot(mid-lens,transform.up);
                float settle=Mathf.Clamp(height,-.26f,-.145f)-height;
                // Preserve clip bob within the shoulder band. Outside it, compensate
                // visual root drift without moving the pawn or the interaction ray.
                localRig.Root.localPosition+=Vector3.up*Mathf.Clamp(settle,-.36f,.32f);
                if(clearance>.001f||Mathf.Abs(settle)>.001f){
                    FitLeg(leftHip,leftKnee,leftFoot,lf,clearance);
                    FitLeg(rightHip,rightKnee,rightFoot,rf,clearance);
                }
            }

            if(stride.sqrMagnitude>.0001f&&leftFoot&&rightFoot){
                float strideHalf=.5f*Vector3.Dot(rightFoot.position-leftFoot.position,transform.forward);
                RedirectStride(leftHip,leftFoot,-1,strideHalf);
                RedirectStride(rightHip,rightFoot,1,strideHalf);
            }
            // In a relaxed standing stance the original idle has one foot behind
            // the hip. Bring both toes forward under the eye, preserving leg lengths
            // and ankle orientation. Leave the authored moving/airborne legs alone.
            if(stance>0){
                SetStance(leftHip,leftFoot,-1);
                SetStance(rightHip,rightFoot,1);
            }
        }
        // Rotate the imported thigh and shin around their own joints. Preserve the
        // source bend plane, ankle orientation and bone lengths, also in mid-air.
        void FitLeg(Transform hip,Transform knee,Transform foot,Vector3 target,float clearance)
        {
            if(!knee)return;
            var ankle=foot.rotation;
            var upper=knee.position-hip.position;
            var lower=foot.position-knee.position;
            float a=upper.magnitude,b=lower.magnitude;
            if(a<.01f||b<.01f)return;
            // Keep the animated stride, with a small forward bias when looking down.
            target+=transform.forward*(.085f*clearance);
            var ray=target-hip.position;
            if(ray.sqrMagnitude<.0001f)return;
            var along=ray.normalized;
            float length=Mathf.Clamp(ray.magnitude,Mathf.Abs(a-b)+.001f,a+b-.0001f);
            var bend=Vector3.ProjectOnPlane(upper,upper+lower);
            if(bend.sqrMagnitude<.0004f)bend=transform.forward;
            bend=Vector3.ProjectOnPlane(bend,along);
            if(bend.sqrMagnitude<1e-8f)return;
            float x=(a*a-b*b+length*length)/(2*length);
            var thigh=along*x+bend.normalized*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            hip.rotation=Quaternion.FromToRotation(upper,thigh)*hip.rotation;
            var end=hip.position+along*length;
            knee.rotation=Quaternion.FromToRotation(foot.position-knee.position,end-knee.position)*knee.rotation;
            foot.rotation=ankle;
        }
        float stance=1;
        Vector2 stride;
        internal void SetLocomotion(Vector2 velocity,bool grounded,bool crouched,bool directional){
            stance=grounded&&!crouched?1-Mathf.InverseLerp(.05f,.85f,velocity.magnitude):0;
            stride=grounded&&!directional?velocity.normalized*Mathf.InverseLerp(.1f,1.4f,velocity.magnitude):Vector2.zero;
        }
        // Until directional clips are bound, redirect the alternating fore/aft
        // excursion of each ankle. Keep the existing knee bend, ankle roll and yaw.
        void RedirectStride(Transform hip,Transform foot,float side,float strideHalf){
            if(!hip||!foot||!leftFoot||!rightFoot)return;
            var leg=foot.position-hip.position;
            var travel=transform.right*stride.x+transform.forward*(stride.y-stride.magnitude);
            var target=leg+travel*(side*strideHalf);
            var width=Vector3.Dot(target,transform.right)*side;
            if(width<-.055f)target+=transform.right*(side*(-.055f-width));
            if(target.sqrMagnitude<.001f)return;
            var ankle=foot.rotation;
            var change=Quaternion.FromToRotation(leg,target);
            hip.rotation=Quaternion.RotateTowards(Quaternion.identity,change,38)*hip.rotation;
            foot.rotation=ankle;
        }
        void SetStance(Transform hip,Transform foot,float side){
            if(!hip||!foot)return;
            var at=transform.InverseTransformPoint(foot.position);
            at.x=side*Mathf.Clamp(at.x*side,.125f,.19f);
            at.z=Mathf.Max(at.z,-.035f);
            var leg=foot.position-hip.position;
            var goal=transform.TransformPoint(at)-hip.position;
            var ankle=foot.rotation;
            hip.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(leg,goal),stance)*hip.rotation;
            foot.rotation=ankle;
        }
        internal void SetArmsAvailable(bool value){armsAvailable=value;RefreshVisibility();}
        internal void RefreshVisibility()
        {
            if(!ready||!game)return;
            bool show=game.ExpeditionLocalSkinView;
            legs.enabled=show;
            arms.enabled=show&&armsAvailable;
        }
        internal void DiagnosticParts(bool showArms,bool showLegs){
            if(!ready)return;
            legs.enabled=showLegs;
            arms.enabled=showArms&&armsAvailable;
        }
        void LateUpdate(){RefreshVisibility();}
    }

    internal sealed partial class SectorGame
    {
        internal bool ExpeditionLocalSkinView=>started&&panel!=Panel.Inventory&&
            (driving?!outsideDriverView:viewArms&&viewArms.gameObject.activeInHierarchy);
        internal bool ExpeditionLeftGripVisible=>driving?!outsideDriverView:
            leadRoot&&leadRoot.gameObject.activeInHierarchy;
        internal bool ExpeditionOnFoot=>!driving&&!passengerRiding&&!metroRiding;
    }
}
