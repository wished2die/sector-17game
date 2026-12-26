using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        /// <summary>The gameplay eye, not a minimap, CCTV or inventory camera.</summary>
        internal Camera StreamCamera => eye;
    }

    /// <summary>Allocation-free priority policy for procedural sectors. A cell is 48 m wide.</summary>
    internal static class ViewSectorPolicy
    {
        internal const int SafetyRings=2, OuterRings=6, CacheRings=7;
        internal const float RearCacheSeconds=2.5f;
        internal const int MaxExtraCells=24;
        internal static int Ring(Vector2Int a,Vector2Int b) => Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y));

        /// <summary>Smaller scores move first. Near gameplay is unconditional and cannot be starved by the camera.</summary>
        internal static float Priority(int ring,float distanceInCells,float aimDot,float coneDot)
        {
            if(ring<=SafetyRings) return ring*10f+distanceInCells;
            return 100f+distanceInCells+(aimDot<coneDot?15f:0f)+(1f-aimDot)*2.5f;
        }
    }

    internal sealed partial class ZoneWorld
    {
        const int HorizonPass=1, CityPass=2, CoverPass=4, CanopyPass=8;
        int visualPasses,passCursor,missingSectors;
        Vector2 flatAim=Vector2.up,leadAim=Vector2.up;
        int headingFrame=-1;
        float turnLead;
        float halfCos=.5f,nextCanopyPass;
        static readonly ProfilerMarker StreamMarker=new ProfilerMarker("Sector17.Stream.Tick");
        static readonly ProfilerMarker BuildMarker=new ProfilerMarker("Sector17.Stream.BuildSector");
        static readonly ProfilerMarker VisualMarker=new ProfilerMarker("Sector17.Stream.VisualPass");
        static readonly double TickMs=1000.0/Stopwatch.Frequency;

        /// <summary>World position and 3D gaze of the most recently sampled exterior camera.</summary>
        internal Vector3 StreamPosition {get; private set;}
        internal Vector3 StreamDirection {get; private set;}=Vector3.forward;
        internal float StreamHalfAngle {get; private set;}=60;
        internal float StreamSafetyRadius => ViewSectorPolicy.SafetyRings*Size;
        internal float StreamOuterRadius => ViewSectorPolicy.OuterRings*Size;
        internal int StreamChunkCount => chunks.Count;
        internal int StreamCacheCount {get; private set;}
        internal int StreamPendingCount => missingSectors+((visualPasses&1)!=0?1:0)+((visualPasses&2)!=0?1:0)+((visualPasses&4)!=0?1:0)+((visualPasses&8)!=0?1:0);
        /// <summary>Measured last tick and soft optional-work budget, in milliseconds (not frame time).</summary>
        internal float StreamWorkMs {get; private set;}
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
            // LoadAround may prewarm a teleport destination BEFORE the player camera moves there.
            // Keep sector distances anchored to the requested point, but take heading/FOV from the real eye.
            if(streamFrame!=Time.frameCount){streamFrame=Time.frameCount;spentBeforeTick=0;}
            StreamPosition=player;
            var camera=game.StreamCamera;
            if(camera)
            {
                StreamDirection=camera.transform.forward;
                var azimuth=new Vector2(StreamDirection.x,StreamDirection.z);
                if(azimuth.sqrMagnitude>.015f){
                    var next=azimuth.normalized;
                    if(headingFrame!=Time.frameCount){
                        float step=Vector2.SignedAngle(flatAim,next);
                        float elapsed=Mathf.Max(.005f,Time.unscaledDeltaTime);
                        // A snap turn or teleport invalidates the velocity estimate.
                        float target=headingFrame+1==Time.frameCount&&Mathf.Abs(step)<35f?
                            Mathf.Clamp(.16f*step/elapsed,-26f,26f):0;
                        turnLead=target==0?0:Mathf.Lerp(turnLead,target,1-Mathf.Exp(-elapsed*16));
                        headingFrame=Time.frameCount;
                    }
                    flatAim=next;
                    float a=turnLead*Mathf.Deg2Rad;
                    leadAim=next*Mathf.Cos(a)+new Vector2(-next.y,next.x)*Mathf.Sin(a);
                }
                float hfov=Mathf.Atan(Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)*Mathf.Max(.1f,camera.aspect))*Mathf.Rad2Deg;
                StreamHalfAngle=Mathf.Clamp(hfov+12f,46f,83f);
                halfCos=Mathf.Cos(StreamHalfAngle*Mathf.Deg2Rad);
            }
            float dt=Time.unscaledDeltaTime;
            StreamBudgetMs=dt>.028f?.8f:dt>.020f?1.3f:2f;
        }
        float Elapsed(long start) => spentBeforeTick+(float)((Stopwatch.GetTimestamp()-start)*TickMs);

        /// <summary>Select one best missing procedural sector, without sorting, delegates or a mutable heap.</summary>
        bool NextStreamSector(float now,out Vector2Int selected,out int selectedRing)
        {
            selected=default;selectedRing=0;float best=float.PositiveInfinity;int pending=0;
            const int r=ViewSectorPolicy.OuterRings;
            for(int dz=-r;dz<=r;dz++)for(int dx=-r;dx<=r;dx++)
            {
                var cell=new Vector2Int(current.x+dx,current.y+dz);
                if(!AllowsExteriorCell(cell)||chunks.ContainsKey(cell))continue;
                pending++;
                int ring=Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz));
                if(ring>ViewSectorPolicy.SafetyRings && now<nextFarDetailBuild)continue;
                float x=(cell.x+.5f)-StreamPosition.x/Size,z=(cell.y+.5f)-StreamPosition.z/Size;
                float dist=Mathf.Sqrt(x*x+z*z),dot=dist>.001f?(x*flatAim.x+z*flatAim.y)/dist:1f;
                float score=ViewSectorPolicy.Priority(ring,dist,dot,halfCos);
                if(ring>ViewSectorPolicy.SafetyRings && dot<halfCos && dist>.001f){
                    float predicted=(x*leadAim.x+z*leadAim.y)/dist;
                    if(predicted>=halfCos)score-=9f; // after visible, before rear cache
                }
                if(score>=best)continue;
                best=score;selected=cell;selectedRing=ring;
            }
            missingSectors=pending;
            return best<float.PositiveInfinity;
        }

        void BuildStreamSector(Vector2Int key)
        {
            if(!AllowsExteriorCell(key))return;
            using(BuildMarker.Auto())Build(key);
            if(distantCanopy.TryGetValue(key,out var proxy) && proxy)proxy.gameObject.SetActive(false);
            if(missingSectors>0)missingSectors--;
        }

        /// <summary>Only distance retires mixed gameplay sectors. Looking away never removes a live actor or collider.</summary>
        void RetireStreamSectors(bool immediate,float now)
        {
            unload.Clear();int cached=0;
            foreach(var pair in chunks)
            {
                int ring=ViewSectorPolicy.Ring(current,pair.Key);
                var tile=pair.Value;
                if(!AllowsExteriorCell(pair.Key)){unload.Add(pair.Key);continue;}
                if(ring<=ViewSectorPolicy.OuterRings){tile.StreamUntil=0;continue;}
                if(!immediate && ring<=ViewSectorPolicy.CacheRings && cached<ViewSectorPolicy.MaxExtraCells)
                {
                    if(tile.StreamUntil<=0)tile.StreamUntil=now+ViewSectorPolicy.RearCacheSeconds;
                    if(now<tile.StreamUntil){cached++;continue;}
                }
                unload.Add(pair.Key);
            }
            StreamCacheCount=cached;
            int n=immediate?unload.Count:Mathf.Min(2,unload.Count);
            for(int i=0;i<n;i++)RetireStreamCell(unload[i]);
        }

        /// <summary>Release all visuals and runtime-generated terrain data, including network camp invalidation.</summary>
        void RetireStreamCell(Vector2Int key)
        {
            if(!chunks.TryGetValue(key,out var chunk))return;
            ReleaseFocusTile(key);
            chunks.Remove(key);
            fieldPlots.Remove(key);
            chunk.Root.gameObject.SetActive(false);Object.Destroy(chunk.Root.gameObject);
            Object.Destroy(chunk.Mesh);
            if(chunk.Surface) Object.Destroy(chunk.Surface.terrainData);
            if(chunk.Cover)Object.Destroy(chunk.Cover);
            if(chunk.Water)Object.Destroy(chunk.Water);if(chunk.Track)Object.Destroy(chunk.Track);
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
            if(!immediate)DrainVisualPass(start);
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

        /// <summary>Cheap camera update between the lower-frequency gameplay streaming ticks.</summary>
        internal void TickStreamVisualFrame(Vector3 position)
        {
            if(!AllowsExteriorPoint(position))return;
            using(StreamMarker.Auto())
            {
                long start=Stopwatch.GetTimestamp();
                SampleStreamingView(position);
                FinishVisualTick(start,false);
            }
        }

        /// <summary>Build the physical safety neighbourhood immediately on teleport; ordinary travel is staggered.</summary>
        void TickSectorStream(Vector3 position,bool immediate)
        {
            // A rejected warp must not evict the real collision neighbourhood.
            if(!AllowsExteriorPoint(position))return;
            using(StreamMarker.Auto())
            {
                long start=Stopwatch.GetTimestamp();float now=Time.realtimeSinceStartup;
                SampleStreamingView(position);var before=current;
                current=Coordinate(WorldBounds.Enabled(WorldLayoutVersion)?WorldBounds.Clamp(position,.01f):position);
                if(MetroWalkable)RefreshMetroTube(position);
                RefreshVehicles(position);
                if(immediate)
                {
                    // Preserve historical centre-first, centre then ring-1 order used by saves/tests.
                    for(int ring=0;ring<=1;ring++)for(int z=-ring;z<=ring;z++)for(int x=-ring;x<=ring;x++)
                    {
                        if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                        var k=current+new Vector2Int(x,z);if(!chunks.ContainsKey(k))BuildStreamSector(k);
                    }
                    RetireStreamSectors(true,now);
                    DressNearby(true);if(before!=current)SetGrassVisibility();
                    UpdateDistantRelief(current);if(TerrainVersion>=3)UpdateFarUrban(current);
                    visualPasses=0;
                }
                else
                {
                    RetireStreamSectors(false,now);
                    // Do not defer safety ring behind decoration or GPU load.
                    if(NextStreamSector(now,out var k,out int ring) &&
                       (ring<=ViewSectorPolicy.SafetyRings || Elapsed(start)<StreamBudgetMs))
                    {
                        BuildStreamSector(k);
                        if(ring>ViewSectorPolicy.SafetyRings)
                            nextFarDetailBuild=Time.realtimeSinceStartup+(StreamDirectionScore(k)>=halfCos?.40f:.75f);
                    }
                    if(before!=current)SetGrassVisibility();
                    visualPasses|=HorizonPass|CoverPass;
                    if(TerrainVersion>=3)visualPasses|=CityPass;
                    if(chunks.Count>12 && TerrainVersion>=2)visualPasses|=CanopyPass;
                }
                FinishVisualTick(start,immediate);
            }
        }
    }
}
