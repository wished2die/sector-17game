using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string MasonryProof="Wilderness masonry modules: ";
        static float MasonryCapsule(WildernessRuinMarker m,float x,float y,float z)
        {
            var t=m.transform;
            Vector3 a=t.TransformPoint(new Vector3(x,y+.42f,z-1.6f));
            Vector3 b=t.TransformPoint(new Vector3(x,y+1.48f,z-1.6f));
            var hits=Physics.CapsuleCastAll(a,b,.32f,t.forward,3.8f,1<<8,QueryTriggerInteraction.Ignore);
            float d=-1;var collider=m.GetComponent<MeshCollider>();
            foreach(var h in hits)if(h.collider==collider&&(d<0||h.distance<d))d=h.distance;
            return d;
        }
        static bool MasonryFinish(Material material,string stock)
        {
            return material&&material==Resources.Load<Material>("Sector17/RustArchitecture/"+stock)&&
                material.shader.name=="HDRP/Lit"&&material.GetTexture("_BaseColorMap")&&
                material.GetTexture("_NormalMap")&&material.GetTexture("_MaskMap");
        }
        IEnumerator VerifyOneWildernessMasonry(WildernessKind kind,int seed,int layout)
        {
            bool exists=world.TryNearestWildernessRuin(world.Base,kind,out var site,48);
            string label=MasonryProof+kind+" "+seed+" V"+layout+" ";
            Check(exists,label+"real seeded ruin selected");
            if(!exists)yield break;
            var at=new Vector3(site.Center.x,world.Height(site.Center.x,site.Center.y),site.Center.y);
            TransportAt(at+Vector3.up*.25f);yield return null;Physics.SyncTransforms();
            var matches=generated.GetComponentsInChildren<WildernessRuinMarker>().Where(m=>
                m.Site.Kind==kind&&(m.Site.Center-site.Center).sqrMagnitude<.0004f).ToArray();
            Check(matches.Length==1,label+"unique streamed production ruin");
            if(matches.Length!=1)yield break;
            var live=matches[0];var actual=live.Visual;var render=live.GetComponent<MeshRenderer>();
            var modules=live.MasonryProof;
            bool valid=actual&&actual.subMeshCount==3&&modules!=null;
            int wallCount=valid?modules.Count(m=>!m.Brick):0,brickCount=valid?modules.Count(m=>m.Brick):0;
            Check(valid&&wallCount>=20&&brickCount>=20&&render.sharedMaterials.Length==3&&
                render.sharedMaterials[0]==art.Soil&&MasonryFinish(render.sharedMaterials[1],kind==WildernessKind.Farmstead?"DampConcreteMoss":"CrackedConcrete")&&
                MasonryFinish(render.sharedMaterials[2],"OldBrick")&&actual.GetIndexCount(1)==wallCount*WildernessMasonryModules.VerticesPerPanel&&
                actual.GetIndexCount(2)==brickCount*WildernessMasonryModules.VerticesPerPanel,
                label+wallCount+" actual authored wall panels + "+brickCount+" exposed bricks, existing licensed PBR");
            if(!valid||wallCount<20||brickCount<20)yield break;
            var table=new GameObject("QA only | original seeded rural masonry");
            float baseY=modules.Where(m=>m.Solid).Min(m=>m.Center.y-m.Size.y*.5f);
            float front=modules.Where(m=>m.Solid).Min(m=>m.Center.z);
            try
            {
                var before=world.WildernessMasonryAuditReference(live,table.transform);Physics.SyncTransforms();
                Check(before&&before.MasonryProof!=null&&before.MasonryProof.Count==modules.Count&&before.Visual.subMeshCount==1,
                    label+"same original production generator available for A/B");
                if(!before||before.MasonryProof==null||before.MasonryProof.Count!=modules.Count)yield break;
                var la=live.GetComponentsInChildren<BuildingInteriorAudio>();var ba=before.GetComponentsInChildren<BuildingInteriorAudio>();
                var ls=live.GetComponentsInChildren<SurfaceMaterialTag>();var bs=before.GetComponentsInChildren<SurfaceMaterialTag>();
                bool sameAudio=la.Length==1&&ba.Length==1&&ls.Length==1&&bs.Length==1&&la[0].Wooden==ba[0].Wooden&&
                    la[0].Metallic==ba[0].Metallic&&ls[0].Material==bs[0].Material;
                if(sameAudio)foreach(var p in new[]{new Vector3(0,baseY+1.2f,0),new Vector3(1,baseY+1.2f,1),new Vector3(0,baseY+1.2f,front-3)})
                    sameAudio&=Mathf.Abs(la[0].Coverage(live.transform.TransformPoint(p))-ba[0].Coverage(before.transform.TransformPoint(p)))<.0002f;
                Check(live.GetComponentsInChildren<Transform>().Length==before.GetComponentsInChildren<Transform>().Length&&
                    live.GetComponentsInChildren<Collider>().Length==1&&before.GetComponentsInChildren<Collider>().Length==1&&
                    live.GetComponentsInChildren<MeshRenderer>().Length==1&&before.GetComponentsInChildren<MeshRenderer>().Length==1&&
                    live.GetComponentsInChildren<Interaction>().Length==before.GetComponentsInChildren<Interaction>().Length&&sameAudio,
                    label+"original GameObject/renderer/collider counts and room coverage/surface audio unchanged");
                Check(ShelterMeshHash(live.Collision)==ShelterMeshHash(before.Collision)&&
                    live.GetComponent<MeshCollider>().sharedMesh==live.Collision&&before.GetComponent<MeshCollider>().sharedMesh==before.Collision,
                    label+"exact original collision mesh SHA256, all physical shapes unchanged");
                var a=actual.vertices;var b=before.Visual.vertices;var ac=actual.colors32;var bc=before.Visual.colors32;
                int baseCount=(int)actual.GetIndexCount(0),walls=(int)actual.GetIndexCount(1),pIndex=0;
                var removed=new bool[b.Length];bool sameUnchanged=true;
                foreach(var m in before.MasonryProof)
                {
                    if(m.BaseStart<0||m.BaseStart+36>b.Length){sameUnchanged=false;continue;}
                    for(int i=m.BaseStart;i<m.BaseStart+36;i++){sameUnchanged&=!removed[i];removed[i]=true;}
                }
                for(int j=0;j<b.Length;j++)
                {
                    if(removed[j])continue;
                    if(pIndex>=baseCount){sameUnchanged=false;break;}
                    sameUnchanged&=RoofClose(a[pIndex],b[j])&&ac[pIndex].Equals(bc[j]);pIndex++;
                }
                Check(sameUnchanged&&pIndex==baseCount&&actual.vertexCount==baseCount+modules.Count*WildernessMasonryModules.VerticesPerPanel,
                    label+"all non-wall/crown/course vertices and colors unchanged; exact old visual boxes replaced");
                bool envelope=true,descriptors=true,relief=false;int rays=0;float maxRecess=0;
                for(int i=0;i<modules.Count;i++)
                {
                    var s=modules[i];var o=before.MasonryProof[i];
                    descriptors&=RoofClose(s.Center,o.Center)&&RoofClose(s.Size,o.Size)&&Quaternion.Angle(s.Rotation,o.Rotation)<.02f&&
                        s.Brick==o.Brick&&s.Solid==o.Solid;
                    int first=baseCount+(s.Brick?walls:0)+s.ModuleStart;
                    int count=WildernessMasonryModules.VerticesPerPanel;
                    if(first<baseCount||first+count>a.Length){envelope=false;continue;}
                    var inv=Quaternion.Inverse(s.Rotation);
                    for(int j=first;j<first+count;j++)
                    {
                        Vector3 local=inv*(a[j]-s.Center);
                        envelope&=Mathf.Abs(local.x)<=s.Size.x*.5f+.0002f&&Mathf.Abs(local.y)<=s.Size.y*.5f+.0002f&&Mathf.Abs(local.z)<=s.Size.z*.5f+.0002f;
                    }
                    // Face samples + individual near-jamb and near-crown relief. All geometry
                    // remains a subset of its original visible box, so cannot close any gap.
                    foreach(var sample in new[]{new Vector2(-.45f,-.45f),new Vector2(-.45f,.45f),new Vector2(.45f,-.45f),
                        new Vector2(.45f,.45f),Vector2.zero,new Vector2(-.49f,0),new Vector2(.49f,0),
                        new Vector2(0,-.49f),new Vector2(0,.49f)})
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Vector3 origin=s.Center+s.Rotation*new Vector3(sample.x*s.Size.x,sample.y*s.Size.y,sign*(s.Size.z*.5f+.2f));
                        Vector3 direction=s.Rotation*(sign*Vector3.back);
                        bool hit=RoofRay(a,first,count,origin,direction,out float d);
                        bool baseline=RoofRay(b,o.BaseStart,36,origin,direction,out float oldD);
                        // Corner relief is inward, never a protruding visible blockage.
                        envelope&=hit&&baseline&&d-oldD>=-.001f&&d-oldD<=.021f;
                        if(hit&&baseline){maxRecess=Mathf.Max(maxRecess,d-oldD);relief|=d-oldD>.0005f;}rays++;
                    }
                }
                Check(descriptors&&envelope&&relief,label+rays+" actual two-sided panel ray samples, max inward relief "+maxRecess.ToString("F4")+" m");
                bool openings=true;int apertureRays=0;
                foreach(float x in new[]{-1.16f,-.96f,-.63f,-.28f,0,.28f,.63f,.96f,1.16f})
                    foreach(float y in new[]{.25f,.53f,.95f,1.37f,1.71f,2.1f})
                    {
                        var origin=new Vector3(x,baseY+y,front-.65f);
                        bool visible=RoofRay(a,0,a.Length,origin,Vector3.forward,out float d)&&d<=1.2f;
                        bool baseline=RoofRay(b,0,b.Length,origin,Vector3.forward,out float oldD)&&oldD<=1.2f;
                        openings&=visible==baseline&&(!visible||Mathf.Abs(d-oldD)<.022f);
                        if(Mathf.Abs(x)<.3f&&y<1.71f)openings&=!visible&&!baseline;
                        apertureRays++;
                    }
                Check(openings,label+apertureRays+" front doorway rays preserve real original open access and existing torn jambs");
                // The old window leaves a real upper aperture between jambs; the other
                // damaged elevation has a distinct broken side gap. Do not silently fill
                // either when replacing the structural wall slabs with photographed faces.
                float rear=modules.Where(m=>m.Solid).Max(m=>m.Center.z);
                float right=modules.Where(m=>m.Solid).Max(m=>m.Center.x);
                bool otherOpenings=true;int otherRays=0;
                foreach(float x in new[]{-.87f,-.5f,0f,.5f,.87f})
                    foreach(float y in new[]{.62f,.72f,1.15f,1.5f,1.9f,2.25f,2.45f})
                    {
                        var origin=new Vector3(x,baseY+y,rear+.65f);
                        bool visible=RoofRay(a,0,a.Length,origin,Vector3.back,out float d)&&d<=1.2f;
                        bool baseline=RoofRay(b,0,b.Length,origin,Vector3.back,out float oldD)&&oldD<=1.2f;
                        otherOpenings&=visible==baseline&&(!visible||Mathf.Abs(d-oldD)<.022f);
                        if(Mathf.Abs(x)<.6f&&y>=1.15f&&y<=2.25f)otherOpenings&=!visible&&!baseline;
                        otherRays++;
                    }
                foreach(float z in new[]{-.82f,-.31f,0f,.19f,.64f})
                    foreach(float y in new[]{.25f,.53f,.95f,1.37f,1.71f})
                    {
                        var origin=new Vector3(right+.65f,baseY+y,z);
                        bool visible=RoofRay(a,0,a.Length,origin,Vector3.left,out float d)&&d<=1.2f;
                        bool baseline=RoofRay(b,0,b.Length,origin,Vector3.left,out float oldD)&&oldD<=1.2f;
                        otherOpenings&=visible==baseline&&(!visible||Mathf.Abs(d-oldD)<.022f);
                        if(Mathf.Abs(z)<.1f&&y>=.95f)otherOpenings&=!visible&&!baseline;
                        otherRays++;
                    }
                Check(otherOpenings,label+otherRays+" rear window and broken side aperture rays preserve original openings");
                bool capsule=true;
                foreach(float x in new[]{-1.05f,-.34f,0f,.34f,1.05f})
                    capsule&=Mathf.Abs(MasonryCapsule(live,x,baseY,front)-MasonryCapsule(before,x,baseY,front))<.003f;
                Check(capsule,label+"actual .32m player capsule approach agrees with original");
            }
            finally{table.SetActive(false);Destroy(table);}
            if(seed==781433&&Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-wilderness-masonry-capture")>=0&&
                verifying&&SaveDisk.TestMode&&SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                yield return CaptureMasonryRuin(live,kind);
            string visualBefore=ShelterMeshHash(live.Visual),colliderBefore=ShelterMeshHash(live.Collision);
            Vector2Int cell=world.Coordinate(at);
            if(!ShelterFarDryPoint(at,out var far))
            {Check(false,label+"dry distant actual pawn destination outside stream cache");yield break;}
            TransportAt(far);yield return null;Physics.SyncTransforms();
            bool off=ViewSectorPolicy.Ring(cell,world.Coordinate(PlayerPosition))>ViewSectorPolicy.CacheRings&&!world.StreamHasChunk(cell)&&
                !generated.GetComponentsInChildren<WildernessRuinMarker>().Any(m=>(m.Site.Center-site.Center).sqrMagnitude<.0004f);
            var approach=at+Quaternion.Euler(0,site.Yaw,0)*Vector3.forward*(front-2.3f);
            approach.y=world.Height(approach.x,approach.z)+.24f;TransportAt(approach);yield return null;Physics.SyncTransforms();
            var again=generated.GetComponentsInChildren<WildernessRuinMarker>().Where(m=>(m.Site.Center-site.Center).sqrMagnitude<.0004f).ToArray();
            bool same=again.Length==1&&again[0].Site.Style==site.Style&&again[0].Visual.subMeshCount==3&&
                ShelterMeshHash(again[0].Visual)==visualBefore&&ShelterMeshHash(again[0].Collision)==colliderBefore;
            Debug.Log(label+"reload exact mesh SHA256="+same+" visual="+visualBefore+" collision="+colliderBefore);
            Check(off&&world.Coordinate(PlayerPosition)==cell&&world.StreamHasChunk(cell)&&same,
                label+"actual pawn stream-out/reload yields one identical seeded ruin and both exact mesh hashes");
        }
        IEnumerator CaptureMasonryRuin(WildernessRuinMarker mark,WildernessKind kind)
        {
            const int w=1280,h=720;
            string folder=Path.Combine(Path.GetTempPath(),"Sector17-WildernessMasonry-"+SystemInfo.graphicsDeviceType);
            Directory.CreateDirectory(folder);
            var lens=new GameObject("QA rural masonry | offscreen photo camera");
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            float oldClock=clock;int oldWeather=weatherOverride;bool oldCapture=captureWeaponPose;
            try
            {
                captureWeaponPose=true;clock=ShiftLength*(13f/24f);weatherOverride=1;UpdateAmbience();
                var cam=lens.AddComponent<Camera>();cam.CopyFrom(eye);cam.enabled=false;
                cam.cullingMask &= ~(1<<HoldLayer);cam.allowHDR=true;cam.allowDynamicResolution=false;
                cam.orthographic=false;cam.usePhysicalProperties=false;cam.aspect=(float)w/h;
                cam.fieldOfView=51;cam.nearClipPlane=.07f;cam.farClipPlane=130f;cam.useOcclusionCulling=false;
                cam.targetTexture=rt;cam.ResetProjectionMatrix();
                var hd=SectorCapture.Data(cam);SectorCapture.Data(eye).CopyTo(hd);
                hd.volumeAnchorOverride=cam.transform;hd.allowDynamicResolution=false;hd.dithering=false;
                hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;hd.customRenderingSettings=true;
                foreach(var field in new[]{FrameSettingsField.CustomPass,FrameSettingsField.MotionBlur,FrameSettingsField.DepthOfField})
                {
                    hd.renderingPathCustomFrameSettings.SetEnabled(field,false);
                    hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
                }
                var from=mark.transform.TransformPoint(new Vector3(-6.3f,3.7f,-8.6f));
                from.y=Mathf.Max(from.y,world.Height(from.x,from.z)+2.4f);
                var to=mark.transform.TransformPoint(new Vector3(0,1.35f,0));
                cam.transform.SetPositionAndRotation(from,Quaternion.LookRotation(to-from,Vector3.up));
                for(int frame=0;frame<8;frame++){SectorCapture.Render(cam,rt);yield return null;}
                SectorCapture.Render(cam,rt);
                try{RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,w,h),0,0,false);image.Apply(false);}
                finally{RenderTexture.active=previous;}
                var colors=new HashSet<Color32>();var pixels=image.GetPixels32();
                for(int i=0;i<pixels.Length;i+=101)colors.Add(pixels[i]);
                string path=Path.Combine(folder,kind+"-masonry-pbr.png");byte[] png=image.EncodeToPNG();
                File.WriteAllBytes(path,png);
                Check(png.Length>10240&&colors.Count>100,MasonryProof+"actual HDRP "+kind+" frame, "+colors.Count+" sampled colours");
                Debug.Log("WILDERNESS MASONRY EVIDENCE: "+path+" ("+png.Length+" bytes), actual clear 13:00 day, ordinary gameplay exposure");
            }
            finally
            {
                var cam=lens.GetComponent<Camera>();if(cam)cam.targetTexture=null;
                lens.SetActive(false);Destroy(lens);Destroy(image);
                RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
                clock=oldClock;weatherOverride=oldWeather;captureWeaponPose=oldCapture;UpdateAmbience();
            }
        }
        IEnumerator VerifyWildernessMasonryModules()
        {
            if(!SaveDisk.TestMode){Check(false,MasonryProof+"requires disposable saves");yield break;}
            bool old=verifySketchWorld;
            int tv=verifyTerrainVersion,lv=verifyWorldLayoutVersion,sv=verifyShopVersion,bv=verifyBridgeStyleVersion,uv=verifyUrbanStyleVersion;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=4;
                foreach(int seed in new[]{781433,781434})
                {
                    int layout=seed==781433?1:5;verifyWorldLayoutVersion=layout;
                    Begin(seed,AntiMemory,newWorld:true,respawn:true);yield return null;
                    yield return VerifyOneWildernessMasonry(WildernessKind.Cottage,seed,layout);
                    yield return VerifyOneWildernessMasonry(WildernessKind.Farmstead,seed,layout);
                }
            }
            finally
            {
                verifySketchWorld=old;verifyTerrainVersion=tv;verifyWorldLayoutVersion=lv;
                verifyShopVersion=sv;verifyBridgeStyleVersion=bv;verifyUrbanStyleVersion=uv;
            }
        }
    }
}
