using UnityEngine;
namespace Sector17
{
    /// <summary>Visual-only imported humanoid. The original host-owned faction root, capsule and animation proxy are retained.</summary>
    [RequireComponent(typeof(Animator))]
    internal sealed class FactionNpcPresentation:MonoBehaviour
    {
        Animator rig;Transform leftGoal,rightGoal;
        static readonly int Speed=Animator.StringToHash("Speed"),Grounded=Animator.StringToHash("Grounded");
        bool validSpeed,validGround;
        float actualSpeed;

        // Renderer.bounds is a conservative animated/culling envelope. Validate the authored
        // bind mesh in world metres instead, without a readable source or changed import memory.
        internal static bool TryBindBounds(SkinnedMeshRenderer skin,out Bounds world)
        {
            world=default;if(!skin||!skin.sharedMesh)return false;
            var local=skin.sharedMesh.bounds;var m=skin.transform.localToWorldMatrix;
            bool first=true;
            for(int i=0;i<8;i++){
                var corner=local.center+Vector3.Scale(local.extents,new Vector3(
                    (i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                var p=m.MultiplyPoint3x4(corner);
                if(!Finite(p))return false;
                if(first){world=new Bounds(p,Vector3.zero);first=false;}else world.Encapsulate(p);
            }
            return !first;
        }

        static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x)&&
            !float.IsNaN(v.y)&&!float.IsInfinity(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.z);
        static bool BodyBounds(Bounds b,Transform parent)=>b.size.y>1.45f&&b.size.y<2.1f&&
            Mathf.Abs(b.min.y-parent.position.y)<.22f;

        // Only used when a conservative envelope is outside the original strict gate.
        // Unity BakeMesh(false) includes renderer scale, but not translation/rotation:
        // applying transform scale again would shrink imported centimetre FBX vertices 100x.
        // No changes to the culling envelope, which must continue containing animated poses.
        static bool TryPoseBounds(SkinnedMeshRenderer[] skins,out Bounds world)
        {
            world=default;bool first=true;
            var baked=new Mesh();
            try{
                foreach(var skin in skins){
                    if(!skin||!skin.sharedMesh)return false;
                    baked.Clear();skin.BakeMesh(baked,false);
                    var vertices=baked.vertices;
                    if(vertices.Length!=skin.sharedMesh.vertexCount||vertices.Length==0)return false;
                    var origin=skin.transform.position;var rotation=skin.transform.rotation;
                    foreach(var vertex in vertices){
                        var p=origin+rotation*vertex;
                        if(!Finite(p))return false;
                        if(first){world=new Bounds(p,Vector3.zero);first=false;}else world.Encapsulate(p);
                    }
                }
                return !first;
            }finally{Destroy(baked);}
        }

        internal static FactionNpcPresentation Create(Transform parent,FactionNpcRole role)
        {
            string key=FactionNpcRoles.Resource(role);if(key==null)return null;
            var prefab=Resources.Load<GameObject>(key);
            if(!prefab){Debug.LogWarning("Faction NPC rejected "+role+": missing Resources/"+key);return null;}
            var model=Object.Instantiate(prefab,parent,false);
            var animator=model.GetComponentInChildren<Animator>(true);
            bool avatar=animator&&animator.avatar;
            bool avatarValid=avatar&&animator.avatar.isValid;
            bool human=animator&&animator.isHuman;
            bool controller=animator&&animator.runtimeAnimatorController;
            bool left=false,right=false,hasSpeed=false,hasGround=false;
            if(avatarValid&&human){
                left=animator.GetBoneTransform(HumanBodyBones.LeftHand);
                right=animator.GetBoneTransform(HumanBodyBones.RightHand);
            }
            if(controller)foreach(var parameter in animator.parameters){
                if(parameter.nameHash==Speed&&parameter.type==AnimatorControllerParameterType.Float)hasSpeed=true;
                if(parameter.nameHash==Grounded&&parameter.type==AnimatorControllerParameterType.Bool)hasGround=true;
            }
            var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool skinValid=skins.Length>0,hasBounds=false,hasBind=false;Bounds envelope=default,bind=default,pose=default;int vertices=0;
            foreach(var skin in skins){
                if(!skin.sharedMesh||skin.bones.Length<8||skin.sharedMaterials.Length==0){
                    Debug.LogWarning($"Faction NPC {role}: invalid skin {skin.name}: mesh={!!skin.sharedMesh} bones={skin.bones.Length} materials={skin.sharedMaterials.Length}");
                    skinValid=false;continue;
                }
                vertices+=skin.sharedMesh.vertexCount;
                if(!hasBounds){envelope=skin.bounds;hasBounds=true;}else envelope.Encapsulate(skin.bounds);
                if(!TryBindBounds(skin,out var part)){skinValid=false;continue;}
                if(!hasBind){bind=part;hasBind=true;}else bind.Encapsulate(part);
            }
            bool bindPass=hasBind&&BodyBounds(bind,parent), envelopePass=hasBounds&&BodyBounds(envelope,parent);
            bool posePass=false, measuredPose=false;
            if(avatarValid&&human&&controller&&skinValid&&bindPass&&!envelopePass){
                // The native imported MTF envelope at variant .024 was 2.12964m despite
                // authored 1.80m bind geometry. Verify actual deformed vertices, not a widened tolerance.
                measuredPose=true;
                try{posePass=TryPoseBounds(skins,out pose)&&BodyBounds(pose,parent);}
                catch(System.Exception e){Debug.LogWarning("Faction NPC "+role+" pose validation failed: "+e.Message);}
            }
            bool valid=animator&&avatarValid&&human&&controller&&left&&right&&hasSpeed&&
                skinValid&&vertices>=10000&&bindPass&&(envelopePass||posePass);
            if(!valid){
                Debug.LogWarning($"Faction NPC rejected {role}: animator={!!animator} avatar={avatar} avatarValid={avatarValid} human={human} controller={controller} hands={left}/{right} speed={hasSpeed} skins={skins.Length} skinValid={skinValid} vertices={vertices} bindPass={bindPass} bindHeight={bind.size.y:F4} bindFloor={bind.min.y-parent.position.y:F4} envelopePass={envelopePass} envelopeHeight={envelope.size.y:F4} envelopeFloor={envelope.min.y-parent.position.y:F4} measuredPose={measuredPose} posePass={posePass} poseHeight={pose.size.y:F4} poseFloor={pose.min.y-parent.position.y:F4}");
                model.SetActive(false);Destroy(model);return null;
            }
            if(measuredPose&&SaveDisk.TestMode)Debug.Log($"Faction NPC measured {role}: bindHeight={bind.size.y:F4} bindFloor={bind.min.y-parent.position.y:F4} envelopeHeight={envelope.size.y:F4} poseHeight={pose.size.y:F4} poseFloor={pose.min.y-parent.position.y:F4}");
            // Art has no gameplay colliders, controllers, AI or input. Preserve the authoritative capsule on the parent.
            foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            var present=animator.gameObject.AddComponent<FactionNpcPresentation>();present.rig=animator;
            present.validSpeed=hasSpeed;present.validGround=hasGround;
            if(present.validGround)animator.SetBool(Grounded,true);
            return present;
        }
        internal void Pose(bool moving)
        {
            actualSpeed=Mathf.MoveTowards(actualSpeed,moving?3.8f:0,Time.deltaTime*12);
            rig.SetFloat(Speed,actualSpeed);
        }
        internal void BindPoseGoals(Transform left,Transform right){leftGoal=left;rightGoal=right;}
        // Presentation only; existing rig already owns the authored equipment positions.
        void OnAnimatorIK(int layer)
        {
            if(layer!=0||!rig||!leftGoal||!rightGoal)return;
            Set(AvatarIKGoal.LeftHand,leftGoal.position);
            Set(AvatarIKGoal.RightHand,rightGoal.position);
        }
        void Set(AvatarIKGoal goal,Vector3 position)
        {
            rig.SetIKPositionWeight(goal,.95f);rig.SetIKPosition(goal,position);
        }
    }
}
