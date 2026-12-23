using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // Cache the plot query, not a loaded ruin GameObject: each species can be located
        // on the map before visiting and reappears around the same settlement after loading.
        readonly Dictionary<Vector2Int,WildernessSite?> livestockPlots=new Dictionary<Vector2Int,WildernessSite?>(96);
        readonly Dictionary<Vector2Int,WildlifeHome> livestockPlans=new Dictionary<Vector2Int,WildlifeHome>(96);
        static bool Livestock(WildlifeSpecies s)=>s>=WildlifeSpecies.Sheep;
        static readonly string[] RuralPlaceNames={"Village","Hamlet","Refuge"};

        bool TryLivestockPlot(Vector2Int district,out WildernessSite site)
        {
            site=default;
            if(TerrainVersion<4)return false;
            if(!livestockPlots.TryGetValue(district,out var cached)){
                // Same district anchor as wilderness generation; only accept the agreed result of
                // TryWildernessRuin, never an approximate/fictional farmhouse on blocked ground.
                uint a=WorldLayout.Hash(seed,district.x,district.y,43071);
                var cell=new Vector2Int(3*district.x+(int)(a%3),3*district.y+(int)((a>>12)%3));
                int k=(int)(WorldLayout.Hash(seed,cell.x,cell.y,43072)%100);
                if(k>=29&&k<73&&TryWildernessRuin(cell,out var actual)&&
                    (actual.Kind==WildernessKind.Farmstead||actual.Kind==WildernessKind.Cottage)) cached=actual;
                else cached=null;
                if(livestockPlots.Count>272)livestockPlots.Clear();
                livestockPlots[district]=cached;
            }
            if(!cached.HasValue)return false;site=cached.Value;return true;
        }

        internal bool IsFarmHabitat(Vector2 p)=>TryFarmAnchor(p,out _,out _);
        internal bool TryFarmAnchor(Vector2 p,out Vector2 anchor,out string kind)
        {
            anchor=default;kind=null;
            if(WorldBounds.Enabled(WorldLayoutVersion)&&!WorldBounds.Contains(p,2f))return false;
            float best=88*88;
            int cx=Mathf.FloorToInt(p.x/Size),cz=Mathf.FloorToInt(p.y/Size);
            // Use the nearest real rural parcel, not just the notional center of a large village.
            for(int z=-2;z<=2;z++)for(int x=-2;x<=2;x++){
                var cell=new Vector2Int(cx+x,cz+z);
                Vector2 c=new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
                float d=(c-p).sqrMagnitude;if(d>best||d<14*14)continue;
                string place;
                if(IsSketch){
                    int parcel=Sites.Parcel(cell);if(parcel<0)continue;
                    var t=Sites.Points[parcel].Place;
                    if(t!=SketchPlace.Village&&t!=SketchPlace.Hamlet&&t!=SketchPlace.Refuge)continue;
                    place=RuralPlaceNames[t==SketchPlace.Village?0:t==SketchPlace.Hamlet?1:2];
                }else{if(WorldLayout.Site(seed,cell.x,cell.y)!=SiteKind.Outpost)continue;place="Outpost";}
                best=d;anchor=c;kind=place;
            }
            if(TerrainVersion>=4){
                var rural=new Vector2Int(RuralDistrict(cx),RuralDistrict(cz));
                for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++){
                    var k=rural+new Vector2Int(x,z);
                    // Cheap AABB rejection before calculating the actual ruin.
                    var lo=(Vector2)k*(Size*3);var hi=lo+Vector2.one*(Size*3);
                    var close=new Vector2(Mathf.Clamp(p.x,lo.x,hi.x),Mathf.Clamp(p.y,lo.y,hi.y));
                    if((p-close).sqrMagnitude>best||!TryLivestockPlot(k,out var site))continue;
                    float d=(p-site.Center).sqrMagnitude;
                    // Inside a ruin (even if another nearby cottage would be a valid anchor) is not a pasture.
                    if(d<(site.Radius+4.5f)*(site.Radius+4.5f))return false;
                    if(d>best)continue;best=d;anchor=site.Center;kind=site.Kind==WildernessKind.Farmstead?"Farmstead":"Cottage";
                }
            }
            return kind!=null;
        }
        internal bool TryFarmFaunaHome(Vector2Int district,out WildlifeHome home)
        {
            if(livestockPlans.TryGetValue(district,out home))return home.Count>0;
            int x=district.x,z=district.y;home=default;
            if(FaunaRoll(x,z,73200)<.79f){
                for(int i=0;i<5;i++){
                    var p=new Vector2((x+.10f+.8f*FaunaRoll(x,z,73202+i*2))*FaunaDistrictSize,
                                      (z+.10f+.8f*FaunaRoll(x,z,73203+i*2))*FaunaDistrictSize);
                    if(!TryFarmAnchor(p,out var anchor,out var kind)||!FaunaGround(p,out _)||
                        (p-new Vector2(24,12)).sqrMagnitude<29*29)continue;
                    float dist=(anchor-p).magnitude,wood=IsSketch?Sketch.Forest(p):0;
                    // Chickens and pigs frequent the yard; cattle and sheep prefer open meadow.
                    // Goats browse brushy margins, with all five plausible on a mixed farm.
                    float close=1-Mathf.InverseLerp(15,86,dist);
                    float sheep=.24f+.1f*(1-close),pig=.14f+.2f*close,cow=.16f+.15f*(1-close)*(1-wood),goat=.15f+.17f*wood,chicken=.16f+.31f*close;
                    float r=FaunaRoll(x,z,73218)*(sheep+pig+cow+goat+chicken);
                    WildlifeSpecies species=r<sheep?WildlifeSpecies.Sheep:(r-=sheep)<pig?WildlifeSpecies.Pig:
                        (r-=pig)<cow?WildlifeSpecies.Cow:(r-=cow)<goat?WildlifeSpecies.Goat:WildlifeSpecies.Chicken;
                    int extra=(int)(3*FaunaRoll(x,z,73219));
                    int count=species==WildlifeSpecies.Chicken?3+extra:species==WildlifeSpecies.Sheep?3+extra:
                        species==WildlifeSpecies.Cow?2+extra%2:2+extra;
                    home=new WildlifeHome{Center=p,Count=count,Species=species,Domestic=true,FarmAnchor=anchor,FarmKind=kind,Key=WorldLayout.Hash(seed,x,z,73214)};
                    break;
                }
            }
            if(livestockPlans.Count>256)livestockPlans.Clear();
            livestockPlans[district]=home;return home.Count>0;
        }
        static float DomesticAlarm(WildlifeSpecies s)=>s==WildlifeSpecies.Chicken?5.4f:s==WildlifeSpecies.Pig?4.7f:s==WildlifeSpecies.Cow?4.6f:s==WildlifeSpecies.Goat?6.0f:7.8f;
        static float DomesticSprint(WildlifeSpecies s)=>s==WildlifeSpecies.Chicken?3.2f:s==WildlifeSpecies.Pig?3.8f:s==WildlifeSpecies.Cow?4.1f:s==WildlifeSpecies.Goat?5.3f:4.7f;
        static float DomesticWalk(WildlifeSpecies s)=>s==WildlifeSpecies.Chicken?.76f:s==WildlifeSpecies.Pig?.71f:s==WildlifeSpecies.Cow?.82f:s==WildlifeSpecies.Goat?1.18f:.97f;
        static float DomesticSize(WildlifeSpecies s)=>s==WildlifeSpecies.Chicken?.13f:s==WildlifeSpecies.Cow?.48f:s==WildlifeSpecies.Pig?.32f:s==WildlifeSpecies.Goat?.27f:.32f;
    }
}
