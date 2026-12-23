using System;
using UnityEngine;
using UnityEngine.Rendering;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        FocusDetailField focusDetail;

        /// <summary>Capture actual existing instanced tuft cells, after all gameplay exclusions.</summary>
        void BeginFocusSource(Vector2Int tile)
        {
            if(focusDetail==null)focusDetail=new FocusDetailField(this);
            focusDetail.BeginSource(tile);
        }

        void OfferFocusSource(Vector2Int tile,Vector3 foot,Color tint)
        {
            focusDetail?.Offer(tile,foot,tint);
        }

        /// <summary>Visual-only frame-budget consumer. Removal never disables the base terrain.</summary>
        partial void TickFocusVisuals(Vector3 position,Vector3 forward,float remainingMs,bool immediate)
        {
            focusDetail?.Tick(position,forward,remainingMs,immediate);
        }
        partial void ReleaseFocusTile(Vector2Int cell){focusDetail?.Release(cell);}
        partial void DisposeFocusVisuals(){focusDetail?.Dispose();focusDetail=null;}

        internal int FocusPoolUsed=>focusDetail?.Resident??0;
        internal int FocusPoolCapacity=>FocusDetailField.MaxPages;
        internal int FocusDrawnInstances=>focusDetail?.Instances??0;
        /// <summary>Actual instances and batches submitted after six-plane camera culling.</summary>
        internal int FocusRenderedInstances=>focusDetail?.Rendered??0;
        internal int FocusRenderedDraws=>focusDetail?.Draws??0;
        /// <summary>For offscreen tools which call Render on a disabled gameplay camera.</summary>
        internal void SubmitFocusForManualCamera(){focusDetail?.SubmitManual();}
        internal int FocusSourceInstances=>focusDetail?.SourceInstances??0;
        internal int FocusNearBaseline=>focusDetail?.NearBase??0;
        internal int FocusNearExtras=>focusDetail?.NearInstances??0;
        internal int FocusMidExtras=>focusDetail?.MidInstances??0;
        internal bool FocusTryReadyPage(out Vector2Int page,out uint fingerprint,out int anchors)
        {
            page=default;fingerprint=0;anchors=0;
            return focusDetail!=null&&focusDetail.FindReady(out page,out fingerprint,out anchors);
        }
        internal bool FocusTryPage(Vector2Int page,out uint fingerprint,out int anchors)
        {
            fingerprint=0;anchors=0;
            return focusDetail!=null&&focusDetail.ReadPage(page,out fingerprint,out anchors);
        }
        internal bool FocusArtReady=>focusDetail!=null&&focusDetail.Ready;

        /// <summary>
        /// Fixed pool of 12 m visual pages. The original ground cover, physics and saved world
        /// never depend on this pool. A full forward page supplies nine GPU instances per actual
        /// 0.32 Terrain detail tuft cell; a shoulder page supplies two; rear pages draw none.
        /// </summary>
        sealed class FocusDetailField
        {
            internal const int MaxPages=32;
            const int Side=12,PerChunk=Size/Side,Cells=Side*Side,TileCells=Size*Size;
            const int SourceSide=17,SourceSlots=SourceSide*SourceSide;
            const int Groups=8;
            const float RetainSeconds=3.0f;
            // Group 0/1: green/dry base fan; 2: stone; 3/4: green/dry extra fans;
            // 5: twig; 6: fallen leaf; 7: seed head. Each matrix array has a fixed layout.
            static readonly int[] Offsets={0,Cells,2*Cells,3*Cells,7*Cells,11*Cells,12*Cells,13*Cells};
            static readonly int[] MeshForGroup={0,1,2,0,1,3,4,5};
            readonly ZoneWorld world;
            readonly uint[] cells=new uint[SourceSlots*TileCells];
            readonly Vector2Int[] keys=new Vector2Int[SourceSlots];
            readonly bool[] sourceLive=new bool[SourceSlots];
            readonly ushort[] pageCounts=new ushort[SourceSlots*PerChunk*PerChunk];
            readonly Page[] pages=new Page[MaxPages];
            readonly Plane[] planes=new Plane[6];
            readonly Matrix4x4[] submit=new Matrix4x4[250];
            readonly bool[] visible=new bool[MaxPages];
            readonly Mesh[] art;
            ResourceRequest materialLoad;
            RenderParams renderParams;
            readonly GameObject driver;
            bool disposed;
            internal bool Ready{get;private set;}
            internal int Rendered{get;private set;}
            internal int Draws{get;private set;}
            int manualFrame=-1;
            internal int Resident{get;private set;}
            internal int Instances{get;private set;}
            internal int NearBase{get;private set;}
            internal int NearInstances{get;private set;}
            internal int MidInstances{get;private set;}
            internal int SourceInstances{get;private set;}

            sealed class Page
            {
                internal readonly Matrix4x4[] transforms=new Matrix4x4[14*Cells];
                internal readonly int[] counts=new int[Groups];
                internal Vector2Int key,tile;
                internal uint fingerprint;
                internal int source,pageX,pageZ,midCursor,highCursor,midAnchors,highAnchors,lod;
                internal float expires,rank,lowY,highY;
                internal bool resident;
                internal Terrain terrain;
                internal Bounds bounds;
            }

            internal FocusDetailField(ZoneWorld w)
            {
                world=w;
                for(int i=0;i<pages.Length;i++)pages[i]=new Page();
                if(!SystemInfo.supportsInstancing)return;
                art=FocusDetailArt.Create();
                // A serialized instancing-enabled material retains the HDRP instanced variants
                // in the player. Source meshes are small procedural shared assets, not per prop.
                materialLoad=Resources.LoadAsync<Material>("Sector17/FocusMicroDetail");
                driver=new GameObject("Focus microdetail | visual instancing");
                driver.transform.SetParent(world.root,false);
                driver.AddComponent<FocusDetailDrawLoop>().Draw=Render;
            }

            static int Mod(int x,int n){int r=x%n;return r<0?r+n:r;}
            static int Div(int x,int n){return (x-Mod(x,n))/n;}
            static int Slot(Vector2Int t)=>Mod(t.x,SourceSide)+SourceSide*Mod(t.y,SourceSide);
            static Vector2Int Tile(Vector2Int page)=>new Vector2Int(Div(page.x,PerChunk),Div(page.y,PerChunk));
            static int PageIndex(int x,int z)=>x/Side+PerChunk*(z/Side);
            static uint Mix(uint x){unchecked{x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;return x^(x>>16);}}
            static float Unit(uint x)=>(x>>8)*(1f/16777216f);

            internal void BeginSource(Vector2Int tile)
            {
                if(disposed||art==null)return;
                int s=Slot(tile);
                if(sourceLive[s])Release(keys[s]);
                keys[s]=tile;sourceLive[s]=true;
                Array.Clear(cells,s*TileCells,TileCells);
                Array.Clear(pageCounts,s*PerChunk*PerChunk,PerChunk*PerChunk);
            }
            internal void Offer(Vector2Int tile,Vector3 point,Color tint)
            {
                if(disposed||art==null)return;
                int s=Slot(tile);if(!sourceLive[s]||keys[s]!=tile)return;
                int x=(int)point.x,z=(int)point.z;
                if((uint)x>=Size||(uint)z>=Size)return;
                int index=s*TileCells+z*Size+x;
                // Terrain detail painting uses one tuft per 1 m cell. Record a duplicate once.
                if(cells[index]!=0)return;
                int dx=Mathf.RoundToInt((point.x-x)*255),dz=Mathf.RoundToInt((point.z-z)*255);
                uint green=tint.g>tint.r*1.03f?1u:0u;
                cells[index]=0x80000000u|green<<16|(uint)dz<<8|(uint)dx;
                pageCounts[s*PerChunk*PerChunk+PageIndex(x,z)]++;
            }
            internal void Release(Vector2Int tile)
            {
                int s=Slot(tile);if(!sourceLive[s]||keys[s]!=tile)return;
                sourceLive[s]=false;
                for(int i=0;i<pages.Length;i++)if(pages[i].resident&&pages[i].tile==tile)Retire(pages[i]);
            }
            void Retire(Page p){p.resident=false;p.lod=0;p.terrain=null;Resident--;}
            void Assign(Page p,Vector2Int key,Vector2Int tile,int s,Terrain terrain)
            {
                if(!p.resident)Resident++;
                p.key=key;p.tile=tile;p.source=s;p.terrain=terrain;p.resident=true;
                p.pageX=Mod(key.x,PerChunk)*Side;p.pageZ=Mod(key.y,PerChunk)*Side;
                p.midCursor=p.highCursor=p.midAnchors=p.highAnchors=0;p.lod=0;
                p.fingerprint=2166136261u;
                p.lowY=float.PositiveInfinity;p.highY=float.NegativeInfinity;
                Array.Clear(p.counts,0,Groups);
            }

            // Distance is to the page centre, with a circular inner buffer. The broad shoulder
            // and retained payload absorb turns; true six-plane frustum culling occurs at draw.
            static int Classify(Vector2Int key,Vector3 pos,Vector3 f,int old,out float rank)
            {
                float dx=(key.x+.5f)*Side-pos.x,dz=(key.y+.5f)*Side-pos.z;
                float r2=dx*dx+dz*dz;
                float r=Mathf.Sqrt(r2),dot=r>.001f?(dx*f.x+dz*f.z)/r:1;
                rank=r+(1-dot)*14f;
                if(r<8f || (r<(old==2?30f:26f) && dot>(old==2?.43f:.55f)))return 2;
                if(r<(old>0?46f:42f) && dot>(old>0?-.03f:.09f))return 1;
                return 0;
            }

            /// <summary>Quota applies to incremental content generation; previously ready base
            /// detail renders continuously during warm-up, a camera reversal or pool pressure.</summary>
            internal void Tick(Vector3 pos,Vector3 forward,float availableMs,bool immediate)
            {
                if(disposed||art==null)return;
                if(!Ready){
                    if(materialLoad==null||!materialLoad.isDone)return;
                    var m=materialLoad.asset as Material;materialLoad=null;
                    if(!m||!m.enableInstancing)return;
                    renderParams=new RenderParams(m){layer=UnderstoryLayer,shadowCastingMode=ShadowCastingMode.Off,
                        receiveShadows=true,lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off,
                        motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                    Ready=true;
                }
                float now=Time.unscaledTime;
                var flat=new Vector3(forward.x,0,forward.z);
                flat=flat.sqrMagnitude>.0001f?flat.normalized:Vector3.forward;
                long start=Stopwatch.GetTimestamp();
                long end=start+(long)(Mathf.Min(.85f,Mathf.Max(0,availableMs))*Stopwatch.Frequency*.001);
                for(int i=0;i<pages.Length;i++){
                    var p=pages[i];if(!p.resident)continue;
                    p.lod=Classify(p.key,pos,flat,p.lod,out p.rank);
                    if(p.lod>0)p.expires=now+RetainSeconds;
                    else if(immediate||now>=p.expires)Retire(p);
                }
                // Identify at most one missing page per service tick. Empty or not-yet-dressed
                // tiles remain represented by the existing terrain/understory and horizon.
                if(Stopwatch.GetTimestamp()<end){
                    int cx=Mathf.FloorToInt(pos.x/Side),cz=Mathf.FloorToInt(pos.z/Side),bestLod=0;
                    float bestRank=float.PositiveInfinity;Vector2Int best=default,bestTile=default;Terrain source=null;
                    int bestSlot=-1;
                    for(int z=-4;z<=4;z++)for(int x=-4;x<=4;x++){
                        var k=new Vector2Int(cx+x,cz+z);int lod=Classify(k,pos,flat,0,out float rank);
                        if(lod==0||lod<bestLod||(lod==bestLod&&rank>=bestRank))continue;
                        var tile=Tile(k);int s=Slot(tile);
                        if(!sourceLive[s]||keys[s]!=tile||pageCounts[s*PerChunk*PerChunk+Mod(k.x,PerChunk)+PerChunk*Mod(k.y,PerChunk)]==0)continue;
                        if(!world.chunks.TryGetValue(tile,out var chunk)||!chunk.Surface||
                           !chunk.Surface.drawTreesAndFoliage)continue;
                        bool exists=false;for(int a=0;a<pages.Length;a++)if(pages[a].resident&&pages[a].key==k){exists=true;break;}
                        if(exists)continue;
                        bestLod=lod;bestRank=rank;best=k;bestTile=tile;bestSlot=s;source=chunk.Surface;
                    }
                    if(bestSlot>=0){
                        Page free=null;
                        for(int i=0;i<pages.Length;i++){var p=pages[i];
                            if(!p.resident){free=p;break;}
                            if(p.lod==0&&(free==null||p.expires<free.expires))free=p;
                        }
                        if(free!=null){
                            Assign(free,best,bestTile,bestSlot,source);free.lod=bestLod;free.rank=bestRank;free.expires=now+RetainSeconds;
                        }
                    }
                }
                while(Stopwatch.GetTimestamp()<end){
                    Page best=null;float rank=float.PositiveInfinity;
                    for(int i=0;i<pages.Length;i++){var p=pages[i];if(!p.resident||p.lod==0||!p.terrain)continue;
                        if(p.midCursor>=Cells&&(p.lod<2||p.highCursor>=Cells))continue;
                        float priority=p.rank+(p.lod==1?50f:0f);
                        if(priority<rank){rank=priority;best=p;}
                    }
                    if(best==null)break;
                    BuildSlice(best);
                }
                NearBase=NearInstances=MidInstances=SourceInstances=Instances=0;
                for(int i=0;i<pages.Length;i++){
                    var p=pages[i];if(!p.resident||p.lod==0||!p.terrain||!p.terrain.drawTreesAndFoliage)continue;
                    int n=2*p.midAnchors+(p.lod==2?7*p.highAnchors:0);
                    if(p.lod==2){NearBase+=p.midAnchors;NearInstances+=n;}else MidInstances+=n;
                    SourceInstances+=p.midAnchors;Instances+=n;
                }
            }

            void BuildSlice(Page p)
            {
                bool mid=p.midCursor<Cells;
                int cursor=mid?p.midCursor:p.highCursor;
                // Only one non-empty anchor (2 or 7 instances) per time-budget poll.
                for(int scanned=0;cursor<Cells&&scanned<12;scanned++){
                    int k=cursor++,x=p.pageX+k%Side,z=p.pageZ+k/Side;
                    uint a=cells[p.source*TileCells+z*Size+x];if(a==0)continue;
                    float lx=x+(a&255u)*(1f/255),lz=z+((a>>8)&255u)*(1f/255);
                    uint anchor=WorldLayout.Hash(world.seed,p.tile.x*Size+x,p.tile.y*Size+z,79777);
                    bool green=(a&0x10000u)!=0;
                    for(int j=mid?0:2;j<(mid?2:9);j++){
                        uint h=Mix(anchor^unchecked((uint)(j+1)*0x9e3779b9u));
                        float ox=(Unit(h)-.5f)*.38f,oz=(Unit(Mix(h^1237u))-.5f)*.38f;
                        float u=Mathf.Clamp(lx+ox,.01f,Size-.01f),v=Mathf.Clamp(lz+oz,.01f,Size-.01f);
                        var data=p.terrain.terrainData;
                        float y=p.terrain.GetPosition().y+data.GetInterpolatedHeight(u/Size,v/Size);
                        float yaw=Unit(Mix(h^593u))*360f,scale=.70f+.64f*Unit(Mix(h^311u));
                        int g=j==0?(green?0:1):j==1?2:j<6?(green?3:4):j==6?5:j==7?6:7;
                        var at=new Vector3(p.tile.x*Size+u,y+.006f,p.tile.y*Size+v);
                        p.transforms[Offsets[g]+p.counts[g]++]=Matrix4x4.TRS(at,Quaternion.Euler(0,yaw,0),Vector3.one*scale);
                        unchecked{
                            p.fingerprint=(p.fingerprint^h)*16777619u;
                            p.fingerprint=(p.fingerprint^(uint)Mathf.RoundToInt(y*1000))*16777619u;
                            p.fingerprint=(p.fingerprint^(uint)g)*16777619u;
                        }
                        p.lowY=Mathf.Min(p.lowY,y);p.highY=Mathf.Max(p.highY,y);
                    }
                    if(mid)p.midAnchors++;else p.highAnchors++;
                    p.bounds=new Bounds(new Vector3((p.key.x+.5f)*Side,(p.lowY+p.highY)*.5f+.25f,(p.key.y+.5f)*Side),
                        new Vector3(Side+2,p.highY-p.lowY+2,Side+2));
                    break;
                }
                if(mid)p.midCursor=cursor;else p.highCursor=cursor;
            }

            internal bool FindReady(out Vector2Int key,out uint fingerprint,out int anchors)
            {
                for(int i=0;i<pages.Length;i++){var p=pages[i];if(p.resident&&p.lod==2&&p.highCursor==Cells&&p.highAnchors>0){
                    key=p.key;fingerprint=p.fingerprint;anchors=p.highAnchors;return true;}}
                key=default;fingerprint=0;anchors=0;return false;
            }
            internal bool ReadPage(Vector2Int key,out uint fingerprint,out int anchors)
            {
                for(int i=0;i<pages.Length;i++){var p=pages[i];if(p.resident&&p.key==key&&p.highCursor==Cells&&p.highAnchors>0){
                    fingerprint=p.fingerprint;anchors=p.highAnchors;return true;}}
                fingerprint=0;anchors=0;return false;
            }
            internal void SubmitManual()
            {
                var cam=world.game.StreamCamera;
                // Draw requests stay valid for the frame. Never enqueue duplicates if a
                // capture utility renders several views using the same eye in one frame.
                if(!cam||cam.enabled||manualFrame==Time.frameCount)return;
                manualFrame=Time.frameCount;Submit(cam);
            }
            void Render()
            {
                var cam=world.game.StreamCamera;if(cam&&cam.isActiveAndEnabled)Submit(cam);
            }

            void Submit(Camera cam)
            {
                Rendered=Draws=0;
                if(!Ready||disposed||!world.root.gameObject.activeInHierarchy||
                    (cam.cullingMask&(1<<UnderstoryLayer))==0)return;
                GeometryUtility.CalculateFrustumPlanes(cam,planes);
                renderParams.camera=cam;
                bool any=false;
                for(int i=0;i<pages.Length;i++){
                    var p=pages[i];visible[i]=p.resident&&p.lod>0&&p.midAnchors>0&&p.terrain&&
                        p.terrain.drawTreesAndFoliage&&GeometryUtility.TestPlanesAABB(planes,p.bounds);
                    any|=visible[i];
                }
                if(!any)return;
                // Merge identical meshes across visible pages. One low-memory transform staging
                // array bounds uniforms on every backend; native draw consumes it synchronously.
                for(int kind=0;kind<art.Length;kind++){
                    int fill=0;Bounds bounds=default;
                    for(int i=0;i<pages.Length;i++){
                        if(!visible[i])continue;
                        var p=pages[i];int last=p.lod==2?Groups:3;
                        for(int g=0;g<last;g++){
                            if(MeshForGroup[g]!=kind)continue;
                            for(int first=0;first<p.counts[g];){
                                int n=Mathf.Min(submit.Length-fill,p.counts[g]-first);
                                if(fill==0)bounds=p.bounds;else bounds.Encapsulate(p.bounds);
                                Array.Copy(p.transforms,Offsets[g]+first,submit,fill,n);
                                first+=n;fill+=n;
                                if(fill==submit.Length){
                                    renderParams.worldBounds=bounds;
                                    Graphics.RenderMeshInstanced(renderParams,art[kind],0,submit,fill);
                                    Draws++;Rendered+=fill;fill=0;
                                }
                            }
                        }
                    }
                    if(fill>0){renderParams.worldBounds=bounds;
                        Graphics.RenderMeshInstanced(renderParams,art[kind],0,submit,fill);
                        Draws++;Rendered+=fill;}
                }
            }

            internal void Dispose()
            {
                if(disposed)return;disposed=true;
                if(driver){driver.SetActive(false);UnityEngine.Object.Destroy(driver);}
                if(art!=null)for(int i=0;i<art.Length;i++)if(art[i])UnityEngine.Object.Destroy(art[i]);
                materialLoad=null;renderParams=default;
                for(int i=0;i<pages.Length;i++)pages[i].terrain=null;
            }
        }
    }
}
