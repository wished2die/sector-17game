using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Rng=System.Random;
namespace Sector17
{
    internal struct UrbanLot {
        public Vector2 Center,Size,Side,Forward;
        public float Yaw,Base;
        public int Floors,Id,City,Style;
        public Vector2Int Parcel;
        public UrbanBuildingKind Kind;
        public bool Crate,Dungeon;
    }
    internal struct UrbanStreet {
        public Vector2 A,B; public float Width,LevelA,LevelB,Sidewalk; public int City; public bool Main,Alley;
    }
    internal struct UrbanSquare {
        public Vector2 Center,Size,Side,Forward; public float Level; public int City;
    }
    // A stable seed plan shared by terrain, streets, streamed shells and loot.
    internal sealed partial class SketchUrbanPlan
    {
        const float Bin=WorldLayout.ChunkSize;
        internal readonly List<UrbanLot> Buildings=new List<UrbanLot>();
        internal readonly List<UrbanStreet> Streets=new List<UrbanStreet>();
        internal readonly List<UrbanSquare> Squares=new List<UrbanSquare>();
        readonly Dictionary<Vector2Int,List<int>> lots=new Dictionary<Vector2Int,List<int>>(), roads=new Dictionary<Vector2Int,List<int>>(), courts=new Dictionary<Vector2Int,List<int>>();
        readonly SketchRegion region;
        readonly SketchSitePlan sites;
        readonly IReadOnlyList<SketchShopPlot> shops;
        readonly Func<Vector2,float> natural;
        readonly int seed;
        internal int Style{get;}
        internal SketchUrbanPlan(SketchRegion region,int seed,IReadOnlyList<SketchShopPlot> shops,Func<Vector2,float> natural,int style=0){
            this.region=region;this.seed=seed;this.shops=shops;this.natural=natural;this.sites=SketchSitePlan.For(region);
            Style=style;
            for(int i=1;i<=3;i++){
                if(region.WorldLayoutVersion>=BranchLayout && Style>=4 && region.Island!=null && region.Island.Districts)BranchCity(i);
                else if(Style>=3 && region.Island!=null && region.Island.Districts)DistrictCity(i);
                else if(Style>=1)CompactCity(i);
                else City(i);
            }
            if(region.WorldLayoutVersion>=BranchLayout && Style>=4)BranchRoadsideLots();
            if(region.WorldLayoutVersion>=1)AssignSideDungeons();
        }
        void AssignSideDungeons()
        {
            for(int city=1;city<=3;city++){
                var cell=sites.Points[city].Cell;
                var center=new Vector2((cell.x+.5f)*Bin,(cell.y+.5f)*Bin);
                var usable=new List<int>();
                for(int i=0;i<Buildings.Count;i++){
                    var b=Buildings[i];
                    if(b.City==city && b.Crate && b.Kind!=UrbanBuildingKind.Rubble && b.Size.x>7.5f && b.Size.y>7.4f &&
                        (region.WorldLayoutVersion<BranchLayout || (b.Center-center).sqrMagnitude<345*345))usable.Add(i);
                }
                usable.Sort((a,b)=>{
                    var x=Buildings[a];var y=Buildings[b];
                    int diff=((x.Center-center).sqrMagnitude+(x.Style&255)*4).CompareTo((y.Center-center).sqrMagnitude+(y.Style&255)*4);
                    return diff!=0?diff:x.Id.CompareTo(y.Id);
                });
                int chosen=0;Vector2 first=Vector2.zero;
                foreach(int i in usable){
                    var lot=Buildings[i];
                    if(chosen==1 && (lot.Center-first).sqrMagnitude<35*35)continue;
                    lot.Dungeon=true;Buildings[i]=lot;if(chosen==0)first=lot.Center;
                    if(++chosen==2)break;
                }
            }
        }
        internal static Vector2Int Cell(Vector2 p)=>new Vector2Int(Mathf.FloorToInt(p.x/Bin),Mathf.FloorToInt(p.y/Bin));
        static float Box(Vector2 d,Vector2 x,Vector2 z,Vector2 half)=>Mathf.Min(half.x-Mathf.Abs(Vector2.Dot(d,x)),half.y-Mathf.Abs(Vector2.Dot(d,z)));
        static float Distance(Vector2 p,Vector2 a,Vector2 b,out float at){
            var v=b-a;at=Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.001f,v.sqrMagnitude));return Vector2.Distance(p,a+v*at);
        }
        static void Index(Dictionary<Vector2Int,List<int>> bins,Vector2 a,Vector2 b,float radius,int id){
            var lo=Cell(Vector2.Min(a,b)-Vector2.one*radius);var hi=Cell(Vector2.Max(a,b)+Vector2.one*radius);
            for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
                var k=new Vector2Int(x,z);if(!bins.TryGetValue(k,out var list)){list=new List<int>();bins.Add(k,list);}list.Add(id);
            }
        }
        internal bool HasPaving(Vector2Int cell)=>roads.ContainsKey(cell)||courts.ContainsKey(cell);
        internal IEnumerable<UrbanLot> Here(Vector2Int c){
            if(lots.TryGetValue(c,out var l))foreach(int i in l){var b=Buildings[i];if(b.Parcel==c)yield return b;}
        }
        internal IEnumerable<UrbanStreet> StreetsAt(Vector2Int cell)
        {
            if(roads.TryGetValue(cell,out var group))foreach(int i in group)yield return Streets[i];
        }
        internal float SidewalkHeight(Vector2 p)
        {
            if(Style<1)return 0;
            float limit=Paving(p,out float asphalt,out _);return SidewalkLift(limit,asphalt);
        }
        float SidewalkLift(float limit,float asphalt)
        {
            if(Style<1)return 0;
            // Cross-streets and plaza mouths remain flush. Streets feed the same collidable terrain.
            float rise=Mathf.SmoothStep(0,1,(-asphalt+.01f)/.72f);
            return .145f*rise*Mathf.SmoothStep(0,1,(limit+.13f)/.87f)*(asphalt< -12f?0:1);
        }
        internal float Paving(Vector2 p,out float asphalt,out float y){
            asphalt=-99;y=0;float best=-99;var cell=Cell(p);
            if(roads.TryGetValue(cell,out var rs))foreach(int i in rs){
                var r=Streets[i];float d=Distance(p,r.A,r.B,out float along);
                float mid=r.Width*.5f-d, extent=mid+(Style>=1?r.Sidewalk:r.Main?1.55f:1.04f);
                asphalt=Mathf.Max(asphalt,mid);if(extent>best){best=extent;y=Mathf.Lerp(r.LevelA,r.LevelB,along);}
            }
            if(courts.TryGetValue(cell,out var qs))foreach(int i in qs){
                var s=Squares[i];float d=Box(p-s.Center,s.Side,s.Forward,s.Size*.5f);
                if(d>best){best=d;y=s.Level;}
            }
            return best;
        }
        internal bool Paved(Vector2 p,float margin=0)=>Paving(p,out _,out _)>-margin;
        internal bool Footprint(Vector2 p,float margin=0){
            if(lots.TryGetValue(Cell(p),out var ls))foreach(int i in ls){var b=Buildings[i];if(Box(p-b.Center,b.Side,b.Forward,b.Size*.5f)>-margin)return true;}return false;
        }
        internal float Grade(Vector2 p,float h){
            float road=-99,roadSurface=h;
            if(Style>=1){
                road=Paving(p,out float asphalt,out float laneY);
                if(road> -4.8f)roadSurface=Mathf.Lerp(h,laneY,Mathf.SmoothStep(0,.82f,(road+4.8f)/6.7f))+SidewalkLift(road,asphalt);
                if(road>=0)return roadSurface; // continuous public curb wins over a nearby private foundation.
            }
            if(lots.TryGetValue(Cell(p),out var ls))foreach(int i in ls){
                var b=Buildings[i];float d=Box(p-b.Center,b.Side,b.Forward,b.Size*.5f);
                if(d> -4.5f){
                    float blend=Mathf.SmoothStep(0,1,(d+4.5f)/4.3f);
                    if(Style>=1)blend*=1-Mathf.SmoothStep(0,1,(road+2.2f)/2.2f);
                    return Mathf.Lerp(roadSurface,b.Base,blend);
                }
            }
            if(Style>=1)return roadSurface;
            float v=Paving(p,out _,out float y);
            return v<=-4.8f?h:Mathf.Lerp(h,y,Mathf.SmoothStep(0,.82f,(v+4.8f)/6.7f));
        }

        bool Protected(Vector2 p,float safety,bool forRoad){
            region.Sample(p,out float w,out float road,out float rail);
            if(w>-(safety+2.6f) || rail>-(safety+3.1f) || (!forRoad&&road>-(safety+1.6f)))return true;
            foreach(var s in shops){var d=p-new Vector2(s.Center.x,s.Center.z);
                if(d.sqrMagnitude<(safety+(forRoad?8:11))*(safety+(forRoad?8:11)))return true;}
            if(Style>=1 && shops.Count>0)return false;
            var st=sites.Points[1].Cell;var core=new Vector2((st.x+.5f)*Bin,(st.y+.5f)*Bin);
            return (p-core).sqrMagnitude<(safety+16)*(safety+16);
        }
        bool Overlaps(Vector2 p,Vector2 x,Vector2 z,Vector2 size,int city)
        {
            foreach(var b in Buildings){
                if(b.City!=city)continue;
                var d=b.Center-p;float bound=(size.magnitude+b.Size.magnitude)*.5f+2.25f;
                if(d.sqrMagnitude>bound*bound)continue;
                bool Clash(Vector2 axis){
                    float ra=(Mathf.Abs(Vector2.Dot(x,axis))*size.x+Mathf.Abs(Vector2.Dot(z,axis))*size.y)*.5f;
                    float rb=(Mathf.Abs(Vector2.Dot(b.Side,axis))*b.Size.x+Mathf.Abs(Vector2.Dot(b.Forward,axis))*b.Size.y)*.5f;
                    return Mathf.Abs(Vector2.Dot(d,axis))<ra+rb+1.6f;
                }
                if(Clash(x)&&Clash(z)&&Clash(b.Side)&&Clash(b.Forward))return true;
            }
            return false;
        }
        void AddStreet(Vector2 a,Vector2 b,float width,int city,bool main,float sidewalk=0,bool alley=false){
            float len=Vector2.Distance(a,b);if(len<.32f)return;
            float safety=width*.5f+Mathf.Max(1.8f,sidewalk+.45f);
            int n=Mathf.Max(1,Mathf.CeilToInt(len/8));
            // Join neighboring dry slices into one lane. This retains distinct street blocks
            // while clipping only the pieces physically flooded or occupied by tracks.
            int first=-1;
            for(int j=0;j<=n;j++){
                bool dry=false;
                if(j<n){
                    var u=Vector2.Lerp(a,b,(float)j/n);var v=Vector2.Lerp(a,b,(float)(j+1)/n);
                    float lenV=Vector2.Distance(u,v);
                    dry=!Protected(u,safety,true)&&!Protected(v,safety,true)&&!Protected((u+v)*.5f,safety,true) &&
                        Mathf.Abs(natural(u)-natural(v))<=lenV*.41f;
                }
                if(dry){if(first<0)first=j;continue;}
                if(first<0)continue;
                var start=Vector2.Lerp(a,b,(float)first/n);var end=Vector2.Lerp(a,b,(float)j/n);first=-1;
                Index(roads,start,end,width*.5f+8+sidewalk,Streets.Count);
                Streets.Add(new UrbanStreet{A=start,B=end,Width=width,LevelA=natural(start),LevelB=natural(end),City=city,Main=main,Sidewalk=sidewalk,Alley=alley});
            }
        }
        void CompactCity(int city)
        {
            var c=sites.Points[city].Cell;
            var original=new Vector2((c.x+.5f)*Bin,(c.y+.5f)*Bin);
            var rnd=new Rng(unchecked((int)WorldLayout.Hash(seed,c.x,c.y,119101+city*5)));
            float N(float a,float b)=>Mathf.Lerp(a,b,(float)rnd.NextDouble());
            float rotation=(city==1?16:city==2?-18:7)+N(-9,11),g=rotation*Mathf.Deg2Rad;
            var right=new Vector2(Mathf.Cos(g),-Mathf.Sin(g));var forward=new Vector2(Mathf.Sin(g),Mathf.Cos(g));
            var center=original+right*N(-13,13)+forward*N(-11,11);
            Vector2 W(float x,float y)=>center+right*x+forward*y;
            float[] Line(float baseGap)
            {
                var a=new float[9];a[4]=N(-6,6);
                for(int s=-1;s<=1;s+=2)for(int n=1;n<=4;n++){
                    float factor=n==4?1.32f:n==3?1.12f:1f;
                    a[4+s*n]=a[4+s*(n-1)]+s*N(baseGap*.92f,baseGap*1.14f)*factor;
                }
                return a;
            }
            int motif=region.WorldLayoutVersion>=1?rnd.Next(4):-1;
            var xx=Line((city==1?45:44)+(motif==1?7:motif==3?-3:0));var zz=Line((city==2?44:49)+(motif==1?-4:motif==3?7:0));
            var wideX=new float[9];var wideZ=new float[9];var walkX=new float[9];var walkZ=new float[9];
            for(int i=0;i<9;i++){
                wideX[i]=i==4?N(15.7f,17.4f):i%2==0?N(9.0f,10.6f):N(7.5f,8.75f);
                wideZ[i]=i==4?N(16.0f,18.3f):i%2==0?N(8.9f,10.4f):N(7.3f,8.9f);
                walkX[i]=i==4?N(2.42f,2.77f):N(1.46f,1.94f);
                walkZ[i]=i==4?N(2.45f,2.85f):N(1.53f,2.07f);
                for(int j=0;j<8;j++){
                    bool fringe=(i==0||i==8)&&(j==0||j==7);
                    if(fringe)continue;
                    if(motif<0 || i%2==0 || (i+j+motif)%7!=0)AddStreet(W(xx[i],zz[j]),W(xx[i],zz[j+1]),wideX[i],city,i==4,walkX[i]);
                    if(motif<0 || i%2==0 || (i*3+j+motif)%9!=0)AddStreet(W(xx[j],zz[i]),W(xx[j+1],zz[i]),wideZ[i],city,i==4,walkZ[i]);
                }
            }
            var gates=new[]{W(xx[0],zz[4]),W(xx[8],zz[4]),W(xx[4],zz[0]),W(xx[4],zz[8])};
            foreach(var gate in gates){
                float best=float.PositiveInfinity;var junction=gate;
                foreach(var line in region.Roads)for(int j=1;j<line.Length;j++){
                    float test=Distance(gate,line[j-1],line[j],out float t);
                    if(test<best){best=test;junction=Vector2.Lerp(line[j-1],line[j],t);}
                }
                if(best>4 && best<132)AddStreet(gate,junction,10.4f,city,true,1.45f);
            }
            if(motif==0 || motif==2){
                int left=motif==0?1:7,rightEdge=motif==0?7:1;
                // Older quarters grew around a diagonal route predating their grid.
                AddStreet(W(xx[left],zz[1]),W(xx[4],zz[4]),6.55f,city,false,1.30f);
                AddStreet(W(xx[4],zz[4]),W(xx[rightEdge],zz[7]),6.55f,city,false,1.30f);
            }
            var plazas=new HashSet<Vector2Int>();
            // Find a genuinely dry central square before allocating the surrounding frontages.
            var plazaChoices=new[]{new Vector2Int(4,4),new Vector2Int(3,3),new Vector2Int(3,4),new Vector2Int(4,3),new Vector2Int(5,3),new Vector2Int(2,4),new Vector2Int(4,5),new Vector2Int(2,3)};
            int rotate=rnd.Next(4);
            for(int t=0;t<plazaChoices.Length;t++){
                var k=plazaChoices[(t+rotate)%plazaChoices.Length];
                float l=xx[k.x],r=xx[k.x+1],b=zz[k.y],u=zz[k.y+1];
                var p=W((l+r)*.5f,(b+u)*.5f);
                float hz=Mathf.Min((u-b)*.35f,16),hx=Mathf.Min((r-l)*.40f,17.5f);
                bool clean=!Protected(p,18,false);
                for(int m=-1;m<=1;m+=2)for(int n=-1;n<=1;n+=2)
                    clean&=!Protected(p+right*m*hx+forward*n*hz,2,false);
                if(!clean)continue;
                plazas.Add(k);
                Index(courts,p,p,Mathf.Sqrt(hx*hx+hz*hz)+8,Squares.Count);
                Squares.Add(new UrbanSquare{Center=p,Size=new Vector2(2*hx,2*hz),Side=right,Forward=forward,Level=natural(p),City=city});
                AddStreet(W((l+r)*.5f,b),W((l+r)*.5f,u),3.6f,city,false,0,true);
                break;
            }
            for(int zi=0;zi<8;zi++)for(int xi=0;xi<8;xi++){
                float l=xx[xi],r=xx[xi+1],b=zz[zi],u=zz[zi+1];
                float w=r-l,d=u-b,mx=(l+r)*.5f,mz=(b+u)*.5f;
                float norm=(xi-3.5f)*(xi-3.5f)+(zi-3.5f)*(zi-3.5f);
                if(norm>22.5f || plazas.Contains(new Vector2Int(xi,zi)))continue;
                bool core=norm<11.6f;
                bool hasAlley=core && (xi+zi*3+city)%3!=0;
                bool verticalAlley=hasAlley&&(xi+zi+city)%2==0;
                bool horizontalAlley=hasAlley&&!verticalAlley;
                if(hasAlley){
                    if(verticalAlley)AddStreet(W(mx,b),W(mx,u),N(2.9f,3.8f),city,false,0,true);
                    else AddStreet(W(l,mz),W(r,mz),N(2.8f,3.75f),city,false,0,true);
                }
                float ls=wideX[xi]*.5f+walkX[xi],rs=wideX[xi+1]*.5f+walkX[xi+1],
                    bs=wideZ[zi]*.5f+walkZ[zi],us=wideZ[zi+1]*.5f+walkZ[zi+1];
                float usableX=w-ls-rs,usableZ=d-bs-us;
                // Two frontage houses face each side of the block. The back is left for alley or planted yard.
                for(int k=0;k<6;k++){
                    bool east=k==1||k==3||k==5, north=k==2||k==3;
                    bool mid=k>=4;
                    if(mid&&!core || !core && norm>17&&N(0,1)<.47f)continue;
                    int pick=rnd.Next(100);
                    bool tall=core&&!mid&&N(0,1)<(city==1?.68f:city==3?.55f:.40f);
                    UrbanBuildingKind type=mid?(pick%3==0?UrbanBuildingKind.Workshop:UrbanBuildingKind.Service):
                        tall?(pick<43?UrbanBuildingKind.Apartment:pick<72?UrbanBuildingKind.PanelTower:pick<88?UrbanBuildingKind.Office:UrbanBuildingKind.School):
                        pick<39?UrbanBuildingKind.RowHouse:pick<56?UrbanBuildingKind.Workshop:pick<73?UrbanBuildingKind.Service:
                        pick<82?UrbanBuildingKind.School:pick<92?UrbanBuildingKind.Apartment:UrbanBuildingKind.Rubble;
                    float width=Mathf.Min(usableX*(verticalAlley?.351f:.421f),N(mid?7.2f:8.8f,mid?9.8f:tall?16.8f:14.1f));
                    float depth=Mathf.Min(usableZ*(mid?.36f:horizontalAlley?.330f:.369f),N(mid?6.6f:8.1f,mid?9.5f:13.6f));
                    if(width<6.4f||depth<6.4f)continue;
                    float offset=Style>=2?N(.56f,1.30f):N(.85f,2.35f);
                    float px=mid?(east?r-rs-depth*.5f-offset:l+ls+depth*.5f+offset):
                        east?Mathf.Lerp(mx,r-rs,.51f)+N(-.8f,.8f):Mathf.Lerp(l+ls,mx,.49f)+N(-.8f,.8f);
                    float pz=mid?mz+N(-1.25f,1.25f):north?u-us-depth*.5f-offset:b+bs+depth*.5f+offset;
                    var p=W(px,pz);
                    float yaw=rotation+(mid?(east?-90:90):(north?180:0))+N(-2.2f,2.2f);
                    int floors=type==UrbanBuildingKind.PanelTower?rnd.Next(4,core?9:7):
                        type==UrbanBuildingKind.Apartment?rnd.Next(2,6):type==UrbanBuildingKind.Office?rnd.Next(2,6):type==UrbanBuildingKind.School?2:
                        type==UrbanBuildingKind.RowHouse?rnd.Next(1,3):1;
                    TryCompactLot(city,xi,zi,k,p,new Vector2(width,depth),yaw,type,floors,rnd.Next(),type!=UrbanBuildingKind.Rubble && (N(0,1)<.56f||norm<3));
                }
            }
        }

        void TryCompactLot(int city,int bx,int bz,int slot,Vector2 p,Vector2 size,float yaw,UrbanBuildingKind kind,int floors,int style,bool crate)
        {
            float rad=yaw*Mathf.Deg2Rad;
            var f=new Vector2(Mathf.Sin(rad),Mathf.Cos(rad));var s=new Vector2(f.y,-f.x);
            if(Protected(p,Mathf.Max(size.x,size.y)*.28f,false)||Paved(p,1)||Overlaps(p,s,f,size,city))return;
            float level=natural(p),lo=level,hi=level;
            for(int u=-1;u<=1;u++)for(int t=-1;t<=1;t++){
                var q=p+s*(u*size.x*.5f)+f*(t*size.y*.5f);
                if(Protected(q,1.35f,false)||Paved(q,.45f))return;
                float y=natural(q);lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);
            }
            if(hi-lo>3.9f || level<SketchRegion.WaterLevel+.95f || region.Water(p-f*(size.y*.5f+2.35f))>-4.7f)return;
            Index(lots,p,p,size.magnitude*.5f+7,Buildings.Count);
            int id=Style>=3?80000+city*10000+(bz*10+bx)*6+slot:50000+city*10000+(bz*8+bx)*6+slot;
            Buildings.Add(new UrbanLot{Id=id,City=city,Center=p,Size=size,Yaw=yaw,
                Forward=f,Side=s,Base=level,Kind=kind,Floors=floors,Style=style,Parcel=Cell(p),Crate=crate});
        }
        void City(int city){
            var c=sites.Points[city].Cell;
            var original=new Vector2((c.x+.5f)*Bin,(c.y+.5f)*Bin);
            var rnd=new Rng(unchecked((int)WorldLayout.Hash(seed,c.x,c.y,50313+city)));
            float Next(float a,float b)=>Mathf.Lerp(a,b,(float)rnd.NextDouble());
            float rotation=(city==1?13:city==2?-18:4)+Next(-13,15);float g=rotation*Mathf.Deg2Rad;
            var right=new Vector2(Mathf.Cos(g),-Mathf.Sin(g));var forward=new Vector2(Mathf.Sin(g),Mathf.Cos(g));
            var center=original+right*Next(-14,14)+forward*Next(-14,14);
            Vector2 W(float x,float y)=>center+right*x+forward*y;
            float[] Axis(float width){
                var r=new float[9];r[4]=Next(-9,9);
                for(int i=3;i>=0;i--)r[i]=r[i+1]-Next(width*.81f,width*1.14f);
                for(int i=5;i<r.Length;i++)r[i]=r[i-1]+Next(width*.81f,width*1.14f);return r;
            }
            var xx=Axis(city==3?58:64);var zz=Axis(city==2?56:64);
            for(int z=0;z<zz.Length;z++){
                bool main=z==4 || z==2&&city==2;
                float width=main?Next(16.6f,19f):z%2==0?Next(8.7f,10.6f):Next(5.8f,7.2f);
                for(int x=0;x<xx.Length-1;x++){if(!main&&(z==0||z==8)&&(x==0||x==7))continue;AddStreet(W(xx[x],zz[z]),W(xx[x+1],zz[z]),width,city,main);}
            }
            for(int x=0;x<xx.Length;x++){
                bool main=x==4||x==6&&city==3;
                float width=main?Next(15.7f,18.3f):x%2==0?Next(8.6f,10.6f):Next(5.8f,7.1f);
                for(int z=0;z<zz.Length-1;z++){if(!main&&(x==0||x==8)&&(z==0||z==7))continue;AddStreet(W(xx[x],zz[z]),W(xx[x],zz[z+1]),width,city,main);}
            }
            var gates=new[]{W(xx[0],zz[4]),W(xx[8],zz[4]),W(xx[4],zz[0]),W(xx[4],zz[8])};
            foreach(var gate in gates){
                float min=float.PositiveInfinity;Vector2 near=gate;
                foreach(var line in region.Roads)for(int j=1;j<line.Length;j++){
                    float d=Distance(gate,line[j-1],line[j],out float t);
                    if(d<min){min=d;near=Vector2.Lerp(line[j-1],line[j],t);}
                }
                if(min>5 && min<113)AddStreet(gate,near,10.8f,city,true);
            }
            bool onePlaza=false;
            for(int zi=0;zi<8;zi++)for(int xi=0;xi<8;xi++){
                float l=xx[xi],r=xx[xi+1],south=zz[zi],north=zz[zi+1];float w=r-l,d=north-south;
                float dist2=Mathf.Pow(xi-3.5f,2)+Mathf.Pow(zi-3.5f,2);
                if(dist2>22.5f || dist2>16f&&Next(0,1)<.47f)continue;
                var mid=W((l+r)*.5f,(south+north)*.5f);
                if(!onePlaza&&dist2<6.6f && !Protected(mid,21,false) && natural(mid)>SketchRegion.WaterLevel+.40f){
                    float plazaRadius=Mathf.Min(w,d)*.38f;
                    for(int t=-1;t<=1;t+=2)for(int u=-1;u<=1;u+=2)
                        if(Protected(mid+right*t*plazaRadius+forward*u*plazaRadius*.8f,1.8f,false))plazaRadius=0;
                    if(plazaRadius>12.2f){
                        onePlaza=true;
                        var s=new UrbanSquare{Center=mid,Side=right,Forward=forward,Size=new Vector2(plazaRadius*2,plazaRadius*1.6f),Level=natural(mid),City=city};
                        Index(courts,mid,mid,plazaRadius*1.48f+7,Squares.Count);Squares.Add(s);continue;
                    }
                }
                for(int k=0;k<4;k++){
                    bool ex=k==0||k==2, ez=k<2;
                    float x=l+w*(ex?.282f:.718f)+Next(-2.2f,2.2f),z=south+d*(ez?.277f:.723f)+Next(-2.1f,2.1f);
                    if(dist2>9&&Next(0,1)<.21f)continue;
                    var p=W(x,z);float jitter=Next(-3.2f,3.2f);bool turn=Next(0,1)<.19f;
                    float yaw=rotation+jitter+(ez?0:180)+(turn?(ex?90:-90):0);
                    var f=new Vector2(Mathf.Sin(yaw*Mathf.Deg2Rad),Mathf.Cos(yaw*Mathf.Deg2Rad));var s=new Vector2(f.y,-f.x);
                    bool tall=dist2<9.5f&&Next(0,1)<(city==1?.59f:city==3?.39f:.26f);
                    int rkind=rnd.Next(100);
                    UrbanBuildingKind kind=tall?(rkind<36?UrbanBuildingKind.PanelTower:rkind<54?UrbanBuildingKind.Office:UrbanBuildingKind.Apartment):
                        rkind<26?UrbanBuildingKind.RowHouse:rkind<44?UrbanBuildingKind.Workshop:rkind<59?UrbanBuildingKind.Service:
                        rkind<72?UrbanBuildingKind.Apartment:rkind<81?UrbanBuildingKind.School:rkind<94?UrbanBuildingKind.Rubble:UrbanBuildingKind.Office;
                    if(kind==UrbanBuildingKind.Workshop && dist2<2.1f)kind=UrbanBuildingKind.Service;
                    float wide=Mathf.Min(w*.38f,Next(tall?13f:8.6f,tall?21.8f:18.1f)),depth=Mathf.Min(d*.34f,Next(7.2f,tall?15.7f:13.6f));
                    if(turn){wide=Mathf.Min(wide,Mathf.Min(w,d)*.34f);depth=Mathf.Min(depth,Mathf.Min(w,d)*.32f);}
                    if(kind==UrbanBuildingKind.School){wide=Mathf.Min(w*.40f,22f);depth=Mathf.Min(d*.34f,14f);}
                    var size=new Vector2(wide,depth);
                    bool clear=!Protected(p,Mathf.Max(wide,depth)*.4f,false)&&!Paved(p,4)&&!Overlaps(p,s,f,size,city);
                    float baseY=natural(p),hi=baseY,lo=baseY;
                    for(int u=-1;u<=1&&clear;u++)for(int t=-1;t<=1&&clear;t++){
                        var q=p+s*(u*wide*.5f)+f*(t*depth*.5f);
                        if(Protected(q,2.2f,false)||Paved(q,1.15f)||Footprint(q,3)){clear=false;break;}
                        float h=natural(q);hi=Mathf.Max(hi,h);lo=Mathf.Min(lo,h);
                    }
                    var facing=p-f*(depth*.5f+1.8f);
                    if(clear && (hi-lo>3.7f || baseY<SketchRegion.WaterLevel+1.2f || region.Water(facing)>-4.5f))clear=false;
                    if(!clear)continue;
                    int idx=Buildings.Count,id=city*10000+(zi*8+xi)*4+k;
                    int floors=kind==UrbanBuildingKind.PanelTower?rnd.Next(4,8):kind==UrbanBuildingKind.Apartment?rnd.Next(2,6):
                        kind==UrbanBuildingKind.Office?rnd.Next(2,5):kind==UrbanBuildingKind.School?2:kind==UrbanBuildingKind.RowHouse?rnd.Next(1,3):1;
                    bool crate=kind!=UrbanBuildingKind.Rubble&&(Next(0,1)<.57f||dist2<2.55f);
                    Index(lots,p,p,size.magnitude*.5f+7,idx);
                    Buildings.Add(new UrbanLot{Id=id,Center=p,Size=size,Side=s,Forward=f,Yaw=yaw,Base=baseY,Floors=floors,
                        Kind=kind,City=city,Parcel=Cell(p),Style=rnd.Next(),Crate=crate});
                }
            }
        }
    }

    internal sealed partial class ZoneWorld
    {
        SketchUrbanPlan urbanPlan;
        internal SketchUrbanPlan UrbanPlan {
            get {
                if(TerrainVersion<3)return null;
                if(urbanPlan==null)urbanPlan=new SketchUrbanPlan(Sketch,seed,CityShops,p=>DetailedHeight(p,SketchUrbanPlan.Cell(p)),UrbanStyleVersion);
                return urbanPlan;
            }
        }
        internal bool SketchUrbanObstacle(Vector2 position,float margin=0){
            var plan=UrbanPlan;return plan!=null&&(plan.Paved(position,margin)||plan.Footprint(position,margin+.48f));
        }
        internal float SketchUrbanHeight(Vector2 position,float natural){
            var plan=UrbanPlan;return plan!=null?plan.Grade(position,natural):natural;
        }
        Color SketchUrbanTint(Vector2 p,Color fallback)
        {
            if(UrbanStyleVersion<1)return fallback;
            var plan=UrbanPlan;float dirt=plan.Paving(p,out _,out _);
            bool besideFoundations=plan.Footprint(p,5.25f);
            float weight=besideFoundations?.48f:Mathf.SmoothStep(0,.64f,(dirt+5.5f)/5.5f);
            if(weight<.003f)return fallback;
            float patina=Noise(p.x,p.y,.16f,851);
            var citySoil=new Color(.325f,.303f,.257f)*(.83f+.29f*patina);
            return Color.Lerp(fallback,citySoil,weight);
        }
        Mesh urbanFarMesh;
        MeshFilter urbanFarFilter;
        Vector2Int urbanFarCell=new Vector2Int(int.MinValue,int.MinValue);
        int urbanFarLoaded=-1;
        readonly List<UrbanLot> skylineLots=new List<UrbanLot>(384);
        bool urbanNearView;
        internal int UrbanFarCount { get; private set; }

        void UpdateFarUrban(Vector2Int cell)
        {
            // Rebuild on chunk-grid changes, not player motion or every frame.
            if(cell==urbanFarCell && chunks.Count==urbanFarLoaded)return;
            var center=new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
            var plan=UrbanPlan;
            if(plan==null)return;
            if(UrbanStyleVersion>=3 && Sketch.Island!=null && Sketch.Island.Districts){
                UpdateDistrictView(plan,cell,center);
                return;
            }
            // A distant district can keep the same skyline for several tiles.
            // Re-evaluate immediately when the detailed city enters streaming range.
            if(!urbanNearView && urbanFarMesh!=null && Mathf.Abs(cell.x-urbanFarCell.x)<5 &&
               Mathf.Abs(cell.y-urbanFarCell.y)<5)return;
            urbanFarCell=cell;urbanFarLoaded=chunks.Count;UrbanFarCount=0;
            var visible=skylineLots;visible.Clear();urbanNearView=false;
            float distance=StructureRange;
            foreach(var b in plan.Buildings){
                if((b.Center-center).sqrMagnitude<620*620)urbanNearView=true;
                if(b.Kind==UrbanBuildingKind.Rubble || chunks.ContainsKey(b.Parcel) || (b.Center-center).sqrMagnitude>distance*distance)continue;
                visible.Add(b);
            }
            if(urbanFarMesh!=null){UnityEngine.Object.Destroy(urbanFarMesh);urbanFarMesh=null;}
            if(visible.Count==0){if(urbanFarFilter!=null){urbanFarFilter.sharedMesh=null;urbanFarFilter.gameObject.SetActive(false);}return;}
            visible.Sort((a,b)=>(a.Center-center).sqrMagnitude.CompareTo((b.Center-center).sqrMagnitude));
            var mesh=new DetailMesh();
            int cap=Mathf.Min(146,visible.Count);
            for(int i=0;i<cap;i++) Proxy(visible[i]);
            UrbanFarCount=cap;
            if(urbanFarFilter==null){
                var scenery=IndustrialArt.Group(root,"Дальние корпуса кварталов",Vector3.zero).gameObject;
                urbanFarFilter=scenery.AddComponent<MeshFilter>();
                var renderer=scenery.AddComponent<MeshRenderer>();renderer.sharedMaterial=vistaMaterial;
                renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            }
            urbanFarMesh=mesh.Finish("Город · дальний силуэт");urbanFarFilter.sharedMesh=urbanFarMesh;
            urbanFarFilter.gameObject.SetActive(true);

            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color){mesh.Tri(a,b,c,color);mesh.Tri(a,c,d,color);}
            void Proxy(UrbanLot b){
                float w=b.Size.x*.5f,d=b.Size.y*.5f;
                bool loft=b.Kind==UrbanBuildingKind.RowHouse||b.Kind==UrbanBuildingKind.Workshop||b.Kind==UrbanBuildingKind.Service;
                float r=(float)new Rng(b.Style).NextDouble();
                float story=b.Kind==UrbanBuildingKind.Workshop||b.Kind==UrbanBuildingKind.Service?Mathf.Lerp(3.55f,4.35f,r):
                    b.Kind==UrbanBuildingKind.School?3.38f:b.Kind==UrbanBuildingKind.Office?3.11f:Mathf.Lerp(2.83f,3.04f,r);
                float h=b.Floors*story+.13f;
                Vector3 P(float x,float y,float z)=>new Vector3(b.Center.x+b.Side.x*x+b.Forward.x*z,b.Base+y,b.Center.y+b.Side.y*x+b.Forward.y*z);
                float tint=.84f+.23f*((b.Style>>5)&255)/255f;
                Color wall=(b.Kind==UrbanBuildingKind.RowHouse?new Color(.551f,.455f,.373f):
                    b.Kind==UrbanBuildingKind.School?new Color(.60f,.554f,.465f):
                    b.Kind==UrbanBuildingKind.Workshop||b.Kind==UrbanBuildingKind.Service?new Color(.469f,.473f,.424f):
                    new Color(.563f,.548f,.496f))*tint;
                Color top=wall*.75f,shade=wall*.85f,glass=wall*.47f;
                Quad(P(-w,-.22f,-d),P(-w,h,-d),P(w,h,-d),P(w,-.22f,-d),wall);
                Quad(P(w,-.22f,d),P(w,h,d),P(-w,h,d),P(-w,-.22f,d),shade);
                Quad(P(-w,-.22f,d),P(-w,h,d),P(-w,h,-d),P(-w,-.22f,-d),shade);
                Quad(P(w,-.22f,-d),P(w,h,-d),P(w,h,d),P(w,-.22f,d),wall*.95f);
                if(loft){
                    float y=h+Mathf.Min(d*.44f,2.4f);
                    mesh.Tri(P(-w,h,-d),P(0,y,-d),P(w,h,-d),wall);
                    mesh.Tri(P(w,h,d),P(0,y,d),P(-w,h,d),shade);
                    Quad(P(-w,h,-d),P(-w,h,d),P(0,y,d),P(0,y,-d),new Color(.417f,.352f,.295f)*tint);
                    Quad(P(0,y,-d),P(0,y,d),P(w,h,d),P(w,h,-d),top);
                } else Quad(P(-w,h,-d),P(-w,h,d),P(w,h,d),P(w,h,-d),top);
                if((b.Center-center).sqrMagnitude>1100*1100)return;
                // Cheap horizontal broken window ribbons, not detailed windows or colliders.
                for(int f=0;f<b.Floors;f++){
                    float y=f*story+story*.40f,yy=y+story*.24f,zz=d+.04f;
                    float a=w*.77f,dip=w*.19f;
                    Quad(P(-a,y,-zz),P(-a,yy,-zz),P(-dip,yy,-zz),P(-dip,y,-zz),glass);
                    Quad(P(dip,y,-zz),P(dip,yy,-zz),P(a,yy,-zz),P(a,y,-zz),glass);
                    Quad(P(a,y,zz),P(a,yy,zz),P(-a,yy,zz),P(-a,y,zz),glass);
                }
            }
        }
        Mesh BuildUrbanStreet(Transform holder,Vector2Int cell,Vector3 origin){
            var plan=UrbanPlan;if(plan==null||!plan.HasPaving(cell))return null;
            // Clip nonoverlapping ground triangles to the street union; intersections do not z-fight.
            const float stride=1.5f;const int n=32;
            var mesh=new DetailMesh();var pos=new Vector3[(n+1)*(n+1)];var f=new float[pos.Length];var a=new float[pos.Length];
            for(int j=0;j<=n;j++)for(int i=0;i<=n;i++){
                int k=j*(n+1)+i;var p=new Vector2(origin.x+i*stride,origin.z+j*stride);
                f[k]=plan.Paving(p,out a[k],out _);pos[k]=new Vector3(i*stride,Height(p.x,p.y)+.018f,j*stride);
            }
            var poly=new Vector3[5];var asphalt=new float[5];
            for(int j=0;j<n;j++)for(int i=0;i<n;i++){int k=j*(n+1)+i;Cut(k,k+n+1,k+1);Cut(k+1,k+n+1,k+n+2);}
            void Cut(int x,int y,int z){
                int flat=0;
                for(int i=0;i<3;i++){
                    int u=i==0?x:i==1?y:z,v=i==0?y:i==1?z:x;float q=f[u],r=f[v];
                    if(q>=0){poly[flat]=pos[u];asphalt[flat++]=a[u];}
                    if((q>=0)!=(r>=0)){float t=q/(q-r);poly[flat]=Vector3.Lerp(pos[u],pos[v],t);asphalt[flat++]=Mathf.Lerp(a[u],a[v],t);}
                }
                for(int j=1;j<flat-1;j++){
                    var mid=(poly[0]+poly[j]+poly[j+1])*(1f/3);
                    float lane=(asphalt[0]+asphalt[j]+asphalt[j+1])/3, stain=Noise(origin.x+mid.x,origin.z+mid.z,.284f,681);
                    var tone=Color.Lerp(new Color(.40f,.383f,.333f),new Color(.255f,.271f,.252f),Mathf.SmoothStep(0,1,(lane+.35f)*2.1f))*(.84f+.28f*stain);
                    if(UrbanStyleVersion>=1 && lane<-.22f){
                        float seam=Mathf.Min(Mathf.Repeat(origin.x+mid.x,.77f),Mathf.Repeat(origin.z+mid.z,1.81f))<.10f?.81f:1f;
                        tone=new Color(.465f,.454f,.410f)*(.85f+.22f*stain)*seam;
                    }
                    if(lane<-.49f && lane>-.82f)tone*=1.17f;mesh.Tri(poly[0],poly[j],poly[j+1],tone);
                }
            }
            var street=mesh.Finish("Асфальт · улицы и площади");
            var obj=IndustrialArt.Group(holder,"Городские улицы V3",Vector3.zero).gameObject;
            obj.AddComponent<MeshFilter>().sharedMesh=street;
            var mr=obj.AddComponent<MeshRenderer>();mr.sharedMaterial=art.Asphalt;mr.shadowCastingMode=ShadowCastingMode.Off;return street;
        }
        void BuildUrbanDistrict(Transform holder,Vector2Int cell,Vector3 origin){
            var plan=UrbanPlan;if(plan==null)return;
            if(UrbanStyleVersion>=1)BuildUrbanStreetDetails(holder,cell,origin);
            Transform area=null;
            foreach(var lot in plan.Here(cell)){
                if(area==null)area=IndustrialArt.Group(holder,"Квартал V3 · "+Sites.Points[lot.City].Name,Vector3.zero);
                var p=new Vector3(lot.Center.x-origin.x,lot.Base+.015f,lot.Center.y-origin.z);
                var building=IndustrialArt.Group(area,"Дом V3 · "+lot.Kind+" · "+lot.Id,p);
                building.localRotation=Quaternion.Euler(0,lot.Yaw,0);
                // The original lot's origin, yaw, landmark ID and inventory key remain authoritative.
                if(WorldLayoutVersion>=SketchUrbanPlan.BranchLayout && UrbanStyleVersion>=4 && !lot.Dungeon){BuildBranchLot(building,lot);continue;}
                Vector3 contents;
                if(UrbanStyleVersion<4 || !RadtownComplexGenerator.TryBuildUrbanLot(building,lot,seed,art,out contents)){
                    var pick=SketchUrbanArt.Build(art,building,lot.Kind,lot.Size,lot.Floors,lot.Style,UrbanStyleVersion>=3);
                    contents=building.InverseTransformPoint(pick);
                    if(lot.Kind!=UrbanBuildingKind.Rubble)contents=DecorateCityHouse(building,lot,contents);
                } else building.gameObject.AddComponent<RadtownWorldMarker>().StableKey="urban-house/"+lot.City+"/"+lot.Id;
                if(lot.Crate)game.PlaceHouseCrate(building,contents,"urban-house/"+lot.City+"/"+lot.Id,lot.Style^83217);
                if(lot.Dungeon){
                    float direction=contents.x>0?-1:1;
                    game.PlaceDungeonEntrance(building,contents+new Vector3(direction*1.35f,0,.62f),"urban-dungeon/"+lot.City+"/"+lot.Id,2);
                }
            }
            foreach(var plaza in plan.Squares){
                if(SketchUrbanPlan.Cell(plaza.Center)!=cell)continue;
                var p=new Vector3(plaza.Center.x-origin.x,plaza.Level+.02f,plaza.Center.y-origin.z);
                var square=IndustrialArt.Group(holder,"Площадь V3",p);
                Vector3 right=new Vector3(plaza.Side.x,0,plaza.Side.y);
                for(int i=-1;i<=1;i+=2){
                    var seat=right*i*3.1f;
                    art.Box(square,"Опора скамьи",seat+Vector3.up*.29f,new Vector3(.91f,.58f,.39f),art.Concrete,true);
                    art.Box(square,"Лавка",seat+Vector3.up*.60f,new Vector3(1.67f,.14f,.54f),art.Timber,true);
                }
                if(UrbanStyleVersion>=3 && plaza.Size.x==29){
                    var solid=square.gameObject.AddComponent<CapsuleCollider>();
                    solid.center=Vector3.up*6.5f;solid.height=13;solid.radius=2.06f;
                    square.gameObject.layer=8;
                    for(int i=0;i<8;i++){
                        var trunk=square.gameObject.AddComponent<CapsuleCollider>();
                        trunk.center=ParkTree(i)+Vector3.up*2;trunk.height=4.2f;trunk.radius=.19f;
                    }
                    continue;
                }
                art.Box(square,"Цоколь обелиска",Vector3.up*.18f,new Vector3(1.64f,.35f,1.64f),art.Concrete,true);
                art.Facet(square,"Памятный знак",Vector3.up*1.59f,new Vector3(.78f,2.54f,.79f),art.Paint("#797463"),true);
            }
        }
    }
}
