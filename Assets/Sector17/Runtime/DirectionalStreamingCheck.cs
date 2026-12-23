using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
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
                        if(!world.StreamHasChunk(center+new Vector2Int(x,z)))return false;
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
                Face(0);
                world.LoadAround(home,true);Physics.SyncTransforms();
                Check(CompleteRing(at,1)&&ColliderAt(at),label+"cold load: 3x3 collision safety ring and live ground");
                var quest=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i && i.enabled &&
                    (i.Kind==ActionKind.Station||i.Kind==ActionKind.Enter||i.Kind==ActionKind.Dispatch)&&Vector3.Distance(i.transform.position,home)<80);
                for(int step=0;step<24&&!CompleteRing(at,2);step++){world.LoadAround(home,false);yield return null;}
                Check(CompleteRing(at,2),label+"near 5x5 ring becomes gameplay-ready in all directions");
                var front=at+Vector2Int.up*3;var rear=at+Vector2Int.down*3;
                yield return null;world.TickStreamVisualFrame(home);float forwardDiff=world.StreamDirectionScore(front)-world.StreamDirectionScore(rear);
                Face(180);yield return null;world.TickStreamVisualFrame(home);float rearDiff=world.StreamDirectionScore(front)-world.StreamDirectionScore(rear);
                Check(Vector3.Dot(world.StreamDirection,Vector3.back)>.9f && forwardDiff*rearDiff<0,label+"real camera reversal swaps priority at equal distance");
                Physics.SyncTransforms();
                Check(CompleteRing(at,2)&&ColliderAt(at+Vector2Int.up)&&quest && quest.isActiveAndEnabled,
                    label+"turn preserves nearby ground behind camera and the same interaction instance");
                Face(0);yield return null;world.TickStreamVisualFrame(home);
                Vector2Int page=default; uint hash=0;int anchors=0,peakPool=0;bool ready=false,balanced=true;
                float peakMs=0;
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
                Check(world.StreamPendingCount>=0 && world.StreamCacheCount>=0 && world.StreamBudgetMs>0 &&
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
                Check(world.StreamHasChunk(at)&&world.StreamCacheCount>0,label+"leaving ring: old center retained by rear cache");
                // Enforce the unscaled-time TTL on the real scheduler while keeping the camera
                // and player stationary. Retiring is throttled, so allow several ordinary ticks.
                float until=Time.realtimeSinceStartup+2.85f;
                while(Time.realtimeSinceStartup<until){world.LoadAround(edge,false);yield return null;}
                for(int i=0;i<32&&world.StreamHasChunk(at);i++){world.LoadAround(edge,false);yield return null;}
                Check(!world.StreamHasChunk(at),label+"expired rear cache entry retires without indefinite retention");
                var far=home+new Vector3(17*span,0,13*span);far.y=world.Height(far.x,far.z)+.35f;
                Teleport(far,25);world.LoadAround(far,true);Physics.SyncTransforms();
                var fcell=world.Coordinate(far);
                Check(CompleteRing(fcell,1)&&!world.StreamHasChunk(at)&&ColliderAt(fcell),
                      label+"warp rebuilds destination colliders immediately and retires old cells");
                if(ready){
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
            }
            finally
            {
                landscapeRun=oldRun;if(started)BackToTitle();SaveDisk.SlotTestDirectory=before;
            }
        }
    }
}
