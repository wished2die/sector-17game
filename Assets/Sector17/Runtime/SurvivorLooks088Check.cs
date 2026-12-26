using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string LookProof="Looks088 actual: ";
        IEnumerator VerifyLooks088Safely()
        {
            var routine=VerifyLooks088();
            try{
                while(true){
                    bool next;object instruction=null;
                    try{next=routine.MoveNext();if(next)instruction=routine.Current;}
                    catch(Exception failure){Check(false,LookProof+"fixture threw "+failure);next=false;}
                    if(!next)yield break;yield return instruction;
                }
            }finally{(routine as IDisposable)?.Dispose();}
        }

        static float ActualFaceChange(SkinnedMeshRenderer head,int face)
        {
            if(face==0)return 0;
            var neutral=new Mesh();var posed=new Mesh();
            int key=head.sharedMesh.GetBlendShapeIndex(SurvivorLooks088.FaceKeys[face]);
            try{
                head.SetBlendShapeWeight(key,0);head.BakeMesh(neutral,true);
                head.SetBlendShapeWeight(key,100);head.BakeMesh(posed,true);
                var a=neutral.vertices;var b=posed.vertices;
                if(a.Length==0||a.Length!=b.Length)return -1;
                float high=0;for(int i=0;i<a.Length;i++)
                    high=Mathf.Max(high,head.transform.TransformVector(b[i]-a[i]).magnitude);
                return high;
            }finally{head.SetBlendShapeWeight(key,100);Destroy(neutral);Destroy(posed);}
        }

        IEnumerator VerifyLooks088()
        {
            if(!SaveDisk.TestMode||started||lan!=null){Check(false,LookProof+"requires disposable standalone test");yield break;}
            var bank=SurvivorLooks088.Ready;
            Check(bank&&bank.Valid(),LookProof+"verified runtime appearance bank with five shared material pairs");
            if(!bank||!bank.Valid())yield break;
            var original=Resources.Load<GameObject>(ExpeditionSurvivorVisual.ResourceKey);
            var originalAnimator=original?original.GetComponentInChildren<Animator>(true):null;
            var originalHead=original?SurvivorLooks088.Part(original,SurvivorLooks088.HeadName):null;
            var originalBody=original?SurvivorLooks088.Part(original,SurvivorLooks088.BodyName):null;
            var originalArms=original?SurvivorLooks088.Part(original,SurvivorLooks088.ArmsName):null;
            Check(originalAnimator&&originalAnimator.isHuman&&originalHead&&originalBody&&originalArms&&
                originalHead.sharedMesh==bank.OriginalHead&&bank.VariantHead!=originalHead.sharedMesh,
                LookProof+"original prefab and all three skin references are preserved");
            if(!originalAnimator||!originalHead||!originalBody||!originalArms)yield break;
            var heads=new HashSet<Texture>();var bodies=new HashSet<Texture>();
            for(int i=0;i<5;i++){
                var h=bank.HeadMaterial(i);var b=bank.BodyMaterial(i);
                heads.Add(h.GetTexture("_BaseColorMap"));bodies.Add(b.GetTexture("_BaseColorMap"));
            }
            Check(heads.Count==5&&bodies.Count==5&&Array.IndexOf(originalHead.sharedMaterials,bank.HeadMaterial(0))>=0&&
                Array.IndexOf(originalBody.sharedMaterials,bank.BodyMaterial(0))>=0,
                LookProof+"five separate paired atlas choices and exact released default tone zero");
            var holder=new GameObject("QA isolated survivor variants");holder.transform.position=new Vector3(0,-100,0);
            string oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Looks088-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(SaveDisk.SlotTestDirectory);
            try{
                for(int f=0;f<4;f++)for(int s=0;s<5;s++){
                    int hair=(f+s)%4;
                    var go=ExpeditionSurvivorVisual.Build(art,holder.transform,f,s,hair);
                    var anim=go.GetComponentInChildren<Animator>(true);
                    var head=SurvivorLooks088.Part(go,SurvivorLooks088.HeadName);
                    var body=SurvivorLooks088.Part(go,SurvivorLooks088.BodyName);
                    var arms=SurvivorLooks088.Part(go,SurvivorLooks088.ArmsName);
                    bool unchanged=anim&&anim.avatar==originalAnimator.avatar&&anim.runtimeAnimatorController==originalAnimator.runtimeAnimatorController&&
                        head&&head.bones.Length==originalHead.bones.Length&&head.rootBone&&originalHead.rootBone&&
                        head.rootBone.name==originalHead.rootBone.name&&body&&arms&&
                        body.sharedMesh==originalBody.sharedMesh&&arms.sharedMesh==originalArms.sharedMesh;
                    Check(bank.Matches(go,f,s,hair)&&unchanged,
                        LookProof+$"production visual face={f} skin={s} saved hair={hair}, actual head shape/material pairs and original rig");
                    if(f>0&&s==0&&head){
                        float move=ActualFaceChange(head,f);
                        Check(move>.005f&&move<.025f,LookProof+$"actual evaluated skinned face delta {f}: {move:F5}m");
                    }
                    go.SetActive(false);Destroy(go);
                    // Bound actual temporary instances; no accumulation of 20 skinned objects in one frame.
                    yield return null;
                }
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null){
                    var signatures=new HashSet<int>();
                    for(int s=0;s<5;s++){
                        var photo=InventoryStudio.Photograph(art,s%4,s,s%4);
                        if(!photo){Check(false,LookProof+"real intake portrait "+s);continue;}
                        // Production portraits are deliberately non-readable GPU textures.
                        // Read back a separate real rendered copy without changing the source.
                        var rt=RenderTexture.GetTemporary(photo.width,photo.height,0,RenderTextureFormat.ARGB32);
                        var copy=new Texture2D(photo.width,photo.height,TextureFormat.RGBA32,false);
                        var previous=RenderTexture.active;
                        try{
                            Graphics.Blit(photo,rt);RenderTexture.active=rt;
                            copy.ReadPixels(new Rect(0,0,photo.width,photo.height),0,0);copy.Apply(false);
                        }finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);Destroy(photo);}
                        var pixels=copy.GetPixels32();int shaded=0,lo=255,hi=0,hash=17;
                        for(int i=0;i<pixels.Length;i+=5){
                            var c=pixels[i];if(c.a<180)continue;shaded++;
                            int value=(c.r*3+c.g*6+c.b)/10;lo=Math.Min(lo,value);hi=Math.Max(hi,value);
                            unchecked{hash=hash*31+c.GetHashCode();}
                        }
                        signatures.Add(hash);
                        Check(shaded>500&&hi-lo>25,LookProof+"actual shaded production portrait variant "+s);
                        var file=Path.Combine(SaveDisk.SlotTestDirectory,$"looks088-F{s%4}-S{s}.png");
                        File.WriteAllBytes(file,copy.EncodeToPNG());Debug.Log(LookProof+"actual portrait "+file);
                        Destroy(copy);yield return null;
                    }
                    Check(signatures.Count==5,LookProof+"five actual rendered portrait signatures differ");
                }else Check(false,LookProof+"rendered portrait gate needs real graphics device");
            }finally{
                holder.SetActive(false);Destroy(holder);SaveDisk.SlotTestDirectory=oldDir;
            }
        }
    }
}
