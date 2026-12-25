using System.Collections.Generic;
using UnityEngine;
using Rng=System.Random;

namespace Sector17
{
    internal sealed partial class SketchUrbanPlan
    {
        internal const int BranchLayout=6;
        static readonly UrbanBuildingKind[] BranchKinds={
            UrbanBuildingKind.RowHouse,UrbanBuildingKind.Apartment,UrbanBuildingKind.PanelTower,
            UrbanBuildingKind.Office,UrbanBuildingKind.Workshop,UrbanBuildingKind.School,
            UrbanBuildingKind.Service,UrbanBuildingKind.Clinic,UrbanBuildingKind.Retail,UrbanBuildingKind.Garage};
        int branchLotOrdinal;

        // A connected, irregular, open street tree. All places derive from the same
        // seed plan as terrain, streaming, map, loot and RT directory; no scene random.
        void BranchCity(int city)
        {
            var c=sites.Points[city].Cell;
            var center=new Vector2((c.x+.5f)*Bin,(c.y+.5f)*Bin);
            var rng=new Rng(unchecked((int)WorldLayout.Hash(seed,c.x,c.y,80761+city)));
            float N(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            var axis=region.Island.CityOut[city].normalized;
            var side=new Vector2(axis.y,-axis.x);
            var streets=new List<UrbanStreet>(48);
            // The surveyed city feeder already reaches from the arterial to the 352m
            // gate. Join its last point rather than adding an unrelated road network.
            var feeder=region.Roads[city+1];
            Vector2 gate=feeder[feeder.Length-1];
            var trunk=new List<Vector2>{gate};
            var p=gate;float lateral=0;
            for(int i=1;i<=13;i++){
                lateral=Mathf.Clamp(lateral+N(-28,28),-102,102);
                var desired=center+axis*(352-i*43)+side*lateral;
                if(!TryBranchSegment(p,desired,10.6f,city,true,2.1f,streets)){
                    if(!TryBranchSegment(p,center+axis*(352-i*43),10.6f,city,true,2.1f,streets))break;
                    desired=center+axis*(352-i*43);lateral=0;
                }
                trunk.Add(desired);p=desired;
            }
            // Unequal branch lengths and angles. No ring, grid, or opposing mirrored arms.
            for(int i=2;i<trunk.Count;i++){
                if(rng.NextDouble()<.19)continue;
                int dir=(rng.NextDouble()<.52)?1:-1;
                for(int branch=0;branch<(i%4==0?2:1);branch++){
                    p=trunk[i];var branchDirection=(side*dir-axis*N(.15f,.47f)).normalized;
                    int count=rng.Next(2,7);
                    for(int step=0;step<count;step++){
                        Vector2 next=p+branchDirection*N(36,55)+axis*N(-12,10);
                        if((next-center).sqrMagnitude>335*335)break;
                        if(!TryBranchSegment(p,next,7.2f,city,false,1.55f,streets))break;
                        p=next;
                        if(step==1 && branch==0 && rng.NextDouble()<.55){
                            var spur=p-axis*N(35,51)+side*dir*N(12,26);
                            if((spur-center).sqrMagnitude<320*320)
                                TryBranchSegment(p,spur,5.2f,city,false,1.25f,streets);
                        }
                    }
                    dir=-dir;
                }
            }
            if(streets.Count<13)ExpandCompactBranchCity(city,center,axis,streets);
            // Buildings face the exact accepted road, not an imaginary grid.
            int number=0;
            foreach(var s in streets){
                Vector2 along=(s.B-s.A).normalized;float length=Vector2.Distance(s.A,s.B);
                var normal=new Vector2(along.y,-along.x);
                for(int sign=-1;sign<=1;sign+=2){
                    float t=N(11,14);
                    while(t<length-9){
                        float width=N(11.8f,16.9f),depth=N(11.8f,17.2f);
                        int idx=number%BranchKinds.Length;
                        // Advance only after a real accepted building, guaranteeing
                        // diversity wherever the surveyed space can fit ten plots.
                        var type=BranchKinds[(idx+city*3)%BranchKinds.Length];
                        if(type==UrbanBuildingKind.PanelTower||type==UrbanBuildingKind.Office||type==UrbanBuildingKind.School){width=Mathf.Max(width,15);depth=Mathf.Max(depth,14);}
                        var outward=normal*sign;
                        var pos=s.A+along*t+outward*(s.Width*.5f+s.Sidewalk+3+depth*.5f);
                        int floors=BranchFloors(type,rng);
                        if(TryBranchLot(city,pos,new Vector2(width,depth),outward,type,floors,rng.Next(),true))number++;
                        t+=width+N(3.2f,6.6f);
                    }
                }
            }
        }

        // A narrow river/rail corridor or slope can stop the first trunk very early.
        // Grow real connected side streets from already accepted junctions instead of
        // relaxing terrain protection or counting disconnected decorative road fragments.
        void ExpandCompactBranchCity(int city,Vector2 center,Vector2 axis,List<UrbanStreet> streets)
        {
            if(streets.Count==0||streets.Count>=13)return;
            const int target=19,maxProbes=1152;
            var nodes=new List<Vector2>(24);
            void AddNode(Vector2 q)
            {
                foreach(var old in nodes)if((old-q).sqrMagnitude<.15f*.15f)return;
                nodes.Add(q);
            }
            foreach(var street in streets){AddNode(street.A);AddNode(street.B);}
            // Independent random stream: already successful city plans are untouched.
            var random=new Rng(unchecked((int)WorldLayout.Hash(seed,city,streets.Count,80791)));
            float phase=(float)random.NextDouble()*22.5f;
            int probes=0,iteration=0;
            while(streets.Count<target&&probes<maxProbes)
            {
                bool placed=false;
                int count=nodes.Count;
                int offset=random.Next(count);
                for(int n=0;n<count&&!placed&&probes<maxProbes;n++)
                {
                    Vector2 from=nodes[(offset+n)%count];
                    int degree=0;
                    foreach(var street in streets)
                        if((street.A-from).sqrMagnitude<.15f*.15f||(street.B-from).sqrMagnitude<.15f*.15f)degree++;
                    if(degree>=3)continue;
                    var inward=(center-from).normalized;
                    if(inward.sqrMagnitude<.5f)inward=-axis;
                    // Search center-facing, sideways and angled corridors deterministically.
                    // Alternate the angular fan and use a shorter legal block around obstacles.
                    for(int step=0;step<16&&!placed&&probes<maxProbes;step++)
                    {
                        int fan=(step+1)/2*(step%2==0?1:-1);
                        float radians=(phase+fan*22.5f+(iteration%2==0?0:11.25f))*Mathf.Deg2Rad;
                        float c=Mathf.Cos(radians),s=Mathf.Sin(radians);
                        var direction=new Vector2(inward.x*c-inward.y*s,inward.x*s+inward.y*c);
                        for(int size=0;size<3&&!placed&&probes<maxProbes;size++)
                        {
                            float length=size==0?46:size==1?34:25;
                            var to=from+direction*length;
                            probes++;
                            if((to-center).sqrMagnitude>335*335)continue;
                            const float width=7.2f,walk=1.55f;
                            if(!CompactBranchUnclipped(from,to,width,walk,streets))continue;
                            if(!TryBranchSegment(from,to,width,city,false,walk,streets))continue;
                            AddNode(to);placed=true;
                        }
                    }
                }
                if(!placed)break;
                iteration++;
            }
        }

        bool CompactBranchUnclipped(Vector2 a,Vector2 b,float width,float walk,List<UrbanStreet> accepted)
        {
            // Require a genuine new endpoint, not a duplicate junction, overlap or loop.
            foreach(var old in accepted)
                if(Distance(b,old.A,old.B,out _)<(width+old.Width)*.5f+2.6f)return false;
            // AddStreet's clipping samples differ slightly from the 4m candidate scan.
            // Preflight each exact 8m subdivision and midpoint before committing a full
            // street so the new endpoint always really exists in the same connected tree.
            float safety=width*.5f+Mathf.Max(1.8f,walk+.45f);
            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/8));
            for(int j=0;j<steps;j++)
            {
                var u=Vector2.Lerp(a,b,(float)j/steps);
                var v=Vector2.Lerp(a,b,(float)(j+1)/steps);
                if(Protected(u,safety,true)||Protected(v,safety,true)||Protected((u+v)*.5f,safety,true)||
                    Mathf.Abs(natural(u)-natural(v))>Vector2.Distance(u,v)*.41f)return false;
            }
            return true;
        }

        bool TryBranchSegment(Vector2 a,Vector2 b,float width,int city,bool main,float walk,List<UrbanStreet> accepted)
        {
            if(Vector2.Distance(a,b)<12)return false;
            float margin=width*.5f+Mathf.Max(1.8f,walk+.45f);
            int steps=Mathf.CeilToInt(Vector2.Distance(a,b)/4);
            var prev=a;float last=natural(a);
            for(int i=0;i<=steps;i++){
                var p=Vector2.Lerp(a,b,(float)i/steps);
                if(!WorldBounds.Contains(p,margin+4)||Protected(p,margin,true))return false;
                float height=natural(p);if(height<SketchRegion.WaterLevel+.95f || (i>0&&Mathf.Abs(last-height)>Vector2.Distance(prev,p)*.40f))return false;
                // Don't cross an older branch except at a shared junction.
                if(i>0&&i<steps&&i*4>7)foreach(var old in accepted){
                    bool starts=Vector2.Distance(a,old.A)<.15f||Vector2.Distance(a,old.B)<.15f;
                    if(starts&&Vector2.Distance(p,a)<17)continue;
                    if(Distance(p,old.A,old.B,out _)<(width+old.Width)*.5f+2.6f)return false;
                }
                prev=p;last=height;
            }
            int before=Streets.Count;AddStreet(a,b,width,city,main,walk,width<6);
            if(Streets.Count==before)return false;
            for(int i=before;i<Streets.Count;i++)accepted.Add(Streets[i]);
            return true;
        }

        static int BranchFloors(UrbanBuildingKind kind,Rng r)
        {
            switch(kind){
                case UrbanBuildingKind.PanelTower:return r.Next(6,10);
                case UrbanBuildingKind.Apartment:return r.Next(3,6);
                case UrbanBuildingKind.Office:return r.Next(3,5);
                case UrbanBuildingKind.School:case UrbanBuildingKind.Clinic:return r.Next(2,4);
                case UrbanBuildingKind.RowHouse:case UrbanBuildingKind.Workshop:return r.Next(1,3);
                default:return 1;
            }
        }

        bool TryBranchLot(int city,Vector2 p,Vector2 size,Vector2 forward,UrbanBuildingKind kind,int floors,int style,bool crate)
        {
            var side=new Vector2(forward.y,-forward.x);
            if(!WorldBounds.Contains(p,size.magnitude*.5f+9)||Protected(p,Mathf.Max(size.x,size.y)*.28f,false)||Paved(p,1))return false;
            for(int i=1;i<=3;i++)if(Overlaps(p,side,forward,size,i))return false;
            float y=natural(p),lo=y,hi=y;
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
                var q=p+side*(x*size.x*.5f)+forward*(z*size.y*.5f);
                if(Protected(q,1.35f,false)||Paved(q,1.05f))return false;
                float at=natural(q);lo=Mathf.Min(lo,at);hi=Mathf.Max(hi,at);
            }
            if(hi-lo>3.9f||y<SketchRegion.WaterLevel+1.15f||region.Water(p-forward*(size.y*.5f+2.35f))>-4.7f)return false;
            // Each index is unique, deterministic and isolated from IDs of existing layouts.
            int id=600000+branchLotOrdinal++;
            Index(lots,p,p,size.magnitude*.5f+7,Buildings.Count);
            Buildings.Add(new UrbanLot{Id=id,City=city,Center=p,Size=size,Side=side,Forward=forward,
                Yaw=Mathf.Atan2(forward.x,forward.y)*Mathf.Rad2Deg,Base=y,Parcel=Cell(p),
                Kind=kind,Floors=floors,Style=style,Crate=crate});
            return true;
        }

        void BranchRoadsideLots()
        {
            var rng=new Rng(unchecked((int)WorldLayout.Hash(seed,0,0,80782)));
            // Rare standalone occupied plots. Choose points along the original roads;
            // never at a settlement, station, crossing, landmark or existing urban parcel.
            int cap=30,accepted=0;
            for(int n=0;n<360&&accepted<cap;n++){
                int roadIndex=rng.Next(region.Roads.Length);
                var road=region.Roads[roadIndex];if(road.Length<2)continue;
                int j=rng.Next(road.Length-1);var span=road[j+1]-road[j];if(span.sqrMagnitude<64)continue;
                var tangent=span.normalized;var away=new Vector2(tangent.y,-tangent.x)*(rng.Next(2)==0?1:-1);
                var at=Vector2.Lerp(road[j],road[j+1],.25f+(float)rng.NextDouble()*.50f);
                var pos=at+away*(region.RoadHalfWidth(roadIndex)+10.6f);
                bool clear=true;int closestCity=1;float min=float.PositiveInfinity;
                for(int i=0;i<sites.Points.Length;i++){
                    var parcel=sites.Points[i].Cell;var site=new Vector2((parcel.x+.5f)*Bin,(parcel.y+.5f)*Bin);
                    float d=(pos-site).sqrMagnitude;if(d<530*530){clear=false;break;}
                    if(i>=1&&i<=3&&d<min){min=d;closestCity=i;}
                }
                if(!clear||region.Rail(pos)>-32||region.Water(pos)>-25)continue;
                foreach(var b in Buildings)if((pos-b.Center).sqrMagnitude<95*95){clear=false;break;}
                if(!clear)continue;
                var kind=accepted%3==0?UrbanBuildingKind.Garage:accepted%3==1?UrbanBuildingKind.RowHouse:UrbanBuildingKind.Service;
                if(TryBranchLot(closestCity,pos,new Vector2(11.4f,11.1f),away,kind,1,rng.Next(),true))accepted++;
            }
        }
    }
}
