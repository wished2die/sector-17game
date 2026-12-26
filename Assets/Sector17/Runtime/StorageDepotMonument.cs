using System;
using System.Collections.Generic;
using UnityEngine;
namespace Sector17
{
    internal sealed class StorageDepotAccess:MonoBehaviour
    {
        internal string Part;
        internal Interaction Use;
        internal GameObject Token;
        internal Door Gate;
        internal Light[] PowerLights;
        internal Renderer[] PowerDiffusers;
        internal Material PowerOnMaterial,PowerOffMaterial;
        internal void Refresh(SectorGame game,bool immediately)
        {
            bool done=game.StorageDepotMarked(Part);
            if(Token){Token.SetActive(!done);if(Use)Use.gameObject.SetActive(!done);}
            if(Gate!=null){Gate.Open=done;if(immediately)Gate.Tick(1f);}
            if(PowerLights!=null)foreach(var l in PowerLights)if(l)l.enabled=done;
            if(PowerDiffusers!=null)foreach(var r in PowerDiffusers)if(r)r.sharedMaterial=done?PowerOnMaterial:PowerOffMaterial;
            if(Use&&done)Use.Label=Part=="power"?"Линия питания восстановлена":Part=="gate"?"Хранилище открыто":"Получено";
        }
    }

    internal sealed partial class ZoneWorld
    {
        internal const int StorageDepotLayout=10;
        static readonly Vector2Int[] DepotOffsets={Vector2Int.zero,Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
        bool depotPlanned,depotFound;
        Vector2Int depotCell;
        readonly float[] depotDeck=new float[5],depotLow=new float[5],depotRampX=new float[5];
        // Real ramp remains six metres wide. Offsets fit its slab and the
        // natural 3m grid while trying the original center position first.
        static readonly float[] DepotRampOffsets={0,3,-3,6,-6,9,-9,12,-12};
        static Vector2 DepotCenter(Vector2Int c)=>new Vector2((c.x+.5f)*Size,(c.y+.5f)*Size);
        // Earlier sites and the verified freight route network are final before V10
        // is allowed to survey. Neither previous layout nor earlier reservation is altered.
        bool DepotEarlierReserved(Vector2 p,float margin)=>ReclamationReserved(p,margin)||FreightReserved(p,margin);
        internal void EnsureStorageDepotPrepared()
        {
            if(!IsSketch||WorldLayoutVersion<StorageDepotLayout)return;
            EnsureReclamationPrepared();EnsureFreightPrepared();PrepareStorageDepot();
        }
        const int DepotSurveyBudget=12000,DepotFineBudget=60,DepotCandidateBudget=7000;
        const float DepotStrictRelief=2.65f,DepotEngineeredRelief=4f,DepotRampGrade=.82f;
        const float DepotSlabHalfX=19.9f,DepotSlabHalfZ=18.5f,DepotRampHalfWidth=3f,DepotRampEnd=22.3f;
        const float DepotRampRun=DepotRampEnd-DepotSlabHalfZ;
        struct DepotCellSurvey { internal bool Valid;internal float Low,High;internal int Rejection; }
        Vector2[][] depotWalkRoutes=Array.Empty<Vector2[]>();
        internal Vector2[][] DepotWalkRoutes=>depotWalkRoutes;
        readonly Dictionary<Vector2Int,List<(Vector2 A,Vector2 B)>> depotRouteCells=new Dictionary<Vector2Int,List<(Vector2,Vector2)>>();
        void IndexDepotRoutes(Vector2[][] routes)
        {
            depotRouteCells.Clear();
            var unique=new HashSet<(Vector2 A,Vector2 B)>();
            foreach(var path in routes)for(int i=1;i<path.Length;i++)
            {
                var a=path[i-1];var b=path[i];
                if(a.x>b.x||(a.x==b.x&&a.y>b.y)){var old=a;a=b;b=old;}
                if(!unique.Add((a,b)))continue;
                int minX=Mathf.FloorToInt(Mathf.Min(a.x,b.x)/Size),maxX=Mathf.FloorToInt(Mathf.Max(a.x,b.x)/Size);
                int minZ=Mathf.FloorToInt(Mathf.Min(a.y,b.y)/Size),maxZ=Mathf.FloorToInt(Mathf.Max(a.y,b.y)/Size);
                for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
                {
                    var c=new Vector2Int(x,z);
                    if(!depotRouteCells.TryGetValue(c,out var list)){list=new List<(Vector2,Vector2)>();depotRouteCells.Add(c,list);}
                    list.Add((a,b));
                }
            }
        }
        bool DepotRouteReserved(Vector2 p,float margin)
        {
            var origin=DepotCenter(depotCell);float reach=margin+1.15f;
            if(p.x<origin.x-96-reach||p.x>origin.x+96+reach||p.y<origin.y-96-reach||p.y>origin.y+96+reach)return false;
            int minX=Mathf.FloorToInt((p.x-reach)/Size),maxX=Mathf.FloorToInt((p.x+reach)/Size);
            int minZ=Mathf.FloorToInt((p.y-reach)/Size),maxZ=Mathf.FloorToInt((p.y+reach)/Size);
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
                if(depotRouteCells.TryGetValue(new Vector2Int(x,z),out var list))
                    foreach(var edge in list)
                    {
                        var v=edge.B-edge.A;float t=Mathf.Clamp01(Vector2.Dot(p-edge.A,v)/v.sqrMagnitude);
                        if((p-(edge.A+v*t)).sqrMagnitude<=reach*reach)return true;
                    }
            return false;
        }

        bool DepotClearPoint(Vector2 q,float roadsideMargin=4f)
        {
            if(!WorldBounds.Contains(q,2))return false;
            Sketch.Sample(q,out float water,out float road,out float rail);
            return water<=-8&&road<=-6&&rail<=-8&&!RailRoadsideReserved(q,roadsideMargin)&&!SketchOccupied(q)&&!SketchUrbanObstacle(q,5)&&
                !RoadWreckReserved(q,4)&&(!MetroAvailable||!MetroEntranceReserved(q,5))&&!DepotEarlierReserved(q,4);
        }

        DepotCellSurvey SurveyDepotCell(Vector2Int cell)
        {
            if(!WorldBounds.ContainsCell(cell)||cell==Vector2Int.zero||Sites.Parcel(cell)>=0||ResearchParcel(cell)||
                radtownPlans.ContainsKey(cell)||TryWildernessRuin(cell,out _))
                return new DepotCellSurvey{Rejection=2};
            var p=DepotCenter(cell);
            float high=float.NegativeInfinity,low=float.PositiveInfinity;
            // Cover the half-diagonal of the ten-metre coarse survey lattice. Fine slab/ramp and paths retain their four-metre margin.
            const float coarseRailMargin=7.2f;
            bool Add(Vector2 q)
            {
                if(!DepotClearPoint(q,coarseRailMargin))return false;
                float h=UnshapedFactionHeight(q.x,q.y);
                if(float.IsNaN(h)||float.IsInfinity(h))return false;
                high=Mathf.Max(high,h);low=Mathf.Min(low,h);return true;
            }
            if(!Add(p))return new DepotCellSurvey{Rejection=3};
            for(int z=-20;z<=20;z+=10)
            for(int x=-20;x<=20;x+=10)
            {
                if(x!=0||z!=0){
                    if(!DepotClearPoint(p+new Vector2(x,z),coarseRailMargin)||
                        !Add(p+new Vector2(Mathf.Clamp(x,-DepotSlabHalfX,DepotSlabHalfX),
                            Mathf.Clamp(z,-DepotSlabHalfZ,DepotSlabHalfZ))))return new DepotCellSurvey{Rejection=3};
                }
                if(high-low>DepotEngineeredRelief||low<SketchRegion.WaterLevel+.5f)return new DepotCellSurvey{Rejection=4};
            }
            // Slab relief and ramp grade are independent. The ramp does not need
            // to be as flat as the slab, but its entire width must meet the real ground.
            bool possibleRamp=false;
            foreach(float x in DepotRampOffsets){
                float ramp=ReclamationNaturalGround(p+new Vector2(x,-DepotRampEnd));
                if(float.IsNaN(ramp)||float.IsInfinity(ramp)||ramp<SketchRegion.WaterLevel+.5f)continue;
                // Fine deck max may rise above coarse max, but cannot exceed
                // coarse low + 4m. Only reject physically impossible grade here.
                if(high+.08f-ramp>DepotRampRun*DepotRampGrade||
                    ramp-(low+DepotEngineeredRelief+.08f)>DepotRampRun*DepotRampGrade)continue;
                bool clear=true;
                for(int j=-1;j<=1;j++)
                    if(!DepotClearPoint(p+new Vector2(x+j*DepotRampHalfWidth,-DepotRampEnd))){clear=false;break;}
                if(clear){possibleRamp=true;break;}
            }
            if(!possibleRamp)return new DepotCellSurvey{Rejection=5};
            return new DepotCellSurvey{Valid=true,Low=low,High=high};
        }

        // A linear triangle's largest intrusion through a planar ramp occurs on a
        // vertex of its intersection polygon. Sample all triangle vertices inside
        // the 6x3.8m strip and all triangle-edge/strip-edge intersections, including
        // the real mesh diagonals. There is no missed high vertex between probe lanes.
        bool ConfirmDepotRamp(Vector2 center,float deck)
        {
            const float stride=Size/(float)Grid;
            float end=ReclamationNaturalGround(center+new Vector2(0,-DepotRampEnd));
            if(float.IsNaN(end)||float.IsInfinity(end)||end<SketchRegion.WaterLevel+.5f||
                Mathf.Abs(deck-end)>DepotRampRun*DepotRampGrade)return false;
            float left=-DepotRampHalfWidth,right=DepotRampHalfWidth,bottom=-DepotRampEnd,top=-DepotSlabHalfZ;
            bool Sample(Vector2 local)
            {
                if(local.x<left-.001f||local.x>right+.001f||local.y<bottom-.001f||local.y>top+.001f)return true;
                var q=center+local;if(!DepotClearPoint(q))return false;
                float h=ReclamationNaturalGround(q),t=Mathf.Clamp01((local.y-bottom)/DepotRampRun);
                float surface=Mathf.Lerp(end,deck,t);
                if(float.IsNaN(h)||float.IsInfinity(h)||h<SketchRegion.WaterLevel+.5f||h>surface+.10f)return false;
                return local.y>bottom+.001f||Mathf.Abs(h-surface)<=.24f;
            }
            bool Edge(Vector2 a,Vector2 b)
            {
                var d=b-a;
                if(Mathf.Abs(d.x)>.0001f)
                {
                    float l=(left-a.x)/d.x,r=(right-a.x)/d.x;
                    if(l>=0&&l<=1&&!Sample(a+d*l))return false;
                    if(r>=0&&r<=1&&!Sample(a+d*r))return false;
                }
                if(Mathf.Abs(d.y)>.0001f)
                {
                    float l=(bottom-a.y)/d.y,r=(top-a.y)/d.y;
                    if(l>=0&&l<=1&&!Sample(a+d*l))return false;
                    if(r>=0&&r<=1&&!Sample(a+d*r))return false;
                }
                return true;
            }
            if(!Sample(new Vector2(left,bottom))||!Sample(new Vector2(right,bottom))||
                !Sample(new Vector2(left,top))||!Sample(new Vector2(right,top)))return false;
            int x0=Mathf.FloorToInt(left/stride),x1=Mathf.CeilToInt(right/stride);
            int z0=Mathf.FloorToInt(bottom/stride),z1=Mathf.CeilToInt(top/stride);
            for(int z=z0;z<z1;z++)
            for(int x=x0;x<x1;x++)
            {
                var a=new Vector2(x*stride,z*stride);var b=a+new Vector2(stride,0);
                var c=a+new Vector2(0,stride);var d=a+new Vector2(stride,stride);
                if(!Sample(a)||!Sample(b)||!Sample(c)||!Sample(d)||
                    !Edge(a,b)||!Edge(a,c)||!Edge(c,d)||!Edge(b,d)||!Edge(b,c))return false;
            }
            // Explicit central approach from the natural grid target at -24m to
            // the front edge; both half-edges use the actual terrain interpolant.
            Vector2 approach=center+new Vector2(0,-24f),rampFront=center+new Vector2(0,-DepotRampEnd);
            float prev=ReclamationNaturalGround(approach);
            if(!DepotClearPoint(approach)||prev<SketchRegion.WaterLevel+.5f||float.IsNaN(prev)||float.IsInfinity(prev))return false;
            for(int j=1;j<=2;j++){
                var q=Vector2.Lerp(approach,rampFront,j*.5f);float h=ReclamationNaturalGround(q);
                if(!DepotClearPoint(q)||float.IsNaN(h)||float.IsInfinity(h)||h<SketchRegion.WaterLevel+.5f||
                    Mathf.Abs(h-prev)>(24f-DepotRampEnd)*.5f*DepotRampGrade)return false;
                prev=h;
            }
            return true;
        }

        // Exact vertical extrema of the actual 1.5m linear triangle surface
        // CLIPPED to the 39.8 x 37m slab footprint. Outside grid vertices are
        // still protected, but a height outside the slab cannot set its relief
        // or deck altitude. Each clipped polygon extrema is an inside grid
        // vertex, rectangle corner, or grid/diagonal intersection on an edge.
        bool ConfirmDepotSlab(Vector2 center,float limit,out float low,out float high,out int why)
        {
            const float stride=Size/(float)Grid;
            float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            int failure=0;low=high=0;why=0;
            bool Add(Vector2 q)
            {
                if(!DepotClearPoint(q)){failure=1;return false;}
                float h=ReclamationNaturalGround(q);
                if(float.IsNaN(h)||float.IsInfinity(h)||h<SketchRegion.WaterLevel+.5f){failure=2;return false;}
                lo=Mathf.Min(lo,h);hi=Mathf.Max(hi,h);
                if(hi-lo>limit){failure=2;return false;}
                return true;
            }
            for(int j=0;j<=Grid;j++)
            for(int i=0;i<=Grid;i++)
            {
                float lx=i*stride-Size*.5f,lz=j*stride-Size*.5f;
                if(Mathf.Abs(lx)>21||Mathf.Abs(lz)>21)continue;
                var q=center+new Vector2(lx,lz);
                // Keep the entire earlier protection/water envelope, even beyond
                // the slab where terrain height doesn't affect its foundation.
                if(!DepotClearPoint(q)){why=1;return false;}
                float h=UnshapedFactionHeight(q.x,q.y);
                if(float.IsNaN(h)||float.IsInfinity(h)||h<SketchRegion.WaterLevel+.5f){why=2;return false;}
                if(Mathf.Abs(lx)<=DepotSlabHalfX&&Mathf.Abs(lz)<=DepotSlabHalfZ&&!Add(q)){why=failure;return false;}
            }
            bool Vertical(float x){
                float u=x/stride-Mathf.Floor(x/stride);
                for(int k=Mathf.FloorToInt(-DepotSlabHalfZ/stride);k<=Mathf.CeilToInt(DepotSlabHalfZ/stride);k++){
                    float a=k*stride,b=(k+1-u)*stride;
                    if(Mathf.Abs(a)<=DepotSlabHalfZ&&!Add(center+new Vector2(x,a)))return false;
                    if(Mathf.Abs(b)<=DepotSlabHalfZ&&!Add(center+new Vector2(x,b)))return false;
                }
                return Add(center+new Vector2(x,-DepotSlabHalfZ))&&Add(center+new Vector2(x,DepotSlabHalfZ));
            }
            bool Horizontal(float z){
                float v=z/stride-Mathf.Floor(z/stride);
                for(int k=Mathf.FloorToInt(-DepotSlabHalfX/stride);k<=Mathf.CeilToInt(DepotSlabHalfX/stride);k++){
                    float a=k*stride,b=(k+1-v)*stride;
                    if(Mathf.Abs(a)<=DepotSlabHalfX&&!Add(center+new Vector2(a,z)))return false;
                    if(Mathf.Abs(b)<=DepotSlabHalfX&&!Add(center+new Vector2(b,z)))return false;
                }
                return Add(center+new Vector2(-DepotSlabHalfX,z))&&Add(center+new Vector2(DepotSlabHalfX,z));
            }
            if(!Vertical(-DepotSlabHalfX)||!Vertical(DepotSlabHalfX)||
                !Horizontal(-DepotSlabHalfZ)||!Horizontal(DepotSlabHalfZ)){why=failure;return false;}
            low=lo;high=hi;return true;
        }

        bool ConfirmDepotTerrain(Vector2Int cell,float limit,int[] fineReject)
        {
            for(int n=0;n<DepotOffsets.Length;n++)
            {
                var p=DepotCenter(cell+DepotOffsets[n]);
                if(!ConfirmDepotSlab(p,limit,out float low,out float high,out int why)){
                    fineReject[Mathf.Clamp(why,1,2)]++;return false;
                }
                float deck=high+.08f;bool ramp=false;
                foreach(float x in DepotRampOffsets)
                    if(ConfirmDepotRamp(p+new Vector2(x,0),deck)){
                        depotRampX[n]=x;ramp=true;break;
                    }
                if(!ramp){fineReject[3]++;return false;}
                depotDeck[n]=deck;depotLow[n]=low;
            }
            return true;
        }

        bool DepotNaturalWalkPoint(Vector2 pos,Vector2Int cell,out float h)
        {
            h=0;
            if(!DepotClearPoint(pos)||ReclamationAvoidAnnex(pos,1.3f))return false;
            for(int n=0;n<DepotOffsets.Length;n++){
                var q=pos-DepotCenter(cell+DepotOffsets[n]);
                if(Mathf.Abs(q.x)<DepotSlabHalfX+.65f&&Mathf.Abs(q.y)<DepotSlabHalfZ+.65f)return false;
                // Stay on natural ground, not underneath a raised ramp. The front
                // approach target lies at -24m, outside this ramp's reserved surface.
                if(Mathf.Abs(q.x-depotRampX[n])<DepotRampHalfWidth+.5f&&q.y>-DepotRampEnd-.4f&&q.y<-DepotSlabHalfZ)return false;
            }
            var c=new Vector2Int(Mathf.FloorToInt(pos.x/Size),Mathf.FloorToInt(pos.y/Size));
            if(TryWildernessRuin(c,out var ruin)&&(ruin.Center-pos).sqrMagnitude<(ruin.Radius+1.5f)*(ruin.Radius+1.5f))return false;
            h=ReclamationNaturalGround(pos);
            return !float.IsNaN(h)&&!float.IsInfinity(h)&&h>SketchRegion.WaterLevel+.5f;
        }

        // Five-parcel cross uses a symmetric 65x65 grid around the actual footprint.
        // Save the actual verified route tree paths for visual clearance and physical QA.
        bool DepotPathsConnected(Vector2Int cell,out Vector2[][] routes)
        {
            routes=null;
            const int minX=-32,maxX=32,minZ=-32,maxZ=32,width=maxX-minX+1,height=maxZ-minZ+1;
            const float step=3;
            var center=DepotCenter(cell);
            int count=width*height;
            var available=new sbyte[count];var heights=new float[count];var parent=new int[count];
            for(int i=0;i<count;i++)parent[i]=-2;
            var targets=new int[DepotOffsets.Length];
            for(int i=0;i<targets.Length;i++)
                targets[i]=(DepotOffsets[i].y*16-8-minZ)*width+DepotOffsets[i].x*16+Mathf.RoundToInt(depotRampX[i]/step)-minX;
            Vector2 Point(int id)=>center+new Vector2((id%width+minX)*step,(id/width+minZ)*step);
            bool Walk(int id){
                if(available[id]!=0)return available[id]>0;
                bool ok=DepotNaturalWalkPoint(Point(id),cell,out float h);
                heights[id]=h;available[id]=(sbyte)(ok?1:-1);return ok;
            }
            if(!Walk(targets[0]))return false;
            var queue=new Queue<int>(count);queue.Enqueue(targets[0]);parent[targets[0]]=-1;
            int[] offsets={-1,1,-width,width};
            while(queue.Count>0)
            {
                bool all=true;
                foreach(int target in targets)if(parent[target]==-2){all=false;break;}
                if(all){
                    routes=new Vector2[targets.Length][];
                    for(int i=0;i<targets.Length;i++){
                        var path=new List<Vector2>();
                        for(int node=targets[i];node>=0;node=parent[node])path.Add(Point(node));
                        path.Reverse();routes[i]=path.ToArray();
                    }
                    return true;
                }
                int at=queue.Dequeue();var p=Point(at);
                foreach(int d in offsets){
                    if((d==-1&&at%width==0)||(d==1&&at%width==width-1))continue;
                    int to=at+d;if(to<0||to>=count||parent[to]!=-2||!Walk(to))continue;
                    var mid=(p+Point(to))*.5f;
                    if(!DepotNaturalWalkPoint(mid,cell,out float h))continue;
                    if(Mathf.Abs(heights[at]-h)>1.5f*DepotRampGrade||Mathf.Abs(heights[to]-h)>1.5f*DepotRampGrade)continue;
                    parent[to]=at;queue.Enqueue(to);
                }
            }
            return false;
        }

        void PrepareStorageDepot()
        {
            if(depotPlanned||!IsSketch||WorldLayoutVersion<StorageDepotLayout)return;
            depotPlanned=true;
            PrepareRadtownProposals();
            var rng=new System.Random(unchecked(seed*101+104741));
            int minX=WorldBounds.MinX/Size+3,maxX=WorldBounds.MaxX/Size-3,
                minZ=WorldBounds.MinZ/Size+3,maxZ=WorldBounds.MaxZ/Size-3;
            var unique=new HashSet<Vector2Int>();var candidates=new List<Vector2Int>(DepotCandidateBudget);
            var surveys=new Dictionary<Vector2Int,DepotCellSurvey>();
            int[] rejected=new int[10],fineReject=new int[4];int fine=0,paths=0,examined=0;
            void Add(Vector2Int c){
                if(candidates.Count<DepotCandidateBudget&&c.x>=minX&&c.x<maxX&&c.y>=minZ&&c.y<maxZ&&unique.Add(c))candidates.Add(c);
            }
            // Storage site has no road-proximity constraint: retain its original
            // 850 seeded candidates before deterministic terrain-corridor fallback.
            for(int i=0;i<850;i++)Add(new Vector2Int(rng.Next(minX,maxX),rng.Next(minZ,maxZ)));
            int strictCount=candidates.Count;
            bool Candidate(Vector2Int cell,float limit){
                examined++;
                var center=DepotCenter(cell);
                foreach(var site in Sites.Points)
                    if((DepotCenter(site.Cell)-center).sqrMagnitude<520f*520f){rejected[1]++;return false;}
                if(DepotEarlierReserved(center,210f)){rejected[1]++;return false;}
                for(int n=0;n<DepotOffsets.Length;n++){
                    var c=cell+DepotOffsets[n];
                    if(!surveys.TryGetValue(c,out var s)){
                        if(surveys.Count>=DepotSurveyBudget){rejected[8]++;return false;}
                        s=SurveyDepotCell(c);surveys.Add(c,s);
                    }
                    if(!s.Valid){rejected[s.Rejection]++;return false;}
                    if(s.High-s.Low>limit){rejected[4]++;return false;}
                    depotDeck[n]=s.High+.08f;depotLow[n]=s.Low;
                }
                if(fine>=DepotFineBudget){rejected[8]++;return false;}
                fine++;
                if(!ConfirmDepotTerrain(cell,limit,fineReject)){rejected[6]++;return false;}
                paths++;
                if(!DepotPathsConnected(cell,out var routes)){rejected[7]++;return false;}
                depotCell=cell;depotFound=true;depotWalkRoutes=routes;IndexDepotRoutes(routes);
                Debug.Log($"Depot survey seed={seed} accepted={cell} reliefLimit={limit:F2} candidates={examined} cells={surveys.Count} fine={fine} paths={paths} nodes={routes[0].Length}/{routes[1].Length}/{routes[2].Length}/{routes[3].Length}/{routes[4].Length} rampX={string.Join("/",depotRampX)} rejects site/parcel/protected/relief/ramp/fine/path/budget={string.Join("/",new[]{rejected[1],rejected[2],rejected[3],rejected[4],rejected[5],rejected[6],rejected[7],rejected[8]})} fine protected/relief/ramp={fineReject[1]}/{fineReject[2]}/{fineReject[3]}");
                return true;
            }
            for(int i=0;i<strictCount&&fine<15;i++)if(Candidate(candidates[i],DepotStrictRelief))return;
            void Corridor(Vector2[][] lines,int cap){
                foreach(var route in lines)
                for(int i=1;i<route.Length&&candidates.Count<cap;i++){
                    var a=route[i-1];var v=route[i]-a;float length=v.magnitude;
                    if(length<1)continue;
                    var normal=new Vector2(-v.y,v.x)/length;
                    int slices=Mathf.Max(1,Mathf.CeilToInt(length/96));
                    for(int j=0;j<slices&&candidates.Count<cap;j++){
                        var p=a+v*((j+.5f)/slices);
                        foreach(float distance in new[]{120f,168f,216f,264f})
                        for(int side=-1;side<=1;side+=2){
                            var q=p+normal*(distance*side);
                            Add(new Vector2Int(Mathf.FloorToInt(q.x/Size),Mathf.FloorToInt(q.y/Size)));
                        }
                    }
                }
            }
            Corridor(Sketch.Roads,2600);Corridor(Sketch.Boundary,3400);
            int width=maxX-minX,total=width*(maxZ-minZ);
            int index=rng.Next(total),stride=rng.Next(1,total);
            while(ReclamationGcd(stride,total)!=1){stride++;if(stride>=total)stride=1;}
            for(int i=0;i<total&&candidates.Count<DepotCandidateBudget;i++){
                Add(new Vector2Int(minX+index%width,minZ+index/width));index=(index+stride)%total;
            }
            // Strict 2.65m gets first opportunity. The bounded second pass accepts up to
            // 4m natural slab relief only with verified exact ramp geometry and route.
            foreach(var c in candidates){
                if(surveys.Count>=DepotSurveyBudget||fine>=DepotFineBudget)break;
                if(Candidate(c,DepotEngineeredRelief))return;
            }
            Debug.LogWarning($"Depot survey seed={seed} no safe candidate; candidates={examined} cells={surveys.Count} fine={fine} paths={paths} rejects site/parcel/protected/relief/ramp/fine/path/budget={string.Join("/",new[]{rejected[1],rejected[2],rejected[3],rejected[4],rejected[5],rejected[6],rejected[7],rejected[8]})} fine protected/relief/ramp={fineReject[1]}/{fineReject[2]}/{fineReject[3]}");
        }
        int StorageDepotParcel(Vector2Int cell)
        {
            if(!depotFound)return -1;
            for(int i=0;i<DepotOffsets.Length;i++)if(cell==depotCell+DepotOffsets[i])return i;
            return -1;
        }
        bool StorageDepotReserved(Vector2 p,float margin=0)
        {
            if(!depotFound)return false;
            for(int n=0;n<DepotOffsets.Length;n++)
            {
                var d=p-DepotCenter(depotCell+DepotOffsets[n]);
                if(Mathf.Abs(d.x)<=22+margin&&Mathf.Abs(d.y)<=22+margin)return true;
                if(Mathf.Abs(d.x-depotRampX[n])<=DepotRampHalfWidth+.35f+margin&&d.y>=-DepotRampEnd-.35f-margin&&d.y<=-DepotSlabHalfZ+margin)return true;
            }
            return DepotRouteReserved(p,margin);
        }
        internal bool TryStorageDepot(out Vector3 center,out Vector3 gate)
        {
            center=gate=default;if(!depotFound)return false;
            var p=DepotCenter(depotCell);center=new Vector3(p.x,depotDeck[0],p.y);
            var q=p+new Vector2(depotRampX[0],-24);gate=new Vector3(q.x,ReclamationNaturalGround(q),q.y);
            return true;
        }
        internal bool DepotSupportParcel(int n,out Vector3 center,out float rampX)
        {
            center=default;rampX=0;if(!depotFound||n<0||n>=DepotOffsets.Length)return false;
            var p=DepotCenter(depotCell+DepotOffsets[n]);
            center=new Vector3(p.x,depotDeck[n],p.y);rampX=depotRampX[n];return true;
        }
        void AddStorageDepot(RtCatalog c)
        {
            if(TryStorageDepot(out var center,out var gate))
                c.Add("rt_storage_depot","Заброшенный подземный склад",center,gate,"rt_storage_depot");
        }
        static readonly string[] DepotNames={"Спуск в сервисные тоннели","Мастерская хранения","Архив хранения","Складской двор","Бытовой сектор"};
        void BuildStorageDepotParcel(Transform owner,Vector2Int cell,Vector3 origin)
        {
            int n=StorageDepotParcel(cell);if(n<0)return;
            var p=DepotCenter(cell);
            var h=IndustrialArt.Group(owner,"rt_storage_depot_"+n,new Vector3(p.x-origin.x,depotDeck[n]-origin.y,p.y-origin.z));
            var concrete=art.ArchitecturePaint("CrackedConcrete",art.Concrete);
            var sheet=art.ArchitecturePaint("CorrugatedRust",art.Beam);
            var steel=art.ArchitecturePaint("RustSteel",art.Metal);
            var wood=art.ArchitecturePaint("WeatheredPlanks",art.Timber);
            float thick=Mathf.Max(.35f,depotDeck[n]-depotLow[n]+.25f);
            art.Box(h,"Подпорное основание",new Vector3(0,-thick*.5f,0),new Vector3(39.8f,thick,37),concrete,true);
            float front=ReclamationNaturalGround(p+new Vector2(depotRampX[n],-DepotRampEnd))-depotDeck[n];
            var rotation=Quaternion.Euler(-Mathf.Atan2(-front,DepotRampRun)*Mathf.Rad2Deg,0,0);
            var topMidpoint=new Vector3(depotRampX[n],front*.5f,-20.4f);
            var ramp=art.Box(h,"Пандус",topMidpoint-rotation*Vector3.up*.14f,new Vector3(6,.28f,Mathf.Sqrt(DepotRampRun*DepotRampRun+front*front)),concrete,true);
            ramp.transform.localRotation=rotation;
            float signX=depotRampX[n]<0?10f:-10f;
            art.Box(h,"Табличка",new Vector3(signX,1.9f,-18.45f),new Vector3(6.7f,.9f,.12f),steel,true);
            foreach(int s in new[]{-1,1})art.Box(h,"Стойка",new Vector3(signX+s*2.7f,.9f,-18.45f),new Vector3(.14f,1.8f,.14f),steel,true);
            IndustrialArt.Sign(h,DepotNames[n],new Vector3(signX,1.9f,-18.53f),.18f,Color.white);
            if(n==0)
            {
                // Real accessible covered vestibule, not a misleading open world hole.
                art.Box(h,"Задняя стенка вестибюля",new Vector3(0,1.66f,4.7f),new Vector3(11,3.32f,.3f),concrete,true);
                foreach(int s in new[]{-1,1})art.Box(h,"Боковая стенка",new Vector3(s*5.45f,1.66f,0),new Vector3(.3f,3.32f,9.7f),concrete,true);
                art.Box(h,"Перекрытие",new Vector3(0,3.43f,0),new Vector3(11.25f,.22f,9.9f),sheet,true);
                var use=game.PlaceDungeonEntrance(h,new Vector3(0,.02f,2),SectorGame.StorageDepotKey,2,0);
                if(use)use.Label="Спуститься в тоннели хранения";
                art.Lamp(h,new Vector3(0,2.95f,1),new Color(.72f,.81f,.86f),8,1.4f);
                IndustrialArt.Sign(h,"СЛУЖЕБНЫЕ ТОННЕЛИ",new Vector3(0,3.32f,-4.99f),.16f,Color.white);
            }
            else if(n==1||n==2||n==4)
            {
                var b=RadtownBuildingGenerator.Build(h,new RadtownBuildingSettings{Seed=unchecked(seed+104700+n),
                    Width=29,Depth=26,Floors=n==2?2:1,Decay=.49f,
                    Kind=n==2?RadtownBuildingKind.Administrative:RadtownBuildingKind.Depot,
                    Shape=RadtownFootprint.Rectangle,Archetype=n==2?RadtownArchetype.Administration:RadtownArchetype.Railway},
                    new[]{concrete,sheet,wood,RadtownMaterialGenerator.GetMaterials()[3]});
                foreach(var collider in b.Root.GetComponentsInChildren<MeshCollider>(true))
                    if(collider.enabled&&!collider.isTrigger&&collider.sharedMesh&&collider.gameObject.layer==0)collider.gameObject.layer=8;
                for(int f=0;f<b.FloorCount;f++)
                {
                    RadtownLootSocket chosen=null;float best=1e9f;
                    foreach(var socket in b.LootSockets)
                    {
                        float d=Mathf.Abs(h.InverseTransformPoint(socket.Marker.position).y-f*b.FloorHeight);
                        if(d<best){best=d;chosen=socket;}
                    }
                    if(chosen!=null&&best<1.6f)game.PlaceHouseCrate(chosen.Marker,Vector3.zero,"rt_storage_depot/v1/surface/"+n+"/"+f,seed^104733^n^f);
                }
            }
            else
            {
                // Open covered rack floor with real aisles.
                for(int s=-1;s<=1;s+=2)
                for(int i=0;i<3;i++)
                {
                    var position=new Vector3(s*8,0,-10+i*8);
                    for(int k=-1;k<=1;k+=2)art.Box(h,"Стойка навеса",position+new Vector3(k*2,1.6f,0),new Vector3(.18f,3.2f,.18f),steel,true);
                    art.Box(h,"Покрытие навеса",position+Vector3.up*3.2f,new Vector3(4.5f,.14f,4.5f),sheet,true);
                    game.PlaceHouseCrate(h,position+new Vector3(.9f,.03f,0),"rt_storage_depot/v1/yard/"+s+"/"+i,seed^104745^s^i);
                }
            }
        }
    }

    internal sealed partial class Interior
    {
        // This is the existing dungeon instance space (including its LAN room identity and
        // return frame), not an off-screen teleport per room. All corridors within it are physical.
        internal bool IsStorageDepotTunnels=>kind==Location.Dungeon&&game.StorageDepotWorld&&key==SectorGame.StorageDepotKey;
        internal const float DepotTunnelLength=156f,DepotTunnelWidth=44f;
        internal static readonly float[] DepotTunnelRoomCenters={15f,34f,52f,84f,108f,140f};
        void BuildStorageDepotTunnels()
        {
            var h=IndustrialArt.Group(root,"rt_storage_tunnels",Vector3.zero);
            var floor=art.ArchitecturePaint("CrackedConcrete",art.Concrete);
            var wall=art.ArchitecturePaint("DampConcreteMoss",art.Concrete);
            var steel=art.ArchitecturePaint("RustSteel",art.Metal);
            const float hallW=6.4f,height=3.45f,minZ=-3.8f,maxZ=152.2f;
            var positions=DepotTunnelRoomCenters;
            var poweredLights=new List<Light>(36);
            var poweredDiffusers=new List<Renderer>(36);
            StorageDepotAccess power=null;
            void Box(Transform t,string name,Vector3 p,Vector3 s,Material m,bool solid=true)=>art.Box(t,name,p,s,m,solid);
            // Real metal housings, visible lenses and actual local photometric emitters.
            // These deliberately do not use Interior.TubeLight/its B1/global relay list:
            // the depot has its own persistent fuse/power token, independent battery egress.
            void Fixture(Transform owner,string id,Vector3 pos,Color color,float strength,float range,bool emergency,bool point)
            {
                var mount=IndustrialArt.Group(owner,(emergency?"V10 emergency fixture ":"V10 mains fixture ")+id,pos);
                float rise=height-pos.y;
                Box(mount,"Roof attachment plate",new Vector3(0,rise-.035f,0),new Vector3(.42f,.07f,.30f),steel,false);
                Box(mount,"Fixture suspension bracket",new Vector3(0,(rise+.09f)*.5f,0),new Vector3(.08f,rise-.09f,.08f),steel,false);
                Box(mount,"Fixture housing",Vector3.zero,new Vector3(.52f,.18f,.31f),steel,false);
                if(emergency)
                {
                    Box(mount,"Sealed battery enclosure",new Vector3(.41f,0,0),new Vector3(.27f,.20f,.30f),art.Beam,false);
                    Box(mount,"Battery indicator",new Vector3(.41f,-.11f,0),new Vector3(.065f,.025f,.045f),art.Green,false);
                }
                var lens=art.Box(mount,"Fixture diffuser",new Vector3(0,-.12f,0),new Vector3(.40f,.07f,.25f),emergency?art.White:art.Beam);
                var node=IndustrialArt.Group(mount,(emergency?"V10 emergency lamp ":"V10 powered lamp ")+id,new Vector3(0,-.26f,0));
                var light=node.gameObject.AddComponent<Light>();
                light.type=point?LightType.Point:LightType.Spot;
                if(!point)
                {
                    node.localRotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
                    light.spotAngle=150f;light.innerSpotAngle=125f;light.enableSpotReflector=true;
                }
                var hd=HdrpWorldLighting.InitPunctual(light);
                light.lightUnit=point?UnityEngine.Rendering.LightUnit.Lumen:UnityEngine.Rendering.LightUnit.Candela;
                light.intensity=strength;light.range=range;light.color=color;light.useColorTemperature=false;
                light.shadows=LightShadows.Soft;light.enabled=emergency;
                hd.shapeRadius=.12f;hd.volumetricDimmer=.06f;hd.includeForRayTracing=true;
                hd.SetShadowResolutionOverride(false);hd.SetShadowResolutionLevel(0);
                if(!emergency){poweredLights.Add(light);poweredDiffusers.Add(lens.GetComponent<MeshRenderer>());}
            }
            Box(h,"Пол магистрали",new Vector3(0,-.16f,(minZ+maxZ)*.5f),new Vector3(hallW,.32f,maxZ-minZ),floor);
            Box(h,"Свод магистрали",new Vector3(0,height+.13f,(minZ+maxZ)*.5f),new Vector3(hallW+.4f,.26f,maxZ-minZ),wall);
            foreach(float z in new[]{minZ,maxZ})Box(h,"Тупиковая стенка",new Vector3(0,height*.5f,z),new Vector3(hallW,height,.28f),wall);
            // Along each wall, openings coincide exactly with the side rooms. No missing
            // roof, false doors, disconnected branches, or warp between tunnel rooms.
            for(int s=-1;s<=1;s+=2)
            {
                float last=minZ;
                for(int i=0;i<positions.Length;i++)
                {
                    float z=positions[i];
                    if(z-1.42f>last)Box(h,"Стена тоннеля",new Vector3(s*hallW*.5f,height*.5f,(z-1.42f+last)*.5f),
                        new Vector3(.28f,height,z-1.42f-last),wall);
                    Box(h,"Перемычка",new Vector3(s*hallW*.5f,3.12f,z),new Vector3(.28f,.66f,2.84f),steel);
                    last=z+1.42f;
                    float x=s*12.5f;
                    var room=IndustrialArt.Group(h,"rt_storage_tunnel_room_"+s+"_"+i,new Vector3(x,0,z));
                    const float roomW=18.6f,roomD=12.4f;
                    Box(room,"Пол отсека",new Vector3(0,-.16f,0),new Vector3(roomW,.32f,roomD),floor);
                    Box(room,"Перекрытие",new Vector3(0,height+.13f,0),new Vector3(roomW+.3f,.26f,roomD+.3f),wall);
                    Box(room,"Наружная стенка",new Vector3(s*roomW*.5f,height*.5f,0),new Vector3(.28f,height,roomD),wall);
                    foreach(int edge in new[]{-1,1})Box(room,"Боковая стенка",new Vector3(0,height*.5f,edge*roomD*.5f),new Vector3(roomW,height,.28f),wall);
                    IndustrialArt.Sign(h,(i+1).ToString("00")+(s<0?"-L":"-R"),new Vector3(s*(hallW*.5f-.18f),2.82f,z),.14f,Color.white,s<0?90:270);
                    // Real shelves and open aisle; the path from door to credential always clear.
                    for(int j=0;j<3;j++)
                    {
                        float rx=s*(2.5f+j*2.0f);
                        Box(room,"Стеллажная стойка",new Vector3(rx,1.13f,4.3f),new Vector3(.13f,2.26f,1.5f),steel);
                        for(int k=0;k<3;k++)Box(room,"Полка",new Vector3(rx,.42f+k*.72f,4.3f),new Vector3(1.7f,.11f,1.25f),steel);
                    }
                    // Two broad actual high-bays illuminate each large room rather than
                    // one unshadowed ceiling hotspot. Native 3000cd / 10.5m local range.
                    for(int j=0;j<2;j++)
                        Fixture(room,"room/"+s+"/"+i+"/"+j,new Vector3(j==0?-4.5f:4.5f,height-.24f,0),
                            new Color(.86f,.91f,.94f),3000f,10.5f,false,false);
                    // Before mains restoration, the three progression stations retain
                    // a real nearby battery diffuser so the player can find the tokens.
                    if((s<0&&i==0)||(s>0&&(i==1||i==2)))
                        Fixture(room,"station/"+s+"/"+i,new Vector3(s*3,height-.32f,-1.8f),
                            new Color(1f,.84f,.60f),3500f,6f,true,true);
                    if(i>=2)game.PlaceHouseCrate(room,new Vector3(s*4.2f,0,-3.3f),key+"/room/"+s+"/"+i,interiorSeed^((s+2)*997+i*71));
                    if(s<0&&i==0||s>0&&i==1)
                    {
                        string part=i==0?"card":"fuse";
                        var t=IndustrialArt.Group(room,"rt_storage_token_"+part,new Vector3(s*3,0,-1.8f));
                        var marker=t.gameObject.AddComponent<StorageDepotAccess>();marker.Part=part;
                        Box(t,"Опора",new Vector3(0,.5f,0),new Vector3(.52f,1,.48f),steel);
                        Box(t,"Столешница",new Vector3(0,1.025f,0),new Vector3(.76f,.07f,.69f),floor);
                        var token=art.Box(t,part=="card"?"Карта склада":"Предохранитель",new Vector3(0,1.1f,0),
                            part=="card"?new Vector3(.16f,.018f,.098f):new Vector3(.24f,.09f,.09f),art.Amber);
                        marker.Token=token;
                        marker.Use=game.Attach(t,new Vector3(0,1.14f,0),part=="card"?"Взять карту склада":"Взять предохранитель",
                            ActionKind.StorageDepotAccess,key+"/"+part,part);
                        marker.Refresh(game,true);
                    }
                    if(s>0&&i==2)
                    {
                        var t=IndustrialArt.Group(room,"rt_storage_power",new Vector3(s*3,0,-1.8f));
                        Box(t,"Локальный распределительный щит",new Vector3(0,.95f,0),new Vector3(.9f,1.9f,.38f),steel);
                        power=t.gameObject.AddComponent<StorageDepotAccess>();power.Part="power";
                        power.Use=game.Attach(t,new Vector3(0,1.2f,-.27f),"Вставить предохранитель",ActionKind.StorageDepotAccess,key+"/power","power");
                    }
                }
                Box(h,"Стена тоннеля",new Vector3(s*hallW*.5f,height*.5f,(maxZ+last)*.5f),new Vector3(.28f,height,maxZ-last),wall);
            }
            foreach(int z in new[]{0,15,34,52,68,84,108,140})
                art.Pipe(h,new Vector3(-2.51f,3.02f,z-2.5f),new Vector3(-2.51f,3.02f,z+2.5f),.19f,steel);
            // Whole 156m physical passage, no 15–32m pitch gaps in emergency lighting.
            for(int i=0;i<16;i++)
                Fixture(h,"aisle-battery/"+i,new Vector3(0,3.05f,i*10f),new Color(1f,.82f,.57f),1100f,8f,true,false);
            // The closed deep leaf at Z65 blocks the rear aisle lamp. Two actual
            // public-side battery diffusers wash the leaf/reader/standing approach
            // independently of local mains, with short unobstructed physical paths.
            for(int side=-1;side<=1;side+=2)
                Fixture(h,"gate-public/"+side,new Vector3(side*2.15f,3.05f,63.15f),
                    new Color(1f,.84f,.60f),3500f,5.5f,true,true);
            for(int i=0;i<12;i++)
                Fixture(h,"aisle-mains/"+i,new Vector3(0,3.19f,4f+i*13f),new Color(.87f,.92f,.95f),2200f,11f,false,false);
            art.Portal(h,new Vector3(0,0,minZ+.28f),art.Green);
            game.Attach(h,new Vector3(0,1.22f,minZ+.42f),"Подняться на поверхность",ActionKind.Exit,key+"/exit").Hold=.6f;
            IndustrialArt.Sign(h,"ВЫХОД",new Vector3(0,2.79f,minZ+.39f),.16f,Color.white,180);
            // Physical single gate separates public service rooms from sealed deep storage.
            var gateRoot=IndustrialArt.Group(h,"rt_storage_gate",new Vector3(0,0,65));
            Box(gateRoot,"Верхний фрамужный пояс",new Vector3(0,3.14f,0),new Vector3(hallW,.62f,.35f),wall);
            var leaf=art.Box(gateRoot,"Ворота хранилища",new Vector3(0,1.42f,0),new Vector3(hallW,2.84f,.24f),steel,true);
            var door=new Door(leaf.transform,leaf.GetComponent<Collider>());doors.Add(door);
            var markerGate=gateRoot.gameObject.AddComponent<StorageDepotAccess>();markerGate.Part="gate";markerGate.Gate=door;
            Box(gateRoot,"Панель доступа",new Vector3(2.97f,1.22f,-.43f),new Vector3(.31f,.45f,.13f),art.Amber);
            markerGate.Use=game.Attach(gateRoot,new Vector3(2.86f,1.22f,-.58f),"Открыть глубокое хранилище",ActionKind.StorageDepotAccess,key+"/gate","gate");
            markerGate.Refresh(game,true);
            if(power)
            {
                power.PowerLights=poweredLights.ToArray();power.PowerDiffusers=poweredDiffusers.ToArray();
                power.PowerOnMaterial=art.White;power.PowerOffMaterial=art.Beam;
                power.Refresh(game,true);
            }
        }
    }

    internal sealed partial class SectorGame
    {
        internal const string StorageDepotKey="rt_storage_depot/v1/tunnels";
        internal bool StorageDepotWorld=>state!=null&&state.worldLayoutVersion>=ZoneWorld.StorageDepotLayout;
        bool StorageDepotActive=>StorageDepotWorld&&location==Location.Dungeon&&interior!=null&&interior.IsStorageDepotTunnels;
        // Exact actual V10 corridor/side-room camera envelope (floor, roof, wall
        // thickness and 2.84m apertures). Existing dungeons never supply adaptation.
        float StorageDepotEyeExposure(Vector3 cameraPosition)
        {
            if(!StorageDepotActive||!interior.Structure||!interior.Structure.gameObject.activeInHierarchy)return float.NaN;
            var at=interior.Structure.InverseTransformPoint(cameraPosition);
            if(at.y<=0f||at.y>=3.45f)return float.NaN;
            float x=Mathf.Abs(at.x);
            bool hall=x<3.06f&&at.z> -3.66f&&at.z<152.06f;
            float roomWeight=0f;
            bool room=false,aperture=false;
            foreach(float center in Interior.DepotTunnelRoomCenters)
            {
                float side=Mathf.Abs(at.z-center);
                if(x>=3.06f&&x<=3.34f&&side<1.42f&&at.y<2.79f)aperture=true;
                if(x>=3.2f&&x<21.66f&&side<6.06f)
                {
                    room=true;
                    float edge=Mathf.Min(x-3.2f,Mathf.Min(21.66f-x,Mathf.Min(6.06f-side,3.45f-at.y)));
                    roomWeight=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(edge));
                }
            }
            if(!hall&&!room&&!aperture)return float.NaN;
            if(!StorageDepotMarked("power"))return 3.6f;
            return Mathf.Lerp(4.2f,5.25f,roomWeight);
        }
        bool StorageDepotAllowsPoint(Vector3 at)=>!StorageDepotActive||
            interior.Structure.InverseTransformPoint(at).z<64.80f||StorageDepotMarked("gate");
        static string DepotToken(string part)=>StorageDepotKey+"/progress/"+part;
        internal bool StorageDepotMarked(string part)=>lanGuestWorld?GuestStorageDepotMarked(part):collected.Contains(DepotToken(part));
        void ActivateStorageDepot(Interaction action)
        {
            if(!StorageDepotActive||action==null)return;
            var marker=action.GetComponentInParent<StorageDepotAccess>();
            if(!marker||marker.Use!=action||!marker.transform.IsChildOf(interior.Structure))return;
            string part=marker.Part;
            if(part!="card"&&part!="fuse"&&part!="power"&&part!="gate")return;
            if(!StorageDepotAllowsPoint(PlayerPosition))return;
            if(lanGuestWorld){Notice("Доступ к туннелям открывает создатель мира.");return;}
            if(StorageDepotMarked(part)){Notice("Уже выполнено.");return;}
            if(part=="power"&&!StorageDepotMarked("fuse")){Notice("Нужен предохранитель из второго отсека.");return;}
            if(part=="gate"&&(!StorageDepotMarked("card")||!StorageDepotMarked("power")))
            {Notice("Нужны карта склада и питание локальной линии.");return;}
            string token=DepotToken(part);collected.Add(token);
            if(!lanGuestWorld)
            {
                var oldFound=state.found;var oldKnown=state.known;
                state.found=new List<string>(collected);state.known=new List<string>(known);
                if(!WriteCurrentCheckpoint()){collected.Remove(token);state.found=oldFound;state.known=oldKnown;Notice("Не удалось сохранить доступ.");return;}
            }
            CommitStorageDepotProgress();marker.Refresh(this,false);Sound("relay",.6f);
            Notice(part=="gate"?"Глубокое хранилище открыто.":part=="power"?"Локальное питание восстановлено.":part=="card"?"Карта склада сохранена.":"Предохранитель получен.");
        }
        string StorageDepotObjective()
        {
            if(!StorageDepotMarked("card"))return "Карта склада находится в первом левом отсеке (01-L).";
            if(!StorageDepotMarked("fuse"))return "Предохранитель во втором правом отсеке (02-R).";
            if(!StorageDepotMarked("power"))return "Распределительный щит в отсеке 03-R. Установите предохранитель.";
            if(!StorageDepotMarked("gate"))return "Пройдите к воротам глубокого хранилища и приложите карту.";
            return "Осмотрите дальние отсеки. Подъём на поверхность в начале центральной галереи.";
        }
    }
}
