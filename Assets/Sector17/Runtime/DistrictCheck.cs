using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyDistrict()
        {
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
            const int key=781433;
            Begin(key,AntiMemory,newWorld:true,respawn:true);
            var oldLots=world.UrbanPlan.Buildings.ToArray();
            bool saved=SaveDisk.Write(state);
            verifyUrbanStyleVersion=3;
            Begin(key,-1,respawn:true);
            Check(saved && world.UrbanStyleVersion==2 && !world.Sketch.Island.Districts &&
                SameV3Lots(oldLots,world.UrbanPlan.Buildings,true,out _),"old world keeps the previous plan");
            yield return null;
            Begin(key,AntiMemory,newWorld:true,respawn:true);
            yield return null;
            var region=world.Sketch;var plan=world.UrbanPlan;
            Check(region.Island.Districts && state.urbanStyleVersion==3,"district version selected");
            Check(ValidateV3Lots(plan,region,out int wet,out int pairs),$"district wet={wet}, overlaps={pairs}");
            Check(world.CityShops.Count==12 && world.CityShops.All(p=>!plan.Paved(new Vector2(p.Center.x,p.Center.z),5)),
                "district retail frontages, all twelve lots");
            Debug.Log($"District: previous layout {oldLots.Length} lots, new {plan.Buildings.Count}, shops={world.CityShops.Count}, old area={oldLots.Average(b=>b.Size.x*b.Size.y):F1}");
            Check(plan.Buildings.Count>oldLots.Length,"district larger than previous on same seed");
            for(int i=1;i<=3;i++){
                var lots=plan.Buildings.Where(b=>b.City==i).ToArray();
                float area=lots.Average(b=>b.Size.x*b.Size.y);int floors=lots.Max(b=>b.Floors);
                Debug.Log($"District: city {i}, lots={lots.Length}, mean footprint={area:F1}, tallest={floors}, entrances={lots.Count(b=>b.Dungeon)}");
                Check(lots.Length>=200 && area>225 && floors>=8 && lots.Any(b=>b.Dungeon),"district size and content "+i);
            }
            foreach(int seed in new[]{key,17,30579,506214,13,973410,445271,523,96304,96017,203069,856745}){
                var r=seed==key?region:new SketchRegion(seed,4,1,3,true);
                for(int city=1;city<=3;city++){
                    var c=r.Island.Cells[city];var origin=new Vector2((c.x+.5f)*48,(c.y+.5f)*48);
                    float closest=float.MaxValue,high=0,lo=999,hi=-999;
                    foreach(var line in r.Roads)closest=Mathf.Min(closest,Vector2.Distance(origin,IslandPlan.Closest(origin,line)));
                    for(int x=-10;x<=10;x++)for(int z=-10;z<=10;z++){
                        if(x*x+z*z>100)continue;
                        var p=origin+new Vector2(x*32,z*32);float y=r.Surface(p,0,0);
                        high=Mathf.Max(high,r.Mountain(p));lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);
                    }
                    Check(closest>345 && high<.12f && hi-lo<6 && hi<45,
                        $"city {city}, seed {seed}, closest regional road {closest:F1}, mountain {high:F3}, local rise {hi-lo:F1}");
                }
            }
            var cell=region.Island.Cells[1];var at=new Vector2((cell.x+.5f)*48,(cell.y+.5f)*48);
            var f=region.Island.CityOut[1];var side=new Vector2(f.y,-f.x);
            clock=ShiftLength*.36f;SelectBelt(BeltCount-1);
            IEnumerator Shot(string name,Vector2 spot,float height,Vector2 look,float tilt){
                var pos=new Vector3(spot.x,world.Height(spot.x,spot.y)+height,spot.y);
                world.LoadAround(pos,true);Physics.SyncTransforms();
                Teleport(pos,Mathf.Atan2(look.x,look.y)*Mathf.Rad2Deg);
                pitch=tilt;eye.transform.localRotation=Quaternion.Euler(tilt,0,0);noticeUntil=0;UpdateAmbience();
                yield return CaptureFrame(name);
            }
            yield return Shot("district-street",at+f*99-side*4,.24f,-f+side*.57f,-14);
            yield return Shot("district-square",at-f*35+side*6,.25f,f+side*.56f,-12);
            yield return Shot("district-city",at+f*96+side*61,108,-f-side*.56f,39);
            yield return Shot("district-entry",at+f*305,.14f,-f-side*.16f,-4);
            yield return Shot("district-belt",at+f*277+side*171,156,-f-side*.57f,32);
            creativeMode=true;
            for(int i=1;i<=3;i++){
                var c=region.Island.Cells[i];var target=new Vector2((c.x+.5f)*48,(c.y+.5f)*48);
                var result=RtTeleportCommand(new[]{"tp","rt_city_"+i});
                Check(Vector2.Distance(target,new Vector2(PlayerPosition.x,PlayerPosition.z))<58 && result.StartsWith("Телепорт"),
                    "district teleport "+i+" "+result);
                var axis=region.Island.CityOut[i];
                yield return Shot("district-plaza-"+i,target+axis*44,.22f,-axis,-9);
            }
            creativeMode=false;
            var newLots=plan.Buildings.ToArray();
            saved=SaveDisk.Write(state);verifyUrbanStyleVersion=2;
            Begin(key,-1,respawn:true);
            Check(saved && world.UrbanStyleVersion==3 && SameV3Lots(newLots,world.UrbanPlan.Buildings,true,out _),
                "district save keeps parcels on reload");
        }
    }
}
