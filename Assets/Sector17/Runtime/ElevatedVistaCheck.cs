using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string VistaProof = "Elevated vista: ";
        const int VistaProofSeed = 1588888346;
        const int VistaPageWidth = 192;

        MeshRenderer[] ActualVistaPages(Vector3 origin, bool visibleOnly)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(eye);
            return generated.GetComponentsInChildren<MeshRenderer>(false).Where(r =>
                r.enabled && r.sharedMaterial && r.sharedMaterial.shader &&
                r.sharedMaterial.shader.name == "Sector17/VistaCanopy" &&
                (FlatPoint(r.bounds.center)-FlatPoint(origin)).sqrMagnitude >= 800 * 800 &&
                (!visibleOnly || GeometryUtility.TestPlanesAABB(planes,r.bounds))).ToArray();
        }

        bool VistaPageSample(Vector3 from, out Vector2Int sample, out uint hash, out int trees)
        {
            var cell = new Vector2Int(Mathf.FloorToInt(from.x/VistaPageWidth),Mathf.FloorToInt(from.z/VistaPageWidth));
            var planes = GeometryUtility.CalculateFrustumPlanes(eye);
            int rings = Mathf.CeilToInt(world.VistaCanopyRange/VistaPageWidth) + 1;
            for (int z=-rings;z<=rings;z++) for (int x=-rings;x<=rings;x++)
            {
                var key = cell + new Vector2Int(x,z);
                var p = ((Vector2)key + Vector2.one*.5f) * VistaPageWidth;
                float dst = Vector2.Distance(p,FlatPoint(from));
                if(dst<900 || dst>world.VistaCanopyRange-100) continue;
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(new Vector3(p.x,world.Height(p.x,p.y),p.y),new Vector3(192,96,192))))continue;
                if(world.VistaCanopyTryPage(key,out hash,out trees)&&trees>0){sample=key;return true;}
            }
            sample=default;hash=0;trees=0;return false;
        }

        // Real HDRP camera, offscreen as in MeasureLandscape. Compare precisely the same
        // camera without the new distant canopy mesh renderers to establish that they contribute
        // to the actual frame, rather than only increasing a counter or a mesh vertex count.
        void RenderVistaEvidence(MeshRenderer[] pages)
        {
            const int w=960,h=540;
            var target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.Default);
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            var oldTarget=eye.targetTexture;var oldActive=RenderTexture.active;
            bool oldEnabled=eye.enabled;
            var enabled=pages.Select(p=>p.enabled).ToArray();
            try
            {
                eye.enabled=false;eye.targetTexture=target;
                Color32[] Draw(string name)
                {
                    world.SubmitFocusForManualCamera();eye.Render();
                    RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,w,h),0,0,false);
                    RenderTexture.active=oldActive;image.Apply();
                    string path=Path.Combine(Application.temporaryCachePath,"PlayerCheck",name+".png");
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path,image.EncodeToPNG());
                    Debug.Log(VistaProof+"render evidence "+path);
                    return image.GetPixels32();
                }
                world.SubmitFocusForManualCamera();eye.Render();
                var ready=Draw("vista-V5-elevated");
                foreach(var r in pages)r.enabled=false;
                world.SubmitFocusForManualCamera();eye.Render();
                var noCanopy=Draw("vista-V5-without-distant-pages");
                int changed=0,lo=255,hi=0;
                for(int i=0;i<ready.Length;i++)
                {
                    var a=ready[i];var b=noCanopy[i];
                    int light=(a.r+a.g+a.b)/3;lo=Mathf.Min(lo,light);hi=Mathf.Max(hi,light);
                    if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>36)changed++;
                }
                Check(hi-lo>35 && changed>100,
                    VistaProof+"actual offscreen camera has contrast and changes when only the distant pages are hidden: "+
                    changed+" pixels, luma "+lo+".."+hi);
            }
            finally
            {
                for(int i=0;i<pages.Length;i++) if(pages[i])pages[i].enabled=enabled[i];
                eye.targetTexture=oldTarget;eye.enabled=oldEnabled;
                RenderTexture.active=oldActive;
                RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(image);
            }
        }

        IEnumerator VerifyVistaRoutes()
        {
            var texture=world.VistaRoutesTexture;
            var panorama=generated.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r=>r.sharedMaterial&&
                r.sharedMaterial.shader&&r.sharedMaterial.shader.name=="Sector17/Vista");
            Vector4 rect=panorama?panorama.sharedMaterial.GetVector("_VistaRouteRect"):Vector4.zero;
            bool bound=world.VistaRoutesReady && texture && panorama &&
                panorama.sharedMaterial.GetTexture("_VistaRouteMask")==texture &&
                texture.format==TextureFormat.R8 && texture.mipmapCount>1 && !texture.isReadable &&
                texture.filterMode==FilterMode.Trilinear && texture.wrapMode==TextureWrapMode.Clamp &&
                texture.width<=2048 && rect.z>0 && rect.w>0;
            Check(bound,VistaProof+"real horizon shader has one bounded, mipmapped R8 route texture, with CPU memory released");
            if(!bound)yield break;
            if(!SystemInfo.supportsAsyncGPUReadback)
            {
                Debug.Log(VistaProof+"GPU readback unavailable on this adapter; material binding checked");
                yield break;
            }
            var req=AsyncGPUReadback.Request(texture,0,TextureFormat.R8);
            float until=Time.realtimeSinceStartup+5;
            while(!req.done && Time.realtimeSinceStartup<until)yield return null;
            Check(req.done&&!req.hasError,VistaProof+"read real route-coverage texture back from GPU");
            if(!req.done||req.hasError)yield break;
            var data=req.GetData<byte>();int positive=0,roadSamples=0,offSamples=0,offClear=0;
            int Pixel(Vector2 p)
            {
                int x=Mathf.FloorToInt((p.x-rect.x)*rect.z*texture.width);
                int y=Mathf.FloorToInt((p.y-rect.y)*rect.w*texture.height);
                if(x<0||y<0||x>=texture.width||y>=texture.height)return -1;
                return y*texture.width+x;
            }
            foreach(var route in world.Sketch.Roads)
            {
                for(int j=1;j<route.Length;j+=Mathf.Max(1,route.Length/24))
                {
                    var p=(route[j]+route[j-1])*.5f;int pix=Pixel(p);
                    if(pix<0||pix>=data.Length)continue;
                    roadSamples++;if(data[pix]>0)positive++;
                    var q=p+new Vector2(63,57);int qp=Pixel(q);
                    if(qp<0||qp>=data.Length || world.Sketch.Road(q)>-25)continue;
                    offSamples++;if(data[qp]==0)offClear++;
                }
            }
            Check(roadSamples>20&&positive>=roadSamples*.8f&&offSamples>10&&offClear>=offSamples*.8f,
                VistaProof+"GPU route ink aligns with real roads, not open land: road "+positive+"/"+roadSamples+
                ", clear "+offClear+"/"+offSamples);
        }

        IEnumerator VerifyElevatedVista()
        {
            if(!SaveDisk.TestMode||started){Check(false,VistaProof+"requires isolated disposable world");yield break;}
            string before=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Vista-"+Guid.NewGuid().ToString("N"));
            bool oldRun=landscapeRun;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;
                if(!OpenWildFixture(1,VistaProofSeed)){Check(false,VistaProof+"could not open real V5 world");yield break;}
                landscapeRun=true;
                var home=world.Base;world.LoadAround(home,true);
                for(int i=0;i<24;i++){world.TickStreamVisualFrame(home);yield return null;}
                float groundRange=world.VistaCanopyRange;
                var grove=world.Sketch.PrototypeAnchor(3);
                Vector2 look=default;float best=float.NegativeInfinity;
                // Prefer a natural high point 0.9--1.4 km from the known real forest.
                for(int radius=900;radius<=1400;radius+=250)for(int j=0;j<24;j++)
                {
                    float a=j*Mathf.PI/12;var p=grove+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius;
                    if(!WorldBounds.Contains(p,300)||world.Sketch.Water(p)>-5)continue;
                    float h=world.Height(p.x,p.y);
                    if(h>best){best=h;look=p;}
                }
                Check(!float.IsNegativeInfinity(best),VistaProof+"found actual dry elevated viewpoint overlooking the forest");
                if(float.IsNegativeInfinity(best))yield break;
                float lift=Mathf.Max(.42f,180-best);
                ViewV3Scene(look,grove,lift,8);
                controller.enabled=false;armSpace.gameObject.SetActive(false);
                var high=PlayerPosition;
                world.LoadAround(high,true);
                int peakResident=0;
                IEnumerator Pump(Func<bool> done,float seconds,int maxFrames=1500)
                {
                    float until=Time.realtimeSinceStartup+seconds;
                    for(int i=0; i<maxFrames && Time.realtimeSinceStartup<until;i++)
                    {
                        if(i%16==0)world.LoadAround(PlayerPosition,false);
                        else world.TickStreamVisualFrame(PlayerPosition);
                        peakResident=Mathf.Max(peakResident,world.VistaCanopyResident);
                        if(done()) yield break;
                        yield return null;
                    }
                }
                yield return Pump(()=>world.VistaCanopyPages>=10 && world.VistaCanopyFarTrees>=150 &&
                    world.VistaRoutesReady,18);
                Vector2Int sample;uint hash;int count;
                bool pageFound=VistaPageSample(high,out sample,out hash,out count);
                if(!pageFound){yield return Pump(()=>VistaPageSample(high,out _,out _,out _),6);}
                pageFound=VistaPageSample(high,out sample,out hash,out count);
                Check(world.VistaCanopyRange>groundRange && world.VistaCanopyRange>=1500,
                    VistaProof+"actual elevated camera extends tree range: ground "+groundRange+" m, high "+world.VistaCanopyRange+" m, y="+high.y);
                Check(world.VistaCanopyPages>=10 && world.VistaCanopyTrees>=150 && world.VistaCanopyFarTrees>0 && pageFound,
                    VistaProof+"budgeted queue builds real high-view forest: pages "+world.VistaCanopyPages+
                    ", trees "+world.VistaCanopyTrees+", far "+world.VistaCanopyFarTrees);
                var visible=ActualVistaPages(high,true);var allFar=ActualVistaPages(high,false);
                bool meshes=visible.Length>=2, visualOnly=allFar.Length>0, grounded=true;
                long vertices=0;
                foreach(var r in allFar)
                {
                    var mf=r.GetComponent<MeshFilter>();meshes &= mf && mf.sharedMesh && mf.sharedMesh.vertexCount>0 &&
                        r.sharedMaterial.shader.isSupported;
                    visualOnly &= r.GetComponentsInChildren<Collider>(true).Length==0 &&
                        r.shadowCastingMode==ShadowCastingMode.Off &&
                        !world.StreamHasChunk(world.Coordinate(r.bounds.center));
                    if(mf && mf.sharedMesh)vertices+=mf.sharedMesh.vertexCount;
                }
                if(visible.Length>0)
                {
                    var mesh=visible[0].GetComponent<MeshFilter>().sharedMesh;
                    var normals=mesh.normals;var colors=mesh.colors32;
                    grounded &= normals.Length==mesh.vertexCount && normals.Length>0 &&
                        colors.Length==mesh.vertexCount && colors.Select(c=>(c.r<<16)|(c.g<<8)|c.b).Distinct().Take(5).Count()>=5;
                }
                Check(meshes && grounded && vertices>0,VistaProof+"live renderer frustum: "+visible.Length+
                    " far pages visible, "+allFar.Length+" active far pages, "+vertices+" actual crown vertices with proper normals/colors");
                Check(visualOnly && BoundsNoOutsideChunks(world.Coordinate(high)),
                    VistaProof+"far canopy is visual-only (no colliders or physical chunks), no leaked V5 ground");
                Check(peakResident<=ZoneWorld.VistaCanopyCapacity && ZoneWorld.VistaCanopyCapacity<=224,
                    VistaProof+"fixed pool high-water "+peakResident+"/"+ZoneWorld.VistaCanopyCapacity);
                yield return VerifyVistaRoutes();
                if(visible.Length>0)
                {
                    try{RenderVistaEvidence(visible);}
                    catch(Exception e){Check(false,VistaProof+"offscreen camera proof raised "+e);}
                }
                else Check(false,VistaProof+"no real far page to render");

                // Turn the actual camera, keep the same physics neighbourhood, then return.
                float facing=yaw;
                SetNoclip(true);yaw=Mathf.Repeat(facing+180,360);pawn.rotation=Quaternion.Euler(0,yaw,0);
                var front=world.StreamDirection;
                for(int i=0;i<64;i++){world.TickStreamVisualFrame(high);peakResident=Mathf.Max(peakResident,world.VistaCanopyResident);yield return null;}
                Check(Vector3.Dot(front,world.StreamDirection)<-.9f && BoundsGround(world.Coordinate(high)),
                    VistaProof+"actual 180-degree reversal preserves the physical ground and updates stream heading");

                if(pageFound)
                {
                    // Move to the opposing playable corner, farther than the high-view radius.
                    var corners=new[]{new Vector2(WorldBounds.MinX+300,WorldBounds.MinZ+300),new Vector2(WorldBounds.MinX+300,WorldBounds.MaxZ-300),
                                      new Vector2(WorldBounds.MaxX-300,WorldBounds.MinZ+300),new Vector2(WorldBounds.MaxX-300,WorldBounds.MaxZ-300)};
                    var far=corners.OrderByDescending(c=>(c-look).sqrMagnitude).First();
                    var farFeet=BoundsFeet(far,180);
                    Teleport(farFeet,0);world.LoadAround(farFeet,true);
                    yield return Pump(()=>!world.VistaCanopyTryPage(sample,out _,out _),9);
                    bool retired=!world.VistaCanopyTryPage(sample,out _,out _);
                    Check(retired && BoundsNoOutsideChunks(world.Coordinate(farFeet)),
                        VistaProof+"warp evicts remote visual page without creating any off-map physical chunk");
                    ViewV3Scene(look,grove,lift,8);controller.enabled=false;
                    world.LoadAround(PlayerPosition,true);
                    yield return Pump(()=>world.VistaCanopyTryPage(sample,out _,out _),13);
                    bool same=world.VistaCanopyTryPage(sample,out uint h,out int n)&&h==hash&&n==count;
                    Check(retired && same,VistaProof+"same previously retired seeded page returns with identical trees/hash "+
                        sample+" ("+count+" trees, "+hash+")");
                }
                Check(peakResident<=ZoneWorld.VistaCanopyCapacity,
                    VistaProof+"turn and warp never exceed visual pool capacity: "+peakResident);
                landscapeRun=false;
                // Existing V4 saves outside the V5 rectangle remain panoramic and navigable.
                verifyWorldLayoutVersion=4;
                if(!OpenWildFixture(2,VistaProofSeed)){Check(false,VistaProof+"could not open legacy V4 fixture");yield break;}
                landscapeRun=true;
                var city=BoundsFeet(BoundCellCenter(world.Sites.Points[1].Cell),180);
                Teleport(city,0);world.LoadAround(city,true);
                controller.enabled=false;
                yield return Pump(()=>world.VistaCanopyPages>0,8);
                var below=world.Coordinate(city);
                Physics.SyncTransforms();
                Check(world.WorldLayoutVersion==4 && !WorldBounds.Contains(city) &&
                    FlatPoint(PlayerPosition)==FlatPoint(city) && BoundsGround(below) &&
                    !world.StreamHasChunk(below) && world.VistaCanopyPages>0,
                    VistaProof+"V4 outside crop: horizontal camera keeps distant trees and collision only directly below");
                pitch=85;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                world.LoadAround(city,true);
                Physics.SyncTransforms();
                Check(world.StreamHasChunk(below) && BoundsGround(below),
                    VistaProof+"looking down from 180 m materializes the same V4 city and retains collision");
            }
            finally
            {
                if(started)BackToTitle();
                landscapeRun=oldRun;
                SaveDisk.SlotTestDirectory=before;
            }
        }
    }
}
