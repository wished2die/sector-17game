using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal const int VistaCanopyMaxPageSize=192;
        internal const int VistaCanopyCapacity=224;
        const int VistaPageSize=VistaCanopyMaxPageSize;
        const int VistaCells=VistaPageSize/Size;
        const int VistaMaxPlan=1369;
        const float VistaRetain=6f;
        static readonly ProfilerMarker VistaCanopyMarker=new ProfilerMarker("Sector17.Stream.FarCanopy");
        VistaCanopyField farVista;

        /// <summary>Visual-only pooled distant forest; counts exclude ordinary physical chunks.</summary>
        internal int VistaCanopyPages => farVista?.Pages??0;
        internal int VistaCanopyTrees => farVista?.Trees??0;
        internal int VistaCanopyResident => farVista?.Resident??0;
        internal int VistaCanopyFarTrees => farVista?.FarTrees??0;
        internal float VistaCanopyRange => farVista?.Range??0;
        internal bool VistaCanopyTryPage(Vector2Int page,out uint fingerprint,out int trees)
        {
            fingerprint=0;trees=0;
            return farVista!=null&&farVista.TryPage(page,out fingerprint,out trees);
        }
        internal bool VistaCanopyTryAnyPage(out Vector2Int page,out uint fingerprint,out int trees)
        {
            page=default;fingerprint=0;trees=0;
            return farVista!=null&&farVista.TryAnyPage(out page,out fingerprint,out trees);
        }

        /// <summary>Advance the visual page queue within the residual frame budget. No gameplay tile is requested.</summary>
        internal void TickVistaCanopy(float remainingMs,bool immediate)
        {
            if(TerrainVersion<2 || vistaMesh==null)return;
            if(farVista==null)
            {
                if(immediate||remainingMs<.12f)return;
                farVista=new VistaCanopyField(this);
            }
            using(VistaCanopyMarker.Auto())farVista.Tick(remainingMs,immediate);
        }
        void DisposeVistaCanopy(){farVista?.Dispose();farVista=null;}

        // Same snapped grid as UpdateDistantRelief. The horizon is tessellated at varying
        // strides, so using detailed ground samples here would bury or float distant trees.
        void VistaGridAt(Vector2 point,Vector2Int anchor,out int x0,out int z0,out int x1,out int z1,out int step,out bool stitch)
        {
            float gx=point.x/HorizonUnit,gz=point.y/HorizonUnit;
            int cx=anchor.x*8+4,cz=anchor.y*8+4;
            int left=cx-20,bottom=cz-20,right=cx+20,top=cz+20;
            if(gx>=left&&gx<=right&&gz>=bottom&&gz<=top)
            {x0=left;z0=bottom;x1=right;z1=top;step=1;stitch=false;return;}
            int last=TerrainVersion>=3?1024:128;
            for(step=1;step<=last;step*=2)
            {
                int half=step==1?26:step<=16?16:step==last?16:12;
                int snap=step*2;
                left=Mathf.RoundToInt(cx/(float)snap)*snap-half*step;
                bottom=Mathf.RoundToInt(cz/(float)snap)*snap-half*step;
                right=left+2*half*step;top=bottom+2*half*step;
                if(gx>=left&&gx<=right&&gz>=bottom&&gz<=top)break;
            }
            step=Mathf.Min(step,last);
            x0=left;z0=bottom;x1=right;z1=top;stitch=step!=last;
        }
        float VistaVertexHeight(int x,int z,int step,int x0,int z0,int x1,int z1,bool stitch)
        {
            if(stitch&&(x==x0||x==x1)&&(z&step)!=0)
                return (PanoramaPoint(x,z-step).x+PanoramaPoint(x,z+step).x)*.5f;
            if(stitch&&(z==z0||z==z1)&&(x&step)!=0)
                return (PanoramaPoint(x-step,z).x+PanoramaPoint(x+step,z).x)*.5f;
            return PanoramaPoint(x,z).x;
        }
        /// <summary>Interpolated height of the actual rendered coarse panorama triangles.</summary>
        float VistaSurfaceHeight(Vector2 point,Vector2Int anchor)
        {
            VistaGridAt(point,anchor,out int x0,out int z0,out int x1,out int z1,out int stride,out bool stitch);
            float gx=point.x/HorizonUnit,gz=point.y/HorizonUnit;
            int x=Mathf.Clamp(Mathf.FloorToInt(gx/stride)*stride,x0,x1-stride);
            int z=Mathf.Clamp(Mathf.FloorToInt(gz/stride)*stride,z0,z1-stride);
            float u=Mathf.Clamp01((gx-x)/stride),v=Mathf.Clamp01((gz-z)/stride);
            float b=VistaVertexHeight(x+stride,z,stride,x0,z0,x1,z1,stitch);
            float c=VistaVertexHeight(x,z+stride,stride,x0,z0,x1,z1,stitch);
            return u+v<=1?VistaVertexHeight(x,z,stride,x0,z0,x1,z1,stitch)*(1-u-v)+b*u+c*v:
                VistaVertexHeight(x+stride,z+stride,stride,x0,z0,x1,z1,stitch)*(u+v-1)+b*(1-v)+c*(1-u);
        }

        sealed class VistaCanopyField
        {
            readonly ZoneWorld world;
            readonly DetailMesh batch=new DetailMesh();
            readonly Page[] slots=new Page[VistaCanopyCapacity];
            readonly Dictionary<Vector2Int,int> index=new Dictionary<Vector2Int,int>(VistaCanopyCapacity);
            readonly Candidate[] desired=new Candidate[VistaMaxPlan];
            readonly Queue<(GameObject node,Mesh mesh)> releases=new();
            int releaseFrame=-1;
            int build=-1,desiredCount,nextDesired,planSerial;
            float nextPlanAt;
            Vector2 previousAim;
            Vector2Int previousCell;
            Vector3 position;
            bool havePlan;
            internal int Pages{get;private set;}
            internal int Trees{get;private set;}
            internal int FarTrees{get;private set;}
            internal int Resident=>index.Count;
            internal float Range{get;private set;}

            sealed class Page
            {
                internal Vector2Int key,terrainAnchor;
                internal Mesh mesh;
                internal GameObject node;
                internal int mask,quality,cursor,trees,wanted;
                internal uint fingerprint;
                internal bool used,ready;
                internal float expires;
            }
            struct Candidate:IComparable<Candidate>
            {
                internal Vector2Int key;
                internal int mask,quality;
                internal float rank;
                public int CompareTo(Candidate b)=>rank.CompareTo(b.rank);
            }

            internal VistaCanopyField(ZoneWorld w)
            {
                world=w;
                for(int i=0;i<slots.Length;i++)slots[i]=new Page();
            }
            static Vector2 Origin(Vector2Int p)=>new Vector2(p.x*VistaPageSize,p.y*VistaPageSize);
            static Vector2 Center(Vector2Int p)=>Origin(p)+Vector2.one*(VistaPageSize*.5f);
            static Vector2Int PageAt(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x/VistaPageSize),Mathf.FloorToInt(p.z/VistaPageSize));
            static float Unit(uint bits)=>(bits&0x00ffffffu)*(1f/16777216f);
            static int Mask(Vector2Int page,Vector2Int cell,int cutoff)
            {
                int result=0;
                for(int z=0;z<VistaCells;z++)for(int x=0;x<VistaCells;x++)
                    if(ViewSectorPolicy.Ring(cell,new Vector2Int(page.x*VistaCells+x,page.y*VistaCells+z))>cutoff)
                        result|=1<<(z*VistaCells+x);
                return result;
            }
            float DistanceSquared(Vector2Int p)=> (Center(p)-new Vector2(position.x,position.z)).sqrMagnitude;
            float CurrentRange()
            {
                // Absolute elevation above lowland/water identifies a mountaintop even
                // when the character is standing on the ground, not using noclip.
                float elevation=position.y-SketchRegion.WaterLevel;
                float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(30,155,elevation));
                float quality=(TreeRange-3)/6f;
                return Mathf.Min(ViewRange,Mathf.Lerp(Mathf.Lerp(620,1050,quality),Mathf.Lerp(1600,2950,quality),high));
            }

            void Drop(int i)
            {
                var p=slots[i];
                if(!p.used)return;
                if(build==i){build=-1;batch.Clear();}
                index.Remove(p.key);
                if(p.node)
                {
                    p.node.SetActive(false);
                    releases.Enqueue((p.node,p.mesh));
                    p.node=null;p.mesh=null;
                }
                p.used=p.ready=false;p.trees=0;
            }
            void ClearForWarp()
            {
                for(int i=0;i<slots.Length;i++)Drop(i);
                desiredCount=nextDesired=0;havePlan=false;
                Pages=Trees=FarTrees=0;
            }
            int FreeSlot()
            {
                int victim=-1;float oldest=float.PositiveInfinity;
                for(int i=0;i<slots.Length;i++){
                    var p=slots[i];if(!p.used)return i;
                    if(i!=build&&p.wanted!=planSerial&&p.expires<oldest){oldest=p.expires;victim=i;}
                }
                if(victim>=0)Drop(victim);
                return victim;
            }

            bool Visible(Vector2Int key)
            {
                var point=Center(key);
                // Matches AddAnchor's waterline to 172 m planting band, including crowns.
                var bounds=new Bounds(new Vector3(point.x,94,point.y),new Vector3(VistaPageSize,236,VistaPageSize));
                return world.view.Includes(bounds,Range);
            }

            void ReleasePages(int limit)
            {
                while(limit-->0 && releases.Count!=0)
                {
                    var pair=releases.Dequeue();
                    Object.Destroy(pair.node);
                    Object.Destroy(pair.mesh);
                }
            }

            void Count()
            {
                int pages=0,trees=0,far=0;
                for(int i=0;i<slots.Length;i++)
                {
                    var p=slots[i];
                    if(!p.used||!p.ready||p.trees==0)continue;
                    pages++;trees+=p.trees;
                    if(DistanceSquared(p.key)>=800f*800f)far+=p.trees;
                }
                Pages=pages;Trees=trees;FarTrees=far;
            }

            void Plan(float now)
            {
                Range=CurrentRange();planSerial++;
                previousAim=world.flatAim;previousCell=world.current;
                havePlan=true;nextPlanAt=now+.25f;
                int cutoff=Mathf.Max(TreeRange,ViewSectorPolicy.CacheRings);
                var center=PageAt(position);
                int r=Mathf.Min(17,Mathf.CeilToInt(Range/VistaPageSize)+1);
                var eye=new Vector2(position.x,position.z);
                desiredCount=0;nextDesired=0;
                for(int z=-r;z<=r;z++)for(int x=-r;x<=r;x++)
                {
                    var key=center+new Vector2Int(x,z);
                    Vector2 delta=Center(key)-eye;
                    float distance=delta.magnitude;
                    // Match the old broad near shoulder; farther silhouettes retain
                    // legacy view priority and a six-second rear cache. Native mesh frustum culling still applies.
                    if(distance>Range+VistaPageSize*.71f)continue;
                    float cone=Mathf.Max(-.12f,Mathf.Cos(Mathf.Clamp(world.StreamHalfAngle+12f,46f,83f)*Mathf.Deg2Rad)-.23f);
                    if(distance>=800f && !Visible(key) && (distance>.001f?Vector2.Dot(delta,previousAim)/distance:1f)<cone)continue;
                    float dot=distance>.001f?Vector2.Dot(delta,previousAim)/distance:1;
                    int mask=Mask(key,world.current,cutoff);
                    if(mask==0)continue;
                    int quality=distance<1020?1:0;
                    if(index.TryGetValue(key,out int present))
                    {
                        var old=slots[present];
                        if(old.quality==1&&distance<1250)quality=1;
                        else if(old.quality==0&&distance>850)quality=0;
                    }
                    float rank=distance+(1-dot)*Range*.20f+(Visible(key)?0:Range*.20f);
                    if(desiredCount<desired.Length)desired[desiredCount++]=new Candidate{key=key,mask=mask,quality=quality,rank=rank};
                }
                Array.Sort(desired,0,desiredCount);
                desiredCount=Mathf.Min(desiredCount,VistaCanopyCapacity-12);
                for(int n=0;n<desiredCount;n++)
                {
                    var c=desired[n];
                    if(!index.TryGetValue(c.key,out int i))continue;
                    // Inner-cell exclusions are dynamic; never show an old approximate
                    // tree on top of a newly nearby exact/harvestable canopy.
                    var p=slots[i];
                    if(p.mask!=c.mask||p.quality!=c.quality){Drop(i);continue;}
                    p.wanted=planSerial;p.expires=now+VistaRetain;
                }
                for(int i=0;i<slots.Length;i++)
                {
                    var p=slots[i];
                    if(!p.used||p.wanted==planSerial)continue;
                    if(p.expires<=now||Mask(p.key,world.current,cutoff)!=p.mask)Drop(i);
                }
                Count();
            }

            bool StartNext(float now)
            {
                while(nextDesired<desiredCount)
                {
                    var c=desired[nextDesired++];
                    if(index.ContainsKey(c.key))continue;
                    int i=FreeSlot();if(i<0)return false;
                    var p=slots[i];p.used=true;p.ready=false;p.key=c.key;p.mask=c.mask;p.quality=c.quality;
                    p.terrainAnchor=world.vistaCell;
                    p.trees=p.cursor=0;p.fingerprint=2166136261u;
                    p.wanted=planSerial;p.expires=now+VistaRetain;
                    index.Add(p.key,i);build=i;batch.Clear();
                    return true;
                }
                return false;
            }
            int SampleSide(Page p)=>p.quality==1?16:8;

            void AddAnchor(Page p,int sample,int side)
            {
                int ix=sample%side,iz=sample/side;
                int gx=p.key.x*side+ix,gz=p.key.y*side+iz;
                // Seed-stable lattice independent of the order pages are visited or reused.
                uint a=WorldLayout.Hash(world.seed,gx,gz,5711);
                float space=VistaPageSize/(float)side;
                float x=(ix+.12f+.76f*Unit(a))*space;
                float z=(iz+.12f+.76f*Unit(WorldLayout.Hash(world.seed,gx,gz,5712)))*space;
                int cellX=Mathf.Min(VistaCells-1,(int)(x/Size)),cellZ=Mathf.Min(VistaCells-1,(int)(z/Size));
                if((p.mask&(1<<(cellZ*VistaCells+cellX)))==0)return;
                var origin=Origin(p.key);var at=origin+new Vector2(x,z);
                float forest=world.Sketch.Forest(at);
                var b=world.Sketch.BiomeWeights(at);
                float grove=Mathf.SmoothStep(0,1,forest);
                float fringe=world.Noise(at.x,at.y,.022f,5713);
                float chance=Mathf.Clamp01(.76f*grove+.43f*b.x+.17f*b.y+.065f*b.w+(fringe-.5f)*.38f);
                if(world.WorldLayoutVersion>=12)chance=world.WoodlandCover(at,chance,grove,b.x,world.Noise(at.x,at.y,.018f,322));
                if(Unit(WorldLayout.Hash(world.seed,gx,gz,5714))>chance)return;
                // Same site, water, road, rail, urban and faction exclusions as base
                // vegetation. Stadiums, clearings and travel corridors remain legible.
                if(world.ExcludeSketch(at.x,at.y,p.quality==1?3.7f:5.2f))return;
                float y=world.VistaSurfaceHeight(at,p.terrainAnchor);
                if(y<=SketchRegion.WaterLevel+.22f || y>172)return;
                // Estimate local *visible* gradient, not hidden detailed collision terrain.
                // Sparse crowns on steep slopes, keeping upper mountain rock exposed.
                if(p.quality==1)
                {
                    float adjacent=world.VistaSurfaceHeight(at+Vector2.right*5,p.terrainAnchor);
                    if(Mathf.Abs(adjacent-y)>4.4f)return;
                }
                float form=Unit(WorldLayout.Hash(world.seed,gx,gz,5715));
                int v=IndustrialArt.Species(form<.22f+.60f*b.x?Mathf.Min(3,(int)(form*4)):4+(int)(form*4),
                    b.y,forest,Unit(WorldLayout.Hash(world.seed,gx,gz,5716)));
                float scale=Mathf.Lerp(.70f,1.35f,Unit(WorldLayout.Hash(world.seed,gx,gz,5717)));
                if(p.quality==0)scale*=1.24f; // broader distant crowns represent the canopy, not new physical trunks.
                IndustrialArt.AddVistaCanopy(batch,new Vector3(x,y-.22f,z),scale,360f*Unit(WorldLayout.Hash(world.seed,gx,gz,5718)),v,p.quality);
                p.fingerprint=unchecked((p.fingerprint^a^(uint)sample)*16777619u);
                p.trees++;
            }
            void Finish()
            {
                int i=build;var p=slots[i];
                if(p.trees>0)
                {
                    if(!p.mesh)
                    {
                        p.mesh=new Mesh{name="Vista canopy pooled page",indexFormat=IndexFormat.UInt32};
                        p.mesh.MarkDynamic();
                        p.node=IndustrialArt.Group(world.root,"Panorama canopy (visual only)",Vector3.zero).gameObject;
                        p.node.AddComponent<MeshFilter>().sharedMesh=p.mesh;
                        var r=p.node.AddComponent<MeshRenderer>();r.sharedMaterial=world.art.VistaBoughs;
                        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;
                        r.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                    }
                    var origin=Origin(p.key);
                    p.node.transform.localPosition=new Vector3(origin.x,0,origin.y);
                    batch.Upload(p.mesh);
                    p.node.SetActive(true);
                }
                p.ready=true;build=-1;batch.Clear();
                Count();
            }

            internal void Tick(float remainingMs,bool immediate)
            {
                position=world.StreamPosition;float now=Time.unscaledTime;
                if(havePlan&&(Mathf.Abs(previousCell.x-world.current.x)>8||Mathf.Abs(previousCell.y-world.current.y)>8))ClearForWarp();
                if(releaseFrame!=Time.frameCount){releaseFrame=Time.frameCount;ReleasePages(8);}
                if(immediate||remainingMs<.12f)return;
                long end=Stopwatch.GetTimestamp()+(long)(Mathf.Min(1.25f,remainingMs)*Stopwatch.Frequency*.001);
                if(!havePlan||now>=nextPlanAt||world.current!=previousCell||Vector2.Dot(previousAim,world.flatAim)<.96f)Plan(now);
                // One reusable mesh assembler; process bounded samples in small groups
                // and complete at most one native upload per tick.
                if(Stopwatch.GetTimestamp()>=end)return;
                if(build<0&&!StartNext(now))return;
                var p=slots[build];int side=SampleSide(p);
                while(p.cursor<side*side&&Stopwatch.GetTimestamp()<end)
                {
                    AddAnchor(p,p.cursor,side);p.cursor++;
                }
                if(p.cursor==side*side&&Stopwatch.GetTimestamp()<end)Finish();
            }
            internal bool TryPage(Vector2Int page,out uint fingerprint,out int trees)
            {
                fingerprint=0;trees=0;
                if(!index.TryGetValue(page,out int i))return false;
                var p=slots[i];if(!p.ready||p.trees==0)return false;
                fingerprint=p.fingerprint;trees=p.trees;return true;
            }
            internal bool TryAnyPage(out Vector2Int page,out uint fingerprint,out int trees)
            {
                page=default;fingerprint=0;trees=0;
                int best=-1;float distance=0;
                for(int i=0;i<slots.Length;i++)
                {
                    var p=slots[i];if(!p.used||!p.ready||p.trees==0)continue;
                    float d=DistanceSquared(p.key);if(d<=distance)continue;
                    distance=d;best=i;
                }
                if(best<0)return false;
                var found=slots[best];page=found.key;fingerprint=found.fingerprint;trees=found.trees;return true;
            }
            internal void Dispose()
            {
                for(int i=0;i<slots.Length;i++)
                {
                    var p=slots[i];if(p.node)Object.Destroy(p.node);if(p.mesh)Object.Destroy(p.mesh);
                }
                ReleasePages(int.MaxValue);
                index.Clear();batch.Clear();
            }
        }
    }
}