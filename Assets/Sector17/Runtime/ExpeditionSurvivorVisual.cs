using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // One skin used by the local pawn, remote peers and both inventory render paths.
    // The dependency contains only art and its animator, never a camera or controller.
    internal static class ExpeditionSurvivorVisual
    {
        internal const string ResourceKey="Sector17/Player/RustSurvivorVisual";
        static GameObject source;
        static bool warned;

        internal static GameObject Build(IndustrialArt art,Transform parent,int face,int skin,int hair)
        {
            if(!source)source=Resources.Load<GameObject>(ResourceKey);
            if(!source){
                if(!warned){warned=true;Debug.LogWarning("Sector17: survivor visual resource missing; using saved appearance fallback.");}
                return DClassArt.Build(art,parent,face,skin,hair);
            }
            var go=Object.Instantiate(source,parent,false);
            var anim=go.GetComponentInChildren<Animator>(true);
            if(anim&&anim.isHuman){
                anim.applyRootMotion=false; anim.SetBool("Grounded",true);
                // Evaluate the grounded idle before the one-shot portrait and bounds measurement.
                anim.Update(0f);
                // Face/skin/hair are retained by the existing save and LAN protocol.
                // Until authored variant meshes/maps are available, draw the same realistic
                // imported head for all indices, never a procedural legacy replacement.
                foreach(var rend in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if(IsHead(rend))rend.enabled=true;
            }
            return go;
        }

        static bool IsHead(Renderer r)=>r.name=="Head_Mesh" || (r is SkinnedMeshRenderer sk && sk.sharedMesh && sk.sharedMesh.name.StartsWith("Head_Mesh",System.StringComparison.Ordinal));

        internal static bool HasImportedHead(GameObject go)
        {
            if(!go || go.GetComponentInChildren<DClassArt>(true))return false;
            foreach(var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(IsHead(r) && r.enabled && r.sharedMesh && r.sharedMesh.vertexCount>1200 && r.sharedMaterials.Length>0)
                    return true;
            return false;
        }

        internal static bool SetLocalLayers(GameObject go,int hiddenLayer)
        {
            var anim=go.GetComponentInChildren<Animator>(true);
            foreach(var tr in go.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=anim?0:hiddenLayer;
            if(!anim)return false;
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
                if(IsHead(r))r.gameObject.layer=hiddenLayer;
            return true;
        }

        // Animation-culling bounds include every pose (jump, reach, sit). A portrait must
        // fit the geometry actually on screen, not the animation's swept volume.
        internal static Bounds PortraitBounds(Renderer r)
        {
            if(!(r is SkinnedMeshRenderer sk)||!sk.sharedMesh)return r.bounds;
            var tmp=new Mesh();
            try{
                // Use the same proved FBX-scale path as the visual importer and model QA.
                sk.BakeMesh(tmp,true);tmp.RecalculateBounds();
                var local=tmp.bounds;var tr=sk.transform;var b=new Bounds(tr.TransformPoint(local.center),Vector3.zero);
                for(int n=0;n<8;n++)b.Encapsulate(tr.TransformPoint(local.center+Vector3.Scale(local.extents,
                    new Vector3((n&1)==0?-1:1,(n&2)==0?-1:1,(n&4)==0?-1:1))));
                return b;
            }finally{Object.Destroy(tmp);}
        }

        // The imported visual has a measured 1.800 m feet-pivot height. An animation
        // sampled before its first render must not shrink the framing below the real head.
        internal static bool TryPortraitEnvelope(Transform root,out Bounds bounds)
        {
            bounds=default;
            if(!root || !HasImportedHead(root.gameObject))return false;
            bounds=new Bounds(root.TransformPoint(new Vector3(0,.92f,0)),Vector3.zero);
            for(int i=0;i<8;i++)bounds.Encapsulate(root.TransformPoint(new Vector3(
                (i&1)==0?-.42f:.42f,(i&2)==0?-.045f:1.885f,(i&4)==0?-.30f:.30f)));
            return true;
        }

        internal static bool BoundsOf(Transform root,out Bounds bounds)
        {
            bounds=default;bool found=false;
            foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
                if(!r.enabled || !r.gameObject.activeSelf || !r.gameObject.activeInHierarchy)continue;
                var posed=PortraitBounds(r);if(!found){bounds=posed;found=true;} else bounds.Encapsulate(posed);
            }
            if(TryPortraitEnvelope(root,out var envelope)){
                if(found)bounds.Encapsulate(envelope);else{bounds=envelope;found=true;}
            }
            return found;
        }
    }

    // Remote locomotion uses the same interpolated transform already replicated by the session.
    // No new packets, controller, colliders or authority are introduced.
    internal sealed class ExpeditionRemoteGait : MonoBehaviour
    {
        Animator anim; Vector3 prev; bool ready;
        void Awake(){anim=GetComponentInChildren<Animator>(true);}
        void OnEnable(){ready=false;}
        void LateUpdate(){
            if(!anim)return;
            var p=transform.position;var d=p-prev;d.y=0;float dt=Time.unscaledDeltaTime;
            float speed=ready&&dt>.0001f&&d.sqrMagnitude<4?Mathf.Min(d.magnitude/dt,8):0;
            anim.SetFloat("Speed",speed,.12f,dt);prev=p;ready=true;
        }
    }

    /// <summary>Drives the local skinned forearms and individual glove joints from the existing
    /// visual grip targets. It never writes to the item socket, pawn, camera or gameplay hitboxes.</summary>
    [DefaultExecutionOrder(110)]
    internal sealed class ExpeditionArmRetarget : MonoBehaviour
    {
        sealed class Hand
        {
            static readonly int[] Prefix={3,6,9,12,0}; // HumanBodyBones: thumb, index, middle, ring, little.
            readonly Transform upper,lower,palm;
            readonly Vector3 lowerRestPosition,palmRestPosition;
            readonly float upperLength,lowerLength;
            readonly bool localReach;
            readonly Transform targetElbow,targetPalm;
            readonly Transform[,] finger=new Transform[5,3], goal=new Transform[5,4];
            readonly Vector3[,] localAxis=new Vector3[5,3];
            readonly Quaternion palmOffset;
            readonly Renderer[] original;
            internal bool Valid{get;}

            internal Hand(Animator anim,ExpeditionFirstPersonParts parts,bool left,Transform elbow,Transform wrist,Transform[] bases,Transform[] mids,Transform[] tips,Transform[] ends,Renderer[] legacy)
            {
                original=legacy;targetElbow=elbow;targetPalm=wrist;
                localReach=parts&&parts.Ready;
                Transform Bone(HumanBodyBones id){
                    var originalBone=anim.GetBoneTransform(id);
                    return localReach?parts.LocalArmBone(originalBone):originalBone;
                }
                upper=Bone(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
                lower=Bone(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
                palm=Bone(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
                if(!upper||!lower||!palm||!wrist||!elbow)return;
                lowerRestPosition=lower.localPosition;palmRestPosition=palm.localPosition;
                upperLength=Vector3.Distance(upper.position,lower.position);lowerLength=Vector3.Distance(lower.position,palm.position);
                if(upperLength<.03f||lowerLength<.03f)return;
                int first=(int)(left?HumanBodyBones.LeftThumbProximal:HumanBodyBones.RightThumbProximal);
                for(int d=0;d<5;d++){
                    goal[d,0]=bases[d];goal[d,1]=mids[d];goal[d,2]=tips[d];goal[d,3]=ends[d];
                    for(int j=0;j<3;j++){
                        finger[d,j]=Bone((HumanBodyBones)(first+Prefix[d]+j));
                        if(!finger[d,j]||!goal[d,j]||!goal[d,j+1])return;
                    }
                    for(int j=0;j<3;j++){
                        var f=finger[d,j];var rest=j<2?finger[d,j+1].position-f.position:f.position-finger[d,j-1].position;
                        if(rest.sqrMagnitude<1e-10f)return;
                        localAxis[d,j]=f.InverseTransformDirection(rest.normalized);
                    }
                }
                var facing=Frame(palm.position,finger[1,0].position,finger[3,0].position-finger[0,0].position);
                palmOffset=Quaternion.Inverse(facing)*palm.rotation;
                Valid=true;
            }
            static Quaternion Frame(Vector3 wrist,Vector3 mid,Vector3 across)
            {
                var dir=mid-wrist;
                return Quaternion.LookRotation(dir,Vector3.Cross(dir,across));
            }
            static void Aim(Transform bone,Vector3 axis,Vector3 dest){
                if(axis.sqrMagnitude>1e-9f && dest.sqrMagnitude>1e-9f)
                    bone.rotation=Quaternion.FromToRotation(axis,dest)*bone.rotation;
            }
            internal float WristError=>Valid?Vector3.Distance(palm.position,targetPalm.position):float.PositiveInfinity;
            internal float StretchError=>Valid?Mathf.Max(Mathf.Abs(Vector3.Distance(upper.position,lower.position)-upperLength),
                Mathf.Abs(Vector3.Distance(lower.position,palm.position)-lowerLength)):float.PositiveInfinity;
            internal void Legacy(bool show){if(Valid)foreach(var r in original)if(r)r.forceRenderingOff=!show;}
            internal void Pose()
            {
                if(!Valid||!targetPalm.gameObject.activeInHierarchy)return;
                // Use constant-length analytic two-bone IK instead of teleporting elbow
                // and wrist transforms independently. Both sleeves and torso keep the
                // armature's authored translations/skin weights, even at full extension.
                lower.localPosition=lowerRestPosition;palm.localPosition=palmRestPosition;
                Vector3 shoulder=upper.position,w=targetPalm.position;
                Vector3 ray=w-shoulder;float raw=ray.magnitude;
                Vector3 axis=raw>1e-5f?ray/raw:(palm.position-shoulder).normalized;
                if(axis.sqrMagnitude<.5f)return;
                float a=Vector3.Distance(shoulder,lower.position),b=Vector3.Distance(lower.position,palm.position);
                if(a<.03f||b<.03f)return;
                // View-model targets may extend farther than world anatomical reach.
                // Only the mirrored, cropped forearm rig can move its upper origin;
                // world shoulders, torso, gameplay sockets and lower bone lengths stay fixed.
                if(localReach&&raw>a+b-.0005f){
                    float shift=Mathf.Min(.42f,Mathf.Max(0,raw-(a+b-.006f)));
                    upper.position+=axis*shift;
                    shoulder=upper.position;ray=w-shoulder;raw=ray.magnitude;
                    if(raw>1e-5f)axis=ray/raw;
                }
                float distance=Mathf.Clamp(raw,Mathf.Abs(a-b)+.0005f,a+b-.0005f);
                Vector3 pole=Vector3.ProjectOnPlane(targetElbow.position-shoulder,axis);
                if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(lower.position-shoulder,axis);
                if(pole.sqrMagnitude<1e-8f)pole=Vector3.ProjectOnPlane(targetPalm.up,axis);
                if(pole.sqrMagnitude<1e-8f)return;
                float along=(a*a-b*b+distance*distance)/(2*distance);
                float rise=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                Vector3 elbow=shoulder+axis*along+pole.normalized*rise;
                Vector3 reachable=shoulder+axis*distance;
                Aim(upper,lower.position-shoulder,elbow-shoulder);
                Aim(lower,palm.position-lower.position,reachable-lower.position);
                // Even when a strike is beyond reach, keep a plausible wrist orientation
                // and stop at anatomical extension. Never displace the actual item socket.
                palm.rotation=Frame(w,goal[1,0].position,goal[3,0].position-goal[0,0].position)*palmOffset;
                for(int d=0;d<5;d++)for(int j=0;j<3;j++){
                    var joint=finger[d,j];
                    Aim(joint,joint.TransformDirection(localAxis[d,j]),goal[d,j+1].position-goal[d,j].position);
                }
            }
        }

        internal bool ActiveHands=>right!=null&&left!=null&&right.Valid&&left.Valid;
        internal float RightGripError=>right==null?float.PositiveInfinity:right.WristError;
        internal float LeftGripError=>left==null?float.PositiveInfinity:left.WristError;
        internal float ArmStretchError=>!ActiveHands?float.PositiveInfinity:Mathf.Max(right.StretchError,left.StretchError);
        Animator anim;Hand right,left;
        ExpeditionFirstPersonParts firstPerson;
        CharacterController controller; Transform view;
        Renderer[] localParts;bool[] previousForceOff;bool inventoryHidden;
        internal bool InventoryHidden=>inventoryHidden;
        internal void SetInventoryHidden(bool hide){
            if(localParts==null||hide==inventoryHidden)return;
            for(int i=0;i<localParts.Length;i++){
                var r=localParts[i];if(!r)continue;
                if(hide){previousForceOff[i]=r.forceRenderingOff;r.forceRenderingOff=true;}
                else r.forceRenderingOff=previousForceOff[i];
            }
            inventoryHidden=hide;
        }
        Vector3 lastPosition; bool positioned;
        internal void Bind(Animator a,CharacterController cc,Transform v,Transform[] leftTargets,Transform[] rightTargets,
            Transform[][] leftDigits,Transform[][] rightDigits,Renderer[] oldL,Renderer[] oldR){
            anim=a;controller=cc;view=v;
            firstPerson=GetComponent<ExpeditionFirstPersonParts>();
            localParts=GetComponentsInChildren<Renderer>(true);previousForceOff=new bool[localParts.Length];
            if(firstPerson)firstPerson.SyncPose();
            left=new Hand(a,firstPerson,true,leftTargets[0],leftTargets[1],leftDigits[0],leftDigits[1],leftDigits[2],leftDigits[3],oldL);
            right=new Hand(a,firstPerson,false,rightTargets[0],rightTargets[1],rightDigits[0],rightDigits[1],rightDigits[2],rightDigits[3],oldR);
            // All or nothing: never layer an imported hand over a visible fallback hand.
            bool valid=left.Valid&&right.Valid;
            if(valid){left.Legacy(false);right.Legacy(false);}
            else{
                foreach(var sk in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if(sk.name=="Arms_Mesh")sk.gameObject.layer=28;
                Debug.LogWarning("Sector17: incomplete survivor finger map. Preserved original animated grip.");
            }
        }
        void OnEnable(){positioned=false;if(left!=null&&right!=null&&left.Valid&&right.Valid){left.Legacy(false);right.Legacy(false);}}
        void OnDisable(){SetInventoryHidden(false);left?.Legacy(true);right?.Legacy(true);}
        void Update(){
            if(!anim||!controller||!view||!view.gameObject.activeInHierarchy){positioned=false;return;}
            var pos=controller.transform.position;float dt=Time.deltaTime;Vector3 v=pos-lastPosition;v.y=0;
            float speed=positioned&&dt>.0001f&&v.sqrMagnitude<4?Mathf.Min(v.magnitude/dt,8):0;
            anim.SetFloat("Speed",speed,.09f,dt);anim.SetBool("Grounded",controller.isGrounded||!controller.enabled);
            anim.SetBool("Crouched",controller.height<1.6f);lastPosition=pos;positioned=true;
        }
        internal void RefreshPose(){
            // Copy source first, to remove old local shoulder translations each frame.
            // Seated first-person also mirrors the original driver's own animated hand IK.
            if(firstPerson)firstPerson.SyncPose();
            if(view&&view.gameObject.activeInHierarchy&&right!=null&&left!=null&&right.Valid&&left.Valid){right.Pose();left.Pose();}
        }
        void LateUpdate(){RefreshPose();}
    }

    internal sealed partial class SectorGame
    {
        void BindExpeditionSurvivor(){
            if(!dWorld || !viewArms || !freePalm || !leadPalm)return;
            var attached=dWorld.GetComponent<ExpeditionArmRetarget>();
            if(attached){attached.SetInventoryHidden(panel==Panel.Inventory);return;}
            var a=dWorld.GetComponentInChildren<Animator>(true);if(!a||!a.isHuman)return;
            // Build actual local subsets before retarget captures its own renderer array,
            // so the existing inventory hide/restore also covers these derived meshes.
            var localParts=dWorld.GetComponent<ExpeditionFirstPersonParts>();
            if(!localParts){localParts=dWorld.AddComponent<ExpeditionFirstPersonParts>();localParts.Bind(this,eye);}
            Renderer[] RenderersOf(SleeveRig s,HandSculpt hand)=>new[]{s.upper.GetComponent<Renderer>(),s.fold.GetComponent<Renderer>(),s.cloth.GetComponent<Renderer>(),s.skin.GetComponent<Renderer>(),(Renderer)hand.surface};
            var retarget=dWorld.AddComponent<ExpeditionArmRetarget>();
            retarget.Bind(a,controller,viewArms,
                new[]{leadSleeve.lower,leadPalm},new[]{rearSleeve.lower,freePalm},
                new[]{leadMcp,leadHand.middle,leadDip,leadTips},new[]{flexBase,handSkin.middle,flexTip,tipPoint},
                RenderersOf(leadSleeve,leadHand),RenderersOf(rearSleeve,handSkin));
            retarget.SetInventoryHidden(panel==Panel.Inventory);
        }
    }
}
