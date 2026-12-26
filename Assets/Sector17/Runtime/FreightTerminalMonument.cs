using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal sealed class FreightCargoMeshLease:MonoBehaviour
    {
        internal Mesh Shell,Leaf;
        void OnDestroy(){if(Shell)Destroy(Shell);if(Leaf)Destroy(Leaf);}
    }

    // Authored hollow ISO-scale cargo shell. Vertices form genuine corrugations, end frame,
    // floor, roof and rear skin; the front is intentionally OPEN, not a hollow cube impostor.
    internal static class FreightCargoShell
    {
        internal const float Length=6.06f,Width=2.44f,Height=2.59f;
        sealed class Builder
        {
            readonly List<Vector3> v=new List<Vector3>(4200);
            readonly List<Vector2> uv=new List<Vector2>(4200);
            readonly List<int>[] tri={new List<int>(),new List<int>(),new List<int>()};
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat)
            {
                int n=v.Count;
                v.Add(a);v.Add(b);v.Add(c);v.Add(d);
                var norm=Vector3.Cross(b-a,d-a);norm=new Vector3(Mathf.Abs(norm.x),Mathf.Abs(norm.y),Mathf.Abs(norm.z));
                Vector2 Uv(Vector3 p)=>norm.x>norm.y&&norm.x>norm.z?new Vector2(p.z,p.y)*.5f:norm.z>norm.y?new Vector2(p.x,p.y)*.5f:new Vector2(p.x,p.z)*.5f;
                uv.Add(Uv(a));uv.Add(Uv(b));uv.Add(Uv(c));uv.Add(Uv(d));
                tri[mat].Add(n);tri[mat].Add(n+1);tri[mat].Add(n+2);
                tri[mat].Add(n);tri[mat].Add(n+2);tri[mat].Add(n+3);
            }
            internal void Two(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat)
            {Face(a,b,c,d,mat);Face(d,c,b,a,mat);}
            internal void Beam(Vector3 p,Vector3 size,int mat)
            {
                Vector3 e=size*.5f;
                Vector3 At(int x,int y,int z)=>p+new Vector3(e.x*x,e.y*y,e.z*z);
                Face(At(-1,-1,1),At(1,-1,1),At(1,1,1),At(-1,1,1),mat);
                Face(At(1,-1,-1),At(-1,-1,-1),At(-1,1,-1),At(1,1,-1),mat);
                Face(At(-1,-1,-1),At(-1,-1,1),At(-1,1,1),At(-1,1,-1),mat);
                Face(At(1,-1,1),At(1,-1,-1),At(1,1,-1),At(1,1,1),mat);
                Face(At(-1,1,1),At(1,1,1),At(1,1,-1),At(-1,1,-1),mat);
                Face(At(-1,-1,-1),At(1,-1,-1),At(1,-1,1),At(-1,-1,1),mat);
            }
            internal Mesh Finish(string name)
            {
                var m=new Mesh{name=name};
                m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=3;
                for(int i=0;i<3;i++)m.SetTriangles(tri[i],i);
                m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();return m;
            }
        }
        internal static Mesh CreateShell()
        {
            var b=new Builder();
            const float X=Width*.5f,Z=Length*.5f;
            // Each rib has two narrow sloped returns and two plate faces, form true shadows.
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<96;i++)
                {
                    float z0=-Z+Length*i/96,z1=-Z+Length*(i+1)/96;
                    float a=side*(X-((i%4==0||i%4==3)?.063f:0));
                    float c=side*(X-(((i+1)%4==0||(i+1)%4==3)?.063f:0));
                    b.Two(new Vector3(a,.15f,z0),new Vector3(c,.15f,z1),new Vector3(c,Height-.11f,z1),new Vector3(a,Height-.11f,z0),0);
                }
                b.Beam(new Vector3(side*(X-.055f),.1f,0),new Vector3(.11f,.18f,Length),1);
                b.Beam(new Vector3(side*(X-.055f),Height-.065f,0),new Vector3(.11f,.13f,Length),1);
                for(int end=-1;end<=1;end+=2)b.Beam(new Vector3(side*(X-.072f),Height*.5f,end*(Z-.07f)),new Vector3(.144f,Height,.145f),1);
            }
            // Roof and rear skins are separate, with no front face.
            for(int i=0;i<40;i++)
            {
                float x0=-X+Width*i/40,x1=-X+Width*(i+1)/40;
                float z0=Z-((i%4==0||i%4==3)?.045f:0);
                float z1=Z-(((i+1)%4==0||(i+1)%4==3)?.045f:0);
                b.Two(new Vector3(x0,.15f,z0),new Vector3(x1,.15f,z1),new Vector3(x1,Height-.1f,z1),new Vector3(x0,Height-.1f,z0),0);
                float y0=Height-((i%4==0||i%4==3)?.035f:0),y1=Height-(((i+1)%4==0||(i+1)%4==3)?.035f:0);
                b.Two(new Vector3(x0,y0,-Z),new Vector3(x1,y1,-Z),new Vector3(x1,y1,Z),new Vector3(x0,y0,Z),0);
            }
            for(int i=0;i<12;i++)
                b.Beam(new Vector3(0,.084f,-Z+(i+.5f)*Length/12),new Vector3(Width-.12f,.09f,Length/12-.006f),2);
            foreach(float z in new[]{-Z+.07f,Z-.07f})
            {
                b.Beam(new Vector3(0,.07f,z),new Vector3(Width,.14f,.14f),1);
                b.Beam(new Vector3(0,Height-.07f,z),new Vector3(Width,.14f,.14f),1);
            }
            return b.Finish("Freight container | corrugated hollow shell");
        }
        internal static Mesh CreateLeaf()
        {
            var b=new Builder();
            const float w=Width*.5f-.072f;
            for(int i=0;i<32;i++)
            {
                float x0=i*w/32,x1=(i+1)*w/32;
                float z0=(i%4==0||i%4==3)?.02f:.052f,z1=((i+1)%4==0||(i+1)%4==3)?.02f:.052f;
                b.Two(new Vector3(x0,.13f,z0),new Vector3(x1,.13f,z1),new Vector3(x1,Height-.13f,z1),new Vector3(x0,Height-.13f,z0),0);
            }
            b.Beam(new Vector3(.035f,Height*.5f,.03f),new Vector3(.07f,Height-.18f,.09f),1);
            b.Beam(new Vector3(w-.035f,Height*.5f,.03f),new Vector3(.07f,Height-.18f,.09f),1);
            foreach(float y in new[]{.12f,Height-.12f})b.Beam(new Vector3(w*.5f,y,.03f),new Vector3(w,.11f,.09f),1);
            for(int i=0;i<2;i++)b.Beam(new Vector3(w*(.28f+i*.42f),Height*.5f,.087f),new Vector3(.036f,Height-.37f,.043f),1);
            return b.Finish("Freight open door | corrugated and framed");
        }
        static void Collision(Transform root,Vector3 p,Vector3 size)
        {
            var hit=root.gameObject.AddComponent<BoxCollider>();hit.center=p;hit.size=size;root.gameObject.layer=8;
        }
        static void Visual(Transform t,Mesh mesh,Material[] mats)
        {t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mats;}
        internal static Transform Build(Transform parent,Vector3 at,float yaw,FreightCargoMeshLease lease,Material[] mats)
        {
            var c=IndustrialArt.Group(parent,"rt_freight_container_open",at);
            c.localRotation=Quaternion.Euler(0,yaw,0);
            Visual(c,lease.Shell,mats);
            const float X=Width*.5f,Z=Length*.5f;
            foreach(int s in new[]{-1,1})
                Collision(c,new Vector3(s*(X-.052f),Height*.5f,0),new Vector3(.104f,Height,Length));
            Collision(c,new Vector3(0,.067f,0),new Vector3(Width,.134f,Length));
            Collision(c,new Vector3(0,Height-.052f,0),new Vector3(Width,.104f,Length));
            Collision(c,new Vector3(0,Height*.5f,Z-.05f),new Vector3(Width,Height,.1f));
            foreach(int s in new[]{-1,1})
            {
                // Both open leaves are real visible independent pieces hinged OUTSIDE the entrance.
                var hinge=IndustrialArt.Group(c,"Открытая створка",new Vector3(s*(X-.05f),0,-Z+.055f));
                hinge.localRotation=Quaternion.Euler(0,s<0?104f:76f,0);
                Visual(hinge,lease.Leaf,mats);
                Collision(hinge,new Vector3(Width*.25f-.04f,Height*.5f,.035f),new Vector3(Width*.5f-.072f,Height-.12f,.095f));
            }
            return c;
        }
    }

    internal sealed partial class ZoneWorld
    {
        internal const int FreightTerminalLayout=9;
        // Exact streamed hollow shells, not the whole port or static planned cells.
        // At most sixteen active roots; dead chunk references are pruned on query.
        readonly List<Transform> freightCargoEyeRoots=new List<Transform>(16);
        internal int FreightCargoEyeRootCount=>freightCargoEyeRoots.Count;
        internal float FreightCargoExposureWeight(Vector3 cameraPosition)
        {
            if(WorldLayoutVersion<FreightTerminalLayout)return 0f;
            float weight=0f;
            for(int i=freightCargoEyeRoots.Count-1;i>=0;i--)
            {
                var root=freightCargoEyeRoots[i];
                if(!root){freightCargoEyeRoots.RemoveAt(i);continue;}
                if(!root.gameObject.activeInHierarchy)continue;
                // Collision.Build defines the actual floor top .134, roof underside
                // Height-.104, side wall thickness .104 and rear wall .10.
                var at=root.InverseTransformPoint(cameraPosition);
                float halfWidth=FreightCargoShell.Width*.5f-.104f;
                float halfLength=FreightCargoShell.Length*.5f;
                if(Mathf.Abs(at.x)>=halfWidth||at.y<=.134f||at.y>=FreightCargoShell.Height-.104f||
                    at.z<=-halfLength||at.z>=halfLength-.10f)continue;
                // No adaptation outside the open entrance. Ease in over 1.2m of
                // actual interior depth; a player can walk out without a camera jump.
                weight=Mathf.Max(weight,Mathf.SmoothStep(0f,1f,Mathf.Clamp01((at.z+halfLength)/1.2f)));
            }
            return weight;
        }
        static readonly Vector2Int[] TerminalOffsets={Vector2Int.zero,Vector2Int.left,Vector2Int.right,new Vector2Int(2,0),Vector2Int.up,Vector2Int.down};
        bool terminalScanned,terminalFound;
        Vector2Int terminalCell;
        readonly float[] terminalDeck=new float[6],terminalLow=new float[6],terminalRampX=new float[6];
        // Real ramp remains 7m wide and 3.8m long. Offset options keep it
        // within the existing slab edge and exactly on the 3m route grid.
        static readonly float[] FreightRampOffsets={0,3,-3,6,-6,9,-9,12,-12};
        static Vector2 TerminalCenter(Vector2Int c)=>new Vector2((c.x+.5f)*Size,(c.y+.5f)*Size);
        // V7 planning is finalized first. Freight never participates in earlier planning
        // (including eager Radtown proposals), even when their callbacks query reservations.
        bool TerminalEarlierReserved(Vector2 p,float margin)=>ReclamationReserved(p,margin);
        internal void EnsureFreightPrepared()
        {
            if(!IsSketch||WorldLayoutVersion<FreightTerminalLayout)return;
            EnsureReclamationPrepared();
            PrepareFreightTerminal();
        }
        const int FreightSurveyBudget=26000,FreightFineBudget=132,FreightCandidateBudget=16000;
        const float FreightStrictRelief=2.65f,FreightEngineeredRelief=4f,FreightRampGrade=.82f;
        const float FreightSlabHalfX=19.9f,FreightSlabHalfZ=18.5f,FreightRampHalfWidth=3.5f,FreightRampEnd=22.3f;
        const float FreightRampRun=FreightRampEnd-FreightSlabHalfZ;
        struct FreightCellSurvey { internal bool Valid;internal float Low,High;internal int Rejection; }
        Vector2[][] terminalWalkRoutes=Array.Empty<Vector2[]>();
        internal Vector2[][] FreightWalkRoutes=>terminalWalkRoutes;
        readonly Dictionary<Vector2Int,List<(Vector2 A,Vector2 B)>> terminalRouteCells=new Dictionary<Vector2Int,List<(Vector2,Vector2)>>();
        void IndexFreightRoutes(Vector2[][] routes)
        {
            terminalRouteCells.Clear();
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
                    if(!terminalRouteCells.TryGetValue(c,out var list)){list=new List<(Vector2,Vector2)>();terminalRouteCells.Add(c,list);}
                    list.Add((a,b));
                }
            }
        }
        bool FreightRouteReserved(Vector2 p,float margin)
        {
            var origin=TerminalCenter(terminalCell);float reach=margin+1.15f;
            if(p.x<origin.x-96-reach||p.x>origin.x+144+reach||p.y<origin.y-96-reach||p.y>origin.y+96+reach)return false;
            int minX=Mathf.FloorToInt((p.x-reach)/Size),maxX=Mathf.FloorToInt((p.x+reach)/Size);
            int minZ=Mathf.FloorToInt((p.y-reach)/Size),maxZ=Mathf.FloorToInt((p.y+reach)/Size);
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
                if(terminalRouteCells.TryGetValue(new Vector2Int(x,z),out var list))
                    foreach(var edge in list)
                    {
                        var v=edge.B-edge.A;float t=Mathf.Clamp01(Vector2.Dot(p-edge.A,v)/v.sqrMagnitude);
                        if((p-(edge.A+v*t)).sqrMagnitude<=reach*reach)return true;
                    }
            return false;
        }

        bool FreightClearPoint(Vector2 q,float railMargin=8f)
        {
            if(!WorldBounds.Contains(q,2))return false;
            Sketch.Sample(q,out float water,out float road,out float rail);
            return water<=-8&&road<=-6&&rail<=-8&&!SketchOccupied(q)&&!SketchUrbanObstacle(q,5)&&
                !RailRoadsideReserved(q,railMargin)&&!RoadWreckReserved(q,4)&&(!MetroAvailable||!MetroEntranceReserved(q,5))&&!TerminalEarlierReserved(q,5);
        }

        FreightCellSurvey SurveyFreightCell(Vector2Int cell)
        {
            if(!WorldBounds.ContainsCell(cell)||cell==Vector2Int.zero||Sites.Parcel(cell)>=0||ResearchParcel(cell)||
                radtownPlans.ContainsKey(cell)||TryWildernessRuin(cell,out _))
                return new FreightCellSurvey{Rejection=2};
            var p=TerminalCenter(cell);
            float high=float.NegativeInfinity,low=float.PositiveInfinity;
            bool Add(Vector2 q)
            {
                if(!FreightClearPoint(q))return false;
                float h=UnshapedFactionHeight(q.x,q.y);
                if(float.IsNaN(h)||float.IsInfinity(h))return false;
                high=Mathf.Max(high,h);low=Mathf.Min(low,h);return true;
            }
            if(!Add(p))return new FreightCellSurvey{Rejection=3};
            for(int z=-20;z<=20;z+=10)
            for(int x=-20;x<=20;x+=10)
            {
                if(x!=0||z!=0){
                    if(!FreightClearPoint(p+new Vector2(x,z))||
                        !Add(p+new Vector2(Mathf.Clamp(x,-FreightSlabHalfX,FreightSlabHalfX),
                            Mathf.Clamp(z,-FreightSlabHalfZ,FreightSlabHalfZ))))return new FreightCellSurvey{Rejection=3};
                }
                if(high-low>FreightEngineeredRelief||low<SketchRegion.WaterLevel+.5f)return new FreightCellSurvey{Rejection=4};
            }
            // Slab relief and ramp grade are independent. The ramp does not need
            // to be as flat as the slab, but its entire width must meet the real ground.
            bool possibleRamp=false;
            foreach(float x in FreightRampOffsets){
                float ramp=ReclamationNaturalGround(p+new Vector2(x,-FreightRampEnd));
                if(float.IsNaN(ramp)||float.IsInfinity(ramp)||ramp<SketchRegion.WaterLevel+.5f)continue;
                // Fine deck max may rise above coarse max, but cannot exceed
                // coarse low + 4m. Only reject physically impossible grade here.
                if(high+.08f-ramp>FreightRampRun*FreightRampGrade||
                    ramp-(low+FreightEngineeredRelief+.08f)>FreightRampRun*FreightRampGrade)continue;
                bool clear=true;
                for(int j=-1;j<=1;j++)
                    if(!FreightClearPoint(p+new Vector2(x+j*FreightRampHalfWidth,-FreightRampEnd))){clear=false;break;}
                if(clear){possibleRamp=true;break;}
            }
            if(!possibleRamp)return new FreightCellSurvey{Rejection=5};
            return new FreightCellSurvey{Valid=true,Low=low,High=high};
        }

        // A linear triangle's largest intrusion through a planar ramp occurs on a
        // vertex of its intersection polygon. Sample all triangle vertices inside
        // the 7x3.8m strip and all triangle-edge/strip-edge intersections, including
        // the real mesh diagonals. There is no missed high vertex between probe lanes.
        bool ConfirmFreightRamp(Vector2 center,float deck)
        {
            const float stride=Size/(float)Grid;
            float end=ReclamationNaturalGround(center+new Vector2(0,-FreightRampEnd));
            if(float.IsNaN(end)||float.IsInfinity(end)||end<SketchRegion.WaterLevel+.5f||
                Mathf.Abs(deck-end)>FreightRampRun*FreightRampGrade)return false;
            float left=-FreightRampHalfWidth,right=FreightRampHalfWidth,bottom=-FreightRampEnd,top=-FreightSlabHalfZ;
            bool Sample(Vector2 local)
            {
                if(local.x<left-.001f||local.x>right+.001f||local.y<bottom-.001f||local.y>top+.001f)return true;
                var q=center+local;if(!FreightClearPoint(q))return false;
                float h=ReclamationNaturalGround(q),t=Mathf.Clamp01((local.y-bottom)/FreightRampRun);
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
            Vector2 approach=center+new Vector2(0,-24f),rampFront=center+new Vector2(0,-FreightRampEnd);
            float prev=ReclamationNaturalGround(approach);
            if(!FreightClearPoint(approach)||prev<SketchRegion.WaterLevel+.5f||float.IsNaN(prev)||float.IsInfinity(prev))return false;
            for(int j=1;j<=2;j++){
                var q=Vector2.Lerp(approach,rampFront,j*.5f);float h=ReclamationNaturalGround(q);
                if(!FreightClearPoint(q)||float.IsNaN(h)||float.IsInfinity(h)||h<SketchRegion.WaterLevel+.5f||
                    Mathf.Abs(h-prev)>(24f-FreightRampEnd)*.5f*FreightRampGrade)return false;
                prev=h;
            }
            return true;
        }

        // Exact vertical extrema of the actual 1.5m linear triangle surface
        // CLIPPED to the 39.8 x 37m slab footprint. Outside grid vertices are
        // still protected, but a height outside the slab cannot set its relief
        // or deck altitude. Each clipped polygon extrema is an inside grid
        // vertex, rectangle corner, or grid/diagonal intersection on an edge.
        bool ConfirmFreightSlab(Vector2 center,float limit,out float low,out float high,out int why)
        {
            const float stride=Size/(float)Grid;
            float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            int failure=0;low=high=0;why=0;
            bool Add(Vector2 q)
            {
                if(!FreightClearPoint(q)){failure=1;return false;}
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
                if(!FreightClearPoint(q)){why=1;return false;}
                float h=UnshapedFactionHeight(q.x,q.y);
                if(float.IsNaN(h)||float.IsInfinity(h)||h<SketchRegion.WaterLevel+.5f){why=2;return false;}
                if(Mathf.Abs(lx)<=FreightSlabHalfX&&Mathf.Abs(lz)<=FreightSlabHalfZ&&!Add(q)){why=failure;return false;}
            }
            bool Vertical(float x){
                float u=x/stride-Mathf.Floor(x/stride);
                for(int k=Mathf.FloorToInt(-FreightSlabHalfZ/stride);k<=Mathf.CeilToInt(FreightSlabHalfZ/stride);k++){
                    float a=k*stride,b=(k+1-u)*stride;
                    if(Mathf.Abs(a)<=FreightSlabHalfZ&&!Add(center+new Vector2(x,a)))return false;
                    if(Mathf.Abs(b)<=FreightSlabHalfZ&&!Add(center+new Vector2(x,b)))return false;
                }
                return Add(center+new Vector2(x,-FreightSlabHalfZ))&&Add(center+new Vector2(x,FreightSlabHalfZ));
            }
            bool Horizontal(float z){
                float v=z/stride-Mathf.Floor(z/stride);
                for(int k=Mathf.FloorToInt(-FreightSlabHalfX/stride);k<=Mathf.CeilToInt(FreightSlabHalfX/stride);k++){
                    float a=k*stride,b=(k+1-v)*stride;
                    if(Mathf.Abs(a)<=FreightSlabHalfX&&!Add(center+new Vector2(a,z)))return false;
                    if(Mathf.Abs(b)<=FreightSlabHalfX&&!Add(center+new Vector2(b,z)))return false;
                }
                return Add(center+new Vector2(-FreightSlabHalfX,z))&&Add(center+new Vector2(FreightSlabHalfX,z));
            }
            if(!Vertical(-FreightSlabHalfX)||!Vertical(FreightSlabHalfX)||
                !Horizontal(-FreightSlabHalfZ)||!Horizontal(FreightSlabHalfZ)){why=failure;return false;}
            low=lo;high=hi;return true;
        }

        bool ConfirmFreightTerrain(Vector2Int cell,float limit,int[] fineReject)
        {
            for(int n=0;n<TerminalOffsets.Length;n++)
            {
                var p=TerminalCenter(cell+TerminalOffsets[n]);
                if(!ConfirmFreightSlab(p,limit,out float low,out float high,out int why)){
                    fineReject[Mathf.Clamp(why,1,2)]++;return false;
                }
                float deck=high+.08f;bool ramp=false;
                foreach(float x in FreightRampOffsets)
                    if(ConfirmFreightRamp(p+new Vector2(x,0),deck)){
                        terminalRampX[n]=x;ramp=true;break;
                    }
                if(!ramp){fineReject[3]++;return false;}
                terminalDeck[n]=deck;terminalLow[n]=low;
            }
            return true;
        }

        bool FreightNaturalWalkPoint(Vector2 pos,Vector2Int cell,out float h)
        {
            h=0;
            if(!FreightClearPoint(pos,2f)||ReclamationAvoidAnnex(pos,1.3f))return false;
            for(int n=0;n<TerminalOffsets.Length;n++){
                var q=pos-TerminalCenter(cell+TerminalOffsets[n]);
                if(Mathf.Abs(q.x)<FreightSlabHalfX+.65f&&Mathf.Abs(q.y)<FreightSlabHalfZ+.65f)return false;
                // Stay on natural ground, not underneath a raised ramp. The front
                // approach target lies at -24m, outside this ramp's reserved surface.
                if(Mathf.Abs(q.x-terminalRampX[n])<FreightRampHalfWidth+.5f&&q.y>-FreightRampEnd-.4f&&q.y<-FreightSlabHalfZ)return false;
            }
            var c=new Vector2Int(Mathf.FloorToInt(pos.x/Size),Mathf.FloorToInt(pos.y/Size));
            if(TryWildernessRuin(c,out var ruin)&&(ruin.Center-pos).sqrMagnitude<(ruin.Radius+1.5f)*(ruin.Radius+1.5f))return false;
            h=ReclamationNaturalGround(pos);
            return !float.IsNaN(h)&&!float.IsInfinity(h)&&h>SketchRegion.WaterLevel+.5f;
        }

        // Rectangular search accommodates the six-parcel footprint extending 2 cells east.
        // Save the actual verified route tree paths for visual clearance and physical QA.
        bool FreightPathsConnected(Vector2Int cell,out Vector2[][] routes)
        {
            routes=null;
            const int minX=-32,maxX=48,minZ=-32,maxZ=32,width=maxX-minX+1,height=maxZ-minZ+1;
            const float step=3;
            var center=TerminalCenter(cell);
            int count=width*height;
            var available=new sbyte[count];var heights=new float[count];var parent=new int[count];
            for(int i=0;i<count;i++)parent[i]=-2;
            var targets=new int[TerminalOffsets.Length];
            for(int i=0;i<targets.Length;i++)
                targets[i]=(TerminalOffsets[i].y*16-8-minZ)*width+TerminalOffsets[i].x*16+Mathf.RoundToInt(terminalRampX[i]/step)-minX;
            Vector2 Point(int id)=>center+new Vector2((id%width+minX)*step,(id/width+minZ)*step);
            bool Walk(int id){
                if(available[id]!=0)return available[id]>0;
                bool ok=FreightNaturalWalkPoint(Point(id),cell,out float h);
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
                    if(!FreightNaturalWalkPoint(mid,cell,out float h))continue;
                    if(Mathf.Abs(heights[at]-h)>1.5f*FreightRampGrade||Mathf.Abs(heights[to]-h)>1.5f*FreightRampGrade)continue;
                    parent[to]=at;queue.Enqueue(to);
                }
            }
            return false;
        }

        void PrepareFreightTerminal()
        {
            if(terminalScanned||!IsSketch||WorldLayoutVersion<FreightTerminalLayout)return;
            terminalScanned=true;
            PrepareRadtownProposals();
            var rng=new System.Random(unchecked(seed*117+9107341));
            int minX=WorldBounds.MinX/Size+4,maxX=WorldBounds.MaxX/Size-4,
                minZ=WorldBounds.MinZ/Size+4,maxZ=WorldBounds.MaxZ/Size-4;
            var unique=new HashSet<Vector2Int>();var candidates=new List<Vector2Int>(FreightCandidateBudget);
            var surveys=new Dictionary<Vector2Int,FreightCellSurvey>();
            int[] rejected=new int[10],fineReject=new int[4];int fine=0,paths=0,examined=0;
            void Add(Vector2Int c){
                if(candidates.Count<FreightCandidateBudget&&c.x>=minX&&c.x<maxX&&c.y>=minZ&&c.y<maxZ&&unique.Add(c))candidates.Add(c);
            }
            // Retain original strict near-road/rail preference, then its unrestricted pass.
            for(int i=0;i<700;i++){
                var c=new Vector2Int(rng.Next(minX,maxX),rng.Next(minZ,maxZ));
                Sketch.Sample(TerminalCenter(c),out _,out float road,out float rail);
                if(Mathf.Max(road,rail)>=-270f)Add(c);
            }
            for(int i=0;i<700;i++)Add(new Vector2Int(rng.Next(minX,maxX),rng.Next(minZ,maxZ)));
            int strictCount=candidates.Count;
            bool Candidate(Vector2Int cell,float limit){
                examined++;
                var center=TerminalCenter(cell);
                foreach(var site in Sites.Points)
                    if((TerminalCenter(site.Cell)-center).sqrMagnitude<520f*520f){rejected[1]++;return false;}
                if(TerminalEarlierReserved(center,260f)){rejected[1]++;return false;}
                for(int n=0;n<TerminalOffsets.Length;n++){
                    var c=cell+TerminalOffsets[n];
                    if(!surveys.TryGetValue(c,out var s)){
                        if(surveys.Count>=FreightSurveyBudget){rejected[8]++;return false;}
                        s=SurveyFreightCell(c);surveys.Add(c,s);
                    }
                    if(!s.Valid){rejected[s.Rejection]++;return false;}
                    if(s.High-s.Low>limit){rejected[4]++;return false;}
                    terminalDeck[n]=s.High+.08f;terminalLow[n]=s.Low;
                }
                if(fine>=FreightFineBudget){rejected[8]++;return false;}
                fine++;
                if(!ConfirmFreightTerrain(cell,limit,fineReject)){rejected[6]++;return false;}
                paths++;
                if(!FreightPathsConnected(cell,out var routes)){rejected[7]++;return false;}
                terminalCell=cell;terminalFound=true;terminalWalkRoutes=routes;IndexFreightRoutes(routes);
                Debug.Log($"Freight survey seed={seed} accepted={cell} reliefLimit={limit:F2} candidates={examined} cells={surveys.Count} fine={fine} paths={paths} nodes={routes[0].Length}/{routes[1].Length}/{routes[2].Length}/{routes[3].Length}/{routes[4].Length}/{routes[5].Length} rampX={string.Join("/",terminalRampX)} rejects site/parcel/protected/relief/ramp/fine/path/budget={string.Join("/",new[]{rejected[1],rejected[2],rejected[3],rejected[4],rejected[5],rejected[6],rejected[7],rejected[8]})} fine protected/relief/ramp={fineReject[1]}/{fineReject[2]}/{fineReject[3]}");
                return true;
            }
            for(int i=0;i<strictCount&&fine<18;i++)if(Candidate(candidates[i],FreightStrictRelief))return;
            void Corridor(Vector2[][] lines,int cap){
                foreach(var route in lines)
                for(int i=1;i<route.Length&&candidates.Count<cap;i++){
                    var a=route[i-1];var v=route[i]-a;float length=v.magnitude;
                    if(length<1)continue;
                    var normal=new Vector2(-v.y,v.x)/length;
                    int slices=Mathf.Max(1,Mathf.CeilToInt(length/96));
                    for(int j=0;j<slices&&candidates.Count<cap;j++){
                        var p=a+v*((j+.5f)/slices);
                        foreach(float distance in new[]{144f,192f,240f,288f})
                        for(int side=-1;side<=1;side+=2){
                            var q=p+normal*(distance*side);
                            Add(new Vector2Int(Mathf.FloorToInt(q.x/Size),Mathf.FloorToInt(q.y/Size)));
                        }
                    }
                }
            }
            Corridor(Sketch.Roads,3000);Corridor(Sketch.Boundary,4000);
            int width=maxX-minX,total=width*(maxZ-minZ);
            int index=rng.Next(total),stride=rng.Next(1,total);
            while(ReclamationGcd(stride,total)!=1){stride++;if(stride>=total)stride=1;}
            for(int i=0;i<total&&candidates.Count<FreightCandidateBudget;i++){
                Add(new Vector2Int(minX+index%width,minZ+index/width));index=(index+stride)%total;
            }
            // Strict 2.65m gets first opportunity. The bounded second pass accepts up to
            // 4m natural slab relief only with verified exact ramp geometry and route.
            foreach(var c in candidates){
                if(surveys.Count>=FreightSurveyBudget||fine>=FreightFineBudget)break;
                if(Candidate(c,FreightEngineeredRelief))return;
            }
            Debug.LogWarning($"Freight survey seed={seed} no safe candidate; candidates={examined} cells={surveys.Count} fine={fine} paths={paths} rejects site/parcel/protected/relief/ramp/fine/path/budget={string.Join("/",new[]{rejected[1],rejected[2],rejected[3],rejected[4],rejected[5],rejected[6],rejected[7],rejected[8]})} fine protected/relief/ramp={fineReject[1]}/{fineReject[2]}/{fineReject[3]}");
        }
        int FreightParcel(Vector2Int c)
        {
            if(!terminalFound)return -1;
            for(int i=0;i<TerminalOffsets.Length;i++)if(c==terminalCell+TerminalOffsets[i])return i;
            return -1;
        }
        bool FreightReserved(Vector2 p,float margin=0)
        {
            if(!terminalFound)return false;
            for(int n=0;n<TerminalOffsets.Length;n++)
            {
                var d=p-TerminalCenter(terminalCell+TerminalOffsets[n]);
                if(Mathf.Abs(d.x)<=22+margin&&Mathf.Abs(d.y)<=22+margin)return true;
                if(Mathf.Abs(d.x-terminalRampX[n])<=FreightRampHalfWidth+.35f+margin&&d.y>=-FreightRampEnd-.35f-margin&&d.y<=-FreightSlabHalfZ+margin)return true;
            }
            // The verified natural walking network is also kept free of blocking
            // grass/props/wrecks. No previous generated location is modified.
            return FreightRouteReserved(p,margin);
        }
        internal bool TryFreightTerminal(out Vector3 center,out Vector3 approach)
        {
            center=approach=default;if(!terminalFound)return false;
            var p=TerminalCenter(terminalCell);
            center=new Vector3(p.x,terminalDeck[0],p.y);
            var q=TerminalCenter(terminalCell+Vector2Int.down)+new Vector2(terminalRampX[5],-24);
            approach=new Vector3(q.x,ReclamationNaturalGround(q),q.y);
            return true;
        }
        internal bool FreightSupportParcel(int n,out Vector3 center,out float rampX)
        {
            center=default;rampX=0;if(!terminalFound||n<0||n>=TerminalOffsets.Length)return false;
            var p=TerminalCenter(terminalCell+TerminalOffsets[n]);
            center=new Vector3(p.x,terminalDeck[n],p.y);rampX=terminalRampX[n];return true;
        }
        void AddFreightTerminal(RtCatalog c)
        {
            if(TryFreightTerminal(out var center,out var gate))
                c.Add("rt_freight_port","Заброшенный грузовой терминал",center,gate,"rt_freight_port");
        }

        static readonly string[] TerminalNames={"Погрузочная площадка","Этажный офис","Склад контейнеров","Дальний грузовой двор","Диспетчерский ангар","Въезд и досмотр"};
        void BuildFreightTerminalParcel(Transform holder,Vector2Int cell,Vector3 origin)
        {
            int n=FreightParcel(cell);if(n<0)return;
            var p=TerminalCenter(cell);
            var root=IndustrialArt.Group(holder,"rt_freight_port_"+n,new Vector3(p.x-origin.x,terminalDeck[n]-origin.y,p.y-origin.z));
            var concrete=art.ArchitecturePaint("CrackedConcrete",art.Concrete);
            var sheet=art.ArchitecturePaint("CorrugatedRust",art.Beam);
            var steel=art.ArchitecturePaint("RustSteel",art.Metal);
            var wood=art.ArchitecturePaint("WeatheredPlanks",art.Timber);
            var containerMaterials=new[]{sheet,steel,wood};
            var assets=Resources.Load<FreightTerminalAssets>("Sector17/FreightTerminalAssets");
            if(!assets||!assets.Crate)Debug.LogWarning("Freight terminal: real asset bank unavailable; no fabricated prop substitute.");
            float thickness=Mathf.Max(.35f,terminalDeck[n]-terminalLow[n]+.25f);
            art.Box(root,"Железобетонное основание",new Vector3(0,-thickness*.5f,0),new Vector3(39.8f,thickness,37),concrete,true);
            float front=ReclamationNaturalGround(p+new Vector2(terminalRampX[n],-22.3f))-terminalDeck[n];
            var rotation=Quaternion.Euler(-Mathf.Atan2(-front,FreightRampRun)*Mathf.Rad2Deg,0,0);
            var topMidpoint=new Vector3(terminalRampX[n],front*.5f,-20.4f);
            var ramp=art.Box(root,"Плавный заезд",topMidpoint-rotation*Vector3.up*.14f,
                new Vector3(7,.28f,Mathf.Sqrt(FreightRampRun*FreightRampRun+front*front)),concrete,true);
            ramp.transform.localRotation=rotation;
            float signX=terminalRampX[n]<0?10f:-10f;
            art.Box(root,"Табличка",new Vector3(signX,1.9f,-18.45f),new Vector3(6.7f,.9f,.12f),steel,true);
            art.Box(root,"Опора таблички",new Vector3(signX-2.8f,.9f,-18.45f),new Vector3(.14f,1.8f,.14f),steel,true);
            art.Box(root,"Опора таблички",new Vector3(signX+2.8f,.9f,-18.45f),new Vector3(.14f,1.8f,.14f),steel,true);
            IndustrialArt.Sign(root,TerminalNames[n],new Vector3(signX,1.9f,-18.53f),.18f,Color.white);
            GameObject Prop(GameObject prefab,Vector3 at,float yaw)
            {
                if(!prefab)return null;
                var go=Object.Instantiate(prefab,root,false);
                go.name=prefab.name;go.transform.localPosition=at;go.transform.localRotation=Quaternion.Euler(0,yaw,0);
                foreach(var hit in go.GetComponentsInChildren<Collider>())if(!hit.isTrigger)hit.gameObject.layer=8;
                return go;
            }
            void Loot(Transform parent,Vector3 at,string id,int k)
            {
                if(!assets||!assets.Crate)return;
                var go=Object.Instantiate(assets.Crate,parent,false);go.transform.localPosition=at;
                foreach(var hit in go.GetComponentsInChildren<Collider>())if(!hit.isTrigger)hit.gameObject.layer=8;
                var hit0=go.GetComponentInChildren<Collider>();
                var use=game.Attach(go.transform,Vector3.up*.62f,"Грузовой ящик",ActionKind.HouseCrate,"house-crate/rt_freight_port/v1/"+n+"/"+id,"","",unchecked(seed+91041+n*73+k),hit0);
                if(use)use.Hold=.25f;
            }
            if(n==1||n==4)
            {
                var h=RadtownBuildingGenerator.Build(root,new RadtownBuildingSettings{Seed=unchecked(seed+91217+n),
                    Width=29,Depth=26,Floors=n==1?3:2,Decay=.57f,Kind=n==1?RadtownBuildingKind.Administrative:RadtownBuildingKind.Depot,
                    Shape=RadtownFootprint.Rectangle,Archetype=n==1?RadtownArchetype.Administration:RadtownArchetype.Railway},
                    new[]{concrete,sheet,wood,RadtownMaterialGenerator.GetMaterials()[3]});
                // V9 solids must occlude the ordinary F interaction ray, not just PhysX.
                foreach(var collider in h.Root.GetComponentsInChildren<MeshCollider>(true))if(collider.enabled&&!collider.isTrigger&&collider.sharedMesh&&collider.gameObject.layer==0)collider.gameObject.layer=8;
                for(int f=0;f<h.FloorCount;f++)
                {
                    RadtownLootSocket chosen=null;float best=1e9f;
                    foreach(var socket in h.LootSockets)
                    {
                        float d=Mathf.Abs(root.InverseTransformPoint(socket.Marker.position).y-f*h.FloorHeight);
                        if(d<best){best=d;chosen=socket;}
                    }
                    if(chosen!=null&&best<1.6f)Loot(chosen.Marker,Vector3.zero,"office-"+f,f);
                }
            }
            else if(n==2||n==3)
            {
                var lease=root.gameObject.AddComponent<FreightCargoMeshLease>();
                lease.Shell=FreightCargoShell.CreateShell();lease.Leaf=FreightCargoShell.CreateLeaf();
                for(int row=0;row<2;row++)for(int j=0;j<4;j++)
                {
                    int i=row*4+j;
                    var c=FreightCargoShell.Build(root,new Vector3(-12+j*8,0,row==0?-5.3f:6.7f),
                        row==0?0:180,lease,containerMaterials);
                    freightCargoEyeRoots.Add(c);
                    // A real small abandoned maintenance utility lamp, on its own
                    // ceiling-clipped battery pack. Its native 4m cutoff lies short
                    // of the open entrance plane; no outdoor fill or camera light.
                    var fixture=IndustrialArt.Group(c,"Freight cargo battery fixture",new Vector3(0,2.38f,1.75f));
                    art.Box(fixture,"Ceiling attachment",new Vector3(0,.065f,0),new Vector3(.42f,.085f,.28f),steel);
                    art.Box(fixture,"Utility lamp casing",Vector3.zero,new Vector3(.36f,.15f,.24f),steel);
                    art.Box(fixture,"Mounted battery pack",new Vector3(.34f,.015f,0),new Vector3(.27f,.15f,.21f),art.Beam);
                    art.Box(fixture,"Battery status indicator",new Vector3(.34f,-.068f,0),new Vector3(.07f,.022f,.05f),art.Green);
                    art.Box(fixture,"Utility lamp diffuser",new Vector3(0,-.105f,0),new Vector3(.29f,.07f,.18f),art.White);
                    for(int bar=-1;bar<=1;bar++)
                        art.Box(fixture,"Diffuser protection",new Vector3(bar*.095f,-.142f,0),new Vector3(.022f,.022f,.22f),steel);
                    var emitter=IndustrialArt.Group(fixture,"Freight cargo battery utility lamp",new Vector3(0,-.26f,0));
                    var lamp=emitter.gameObject.AddComponent<Light>();lamp.type=LightType.Point;
                    var hd=HdrpWorldLighting.InitPunctual(lamp);
                    lamp.lightUnit=UnityEngine.Rendering.LightUnit.Lumen;
                    lamp.useColorTemperature=false;lamp.color=new Color32(255,230,196,255);
                    lamp.intensity=2000f;lamp.range=4f;lamp.shadows=LightShadows.Soft;
                    hd.shapeRadius=.07f;hd.volumetricDimmer=.04f;hd.includeForRayTracing=true;
                    hd.SetShadowResolutionOverride(false);hd.SetShadowResolutionLevel(0);
                    Loot(c,new Vector3(.43f,.145f,2.1f),"container-"+i,i);
                }
                if(assets){Prop(assets.Barrel,new Vector3(-15,0,-12.1f),12f);Prop(assets.Jerrycan,new Vector3(15,0,-10),30f);}
            }
            else if(n==0)
            {
                // Raised, walkable loading quay: 0.9m deck, visible ramps, guardrail and
                // fixed overhead loading gantry. Cosmetic abandoned machinery, no real operations.
                art.Box(root,"Погрузочная платформа",new Vector3(0,.45f,4),new Vector3(28,.9f,7),concrete,true);
                var climb=art.Box(root,"Пандус платформы",new Vector3(0,.39f,-1.7f),new Vector3(6,.18f,4.52f),concrete,true);
                climb.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(.9f,4.5f)*Mathf.Rad2Deg,0,0);
                for(int s=-1;s<=1;s+=2)
                {
                    art.Box(root,"Опора козловой балки",new Vector3(s*11,4.4f,4),new Vector3(.72f,8.8f,.82f),steel,true);
                    art.Box(root,"Лапа крана",new Vector3(s*11,.38f,4),new Vector3(2,.76f,2.7f),concrete,true);
                    art.Pipe(root,new Vector3(s*11,7.3f,4),new Vector3(s*7,8.5f,4),.23f,steel,true);
                }
                art.Box(root,"Козловая грузовая балка",new Vector3(0,8.72f,4),new Vector3(23,.65f,.82f),steel,true);
                for(int j=0;j<9;j++)
                {
                    float x=-11+j*2.7f;
                    art.Pipe(root,new Vector3(x,8.3f,3.65f),new Vector3(x+1.35f,9.3f,3.65f),.09f,steel);
                    art.Pipe(root,new Vector3(x+1.35f,9.3f,3.65f),new Vector3(x+2.7f,8.3f,3.65f),.09f,steel);
                }
                Loot(root,new Vector3(-7,.92f,5),"quay-left",10);Loot(root,new Vector3(7,.92f,5),"quay-right",11);
                if(assets){Prop(assets.Barrier,new Vector3(-14,0,-6),0);Prop(assets.Barrier,new Vector3(14,0,-6),180);}
            }
            else if(assets)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    Prop(assets.Barrier,new Vector3(side*9,0,-12),0);
                    Prop(assets.Fence,new Vector3(side*11,0,1),90);
                    Prop(assets.Barrel,new Vector3(side*11,0,8),side*30);
                }
                Loot(root,new Vector3(10,0,4),"inspection",14);
            }
        }
    }
}
