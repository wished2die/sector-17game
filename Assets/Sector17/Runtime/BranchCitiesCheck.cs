using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyBranchCities()
        {
            if(!SaveDisk.TestMode||!verifying||lan!=null){Check(false,"V6 cities: isolated test only");yield break;}
            if(started)BackToTitle();
            var priorDir=SaveDisk.SlotTestDirectory;
            bool priorBase=verifyNoStarterBase,priorSketch=verifySketchWorld;
            int priorTerrain=verifyTerrainVersion,priorShop=verifyShopVersion,priorBridge=verifyBridgeStyleVersion,
                priorUrban=verifyUrbanStyleVersion,priorLayout=verifyWorldLayoutVersion;
            var directory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","V6-cities-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);SaveDisk.SlotTestDirectory=directory;
            try{
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=1;verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;
            yield return VerifyUrbanDoorWire();
            int[] seeds={781433,17,30579};
            foreach(int key in seeds){
                verifyWorldLayoutVersion=5;verifyNoStarterBase=false;
                bool legacy=Begin(key,AntiMemory,newWorld:true,respawn:true);
                Check(legacy&&world!=null&&world.UrbanPlan!=null&&world.HasStarterBase&&!state.noStarterBase,
                    "V6 cities: legacy V5 physical base retained before checkpoint");
                if(!legacy||world==null||world.UrbanPlan==null)continue;
                var former=world.UrbanPlan.Buildings.ToArray();
                var formerRoads=world.UrbanPlan.Streets.ToArray();
                bool saved=WriteCurrentCheckpoint();
                verifyWorldLayoutVersion=SketchUrbanPlan.BranchLayout;verifyNoStarterBase=true;
                bool reloaded=Begin(key,-1,respawn:true);
                Check(saved && reloaded && world!=null && world.WorldLayoutVersion==5 && world.HasStarterBase&&!state.noStarterBase &&
                    SameV3Lots(former,world.UrbanPlan.Buildings,true,out _) &&
                    formerRoads.SequenceEqual(world.UrbanPlan.Streets),
                    "V6 cities: V5 checkpoint retains old base, all previous lot IDs and exact streets despite V6 new-world defaults");
                bool fresh=Begin(key,AntiMemory,newWorld:true,respawn:true);
                Check(fresh&&world!=null&&state.noStarterBase&&!world.HasStarterBase,
                    "V6 cities: new world retains 078 no-starter-base generation");
                if(!fresh||world==null||world.UrbanPlan==null)continue;
                yield return null;
                var plan=world.UrbanPlan;var region=world.Sketch;
                bool valid=ValidateV3Lots(plan,region,out int wet,out int pairs);
                Check(world.WorldLayoutVersion==6 && valid,
                    $"V6 cities: {key}: dry plots; overlaps {pairs}; wet {wet}");
                if(key==seeds[0])yield return VerifyBranchBuildings();
                var all=plan.Buildings.ToArray();
                Check(all.Length==all.Select(b=>b.Id).Distinct().Count() &&
                      all.All(b=>WorldBounds.Contains(b.Center,b.Size.magnitude*.5f)),
                    "V6 cities: unique bounded parcel IDs");
                int roadside=0;
                foreach(var lot in all){
                    float min=float.PositiveInfinity;
                    for(int i=1;i<=3;i++){
                        var c=world.Sites.Points[i].Cell;
                        min=Mathf.Min(min,Vector2.Distance(lot.Center,new Vector2((c.x+.5f)*48,(c.y+.5f)*48)));
                    }
                    if(min>520)roadside++;
                }
                Check(roadside>=8&&roadside<=30,$"V6 cities: deterministic standalone roadside properties ({roadside})");
                for(int city=1;city<=3;city++){
                    var selected=plan.Streets.Where(r=>r.City==city).ToArray();
                    var c=world.Sites.Points[city].Cell;
                    var center=new Vector2((c.x+.5f)*48,(c.y+.5f)*48);
                    var lots=all.Where(b=>b.City==city&&(b.Center-center).sqrMagnitude<345*345).ToArray();
                    Check(lots.Length>=20&&lots.Select(b=>b.Kind).Distinct().Count()==10,
                        $"V6 cities: city {city} actual plots={lots.Length} types={lots.Select(b=>b.Kind).Distinct().Count()}");
                    Vector2 gate=region.Roads[city+1].Last();
                    var reached=new List<Vector2>{gate};
                    var complete=new HashSet<int>();
                    bool changed;
                    do{
                        changed=false;
                        for(int i=0;i<selected.Length;i++)if(!complete.Contains(i)){
                            var s=selected[i];
                            if(reached.Any(p=>Vector2.Distance(p,s.A)<.15f||Vector2.Distance(p,s.B)<.15f)){
                                complete.Add(i);reached.Add(s.A);reached.Add(s.B);changed=true;
                            }
                        }
                    }while(changed);
                    Check(selected.Length>12&&complete.Count==selected.Length,
                        $"V6 cities: city {city} tree fed by original gate, connected {complete.Count}/{selected.Length}");
                }
                // Compare exact map and addresses after a real save/load, not just seed hash.
                saved=WriteCurrentCheckpoint();
                var streets=plan.Streets.ToArray();
                verifyWorldLayoutVersion=5;verifyNoStarterBase=false;
                reloaded=Begin(key,-1,respawn:true);
                Check(saved&&reloaded&&world!=null&&world.WorldLayoutVersion==6&&state.noStarterBase&&!world.HasStarterBase&&
                    SameV3Lots(all,world.UrbanPlan.Buildings,true,out _)&&streets.SequenceEqual(world.UrbanPlan.Streets),
                    "V6 cities: reload retains no-base state, street plan and property addresses");
                if(key==seeds[0]&&reloaded&&Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-branch-city-visual")>=0)
                    yield return VerifyBranchCityVisual();
                yield return null;
            }
            }finally{
                if(started)BackToTitle();
                verifyNoStarterBase=priorBase;verifySketchWorld=priorSketch;verifyTerrainVersion=priorTerrain;
                verifyShopVersion=priorShop;verifyBridgeStyleVersion=priorBridge;verifyUrbanStyleVersion=priorUrban;
                verifyWorldLayoutVersion=priorLayout;SaveDisk.SlotTestDirectory=priorDir;
            }
        }
    }
}
