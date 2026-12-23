using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string PrototypeProof="Reference map: ";
        static readonly string[] PrototypeIds={"rt_proto_depot","rt_proto_forest","rt_proto_ridge"};
        static readonly int[] PrototypePlaces={1,3,4};
        static readonly int[] HistoricalMetroStops={2,8,14,16,1,9,3};

        static bool SamePrototypeSites(SketchPoint[] current,SketchPoint[] previous,bool exact)
        {
            if(current.Length<previous.Length || previous.Length<17)return false;
            for(int i=0;i<previous.Length;i++){
                var a=current[i];var b=previous[i];
                if(a.Name!=b.Name||a.Place!=b.Place||a.Kind!=b.Kind||a.Badge!=b.Badge||(exact&&a.Cell!=b.Cell))return false;
            }
            return true;
        }

        // Real graph reachability: join a route to another at a shared *endpoint*, not merely
        // at a crossing on the atlas (a crossing in the middle may be an overpass).
        static bool PrototypeRoadReaches(SketchRegion map,Vector2 door)
        {
            var known=new HashSet<int>{0};bool changed=true;
            while(changed){
                changed=false;
                for(int i=1;i<map.Roads.Length;i++){
                    if(known.Contains(i)||map.Roads[i].Length<2)continue;
                    var route=map.Roads[i];
                    for(int j=0;j<map.Roads.Length;j++){
                        if(!known.Contains(j))continue;var old=map.Roads[j];
                        bool joined=(IslandPlan.Closest(route[0],old)-route[0]).sqrMagnitude<9 ||
                            (IslandPlan.Closest(route[route.Length-1],old)-route[route.Length-1]).sqrMagnitude<9;
                        if(!joined)continue;known.Add(i);changed=true;break;
                    }
                }
            }
            return known.Any(i=>map.IsPrototypeRoad(i) && (IslandPlan.Closest(door,map.Roads[i])-door).sqrMagnitude<=12*12);
        }

        void PrototypeRegionProof(int seed)
        {
            var old=new SketchRegion(seed,4,1,3,true);var now=new SketchRegion(seed,4,1,4,true);
            var repeat=new SketchRegion(seed,4,1,4,true);
            var a=SketchSitePlan.For(old).Points;var b=SketchSitePlan.For(now).Points;
            Check(SamePrototypeSites(b,a,false)&&new HashSet<Vector2Int>(b.Select(s=>s.Cell)).Count==b.Length,
                PrototypeProof+seed+" retains every historic named surface site with a distinct real parcel");
            Check(old.WorldLayoutVersion==3&&now.WorldLayoutVersion==4&&old.Island.Mainland&&now.Island.Mainland&&
                old.Coast.Length==0&&now.Coast.Length==0&&old.Island.Massif==now.Island.Massif&&
                SamePath(old.Island.Rail,now.Island.Rail)&&old.Rivers.Length==now.Rivers.Length&&
                old.Rivers.Select((r,i)=>SamePath(r,now.Rivers[i])).All(t=>t),
                PrototypeProof+seed+" remains mainland, with its terrain massif, original rail loop and rivers");
            bool dry=true,repeatable=true,linked=true;var distinct=new HashSet<Vector2>();
            for(int i=0;i<5;i++){
                var p=now.PrototypeAnchor(i);distinct.Add(p);
                repeatable&=(p-repeat.PrototypeAnchor(i)).sqrMagnitude<.00001f;dry&=now.Water(p)<0;
            }
            foreach(int i in PrototypePlaces){
                var door=now.PrototypeAnchor(i)+Vector2.down*20;
                dry&=now.Water(door)<0;linked&=PrototypeRoadReaches(now,door);
            }
            var origin=now.Island.Center;
            Vector2 rel(int i)=>now.PrototypeAnchor(i)-origin;
            Check(rel(0).x<0&&rel(0).y>0&&rel(1).x<0&&rel(2).x<0&&rel(2).y<0&&rel(3).x>0&&rel(4).x>0&&rel(4).y<0,
                PrototypeProof+seed+" city NW, warehouse west, labs SW, forest east and mountains SE");
            Check(dry&&repeatable&&distinct.Count==5,PrototypeProof+seed+" has five distinct dry reproducible anchors");
            Check(linked,PrototypeProof+seed+" connects all three new door approaches to the established road network");
        }

        void VerifyPrototypePlayer()
        {
            const int seed=781433;
            bool orig=verifying;ExpeditionSave fresh;
            try{verifying=false;fresh=FreshWorldState(seed,AntiMemory);}finally{verifying=orig;}
            verifySketchWorld=true;verifyTerrainVersion=fresh.terrainVersion;verifyShopVersion=fresh.shopVersion;
            verifyBridgeStyleVersion=fresh.bridgeStyleVersion;verifyUrbanStyleVersion=fresh.urbanStyleVersion;verifyWorldLayoutVersion=fresh.worldLayoutVersion;
            var historical=FreshWorldState(seed,AntiMemory);historical.worldLayoutVersion=3;
            if(!SaveDisk.CreateSlot(2,historical)||!SelectFixtureWorld(2)||world?.Sketch==null){Check(false,PrototypeProof+"could not load v3 fixture");return;}
            var previous=world.Sites.Points;var historicStops=world.Metro.Stops;
            var expected=new SketchRegion(seed,historical.terrainVersion,historical.bridgeStyleVersion,3,historical.urbanStyleVersion>=3);
            Check(world.WorldLayoutVersion==3 && SamePrototypeSites(previous,SketchSitePlan.For(expected).Points,true) &&
                !world.Metro.HasSpine && historicStops.All(id=>Array.IndexOf(HistoricalMetroStops,id)>=0) &&
                !GetRtDestinations().Any(d=>PrototypeIds.Contains(d.Id))&&WriteCurrentCheckpoint()&&SaveDisk.ReadSlot(2).State.worldLayoutVersion==3,
                PrototypeProof+"v3 save retains its geographic coordinates, subway and save version; no new RTs");
            if(!OpenWildFixture(1,seed)||world?.Sketch==null){Check(false,PrototypeProof+"could not open production defaults");return;}
            Check(fresh.worldLayoutVersion==4&&world.WorldLayoutVersion==4&&SamePrototypeSites(world.Sites.Points,previous,false),
                PrototypeProof+"a new slot uses v4 without removing a historic named location");
            var metro=world.Metro;int[] route={7,17,1,18};bool tracks=metro!=null&&metro.HasSpine&&historicStops.All(id=>metro.HasStop(id));
            if(tracks)for(int j=0;j<route.Length;j++){
                int id=route[j];bool entry=world.TryMetroEntry(id,out var at);tracks&=entry&&world.Sketch.Water(FlatPoint(at))<0;
                for(int k=j+1;k<route.Length;k++){
                    int other=route[k];float d=metro.Distance(id,other,out int f);float reverse=metro.Distance(other,id,out int r);
                    tracks&=d>20&&Mathf.Abs(d-reverse)<.1f&&f==1&&r==-1&&metro.UsesSpine(id,other)&&
                        Vector3.Distance(metro.Point3(id,d,f),metro.TrackAt(other))<1f&&
                        Vector3.Distance(metro.Point3(other,reverse,r),metro.TrackAt(id))<1f;
                }
            }
            Check(tracks,PrototypeProof+"all previous playable metro stops survive and every pair on the new service has reciprocal track arrivals");
            var anchors=PrototypePlaces.Select(i=>world.Sketch.PrototypeAnchor(i)).ToArray();
            Open(Panel.Map);SketchChart();
            Check(AtlasMatchesLayout(SnapshotSites())&&anchors.All(p=>Array.Exists(atlasSpots,s=>(s.P-p).sqrMagnitude<.01f)),
                PrototypeProof+"the field atlas includes original destinations and the three physical landmarks");
            var ink=mapImage.GetPixels32();
            bool Printed(Color32 c)=>ink.Count(x=>Math.Abs(x.r-c.r)+Math.Abs(x.g-c.g)+Math.Abs(x.b-c.b)<40)>24;
            Check(Printed(MetroYellow)&&Printed(MetroBlue)&&Printed(AtlasSurveyRoad)&&
                route.All(id=>Array.Exists(atlasMetroSpots,s=>s.Site==id&&(s.Entry-world.MetroEntry(id)).sqrMagnitude<.01f)),
                PrototypeProof+"the rendered map shows both coloured services, grey roads and their true surface entrances");
            Open(null);
            var catalog=GetRtDestinations();
            for(int i=0;i<anchors.Length;i++){
                var p=anchors[i];var id=PrototypeIds[i];
                var rt=catalog.Find(d=>d.Id==id);var gate=p+Vector2.down*20;
                bool marker=rt!=null&&(FlatPoint(rt.Position)-p).sqrMagnitude<.04f&&(FlatPoint(rt.Approach)-gate).sqrMagnitude<.04f;
                bool reached=marker&&TryTeleportRt(rt,out _) && (FlatPoint(PlayerPosition)-gate).sqrMagnitude<20*20;
                Physics.SyncTransforms();
                var prop=Array.Find(generated.GetComponentsInChildren<Transform>(),t=>t.name==id&&t.gameObject.activeInHierarchy&&
                    (FlatPoint(t.position)-p).sqrMagnitude<.04f);
                bool physical=prop!=null&&prop.GetComponentsInChildren<Renderer>().Any(x=>x.enabled)&&
                    prop.GetComponentsInChildren<Collider>().Any(x=>x.enabled&&!x.isTrigger);
                bool functional=prop!=null && (i==1 ?
                    prop.GetComponentsInChildren<FellableTree>().Count(x=>!string.IsNullOrEmpty(x.Key))>=3 :
                    prop.GetComponentsInChildren<Interaction>().Any(x=>x.Kind==ActionKind.HouseCrate));
                Check(functional,PrototypeProof+id+" has real interactable salvage or harvestable trees");
                Check(marker&&reached&&physical,PrototypeProof+id+" has a unique named marker, reachable dry entrance and a visible solid streamed structure");
            }
            bool saved=WriteCurrentCheckpoint()&&SelectFixtureWorld(1)&&world.WorldLayoutVersion==4&&
                PrototypePlaces.Select(i=>world.Sketch.PrototypeAnchor(i)).SequenceEqual(anchors);
            Check(saved,PrototypeProof+"reopening a new slot restores the identical landmark coordinates and layout version");
        }

        IEnumerator VerifyPrototypeMap()
        {
            if(!SaveDisk.TestMode || started){Check(false,PrototypeProof+"requires clean disposable save state");yield break;}
            string dir=SaveDisk.SlotTestDirectory;SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Prototype-"+Guid.NewGuid().ToString("N"));
            try{
                foreach(int seed in new[]{781433,197319,-135709}){
                    try{PrototypeRegionProof(seed);}catch(Exception e){Check(false,PrototypeProof+"seed "+seed+" raised "+e);}
                    yield return null;
                }
                try{VerifyPrototypePlayer();}catch(Exception e){Check(false,PrototypeProof+"player fixture raised "+e);}
            }finally{if(started)BackToTitle();SaveDisk.SlotTestDirectory=dir;}
        }
    }
}
