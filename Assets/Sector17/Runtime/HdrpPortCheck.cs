using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
namespace Sector17
{
 internal sealed partial class SectorGame
 {
  IEnumerator VerifyFieldSurveyPhoto()
  {
   int trees=0,stones=0,grass=0,seenTrees=0,seenStones=0,seenGrass=0;float bestPatch=-1;Vector3 stored=pawn.position;Renderer nearRock=null,nearTree=null;
   void Scan()
   {
    trees=stones=grass=0;nearRock=nearTree=null;float rb=9999,tb=9999;
    foreach(var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
    {
     if(!r.enabled||!r.gameObject.activeInHierarchy)continue;
     string n=r.gameObject.name;float d=Vector3.Distance(r.bounds.center,pawn.position);
     if(n=="Field survey | near boulder"){stones++;if(d<rb&&r.bounds.size.magnitude>.3f){rb=d;nearRock=r;}}
     if(n=="Field survey | near conifer"||n=="Field survey | near birch"){trees++;if(d<tb){tb=d;nearTree=r;}}
     if(n=="Field margin | photo tufts")grass++;
    }
    seenTrees=Mathf.Max(trees,seenTrees);seenStones=Mathf.Max(stones,seenStones);seenGrass=Mathf.Max(grass,seenGrass);float density=(nearRock?1000:0)+Mathf.Min(20,trees)*2+Mathf.Min(20,grass);if(density>bestPatch){bestPatch=density;stored=pawn.position;}
   }
   for(int f=0;f<3;f++)yield return null;Scan();
   // Sample only ordinary streamed map locations, never instantiate an object for the photograph.
   Vector3 start=pawn.position;Vector2 highland=new Vector2(start.x,start.z);float bestHill=float.PositiveInfinity;
   // Large real game boulders are spawned only on mountains, not every forest tile. Find the nearest suitable naturally seeded slope.
   for(int h=0;h<2200;h++){float ang=h*2.39996323f,r=35f+Mathf.Sqrt(h)*134f;
    var x=new Vector2(start.x+Mathf.Sin(ang)*r,start.z+Mathf.Cos(ang)*r);
    float m=world.Sketch.Mountain(x);if(m<.53f||world.Sketch.Water(x)>-20||world.Sketch.Road(x)>-15||world.Sketch.Rail(x)>-15)continue;
    float cost=r+Mathf.Abs(m-.72f)*340;if(cost<bestHill){bestHill=cost;highland=x;}}
   for(int i=0;i<5 && (!nearRock||!nearTree||grass==0);i++){
    float a=i*2.39996323f,rad=42+19*i;Vector3 x=start+new Vector3(Mathf.Sin(a)*rad,0,Mathf.Cos(a)*rad);
    if(i>=1&&!nearRock&&!float.IsPositiveInfinity(bestHill)){x.x=highland.x+Mathf.Sin(a)*22*(i-1);x.z=highland.y+Mathf.Cos(a)*22*(i-1);}
    x.y=world.Height(x.x,x.z)+.18f;world.LoadAround(x,true);Teleport(x,35);Physics.SyncTransforms();
    for(int f=0;f<8;f++)yield return null;Scan();
   }
   Check(seenTrees>0&&seenStones>0&&seenGrass>0,"Port: genuine near meshes in streamed terrain, trees="+seenTrees+" boulders="+seenStones+" grass batches="+seenGrass);
   if(!nearRock&&bestPatch>=1000){world.LoadAround(stored,true);Teleport(stored,35);Physics.SyncTransforms();for(int i=0;i<12;i++)yield return null;Scan();}
   Renderer subject=nearRock?nearRock:nearTree;if(!subject)yield break;
   string subjectName=subject.gameObject.name;var b=subject.bounds;Vector3 originalCenter=b.center;Vector3 anchor=b.center;bool rock=subject==nearRock;
   if(!rock)anchor.y=Mathf.Min(b.max.y,b.min.y+2.25f);
   float horizontal=Mathf.Clamp(Mathf.Max(b.size.x,b.size.z)*(rock?1.85f:1.04f),rock?2.45f:4.7f,rock?6.5f:8f);
   Vector3 best=pawn.position;float score=-9999;
   // Prefer an unobstructed, moderately lit natural approach with another tree behind the subject.
   for(int j=0;j<20;j++){
    float a=j*Mathf.PI/10;Vector3 d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));Vector3 foot=anchor+d*horizontal;
    foot.y=world.Height(foot.x,foot.z)+.12f;Vector3 e=foot+Vector3.up*1.63f;
    if(Physics.Linecast(e,anchor,out var hit,~0,QueryTriggerInteraction.Ignore)&&Vector3.Distance(e,hit.point)<.59f*Vector3.Distance(e,anchor))continue;
    float s=-Mathf.Abs(e.y-anchor.y)*.14f+Mathf.Max(0,Vector3.Dot(d,new Vector3(-.5f,0,-.8f)));
    if(nearTree&&rock){Vector3 tree=nearTree.bounds.center;tree.y=anchor.y;Vector3 behind=(tree-anchor).normalized;s+=.78f*Vector3.Dot(behind,-d);}
    if(s>score){score=s;best=foot;}
   }
   Check(score>=-9000,"Port: a natural unobstructed view of the existing feature");if(score<-9000)yield break;
   SelectBelt(BeltCount-1);world.LoadAround(best,true);Teleport(best,0);Physics.SyncTransforms();
   Vector3 dir=anchor-eye.transform.position;yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;pawn.rotation=Quaternion.Euler(0,yaw,0);
   pitch=-Mathf.Atan2(dir.y,new Vector2(dir.x,dir.z).magnitude)*Mathf.Rad2Deg;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
   weatherOverride=1;clock=ShiftLength*.36f;UpdateAmbience();PoseHeldHand(0);
   Debug.Log("GAMEPORT_REAL_FEATURE "+subjectName+" center="+anchor+" eye="+eye.transform.position);
   yield return SaveSettledCleanView("03-real-outcrop-detail");
   Renderer live=null;float nearest=3f;
   foreach(var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
   {float d=Vector3.Distance(r.bounds.center,originalCenter);if(r.gameObject.name==subjectName&&d<nearest){nearest=d;live=r;}}
   var lod=live?live.GetComponentInParent<LODGroup>():null;bool inFront=live&&GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(eye),live.bounds);
   float rel=0,threshold=1;bool first=false;
   if(lod){var ls=lod.GetLODs();if(ls.Length>0){threshold=ls[0].screenRelativeTransitionHeight;first=Array.IndexOf(ls[0].renderers,live)>=0;}
    var scal=lod.transform.lossyScale;float size=lod.size*Mathf.Max(Mathf.Abs(scal.x),Mathf.Abs(scal.y),Mathf.Abs(scal.z));
    float z=Vector3.Dot(lod.transform.TransformPoint(lod.localReferencePoint)-eye.transform.position,eye.transform.forward);
    rel=size*Mathf.Max(.01f,QualitySettings.lodBias)/(Mathf.Max(.1f,z)*2f*Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f));}
   Check(inFront&&first&&rel>=threshold,"Port: photographed existing feature in main frustum at actual near LOD; height="+rel.ToString("F2")+" cutoff="+threshold.ToString("F2"));
  }

  IEnumerator VerifyHdrpGamePort()
  {
   var p=GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
   Debug.Log("GAMEPORT_PLAYER GPU="+SystemInfo.graphicsDeviceName+" api="+SystemInfo.graphicsDeviceType+" profile="+Application.productName);
   Check(p!=null&&QualitySettings.activeColorSpace==ColorSpace.Linear,"Port: real Expedition uses HDRP with linear lighting");
   Check(eye!=null&&eye.GetComponent<HDAdditionalCameraData>()!=null&&s17Lighting!=null&&s17Lighting.HasPhysicalSky,"Port: live player camera and physical sky");
   Check(p!=null&&p.currentPlatformRenderPipelineSettings.supportCustomPass&&p.currentPlatformRenderPipelineSettings.supportLightLayers&&p.currentPlatformRenderPipelineSettings.colorBufferFormat==RenderPipelineSettings.ColorBufferFormat.R16G16B16A16,"Port: visor, lighting layers and UI transparency");
   foreach(string n in new[]{"GroundHDRP","Industrial","Lettering","Vista","DistrictVista","Heath","SketchWater","Monitor","HandSkin","Shy096Dermis","ResearchGlass","VehicleGlass","Ember","Workbench"}){
    var sh=Resources.Load<Shader>("Sector17/"+n);Check(sh!=null&&sh.isSupported,"Port: player supports "+n);
   }
   var maps=Resources.LoadAll<Texture2D>("Sector17/Surfaces");Check(maps.Length==24,"Port: 24 field surface source textures retained");
   int rendered=0,bad=0;foreach(var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)){
    if(!r.enabled)continue;foreach(var m in r.sharedMaterials)if(m!=null){rendered++;if(m.shader==null||!m.shader.isSupported||m.shader.name=="Hidden/InternalErrorShader")bad++;}
   }
   Check(rendered>=50&&bad==0,"Port: world materials active="+rendered+" unsupported="+bad);
   var sc=world.Sketch;var pos=new Vector2(world.Base.x,world.Base.z);var candidate=pos;float best=-999;
   for(int i=0;i<680;i++){float angle=i*2.39996323f,r=72f+Mathf.Sqrt(i+.2f)*15f;var xy=pos+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*r;
    if(sc.Water(xy)>-12||sc.Road(xy)>-15||sc.Rail(xy)>-15||world.SketchUrbanObstacle(xy,12))continue;
    float score=sc.Forest(xy)+sc.BiomeWeights(xy).x-.055f*Mathf.Abs(sc.Surface(xy+Vector2.right*10,0,0)-sc.Surface(xy,0,0));
    if(score>best){best=score;candidate=xy;}
   }
   var f=new Vector3(candidate.x,world.Height(candidate.x,candidate.y)+.22f,candidate.y);
   world.LoadAround(f,true);Physics.SyncTransforms();Teleport(f,35);pitch=0;eye.transform.localRotation=Quaternion.identity;weatherOverride=1;clock=ShiftLength*.36f;UpdateAmbience();PoseHeldHand(0);
   yield return SaveSettledCleanView("00-gameplay-forest");
   var tiles=Terrain.activeTerrains;
   int surfaces=0,tufts=0,stones=0;
   foreach(var terrain in tiles){
    var data=terrain.terrainData;
    var mat=terrain.materialTemplate;
    if(!terrain.drawInstanced||!mat||mat.shader.name!="HDRP/TerrainLit"||
       !mat.IsKeywordEnabled("_TERRAIN_BLEND_HEIGHT")||data.terrainLayers.Length!=4||data.terrainLayers[3].name!="FreshGrass"||
       data.detailPrototypes.Length!=2||!Array.TrueForAll(data.detailPrototypes,d=>d.useInstancing)){
     Debug.LogError($"Invalid field tile: instancing={terrain.drawInstanced}, shader={mat?.shader.name}, keywords={string.Join(",",mat?.shaderKeywords??Array.Empty<string>())}, layers={data.terrainLayers.Length}, details={data.detailPrototypes.Length}");
     continue;
    }
    surfaces++;
    foreach(int n in data.GetDetailLayer(0,0,data.detailWidth,data.detailHeight,0))tufts+=n;
    foreach(int n in data.GetDetailLayer(0,0,data.detailWidth,data.detailHeight,1))stones+=n;
   }
   Check(surfaces==tiles.Length&&surfaces>0&&tufts>0&&stones>0,$"Port: TerrainLit tiles={surfaces}/{tiles.Length}, instanced tufts={tufts}, scree={stones}");
   yield return VerifyFieldSurveyPhoto();
   yield return VerifyCleanView();
  }
 }
}
