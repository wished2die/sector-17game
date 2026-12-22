using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Original mesh, bind skeleton and authored poses. +Z is the face, floor is local y=0.
    // One shared mesh/material, one skinning draw per creature; no imported figure or animator.
    internal sealed partial class Shy096Rig : MonoBehaviour
    {
        internal enum Motion { Seated, Distress, Pursuit, Idle, Pace, Startle, Wail, Launch, Lunge, Sink, Stand }
        // Bones and mesh stay in authored metres. The rig (never the parent room or actor) scales once.
        internal const float WorldScale=2f, StandingHeight=2.38f*WorldScale, BodyRadius=.31f*WorldScale;
        internal const float WorldStride=WalkStride*WorldScale, CatchReach=1.05f*WorldScale;
        internal float Headroom {get;set;}=StandingHeight;
        internal const float UpperArm=.576f, Forearm=.582f;
        internal Transform LeftMiddleFingertip {get; private set;}
        internal Transform Face {get; private set;}
        internal Transform Eyes {get; private set;}
        internal Transform Jaw=>joints[jaw];
        internal Transform LeftHand=>joints[hand[0]];
        internal Transform RightHand=>joints[hand[1]];
        readonly List<Transform> joints=new List<Transform>(40);
        readonly int[,] knuckle=new int[2,5], curlJoint=new int[2,5];
        readonly int[] eyelid=new int[2];
        readonly int[] hip=new int[2], knee=new int[2], ankle=new int[2];
        readonly int[] shoulder=new int[2], elbow=new int[2], hand=new int[2];
        int pelvis,chest,neck,head,jaw;
        static Mesh sculpture;
        static Material complexion;
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        internal static Shy096Rig Create(Transform parent)
        {
            var r=new GameObject("SCP-096 | sculpted figure").AddComponent<Shy096Rig>();
            r.transform.SetParent(parent,false);r.transform.localScale=Vector3.one*WorldScale; r.Assemble();r.Pose(Motion.Idle,0);return r;
        }
        Transform Pivot(Transform parent,string label,Vector3 position)
        {
            var t=new GameObject(label).transform;t.SetParent(parent,false);t.localPosition=position;return t;
        }
        int Bone(int parent,string name,float x,float y,float z)
        {
            joints.Add(Pivot(parent>=0?joints[parent]:transform,name,V(x,y,z)));return joints.Count-1;
        }
        void Assemble()
        {
            pelvis=Bone(-1,"Sacrum",0,1.15f,0);chest=Bone(pelvis,"Rib cage",0,.10f,0);
            neck=Bone(chest,"Cervical column",0,.675f,-.015f);
            head=Bone(neck,"Cranium",0,.145f,.015f);jaw=Bone(head,"Mandible",0,.105f,-.014f);
            Eyes=Pivot(joints[head],"Eye line",V(0,.177f,.112f));
            Face=Pivot(joints[head],"Face normal",V(0,.144f,.137f));
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;string t=i==0?" L":" R";
                hip[i]=Bone(pelvis,"Hip"+t,s*.113f,0,0);
                knee[i]=Bone(hip[i],"Knee"+t,0,-.565f,0);ankle[i]=Bone(knee[i],"Ankle"+t,0,-.518f,0);
                shoulder[i]=Bone(chest,"Shoulder"+t,s*.213f,.623f,-.006f);
                elbow[i]=Bone(shoulder[i],"Elbow"+t,0,-UpperArm,0);hand[i]=Bone(elbow[i],"Wrist"+t,0,-Forearm,0);
                eyelid[i]=Bone(head,"Lids"+t,s*.044f,.177f,.095f);
                for(int f=0;f<5;f++){
                    var a=FingerRoot(s,f);var b=FingerHinge(s,f)-a;
                    knuckle[i,f]=Bone(hand[i],"Digit "+f+t,a.x,a.y,a.z);
                    curlJoint[i,f]=Bone(knuckle[i,f],"Phalanx "+f+t,b.x,b.y,b.z);
                }
                if(i==0)LeftMiddleFingertip=Pivot(joints[curlJoint[i,1]],"Middle fingertip",FingerEnd(s,1)-FingerHinge(s,1));
            }
            if(!sculpture){var craft=new Sculpt(this);Shape(craft);sculpture=craft.Finish();}
            if(!complexion){
                var sh=Resources.Load<Shader>("Sector17/Shy096Dermis")??Resources.Load<Shader>("Sector17/HandSkin")??Shader.Find("Standard");
                complexion=new Material(sh){name="096 / chalk skin, umber hollows, enamel"};complexion.color=Color.white;
            }
            var rend=gameObject.AddComponent<SkinnedMeshRenderer>();rend.sharedMesh=sculpture;rend.sharedMaterial=complexion;
            rend.bones=joints.ToArray();rend.rootBone=joints[pelvis];rend.quality=SkinQuality.Bone2;
            rend.localBounds=new Bounds(V(0,.1f,.24f),V(4,4.2f,4.7f));
        }

        // All targets use rig space; parents may be animated or scaled by the game. No per-frame allocations.
        Vector3 Pos(int bone)=>transform.InverseTransformPoint(joints[bone].position);
        Vector3 Anchor(Transform anchor)=>transform.InverseTransformPoint(anchor.position);
        void Aim(int bone,Vector3 vector){
            if(vector.sqrMagnitude>.000001f)joints[bone].rotation=transform.rotation*Quaternion.FromToRotation(Vector3.down,vector.normalized);
        }
        void Chain(int a,int b,float l1,float l2,Vector3 goal,Vector3 pole){
            Vector3 start=Pos(a),delta=goal-start; float actual=delta.magnitude;
            Vector3 dir=actual>.0001f?delta/actual:Vector3.down;
            float d=Mathf.Clamp(actual,Mathf.Abs(l1-l2)+.0001f,l1+l2-.0001f);
            Vector3 side=Vector3.ProjectOnPlane(pole,dir);
            if(side.sqrMagnitude<.00001f)side=Vector3.ProjectOnPlane(Vector3.right,dir);
            float along=(d*d+l1*l1-l2*l2)/(2*d);
            Vector3 mid=start+dir*along+side.normalized*Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
            Aim(a,mid-start);Aim(b,start+dir*d-mid);
        }

    }
}
