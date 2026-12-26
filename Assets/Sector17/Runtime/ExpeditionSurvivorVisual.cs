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
            // Presentation has no physics. Keep exactly the player's own separate capsule,
            // even if an imported art prefab gains a collider in a later revision.
            foreach(var c in go.GetComponentsInChildren<Collider>(true))c.enabled=false;
            if(!anim)return false;
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))r.gameObject.layer=hiddenLayer;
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

    // Read-only contact samples from the existing prop, never a new mesh/collider.
    // The authored marker/handle pose remains authoritative for unreadable meshes,
    // a released grip, or a digit with no nearby surface.
    internal sealed class GripSurface
    {
        const int PerHand=6;
        readonly Renderer[] owner=new Renderer[2*PerHand];
        readonly Vector3[] local=new Vector3[2*PerHand];
        readonly Vector3[] surfaceLocal=new Vector3[2*PerHand],normalLocal=new Vector3[2*PerHand];

        internal GripSurface(Renderer[] surfaces,Transform wrist,Transform[] tips,Transform support,Transform[] other)
        {
            if(surfaces==null)return;
            int count=support.gameObject.activeInHierarchy?2*PerHand:PerHand;
            var query=new Vector3[count];
            var distances=new float[count];
            for(int i=0;i<count;i++){
                int d=i%PerHand;
                var hand=i<PerHand?wrist:support;
                query[i]=d==5?hand.TransformPoint(0,-.013f,.064f):(i<PerHand?tips:other)[d].position;
                distances[i]=.024f*.024f;
            }
            foreach(var r in surfaces){
                if(!(r is MeshRenderer)||!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy||
                    !r.TryGetComponent<MeshFilter>(out var filter))continue;
                var mesh=filter.sharedMesh;
                if(!mesh||!mesh.isReadable)continue;
                var bounds=r.bounds;
                int mask=0;
                for(int i=0;i<count;i++)if(bounds.SqrDistance(query[i])<distances[i])mask|=1<<i;
                if(mask==0)continue;
                var points=mesh.vertices;
                var matrix=r.localToWorldMatrix;
                bool reversed=matrix.determinant<0;
                for(int i=0;i<points.Length;i++)points[i]=matrix.MultiplyPoint3x4(points[i]);
                var ix=mesh.triangles;
                var inverse=r.worldToLocalMatrix;
                for(int t=0;t+2<ix.Length;t+=3){
                    Vector3 a=points[ix[t]],b=points[ix[t+1]],c=points[ix[t+2]];
                    var n=Vector3.Cross(b-a,c-a);
                    if(n.sqrMagnitude<1e-16f)continue;
                    n.Normalize();
                    if(reversed)n=-n;
                    for(int i=0;i<count;i++){
                        if((mask&(1<<i))==0)continue;
                        var p=query[i];
                        float gap=Vector3.Dot(p-a,n);
                        if(gap*gap>=distances[i])continue;
                        var closest=OnTriangle(p,a,b,c);
                        float dist=(closest-p).sqrMagnitude;
                        if(dist>=distances[i])continue;
                        distances[i]=dist;
                        owner[i]=r;
                        float pad=i%PerHand==5?.002f:i%PerHand==4?.010f:.008f;
                        local[i]=inverse.MultiplyPoint3x4(closest+n*pad);
                        surfaceLocal[i]=inverse.MultiplyPoint3x4(closest);
                        normalLocal[i]=matrix.transpose.MultiplyVector(n).normalized;
                    }
                }
            }
        }
        static Vector3 OnTriangle(Vector3 p,Vector3 a,Vector3 b,Vector3 c){
            Vector3 ab=b-a,ac=c-a;
            float d1=Vector3.Dot(ab,p-a),d2=Vector3.Dot(ac,p-a);
            if(d1<=0&&d2<=0)return a;
            float d3=Vector3.Dot(ab,p-b),d4=Vector3.Dot(ac,p-b);
            if(d3>=0&&d4<=d3)return b;
            float vc=d1*d4-d3*d2;
            if(vc<=0&&d1>=0&&d3<=0)return a+ab*(d1/(d1-d3));
            float d5=Vector3.Dot(ab,p-c),d6=Vector3.Dot(ac,p-c);
            if(d6>=0&&d5<=d6)return c;
            float vb=d5*d2-d1*d6;
            if(vb<=0&&d2>=0&&d6<=0)return a+ac*(d2/(d2-d6));
            float va=d3*d6-d5*d4;
            if(va<=0&&d4>=d3&&d5>=d6)return b+(c-b)*((d4-d3)/(d4-d3+d5-d6));
            return a+(ab*vb+ac*vc)/(va+vb+vc);
        }
        internal Vector3 Goal(bool left,int digit,Vector3 authored,float scale){
            TryGoal(left,digit,authored,scale,-1,out var point,out _);
            return point;
        }
        internal bool TryGoal(bool left,int digit,Vector3 authored,float scale,float padRadius,out Vector3 point,out Vector3 surfaceTarget){
            point=surfaceTarget=authored;
            int i=(left?PerHand:0)+digit;
            var r=owner[i];
            if(!r||!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy)return false;
            var target=r.transform.TransformPoint(local[i]);
            if(padRadius>0){
                var normal=r.worldToLocalMatrix.transpose.MultiplyVector(normalLocal[i]).normalized;
                target=r.transform.TransformPoint(surfaceLocal[i])+normal*padRadius;
            }
            surfaceTarget=target;
            var delta=target-authored;
            float gap=delta.magnitude/Mathf.Max(.001f,scale);
            // Do not drag a released hand back, or snap to a moving accessory.
            float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.016f,.034f,gap));
            point=authored+delta*weight;
            return weight>.5f;
        }
    }

    /// <summary>Drives the local skinned forearms and individual glove joints from the existing
    /// visual grip targets. It never writes to the item socket, pawn, camera or gameplay hitboxes.</summary>
    [DefaultExecutionOrder(110)]
    internal sealed class ExpeditionArmRetarget : MonoBehaviour
    {
        // Numeric pad centers/radii authored by native Blender MCP on the unchanged
        // imported glove geometry. Ratios normalize for the actual retargeted phalanx.
        [System.Serializable] sealed class ContactCalibration
        {
            public int schema;
            public string rigSourceSha256;
            public float[] leftCenterRatio,rightCenterRatio,leftRadiusRatio,rightRadiusRatio;
            static ContactCalibration loaded;
            static bool attempted;
            static bool Valid(float[] values,float minimum,float maximum){
                if(values==null||values.Length!=5)return false;
                foreach(float v in values)if(float.IsNaN(v)||float.IsInfinity(v)||v<minimum||v>maximum)return false;
                return true;
            }
            internal static ContactCalibration Load(){
                if(attempted)return loaded;
                attempted=true;
                var text=Resources.Load<TextAsset>("Sector17/Player/FpHandContactCalibration");
                if(!text)return null;
                try{
                    var c=JsonUtility.FromJson<ContactCalibration>(text.text);
                    if(c!=null&&c.schema==1&&c.rigSourceSha256=="42bff2ecb014fc050c679062bf6c098d3cc08496b0dcc6f5fdb0db1fe0d9b3fb"&&
                       Valid(c.leftCenterRatio,.25f,2.8f)&&Valid(c.rightCenterRatio,.25f,2.8f)&&
                       Valid(c.leftRadiusRatio,.07f,.85f)&&Valid(c.rightRadiusRatio,.07f,.85f))loaded=c;
                }catch(System.Exception ex){Debug.LogWarning("Sector17: invalid Blender contact calibration: "+ex.Message);}
                return loaded;
            }
        }
        sealed class Hand
        {
            static readonly int[] Prefix={3,6,9,12,0}; // HumanBodyBones: thumb, index, middle, ring, little.
            readonly Transform upper,lower,palm,clavicle;
            readonly Vector3 lowerRestPosition,palmRestPosition;
            readonly float upperLength,lowerLength;
            readonly bool localReach;
            readonly Transform targetElbow,targetPalm,eye;
            readonly float side;
            readonly Transform[,] finger=new Transform[5,3], goal=new Transform[5,4];
            readonly Vector3[,] localAxis=new Vector3[5,3];
            readonly Quaternion palmOffset,upperOffset,lowerOffset;
            readonly Quaternion[,] fingerRest=new Quaternion[5,3];
            readonly float[] padCenterRatio,padRadiusRatio;
            readonly Renderer[] original;
            Transform[] presentationBones;
            Vector3[] relaxedPositions,relaxedScales;
            Quaternion[] relaxedRotations;
            internal bool Valid{get;}

            internal Hand(Animator anim,ExpeditionFirstPersonParts parts,bool left,Transform elbow,Transform wrist,Transform[] bases,Transform[] mids,Transform[] tips,Transform[] ends,Renderer[] legacy,Transform camera)
            {
                original=legacy;targetElbow=elbow;targetPalm=wrist;eye=camera;side=left?-1:1;
                var calibration=ContactCalibration.Load();
                if(calibration!=null){
                    padCenterRatio=left?calibration.leftCenterRatio:calibration.rightCenterRatio;
                    padRadiusRatio=left?calibration.leftRadiusRatio:calibration.rightRadiusRatio;
                }
                localReach=parts&&parts.Ready;
                // Failure must not put procedural IK on the external world avatar.
                if(!localReach)return;
                Transform Bone(HumanBodyBones id)=>parts.LocalArmBone(anim.GetBoneTransform(id));
                clavicle=Bone(left?HumanBodyBones.LeftShoulder:HumanBodyBones.RightShoulder);
                upper=Bone(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
                lower=Bone(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
                palm=Bone(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
                if(!upper||!lower||!palm||!wrist||!elbow)return;
                lowerRestPosition=lower.localPosition;palmRestPosition=palm.localPosition;
                upperLength=Vector3.Distance(upper.position,lower.position);lowerLength=Vector3.Distance(lower.position,palm.position);
                if(upperLength<.03f||lowerLength<.03f)return;
                // Calibrate each segment's authored roll once. Copying swing-animation
                // rotations and merely aiming their axes leaves arbitrary sleeve twist.
                var upAxis=lower.position-upper.position;var lowAxis=palm.position-lower.position;
                var restNormal=Vector3.Cross(upAxis,lowAxis);
                if(restNormal.sqrMagnitude<1e-8f)restNormal=Vector3.Cross(upAxis,anim.transform.forward);
                if(restNormal.sqrMagnitude<1e-8f)restNormal=Vector3.Cross(upAxis,anim.transform.up);
                if(restNormal.sqrMagnitude<1e-8f)return;
                upperOffset=Quaternion.Inverse(Quaternion.LookRotation(upAxis,restNormal))*upper.rotation;
                lowerOffset=Quaternion.Inverse(Quaternion.LookRotation(lowAxis,restNormal))*lower.rotation;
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
                        fingerRest[d,j]=f.localRotation;
                    }
                }
                var facing=Frame(palm.position,finger[1,0].position,finger[3,0].position-finger[0,0].position);
                palmOffset=Quaternion.Inverse(facing)*palm.rotation;
                var ordered=new System.Collections.Generic.List<Transform>(19);
                if(clavicle)ordered.Add(clavicle);
                ordered.Add(upper);ordered.Add(lower);ordered.Add(palm);
                for(int d=0;d<5;d++)for(int j=0;j<3;j++)ordered.Add(finger[d,j]);
                presentationBones=ordered.ToArray();
                relaxedPositions=new Vector3[ordered.Count];
                relaxedScales=new Vector3[ordered.Count];
                relaxedRotations=new Quaternion[ordered.Count];
                Valid=true;
            }
            // Capture the Animator's mirrored pose before targeting the view
            // carrier. Blending local transforms preserves the bone hierarchy.
            internal void CaptureRelaxed(){
                for(int i=0;i<presentationBones.Length;i++){
                    var b=presentationBones[i];
                    relaxedPositions[i]=b.localPosition;
                    relaxedRotations[i]=b.localRotation;
                    relaxedScales[i]=b.localScale;
                }
            }
            internal void BlendRelaxed(float gripWeight){
                for(int i=0;i<presentationBones.Length;i++){
                    var b=presentationBones[i];
                    b.SetLocalPositionAndRotation(Vector3.Lerp(relaxedPositions[i],b.localPosition,gripWeight),
                        Quaternion.Slerp(relaxedRotations[i],b.localRotation,gripWeight));
                    b.localScale=Vector3.Lerp(relaxedScales[i],b.localScale,gripWeight);
                }
            }
            static Quaternion Frame(Vector3 wrist,Vector3 mid,Vector3 across)
            {
                var dir=mid-wrist;
                if(dir.sqrMagnitude<1e-8f)return Quaternion.identity;
                var normal=Vector3.Cross(dir,across);
                if(normal.sqrMagnitude<1e-10f)normal=Vector3.Cross(dir,Vector3.right);
                if(normal.sqrMagnitude<1e-10f)normal=Vector3.Cross(dir,Vector3.up);
                return Quaternion.LookRotation(dir,normal);
            }
            static void Aim(Transform bone,Vector3 axis,Vector3 dest){
                if(axis.sqrMagnitude>1e-9f && dest.sqrMagnitude>1e-9f)
                    bone.rotation=Quaternion.FromToRotation(axis,dest)*bone.rotation;
            }
            internal float WristError=>Valid?Vector3.Distance(palm.position,targetPalm.position):float.PositiveInfinity;
            internal int MeasuredPadContacts{get;private set;}
            internal float PadContactError{get;private set;}
            internal void ResetPadEvidence(){MeasuredPadContacts=0;PadContactError=0;}
            internal float StretchError=>Valid?Mathf.Max(Mathf.Abs(Vector3.Distance(upper.position,lower.position)-upperLength),
                Mathf.Abs(Vector3.Distance(lower.position,palm.position)-lowerLength)):float.PositiveInfinity;
            internal void Legacy(bool show){foreach(var r in original)if(r)r.forceRenderingOff=!show;}
            // The shoulder stays attached to the original garment. Allow the
            // clavicle to follow the reach by rotation only, before solving the arm.
            internal void PrepareShoulder(float freeGuard){
                if(!Valid||!clavicle||!targetPalm.gameObject.activeInHierarchy)return;
                var bone=upper.position-clavicle.position;
                float k=Mathf.Max(.001f,Mathf.Abs(targetPalm.lossyScale.x));
                var reach=eye.position+(targetPalm.position-eye.position)/k-upper.position;
                if(bone.sqrMagnitude<1e-8f||reach.sqrMagnitude<1e-8f)return;
                float drive=Mathf.InverseLerp(.7f,1f,reach.magnitude/(upperLength+lowerLength));
                var turn=Quaternion.FromToRotation(bone,reach);
                // Follow only the extending fist. Keep the covering side in guard.
                float extension=Mathf.InverseLerp(.40f,.56f,eye.InverseTransformPoint(targetPalm.position).z);
                float swing=18f+freeGuard*extension*26f;
                clavicle.rotation=Quaternion.RotateTowards(Quaternion.identity,turn,drive*swing)*clavicle.rotation;
            }
            // Intersect the actual carrier ray pivot + k*(target-pivot) with the
            // shoulder's reach sphere. Works with a translated or pre-scaled carrier.
            internal float FitVisualScale(Vector3 pivot){
                if(!Valid||!targetPalm.gameObject.activeInHierarchy)return 1;
                Vector3 delta=targetPalm.position-pivot,offset=pivot-upper.position;
                float reach=upperLength+lowerLength-.003f;
                if((delta+offset).sqrMagnitude<=reach*reach)return 1;
                float a=delta.sqrMagnitude,b=Vector3.Dot(offset,delta);
                if(a<1e-10f)return 1;
                float discriminant=b*b-a*(offset.sqrMagnitude-reach*reach);
                // If the eye is outside the reach sphere (e.g. transient change
                // of stance), choose the closest point, never stretch a bone.
                return Mathf.Clamp((-b+Mathf.Sqrt(Mathf.Max(0,discriminant)))/a,.001f,1);
            }
            internal float SurfaceLimit(){
                if(!targetPalm.gameObject.activeInHierarchy)return 1;
                var b=new Bounds(palm.position,Vector3.zero);
                for(int d=0;d<5;d++){
                    for(int j=0;j<3;j++)b.Encapsulate(finger[d,j].position);
                    var tip=finger[d,2];
                    b.Encapsulate(tip.position+tip.TransformDirection(localAxis[d,2])*(.026f*Mathf.Abs(targetPalm.lossyScale.x)));
                }
                return SectorGame.ClearVolume(eye.position,b.center,b.extents+Vector3.one*(.027f*Mathf.Abs(targetPalm.lossyScale.x)),
                    Quaternion.identity,1);
            }
            internal void Pose(GripSurface contact)
            {
                ResetPadEvidence();
                if(!Valid||!eye)return;
                // The shared skin keeps the inactive arm in the source clip.
                if(!targetPalm.gameObject.activeInHierarchy)return;
                lower.localPosition=lowerRestPosition;palm.localPosition=palmRestPosition;
                Vector3 w=targetPalm.position;
                float a=upperLength,b=lowerLength;
                Vector3 shoulder=upper.position,ray=w-shoulder;
                float raw=ray.magnitude;
                Vector3 axis=raw>1e-5f?ray/raw:eye.forward;
                float distance=Mathf.Clamp(raw,Mathf.Abs(a-b)+.0005f,a+b-.0005f);
                // Keep elbow in the same anatomical half-plane even if the old procedural
                // target crosses the wrist axis during a fast visual animation.
                Vector3 anatomical=Vector3.ProjectOnPlane(-eye.up+eye.right*side*.62f,axis);
                if(anatomical.sqrMagnitude<1e-7f)anatomical=Vector3.ProjectOnPlane(eye.right*side,axis);
                if(anatomical.sqrMagnitude<1e-7f)anatomical=Vector3.ProjectOnPlane(eye.forward,axis);
                if(anatomical.sqrMagnitude<1e-8f)return;
                anatomical.Normalize();
                Vector3 proposed=Vector3.ProjectOnPlane(targetElbow.position-shoulder,axis);
                Vector3 pole=anatomical;
                if(proposed.sqrMagnitude>1e-6f){
                    float blend=.52f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.025f,.14f,proposed.magnitude));
                    var direction=proposed.normalized;
                    blend*=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.08f,.38f,Vector3.Dot(anatomical,direction)));
                    if(blend>0)pole=Vector3.Slerp(anatomical,direction,blend).normalized;
                }
                float along=(a*a-b*b+distance*distance)/(2*distance);
                float rise=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                Vector3 elbow=shoulder+axis*along+pole*rise;
                Vector3 reachable=shoulder+axis*distance;
                var plane=Vector3.Cross(elbow-shoulder,reachable-elbow);
                if(plane.sqrMagnitude<1e-10f)plane=Vector3.Cross(pole,axis);
                // Rebuild orientation from the actual bend plane every frame, independent
                // of the sprint/airborne/landing clip's upper arm twist.
                upper.rotation=Quaternion.LookRotation(elbow-shoulder,plane)*upperOffset;
                lower.rotation=Quaternion.LookRotation(reachable-lower.position,plane)*lowerOffset;
                // Match the projected size of the grip targets. SyncPose restores
                // the imported scale before every pass, including repeat presentation.
                float scale=Mathf.Abs(targetPalm.lossyScale.x);
                palm.localScale*=scale;
                palm.rotation=Frame(w,goal[1,0].position,goal[3,0].position-goal[0,0].position)*palmOffset;
                if(contact!=null){
                    var pad=targetPalm.TransformPoint(0,-.013f,.064f);
                    var to=contact.Goal(side<0,5,pad,scale);
                    var correction=Quaternion.FromToRotation(pad-w,to-w);
                    palm.rotation=Quaternion.RotateTowards(Quaternion.identity,correction,7)*palm.rotation;
                }
                for(int d=0;d<5;d++)for(int j=0;j<3;j++){
                    var joint=finger[d,j];
                    joint.localRotation=fingerRest[d,j];
                    // The authored hand and grip rig have different finger proportions.
                    // Aim from the actual joint, with a bounded correction toward the grip,
                    // rather than copying the target segment direction blindly.
                    Vector3 direction=goal[d,j+1].position-goal[d,j].position;
                    float length=direction.magnitude;
                    Vector3 correction=Vector3.ClampMagnitude(goal[d,j].position-joint.position,length*.55f);
                    Aim(joint,joint.TransformDirection(localAxis[d,j]),direction+correction*.8f);
                }
                if(contact==null)return;
                // Two bounded CCD passes along each actual FBX digit. Preserve the
                // animated thumb opposition and curl instead of translating joints.
                for(int d=0;d<5;d++){
                    var tip=finger[d,2];
                    var authored=goal[d,3].position;
                    var to=contact.Goal(side<0,d,authored,scale);
                    float padLength=Vector3.Distance(goal[d,2].position,authored);
                    // Use the real imported digit's pad geometry when a real item
                    // surface is sampled. A missing/released contact keeps the old
                    // target contract instead of forcing an unsupported grasp.
                    bool measuredContact=false;Vector3 measuredTarget=default;
                    if(padCenterRatio!=null){
                        float phalanx=Vector3.Distance(finger[d,1].position,tip.position);
                        if(phalanx>.0001f&&contact.TryGoal(side<0,d,authored,scale,phalanx*padRadiusRatio[d],out var measured,out measuredTarget)){
                            to=measured;padLength=phalanx*padCenterRatio[d];measuredContact=true;
                        }
                    }
                    for(int pass=0;pass<2;pass++)for(int j=2;j>=0;j--){
                        var joint=finger[d,j];
                        var end=tip.position+tip.TransformDirection(localAxis[d,2])*padLength;
                        if((to-end).sqrMagnitude<.000001f*scale*scale)break;
                        if((to-joint.position).sqrMagnitude<1e-10f)continue;
                        var turn=Quaternion.FromToRotation(end-joint.position,to-joint.position);
                        joint.rotation=Quaternion.RotateTowards(Quaternion.identity,turn,j==0?4:9)*joint.rotation;
                    }
                    if(measuredContact){
                        MeasuredPadContacts++;
                        var end=tip.position+tip.TransformDirection(localAxis[d,2])*padLength;
                        PadContactError=Mathf.Max(PadContactError,Vector3.Distance(end,measuredTarget));
                    }
                }
            }
        }

        internal bool ActiveHands=>right!=null&&left!=null&&right.Valid&&left.Valid;
        internal float RightGripError=>right==null?float.PositiveInfinity:right.WristError;
        internal float LeftGripError=>left==null?float.PositiveInfinity:left.WristError;
        internal float ArmStretchError=>!ActiveHands?float.PositiveInfinity:Mathf.Max(right.StretchError,left.StretchError);
        internal int RightPadContacts=>right==null?0:right.MeasuredPadContacts;
        internal int LeftPadContacts=>left==null?0:left.MeasuredPadContacts;
        internal float RightPadContactError=>right==null?float.PositiveInfinity:right.PadContactError;
        internal float LeftPadContactError=>left==null?float.PositiveInfinity:left.PadContactError;
        Animator anim;Hand right,left;
        GripSurface grip;
        float freeGuard;
        float presentationWeight;
        int presentationFrame=-1;
        internal bool NaturalEmptyPose=>presentationWeight<=.001f;
        internal void SetGrip(GripSurface surface,float guardWeight,bool emptyOnFoot,bool restingEmpty){
            grip=surface;freeGuard=guardWeight;
            // Equip/hold is a locked target immediately. Only empty hands blend
            // out to their authored pose, so an item can never lag behind its grip.
            if(!emptyOnFoot){presentationWeight=1;presentationFrame=Time.frameCount;return;}
            if(presentationFrame==Time.frameCount)return;
            presentationFrame=Time.frameCount;
            float target=restingEmpty?0:1;
            presentationWeight=Mathf.MoveTowards(presentationWeight,target,
                (restingEmpty?8f:18f)*Mathf.Min(.05f,Time.deltaTime));
        }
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
        static readonly int LocoState=Animator.StringToHash("Base Layer.Locomotion");
        static readonly int CrouchState=Animator.StringToHash("Base Layer.Crouch");
        static readonly int TakeoffState=Animator.StringToHash("Base Layer.JumpTakeOff");
        static readonly int AirborneState=Animator.StringToHash("Base Layer.Airborne");
        static readonly int LandingState=Animator.StringToHash("Base Layer.Landing");
        static readonly int LocoShort=Animator.StringToHash("Locomotion");
        static readonly int MoveX=Animator.StringToHash("MoveX"),MoveZ=Animator.StringToHash("MoveZ");
        bool directional;
        internal Vector2 LocalVelocity {get;private set;}
        bool animationGrounded=true,airLoop;
        float airTime,flightTime,landingTime,restTime;
        int locomotionFrame=-100;
        internal void Bind(Animator a,CharacterController cc,Transform v,Transform camera,Transform[] leftTargets,Transform[] rightTargets,
            Transform[][] leftDigits,Transform[][] rightDigits,Renderer[] oldL,Renderer[] oldR){
            anim=a;controller=cc;view=v;
            var parameters=anim.parameters;
            directional=System.Array.Exists(parameters,p=>p.nameHash==MoveX&&p.type==AnimatorControllerParameterType.Float)&&
                System.Array.Exists(parameters,p=>p.nameHash==MoveZ&&p.type==AnimatorControllerParameterType.Float);
            firstPerson=GetComponent<ExpeditionFirstPersonParts>();
            localParts=GetComponentsInChildren<Renderer>(true);previousForceOff=new bool[localParts.Length];
            if(firstPerson)firstPerson.SyncPose();
            left=new Hand(a,firstPerson,true,leftTargets[0],leftTargets[1],leftDigits[0],leftDigits[1],leftDigits[2],leftDigits[3],oldL,camera);
            right=new Hand(a,firstPerson,false,rightTargets[0],rightTargets[1],rightDigits[0],rightDigits[1],rightDigits[2],rightDigits[3],oldR,camera);
            // All or nothing: never layer an imported hand over a visible fallback hand.
            bool valid=left.Valid&&right.Valid;
            if(firstPerson)firstPerson.SetArmsAvailable(valid);
            if(valid){left.Legacy(false);right.Legacy(false);}
            else{
                left.Legacy(true);right.Legacy(true);
                foreach(var sk in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if(sk.name=="Arms_Mesh")sk.gameObject.layer=28;
                Debug.LogWarning("Sector17: incomplete survivor finger map. Preserved original animated grip.");
            }
        }
        internal void ResetLocomotion(){
            LocalVelocity=Vector2.zero;
            if(firstPerson)firstPerson.SetLocomotion(Vector2.zero,true,false,directional);
            airTime=flightTime=landingTime=restTime=0;
            animationGrounded=true;airLoop=false;locomotionFrame=-100;
            if(!anim||!anim.isActiveAndEnabled)return;
            if(directional){anim.SetFloat(MoveX,0);anim.SetFloat(MoveZ,0);}
            anim.ResetTrigger("Jump");anim.SetBool("Grounded",true);anim.SetFloat("Speed",0);
            anim.SetBool("Crouched",controller&&controller.height<1.6f);
            anim.CrossFadeInFixedTime(controller&&controller.height<1.6f?CrouchState:LocoState,.05f,0);
        }
        void OnEnable(){
            ResetLocomotion();
            if(ActiveHands){left.Legacy(false);right.Legacy(false);if(firstPerson)firstPerson.SetArmsAvailable(true);}
        }
        void OnDisable(){
            SetInventoryHidden(false);
            if(firstPerson)firstPerson.SetArmsAvailable(false);
            left?.Legacy(true);right?.Legacy(true);
        }
        // Called from the actual capsule movement after Move; the real takeoff trigger
        // is not inferred later from an unstable isGrounded sample or position delta.
        internal void StepLocomotion(Vector2 velocity,bool grounded,bool jumped,bool crouch,float dt){
            if(!anim||!controller||!view||!view.gameObject.activeInHierarchy||dt<=0)return;
            // The 2D controller contract uses local signed metres/second, sampled
            // after collision resolution. Speed continues to drive the shipped 1D tree.
            float speed=velocity.magnitude;
            LocalVelocity=Vector2.Lerp(LocalVelocity,Vector2.ClampMagnitude(velocity,8),1-Mathf.Exp(-16*dt));
            if(directional){anim.SetFloat(MoveX,LocalVelocity.x);anim.SetFloat(MoveZ,LocalVelocity.y);}
            if(firstPerson)firstPerson.SetLocomotion(LocalVelocity,grounded&&!jumped,crouch,directional);
            locomotionFrame=Time.frameCount;
            int transition=0;float fade=.055f;
            if(jumped){
                animationGrounded=false;airTime=.15f;flightTime=landingTime=restTime=0;airLoop=false;
                // Source take-off clip is over a second long; the actual capsule is in
                // flight for about 0.6 sec. Do NOT wait for its 86% exit time.
                anim.ResetTrigger("Jump");transition=TakeoffState;fade=.04f;
            }else if(!grounded){
                landingTime=0;
                if((airTime+=dt)>.12f){
                    if(animationGrounded){animationGrounded=false;airLoop=true;transition=AirborneState;flightTime=0;}
                    else if(!airLoop&&(flightTime+=dt)>=.13f){airLoop=true;transition=AirborneState;}
                }
            }else{
                if(!animationGrounded){transition=LandingState;landingTime=.24f;}
                else if(landingTime>0){
                    landingTime-=dt;
                    if(landingTime<=0){landingTime=0;transition=crouch?CrouchState:LocoState;fade=.09f;}
                }
                animationGrounded=true;airLoop=false;airTime=flightTime=0;
            }
            anim.SetFloat("Speed",Mathf.Clamp(speed,0,8),.085f,dt);
            anim.SetBool("Grounded",animationGrounded);
            anim.SetBool("Crouched",crouch);
            if(transition!=0){
                anim.CrossFadeInFixedTime(transition,fade,0);
                restTime=0;
            }else if(grounded&&animationGrounded&&!crouch&&speed<.20f&&landingTime<=0){
                if((restTime+=dt)>.35f){
                    var state=anim.GetCurrentAnimatorStateInfo(0);
                    bool next=anim.IsInTransition(0)&&anim.GetNextAnimatorStateInfo(0).shortNameHash==LocoShort;
                    if(!next&&state.shortNameHash!=LocoShort){
                        anim.ResetTrigger("Jump");anim.CrossFadeInFixedTime(LocoState,.14f,0);
                    }
                    restTime=0;
                }
            }else restTime=0;
        }
        void Update(){
            // Normal movement drives the state each frame. A manual coroutine may
            // provide its physical sample after Update, so never overwrite the prior
            // frame's sample before the Animator can evaluate it.
            if(Time.frameCount-locomotionFrame>1&&anim&&controller&&view&&view.gameObject.activeInHierarchy)
                StepLocomotion(Vector2.zero,controller.isGrounded||!controller.enabled,false,controller.height<1.6f,Time.deltaTime);
        }
        internal void RefreshPose(){
            // Copy source first, to remove old local shoulder translations each frame.
            // Seated first-person also mirrors the original driver's own animated hand IK.
            if(firstPerson)firstPerson.SyncPose();
            if(view&&view.gameObject.activeInHierarchy&&ActiveHands){
                // Local skeleton already follows the actual idle/walk/run clip.
                // Do not pin empty, non-interacting hands to a permanent camera guard.
                if(NaturalEmptyPose){right.ResetPadEvidence();left.ResetPadEvidence();return;}
                bool blend=presentationWeight<.999f;
                if(blend){right.CaptureRelaxed();left.CaptureRelaxed();}
                var carrier=view.parent;
                right.PrepareShoulder(freeGuard);left.PrepareShoulder(freeGuard);
                if(carrier){
                    float scale=Mathf.Min(right.FitVisualScale(carrier.position),left.FitVisualScale(carrier.position));
                    // Empty hands have no rigid prop linking them. Let each elbow
                    // limit its own reach instead of retracting both fists together.
                    // Wall sweep and final knuckle checks remain authoritative.
                    scale=Mathf.Lerp(scale,1f,freeGuard);
                    if(scale<1)carrier.localScale=Vector3.one*Mathf.Max(.001f,carrier.localScale.x*scale);
                }
                right.Pose(grip);left.Pose(grip);
                // Check the posed FBX knuckles and wrists too, after both IK chains.
                // Any additional contraction keeps every prop and grip inside the
                // volume already swept by the shared optical carrier.
                if(carrier){
                    for(int i=0;i<2;i++){
                        float k=Mathf.Min(right.SurfaceLimit(),left.SurfaceLimit());
                        if(k>=1)break;
                        float reduced=Mathf.Max(.001f,carrier.localScale.x*k);
                        if(reduced>=carrier.localScale.x)break;
                        carrier.localScale=Vector3.one*reduced;
                        firstPerson.SyncPose();
                        right.PrepareShoulder(freeGuard);left.PrepareShoulder(freeGuard);
                        right.Pose(grip);left.Pose(grip);
                    }
                }
                if(blend){right.BlendRelaxed(presentationWeight);left.BlendRelaxed(presentationWeight);}
            }
        }
        void LateUpdate(){RefreshPose();}
    }

    internal sealed partial class SectorGame
    {
        ExpeditionArmRetarget expeditionRetarget;
        internal void UpdateExpeditionLocomotion(float speed,bool grounded,bool jumped,bool crouch,float dt){
            UpdateExpeditionLocomotion(Vector2.up*speed,grounded,jumped,crouch,dt);
        }
        internal void UpdateExpeditionLocomotion(Vector2 velocity,bool grounded,bool jumped,bool crouch,float dt){
            if(expeditionRetarget)expeditionRetarget.StepLocomotion(velocity,grounded,jumped,crouch,dt);
        }
        void BindExpeditionSurvivor(){
            if(!dWorld || !viewArms || !freePalm || !leadPalm)return;
            var attached=dWorld.GetComponent<ExpeditionArmRetarget>();
            if(attached){expeditionRetarget=attached;attached.SetInventoryHidden(panel==Panel.Inventory);return;}
            var a=dWorld.GetComponentInChildren<Animator>(true);if(!a||!a.isHuman)return;
            // Register both local renderers before inventory snapshots their visibility.
            var localParts=dWorld.GetComponent<ExpeditionFirstPersonParts>();
            if(!localParts){localParts=dWorld.AddComponent<ExpeditionFirstPersonParts>();localParts.Bind(this,eye);}
            Renderer[] RenderersOf(SleeveRig s,HandSculpt hand)=>new[]{s.upper.GetComponent<Renderer>(),s.fold.GetComponent<Renderer>(),s.cloth.GetComponent<Renderer>(),s.skin.GetComponent<Renderer>(),(Renderer)hand.surface};
            var retarget=dWorld.AddComponent<ExpeditionArmRetarget>();
            expeditionRetarget=retarget;
            retarget.Bind(a,controller,viewArms,eye.transform,
                new[]{leadSleeve.lower,leadPalm},new[]{rearSleeve.lower,freePalm},
                new[]{leadMcp,leadHand.middle,leadDip,leadTips},new[]{flexBase,handSkin.middle,flexTip,tipPoint},
                RenderersOf(leadSleeve,leadHand),RenderersOf(rearSleeve,handSkin));
            retarget.SetInventoryHidden(panel==Panel.Inventory);
        }
    }
}
