using UnityEngine;

namespace Sector17
{
    /// <summary>Frames the actual skinned forearms in local first person. Authored locomotion still drives the
    /// shoulders, wrists and fingers; the two-bone goals guide the hands only. No cloned arms or extra camera.</summary>
    [RequireComponent(typeof(Animator)), DisallowMultipleComponent]
    public sealed class RustFirstPersonHandPose : MonoBehaviour
    {
        static readonly int Loco=Animator.StringToHash("Locomotion");
        static readonly int Crouch=Animator.StringToHash("Crouch");
        RustPlayerController owner;
        Animator rig;
        Transform left,right;
        float reachL,reachR,weight;

        void Awake()
        {
            owner=GetComponentInParent<RustPlayerController>();
            rig=GetComponent<Animator>();
            if(!owner || !rig || !rig.isHuman || !rig.avatar || !rig.avatar.isValid){enabled=false;return;}
            left=rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            right=rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            reachL=Reach(left,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand);
            reachR=Reach(right,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand);
        }

        float Reach(Transform upper,HumanBodyBones lower,HumanBodyBones hand)
        {
            var elbow=rig.GetBoneTransform(lower); var wrist=rig.GetBoneTransform(hand);
            return upper && elbow && wrist ? Vector3.Distance(upper.position,elbow.position)+Vector3.Distance(elbow.position,wrist.position) : 0f;
        }

        void OnAnimatorIK(int layerIndex)
        {
            // The driver IK owns the same goals when seated. Never write even zero weights over its solution.
            if(layerIndex!=0 || !owner || !owner.View || owner.ThirdPerson || (owner.Vehicle && owner.Vehicle.Driving))
            {weight=0f;return;}
            var state=rig.GetCurrentAnimatorStateInfo(0);
            bool walking=Supports(state.shortNameHash) && (!rig.IsInTransition(0) || Supports(rig.GetNextAnimatorStateInfo(0).shortNameHash));
            float target=walking ? Mathf.Lerp(.98f,.80f,Mathf.Clamp01(owner.GroundSpeed/RustPlayerController.SprintSpeed)):0f;
            weight=Mathf.MoveTowards(weight,target,Time.deltaTime*6f);
            if(weight<.001f)return;
            Solve(-1f,left,reachL,AvatarIKGoal.LeftHand,AvatarIKHint.LeftElbow);
            Solve( 1f,right,reachR,AvatarIKGoal.RightHand,AvatarIKHint.RightElbow);
        }

        static bool Supports(int state)=>state==Loco || state==Crouch;

        void Solve(float side,Transform upper,float reach,AvatarIKGoal goal,AvatarIKHint hint)
        {
            if(!upper || reach<=.1f)return;
            var eye=owner.View.transform; var torso=owner.transform;
            // Keep the central sight line free; the left wrist is slightly lower than the right.
            var wanted=eye.TransformPoint(new Vector3(side*.215f, side<0?-.205f:-.182f,.415f));
            var pos=upper.position+Vector3.ClampMagnitude(wanted-upper.position,reach*.94f);
            rig.SetIKPositionWeight(goal,weight);rig.SetIKPosition(goal,pos);
            var elbow=upper.position+torso.right*(side*.24f)-torso.up*.36f-torso.forward*.10f;
            rig.SetIKHintPositionWeight(hint,weight*.62f);rig.SetIKHintPosition(hint,elbow);
        }
    }
}
