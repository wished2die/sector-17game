using UnityEngine;
using Rng = System.Random;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // Legacy houses share their placement RNG with their renderer. Only a built lot
        // consumes the yaw and art draws. Keep this replay aligned with Cottage/Ruin.
        static void AdvanceLegacyRtArt(Rng r, SketchPlace type)
        {
            r.NextDouble(); r.NextDouble(); // width, depth
            if (!SketchSites.IsCity(type)) {
                if (type != SketchPlace.Relay) r.Next(2); // siding
                return;
            }
            r.Next(1, (type == SketchPlace.City1 ? 3 : 2) + 1); r.Next(3); // floors, material
            for (int j = 0; j < 3; j++) { r.NextDouble(); r.NextDouble(); r.Next(180); } // rubble
        }

        internal void AddAdditionalRt(RtCatalog c)
        {
            // Research blocks replace the entire stock site shell, so only the home
            // shell actually reaches the radio mast branch in SiteEquipment.
            var home = SiteCenter(0,0);
            c.Add("rt_radio_0_0", "Радиомачта · Стартовый пост",
                home + new Vector3(6.5f-1.68f,3.9f,1.4f), Base, "Радиомачта");
            if (!IsSketch) return;

            foreach (var kv in Sites.RtParcels) {
                var cell = kv.Key; var p = Sites.Points[kv.Value]; var type = p.Place;
                bool city = SketchSites.IsCity(type);
                bool house = city || type == SketchPlace.Village || type == SketchPlace.Refuge ||
                    type == SketchPlace.Hamlet || type == SketchPlace.Relay;
                if (TerrainVersion >= 3 && city) continue; // V3 houses have their own planner.
                bool mast = type == SketchPlace.Lab && cell != p.Cell;
                bool power = type == SketchPlace.Power;
                if (!house && !mast && !power) continue;

                var r = new Rng(unchecked((int)WorldLayout.Hash(seed,cell.x,cell.y,9231)));
                int count = !house ? 2 : type == SketchPlace.Relay ? 1 : type == SketchPlace.Hamlet ? 2 : 4;
                for (int n=0; n<count; n++) {
                    int x,z;
                    if (house) {
                        x = (n==0 ? 9 : n==1 ? 36 : n==2 ? 10 : 37) + r.Next(-1,2);
                        z = (n<2 ? 11 : 36) + r.Next(-1,2);
                    } else { x = 8+32*n; z = mast ? 33 : 34; }
                    float wx = cell.x*Size+x, wz = cell.y*Size+z;
                    Sketch.Sample(new Vector2(wx,wz),out float water,out float road,out float rail);
                    float radius = house ? 4.9f : mast ? 1.8f : 4f;
                    if (water > -radius || road > -radius || rail > -radius) continue;

                    int yaw = 0;
                    if (house) { yaw = (n%2)*180+r.Next(-8,9); AdvanceLegacyRtArt(r,type); }
                    var at = new Vector3(wx,Height(wx,wz),wz);
                    var entry = at+Quaternion.Euler(0,yaw,0)*Vector3.back*(house ? 5.2f : mast ? 3.2f : 5f);
                    entry.y = Height(entry.x,entry.z);
                    string raw = house ? "Застройка "+(n+1) : mast ? "Мачта связи" : "Силовой узел";
                    string stem = house ? "rt_house_" : mast ? "rt_mast_" : "rt_power_";
                    c.Add(stem+cell.x+"_"+cell.y+"_"+(n+1),raw+" · "+p.Name+" ["+cell.x+", "+cell.y+"]",at,entry,raw);
                }
            }
        }
    }
}
