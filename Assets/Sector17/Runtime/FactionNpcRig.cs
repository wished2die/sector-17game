using UnityEngine;

namespace Sector17
{
    // One shared mesh per uniform; a real skeleton per pawn and one renderer for every moving part.
    // The simulation owns root motion, contacts and visibility; changing pose never allocates.
    internal sealed partial class FactionNpcRig : MonoBehaviour
    {
        internal Transform Root => transform;
        internal Transform Head => importedVisual?importedVisual.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head):joints[2];
        internal FactionNpcRole VisualRole {get; private set;}
        internal bool HasImportedVisual=>importedVisual;
        FactionNpcPresentation importedVisual;
        internal void AttachImportedVisual(FactionNpcRole role)
        {
            VisualRole=role;importedVisual=FactionNpcPresentation.Create(transform,role);
            if(!importedVisual)return;
            var old=GetComponent<SkinnedMeshRenderer>();if(old)old.enabled=false;
            var left=IndustrialArt.Group(joints[4],"Imported hand pose L",new Vector3(0,-.279f,.033f));
            var right=IndustrialArt.Group(joints[6],"Imported hand pose R",new Vector3(0,-.279f,.033f));
            importedVisual.BindPoseGoals(left,right);
            ConfigureImportedHeldDisplay();
        }
        Transform[] joints;
        internal static readonly int[] Parent = { -1,0,1,1,3,1,5,0,7,0,9 };
        internal static readonly Vector3[] Bind = {
            new Vector3(0,.92f,0), new Vector3(0,1.08f,0), new Vector3(0,1.535f,.012f),
            new Vector3(-.25f,1.435f,0),new Vector3(-.27f,1.151f,.012f),
            new Vector3(.25f,1.435f,0),new Vector3(.27f,1.151f,.012f),
            new Vector3(-.118f,.912f,0),new Vector3(-.123f,.485f,.014f),
            new Vector3(.118f,.912f,0),new Vector3(.123f,.485f,.014f)
        };
        static readonly string[] Names={"Pelvis","Thorax","Head","Arm.L","Elbow.L","Arm.R","Elbow.R","Hip.L","Knee.L","Hip.R","Knee.R"};
        internal void Init(Mesh mesh,Material dye,int variant)
        {
            joints=new Transform[Parent.Length];
            for(int i=0;i<joints.Length;i++){
                int p=Parent[i]; joints[i]=IndustrialArt.Group(p<0?transform:joints[p],Names[i],Bind[i]-(p<0?Vector3.zero:Bind[p]));
            }
            float size=1+(((uint)variant%5u)-2f)*.012f;
            transform.localScale=new Vector3(size,size,size);
            var r=gameObject.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh=mesh;
            r.sharedMaterial=dye; r.bones=joints; r.rootBone=joints[0]; r.quality=SkinQuality.Bone1;
            r.localBounds=new Bounds(Vector3.zero,new Vector3(1.6f,2.4f,1.6f));
            SetPose(0,false);
        }
        internal void SetPose(float phaseRadians,bool moving)
        {
            float s=Mathf.Sin(phaseRadians),c=Mathf.Cos(phaseRadians),m=moving?1f:0f;
            joints[0].localPosition=Bind[0]+Vector3.up*(moving?.022f*Mathf.Cos(2*phaseRadians):.004f*s);
            joints[0].localRotation=Quaternion.Euler(0,3.8f*s*m,2*c*m);
            joints[1].localRotation=Quaternion.Euler(moving?3.5f:0,-7f*s*m,-2f*c*m);
            joints[2].localRotation=Quaternion.Euler(-2f+1.5f*c,(moving?3:6)*s,0);
            for(int k=0;k<2;k++){
                float sign=k==0?-1:1, wave=sign*s;int a=3+k*2,l=7+k*2;
                joints[a].localRotation=Quaternion.Euler(-5-23*wave*m,0,sign*8);
                joints[a+1].localRotation=Quaternion.Euler(-15-9*Mathf.Max(0,-wave)*m,0,0);
                joints[l].localRotation=Quaternion.Euler(29*wave*m,0,sign*1.5f);
                joints[l+1].localRotation=Quaternion.Euler(3+34*Mathf.Max(0,-wave)*m,0,0);
            }
            PoseHeld(phaseRadians,moving);if(importedVisual)importedVisual.Pose(moving);
        }
        void OnDestroy(){FactionVisuals.Release();}
    }
}
