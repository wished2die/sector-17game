using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class Shy096Rig
    {
        internal const string BriarKey = "Sector17/Briar/Briar096";
        static Briar096Data briarAsset;
        static Material[] briarSurfaces;
        Transform[] visual, drive;
        Vector3[] sourceRest, driveRestLocal;
        int[] sourceParent;
        int vRoot,vHead,vNeck,vJaw;
        readonly int[,] limb = new int[4,3];
        internal Transform MotionBone(string label) => joints.Find(t=>t.name==label);
        internal Vector3 RenderedEyes => visual[vHead].TransformPoint(briarAsset.eyePoint - sourceRest[vHead]);
        internal string SkinSource => briarAsset.sourceSha256;

        void InstallBriar()
        {
            if(!briarAsset) briarAsset=Resources.Load<Briar096Data>(BriarKey);
            if(!briarAsset || briarAsset.lods==null || briarAsset.lods.Length==0)
                throw new InvalidOperationException("SCP-096 authored skin absent: "+BriarKey);
            if(briarSurfaces==null){
                var shader=Resources.Load<Shader>("Sector17/BriarPigment");
                if(!shader)throw new InvalidOperationException("Briar HDRP vertex-pigment shader absent");
                briarSurfaces=new Material[briarAsset.materialNames.Length];
                for(int i=0;i<briarSurfaces.Length;i++){
                    var mat=new Material(shader){name="Briar / "+briarAsset.materialNames[i]};
                    mat.SetFloat("_Mode",briarAsset.roughness[i]);briarSurfaces[i]=mat;
                }
            }
            var names=briarAsset.boneNames;int n=names.Length;
            sourceRest=briarAsset.restJointPositions;sourceParent=briarAsset.parentIndices;
            visual=new Transform[n];drive=new Transform[n];driveRestLocal=new Vector3[n];
            var bindRoot=Pivot(transform,"CH_Briar_v2 | visual skeleton",Vector3.zero);
            var map=new Dictionary<string,int>(n,StringComparer.Ordinal);
            for(int i=0;i<n;i++){
                string name=names[i];int p=sourceParent[i];map.Add(name,i);
                drive[i]=MotionBone(name);
                if(!drive[i] || p>=i || p < -1)throw new InvalidOperationException("Invalid Briar visual joint: "+name);
                driveRestLocal[i]=drive[i].localPosition;
                visual[i]=Pivot(p<0?bindRoot:visual[p],name,sourceRest[i]-(p<0?Vector3.zero:sourceRest[p]));
            }
            vRoot=map["Sacrum"];vHead=map["Cranium"];vNeck=map["Cervical column"];vJaw=map["Mandible"];
            for(int s=0;s<2;s++){
                string side=s==0?" L":" R";
                limb[s,0]=map["Hip"+side];limb[s,1]=map["Knee"+side];limb[s,2]=map["Ankle"+side];
                limb[2+s,0]=map["Shoulder"+side];limb[2+s,1]=map["Elbow"+side];limb[2+s,2]=map["Wrist"+side];
            }
            var group=gameObject.AddComponent<LODGroup>();
            var levels=new LOD[briarAsset.lods.Length];
            for(int i=0;i<levels.Length;i++){
                var host=i==0?gameObject:Pivot(transform,"CH_Briar_v2 LOD"+i,Vector3.zero).gameObject;
                var skin=host.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=briarAsset.lods[i];skin.sharedMaterials=briarSurfaces;
                skin.bones=visual;skin.rootBone=visual[vRoot];skin.quality=SkinQuality.Bone4;
                skin.localBounds=new Bounds(V(0,1.10f,.12f),V(3.2f,3.8f,3.7f));skin.skinnedMotionVectors=true;
                float relative=i==levels.Length-1?0:i==0?.78f:i==1?.21f:.055f;
                levels[i]=new LOD(relative,new Renderer[]{skin});
            }
            group.SetLODs(levels);group.localReferencePoint=V(0,1.15f,0);group.size=2.38f;
            group.fadeMode=LODFadeMode.None;
        }

        // Game-state IK continues to own all trigger/capsule/headroom coordinates.
        // Transfer the pose, not the old figure's bone lengths: the new source has
        // a different shoulder/hip span, hand shape and crown-to-neck distance.
        void PoseBriar(float cover)
        {
            if(visual==null)return;
            for(int i=0;i<visual.Length;i++){
                int p=sourceParent[i];var target=visual[i];var driver=drive[i];
                var bind=sourceRest[i]-(p<0?Vector3.zero:sourceRest[p]);
                target.localPosition=bind+(driver.localPosition-driveRestLocal[i]);
                target.localRotation=driver.localRotation;
                target.localScale=driver.localScale;
                // CH_Briar's jaw is a scarred, partially closed sculpt, not the
                // old telescoping mandible. Keep the audible cry and gameplay pose,
                // while avoiding tearing the cheek around a mouth cavity it lacks.
                if(i==vJaw){
                    target.localPosition=bind;
                    target.localRotation=Quaternion.RotateTowards(Quaternion.identity,driver.localRotation,1.1f);
                }
            }
            // Keep the new corneas at the same animated eye line used by the game.
            // Share the small positional correction with the cervical column instead
            // of allowing a sliding face, an offset LOS ray or a detached jaw.
            visual[vNeck].position+=Eyes.position-RenderedEyes;
            for(int k=0;k<4;k++){
                int a=limb[k,0],b=limb[k,1],e=limb[k,2];
                var relative=Quaternion.Inverse(transform.rotation);
                Vector3 start=transform.InverseTransformPoint(visual[a].position);
                Vector3 boneStart=transform.InverseTransformPoint(drive[a].position);
                Vector3 mid=transform.InverseTransformPoint(drive[b].position);
                Vector3 end=transform.InverseTransformPoint(drive[e].position);
                Vector3 goal=end;
                if(k<2) goal.y+=sourceRest[e].y-.067f;
                else{
                    // At rest preserve the sculpt's own arm span instead of artificially
                    // pulling its wrist to the narrow old figure. During shielding the
                    // hand converges to the same face target used by the authored pose.
                    float original=(sourceRest[b]-sourceRest[a]).magnitude+(sourceRest[e]-sourceRest[b]).magnitude;
                    goal=Vector3.Lerp(start+(end-boneStart)*(original/(UpperArm+Forearm)),end,cover);
                }
                var ab=sourceRest[b]-sourceRest[a];var be=sourceRest[e]-sourceRest[b];
                float l1=ab.magnitude,l2=be.magnitude;
                Vector3 delta=goal-start;float len=delta.magnitude;
                if(len<.00001f || l1<.00001f || l2<.00001f)continue;
                Vector3 axis=delta/len;
                float d=Mathf.Clamp(len,Mathf.Abs(l1-l2)+.0001f,l1+l2-.0001f);
                Vector3 pole=Vector3.ProjectOnPlane(mid-boneStart,axis);
                if(pole.sqrMagnitude<.000001f) pole=Vector3.ProjectOnPlane(k<2?Vector3.forward:Vector3.back,axis);
                float along=(d*d+l1*l1-l2*l2)/(2*d);
                Vector3 bend=start+axis*along+pole.normalized*Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
                Quaternion Correct(Vector3 src,Vector3 target,int idx){
                    Quaternion q=relative*drive[idx].rotation;
                    return transform.rotation*Quaternion.FromToRotation(q*src,target)*q;
                }
                visual[a].rotation=Correct(ab,bend-start,a);
                visual[b].rotation=Correct(be,start+axis*d-bend,b);
                visual[e].rotation=drive[e].rotation;
            }
        }
    }
}
