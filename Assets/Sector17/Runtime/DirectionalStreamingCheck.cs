using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyRangeStreaming()
        {
            bool oldRun=landscapeRun;
            landscapeRun=true;
            try
            {
                StartRustTitleForCheck();
                float timeout=Time.realtimeSinceStartup+60;
                while(RustFrontLoading && Time.realtimeSinceStartup<timeout)yield return null;
                if(!RustFrontReady){Check(false,"View streaming: title scene did not load");yield break;}
                var anchors=UnityEngine.Object.FindObjectsByType<ViewSectorAnchor>(FindObjectsSortMode.None);
                int Active()
                {
                    int count=0;
                    foreach(var anchor in anchors)
                        if(anchor.GetComponentInChildren<MeshRenderer>())count++;
                    return count;
                }
                int expected=Array.FindAll(anchors,a=>a.isActiveAndEnabled &&
                    a.WorldBounds().SqrDistance(eye.transform.position)<=420f*420f).Length;
                for(int f=0;f<360&&Active()!=expected;f++)yield return null;
                int visible=Active();
                Check(anchors.Length>=150 && expected>0 && visible==expected,
                    $"View streaming: full-quality residency {visible}/{expected} within authored range");
                var planes=GeometryUtility.CalculateFrustumPlanes(eye);
                Check(Array.Exists(anchors,a=>a.GetComponentInChildren<MeshRenderer>() &&
                    !GeometryUtility.TestPlanesAABB(planes,a.WorldBounds())),
                    "View streaming: offscreen range contributors remain resident for shadows/reflections");
                var first=Array.Find(anchors,a=>a.GetComponentInChildren<LODGroup>());
                var mesh=first?first.GetComponentInChildren<MeshFilter>().sharedMesh:null;
                Check(mesh,"View streaming: real authored LOD tree loaded");
                var rotation=eye.transform.rotation;
                eye.transform.rotation=Quaternion.Euler(0,180,0)*rotation;
                yield return null;
                Check(Active()==expected && mesh && first && first.GetComponentInChildren<MeshFilter>().sharedMesh==mesh,
                    "View streaming: first reversed frame retains identical authored range geometry");
                eye.transform.rotation=rotation;
                var pos=eye.transform.position;
                eye.transform.position=pos-eye.transform.forward*1000;
                for(int f=0;f<80;f++)yield return null;
                Check(Active()==0 && !mesh && Array.TrueForAll(anchors,a=>a.GetComponentInChildren<Collider>()),
                    "View streaming: unseen range models and exclusive mesh released with all colliders intact");
                eye.transform.position=pos;
                for(int f=0;f<360&&Active()!=visible;f++)yield return null;
                Check(Active()==visible && first && first.GetComponentInChildren<MeshFilter>().sharedMesh,
                    "View streaming: asynchronous range reload after full eviction");
            }
            finally { ReleaseRustFrontEnd();landscapeRun=oldRun; }
        }

        /// <summary>Exercises the shipped V4 sector loader and its real visual pages, with isolated saves.</summary>
        IEnumerator VerifyDirectionalStreaming()
        {
            const string label="View streaming: ";
            if (!SaveDisk.TestMode || started){Check(false,label+"requires isolated world");yield break;}
            string before=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-Stream-"+Guid.NewGuid().ToString("N"));
            bool oldRun=landscapeRun;
            try
            {
                verifySketchWorld=true; verifyTerrainVersion=4; verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4; verifyWorldLayoutVersion=4;
                if(!OpenWildFixture(1,781433)){Check(false,label+"open real expedition");yield break;}
                // Stop unrelated input, NPC simulation and the normal stream timer: all calls
                // below still use the real camera, LoadAround and production visual tick.
                landscapeRun=true;
                var home=world.Base;
                var at=world.Coordinate(home);
                int span=WorldLayout.ChunkSize;
                void Face(float degrees)
                {
                    yaw=degrees; pitch=0; pawn.rotation=Quaternion.Euler(0,yaw,0);
                    eye.transform.localRotation=Quaternion.identity;
                }
                bool CompleteRing(Vector2Int center,int radius)
                {
                    for(int z=-radius;z<=radius;z++)for(int x=-radius;x<=radius;x++)
                        if(!world.HasGround(center+new Vector2Int(x,z)))return false;
                    return true;
                }
                bool ColliderAt(Vector2Int c)
                {
                    // Query the live ground collider directly, not the height formula alone.
                    var parts=generated.GetComponentsInChildren<BenchGround>(false);
                    foreach(var part in parts){
                        var ground=part.GetComponent<MeshCollider>();
                        if(!ground||!ground.enabled||!ground.sharedMesh)continue;
                        var pos=ground.bounds.center;if(world.Coordinate(pos)!=c)continue;
                        return ground.Raycast(new Ray(new Vector3(pos.x,ground.bounds.max.y+3,pos.z),Vector3.down),out var hit,ground.bounds.size.y+8)&&hit.collider==ground;
                    }return false;
                }
                Teleport(home,0);
                Face(0);
                world.LoadAround(home,true);Physics.SyncTransforms();
                Check(CompleteRing(at,1)&&ColliderAt(at),label+"cold load: 3x3 collision safety ring and live ground");
                var quest=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i && i.enabled &&
                    (i.Kind==ActionKind.Station||i.Kind==ActionKind.Enter||i.Kind==ActionKind.Dispatch)&&Vector3.Distance(i.transform.position,home)<80);
                var front=at+Vector2Int.up*2;var rear=at+Vector2Int.down*2;
                bool limited=true;
                for(int step=0;step<60&&!world.StreamHasChunk(front);step++){
                    int beforeCount=world.StreamChunkCount;
                    world.LoadAround(home,false);world.LoadAround(home,false);
                    limited &= world.StreamChunkCount<=beforeCount+1;
                    yield return null;
                }
                Check(limited&&world.StreamHasChunk(front)&&!world.StreamHasChunk(rear)&&!world.StreamHasChunk(at+Vector2Int.up*8),
                      label+"visible cells receive priority, at most one build per frame");
                var oldTerrain=Array.Find(generated.GetComponentsInChildren<Terrain>(),t=>
                    world.Coordinate(t.transform.position+Vector3.one)==front);
                var oldData=oldTerrain?oldTerrain.terrainData:null;
                Check(oldData,label+"front tile owns native terrain data");
                yield return null;world.TickStreamVisualFrame(home);float forwardDiff=world.StreamDirectionScore(front)-world.StreamDirectionScore(rear);
                Face(180);yield return null;world.TickStreamVisualFrame(home);float rearDiff=world.StreamDirectionScore(front)-world.StreamDirectionScore(rear);
                Check(Vector3.Dot(world.StreamDirection,Vector3.back)>.9f && forwardDiff*rearDiff<0,label+"real camera reversal swaps priority at equal distance");
                Physics.SyncTransforms();
                Check(world.StreamHasChunk(front)&&oldTerrain&&oldTerrain.terrainData==oldData&&CompleteRing(at,1)&&ColliderAt(at+Vector2Int.up)&&quest && quest.isActiveAndEnabled,
                    label+"turn retains the forward native sector, ground and the same interaction");
                for(int i=0;i<180&&!world.StreamHasChunk(rear);i++){
                    yield return null;
                    world.LoadAround(home,false);
                }
                var rearTerrain=Array.Find(generated.GetComponentsInChildren<Terrain>(),t=>
                    world.Coordinate(t.transform.position+Vector3.one)==rear);
                var rearData=rearTerrain?rearTerrain.terrainData:null;
                Check(world.StreamHasChunk(rear)&&world.StreamHasChunk(front)&&oldData&&oldTerrain&&rearData,
                      label+"both directions retain original native terrain");
                // Warmed opposed views must already be resident on the first frame after each turn.
                for(int turn=0;turn<4;turn++){
                    Face(turn%2==0?0:180);yield return null; world.TickStreamVisualFrame(home);
                    Check(world.StreamHasChunk(front)&&world.StreamHasChunk(rear)&&oldTerrain&&rearTerrain&&
                        oldTerrain.terrainData==oldData&&rearTerrain.terrainData==rearData,
                        label+"warm reversal #"+turn+" preserves exact native meshes and terrain handles");
                }
                float clip=eye.farClipPlane;
                eye.farClipPlane=18;
                world.TickStreamVisualFrame(home);
                Check(world.StreamHasChunk(rear)&&rearData&&ColliderAt(at),label+"camera far clip does not destroy offscreen contributors");
                eye.farClipPlane=clip;
                Face(0);yield return null;world.TickStreamVisualFrame(home);
                Vector2Int page=default; uint hash=0;int anchors=0,peakPool=0;bool ready=false,balanced=true;
                float peakMs=0;
                bool authored=Fix14VegetationLibrary.Ready;
                int CountGrass(out uint fingerprint)
                {
                    uint sum=2166136261u;
                    int count=0;
                    world.VisitFix14GrassAnchors(p=>{
                        if(world.Coordinate(p)!=at)return;
                        count++;
                        sum=unchecked((sum^(uint)p.GetHashCode())*16777619u);
                    });
                    fingerprint=sum;
                    return count;
                }
                if(authored)
                {
                    for(int i=0;i<100 && world.Fix14GrassRendered==0;i++)
                    {
                        if(i%10==0)world.LoadAround(home,false);else world.TickStreamVisualFrame(home);
                        yield return null;
                    }
                    anchors=CountGrass(out hash);
                    ready=anchors>0 && world.Fix14GrassRendered>0;
                    Check(ready && world.Fix14GrassSpeciesMask!=0,label+"real authored grass anchors="+anchors+
                        " rendered="+world.Fix14GrassRendered);
                    Check(!world.FocusArtReady && world.FocusPoolUsed==0,label+"no duplicate legacy microdetail pool");
                    for(int cycle=0;cycle<6;cycle++)
                    {
                        Face(cycle%2==0?180:0);
                        for(int f=0;f<18;f++)
                        {
                            if(f==0)world.LoadAround(home,false);else world.TickStreamVisualFrame(home);
                            peakMs=Mathf.Max(peakMs,world.StreamWorkMs);
                            yield return null;
                            var lod=world.Fix14GrassLods;
                            balanced &= lod.x<=320 && lod.y<=900 && lod.z<=2000 &&
                                world.Fix14GrassRendered==lod.x+lod.y+lod.z;
                        }
                    }
                    Check(balanced&&world.Fix14GrassRendered>0,label+"real LOD submissions within all three per-frame caps");
                    Check(CountGrass(out uint same)==anchors&&same==hash,label+"authored placements stable on reversal");
                }
                else
                {
                    for(int i=0;i<420;i++){
                        if(i%12==0)world.LoadAround(home,false);else world.TickStreamVisualFrame(home);
                        peakPool=Mathf.Max(peakPool,world.FocusPoolUsed);
                        peakMs=Mathf.Max(peakMs,world.StreamWorkMs);
                        balanced &= world.FocusPoolUsed>=0 && world.FocusPoolUsed<=world.FocusPoolCapacity;
                        if(world.FocusTryReadyPage(out page,out hash,out anchors)&&anchors>0&&world.FocusNearBaseline>0 && world.FocusNearExtras==9*world.FocusNearBaseline){ready=true;break;}
                        yield return null;
                    }
                    Check(ready&&world.FocusArtReady,label+"real high-detail page completes with eligible grass anchors="+anchors);
                    Check(ready&&world.FocusNearExtras==world.FocusNearBaseline*9 &&
                          world.FocusDrawnInstances>=world.FocusNearExtras,
                          label+"near density: originals="+world.FocusNearBaseline+" additional="+world.FocusNearExtras);
                    for(int i=0;i<240 && (world.FocusMidExtras==0 || world.FocusSourceInstances<=world.FocusNearBaseline);i++){
                        if(i%18==0)world.LoadAround(home,false);else world.TickStreamVisualFrame(home);yield return null;
                    }
                    Check(world.FocusMidExtras>0 && world.FocusMidExtras==2*(world.FocusSourceInstances-world.FocusNearBaseline),
                          label+"mid LOD uses two additional instances per retained source anchor; extras="+world.FocusMidExtras);
                    int sent=0,draws=0;
                    for(int f=0;f<8;f++){
                        world.TickStreamVisualFrame(home);yield return null;
                        sent=Mathf.Max(sent,world.FocusRenderedInstances);draws=Mathf.Max(draws,world.FocusRenderedDraws);
                    }
                    Check(sent>0&&draws>0,label+"real instanced submissions after camera frustum culling: instances="+sent+" batches="+draws);
                    bool pageReturned=false;
                    for(int cycle=0;cycle<6;cycle++){
                        Face(cycle%2==0?180:0);
                        for(int f=0;f<18;f++){
                            world.TickStreamVisualFrame(home);peakPool=Mathf.Max(peakPool,world.FocusPoolUsed);
                            balanced &= world.FocusPoolUsed>=0&&world.FocusPoolUsed<=world.FocusPoolCapacity;
                            yield return null;
                        }
                    }
                    Check(balanced&&peakPool>0,label+"rapid turns stay within fixed visual pool "+peakPool+"/"+world.FocusPoolCapacity);
                    Face(0);
                    for(int i=0;i<360 && ready;i++){
                        world.TickStreamVisualFrame(home);
                        if(world.FocusTryPage(page,out uint same,out int count)&&same==hash&&count==anchors){pageReturned=true;break;}
                        yield return null;
                    }
                    Check(pageReturned,label+"identical page and placements after view reversal");
                }
                Check(world.StreamPendingCount>=0 && world.StreamRetiringCount>=0 && world.StreamBudgetMs>0 &&
                      world.StreamWorkMs>=0 && !float.IsNaN(peakMs),
                      label+"real counters and wall-time budget; recorded peak stream ms="+peakMs);
                var pixels=new Color32[21*21];var planes=new Plane[6];GeometryUtility.CalculateFrustumPlanes(eye,planes);
                int seen=world.SampleStreamMap(pixels,21,planes);
                Check(seen>0&&seen<=world.StreamChunkCount&&pixels[10*21+10].a==255,label+"debug map samples active camera frustum "+seen+"/"+world.StreamChunkCount);
                // Only count the warmed, isolated forward-facing visual service on this thread;
                // frame rendering/editor GC, asset loading and initial chunk creation are separate.
                long allocation=0,highest=0;
                for(int f=0;f<36;f++){
                    yield return null;
                    long b=GC.GetAllocatedBytesForCurrentThread();world.TickStreamVisualFrame(home);
                    long delta=GC.GetAllocatedBytesForCurrentThread()-b;
                    if(f>=12){allocation+=delta;highest=Math.Max(highest,delta);}
                }
                Check(allocation==0,label+"24 steady visual ticks: managed allocations="+allocation+" B, max/tick="+highest);
                RunCommand("streamdebug on");Check(StreamOverlayEnabled,label+"console enables overlay");
                RunCommand("streamdebug status");RunCommand("streamdebug off");
                Check(!StreamOverlayEnabled&&!StreamSweepActive,label+"debug off and no global asset sweep during expedition");
                Check(StreamIdlePolicy.Eligible(false,true,false,false,false) && !StreamIdlePolicy.Eligible(true,true,false,false,false) &&
                      !StreamIdlePolicy.Eligible(false,true,true,false,false) && !StreamIdlePolicy.Eligible(false,true,false,true,false) &&
                      !StreamIdlePolicy.Eligible(false,true,false,false,true),label+"asset sweep is blocked by live world/network/audio/test");
                var edge=home+Vector3.right*(7*span);
                world.LoadAround(edge,false);
                Check(!world.StreamHasChunk(at)&&!world.HasGround(at),label+"no timed rear cache after leaving range");
                var far=home+new Vector3(17*span,0,13*span);far.y=world.Height(far.x,far.z)+.35f;
                Teleport(far,25);world.LoadAround(far,true);Physics.SyncTransforms();
                var fcell=world.Coordinate(far);
                Check(CompleteRing(fcell,1)&&!world.StreamHasChunk(at)&&ColliderAt(fcell),
                      label+"warp rebuilds destination colliders immediately and retires old cells");
                if(ready&&authored)
                {
                    Check(CountGrass(out _)==0,label+"previous authored vegetation page evicted on warp");
                    Teleport(home,0);world.LoadAround(home,true);
                    for(int i=0;i<100&&CountGrass(out _)==0;i++)
                    {
                        world.TickStreamVisualFrame(home);
                        yield return null;
                    }
                    Check(CountGrass(out uint recreated)==anchors&&recreated==hash,
                        label+"authored placement fingerprint matches after native unload and return");
                }
                else if(ready){
                    // The focused cell must be evicted with its retired source chunk before
                    // asking for a second copy: otherwise an unchanged hash only proves cache reuse.
                    for(int i=0;i<60&&world.FocusTryPage(page,out _,out _);i++){world.TickStreamVisualFrame(far);yield return null;}
                    Check(!world.FocusTryPage(page,out _,out _),label+"warp releases previous visual page");
                    Teleport(home,0);world.LoadAround(home,true);Physics.SyncTransforms();
                    bool regenerated=false;
                    for(int i=0;i<540;i++){
                        if(i%12==0)world.LoadAround(home,false);else world.TickStreamVisualFrame(home);
                        if(world.FocusTryPage(page,out uint recreated,out int count)&&recreated==hash&&count==anchors){regenerated=true;break;}
                        yield return null;
                    }
                    Check(regenerated,label+"seeded page fingerprint agrees after actual unload and return");
                }
                Face(0);
                for(int i=0;i<24;i++){yield return null;world.LoadAround(home,false);}
                int beforeRoom=world.StreamChunkCount;
                MoveTo(Location.Maze,"stream-room");
                Face(0);
                for(int i=0;i<10;i++){yield return null;interior.Tick(PlayerPosition,false,true);}
                Transform Adjacent(int direction)
                {
                    Vector3 target=interior.Entrance+Vector3.forward*(direction*WorldLayout.StoreTileSize);
                    foreach(Transform child in interior.Structure)
                        if(child.gameObject.activeSelf && (child.position-target).sqrMagnitude<.1f)return child;
                    return null;
                }
                var ahead=Adjacent(1);
                var behind=Adjacent(-1);
                Check(world.StreamChunkCount<beforeRoom && ahead && behind &&
                    ahead.GetComponentInChildren<Renderer>() && behind.GetComponentInChildren<Renderer>(),
                    label+"maze entry releases outdoor sectors and prewarms full geometry both directions");
                Face(180);
                yield return null;interior.Tick(PlayerPosition,false,true);
                Check(ahead && behind && Adjacent(1)==ahead && Adjacent(-1)==behind &&
                    ahead.GetComponentInChildren<Renderer>() && behind.GetComponentInChildren<Renderer>(),
                    label+"first reversed room frame retains original walls, meshes and lights");
                Leave();
                world.LoadAround(PlayerPosition,false);Physics.SyncTransforms();
                Check(!Indoor && ColliderAt(at),label+"exit restores exterior ground at the doorway");
            }
            finally
            {
                landscapeRun=oldRun;if(started)BackToTitle();SaveDisk.SlotTestDirectory=before;
            }
            yield return VerifyRangeStreaming();
        }
    }
}
