using UnityEngine;

namespace Sector17
{
    /// <summary>Seated Humanoid hand goals tied to the visible steering rim, not the physics wheels.</summary>
    [RequireComponent(typeof(Animator)), DisallowMultipleComponent]
    public sealed class RustDriverHandIK : MonoBehaviour
    {
        Animator rig;
        Transform wheel, car;
        Transform lh,rh,lMid,rMid,head,lShoulder,rShoulder,lElbow,rElbow;
        Vector3 seatLocal, localAxis, localZero, carZero;
        float radius, last, turn;
        public bool IsBound => rig && wheel && car;
        public int AppliedFrames {get; private set;}
        public float Weight {get; private set;}
        public Vector3 LeftGrip {get; private set;}
        public Vector3 RightGrip {get; private set;}
        public Vector3 LeftWrist {get; private set;}
        public Vector3 RightWrist {get; private set;}
        public Vector3 SeatEye => car ? car.TransformPoint(seatLocal) : default;

        /// <summary>Measure the authored rim in world meters once. Works with GPU-only, non-readable mesh imports.</summary>
        static float RimRadius(Transform wheel,Vector3 right)
        {
            float widest=0;
            foreach(var part in wheel.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!part.sharedMesh)continue;
                var t=part.transform;var b=part.sharedMesh.bounds;var e=b.extents;
                float r=Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.right*e.x),right))
                      + Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.up*e.y),right))
                      + Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.forward*e.z),right));
                if(r<.11f||r>.45f)continue;
                // Reject off-axis handles/controls: only material that straddles the steering hub is a rim.
                if(Mathf.Abs(Vector3.Dot(t.TransformPoint(b.center)-wheel.position,right))>r*.38f)continue;
                widest=Mathf.Max(widest,r);
            }
            return widest*.92f; // Grip center, not the outer skin of the tire-shaped rim.
        }
        public static RustDriverHandIK Bind(Animator animator, Transform wheel, Transform vehicleRoot, Vector3 eyeWorld)
        {
            if(!animator||!animator.avatar||!animator.avatar.isValid||!animator.isHuman||!wheel||!vehicleRoot)return null;
            var ik=animator.GetComponent<RustDriverHandIK>();
            if(!ik)ik=animator.gameObject.AddComponent<RustDriverHandIK>();
            ik.Disconnect();
            var motor=vehicleRoot.GetComponent<RustCarController>();
            Vector3 axis=wheel.TransformDirection(motor ? (motor is RustVehiclePhysics ? new Vector3(0,.352f,-.936f) : new Vector3(0,.39f,-.921f)) : Vector3.forward).normalized;
            if(Vector3.Dot(axis,vehicleRoot.forward)<0)axis=-axis;
            var right=Vector3.ProjectOnPlane(vehicleRoot.right,axis).normalized;
            float measured=RimRadius(wheel,right);
            if(measured<=0||right.sqrMagnitude<.9f)return null;
            ik.rig=animator;ik.wheel=wheel;ik.car=vehicleRoot;ik.radius=measured;
            ik.localAxis=wheel.InverseTransformDirection(axis);ik.localZero=wheel.InverseTransformDirection(right);
            ik.carZero=vehicleRoot.InverseTransformDirection(right);ik.seatLocal=vehicleRoot.InverseTransformPoint(eyeWorld);
            ik.lh=animator.GetBoneTransform(HumanBodyBones.LeftHand);ik.rh=animator.GetBoneTransform(HumanBodyBones.RightHand);
            ik.lMid=animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);ik.rMid=animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            ik.head=animator.GetBoneTransform(HumanBodyBones.Head);
            ik.lShoulder=animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);ik.rShoulder=animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            ik.lElbow=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);ik.rElbow=animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if(!ik.lh||!ik.rh){ik.Disconnect();return null;}
            ik.enabled=true;
            return ik;
        }
        public void Disconnect()
        {
            wheel=null;car=null;rig=null;last=turn=Weight=0;AppliedFrames=0;
            enabled=false;
        }

        // Separate from the feet solver: all goals are evaluated by the same Animator in its enabled base-layer IK pass.
        void OnAnimatorIK(int layer)
        {
            if(layer!=0||!IsBound)return;
            Weight=Mathf.MoveTowards(Weight,1,Time.deltaTime*6f);
            var axis=wheel.TransformDirection(localAxis).normalized;
            var rest=Vector3.ProjectOnPlane(car.TransformDirection(carZero),axis).normalized;
            var actual=wheel.TransformDirection(localZero);
            float a=Vector3.SignedAngle(rest,actual,axis);
            turn+=Mathf.DeltaAngle(last,a);last=a;
            // Keep each palm on its side during >90-degree turns; allow the rim to slide through the hands.
            var across=Quaternion.AngleAxis(Mathf.Clamp(turn,-66,66),axis)*rest;
            var top=Vector3.Cross(axis,across).normalized;
            if(Vector3.Dot(Vector3.Cross(axis,rest),car.up)<0)top=-top;
            LeftGrip=wheel.position+(-across*.966f+top*.259f)*radius;
            RightGrip=wheel.position+(across*.966f+top*.259f)*radius;
            // Align the head to the physical seat eye rather than allowing retargeted hips to float through the bench.
            if(head)
            {
                var wanted=SeatEye-car.up*.085f-car.forward*.085f;
                var correction=Vector3.ClampMagnitude(wanted-head.position,.27f);
                float reach=Mathf.Max(ForwardReach(LeftGrip,lShoulder,lElbow,lh,correction),ForwardReach(RightGrip,rShoulder,rElbow,rh,correction));
                rig.bodyPosition+=(correction+car.forward*Mathf.Clamp(reach,0,.19f))*Weight;
            }
            LeftWrist=Apply(AvatarIKGoal.LeftHand,lh,lMid,LeftGrip,-1);
            RightWrist=Apply(AvatarIKGoal.RightHand,rh,rMid,RightGrip,1);
            AppliedFrames++;
        }
        // A deep truck column may be farther away than the rig can reach from the nominal eye.
        // Slide the seated pose only by the reach deficit, without stretching bones or changing the collider.
        float ForwardReach(Vector3 grip,Transform shoulder,Transform elbow,Transform wrist,Vector3 correction)
        {
            if(!shoulder||!elbow||!wrist)return 0;
            float length=(Vector3.Distance(shoulder.position,elbow.position)+Vector3.Distance(elbow.position,wrist.position))*.96f;
            Vector3 delta=grip-car.forward*.052f-(shoulder.position+correction);
            float forward=Vector3.Dot(delta,car.forward);
            float lateral2=Mathf.Max(0,delta.sqrMagnitude-forward*forward);
            return forward-Mathf.Sqrt(Mathf.Max(0,length*length-lateral2));
        }
        Vector3 Apply(AvatarIKGoal goal,Transform hand,Transform knuckle,Vector3 grip,float side)
        {
            var palm=(car.forward*.9f+car.up*.35f-car.right*side*.17f).normalized;
            float offset=knuckle ? Mathf.Clamp(Vector3.Distance(knuckle.position,hand.position)*.65f,.025f,.075f):.048f;
            Vector3 wrist=grip-palm*offset;
            rig.SetIKPositionWeight(goal,Weight);rig.SetIKPosition(goal,wrist);
            // Rotate the rig's own wrist-to-knuckle vector: palm axes differ between source avatars.
            if(knuckle && (knuckle.position-hand.position).sqrMagnitude>.000001f)
            {
                Quaternion rotation=Quaternion.FromToRotation(knuckle.position-hand.position,palm)*hand.rotation;
                rig.SetIKRotationWeight(goal,Weight);rig.SetIKRotation(goal,rotation);
            }
            return wrist;
        }
    }
}
