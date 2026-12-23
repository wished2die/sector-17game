using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal static readonly Vector2 OutpostHalf=new Vector2(112,88);
        internal const float OutpostGate=14f;
        readonly bool[] largeEstate=new bool[4];
        readonly HashSet<Vector2> surveyedEstates=new HashSet<Vector2>();
        readonly Dictionary<Vector2Int,List<int>> outpostTiles=new Dictionary<Vector2Int,List<int>>();
        internal bool HasOutpost(int i)=>i>=0&&i<4&&largeEstate[i];
        // Six actual shells: two blocks of three, with a continuous east/west concourse.
        static readonly float[] outpostWidths={62,60,54,49,47,45};
        static readonly float[] outpostDepths={34,32,31,29,28,26};
        static readonly int[] estateColumn={-1,1,0,1,-1,0};
        static readonly int[] estateRow={1,-1,-1,1,-1,1};
        // Cache only during the one-time world survey. All results correspond to the same
        // ungraded island; neither rendering distance nor HQ ownership may affect them.
        readonly Dictionary<Vector2Int,WildernessSite?> originalRural=new Dictionary<Vector2Int,WildernessSite?>();
        readonly HashSet<Vector2> rejectedEstates=new HashSet<Vector2>();
        bool SurveyOutpost(Vector2 p){
            if(WorldBounds.Enabled(WorldLayoutVersion)){
                // Include building verges and both ends of the approach roads.
                var ext=OutpostHalf+Vector2.one*16f;
                if(!WorldBounds.Contains(p-ext)||!WorldBounds.Contains(p+ext))return false;
            }
            if(rejectedEstates.Contains(p))return false;
            if(TestOutpostParcel(p))return true;
            rejectedEstates.Add(p);return false;
        }
        readonly int[] estateReject=new int[5];
        bool RejectEstate(int reason){estateReject[reason]++;return false;}
        void LogEstateSurvey(int version){
            Debug.Log("Outpost land survey v"+version+": accepted="+surveyedEstates.Count+", rejected="+rejectedEstates.Count+", at HQ/parcel/ruin/property/relief="+string.Join(",",estateReject));
        }
        bool TestOutpostParcel(Vector2 p){
            if(surveyedEstates.Contains(p))return true;
            var ext=OutpostHalf+Vector2.one*12;
            if(CampusRectDistance(p,ext,new Vector2(Base.x,Base.z))<40)return RejectEstate(0);
            var lo=Coordinate(new Vector3(p.x-ext.x-12,0,p.y-ext.y-12));
            var hi=Coordinate(new Vector3(p.x+ext.x+12,0,p.y+ext.y+12));
            for(int z=lo.y;z<=hi.y;z++)for(int x=lo.x;x<=hi.x;x++){
                var cell=new Vector2Int(x,z);var middle=new Vector2((x+.5f)*Size,(z+.5f)*Size);
                if(CampusRectDistance(p,ext,middle)<Size*.5f&&(cell==Vector2Int.zero||Sites.Parcel(cell)>=0||ResearchParcel(cell)))return RejectEstate(1);
                if(TerrainVersion>=4){
                    if(!originalRural.TryGetValue(cell,out var existing)){
                        existing=TryWildernessRuin(cell,out var candidate)?candidate:(WildernessSite?)null;
                        originalRural.Add(cell,existing);
                    }
                    if(existing.HasValue){var r=existing.Value;if(CampusRectDistance(p,ext,r.Center)<r.Radius+1)return RejectEstate(2);}
                }
            }
            float deck=UnshapedFactionHeight(p.x,p.y);
            // 16 m sampling; clearance exceeds the furthest point between probes. Includes the verge.
            for(int z=0;z<=13;z++)for(int x=0;x<=16;x++){
                var v=p+new Vector2((x/8f-1)*ext.x,(z/6.5f-1)*ext.y);
                if(!CampusPointClear(v,12f))return RejectEstate(3);
                if(((x+z)&1)==0&&Mathf.Abs(UnshapedFactionHeight(v.x,v.y)-deck)>11f)return RejectEstate(4);
            }
            surveyedEstates.Add(p);return true;
        }
        bool TryBindOutpost(Vector2 p,int i){
            if(!useEstates||!SurveyOutpost(p))return false;
            for(int j=0;j<4;j++)if(j!=i&&CampusRectDistance(p,OutpostHalf*2,factionPads[j])<14)return false;
            largeEstate[i]=true;var h=OutpostHalf+Vector2.one*16;
            CampusStore(outpostTiles,p-h,p+h,i);return true;
        }
        List<CampusPlot> OutpostPlots(Vector2 hq,int owner){
            var list=new List<CampusPlot>(6);
            for(int k=0;k<6;k++){
                float sign=estateRow[k];var q=hq+new Vector2(estateColumn[k]*70,sign*47);
                var half=new Vector2(outpostWidths[k],outpostDepths[k])*.5f;
                list.Add(new CampusPlot{Center=q,Half=half,Entry=q-new Vector2(0,sign*(half.y+2.25f)),
                    Street=new Vector2(q.x,hq.y+sign*16),Floor=factionDecks[owner],Yaw=sign>0?180:0,Kind=k,Large=true});
            }
            return list;
        }
        static void IndexOutpostStreets(Vector2 hq,System.Action<Vector2,Vector2,float> lane){
            void L(float x,float z,float xx,float zz,float w)=>lane(hq+new Vector2(x,z),hq+new Vector2(xx,zz),w);
            foreach(int s in new[]{-1,1}){
                L(-104,s*76,104,s*76,8);L(s*104,-76,s*104,76,8);
                L(-104,s*16,104,s*16,8);L(s*35,-76,s*35,76,7);
                L(s*104,0,s*112,0,10);L(s*104,-16,s*104,16,8);
                L(35,s*76,35,s*88,9);
            }
        }
        bool OutpostGrade(float x,float z,out float y){
            y=0;var key=new Vector2Int(Mathf.FloorToInt(x/Size),Mathf.FloorToInt(z/Size));
            if(!outpostTiles.TryGetValue(key,out var ids))return false;
            foreach(int i in ids){
                float d=CampusRectDistance(factionPads[i],OutpostHalf,new Vector2(x,z));
                if(d>=14)continue;y=factionDecks[i];
                if(d>0)y=Mathf.Lerp(y,UnshapedFactionHeight(x,z),Mathf.SmoothStep(0,1,d/14));
                return true;
            }
            return false;
        }
        bool ReservedByLargeOutpost(Vector2 p,float margin){
            if(!factionPadsSet||!useEstates)return false;
            for(int i=0;i<4;i++)if(largeEstate[i]&&CampusRectDistance(factionPads[i],OutpostHalf,p)<margin)return true;
            return false;
        }
        bool OutpostWallBlocks(Vector2 p){
            if(!factionPadsSet)return false;
            for(int i=0;i<4;i++)if(largeEstate[i]){
                var q=p-factionPads[i];var h=OutpostHalf;
                if(Mathf.Abs(Mathf.Abs(q.x)-h.x)<1.55f&&Mathf.Abs(q.y)<h.y+1&&Mathf.Abs(q.y)>OutpostGate*.5f-1)return true;
                if(Mathf.Abs(Mathf.Abs(q.y)-h.y)<1.55f&&Mathf.Abs(q.x)<h.x+1&&Mathf.Abs(q.x-35)>OutpostGate*.5f-1)return true;
            }
            return false;
        }
        internal bool TryFactionGateOrCrossing(Vector2 from,Vector2 to,out Vector2 near,out Vector2 far){
            for(int i=0;i<4;i++)if(largeEstate[i]){
                var h=OutpostHalf;var q=from-factionPads[i];var target=to-factionPads[i];
                bool end=Mathf.Abs(Mathf.Abs(q.x)-h.x)<5&&Mathf.Abs(q.y)<h.y+4;
                bool side=Mathf.Abs(Mathf.Abs(q.y)-h.y)<5&&Mathf.Abs(q.x)<h.x+4;
                if(!end&&!side)continue;
                bool xWall=end&&(!side||Mathf.Abs(Mathf.Abs(q.x)-h.x)<Mathf.Abs(Mathf.Abs(q.y)-h.y));
                float line=xWall?Mathf.Sign(q.x)*h.x:Mathf.Sign(q.y)*h.y;
                float a=(xWall?q.x:q.y)-line,b=(xWall?target.x:target.y)-line;
                if(a*b>0)continue;
                Vector2 gate=factionPads[i]+(xWall?new Vector2(line,0):new Vector2(35,line));
                var outward=(xWall?Vector2.right:Vector2.up)*(a>=0?4f:-4f);
                near=gate+outward;far=gate-outward;return true;
            }
            return TryFactionCrossing(from,to,out near,out far);
        }
    }
}
