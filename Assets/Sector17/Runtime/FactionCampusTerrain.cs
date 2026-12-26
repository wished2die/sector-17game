using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Geometry is in metres, not scaled art. Old save IDs, the terminal, the gate and the
    // authoritative four HQ coordinates stay where they were. Sites are derived from that world.
    internal struct CampusPlot
    {
        internal Vector2 Center,Half,Entry,Street;
        internal float Floor,Yaw;
        internal int Kind;
        internal bool Large;
    }

    internal sealed partial class ZoneWorld
    {
        static readonly Vector2[] campusSockets={
            new Vector2(-40,0),new Vector2(40,0),new Vector2(0,43),new Vector2(0,-43),
            new Vector2(-40,40),new Vector2(40,40),new Vector2(-40,-40),new Vector2(40,-40),
            new Vector2(-73,35),new Vector2(73,-35),new Vector2(-33,-73),new Vector2(33,73)
        };
        static readonly float[] campusWidth={34,31,28,26,23,21},campusDepth={22,22,18,17,16,15};
        internal static float CampusWidth(int k)=>campusWidth[k];
        internal static float CampusDepth(int k)=>campusDepth[k];
        readonly List<CampusPlot>[] campus=new List<CampusPlot>[4];
        readonly Dictionary<Vector2Int,List<CampusPlot>> campusCells=new Dictionary<Vector2Int,List<CampusPlot>>();
        readonly Dictionary<Vector2Int,List<CampusLane>> campusRoads=new Dictionary<Vector2Int,List<CampusLane>>();
        internal struct CampusLane {internal Vector2 A,B;internal float Width;}
        readonly List<CampusLane>[] campLanes=new List<CampusLane>[4];
        internal IReadOnlyList<CampusPlot> CampusAt(int i)=>campus[i];
        internal IReadOnlyList<CampusLane> CampusLanesAt(int i)=>campLanes[i];
        internal int CampusIndex(Vector3 position){
            for(int i=0;i<4;i++)if((factionPads[i]-new Vector2(position.x,position.z)).sqrMagnitude<.1f)return i;
            return -1;
        }
        static float CampusRectDistance(Vector2 a,Vector2 h,Vector2 b){
            return Mathf.Max(Mathf.Abs(a.x-b.x)-h.x,Mathf.Abs(a.y-b.y)-h.y);
        }
        static float LaneDistance(Vector2 p,Vector2 a,Vector2 b){
            var v=b-a;float n=v.sqrMagnitude;
            return (p-a-v*(n<.01f?0:Mathf.Clamp01(Vector2.Dot(p-a,v)/n))).sqrMagnitude;
        }

        bool CampusPointClear(Vector2 p,float margin,float railMargin=-1f){
            if(WorldBounds.Enabled(WorldLayoutVersion)&&!WorldBounds.Contains(p,margin))return false;
            if((p-new Vector2(Base.x,Base.z)).sqrMagnitude<40*40)return false;
            var cell=Coordinate(new Vector3(p.x,0,p.y));
            if(cell==Vector2Int.zero)return false;
            if(IsSketch){
                Sketch.Sample(p,out float water,out float road,out float rail);
                if(water> -margin||road> -margin||rail> -margin||Sites.Parcel(cell)>=0||ResearchParcel(cell)||
                    SketchOccupied(p)||SketchUrbanObstacle(p,margin)||RoadWreckReserved(p,margin)||
                    RailRoadsideReserved(p,railMargin<0?margin:railMargin)||
                    (MetroAvailable&&MetroEntranceReserved(p,margin)))return false;
            }else if(WorldLayout.Site(seed,cell.x,cell.y)!=SiteKind.None)return false;
            return true;
        }

        bool CampusPlotClear(Vector2 center,Vector2 half,Vector2 entry,Vector2 street,Vector2 hq){
            var ext=half+Vector2.one*2;
            var lo=Coordinate(new Vector3(center.x-ext.x-11,0,center.y-ext.y-11));
            var hi=Coordinate(new Vector3(center.x+ext.x+11,0,center.y+ext.y+11));
            for(int z=lo.y;z<=hi.y;z++)for(int x=lo.x;x<=hi.x;x++){
                var cell=new Vector2Int(x,z);
                if(TerrainVersion>=4&&TryWildernessRuin(cell,out var ruin)&&CampusRectDistance(center,ext,ruin.Center)<ruin.Radius+1)return false;
            }
            float low=float.MaxValue,high=float.MinValue;
            for(int z=0;z<=4;z++)for(int x=0;x<=4;x++){
                var q=center+new Vector2((x*.5f-1)*ext.x,(z*.5f-1)*ext.y);
                // Include grade fringe at the plot corners beyond the 5x5 probe grid.
                if(!CampusPointClear(q,4.5f,8.25f))return false;
                float y=UnshapedFactionHeight(q.x,q.y);low=Mathf.Min(low,y);high=Mathf.Max(high,y);
                if(high-low>6.5f)return false;
            }
            // Also check the connecting street, rather than spanning a pond or another district.
            var start=hq+new Vector2(Mathf.Clamp(street.x-hq.x,-13,13),Mathf.Clamp(street.y-hq.y,-13,13));
            return CampusStreetClear(start,street)&&CampusStreetClear(street,entry);
        }
        bool CampusStreetClear(Vector2 a,Vector2 b){
            int n=Mathf.Max(1,Mathf.CeilToInt((b-a).magnitude/7));
            float prev=UnshapedFactionHeight(a.x,a.y);
            for(int j=0;j<=n;j++){
                var q=Vector2.Lerp(a,b,j/(float)n);
                if(!CampusPointClear(q,5f))return false;
                var cell=Coordinate(new Vector3(q.x,0,q.y));
                if(TerrainVersion>=4&&TryWildernessRuin(cell,out var r)&&(q-r.Center).sqrMagnitude<(r.Radius+4)*(r.Radius+4))return false;
                float y=UnshapedFactionHeight(q.x,q.y);
                if(Mathf.Abs(y-prev)>3)return false;prev=y;
            }
            return true;
        }
        List<CampusPlot> PlanCampus(Vector2 hq,int owner,int limit){
            var result=new List<CampusPlot>(6);
            for(int j=0;j<campusSockets.Length && result.Count<limit;j++){
                var off=campusSockets[j];var at=hq+off;int k=result.Count;
                bool side=Mathf.Abs(off.x)>=Mathf.Abs(off.y)||j>=4&&j<=7;
                float yaw=side?(off.x<0?90:-90):(off.y<0?0:180);
                var dir=side?new Vector2(-Mathf.Sign(off.x),0):new Vector2(0,-Mathf.Sign(off.y));
                var half=(side?new Vector2(campusDepth[k],campusWidth[k]):new Vector2(campusWidth[k],campusDepth[k]))*.5f;
                var entry=at+dir*(campusDepth[k]*.5f+2.25f);
                var street=side?new Vector2(hq.x+Mathf.Sign(off.x)*14,at.y):new Vector2(at.x,hq.y+Mathf.Sign(off.y)*14);
                bool hit=false;
                foreach(var old in result)if(CampusRectDistance(at,half+old.Half,old.Center)<5){hit=true;break;}
                if(owner>=0)for(int i=0;i<4&&!hit;i++)if(i!=owner){
                    if(CampusRectDistance(at,half,factionPads[i])<24){hit=true;break;}
                    if(campus[i]!=null)foreach(var old in campus[i])
                        if(CampusRectDistance(at,half+old.Half,old.Center)<6){hit=true;break;}
                }
                if(hit||!CampusPlotClear(at,half,entry,street,hq))continue;
                result.Add(new CampusPlot{Center=at,Half=half,Entry=entry,Street=street,Floor=UnshapedFactionHeight(at.x,at.y),Yaw=yaw,Kind=k});
            }
            return result;
        }
        static void CampusStore<T>(Dictionary<Vector2Int,List<T>> index,Vector2 min,Vector2 max,T value){
            int x0=Mathf.FloorToInt(min.x/Size),x1=Mathf.FloorToInt(max.x/Size);
            int z0=Mathf.FloorToInt(min.y/Size),z1=Mathf.FloorToInt(max.y/Size);
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                var key=new Vector2Int(x,z);
                if(!index.TryGetValue(key,out var list))index[key]=list=new List<T>();
                list.Add(value);
            }
        }
        void BindCampus(){
            for(int i=0;i<4;i++){
                var center=factionPads[i];bool open=TryBindOutpost(center,i);
                var wings=campus[i]=open?OutpostPlots(center,i):PlanCampus(center,i,6);
                var lanes=campLanes[i]=new List<CampusLane>();
                void Lane(Vector2 a,Vector2 b,float width){
                    if((a-b).sqrMagnitude<.1f)return;
                    foreach(var l in lanes)if((l.A==a&&l.B==b)||(l.A==b&&l.B==a))return;
                    var piece=new CampusLane{A=a,B=b,Width=width};lanes.Add(piece);
                    var rim=Vector2.one*(width*.5f+8);
                    CampusStore(campusRoads,Vector2.Min(a,b)-rim,Vector2.Max(a,b)+rim,piece);
                }
                var bl=center+new Vector2(-13,-13);var br=center+new Vector2(13,-13);
                var fl=center+new Vector2(-13,13);var fr=center+new Vector2(13,13);
                Lane(bl,br,5.6f);Lane(br,fr,5.6f);Lane(fr,fl,5.6f);Lane(fl,bl,5.6f);
                if(open)IndexOutpostStreets(center,Lane);
                foreach(var w in wings){
                    var rim=w.Half+Vector2.one*9;
                    CampusStore(campusCells,w.Center-rim,w.Center+rim,w);
                    var delta=w.Street-center;
                    var begin=center+new Vector2(Mathf.Clamp(delta.x,-13,13),Mathf.Clamp(delta.y,-13,13));
                    Lane(begin,w.Street,5.6f);Lane(w.Street,w.Entry,4.85f);
                }
            }
        }
        bool CampusReserved(float x,float z,float m){
            var cell=new Vector2Int(Mathf.FloorToInt(x/Size),Mathf.FloorToInt(z/Size));
            var v=new Vector2(x,z);
            if(outpostTiles.TryGetValue(cell,out var estates))foreach(int i in estates)
                if(CampusRectDistance(factionPads[i],OutpostHalf,v)<m+1f)return true;
            if(campusCells.TryGetValue(cell,out var cc))foreach(var w in cc)
                if(CampusRectDistance(w.Center,w.Half,v)<2.7f+m)return true;
            if(campusRoads.TryGetValue(cell,out var road))foreach(var ln in road){
                float r=ln.Width*.5f+m+.5f;if(LaneDistance(v,ln.A,ln.B)<r*r)return true;
            }
            return false;
        }
        bool CampusGround(float x,float z,out float y){
            y=0;var cell=new Vector2Int(Mathf.FloorToInt(x/Size),Mathf.FloorToInt(z/Size));
            if(!campusCells.TryGetValue(cell,out var list))return false;
            foreach(var p in list){
                float d=CampusRectDistance(p.Center,p.Half,new Vector2(x,z))-2.75f;
                if(d>=5)continue;y=d<=0?p.Floor:Mathf.Lerp(p.Floor,UnshapedFactionHeight(x,z),Mathf.SmoothStep(0,1,d/5));return true;
            }
            return false;
        }
    }
}
