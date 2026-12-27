using System.Diagnostics;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        /// <summary>The gameplay eye, not a minimap, CCTV or inventory camera.</summary>
        internal Camera StreamCamera => eye;
        internal bool HoldsResearchRoom(Transform sector) => openedBlock && openedBlock.transform.IsChildOf(sector);
    }

    /// <summary>Allocation-free priority policy for procedural sectors. A cell is 48 m wide.</summary>
    internal static class ViewSectorPolicy
    {
        internal const int OuterRings=6;
        internal const int CacheRings=OuterRings; // coverage limit used by distant LOD and world checks
        internal static int Ring(Vector2Int a,Vector2Int b) => Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y));
    }

    internal sealed partial class ZoneWorld
    {
        const int HorizonPass=1, CityPass=2, CoverPass=4, CanopyPass=8;
        int visualPasses,passCursor,missingSectors;
        SectorRingCompletion completedSectorRing;
        Vector2 flatAim=Vector2.up;
        Vector3 streamFeet;
        readonly StreamingView view = new();
        readonly Dictionary<Vector2Int,Bounds> streamBounds = new(256);
        readonly Queue<Chunk> retired = new(64);
        float nextCanopyPass;
        int buildFrame=-1,releaseFrame=-1;
        static readonly ProfilerMarker StreamMarker=new ProfilerMarker("Sector17.Stream.Tick");
        static readonly ProfilerMarker BuildMarker=new ProfilerMarker("Sector17.Stream.BuildSector");
        static readonly ProfilerMarker VisualMarker=new ProfilerMarker("Sector17.Stream.VisualPass");
        static readonly double TickMs=1000.0/Stopwatch.Frequency;

        /// <summary>World position and 3D gaze of the most recently sampled exterior camera.</summary>
        internal Vector3 StreamPosition {get; private set;}
        internal Vector3 StreamDirection {get; private set;}=Vector3.forward;
        internal float StreamHalfAngle {get; private set;}=60;
        internal float StreamSafetyRadius => Size;
        internal float StreamOuterRadius => ViewSectorPolicy.OuterRings*Size;
        internal int StreamChunkCount => chunks.Count;
        internal int StreamRetiringCount => retired.Count;
        internal int StreamPendingCount => missingSectors+((visualPasses&1)!=0?1:0)+((visualPasses&2)!=0?1:0)+((visualPasses&4)!=0?1:0)+((visualPasses&8)!=0?1:0);
        /// <summary>Measured last tick and soft optional-work budget, in milliseconds (not frame time).</summary>
        internal float StreamWorkMs {get; private set;}
        // Frame diagnostics: 1 horizon, 2 city, 4 cover, 8 canopy, 16 sector, 32 support, 64 release.
        internal int LastStreamActivity {get; private set;}
        internal float StreamBudgetMs {get; private set;}=2f;
        internal int StreamBudgetOverruns {get; private set;}
        internal float StreamPeakMs {get; private set;}
        float windowPeak,nextPeakSample,spentBeforeTick;
        int streamFrame=-1;
        internal bool StreamHasChunk(Vector2Int cell) => chunks.ContainsKey(cell);

        /// <summary>Horizontal alignment in [-1,1]; overhead views retain the last stable heading.</summary>
        internal float StreamDirectionScore(Vector2Int cell)
        {
            float x=(cell.x+.5f)*Size-StreamPosition.x,z=(cell.y+.5f)*Size-StreamPosition.z;
            float sq=x*x+z*z;
            return sq>.001f?(x*flatAim.x+z*flatAim.y)/Mathf.Sqrt(sq):1f;
        }

        // Separate optional visual module: no dependencies on saves, terrain, AI or colliders.
        partial void TickFocusVisuals(Vector3 position,Vector3 forward,float remainingMs,bool immediate);
        partial void ReleaseFocusTile(Vector2Int cell);
        partial void DisposeFocusVisuals();

        void SampleStreamingView(Vector3 player)
        {
            if(streamFrame!=Time.frameCount){streamFrame=Time.frameCount;spentBeforeTick=0;LastStreamActivity=0;}
            streamFeet=player;
            var camera=game.StreamCamera;
            // A teleport probe can precede movement of the pawn. Translate the frustum
            // with the requested anchor, retaining the actual camera's height and pitch.
            Vector3 offset=player-game.PlayerPosition;
            view.Capture(camera,offset);
            StreamPosition=camera?camera.transform.position+offset:player;
            if(camera)
            {
                StreamDirection=camera.transform.forward;
                var azimuth=new Vector2(StreamDirection.x,StreamDirection.z);
                if(azimuth.sqrMagnitude>.0001f)flatAim=azimuth.normalized;
                StreamHalfAngle=Mathf.Atan(Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)*camera.aspect)*Mathf.Rad2Deg;
            }
            float dt=Time.unscaledDeltaTime;
            StreamBudgetMs=dt>.028f?.8f:dt>.020f?1.3f:2f;
        }
        float Elapsed(long start) => spentBeforeTick+(float)((Stopwatch.GetTimestamp()-start)*TickMs);

        bool VisibleCell(Vector2Int cell,float range)
        {
            if(!AllowsExteriorCell(cell))return false;
            if(!streamBounds.TryGetValue(cell,out var bounds))
            {
                // A conservative first test costs no terrain generation. Cache the
                // height estimate, then use measured relief after first construction.
                float x=(cell.x+.5f)*Size,z=(cell.y+.5f)*Size;
                bounds=new Bounds(new Vector3(x,240,z),new Vector3(Size,1024,Size));
                if(!view.Includes(bounds,range))return false;
                bounds=new Bounds(new Vector3(x,Height(x,z)+12,z),new Vector3(Size,96,Size));
                streamBounds[cell]=bounds;
            }
            return view.Includes(bounds,range);
        }

        bool NextStreamSector(out Vector2Int selected)
        {
            selected=default;
            // A completed ring at the same center cannot gain missing cells without retirement.
            if(completedSectorRing.IsComplete(current.x,current.y)){missingSectors=0;return false;}
            float best=float.PositiveInfinity;int pending=0;
            const int r=ViewSectorPolicy.OuterRings;
            for(int dz=-r;dz<=r;dz++)for(int dx=-r;dx<=r;dx++)
            {
                var cell=current+new Vector2Int(dx,dz);
                if(chunks.ContainsKey(cell)||!AllowsExteriorCell(cell))continue;
                pending++;
                float score=GroundDistanceSquared(cell)+(1f-StreamDirectionScore(cell))*Size*Size*.25f;
                // Preserve the complete previously authored 6-ring neighbourhood.
                // View direction changes priority only, never contribution lifetime.
                int ring=ViewSectorPolicy.Ring(cell,current);
                if(ring>1&&!VisibleCell(cell,StreamOuterRadius))score+=Size*Size*100f;
                if(ring<=1)score-=Size*Size*200f;
                if(cell==current)score=float.MinValue;
                if(score>=best)continue;
                best=score;selected=cell;
            }
            missingSectors=pending;
            if(pending==0)completedSectorRing.MarkComplete(current.x,current.y);
            return pending>0;
        }

        void BuildStreamSector(Vector2Int key)
        {
            if(!AllowsExteriorCell(key)||chunks.ContainsKey(key))return;
            DropGuard(key);
            LastStreamActivity|=16;
            using(BuildMarker.Auto())Build(key);
            streamBounds[key]=StreamCellBounds(chunks[key]);
            if(missingSectors>0)missingSectors--;
            urbanFarLoaded=-1;
            visualPasses|=HorizonPass|CoverPass;
        }

        // Remove ownership and disable obsolete objects immediately. Destruction of
        // their potentially large native hierarchies is spread over subsequent frames.
        void RetireStreamSectors()
        {
            unload.Clear();
            foreach(var pair in chunks)
            {
                if(root.gameObject.activeSelf && AllowsExteriorCell(pair.Key) &&
                    ViewSectorPolicy.Ring(current,pair.Key)<=ViewSectorPolicy.OuterRings)continue;
                if(game.HoldsResearchRoom(pair.Value.Root))continue;
                // Keep a currently occupied seam (door, bridge, hazard or vehicle)
                // until the capsule has cleared it. Never request an unseen neighbour.
                if(GroundDistanceSquared(pair.Key)<=4 && StreamCellBounds(pair.Value).SqrDistance(streamFeet)<=9)continue;
                unload.Add(pair.Key);
            }
            if(unload.Count!=0)LastStreamActivity|=64;
            foreach(var key in unload)ReleaseSectorVisuals(key);
            DrainRetired();
        }

        internal void ReleaseSectorVisuals(Vector2Int key)
        {
            if(!chunks.TryGetValue(key,out var tile))return;
            RetireStreamCell(key);
            if(ViewSectorPolicy.Ring(current,key)>1)return;
            // Transfer just the collision mesh. Do not resample 1089 heights on a turn.
            AttachGuard(key,tile.Root.position,tile.Mesh);
            tile.Mesh=null;
        }

        internal void DrainRetired()
        {
            if(releaseFrame==Time.frameCount)return;
            releaseFrame=Time.frameCount;
            for(int n=0;n<3 && retired.Count>0;n++)ReleaseChunk(retired.Dequeue());
        }

        void RetireStreamCell(Vector2Int key)
        {
            DropGuard(key);
            if(!chunks.TryGetValue(key,out var chunk))return;
            ReleaseFocusTile(key);
            chunks.Remove(key);
            completedSectorRing.Invalidate();
            groundRingComplete=false;
            fieldPlots.Remove(key);
            canopyPlans.Remove(key);
            chunk.Root.gameObject.SetActive(false);
            retired.Enqueue(chunk);
            urbanFarLoaded=-1;
            visualPasses|=HorizonPass;
        }

        static void ReleaseChunk(Chunk chunk)
        {
            if(chunk.Root)Object.Destroy(chunk.Root.gameObject);
            if(chunk.Mesh)Object.Destroy(chunk.Mesh);
            if(chunk.Surface)Object.Destroy(chunk.Surface.terrainData);
            if(chunk.Cover)Object.Destroy(chunk.Cover);
            if(chunk.Water)Object.Destroy(chunk.Water);
            if(chunk.Track)Object.Destroy(chunk.Track);
            if(chunk.UrbanPavement)Object.Destroy(chunk.UrbanPavement);
            if(chunk.RegionalPavement)Object.Destroy(chunk.RegionalPavement);
        }

        // Coalesced round-robin: one existing *atomic* engine operation per pass. Do not start
        // another if the previous one consumed the budget. The profiler reports real overshoots.
        void DrainVisualPass(long start)
        {
            if(visualPasses==0||Elapsed(start)>=StreamBudgetMs*.75f)return;
            using(VisualMarker.Auto())
            for(int attempt=0;attempt<4;attempt++)
            {
                int bit=1<<passCursor;passCursor=(passCursor+1)&3;
                if((visualPasses&bit)==0)continue;
                // Distant silhouettes can lag a fraction of a second; avoid rebuilding them every service tick.
                if(bit==CanopyPass && Time.realtimeSinceStartup<nextCanopyPass)continue;
                LastStreamActivity|=bit;
                visualPasses&=~bit;
                if(bit==HorizonPass)UpdateDistantRelief(current);
                else if(bit==CityPass)UpdateFarUrban(current);
                else if(bit==CoverPass)DressNearby(false);
                else
                {
                    StreamDistantCanopy(current,TreeRange);
                    nextCanopyPass=Time.realtimeSinceStartup+.15f;
                }
                break;
            }
        }

        void FinishVisualTick(long start,bool immediate)
        {
            if(!immediate && buildFrame!=Time.frameCount)DrainVisualPass(start);
            TickFocusVisuals(StreamPosition,StreamDirection,immediate?0:Mathf.Max(0,StreamBudgetMs-Elapsed(start)),immediate);
            // A small one-time route budget prevents the long forest queue starving the panorama mask.
            if(!immediate && !VistaRoutesReady && Elapsed(start)<StreamBudgetMs-.08f)TickVistaRoutes(Mathf.Min(.50f,StreamBudgetMs-Elapsed(start)));
            TickVistaCanopy(Mathf.Max(0,StreamBudgetMs-Elapsed(start)),immediate);
            StreamWorkMs=Elapsed(start);spentBeforeTick=StreamWorkMs;
            if(!immediate)
            {
                if(StreamWorkMs>StreamBudgetMs)StreamBudgetOverruns++;
                windowPeak=Mathf.Max(windowPeak,StreamWorkMs);
                if(Time.unscaledTime>=nextPeakSample)
                {StreamPeakMs=windowPeak;windowPeak=0;nextPeakSample=Time.unscaledTime+1f;}
            }
        }

        internal void TickStreamVisualFrame(Vector3 position) => TickSectorStream(position,false,false);

        void TickSectorStream(Vector3 position,bool immediate,bool service=true)
        {
            if(!AllowsExteriorPoint(position))return;
            using(StreamMarker.Auto())
            {
                long start=Stopwatch.GetTimestamp();
                SampleStreamingView(position);
                var before=current;
                current=Coordinate(WorldBounds.Enabled(WorldLayoutVersion)?WorldBounds.Clamp(position,.01f):position);
                if(before!=current && streamBounds.Count>500)streamBounds.Clear();
                if(service)
                {
                    if(MetroWalkable)RefreshMetroTube(position);
                    RefreshVehicles(position);
                    visualPasses|=HorizonPass|CoverPass;
                    if(TerrainVersion>=3)visualPasses|=CityPass;
                    if(TerrainVersion>=2)visualPasses|=CanopyPass;
                }
                RetireStreamSectors();
                RetireDistantCanopy(current,TreeRange);
                RetireDistricts();
                if(immediate)
                {
                    // Only the destination itself needs immediate interactions. The
                    // neighbouring spawn probes use colliders without rendering assets.
                    // Full close-neighbour meshes were synchronous in 0.091. They provide
                    // immediate collision and occlusion on the first turn after spawn.
                    for(int ring=0;ring<=1;ring++)for(int dz=-ring;dz<=ring;dz++)for(int dx=-ring;dx<=ring;dx++){
                        if(Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz))!=ring)continue;
                        BuildStreamSector(current+new Vector2Int(dx,dz));
                    }
                    ServiceGround(true);
                    UpdateDistantRelief(current);
                    visualPasses&=~HorizonPass;
                }
                else
                {
                    ServiceGround(false);
                    if(buildFrame!=Time.frameCount)
                    {
                        // The occupied visible cell has absolute priority. Don't scan 169 candidates just
                        // to reject all optional work on a frame already spent on ground/retirement.
                        if(!chunks.ContainsKey(current) && AllowsExteriorCell(current))
                        {
                            buildFrame=Time.frameCount;
                            BuildStreamSector(current);
                        }
                        else if(service && Elapsed(start)<StreamBudgetMs && NextStreamSector(out var key) &&
                                Elapsed(start)<StreamBudgetMs)
                        {
                            buildFrame=Time.frameCount;
                            BuildStreamSector(key);
                        }
                    }
                }
                if(before!=current)SetGrassVisibility();
                StreamCrowns(start);
                FinishVisualTick(start,immediate);
            }
        }
    }
}
