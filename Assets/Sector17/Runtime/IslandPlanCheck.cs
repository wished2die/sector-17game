using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifySeedIslands()
        {
            const int sample=197319;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var first=new IslandPlan(sample);var repeat=new IslandPlan(sample);
            Check(SamePath(first.Coast,repeat.Coast)&&SamePath(first.Rivers[2],repeat.Rivers[2])&&
                SamePath(first.Roads[0],repeat.Roads[0])&&Array.TrueForAll(first.Cells,c=>Array.IndexOf(repeat.Cells,c)>=0),
                "island: equal seeds reproduce the shore, drainage, highway and parcels");
            bool topology=true,separated=true,distinct=true;
            foreach(int s in new[]{-121,-135709,0,1,1521,9807,49981,99173,121197,141331,171345,int.MaxValue}){
                var plan=new IslandPlan(s);
                distinct&=!SamePath(first.Coast,plan.Coast)&&first.Cells[7]!=plan.Cells[7]&&!SamePath(first.Roads[0],plan.Roads[0]);
                topology&=(plan.Rail[0]-plan.Rail[plan.Rail.Length-1]).sqrMagnitude<.001f&&
                    (plan.Roads[0][0]-plan.Roads[0][plan.Roads[0].Length-1]).sqrMagnitude<.001f;
                for(int i=0;i<plan.Cells.Length;i++){
                    var site=new Vector2((plan.Cells[i].x+.5f)*48,(plan.Cells[i].y+.5f)*48);
                    var spur=plan.Roads[i+1];
                    topology&=(IslandPlan.Closest(spur[0],plan.Roads[0])-spur[0]).sqrMagnitude<.02f&&
                        (IslandPlan.Closest(site,spur)-site).sqrMagnitude<(IslandPlan.RailSite(i)?75*75:25*25);
                    separated&=plan.Sea(site)<-35;
                    foreach(var line in plan.Rivers)separated&=(IslandPlan.Closest(site,line)-site).sqrMagnitude>40*40;
                }
                for(int i=0;i<3;i++){var r=plan.Rivers[i];topology&=plan.Sea(r[r.Length-1])>5;}
                for(int i=0;i<2;i++){var branch=plan.Rivers[3+i];topology&=(branch[branch.Length-1]-plan.Rivers[i][67]).sqrMagnitude<.01f;}
                yield return null;
            }
            Check(topology,"island: twelve seeds have connected road spurs, closed rail and river mouths in the sea");
            float worstApproach=0;bool boardable=true;
            foreach(int s in new[]{-121,0,1,1521,197319,141331}){
                var real=new SketchRegion(s,4,1,2);
                foreach(var stop in SketchSitePlan.For(real).Stops){
                    var verge=IslandPlan.Closest(stop.Platform,real.Roads[stop.Index+1]);
                    float walking=Vector2.Distance(stop.Platform,verge);
                    worstApproach=Mathf.Max(worstApproach,walking);
                    boardable&=walking<=48 && real.Water(stop.Platform)<-5 && real.Water(verge)<-5;
                }
                yield return null;
            }
            Check(boardable,"island: all actual rail platforms including the hub have a dry road approach; max "+worstApproach.ToString("F1")+" m");
            Check(separated&&distinct,"island: twelve seeds vary coast and laboratory, with dry separated functional parcels");
            Debug.Log("Sector 17 island plans (14 instances, including frame yields): "+watch.ElapsedMilliseconds+" ms");
            string oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Island-"+Guid.NewGuid().ToString("N"));
            bool oldSketch=verifySketchWorld;
            int ot=verifyTerrainVersion,os=verifyShopVersion,ob=verifyBridgeStyleVersion,ou=verifyUrbanStyleVersion,ol=verifyWorldLayoutVersion;
            try{
                // Read the production defaults, not duplicate version numbers in the fixture.
                verifying=false;var defaults=FreshWorldState(sample,AntiMemory);verifying=true;
                verifySketchWorld=defaults.mapVersion!=0;verifyTerrainVersion=defaults.terrainVersion;
                verifyShopVersion=defaults.shopVersion;verifyBridgeStyleVersion=defaults.bridgeStyleVersion;
                verifyUrbanStyleVersion=defaults.urbanStyleVersion;verifyWorldLayoutVersion=defaults.worldLayoutVersion;
                bool ok=SelectFixtureWorld(1)&&CreateWorldInSlot(1,sample);
                Check(ok&&started&&world.Sketch.Island!=null&&state.worldLayoutVersion==2,"island: a fresh slot opens the new generator through character intake");
                if(!ok||world?.Sketch?.Island==null)yield break;
                var sc=world.Sketch;var camp=FlatPoint(world.Post);
                Check(sc.Water(camp)<-6 && world.Height(camp.x,camp.y)>SketchRegion.WaterLevel,"island: dry playable start");
                bool crossings=sc.Crossings.Exists(c=>!c.rail&&!c.broken)&&sc.Crossings.Exists(c=>c.rail&&!c.broken);
                foreach(var c in sc.Crossings)if(!c.broken)crossings&=c.span!=null && sc.Water(c.p)>0;
                Check(crossings&&world.RailTraffic.StationCount>=3,"island: road and rail crossings have decks over real water and boarding stations");
                var coast=sc.Island.Coast[0];var dir=(coast-sc.Island.Center).normalized;
                var wet=coast+dir*80;var inland=coast-dir*80;
                Check(sc.Water(wet)>0 && world.Height(wet.x,wet.y)<SketchRegion.WaterLevel &&
                    sc.Island.Sea(inland)<0,"island: terrain mesh height and ocean classification agree across shoreline");
                var before=SnapshotSites();Open(Panel.Map);SketchChart();
                Check(AtlasMatchesLayout(before),"island: overview atlas uses real landmark positions");
                SetAtlasPin(before[7],"Лаборатория",SiteKind.None);
                Check(pinned&&(FlatPoint(NavigationPoint)-before[7]).sqrMagnitude<.02f,"island: atlas pin targets playable laboratory");
                Open(null);
                Check(WriteCurrentCheckpoint()&&SelectFixtureWorld(1)&&SameSitePositions(before,SnapshotSites())&&
                    state.worldLayoutVersion==2,"island: save and reload preserves terrain and landmarks");
                // Actual historical slot with the same seed: never reinterpret its saved positions.
                var old=FreshWorldState(sample,AntiMemory);old.worldLayoutVersion=1;
                Check(SaveDisk.CreateSlot(2,old)&&SelectFixtureWorld(2)&&world.WorldLayoutVersion==1&&world.Sketch.Island==null&&
                    !SameSitePositions(before,SnapshotSites()),"island: an older saved world keeps its original geography");
            }finally{
                verifying=true;verifySketchWorld=oldSketch;verifyTerrainVersion=ot;verifyShopVersion=os;
                verifyBridgeStyleVersion=ob;verifyUrbanStyleVersion=ou;verifyWorldLayoutVersion=ol;SaveDisk.SlotTestDirectory=oldDir;
            }
        }
    }
}
