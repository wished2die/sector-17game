using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Original mesh, bind skeleton and authored poses. +Z is the face, floor is local y=0.
    // One shared mesh/material, one skinning draw per creature; no imported figure or animator.
    internal sealed partial class Shy096Rig : MonoBehaviour
    {
        internal enum Motion { Seated, Distress, Pursuit, Idle }
        internal const float StandingHeight=2.38f;
        internal const float UpperArm=.576f, Forearm=.582f;
        internal Transform LeftMiddleFingertip {get; private set;}
        internal Transform Face {get; private set;}
        internal Transform Eyes {get; private set;}
        internal Transform Jaw=>joints[jaw];
        internal Transform LeftHand=>joints[hand[0]];
        internal Transform RightHand=>joints[hand[1]];
        readonly List<Transform> joints=new List<Transform>(32);
        readonly int[] hip=new int[2], knee=new int[2], ankle=new int[2];
        readonly int[] shoulder=new int[2], elbow=new int[2], hand=new int[2];
        int pelvis,chest,neck,head,jaw;
        static Mesh sculpture;
        static Material complexion;
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        internal static Shy096Rig Create(Transform parent)
        {
            var r=new GameObject("SCP-096 | sculpted figure").AddComponent<Shy096Rig>();
            r.transform.SetParent(parent,false); r.Assemble();r.Pose(Motion.Idle,0);return r;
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
                if(i==0)LeftMiddleFingertip=Pivot(joints[hand[i]],"Middle fingertip",FingerEnd(s,1));
            }
            if(!sculpture){var craft=new Sculpt(this);Shape(craft);sculpture=craft.Finish();}
            if(!complexion){
                var sh=Resources.Load<Shader>("Sector17/Shy096Dermis")??Resources.Load<Shader>("Sector17/HandSkin")??Shader.Find("Standard");
                complexion=new Material(sh){name="096 / chalk skin, umber hollows, enamel"};complexion.color=Color.white;
            }
            var rend=gameObject.AddComponent<SkinnedMeshRenderer>();rend.sharedMesh=sculpture;rend.sharedMaterial=complexion;
            rend.bones=joints.ToArray();rend.rootBone=joints[pelvis];rend.quality=SkinQuality.Bone2;
            rend.localBounds=new Bounds(V(0,1.12f,0),V(3.9f,3.8f,3.7f));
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

        internal void Pose(Motion mode,float phase,float intensity=1f)
        {
            float t=phase, w=Mathf.Clamp01(intensity);
            bool sitting=mode==Motion.Seated, upset=mode==Motion.Distress, running=mode==Motion.Pursuit;
            float breath=Mathf.Sin(t*(upset?6.2f:2.1f));
            float gait=t*(Mathf.PI*2f*2.35f), swing=Mathf.Sin(gait), fold=upset?(.75f+.25f*w):0;
            float y=sitting?.28f:running?1.014f+.055f*Mathf.Abs(swing):upset?.93f+.10f*(1-fold):1.144f;
            joints[pelvis].localPosition=V(running?.029f*Mathf.Sin(gait):0,y+.004f*breath,sitting?-.07f:0);
            joints[pelvis].localRotation=Quaternion.Euler(sitting?8:running?7:0,running?5*swing:0,0);
            joints[chest].localRotation=Quaternion.Euler((sitting?29:upset?22:running?19:3)+breath*(upset?4:1.4f),
                running?-13*swing:upset?3*Mathf.Sin(6*t):2*Mathf.Sin(.6f*t),running?3*swing:0);
            joints[neck].localRotation=Quaternion.Euler(sitting?10:upset?8+breath*5:running?-15:-4,0,0);
            joints[head].localRotation=Quaternion.Euler((sitting?12:upset?10:running?-10:-1)+(upset?3*breath:0),
                running?4*swing:Mathf.Sin(t*(upset?4.7f:.57f))*(upset?8:4),sitting?6:upset?-6*breath:0);
            float gape=running?.90f+.08f*Mathf.Sin(t*9):upset?(.40f+.34f*(.5f+.5f*breath))*w:sitting?.055f:.035f;
            joints[jaw].localPosition=V(0,.105f-.094f*gape,-.014f+.008f*gape);
            joints[jaw].localRotation=Quaternion.Euler(49*gape,0,1.1f*gape*Mathf.Sin(t*4));
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;float step=s*swing,lift=Mathf.Max(0,s*Mathf.Cos(gait));
                Vector3 sole=sitting?V(s*.17f,.07f,.42f+(i==0?.045f:0)):
                    running?V(s*.146f,.083f+.26f*lift,.35f*step):
                    V(s*(upset?.193f:.15f),.068f,(i==0?.055f:-.045f));
                Chain(hip[i],knee[i],.565f,.518f,sole,V(s*.12f,.1f,1));
                joints[ankle[i]].rotation=transform.rotation*Quaternion.Euler(running?12*step-15*lift:sitting?-4:0,s*7,0);
                Vector3 wrist, elbowPole;
                if(sitting||upset){
                    // Fingertips reach over the eye sockets, not merely in front of the chest.
                    Vector3 local=V(s*(upset?.084f:.068f),-.125f+(upset?.012f*breath:0),.064f);
                    wrist=transform.InverseTransformPoint(Face.TransformPoint(local)); elbowPole=V(s*.48f,-.62f,.72f);
                }else if(running){
                    Vector3 at=Pos(shoulder[i]);wrist=at+V(s*(.19f+.035f*lift),-.83f+.13f*step,-.03f-.51f*step);
                    elbowPole=V(s*.60f,-.25f,-1);
                }else{
                    wrist=Pos(shoulder[i])+V(s*.094f,-1.13f+.01f*breath,.103f+.028f*s);
                    elbowPole=V(s*.4f,-.1f,-1);
                }
                Chain(shoulder[i],elbow[i],UpperArm,Forearm,wrist,elbowPole);
                if(sitting||upset)joints[hand[i]].rotation=joints[head].rotation*Quaternion.Euler(-14,s*17,s*171);
                else joints[hand[i]].rotation=transform.rotation*Quaternion.Euler(running?19*step+13:3,s*(running?19:9),s*(running?-9:-5));
            }
        }
    }
}
