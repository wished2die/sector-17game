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
        bool ready,armsAvailable,kneeCleanBound;
        Mesh localBodyMesh;
        Transform leftHip,rightHip,spine,leftShoulder,rightShoulder,leftFoot,rightFoot,leftKnee,rightKnee,leftToe,rightToe;
        Matrix4x4 leftRestAnkle,rightRestAnkle;
        Quaternion leftRestToeRotation,rightRestToeRotation;
        bool crouchRestReady;
        float plantedCrouch,lastPlantedCrouch;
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
            kneeCleanBound&&legs.sharedMesh==localBodyMesh&&arms.sharedMesh==originalArms.sharedMesh&&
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
            var sourceLeftFoot=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var sourceRightFoot=animator.GetBoneTransform(HumanBodyBones.RightFoot);
            var sourceLeftToe=animator.GetBoneTransform(HumanBodyBones.LeftToes);
            var sourceRightToe=animator.GetBoneTransform(HumanBodyBones.RightToes);
            leftToe=localRig.Get(sourceLeftToe);rightToe=localRig.Get(sourceRightToe);
            // Bindpose data is the authored, flat-sole rest pose in mesh space.
            // Cache it, not a guessed ankle orientation or a different rig.
            if(leftToe&&rightToe&&leftToe.parent==leftFoot&&rightToe.parent==rightFoot&&
               TryRestBone(sourceLeftFoot,out leftRestAnkle)&&TryRestBone(sourceRightFoot,out rightRestAnkle)&&
               TryRestBone(sourceLeftToe,out var leftRestToe)&&TryRestBone(sourceRightToe,out var rightRestToe)){
                leftRestToeRotation=(leftRestAnkle.inverse*leftRestToe).rotation;
                rightRestToeRotation=(rightRestAnkle.inverse*rightRestToe).rotation;
                crouchRestReady=true;
            }
            spine=localRig.Get(animator.GetBoneTransform(HumanBodyBones.Spine));
            leftShoulder=localRig.Get(animator.GetBoneTransform(HumanBodyBones.LeftUpperArm));
            rightShoulder=localRig.Get(animator.GetBoneTransform(HumanBodyBones.RightUpperArm));
            legs=Replica(originalBody,"LocalFPBody",false,legBones,localRig.Get(originalBody.rootBone));
            kneeCleanBound=TryBindKneeClean();
            localBodyMesh=legs.sharedMesh;
            if(!kneeCleanBound)Debug.LogError("Sector17: FP knee-clean mesh failed import/bind validation; retained original visible body.");
            arms=Replica(originalArms,"LocalFPArms",true,armBones,localRig.Get(originalArms.rootBone));
            ready=true;SyncPose();RefreshVisibility();
            return true;
        }

        // Only the local replica uses the Blender-authored mesh with ten detached
        // knee accessories removed. World skin, avatar, arms and rig stay original.
        bool TryBindKneeClean()
        {
            var asset=Resources.Load<GameObject>("Sector17/Player/RustSurvivorFPKneeClean");
            if(!asset)return false;
            var skin=asset.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if(!skin||!skin.sharedMesh||!skin.rootBone)return false;
            var candidate=skin.sharedMesh;
            long triangles=0;
            for(int i=0;i<candidate.subMeshCount;i++)triangles+=candidate.GetIndexCount(i)/3;
            if(triangles!=23777||candidate.subMeshCount!=4)return false;
            var sourceBones=originalBody.bones;var sourceBind=originalBody.sharedMesh.bindposes;
            var candidateBones=skin.bones;var candidateBind=candidate.bindposes;
            if(sourceBones.Length!=sourceBind.Length||candidateBones.Length!=candidateBind.Length||candidateBones.Length==0)return false;

            var sourceByName=new Dictionary<string,int>();
            for(int i=0;i<sourceBones.Length;i++){
                if(!sourceBones[i]||sourceByName.ContainsKey(sourceBones[i].name))return false;
                sourceByName.Add(sourceBones[i].name,i);
            }
            var mapped=new Transform[candidateBones.Length];
            Matrix4x4 coordinateMap=Matrix4x4.identity;
            for(int i=0;i<candidateBones.Length;i++){
                var b=candidateBones[i];
                if(!b||!sourceByName.TryGetValue(b.name,out int sourceIndex))return false;
                mapped[i]=localRig.Get(sourceBones[sourceIndex]);if(!mapped[i])return false;
                // The exported body may use a different local FBX basis, but
                // original and imported per-bone bind frames must be compatible
                // via one common mesh-space transform, never guessed per limb.
                if(i==0)coordinateMap=sourceBind[sourceIndex].inverse*candidateBind[i];
                var expected=sourceBind[sourceIndex]*coordinateMap;
                for(int row=0;row<4;row++)for(int col=0;col<4;col++){
                    float a=expected[row,col],c=candidateBind[i][row,col];
                    if(float.IsNaN(a)||float.IsInfinity(a)||float.IsNaN(c)||float.IsInfinity(c)||
                       Mathf.Abs(a-c)>.001f*Mathf.Max(1f,Mathf.Abs(c)))return false;
                }
            }
            if(!sourceByName.TryGetValue(skin.rootBone.name,out int rootIndex))return false;
            var mappedRoot=localRig.Get(sourceBones[rootIndex]);if(!mappedRoot||mappedRoot!=localRig.Get(originalBody.rootBone))return false;
            var cb=candidate.bounds;var mappedBounds=new Bounds(coordinateMap.MultiplyPoint3x4(cb.center),Vector3.zero);
            for(int i=0;i<8;i++)mappedBounds.Encapsulate(coordinateMap.MultiplyPoint3x4(cb.center+Vector3.Scale(cb.extents,
                new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            var sb=originalBody.sharedMesh.bounds;float tolerance=.004f*Mathf.Max(.001f,sb.size.magnitude);
            if((mappedBounds.min-sb.min).magnitude>tolerance||(mappedBounds.max-sb.max).magnitude>tolerance)return false;

            var originalMats=originalBody.sharedMaterials;var candidateMats=skin.sharedMaterials;
            if(candidateMats.Length!=candidate.subMeshCount)return false;
            // The knee-clean FBX references the neutral skin. Resolve that slot to the
            // selected shared material before matching it against the live body.
            var stamp=GetComponent<SurvivorLooksStamp>();
            var looks=stamp?SurvivorLooks088.Ready:null;
            var mats=new Material[candidateMats.Length];
            for(int i=0;i<mats.Length;i++){
                var expected=candidateMats[i];
                if(!expected)return false;
                if(looks&&expected==looks.BodyMaterial(0))expected=looks.BodyMaterial(stamp.Skin);
                if(looks&&expected==looks.HeadMaterial(0))expected=looks.HeadMaterial(stamp.Skin);
                foreach(var m in originalMats)if(m&&m.name==expected.name){mats[i]=m;break;}
                if(!mats[i])return false;
            }
            // All checks passed without mutating the existing fallback replica.
            legs.sharedMesh=candidate;legs.bones=mapped;legs.rootBone=mappedRoot;
            legs.sharedMaterials=mats;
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
        bool TryRestBone(Transform bone,out Matrix4x4 rest)
        {
            rest=Matrix4x4.identity;if(!bone)return false;
            var bones=originalBody.bones;var bind=originalBody.sharedMesh.bindposes;
            if(bones.Length!=bind.Length)return false;
            for(int i=0;i<bones.Length;i++)if(bones[i]==bone){
                rest=bind[i].inverse;
                for(int row=0;row<4;row++)for(int col=0;col<4;col++){
                    float v=rest[row,col];if(float.IsNaN(v)||float.IsInfinity(v))return false;
                }
                return true;
            }
            return false;
        }
        Matrix4x4 RestAnkleWorld(bool left)=>originalBody.transform.localToWorldMatrix*(left?leftRestAnkle:rightRestAnkle);

        // Independent native check of the actual mirrored ankle transforms.
        // No physics/ground ray or camera changes are involved.
        internal float PlantedCrouchBlend=>lastPlantedCrouch;
        internal bool PlantedCrouchMetrics(out float ankleHeightError,out float restAngle,out float width)
        {
            ankleHeightError=restAngle=width=float.PositiveInfinity;
            if(!crouchRestReady||!leftFoot||!rightFoot)return false;
            var l=transform.InverseTransformPoint(leftFoot.position);
            var r=transform.InverseTransformPoint(rightFoot.position);
            var lr=RestAnkleWorld(true);var rr=RestAnkleWorld(false);
            ankleHeightError=Mathf.Max(Mathf.Abs(l.y-transform.InverseTransformPoint(lr.GetColumn(3)).y),
                Mathf.Abs(r.y-transform.InverseTransformPoint(rr.GetColumn(3)).y));
            restAngle=Mathf.Max(Quaternion.Angle(leftFoot.rotation,lr.rotation),Quaternion.Angle(rightFoot.rotation,rr.rotation));
            width=r.x-l.x;
            return !float.IsNaN(ankleHeightError)&&!float.IsNaN(restAngle)&&!float.IsNaN(width)&&l.x<0&&r.x>0;
        }
        internal Transform LocalArmBone(Transform original)=>ready&&localRig!=null?localRig.Get(original):null;
        internal Transform LocalLegJointForCheck(Transform original)=>ready&&localRig!=null?localRig.Existing(original):null;
        internal void SyncPose(){
            lastPlantedCrouch=0;
            if(!ready||!game)return;
            localRig.CopyPose();
            // Resolve the animated pelvis in the pawn frame after Animator evaluation.
            // Retain vertical gait and small hip roll, never pitch the body with the eye.
            localRig.Root.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            if(!game.ExpeditionOnFoot||!leftHip||!rightHip)return;
            // Save actual animated ankles before the cosmetic pelvis re-centering.
            var sourceLeftSole=leftFoot?leftFoot.position:Vector3.zero;
            var sourceRightSole=rightFoot?rightFoot.position:Vector3.zero;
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
                // Blend the original animation soles back in as eye height/pitch
                // requires compensation. Normal upright locomotion is unchanged.
                var lf=Vector3.Lerp(leftFoot.position,sourceLeftSole,clearance);
                var rf=Vector3.Lerp(rightFoot.position,sourceRightSole,clearance);
                // The authored stationary crouch clip has one raised/tucked ankle.
                // Only when grounded and nearly stationary, settle both soles to
                // the measured flat rest height and the clip's mean fore/aft
                // support. Keep the existing forward bias, leg lengths and eye.
                float planted=crouchRestReady?plantedCrouch*low:0;
                Quaternion lAnkle=leftFoot.rotation,rAnkle=rightFoot.rotation;
                if(planted>0){
                    var originalL=transform.InverseTransformPoint(sourceLeftSole);
                    var originalR=transform.InverseTransformPoint(sourceRightSole);
                    float z=(originalL.z+originalR.z)*.5f;
                    var restL=RestAnkleWorld(true);var restR=RestAnkleWorld(false);
                    var l=new Vector3(-Mathf.Clamp(Mathf.Abs(originalL.x),.125f,.19f),
                        transform.InverseTransformPoint(restL.GetColumn(3)).y,z);
                    var r=new Vector3(Mathf.Clamp(Mathf.Abs(originalR.x),.125f,.19f),
                        transform.InverseTransformPoint(restR.GetColumn(3)).y,z);
                    lf=Vector3.Lerp(lf,transform.TransformPoint(l),planted);
                    rf=Vector3.Lerp(rf,transform.TransformPoint(r),planted);
                    lAnkle=Quaternion.Slerp(lAnkle,restL.rotation,planted);
                    rAnkle=Quaternion.Slerp(rAnkle,restR.rotation,planted);
                }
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
                    FitLeg(leftHip,leftKnee,leftFoot,lf,clearance,planted,lAnkle);
                    FitLeg(rightHip,rightKnee,rightFoot,rf,clearance,planted,rAnkle);
                    if(planted>0){
                        leftToe.localRotation=Quaternion.Slerp(leftToe.localRotation,leftRestToeRotation,planted);
                        rightToe.localRotation=Quaternion.Slerp(rightToe.localRotation,rightRestToeRotation,planted);
                        lastPlantedCrouch=planted;
                    }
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
        void FitLeg(Transform hip,Transform knee,Transform foot,Vector3 target,float clearance,float planted,Quaternion restAnkle)
        {
            if(!knee)return;
            var ankle=planted>0?restAnkle:foot.rotation;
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
            if(planted>0)bend=Vector3.Lerp(bend.normalized,transform.forward,planted);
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
            float settle=grounded&&crouched?1-Mathf.InverseLerp(.05f,.25f,velocity.magnitude):0;
            plantedCrouch=settle>0?Mathf.MoveTowards(plantedCrouch,settle,12f*Time.deltaTime):0;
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
