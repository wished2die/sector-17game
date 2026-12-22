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
            float worstApproach=0,peakSpan=0,outerSpan=0;bool boardable=true, mainland=true, sameRelief=true, inlandWater=true, connected=true;
            foreach(int s in new[]{-121,0,1,1521,197319,141331}){
                var oldMap=new SketchRegion(s,4,1,2);
                var real=new SketchRegion(s,4,1,3);
                var m=real.Island;var island=oldMap.Island;
                mainland&=m!=null && m.Mainland && m.Coast.Length==0 && !island.Mainland;
                sameRelief&=m.Massif==island.Massif && SamePath(m.Rail,island.Rail) && SamePath(m.Roads[0],island.Roads[0]);
                for(int i=0;i<m.Cells.Length;i++){
                    var site=new Vector2((m.Cells[i].x+.5f)*WorldLayout.ChunkSize,(m.Cells[i].y+.5f)*WorldLayout.ChunkSize);
                    var spur=m.Roads[i+1];
                    connected&=m.Cells[i]==island.Cells[i] && SamePath(spur,island.Roads[i+1]) &&
                        real.Water(site)<-4 && (IslandPlan.Closest(spur[0],m.Roads[0])-spur[0]).sqrMagnitude<.02f;
                }
                float low=9999,high=-9999,farLow=9999,farHigh=-9999;
                for(int x=-5;x<=5;x++)for(int y=-5;y<=5;y++){
                    var pt=m.Massif+new Vector2(x*179,y*179);
                    float hill=real.Surface(pt,0,0);
                    sameRelief&=Mathf.Abs(hill-oldMap.Surface(pt,0,0))<.01f;
                    low=Mathf.Min(low,hill);high=Mathf.Max(high,hill);
                }
                peakSpan=Mathf.Max(peakSpan,high-low);sameRelief&=high-low>200;
                // Walk across the old coast at 64 headings. Only real channels or lakes may interrupt the route.
                int dryRoutes=0;
                for(int i=0;i<64;i++){
                    var coast=island.Coast[i*8];var dir=(coast-m.Center).normalized;
                    bool route=true;
                    for(int step=-1;step<=5;step++){
                        var pt=coast+dir*(step*125);
                        float h=real.Surface(pt,0,0);
                        route&=real.Water(pt)<-5 && h>SketchRegion.WaterLevel;
                        if(step>=3 && real.Water(pt)<-15){farLow=Mathf.Min(farLow,h);farHigh=Mathf.Max(farHigh,h);}
                    }
                    if(route)dryRoutes++;
                }
                if(dryRoutes<55)Debug.Log("Mainland dry perimeter transects seed "+s+": "+dryRoutes+"/64");
                mainland&=dryRoutes>=55;outerSpan=Mathf.Max(outerSpan,farHigh-farLow);mainland&=farHigh-farLow>10;
                foreach(var outlet in m.Outlets){
                    var normal=new Vector2(-outlet.Axis.y,outlet.Axis.x);var water=outlet.Center+normal*(outlet.Width*.48f);
                    var bank=outlet.Center+normal*(outlet.Width*2f);
                    inlandWater&=real.Water(water)>0 && real.Surface(water,0,0)<SketchRegion.WaterLevel &&
                        real.Water(bank)<0 && real.Surface(bank,0,0)>SketchRegion.WaterLevel;
                }
                foreach(var stop in SketchSitePlan.For(real).Stops){
                    var verge=IslandPlan.Closest(stop.Platform,real.Roads[stop.Index+1]);
                    float walking=Vector2.Distance(stop.Platform,verge);
                    worstApproach=Mathf.Max(worstApproach,walking);
                    boardable&=walking<=48 && real.Water(stop.Platform)<-5 && real.Water(verge)<-5;
                }
                yield return null;
            }
            Check(connected,"mainland: all seeded parcels retain a dry location and their junction on the highway");
            Check(mainland,"mainland: six seeds have dry corridors across the former coast, with non-flat exterior terrain; max sampled span "+outerSpan.ToString("F1")+" m");
            Check(sameRelief,"mainland: same-seed interior peaks and valleys retain their heights and transport; sampled range "+peakSpan.ToString("F1")+" m");
            Check(inlandWater,"mainland: all eighteen river outlets have a real wet bed and dry surrounding bank");
            Check(boardable,"mainland: all actual rail platforms including the hub have a dry road approach; max "+worstApproach.ToString("F1")+" m");
            Check(separated&&distinct,"island: twelve seeds vary coast and laboratory, with dry separated functional parcels");
            Debug.Log("Sector 17 mainland and legacy geography checks (including frame yields): "+watch.ElapsedMilliseconds+" ms");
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
                Check(ok&&started&&world.Sketch.Island!=null&&state.worldLayoutVersion==3,"mainland: a fresh slot opens the mainland generator through character intake");
                if(!ok||world?.Sketch?.Island==null)yield break;
                VerifyAirborneShots();
                var sc=world.Sketch;var camp=FlatPoint(world.Post);
                Check(sc.Water(camp)<-6 && world.Height(camp.x,camp.y)>SketchRegion.WaterLevel,"island: dry playable start");
                bool crossings=sc.Crossings.Exists(c=>!c.rail&&!c.broken)&&sc.Crossings.Exists(c=>c.rail&&!c.broken);
                foreach(var c in sc.Crossings)if(!c.broken)crossings&=c.span!=null && sc.Water(c.p)>0;
                Check(crossings&&world.RailTraffic.StationCount>=3,"island: road and rail crossings have decks over real water and boarding stations");
                var legacy=new IslandPlan(sample);Vector2 outside=default;
                foreach(var shore in legacy.Coast){
                    var pt=shore+(shore-legacy.Center).normalized*450;
                    if(sc.Water(pt)<-50 && sc.Road(pt)<-15 && sc.Rail(pt)<-15){outside=pt;break;}
                }
                var basin=sc.Island.Outlets[1];
                var wet=basin.Center+new Vector2(-basin.Axis.y,basin.Axis.x)*(basin.Width*.48f);
                Check(sc.Water(wet)>0 && world.Height(wet.x,wet.y)<SketchRegion.WaterLevel &&
                    legacy.Sea(outside)>0 && world.Height(outside.x,outside.y)>SketchRegion.WaterLevel,"mainland: the actual world mesh submerges lakes, not the former perimeter");
                // Exercise the real streamed trees, not a second implementation of their probability field.
                Vector2 grove=sc.Island.WestForest;float bestGrove=float.NegativeInfinity;
                for(int j=-4;j<=4;j++)for(int i=-4;i<=4;i++){
                    var p=sc.Island.WestForest+new Vector2(i*96,j*96);
                    var cell=new Vector2Int(Mathf.FloorToInt(p.x/48),Mathf.FloorToInt(p.y/48));
                    if(world.Sites.Parcel(cell)>=0||sc.Road(p)>-20||sc.Rail(p)>-20||sc.Water(p)>-20)continue;
                    float score=sc.Forest(p)+sc.BiomeWeights(p).x*.4f-Mathf.Abs(sc.Surface(p+Vector2.right*9,0,0)-sc.Surface(p,0,0))*.05f;
                    if(score>bestGrove){bestGrove=score;grove=p;}
                }
                int GroveTrunks(Vector2 at){
                    world.LoadAround(new Vector3(at.x,world.Height(at.x,at.y)+.2f,at.y),true);
                    Physics.SyncTransforms();int n=0;
                    foreach(var tree in generated.GetComponentsInChildren<FellableTree>()){
                        var pos=FlatPoint(tree.transform.position);
                        if((pos-at).sqrMagnitude<95*95 && tree.Bark!=null && tree.Bark.enabled && tree.Key!=null && tree.Key.Contains("/mainland-grove/"))n++;
                    }
                    return n;
                }
                int young=GroveTrunks(grove);
                Check(young>0,"mainland: a streamed woodland has additional harvestable young trees; physical trunks "+young);
                var before=SnapshotSites();Open(Panel.Map);SketchChart();
                Check(AtlasMatchesLayout(before),"island: overview atlas uses real landmark positions");
                var nearest=world.Nearest(world.Base,SiteKind.Laboratory);
                var cellLab=world.Coordinate(nearest);
                bool extras=world.ResearchSites.Count>0 && world.ResearchSites.Contains(cellLab) &&
                    Vector2.Distance(FlatPoint(world.Base),FlatPoint(nearest))<Vector2.Distance(FlatPoint(world.Base),before[7]);
                foreach(var cell in world.ResearchSites){
                    var pad=world.SiteCenter(cell.x,cell.y);var p=FlatPoint(pad);
                    extras&=world.SketchSite(cell.x,cell.y)==SiteKind.Laboratory && world.SketchOccupied(p) &&
                        sc.Water(p)<-4 && Array.Exists(atlasSpots,s=>s.Kind==SiteKind.Laboratory && (s.P-p).sqrMagnitude<.03f);
                }
                Check(extras,"mainland: nearest additional laboratory, dry pads and atlas pins agree for all "+world.ResearchSites.Count+" upstream bunkers");
                bool AtlasBlue(Vector2 point){
                    atlasManual=true;atlasZoom=1;atlasScale=4;atlasCenter=point;
                    SketchChart();Color32 color=mapImage.GetPixel(170,112);
                    return color.b-color.r>48;
                }
                Check(AtlasBlue(wet)&&!AtlasBlue(outside),"mainland: the rendered field atlas depicts an inland lake and dry land beyond the former coast");
                SetAtlasPin(before[7],"Лаборатория",SiteKind.None);
                Check(pinned&&(FlatPoint(NavigationPoint)-before[7]).sqrMagnitude<.02f,"island: atlas pin targets playable laboratory");
                Open(null);
                world.LoadAround(nearest,true);Physics.SyncTransforms();
                var labDoor=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Enter &&
                    i.Variant==(int)SiteKind.Laboratory && (FlatPoint(i.transform.position)-FlatPoint(nearest)).sqrMagnitude<30*30);
                bool inside=labDoor!=null && DungeonProbeAround(labDoor,out var feet) && DungeonUse(labDoor,feet) &&
                    location==Location.Laboratory && interior!=null;
                bool floorPlan=false,terminal=false;
                if(inside){
                    Open(Panel.Map);floorPlan=labPlan && panel==Panel.Map &&
                        Array.TrueForAll(interior.RoomFunctions,x=>!string.IsNullOrEmpty(x));
                    Open(null);
                    var pc=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.ArchiveRecord);
                    var wasDown=relayDown;var oldBlackout=blackout;relayDown=false;blackout=0;
                    if(pc!=null && DungeonProbeAround(pc,out var pcFeet))terminal=DungeonUse(pc,pcFeet)&&panel==Panel.Terminal;
                    Open(null);relayDown=wasDown;blackout=oldBlackout;Leave();
                }
                Check(inside&&floorPlan&&terminal,"mainland: actual extra bunker entrance, 16-room B1 floor map and powered terminal open");
                Check(WriteCurrentCheckpoint()&&SelectFixtureWorld(1)&&SameSitePositions(before,SnapshotSites())&&
                    state.worldLayoutVersion==3 && world.Sketch.Water(wet)>0 && world.Sketch.Water(outside)<0,"mainland: save and reload preserves mainland geography and landmarks");
                // Actual historical slot with the same seed: never reinterpret its saved positions.
                var savedIsland=FreshWorldState(sample,AntiMemory);savedIsland.worldLayoutVersion=2;
                Check(SaveDisk.CreateSlot(3,savedIsland)&&SelectFixtureWorld(3)&&world.WorldLayoutVersion==2&&
                    !world.Sketch.Island.Mainland&&SamePath(world.Sketch.Coast,legacy.Coast)&&
                    world.Sketch.Water(outside)>0&&world.Height(outside.x,outside.y)<SketchRegion.WaterLevel,
                    "mainland: an existing v2 slot still loads its original island, shore and offshore depths");
                Check(GroveTrunks(grove)==0,"mainland: loading the same grove from a v2 slot does not introduce new tree IDs");
                var v0=FreshWorldState(sample,AntiMemory);v0.worldLayoutVersion=0;
                Check(SaveDisk.CreateSlot(4,v0)&&SelectFixtureWorld(4)&&world.WorldLayoutVersion==0&&world.Sketch.Island==null&&
                    world.Sites.Points[7].Cell==SketchSites.Points[7].Cell,"mainland: a layout-zero slot retains the authored laboratory");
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
