using System.Collections.Generic;
using UnityEngine;
using Rng = System.Random;

namespace Sector17
{
    internal struct SketchStop
    {
        public string Name;
        public Vector2 Track,Platform,Forward;
        public float Along;
        public int Index;
    }
    internal enum SketchPlace { Base, City1, City2, City3, Village, Refuge, Hamlet, Lab, Power, Station, Halt, Relay, Thermal, Pump }
    internal struct SketchPoint
    {
        internal readonly string Name, Badge;
        internal readonly SketchPlace Place;
        internal readonly SiteKind Kind;
        internal readonly Vector2Int Cell;
        SketchPoint(string name,string badge,SketchPlace place,SiteKind kind,Vector2Int cell) {
            Name=name;Badge=badge;Place=place;Kind=kind;Cell=cell;
        }
        internal SketchPoint At(Vector2Int c)=>new SketchPoint(Name,Badge,Place,Kind,c);
        internal SketchPoint(string name,string badge,SketchPlace place,int px,int py,SiteKind kind=SiteKind.None) {
            Name=name;Badge=badge;Place=place;Kind=kind;
            Vector2 v=SketchRegion.FromPixel(px,py);
            Cell=new Vector2Int(Mathf.FloorToInt(v.x/48),Mathf.FloorToInt(v.y/48));
        }
    }

    // Architectural anchors. A district is several streamed cells, not a dot on the map.
    internal static class SketchSites
    {
        internal static readonly SketchPoint[] Points={
            new SketchPoint("Стартовый пост","17",SketchPlace.Base,735,750),
            new SketchPoint("Разрушенный город 1","1",SketchPlace.City1,639,231,SiteKind.Store),
            new SketchPoint("Разрушенный город 2","2",SketchPlace.City2,90,680),
            new SketchPoint("Заброшенный город 3","3",SketchPlace.City3,259,220),
            new SketchPoint("Восточная деревня","Д",SketchPlace.Village,941,383),
            new SketchPoint("Посёлок у дороги","П",SketchPlace.Refuge,501,449),
            new SketchPoint("Западный хутор","Х",SketchPlace.Hamlet,221,389),
            new SketchPoint("Лаборатория SCP","Л",SketchPlace.Lab,341,553,SiteKind.Laboratory),
            new SketchPoint("Энергостанция","Э",SketchPlace.Power,531,642,SiteKind.Factory),
            new SketchPoint("Узловая станция","С",SketchPlace.Station,551,183,SiteKind.Outpost),
            new SketchPoint("Западная платформа","Ж",SketchPlace.Halt,69,282),
            new SketchPoint("Юго-западная платформа","Ж",SketchPlace.Halt,166,649),
            new SketchPoint("Южная платформа","Ж",SketchPlace.Halt,410,699),
            new SketchPoint("Восточная платформа","Ж",SketchPlace.Halt,862,647),
            new SketchPoint("Пост лесников","Б",SketchPlace.Relay,641,497),
            new SketchPoint("Термальный склон","Т",SketchPlace.Thermal,436,512,SiteKind.Thermal),
            new SketchPoint("Речной водозабор","Н",SketchPlace.Pump,810,266,SiteKind.Pump)
        };
        internal static readonly Vector2Int[] CityOffsets={new Vector2Int(0,0),new Vector2Int(1,0),new Vector2Int(-1,0),new Vector2Int(0,1),new Vector2Int(0,-1),new Vector2Int(1,1)};
        static readonly Dictionary<Vector2Int,int> parcels=new Dictionary<Vector2Int,int>();
        static readonly Dictionary<Vector2Int,int> centers=new Dictionary<Vector2Int,int>();
        static SketchSites() {
            for(int i=0;i<Points.Length;i++){parcels[Points[i].Cell]=i;centers[Points[i].Cell]=i;}
            for(int i=0;i<Points.Length;i++){
                var p=Points[i];int count=IsCity(p.Place)?(p.Place==SketchPlace.City1?6:5):p.Place==SketchPlace.Village?3:1;
                for(int n=1;n<count;n++){var c=p.Cell+CityOffsets[n];if(!parcels.ContainsKey(c))parcels[c]=i;}
                // On the large sheet these are districts, not isolated single block prefabs.
                // Keep boulevards and derelict squares open between groups of streamed lots.
                if(IsCity(p.Place)||p.Place==SketchPlace.Village){
                    float factor=SketchRegion.MetersPerPixel;
                    float rx=(p.Place==SketchPlace.Village?22:47)*factor/48f,rz=(p.Place==SketchPlace.Village?12:34)*factor/48f;
                    int nx=Mathf.CeilToInt(rx),nz=Mathf.CeilToInt(rz);
                    for(int dz=-nz;dz<=nz;dz++)for(int dx=-nx;dx<=nx;dx++){
                        float xx=(dx+.16f*dz)/rx,zz=dz/rz;
                        var c=p.Cell+new Vector2Int(dx,dz);
                        if(xx*xx+zz*zz>1 || parcels.ContainsKey(c))continue;
                        // Larger centers have parallel streets with irregular open pockets and empty lots.
                        uint pattern=WorldLayout.Hash(9811+i,c.x,c.y,382);
                        if((Mathf.Abs(dx)%5==3 && Mathf.Abs(dz)%3!=0)||pattern%7==0)continue;
                        parcels[c]=i;
                    }
                }

            }
        }
        internal static SketchStop[] Stops(SketchRegion region)=>SketchSitePlan.For(region).Stops;
        internal static SketchStop[] LocateStops(SketchRegion region,SketchPoint[] points){
            var list=new List<SketchStop>();var rail=region.Boundary[0];
            var prefix=new float[rail.Length];
            for(int i=1;i<rail.Length;i++)prefix[i]=prefix[i-1]+Vector2.Distance(rail[i-1],rail[i]);
            float routeLength=prefix[prefix.Length-1];
            Vector2 Route(float s){
                if(routeLength<.1f)return rail[0];
                s=Mathf.Repeat(s,routeLength);
                int lo=0,hi=prefix.Length-1;
                while(hi-lo>1){int m=(lo+hi)>>1;if(prefix[m]<=s)lo=m;else hi=m;}
                return Vector2.Lerp(rail[lo],rail[hi],(s-prefix[lo])/Mathf.Max(.001f,prefix[hi]-prefix[lo]));
            }
            float BoardingPenalty(float along,int side,float offset)
            {
                float penalty=0;
                for(int s=-32;s<=32;s+=8){
                    var center=Route(along+s);
                    var run=(Route(along+s+2.7f)-Route(along+s-2.7f)).normalized;
                    var norm=new Vector2(run.y,-run.x)*side;
                    var platform=center+norm*offset;
                    if(region.Water(center)>-6||region.Water(platform)>-7||region.Water(center+norm*(offset+2.8f))>-5)penalty+=2450000;
                    if(region.Road(platform)>-4.1f)penalty+=56400;
                }
                return penalty;
            }

            for(int i=0;i<points.Length;i++){
                var site=points[i];if(site.Place!=SketchPlace.Station&&site.Place!=SketchPlace.Halt)continue;
                var refp=new Vector2((site.Cell.x+.5f)*48,(site.Cell.y+.5f)*48);
                float best=float.PositiveInfinity,along=0;SketchStop found=default;
                for(int j=1;j<rail.Length;j++){
                    var a=rail[j-1];var v=rail[j]-a;float length=v.magnitude;if(length<.0001f)continue;
                    float t=Mathf.Clamp01(Vector2.Dot(refp-a,v)/(length*length));
                    var track=a+t*v;var forward=v/length;var right=new Vector2(forward.y,-forward.x);
                    // Prefer a straight, dry boarding section of the loop, not a road junction or viaduct.
                    for(int side=-1;side<=1;side+=2){
                        float offset=5.1f+1.5f*(region.TrackScale-1f);
                        var platform=track+right*side*offset;
                        float rank=(refp-platform).sqrMagnitude;
                        if(rank>=best)continue;
                        float score=rank+BoardingPenalty(along+t*length,side,offset);
                        if(score>=best)continue;best=score;
                        found=new SketchStop{Name=site.Name,Track=track,Platform=platform,Forward=forward,Along=along+t*length,Index=i};
                    }along+=length;
                }
                list.Add(found);
            }
            return list.ToArray();
        }
        internal static bool IsCity(SketchPlace k)=>k==SketchPlace.City1||k==SketchPlace.City2||k==SketchPlace.City3;
        internal static bool Has(int x,int z)=>parcels.ContainsKey(new Vector2Int(x,z));
        internal static IEnumerable<KeyValuePair<Vector2Int,int>> RtParcels=>parcels;
        internal static int Parcel(Vector2Int c)=>parcels.TryGetValue(c,out int i)?i:-1;
        internal static SiteKind Site(int x,int z)=>centers.TryGetValue(new Vector2Int(x,z),out int i)?Points[i].Kind:SiteKind.None;
        internal static Vector2Int CellFor(SiteKind role) {foreach(var p in Points)if(p.Kind==role)return p.Cell;return Vector2Int.zero;}
    }

    // One authoritative exterior site plan per region. Existing saves delegate to the original static table.
    internal sealed class SketchSitePlan
    {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SketchRegion,SketchSitePlan> plans=
            new System.Runtime.CompilerServices.ConditionalWeakTable<SketchRegion,SketchSitePlan>();
        static readonly SketchSitePlan legacy=new SketchSitePlan(null);
        internal readonly SketchPoint[] Points;
        readonly Dictionary<Vector2Int,int> parcels=new Dictionary<Vector2Int,int>(), centers=new Dictionary<Vector2Int,int>();
        readonly SketchRegion region;
        SketchStop[] stopPlan;
        internal static SketchSitePlan For(SketchRegion region)=>region==null?legacy:plans.GetValue(region,r=>new SketchSitePlan(r));
        bool Procedural=>region!=null&&region.WorldLayoutVersion>=1;
        internal static Vector2Int AnchorCell(SketchRegion r,int index)
        {
            var c=SketchSites.Points[index].Cell;
            if(index==0||r==null||r.WorldLayoutVersion<1)return c;
            if(r.Island!=null)return r.Island.Cells[index];
            float cell=WorldLayout.ChunkSize;
            var anchor=r.WarpWorld(new Vector2((c.x+.5f)*cell,(c.y+.5f)*cell));
            return new Vector2Int(Mathf.FloorToInt(anchor.x/cell),Mathf.FloorToInt(anchor.y/cell));
        }
        internal SketchSitePlan(SketchRegion region)
        {
            this.region=region;Points=SketchSites.Points;
            if(!Procedural)return;
            Points=new SketchPoint[SketchSites.Points.Length];
            for(int i=0;i<Points.Length;i++){
                var original=SketchSites.Points[i];var c=AnchorCell(region,i);
                Points[i]=original.At(c);
                parcels[c]=i;centers[c]=i;
            }
            for(int i=0;i<Points.Length;i++){
                var p=Points[i];
                bool city=SketchSites.IsCity(p.Place);
                int radius=city?5:p.Place==SketchPlace.Village?3:1;
                for(int n=1;n<radius;n++){
                    var c=p.Cell+SketchSites.CityOffsets[n];
                    if(!parcels.ContainsKey(c))parcels[c]=i;
                }
                if(!city && p.Place!=SketchPlace.Village)continue;
                // The urban art/road planner owns the actual inner towns. This is the district's
                // envelope for neighborhood dressing, hidden shop parcels and field-map shading.
                float rx=(city?47:22)*SketchRegion.MetersPerPixel/WorldLayout.ChunkSize;
                float rz=(city?34:12)*SketchRegion.MetersPerPixel/WorldLayout.ChunkSize;
                for(int x=-Mathf.CeilToInt(rx);x<=Mathf.CeilToInt(rx);x++)
                for(int z=-Mathf.CeilToInt(rz);z<=Mathf.CeilToInt(rz);z++){
                    float a=(x+.16f*z)/rx,b=z/rz;
                    var c=p.Cell+new Vector2Int(x,z);
                    if(a*a+b*b>1||parcels.ContainsKey(c))continue;
                    parcels[c]=i;
                }
            }
        }
        internal IEnumerable<KeyValuePair<Vector2Int,int>> RtParcels=>Procedural?parcels:SketchSites.RtParcels;
        internal int Parcel(Vector2Int c)=>!Procedural?SketchSites.Parcel(c):parcels.TryGetValue(c,out int i)?i:-1;
        internal bool Has(int x,int z)=>Parcel(new Vector2Int(x,z))>=0;
        internal SiteKind Site(int x,int z)=>!Procedural?SketchSites.Site(x,z):
            centers.TryGetValue(new Vector2Int(x,z),out int i)?Points[i].Kind:SiteKind.None;
        internal Vector2Int CellFor(SiteKind role){
            foreach(var p in Points)if(p.Kind==role)return p.Cell;
            return Vector2Int.zero;
        }
        internal SketchStop[] Stops=>region==null?System.Array.Empty<SketchStop>():
            stopPlan??(stopPlan=SketchSites.LocateStops(region,Points));
    }

    internal sealed partial class ZoneWorld
    {
        SketchSitePlan sitePlan;
        internal SketchSitePlan Sites=>sitePlan??(sitePlan=SketchSitePlan.For(Sketch));
        internal SiteKind SketchSite(int x,int z)=>researchCells.Contains(new Vector2Int(x,z))?SiteKind.Laboratory:Sites.Site(x,z);
        internal bool SketchOccupied(Vector2 v)=>SketchOccupied(v,null);
        // Keep the remaining occupancy and all exact surviving station checks unchanged.
        bool SketchOccupied(Vector2 v,List<SketchStop> coverStations){
            if(WorldLayoutVersion>=4 && PrototypeParcelReserved(v))return true;
            var cell=new Vector2Int(Mathf.FloorToInt(v.x/48),Mathf.FloorToInt(v.y/48));
            if(coverStations==null)
            {
                foreach(var st in Sites.Stops)if(StationGroundReserved(st,v))return true;
            }
            else
            {
                foreach(var st in coverStations)if(StationGroundReserved(st,v))return true;
            }
            int parcel=Sites.Parcel(cell);
            if(parcel<0)return researchCells.Contains(cell);
            if(TerrainVersion>=3 && SketchSites.IsCity(Sites.Points[parcel].Place)){
                if(!HasHiddenShops)return false;
                PlanRetail();
                return retailByCell.TryGetValue(cell,out var stop) &&
                    (v-new Vector2(stop.Center.x,stop.Center.z)).sqrMagnitude<104;
            }
            return Mathf.Abs(v.x-48*cell.x-24)<21 && Mathf.Abs(v.y-48*cell.y-24)<21;
        }
        void BuildSketchLandmark(Transform holder,Vector2Int cell,Vector3 origin) {
            if(WorldLayoutVersion>=4)BuildPrototypeParcel(holder,cell,origin);
            if(TerrainVersion>=3)BuildUrbanDistrict(holder,cell,origin);
            BuildAtlasPlatforms(holder,cell,origin);int id=Sites.Parcel(cell);
            if(id<0){BuildRadtownAnnex(holder,cell,origin);return;}
            var p=Sites.Points[id];var type=p.Place;
            bool central=p.Cell==cell, hasStock=central&&(p.Kind!=SiteKind.None || type==SketchPlace.Base);
            var rng=new Rng(unchecked((int)WorldLayout.Hash(seed,cell.x,cell.y,9231)));
            var district=IndustrialArt.Group(holder,"Район · "+p.Name,Vector3.zero);
            if(HasHiddenShops && SketchSites.IsCity(type))BuildRetailShop(district,cell,origin);
            if(TerrainVersion>=3 && SketchSites.IsCity(type))return;
            if(type==SketchPlace.Base ||type==SketchPlace.Thermal ||type==SketchPlace.Pump) return; // Existing functional buildings.
            bool BuiltAt(float x,float z,float radius,out Transform baseNode,string name,bool allowRail=false){
                baseNode=null;
                float px=origin.x+x,pz=origin.z+z;
                var w=new Vector2(px,pz);
                if(Sketch.Water(w)>-radius || Sketch.Road(w)>-radius || (!allowRail && Sketch.Rail(w)>-radius))return false;
                baseNode=IndustrialArt.Group(district,name,new Vector3(x,Height(px,pz),z)); return true;
            }
            if(type==SketchPlace.Lab){
                if(central)return; // The staffed block has its own antenna array.
                for(int n=0;n<2;n++)if(BuiltAt(8+n*32,33,1.8f,out var tower,"Мачта связи"))Tower(tower,7.8f+n*1.7f);
            } else if(type==SketchPlace.Power){
                for(int n=0;n<2;n++)if(BuiltAt(n==0?8:40,34,4,out var tower,"Силовой узел")){
                    art.Facet(tower,"Основание градирни",new Vector3(0,1.5f,0),new Vector3(5,3,5),art.Concrete,true);
                    art.Facet(tower,"Обечайка",new Vector3(0,4.6f,0),new Vector3(4.5f,4.2f,4.5f),art.Concrete,true);
                    art.Facet(tower,"Верхний пояс",new Vector3(0,6.8f,0),new Vector3(5.1f,.45f,5.1f),art.Beam);
                    art.Pipe(tower,new Vector3(2,.4f,0),new Vector3(3.9f,.4f,0),.44f,art.Metal);
                }
            } else if(SketchSites.IsCity(type) || type==SketchPlace.Village ||type==SketchPlace.Refuge ||type==SketchPlace.Hamlet || type==SketchPlace.Relay){
                var offsets=new[]{new Vector2(9,11),new Vector2(36,11),new Vector2(10,36),new Vector2(37,36)};
                int count=type==SketchPlace.Relay?1:type==SketchPlace.Hamlet?2:4;
                for(int n=0;n<count;n++){
                    float x=offsets[n].x+rng.Next(-1,2),z=offsets[n].y+rng.Next(-1,2);
                    if(!BuiltAt(x,z,4.9f,out var part,"Застройка "+(n+1)))continue;
                    part.localRotation=Quaternion.Euler(0,(n%2)*180+rng.Next(-8,9),0);
                    if(SketchSites.IsCity(type))Ruin(part,rng,type==SketchPlace.City3, type==SketchPlace.City1?3:2);
                    else Cottage(part,rng,type==SketchPlace.Relay);
                }
            }
            if(central && type!=SketchPlace.Station && BuiltAt(25,6,1.1f,out var sign,"Дорожный указатель",true)){
                art.Box(sign,"Стойка",new Vector3(0,1.0f,0),new Vector3(.13f,2f,.15f),art.Beam,true); Placard(sign,p.Name.ToUpperInvariant(),new Vector3(0,1.78f,0),4.3f);
            }
        }
        void BuildAtlasPlatforms(Transform holder,Vector2Int cell,Vector3 origin){
            foreach(var stop in Sites.Stops){
                if(SketchUrbanPlan.Cell(stop.Platform)!=cell)continue;
                BuildPlayableStation(holder,stop,origin);
            }
        }
        void Placard(Transform p,string label,Vector3 pos,float width){
            art.Box(p,"Эмаль",pos,new Vector3(width,.58f,.10f),art.Paint("#314B48"));
            IndustrialArt.Sign(p,label,pos+Vector3.back*.061f,.081f,new Color(.89f,.87f,.70f));
        }
        void Tower(Transform t,float y) {
            for(int n=0;n<4;n++){var foot=new Vector3((n%2==0?1:-1)*1.1f,0,(n<2?1:-1)*1.1f);art.Pipe(t,foot,new Vector3(foot.x*.20f,y,foot.z*.20f),.14f,art.Metal);}
            for(int n=0;n<3;n++)art.Box(t,"Поперечина",new Vector3(0,1.4f+n*2.15f,0),new Vector3(1.8f-n*.36f,.18f,1.8f-n*.36f),art.Beam);
            art.Box(t,"Метка мачты",new Vector3(0,y,0),new Vector3(.35f,.48f,.35f),art.Red);
        }
        void Cottage(Transform p,Rng rng,bool forest){
            float w=4.5f+(float)rng.NextDouble(),d=4f+(float)rng.NextDouble(),h=2.7f;
            var siding=forest?art.Timber:art.Paint(rng.Next(2)==0?"#786C59":"#60685E");
            art.Box(p,"Сруб",new Vector3(0,h*.5f,0),new Vector3(w,h,d),siding,true);
            art.Facet(p,"Крыша",Vector3.up*(h-.02f),new Vector3(w+.6f,1.5f,d+.8f),art.Beam,false,art.Gable);
            art.Box(p,"Труба",new Vector3(w*.3f,h+1.15f,.7f),new Vector3(.53f,1.9f,.56f),art.Paint("#845F4D"));
            art.Box(p,"Дверь",new Vector3(-1.2f,1f,-d*.5f-.02f),new Vector3(.94f,2,.08f),art.Timber);
            for(int i=0;i<2;i++){
                float xx=.35f+i*1.36f;art.Box(p,"Окно",new Vector3(xx,1.63f,-d*.5f-.06f),new Vector3(.86f,.77f,.08f),art.Paint("#414F53"));
                art.Box(p,"Переплёт",new Vector3(xx,1.63f,-d*.5f-.12f),new Vector3(.065f,.77f,.04f),art.Timber);
            }
        }
        void Ruin(Transform p,Rng rng,bool abandoned,int maxFloors){
            float w=6f+(float)rng.NextDouble(),d=4.8f+(float)rng.NextDouble();
            int floors=rng.Next(1,maxFloors+1);float h=2.54f*floors;
            Material masonry=art.Paint(rng.Next(3)==0?"#806B59":abandoned?"#666E61":"#808078");
            // Hollow shell, with genuine window and door apertures and traversable interior.
            art.Box(p,"Торец",new Vector3(-w/2,h/2,0),new Vector3(.28f,h,d),masonry,true);
            art.Box(p,"Задний простенок",new Vector3(-w*.26f,h/2,d/2),new Vector3(w*.51f,h,.25f),masonry,true);
            for(int j=0;j<=3;j++){
                float x=(j/3f-.5f)*w;float high=j==3&&!abandoned?Mathf.Max(1,h-1.6f):h;
                art.Box(p,"Простенок",new Vector3(x,high*.5f,-d/2),new Vector3(.54f,high,.30f),masonry,true);
            }
            for(int f=1;f<=floors;f++){
                float y=f*2.54f-.20f;art.Box(p,"Перемычка",new Vector3(-w*.09f,y,-d/2),new Vector3(w*.85f,.42f,.34f),masonry,true);
                art.Box(p,"Фрагмент перекрытия",new Vector3(-w*.30f,y,0),new Vector3(w*.42f,.22f,d),art.Concrete,true);
                if(abandoned)art.Box(p,"Подоконник",new Vector3(0,y-1.55f,-d/2),new Vector3(w*.37f,.29f,.30f),masonry,true);
            }
            art.Box(p,"Правый простенок",new Vector3(w/2,1.25f,d*.26f),new Vector3(.24f,2.5f,d*.45f),masonry,true);
            for(int j=0;j<3;j++){
                var rock=art.Box(p,"Обрушенная кладка",new Vector3((float)rng.NextDouble()*w-w*.42f,.2f,(float)rng.NextDouble()*d*.3f),new Vector3(.8f,.42f,.55f),masonry);
                rock.transform.localRotation=Quaternion.Euler(7,rng.Next(180),15);
            }
        }
    }
}
