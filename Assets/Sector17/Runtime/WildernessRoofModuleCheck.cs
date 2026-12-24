using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ShelterProof="Wilderness roof modules: ";
        static bool RoofClose(Vector3 a,Vector3 b)=>Vector3.SqrMagnitude(a-b)<.00000004f;
        static bool RoofRay(Vector3[] vertices,int first,int count,Vector3 origin,Vector3 dir,out float distance)
        {
            distance=float.PositiveInfinity;
            for(int i=first;i<first+count;i+=3)
            {
                var a=vertices[i];var ab=vertices[i+1]-a;var ac=vertices[i+2]-a;
                var p=Vector3.Cross(dir,ac);float determinant=Vector3.Dot(ab,p);
                if(Mathf.Abs(determinant)<1e-10f)continue;
                var t=origin-a;float u=Vector3.Dot(t,p)/determinant;
                if(u<-.00001f||u>1.00001f)continue;
                var q=Vector3.Cross(t,ab);float v=Vector3.Dot(dir,q)/determinant;
                if(v<-.00001f||u+v>1.00001f)continue;
                float hit=Vector3.Dot(ac,q)/determinant;if(hit>=0&&hit<distance)distance=hit;
            }
            return !float.IsPositiveInfinity(distance);
        }
        static float ShelterCapsule(WildernessRuinMarker mark,float x)
        {
            var t=mark.transform;float level=mark.Collision.bounds.min.y+.95f;
            Vector3 a=t.TransformPoint(new Vector3(x,level+.32f,-2.5f)),
                    b=t.TransformPoint(new Vector3(x,level+1.38f,-2.5f));
            var hits=Physics.CapsuleCastAll(a,b,.32f,t.forward,4.0f,1<<8,QueryTriggerInteraction.Ignore);
            float d=-1;var collider=mark.GetComponent<MeshCollider>();
            foreach(var h in hits)if(h.collider==collider&&(d<0||h.distance<d))d=h.distance;
            return d;
        }

        static string ShelterMeshHash(Mesh mesh)
        {
            // Exact deterministic render/collision content, not merely a mesh name or count.
            using(var bytes=new MemoryStream())
            using(var w=new BinaryWriter(bytes))
            using(var sha=SHA256.Create())
            {
                w.Write(mesh.vertexCount);w.Write(mesh.subMeshCount);
                foreach(var v in mesh.vertices){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
                var normals=mesh.normals;w.Write(normals.Length);
                foreach(var v in normals){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
                var colors=mesh.colors32;w.Write(colors.Length);
                foreach(var v in colors){w.Write(v.r);w.Write(v.g);w.Write(v.b);w.Write(v.a);}
                var uv=mesh.uv;w.Write(uv.Length);
                foreach(var v in uv){w.Write(v.x);w.Write(v.y);}
                for(int i=0;i<mesh.subMeshCount;i++)
                {
                    w.Write((int)mesh.GetTopology(i));var indices=mesh.GetIndices(i);w.Write(indices.Length);
                    foreach(var index in indices)w.Write(index);
                }
                w.Flush();return BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-","");
            }
        }
        bool ShelterFarDryPoint(Vector3 at,out Vector3 far)
        {
            var cell=world.Coordinate(at);
            // Move the real test pawn outside the whole near+rear cache radius. Stay in
            // allowed terrain on V5; do not assume one arbitrary diagonal remains in bounds.
            foreach(float distance in new[]{432f,576f,720f,864f})
                for(int i=0;i<8;i++)
                {
                    float a=i*Mathf.PI/4f;
                    var point=at+new Vector3(Mathf.Cos(a)*distance,0,Mathf.Sin(a)*distance);
                    if(WorldBounds.Enabled(world.WorldLayoutVersion))point=WorldBounds.Clamp(point,2f);
                    if(ViewSectorPolicy.Ring(cell,world.Coordinate(point))<=ViewSectorPolicy.CacheRings)continue;
                    var flat=new Vector2(point.x,point.z);
                    float ground=world.Height(point.x,point.z);
                    if(world.Sketch.Water(flat)>=-2f||ground<SketchRegion.WaterLevel+.25f||world.SketchOccupied(flat))continue;
                    point.y=ground+.24f;far=point;return true;
                }
            far=default;return false;
        }
        // Opt-in camera evidence uses actual production HDRP world and a RenderTexture.
        // Never calls ReadPixels on the system buffer when running batchmode.
        IEnumerator CaptureWildernessRoof(WildernessRuinMarker mark)
        {
            const int w=1280,h=720;
            string folder=Path.Combine(Path.GetTempPath(),"Sector17-WildernessRoof-"+SystemInfo.graphicsDeviceType);
            Directory.CreateDirectory(folder);
            var lens=new GameObject("QA shelter | offscreen photo camera");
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
                var from=mark.transform.TransformPoint(new Vector3(5.2f,4.2f,-6.8f));
                from.y=Mathf.Max(from.y,world.Height(from.x,from.z)+2.4f);
                var to=mark.transform.TransformPoint(new Vector3(0,1.35f,.2f));
                cam.transform.SetPositionAndRotation(from,Quaternion.LookRotation(to-from,Vector3.up));
                for(int frame=0;frame<8;frame++){SectorCapture.Render(cam,rt);yield return null;}
                SectorCapture.Render(cam,rt);
                try{RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,w,h),0,0,false);image.Apply(false);}
                finally{RenderTexture.active=previous;}
                var colors=new HashSet<Color32>();var pixels=image.GetPixels32();
                for(int i=0;i<pixels.Length;i+=101)colors.Add(pixels[i]);
                string path=Path.Combine(folder,"wilderness-shelter-pbr.png");byte[] png=image.EncodeToPNG();
                File.WriteAllBytes(path,png);
                Check(png.Length>10240&&colors.Count>100,ShelterProof+"actual HDRP roof frame, "+colors.Count+" sampled colours");
                Debug.Log("WILDERNESS ROOF EVIDENCE: "+path+" ("+png.Length+" bytes), actual clear 13:00 day, ordinary gameplay exposure");
            }
            finally
            {
                var cam=lens.GetComponent<Camera>();if(cam)cam.targetTexture=null;
                lens.SetActive(false);Destroy(lens);Destroy(image);
                RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
                clock=oldClock;weatherOverride=oldWeather;captureWeaponPose=oldCapture;UpdateAmbience();
            }
        }
        IEnumerator VerifyOneWildernessRoof(int seed,int layout)
        {
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=layout;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);yield return null;
            bool exists=world.TryNearestWildernessRuin(world.Base,WildernessKind.Shelter,out var site,48);
            Check(exists,ShelterProof+"real seeded shelter selected, seed "+seed);
            if(!exists)yield break;
            var at=new Vector3(site.Center.x,world.Height(site.Center.x,site.Center.y),site.Center.y);
            TransportAt(at+Vector3.up*.25f);yield return null;Physics.SyncTransforms();
            var matches=generated.GetComponentsInChildren<WildernessRuinMarker>().Where(m=>
                m.Site.Kind==WildernessKind.Shelter&&(m.Site.Center-site.Center).sqrMagnitude<.0004f).ToArray();
            Check(matches.Length==1,ShelterProof+"unique streamed production shelter, seed "+seed);
            if(matches.Length!=1)yield break;
            var live=matches[0];var actual=live.Visual;var render=live.GetComponent<MeshRenderer>();
            var submesh=actual?actual.subMeshCount:0;
            Check(submesh==2&&live.RoofProof!=null&&live.RoofProof.Count==9&&render.sharedMaterials.Length==2&&
                render.sharedMaterials[0]==art.Soil&&render.sharedMaterials[1]&&render.sharedMaterials[1].shader.name=="HDRP/Lit"&&
                render.sharedMaterials[1].GetTexture("_BaseColorMap")&&render.sharedMaterials[1].GetTexture("_NormalMap")&&
                render.sharedMaterials[1].GetTexture("_MaskMap")&&actual.GetIndexCount(1)==9*WildernessRoofModules.VerticesPerSlat,
                ShelterProof+"nine actual Blender slats, single extra PBR submesh, one existing renderer");
            if(submesh!=2||live.RoofProof==null||live.RoofProof.Count!=9)yield break;
            var table=new GameObject("QA only | original seeded shelter");
            try
            {
                var before=world.WildernessRoofAuditReference(live,table.transform);Physics.SyncTransforms();
                Check(before&&before.RoofProof!=null&&before.RoofProof.Count==9&&before.Visual.subMeshCount==1,
                    ShelterProof+"same original production generator available for A/B");
                if(!before||before.RoofProof==null||before.RoofProof.Count!=9)yield break;
                Check(live.GetComponentsInChildren<Transform>().Length==before.GetComponentsInChildren<Transform>().Length&&
                    live.GetComponentsInChildren<Collider>().Length==1&&before.GetComponentsInChildren<Collider>().Length==1&&
                    live.GetComponentsInChildren<MeshRenderer>().Length==1&&before.GetComponentsInChildren<MeshRenderer>().Length==1&&
                    live.GetComponentsInChildren<Interaction>().Length==before.GetComponentsInChildren<Interaction>().Length&&
                    live.GetComponentsInChildren<BuildingInteriorAudio>().Length==before.GetComponentsInChildren<BuildingInteriorAudio>().Length&&
                    live.GetComponentsInChildren<SurfaceMaterialTag>().Length==before.GetComponentsInChildren<SurfaceMaterialTag>().Length,
                    ShelterProof+"all collider/interaction/renderers/GO/audio counts unchanged");
                var av=live.Collision.vertices;var bv=before.Collision.vertices;
                bool sameCollision=av.Length==bv.Length&&live.Collision.triangles.SequenceEqual(before.Collision.triangles);
                if(sameCollision)for(int i=0;i<av.Length;i++)sameCollision&=RoofClose(av[i],bv[i]);
                Check(sameCollision&&live.GetComponent<MeshCollider>().sharedMesh==live.Collision&&
                    before.GetComponent<MeshCollider>().sharedMesh==before.Collision,ShelterProof+"real physical mesh identical, no new roof or wall collider");
                var a=actual.vertices;var b=before.Visual.vertices;var ac=actual.colors32;var bc=before.Visual.colors32;
                int baseCount=(int)actual.GetIndexCount(0);int p=0;bool oldSurface=true;
                for(int j=0;j<b.Length;j++)
                {
                    bool oldSlat=false;foreach(var slot in before.RoofProof)
                        if(j>=slot.BaseStart&&j<slot.BaseStart+36){oldSlat=true;break;}
                    if(oldSlat)continue;
                    if(p>=baseCount){oldSurface=false;break;}
                    oldSurface&=RoofClose(a[p],b[j])&&ac[p].Equals(bc[j]);p++;
                }
                Check(oldSurface&&p==baseCount&&live.Visual.vertexCount==baseCount+9*WildernessRoofModules.VerticesPerSlat,
                    ShelterProof+"all non-roof vertices/colors exactly retained; only nine old visible boxes removed");
                bool envelope=true,descriptors=true,relief=false;int rays=0;
                for(int i=0;i<9;i++)
                {
                    var s=live.RoofProof[i];var o=before.RoofProof[i];
                    descriptors&=RoofClose(s.Center,o.Center)&&RoofClose(s.Size,o.Size)&&Quaternion.Angle(s.Rotation,o.Rotation)<.02f&&
                        Mathf.Abs(s.Size.x-.35f)<.0001f&&Mathf.Abs(s.Size.y-.078f)<.0001f;
                    int first=baseCount+s.RoofStart;int count=WildernessRoofModules.VerticesPerSlat;
                    if(first<baseCount||first+count>a.Length){envelope=false;continue;}
                    var inv=Quaternion.Inverse(s.Rotation);
                    for(int j=first;j<first+count;j++)
                    {
                        Vector3 local=inv*(a[j]-s.Center);
                        envelope&=Mathf.Abs(local.x)<=s.Size.x*.5f+.0002f&&Mathf.Abs(local.y)<=s.Size.y*.5f+.0002f&&Mathf.Abs(local.z)<=s.Size.z*.5f+.0002f;
                    }
                    // Rays through both old outer faces. Actual donor relief is entirely
                    // inside the same original projected strip; no intentional gap filled.
                    foreach(float x in new[]{-.45f,-.2f,0f,.2f,.45f})foreach(float z in new[]{-.42f,0f,.42f})
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Vector3 origin=s.Center+s.Rotation*new Vector3(x*s.Size.x,sign*.15f,z*s.Size.z);
                        Vector3 direction=s.Rotation*(sign*Vector3.down);
                        bool hit=RoofRay(a,first,count,origin,direction,out float d);
                        bool baseline=RoofRay(b,o.BaseStart,36,origin,direction,out float oldD);
                        envelope&=hit&&baseline&&d-oldD>=-.001f&&d-oldD<=.079f;
                        relief|=hit&&baseline&&d-oldD>.006f;rays++;
                    }
                }
                Check(descriptors&&envelope&&relief,ShelterProof+rays+" old/new roof projected envelope rays; all seeded slat gaps retained");
                bool passage=true;
                foreach(float x in new[]{-1.6f,-.6f,0f,1.15f})
                    passage&=Mathf.Abs(ShelterCapsule(live,x)-ShelterCapsule(before,x))<.002f;
                Check(passage,ShelterProof+"physical .32m player capsule path agrees with original");
            }
            finally{table.SetActive(false);Destroy(table);}
            if(seed==781433&&Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-wilderness-roof-capture")>=0&&
                verifying&&SaveDisk.TestMode&&SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                yield return CaptureWildernessRoof(live);
            string visualBefore=ShelterMeshHash(live.Visual),colliderBefore=ShelterMeshHash(live.Collision);
            Vector2Int cell=world.Coordinate(at);
            if(!ShelterFarDryPoint(at,out var far))
            {Check(false,ShelterProof+"dry distant actual pawn destination outside stream cache");yield break;}
            TransportAt(far);yield return null;Physics.SyncTransforms();
            bool off=ViewSectorPolicy.Ring(cell,world.Coordinate(PlayerPosition))>ViewSectorPolicy.CacheRings&&
                !world.StreamHasChunk(cell)&&!generated.GetComponentsInChildren<WildernessRuinMarker>().Any(m=>(m.Site.Center-site.Center).sqrMagnitude<.0004f);
            var approach=at+Quaternion.Euler(0,site.Yaw,0)*Vector3.back*3.1f;
            approach.y=world.Height(approach.x,approach.z)+.24f;
            TransportAt(approach);yield return null;Physics.SyncTransforms();
            var again=generated.GetComponentsInChildren<WildernessRuinMarker>().Where(m=>(m.Site.Center-site.Center).sqrMagnitude<.0004f).ToArray();
            bool same=again.Length==1&&again[0].Site.Style==site.Style&&Mathf.Abs(Mathf.DeltaAngle(again[0].Site.Yaw,site.Yaw))<.001f&&
                again[0].Visual.subMeshCount==2&&ShelterMeshHash(again[0].Visual)==visualBefore&&
                ShelterMeshHash(again[0].Collision)==colliderBefore;
            Debug.Log(ShelterProof+"stream proof seed="+seed+" off="+off+" reload="+again.Length+" exact hashes="+same+
                " visual="+visualBefore+" collision="+colliderBefore);
            Check(off&&world.Coordinate(PlayerPosition)==cell&&world.StreamHasChunk(cell)&&same,
                ShelterProof+"actual pawn stream-out/reload yields one identical seeded shelter and both exact visual/collision SHA256 hashes");
        }
        IEnumerator VerifyWildernessRoofModules()
        {
            if(!SaveDisk.TestMode){Check(false,ShelterProof+"requires disposable saves");yield break;}
            bool old=verifySketchWorld;
            int tv=verifyTerrainVersion,lv=verifyWorldLayoutVersion,sv=verifyShopVersion,bv=verifyBridgeStyleVersion,uv=verifyUrbanStyleVersion;
            try
            {
                yield return VerifyOneWildernessRoof(781433,1);
                yield return VerifyOneWildernessRoof(781434,5);
            }
            finally
            {
                verifySketchWorld=old;verifyTerrainVersion=tv;verifyWorldLayoutVersion=lv;
                verifyShopVersion=sv;verifyBridgeStyleVersion=bv;verifyUrbanStyleVersion=uv;
            }
        }
    }
}
