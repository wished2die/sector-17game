using UnityEngine;

namespace Sector17
{
    /// <summary>Grounded idle-only correction of the real Humanoid retarget. Never changes the capsule or root motion.</summary>
    [DisallowMultipleComponent,RequireComponent(typeof(Animator))]
    public sealed class RustPlayerFootIK : MonoBehaviour
    {
        static readonly int Loco=Animator.StringToHash("Locomotion");
        readonly RaycastHit[] hits=new RaycastHit[16];
        RustPlayerController owner;
        Animator rig;
        Transform lHip,lKnee,lFoot,rHip,rKnee,rFoot;
        public int Callbacks {get;private set;}
        public int PlantedFrames {get;private set;}
        public float Weight {get;private set;}
        public float PelvisDrop {get;private set;}
        public bool BothGrounded {get;private set;}
        public Vector3 LeftTarget {get;private set;}
        public Vector3 RightTarget {get;private set;}
        public Vector3 LeftGround {get;private set;}
        public Vector3 RightGround {get;private set;}

        public void Initialize(RustPlayerController player,Animator actualRig)
        {
            owner=player;rig=actualRig;
            if(!rig||rig.gameObject!=gameObject||!rig.isHuman)throw new System.InvalidOperationException("Foot IK requires the actual Humanoid Animator object");
            lHip=rig.GetBoneTransform(HumanBodyBones.LeftUpperLeg);lKnee=rig.GetBoneTransform(HumanBodyBones.LeftLowerLeg);lFoot=rig.GetBoneTransform(HumanBodyBones.LeftFoot);
            rHip=rig.GetBoneTransform(HumanBodyBones.RightUpperLeg);rKnee=rig.GetBoneTransform(HumanBodyBones.RightLowerLeg);rFoot=rig.GetBoneTransform(HumanBodyBones.RightFoot);
            if(!lHip||!lKnee||!lFoot||!rHip||!rKnee||!rFoot)throw new System.InvalidOperationException("Real Humanoid leg chain is incomplete");
        }
        struct Plant
        {
            public Vector3 ankle,ground,hint;
            public Quaternion rotation;
            public float drop;
        }
        bool FindPlant(Transform hip,Transform knee,Transform foot,float side,float bottom,out Plant plant)
        {
            plant=default;
            var root=owner.transform;var relative=root.InverseTransformPoint(hip.position);
            // Neutral stance measured from the actual mapped hip, rather than copying the erroneous airborne ankle from the clip.
            float x=side*Mathf.Clamp(Mathf.Abs(relative.x)+.035f,.145f,.22f);
            float z=Mathf.Clamp(relative.z+.055f,-.04f,.16f);
            var origin=root.TransformPoint(new Vector3(x,.9f,z));
            int n=Physics.RaycastNonAlloc(origin,Vector3.down,hits,1.8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=hits.Length)return false;
            RaycastHit ground=default;float nearest=float.MaxValue;
            for(int i=0;i<n;i++)
            {
                var h=hits[i];
                if(!h.collider||h.collider.transform.IsChildOf(root)||h.normal.y<.707f||h.distance>=nearest||
                    h.point.y-root.position.y>.22f||h.point.y-root.position.y<-.32f)continue;
                ground=h;nearest=h.distance;
            }
            if(!ground.collider)return false;
            // Avatar's own foot-bottom calibration gives an ankle goal whose boot sole rests on the actual surface.
            // Source model bind validation measured both ankle-to-sole offsets at .151 m.
            // The Avatar value may be lower (retargeted source toe); retain the target boot calibration.
            float sole=Mathf.Clamp(bottom,.145f,.158f)+.004f;
            plant.ground=ground.point;plant.ankle=ground.point+ground.normal*sole;
            Vector3 toes=Quaternion.AngleAxis(side*6f,root.up)*root.forward;
            Vector3 flat=Vector3.ProjectOnPlane(toes,ground.normal).normalized;
            if(flat.sqrMagnitude<.01f)return false;
            plant.rotation=Quaternion.LookRotation(flat,ground.normal);
            plant.hint=root.TransformPoint(new Vector3(x+side*.025f,.48f,z+.33f));
            // Keep the solution within the real leg chain's reach; a small pelvis adjustment prevents hyperextension.
            float reach=(Vector3.Distance(hip.position,knee.position)+Vector3.Distance(knee.position,foot.position))*.985f;
            float horizontal=Vector3.ProjectOnPlane(hip.position-plant.ankle,Vector3.up).magnitude;
            float vertical=Mathf.Sqrt(Mathf.Max(0,reach*reach-horizontal*horizontal));
            plant.drop=Mathf.Clamp(hip.position.y-plant.ankle.y-vertical,0,.12f);
            return true;
        }
        void ClearGoals()
        {
            Weight=0;BothGrounded=false;PelvisDrop=0;
            rig.SetIKPositionWeight(AvatarIKGoal.LeftFoot,0);rig.SetIKPositionWeight(AvatarIKGoal.RightFoot,0);
            rig.SetIKRotationWeight(AvatarIKGoal.LeftFoot,0);rig.SetIKRotationWeight(AvatarIKGoal.RightFoot,0);
            rig.SetIKHintPositionWeight(AvatarIKHint.LeftKnee,0);rig.SetIKHintPositionWeight(AvatarIKHint.RightKnee,0);
        }
        void Apply(AvatarIKGoal goal,AvatarIKHint hint,Plant plant)
        {
            rig.SetIKPositionWeight(goal,Weight);rig.SetIKPosition(goal,plant.ankle);
            rig.SetIKRotationWeight(goal,Weight*.9f);rig.SetIKRotation(goal,plant.rotation);
            rig.SetIKHintPositionWeight(hint,Weight*.65f);rig.SetIKHintPosition(hint,plant.hint);
        }
        void OnAnimatorIK(int layerIndex)
        {
            if(!rig||!owner||layerIndex!=0)return;
            Callbacks++;
            if(!owner.CanPlantIdleFeet||rig.IsInTransition(0)||rig.GetCurrentAnimatorStateInfo(0).shortNameHash!=Loco||rig.GetFloat("Speed")>.20f)
            {ClearGoals();return;}
            if(!FindPlant(lHip,lKnee,lFoot,-1f,rig.leftFeetBottomHeight,out var left)||
                !FindPlant(rHip,rKnee,rFoot,1f,rig.rightFeetBottomHeight,out var right))
            {ClearGoals();return;}
            BothGrounded=true;PlantedFrames++;
            Weight=Mathf.MoveTowards(Weight,1f,Time.deltaTime*6f);
            LeftTarget=left.ankle;RightTarget=right.ankle;LeftGround=left.ground;RightGround=right.ground;
            PelvisDrop=Mathf.Max(left.drop,right.drop)*Weight;
            if(PelvisDrop>.001f)rig.bodyPosition-=Vector3.up*PelvisDrop;
            Apply(AvatarIKGoal.LeftFoot,AvatarIKHint.LeftKnee,left);
            Apply(AvatarIKGoal.RightFoot,AvatarIKHint.RightKnee,right);
        }
    }
}
