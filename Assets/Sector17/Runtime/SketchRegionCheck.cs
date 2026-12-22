using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // A pure regional audit in the Windows player on the same Mathf implementation as the world.
        void CheckRegionalSeeds()
        {
            foreach(int s in new[]{-30521,472184,803811,917331})
            {
                var layout=new SketchRegion(s); bool flow=true,safe=true,closed=true; int wetRoad=0,wetRail=0;
                foreach(var line in layout.Rivers)for(int j=0;j<line.Length-1;j+=7)
                    if(layout.Water((line[j]+line[j+1])*.5f)<.1f)flow=false;
                bool Meets(Vector2 p,Vector2[] path){foreach(var q in path)if((p-q).sqrMagnitude<.1f)return true;return false;}
                flow &= Meets(layout.Rivers[1][0],layout.Rivers[0])
                  && Meets(layout.Rivers[2][layout.Rivers[2].Length-1],layout.Rivers[0])
                  && Meets(layout.Rivers[3][0],layout.Rivers[0])
                  && Meets(layout.Rivers[4][layout.Rivers[4].Length-1],layout.Rivers[1]);
                foreach(var c in layout.Crossings){
                    if(layout.Water(c.p)<0)flow=false;
                    if(c.broken)continue; if(c.rail)wetRail++;else wetRoad++;
                }
                var track=layout.Boundary[0];
                closed &= Vector2.Distance(track[0],track[track.Length-1])<.001f;
                foreach(var a in SketchSites.Points){
                    if(a.Kind==SiteKind.None && a.Place!=SketchPlace.Base)continue;
                    var center=new Vector2(a.Cell.x*48+24,a.Cell.y*48+24);
                    if(layout.Water(center)>-5 || layout.Water(center-new Vector2(0,6))>-4)safe=false;
                }
                Check(flow && wetRoad>0 && wetRail>0 && closed,"regional topology, continuous confluences, closed rails and wet crossings on seed "+s);
                Check(safe,"seeded water leaves story doors and southern spawn dry: "+s);
            }
        }
    }
}