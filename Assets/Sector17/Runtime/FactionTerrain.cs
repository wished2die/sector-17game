using UnityEngine;
namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        readonly Vector2[] factionPads=new Vector2[4];
        readonly float[] factionDecks=new float[4];
        bool factionPadsSet,useEstates;
        internal Transform FactionRoot=>root;

        // Only the four immutable camp sites shape the ground. Ownership, proximity and streaming never do.
        internal bool CanPlaceFactionObject(Vector2 p)
        {
            if(WorldBounds.Enabled(WorldLayoutVersion) && !WorldBounds.Contains(p,16f))return false;
            if((p-new Vector2(Base.x,Base.z)).sqrMagnitude<72*72)return false;
            if(ReclamationReserved(p,150f)||ReclamationAvoidAnnex(p,150f)||FreightReserved(p,150f)||StorageDepotReserved(p,150f))return false;
            if(IsSketch){
                Sketch.Sample(p,out float water,out float road,out float rail);
                if(water> -15||road> -16||rail> -16||SketchUrbanObstacle(p,14)||RoadWreckReserved(p,13)||
                   (MetroAvailable&&MetroEntranceReserved(p,14)))return false;
            }
            float min=99999,max=-99999;
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++){
                var v=p+new Vector2(x*12,z*11);
                // The 3x3 samples cover the camp core and its outer circulation lane.
                if(RailRoadsideReserved(v,8.5f))return false;
                var cell=Coordinate(new Vector3(v.x,0,v.y));
                if(cell==Vector2Int.zero|| (IsSketch?(SketchOccupied(v)||Sites.Parcel(cell)>=0||ResearchParcel(cell)):
                    WorldLayout.Site(seed,cell.x,cell.y)!=SiteKind.None))return false;
                if(TerrainVersion>=4&&TryWildernessRuin(cell,out var camp)&&(camp.Center-p).sqrMagnitude<(camp.Radius+16)*(camp.Radius+16))return false;
                float y=UnshapedFactionHeight(v.x,v.y); min=Mathf.Min(y,min);max=Mathf.Max(y,max);
                if(max-min>3.1f)return false;
            }
            // Shared safe-ground test for both legacy sites and free roaming objects.
            return true;
        }

        internal bool CanPlaceFactionBase(Vector2 p)=>TerrainVersion>=3?SurveyOutpost(p)&&CanPlaceFactionObject(p):CanPlaceLegacyCamp(p);
        internal bool CanPlaceLegacyCamp(Vector2 p)=>(!WorldBounds.Enabled(WorldLayoutVersion)||WorldBounds.Contains(p,82f))&&CanPlaceFactionObject(p)&&PlanCampus(p,-1,4).Count>=4;

        internal bool FactionStepAllowed(Vector2 p)
        {
            if(WorldBounds.Enabled(WorldLayoutVersion) && !WorldBounds.Contains(p,3f))return false;
            if(OutpostWallBlocks(p)||ReclamationReserved(p,2f)||FreightReserved(p,2f)||StorageDepotReserved(p,2f))return false;
            if(!IsSketch)return true;
            if(UrbanPlan!=null&&UrbanPlan.Footprint(p,.4f))return false;
            if(Sketch.Water(p)<=-.35f)return true;
            foreach(var c in Sketch.Crossings){
                if(c.broken)continue;
                var d=p-c.p;
                if(Mathf.Abs(Vector2.Dot(d,c.dir))<=c.length*.51f&&Mathf.Abs(d.x*c.dir.y-d.y*c.dir.x)<=c.width*.46f)return true;
            }
            return false;
        }

        internal float FactionSurface(Vector2 p)
        {
            float y=Height(p.x,p.y);if(!IsSketch)return y;
            foreach(var c in Sketch.Crossings){
                if(c.broken)continue;
                if(c.span!=null){if(c.span.Locate(p,out float t))return Mathf.Max(y,WideDeckHeight(c.span,t,p));}
                else{var d=p-c.p;if(Mathf.Abs(Vector2.Dot(d,c.dir))<=c.length*.51f&&Mathf.Abs(d.x*c.dir.y-d.y*c.dir.x)<=c.width*.46f)return Mathf.Max(y,SketchRegion.WaterLevel+1.55f);}
            }
            return y;
        }

        internal void BindFactionPads(FactionWarSave war)
        {
            if(war?.bases==null||war.bases.Length!=4||factionPadsSet)return;
            for(int i=0;i<4;i++){var p=factionPads[i]=war.bases[i].position;factionDecks[i]=UnshapedFactionHeight(p.x,p.y);}
            useEstates=war.version>=2;BindCampus();LogEstateSurvey(war.version);originalRural.Clear();rejectedEstates.Clear();surveyedEstates.Clear();
            factionPadsSet=true;
            // Guests join the map before the authoritative snapshot. Only rebuild a prior loaded tile
            // intersecting a camp; no regeneration of unrelated player structures or the entire map.
            for(int i=0;i<4;i++){
                var p=factionPads[i];var lo=Coordinate(new Vector3(p.x-20,0,p.y-20));var hi=Coordinate(new Vector3(p.x+20,0,p.y+20));
                for(int z=lo.y;z<=hi.y;z++)for(int x=lo.x;x<=hi.x;x++){
                    var c=new Vector2Int(x,z);InvalidateCampCell(c);
                }
            }
            var extra=new System.Collections.Generic.HashSet<Vector2Int>(campusCells.Keys);
            extra.UnionWith(campusRoads.Keys);extra.UnionWith(outpostTiles.Keys);foreach(var c in extra)InvalidateCampCell(c);
        }
        void InvalidateCampCell(Vector2Int c)
        {
            canopyPlans.Remove(c);
            if(distantCanopy.ContainsKey(c))RemoveDistantCanopy(c);
            streamBounds.Remove(c);
            RetireStreamCell(c);
        }

        bool FactionGroundReserved(float x,float z,float m)
        {
            if(!factionPadsSet)return false;
            for(int i=0;i<4;i++){var a=factionPads[i];if(Mathf.Abs(x-a.x)<10.3f+m&&Mathf.Abs(z-a.y)<9.7f+m)return true;}
            return CampusReserved(x,z,m);
        }

        internal float Height(float x,float z)
        {
            if(factionPadsSet&&OutpostGrade(x,z,out var apron))return apron;
            if(factionPadsSet)for(int i=0;i<4;i++){
                var a=factionPads[i];float d=Mathf.Max(Mathf.Abs(x-a.x)-10.4f,Mathf.Abs(z-a.y)-10.2f);
                if(d<=0)return factionDecks[i];
                if(d<5)return Mathf.Lerp(factionDecks[i],UnshapedFactionHeight(x,z),Mathf.SmoothStep(0,1,d/5f));
            }
            if(factionPadsSet&&CampusGround(x,z,out var campusY))return campusY;
            float natural=RailGradeTerrain(x,z,UnshapedFactionHeight(x,z));
            if(WorldLayoutVersion>=12&&fieldPlots.Count!=0){
                var cell=new Vector2Int(Mathf.FloorToInt(x/Size),Mathf.FloorToInt(z/Size));
                if(fieldPlots.TryGetValue(cell,out var site))return site.Grade(new Vector2(x,z),natural);
            }
            return natural;
        }
    }
}
