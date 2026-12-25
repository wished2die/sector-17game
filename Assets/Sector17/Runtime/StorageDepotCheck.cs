using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        StorageDepotAccess DepotDevice(string part)=>interior==null?null:
            Array.Find(interior.Structure.GetComponentsInChildren<StorageDepotAccess>(true),x=>x.Part==part);
        bool DepotUse(Interaction action)
        {
            if(!action||!action.gameObject.activeInHierarchy)return false;
            // Do not let the QA supported-aim helper jump to the opposite side of the
            // still-solid gate. Find a physical stance wholly on the public side.
            var access=action.GetComponentInParent<StorageDepotAccess>();
            if(StorageDepotActive&&access&&access.Part=="gate"&&!StorageDepotMarked("gate"))
            {
                var look=action.transform.position;
                foreach(float radius in new[]{1.35f,1.75f,.91f,2.1f,2.5f,.66f})
                for(int direction=0;direction<12;direction++){
                    var ray=look+Quaternion.Euler(0,direction*30,0)*Vector3.forward*radius+Vector3.up*.39f;
                    if(!Physics.Raycast(ray,Vector3.down,out var h,2.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                        h.collider is CharacterController||h.normal.y<.8f||look.y-h.point.y<.055f||look.y-h.point.y>1.8f)continue;
                    var stand=h.point+Vector3.up*.065f;
                    if(!StorageDepotAllowsPoint(stand)||Physics.CheckCapsule(stand+Vector3.up*.32f,stand+Vector3.up*1.46f,.29f,1<<8,QueryTriggerInteraction.Ignore))continue;
                    if(DungeonAim(action,stand))return DungeonUse(action,stand);
                }
                return false;
            }
            return DungeonProbeAround(action,out var feet)&&StorageDepotAllowsPoint(PlayerPosition)&&DungeonUse(action,feet);
        }
        bool DepotPhysicalGate(bool open)
        {
            var a=DepotDevice("gate");if(!a||a.Gate==null||a.Gate.Open!=open)return false;
            Physics.SyncTransforms();
            var t=interior.Structure;
            bool hit=Physics.Raycast(new Ray(t.TransformPoint(new Vector3(0,1.25f,63.4f)),t.forward),
                out var solid,3.2f,1<<8,QueryTriggerInteraction.Ignore);
            return open?!hit:hit&&solid.collider.transform.IsChildOf(a.transform);
        }
        bool DepotEnter(Vector3 center,out Interaction entry)
        {
            world.LoadAround(center,true);Physics.SyncTransforms();
            entry=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.DungeonEnter&&i.Key==StorageDepotKey);
            return entry&&DepotUse(entry)&&StorageDepotActive;
        }
        IEnumerator VerifyStorageDepot()
        {
            if(!SaveDisk.TestMode||started||lan!=null){Check(false,"Storage depot requires isolated check world");yield break;}
            bool visual=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-storage-depot-visual")>=0;
            if(visual&&SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
            {Check(false,"Storage depot visual requires real graphics");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            bool oldBase=verifyNoStarterBase,oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldShop=verifyShopVersion,oldBridge=verifyBridgeStyleVersion,
                oldUrban=verifyUrbanStyleVersion,oldLayout=verifyWorldLayoutVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Storage083-"+Guid.NewGuid().ToString("N"));
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=9;verifyNoStarterBase=true;
                if(!OpenWildFixture(2,781433)){Check(false,"Storage prior actual V9 slot");yield break;}
                var oldLots=world.UrbanPlan.Buildings.ToArray();var oldStreets=world.UrbanPlan.Streets.ToArray();
                var oldLab=world.Sites.CellFor(SiteKind.Laboratory);var oldResearch=world.ResearchSites.ToArray();
                bool oldPort=world.TryFreightTerminal(out var port,out var portGate);
                bool oldPlant=world.TryReclamationSite(out var plant,out var plantGate);
                Check(oldPort&&oldPlant&&ExpandedScpWorld&&!world.TryStorageDepot(out _,out _)&&!world.HasStarterBase,
                    "Storage prior V9 actual freight/V7 plant/V8 complex and no-base; no V10 depot");
                if(!oldPort||!oldPlant)yield break;
                var oldRoutes=world.FreightWalkRoutes.Select(r=>r.ToArray()).ToArray();
                BackToTitle();verifyWorldLayoutVersion=ZoneWorld.StorageDepotLayout;
                if(!OpenWildFixture(1,781433)){Check(false,"Storage actual V10 slot");yield break;}
                Check(world.WorldLayoutVersion==10&&state.noStarterBase&&!world.HasStarterBase&&ExpandedScpWorld,
                    "Storage V10 preserves no-base survival/V8 complex");
                Check(oldStreets.SequenceEqual(world.UrbanPlan.Streets)&&SameV3Lots(oldLots,world.UrbanPlan.Buildings,true,out _)&&
                    world.TryReclamationSite(out var p,out var q)&&p==plant&&q==plantGate&&
                    world.TryFreightTerminal(out var f,out var g)&&f==port&&g==portGate&&
                    world.FreightWalkRoutes.Length==oldRoutes.Length&&oldRoutes.Select((r,i)=>r.SequenceEqual(world.FreightWalkRoutes[i])).All(b=>b)&&
                    world.Sites.CellFor(SiteKind.Laboratory)==oldLab&&oldResearch.SequenceEqual(world.ResearchSites),
                    "Storage V10 retains exact V6 roads/lots, V7 site, V8 research cells, V9 site and route tree");
                bool plan=world.TryStorageDepot(out var center,out var gate);
                Check(plan,"Storage surveyed non-overlapping footprint");if(!plan)yield break;
                Check(world.TryStorageDepot(out var c2,out var g2)&&c2==center&&g2==gate,"Storage deterministic planner");
                var rt=GetRtDestinations().FirstOrDefault(d=>d.Id=="rt_storage_depot");
                Check(rt!=null&&WorldBounds.Contains(gate,2)&&TryGetRtLanding(rt,out _,out _),"Storage stable RT actual supported exterior arrival");
                world.LoadAround(center,true);Physics.SyncTransforms();
                VerifyDepotPhysicalSupport();VerifyDepotNaturalRoutes();
                if(visual)yield return DepotVisualSurface(center);
                if(!DepotEnter(center,out var entrance)){Check(false,"Storage real vestibule F entry");yield break;}
                var original=interior;var sourceFeet=previous[previous.Count-1].Position;
                Check(interior.Structure.position.y< -55&&interior.IsStorageDepotTunnels,"Storage original dungeon transition enters connected underground instance");
                var card=DepotDevice("card");var fuse=DepotDevice("fuse");var power=DepotDevice("power");var door=DepotDevice("gate");
                Check(card&&fuse&&power&&door,"Storage all four physical access stations");if(!card||!fuse||!power||!door)yield break;
                var batteryFixtures=interior.Structure.GetComponentsInChildren<Light>(true)
                    .Where(l=>l.name.StartsWith("V10 emergency lamp ",StringComparison.Ordinal)).ToArray();
                bool actualBattery=batteryFixtures.Length==21&&batteryFixtures.All(l=>l.enabled&&l.shadows==LightShadows.Soft&&
                    ((l.type==LightType.Spot&&l.lightUnit==UnityEngine.Rendering.LightUnit.Candela&&Mathf.Abs(l.intensity-1100f)<.1f&&l.range<=8f)||
                     (l.type==LightType.Point&&l.lightUnit==UnityEngine.Rendering.LightUnit.Lumen&&Mathf.Abs(l.intensity-3500f)<.1f&&l.range<=6f))&&
                     l.transform.parent.Find("Sealed battery enclosure")&&l.transform.parent.Find("Fixture diffuser"))&&
                    batteryFixtures.Count(l=>l.type==LightType.Point)==5;
                Check(actualBattery,"Storage actual sixteen corridor, three credential and two public gate battery fixtures with independent bounded emitters");
                var publicGateLamps=batteryFixtures.Where(l=>l.name.Contains("gate-public/")).ToArray();
                var depotRoot=interior.Structure;
                Physics.SyncTransforms();
                Check(publicGateLamps.Length==2&&publicGateLamps.All(l=>{
                    var at=depotRoot.InverseTransformPoint(l.transform.position);
                    // The gate is genuinely still solid. Measure the actual unblocked
                    // ray to its public face without relying on the visual readback.
                    var face=depotRoot.TransformPoint(new Vector3(Mathf.Sign(at.x)*1.1f,1.5f,64.78f));
                    return l.type==LightType.Point&&l.lightUnit==UnityEngine.Rendering.LightUnit.Lumen&&
                        Mathf.Abs(l.intensity-3500f)<.1f&&Mathf.Abs(l.range-5.5f)<.01f&&
                        Mathf.Abs(Mathf.Abs(at.x)-2.15f)<.05f&&at.z>61f&&at.z<64.8f&&at.y>2.65f&&at.y<2.9f&&
                        Vector3.Distance(l.transform.position,face)<l.range&&
                        !Physics.Linecast(l.transform.position,face,1<<8,QueryTriggerInteraction.Ignore);
                }),"Storage actual two public-side battery lights have clear physical paths to the still-closed gate face");
                Check(power.PowerLights!=null&&power.PowerDiffusers!=null&&power.PowerLights.Length==36&&power.PowerDiffusers.Length==36&&power.PowerLights.All(l=>l&&!l.enabled&&
                    l.type==LightType.Spot&&l.lightUnit==UnityEngine.Rendering.LightUnit.Candela&&l.range<=11f&&
                    Mathf.Abs(l.intensity-(l.name.Contains("aisle-mains/")?2200f:3000f))<.1f)&&
                    power.PowerDiffusers.All(r=>r&&r.sharedMaterial==power.PowerOffMaterial),
                    "Storage all 36 physical local mains lights and their lenses are initially unpowered");
                UpdateAmbience();
                Check(Mathf.Abs(s17Lighting.CurrentDepotExposureEV-3.6f)<.06f&&Mathf.Abs(s17Lighting.CurrentExposureEV-3.6f)<.06f&&
                    float.IsNaN(StorageDepotEyeExposure(interior.Structure.TransformPoint(new Vector3(0,4f,30f))))&&
                    float.IsNaN(StorageDepotEyeExposure(interior.Structure.TransformPoint(new Vector3(22.5f,1.65f,15f))))&&
                    float.IsNaN(StorageDepotEyeExposure(interior.Structure.TransformPoint(new Vector3(10f,1.65f,23f)))),
                    "Storage actual emergency eye EV only inside real corridor and side-room bounds");
                bool denied=DepotUse(door.Use)&&DepotUse(power.Use)&&!StorageDepotMarked("power")&&DepotPhysicalGate(false);
                var t=interior.Structure;
                if(visual)yield return DepotVisualGate(original,door,false);
                var deep=t.TransformPoint(new Vector3(0,.06f,73));
                var forged=new RtDestination("rt_storage_deep_bypass","Storage deep",deep,deep,world,interior,true);
                Vector3 before=PlayerPosition;
                bool rtBlocked=!TryGetRtLanding(forged,out _,out _)&&!TryTeleportRt(forged,out _)&&
                    (PlayerPosition-before).sqrMagnitude<.01f;
                Teleport(t.TransformPoint(new Vector3(0,.06f,62)),0);
                for(int i=0;i<60;i++)controller.Move(t.forward*.13f+Vector3.down*.05f);
                Check(denied&&rtBlocked&&t.InverseTransformPoint(PlayerPosition).z<64.8f,
                    "Storage actual F, physical walk and forged RT cannot bypass locked gate");
                Teleport(t.TransformPoint(new Vector3(0,.06f,1)),0);
                bool cardRoute=WalkCampus(t,new Vector2(0,15),new Vector2(-9,15));
                if(visual&&cardRoute)yield return DepotVisualEmergency(original,card,false);
                Check(cardRoute&&DepotUse(card.Use)&&!card.Token.activeSelf,
                    "Storage actual connected corridor and F credential");
                Check(DepotUse(door.Use)&&DepotPhysicalGate(false),"Storage card alone cannot bypass local power");
                if(visual)yield return DepotVisualEmergency(original,power,true);
                Check(DepotUse(fuse.Use)&&!fuse.Token.activeSelf&&DepotUse(power.Use)&&power.PowerLights.All(l=>l&&l.enabled),
                    "Storage actual fuse and cabinet energize real underground light array");
                UpdateAmbience();
                Check(power.PowerLights!=null&&power.PowerDiffusers!=null&&power.PowerLights.Length==36&&power.PowerLights.All(l=>l&&l.enabled)&&
                    power.PowerDiffusers.All(r=>r&&r.sharedMaterial==power.PowerOnMaterial)&&batteryFixtures.All(l=>l.enabled)&&
                    s17Lighting.CurrentDepotExposureEV>=4.19f&&s17Lighting.CurrentDepotExposureEV<=5.26f&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-s17Lighting.CurrentDepotExposureEV)<.06f,
                    "Storage actual local power token energizes all mains emitters/lenses, independent battery and local powered EV");
                bool opened=DepotUse(door.Use);
                if(visual){
                    double until=Time.realtimeSinceStartupAsDouble+8;
                    while(!DepotVisualGateReady(door)&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                    Check(DepotVisualGateReady(door),"Storage visual actual normal door animation settled and collider disabled");
                }else door.Gate.Tick(1f);
                Physics.SyncTransforms();
                Check(opened&&DepotPhysicalGate(true)&&StorageDepotMarked("gate")&&TryGetRtLanding(forged,out _,out _),
                    "Storage actual card and power open physical deep gate and legal RT");
                if(visual)yield return DepotVisualGate(original,door,true);
                Teleport(t.TransformPoint(new Vector3(0,.06f,62)),0);
                Check(WalkCampus(t,new Vector2(0,70),new Vector2(0,140)),"Storage actual player walks 78m on deep corridor beyond gate");
                int rooms=0;
                foreach(float z in new[]{15f,34f,52f,84f,108f,140f})
                foreach(float x in new[]{-12.5f,12.5f})
                {
                    if(WalkCampus(t,new Vector2(0,z),new Vector2(x,z),new Vector2(0,z)))rooms++;
                }
                Check(rooms==12,"Storage all 12 actual side room apertures and connected floor traversed");
                var crate=interior.Structure.GetComponentsInChildren<Interaction>().FirstOrDefault(i=>i.Kind==ActionKind.HouseCrate&&
                    t.InverseTransformPoint(i.transform.position).z>80);
                Check(crate!=null,"Storage actual persistent deep loot crate");if(!crate)yield break;
                if(visual)yield return DepotVisualDeep(original,crate);
                bool lootOpened=LootStandingRay(crate,out var lootFeet)&&LootActivate(crate,lootFeet);
                var record=activeHouseCrate;int moved=0;string key=crate.Key;
                if(lootOpened&&record!=null)for(int i=0;i<record.counts.Length&&moved==0;i++)if(record.counts[i]>0)moved=TakeHouseStack(i);
                Check(lootOpened&&record!=null&&moved>0,"Storage actual F transfers a real deep loot stack");if(record==null||moved==0)yield break;
                var slots=(int[])record.slots.Clone();var counts=(int[])record.counts.Clone();Open(null);
                Check(WriteCurrentCheckpoint(),"Storage deep crate actual world checkpoint");
                var disk=SaveDisk.ReadSlot(1).State;
                Check(disk!=null&&new[]{"card","fuse","power","gate"}.All(k=>disk.found.Contains(DepotToken(k))),"Storage all four real flags saved to isolated slot");
                health=0;Lose();TryContinuousRespawn();float timeout=Time.unscaledTime+30;
                while(ContinuousRespawnPending&&Time.unscaledTime<timeout)yield return null;
                Check(!Indoor&&health>0&&survivalRooms.Values.Contains(original),"Storage death returns safe exterior retaining exact live room");
                if(Indoor||health<=0||!DepotEnter(center,out entrance))yield break;
                Check(ReferenceEquals(original,interior)&&!survivalRooms.Values.Contains(original)&&DepotPhysicalGate(true),
                    "Storage after death exact single cached room consumed; open gate intact");
                sourceFeet=previous[previous.Count-1].Position;
                var exit=interior.Structure.GetComponentsInChildren<Interaction>().FirstOrDefault(i=>i.Kind==ActionKind.Exit&&i.Key==StorageDepotKey+"/exit");
                Check(exit&&DepotUse(exit)&&!Indoor&&(PlayerPosition-sourceFeet).sqrMagnitude<1f,"Storage actual exit F returns same exterior anchor");
                UpdateAmbience();
                Check(float.IsNaN(s17Lighting.CurrentDepotExposureEV)&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-s17Lighting.CurrentUnadaptedDepotEV)<.06f,
                    "Storage real F exit restores current outdoor eye exposure; no V10 adaptation outside");
                if(Indoor||!DepotEnter(center,out entrance))yield break;
                card=DepotDevice("card");fuse=DepotDevice("fuse");
                var stored=state.houseCrates.Find(r=>r.key==key);
                Check(DepotPhysicalGate(true)&&card&&fuse&&!card.Token.activeSelf&&!fuse.Token.activeSelf&&stored!=null&&
                    stored.slots.SequenceEqual(slots)&&stored.counts.SequenceEqual(counts),
                    "Storage regenerated room restores physical gate/tokens and exact changed loot");
                BackToTitle();
                Check(SelectWorldSlot(1)&&world.WorldLayoutVersion==10&&state.noStarterBase&&!world.HasStarterBase,"Storage true V10 slot reload retains no-base");
                if(!started||world==null||!DepotEnter(center,out entrance))yield break;
                stored=state.houseCrates.Find(r=>r.key==key);
                Check(world.TryStorageDepot(out var after,out var afterGate)&&after==center&&afterGate==gate&&
                    DepotPhysicalGate(true)&&stored!=null&&stored.slots.SequenceEqual(slots)&&stored.counts.SequenceEqual(counts),
                    "Storage true reload retains site, gate and actual changed loot");
                BackToTitle();
                Check(SelectWorldSlot(2)&&world.WorldLayoutVersion==9&&!world.TryStorageDepot(out _,out _)&&
                    world.TryFreightTerminal(out var oldAgain,out var oldGateAgain)&&oldAgain==port&&oldGateAgain==portGate,
                    "Storage cannot migrate previous V9 save or freight site");
                BackToTitle();verifyWorldLayoutVersion=ZoneWorld.StorageDepotLayout;verifyNoStarterBase=true;
                foreach(int probeSeed in new[]{17,30579,42}){
                    bool ok=Begin(probeSeed,RandomRole(),true,true);
                    Check(ok&&world.TryStorageDepot(out var s,out var a)&&WorldBounds.Contains(s,70)&&WorldBounds.Contains(a,2),
                        "Storage deterministic additional seed "+probeSeed);
                    if(started)BackToTitle();yield return null;
                }
            }
            finally
            {
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;verifyNoStarterBase=oldBase;verifySketchWorld=oldSketch;
                verifyTerrainVersion=oldTerrain;verifyShopVersion=oldShop;verifyBridgeStyleVersion=oldBridge;verifyUrbanStyleVersion=oldUrban;verifyWorldLayoutVersion=oldLayout;
            }
        }
        // Actual CharacterController follows each verified natural route from the common
        // approach, over physical terrain and finally onto the corresponding real ramp/deck.
        // No teleport between waypoints, no replacing collisions or using analytic heights
        // as proof. Streaming is explicitly requested only when route moves >36m.
        void VerifyDepotNaturalRoutes()
        {
            var routes=world.DepotWalkRoutes;
            if(routes==null||routes.Length!=5){Check(false,"Depot natural five route tree absent");return;}
            int walked=0,nodes=0,ramps=0;
            bool Ground(Vector2 at,out Vector3 feet)
            {
                feet=default;
                float y=world.Height(at.x,at.y);
                if(!Physics.Raycast(new Vector3(at.x,y+1.35f,at.y),Vector3.down,out var h,3.2f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||h.normal.y<.71f||
                    !h.collider.GetComponent<BenchGround>())return false;
                feet=h.point+Vector3.up*.075f;return true;
            }
            bool Walk(Vector2 target)
            {
                for(int i=0;i<120;i++){
                    var delta=new Vector3(target.x-PlayerPosition.x,0,target.y-PlayerPosition.z);
                    if(delta.sqrMagnitude<.035f)return true;
                    controller.Move(delta.normalized*.13f+Vector3.down*.055f);
                }
                return new Vector2(PlayerPosition.x-target.x,PlayerPosition.z-target.y).sqrMagnitude<.09f;
            }
            for(int r=0;r<routes.Length;r++)
            {
                var path=routes[r];if(path==null||path.Length==0)continue;
                var loaded=path[0];
                world.LoadAround(new Vector3(loaded.x,0,loaded.y),true);Physics.SyncTransforms();
                if(!Ground(loaded,out var start))continue;
                Teleport(start,0);bool ok=true;
                foreach(var p in path){
                    if((p-loaded).sqrMagnitude>36*36){
                        world.LoadAround(new Vector3(p.x,0,p.y),true);Physics.SyncTransforms();loaded=p;
                    }
                    if(!Ground(p,out var feet)||!Walk(p)||Mathf.Abs(PlayerPosition.y-feet.y)>.48f){ok=false;break;}
                    nodes++;
                }
                if(!ok)continue;walked++;
                var end=path[path.Length-1];
                world.LoadAround(new Vector3(end.x,0,end.y),true);Physics.SyncTransforms();
                var parcel=generated.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="rt_storage_depot_"+r);
                if(!parcel)continue;
                var ramp=parcel.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==parcel&&
                    Mathf.Abs(c.transform.localScale.x-6)<.01f&&Mathf.Abs(c.transform.localScale.y-.28f)<.01f);
                if(!ramp)continue;
                var far=parcel.TransformPoint(new Vector3(ramp.transform.localPosition.x,.06f,-16));
                if(Walk(new Vector2(far.x,far.z))&&Mathf.Abs(PlayerPosition.y-far.y)<.45f)ramps++;
            }
            Check(walked==5&&nodes>=5&&ramps==5,$"Depot five actual inter-parcel routes and ramps via CharacterController: routes {walked}, nodes {nodes}, ramps {ramps}");
        }
        // Independent of the coarse planner: actual streamed terrain collider and slab/ramp collider.
        void VerifyDepotPhysicalSupport()
        {
            int vertices=0,slabRays=0,rampRays=0,verified=0;bool geometry=true,slabSupport=true,rampSupport=true;
            float intrusion=float.NegativeInfinity,rampIntrusion=float.NegativeInfinity,lip=0;
            for(int n=0;n<5;n++){
                if(!world.DepotSupportParcel(n,out var center,out float rampX)){geometry=false;Debug.Log($"Depot support parcel {n} absent from deterministic plan");continue;}
                // Explicitly stream/reacquire every physical parcel, rather
                // than rely on any previously loaded transforms or camera culling.
                world.LoadAround(center,true);Physics.SyncTransforms();
                var parcel=generated.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="rt_storage_depot_"+n);
                var tag=parcel?parcel.parent.GetComponentInChildren<BenchGround>(true):null;
                var terrain=tag?tag.GetComponent<MeshCollider>():null;
                var slab=parcel?parcel.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==parcel&&
                    Mathf.Abs(c.transform.localScale.x-39.8f)<.01f&&Mathf.Abs(c.transform.localScale.z-37)<.01f):null;
                var ramp=parcel?parcel.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==parcel&&
                    Mathf.Abs(c.transform.localScale.x-6)<.01f&&Mathf.Abs(c.transform.localScale.y-.28f)<.01f):null;
                bool present=terrain&&terrain.sharedMesh&&slab&&ramp&&terrain.enabled&&slab.enabled&&ramp.enabled&&
                    Mathf.Abs(ramp.transform.localPosition.x-rampX)<.01f;
                Debug.Log($"Depot support parcel={n} center={center} plannedRampX={rampX:F2} parcel={parcel!=null} groundTag={tag!=null} mesh={terrain!=null&&terrain.sharedMesh!=null} terrainEnabled={terrain!=null&&terrain.enabled} slab={slab!=null} slabEnabled={slab!=null&&slab.enabled} ramp={ramp!=null} rampEnabled={ramp!=null&&ramp.enabled} actualRampX={(ramp?ramp.transform.localPosition.x:float.NaN):F2}");
                geometry&=present;if(!present){slabSupport=false;rampSupport=false;continue;}verified++;
                int firstSlab=slabRays,firstRamp=rampRays,missSlab=0,missRamp=0;
                var b=slab.bounds;
                foreach(var local in terrain.sharedMesh.vertices){
                    var q=terrain.transform.TransformPoint(local);vertices++;
                    if(q.x>=b.min.x&&q.x<=b.max.x&&q.z>=b.min.z&&q.z<=b.max.z)intrusion=Mathf.Max(intrusion,q.y-b.max.y);
                }
                for(float x=b.min.x+.3f;x<b.max.x;x+=1.5f)
                for(float z=b.min.z+.3f;z<b.max.z;z+=1.5f){
                    var ray=new Ray(new Vector3(x,b.max.y+5,z),Vector3.down);
                    bool g=terrain.Raycast(ray,out var ground,10),f=slab.Raycast(ray,out var floor,10);
                    slabRays++;slabSupport&=g&&f;if(!(g&&f))missSlab++;if(g&&f)intrusion=Mathf.Max(intrusion,ground.point.y-floor.point.y);
                }
                for(int i=-3;i<=3;i++)for(int k=0;k<=8;k++){
                    var q=ramp.transform.TransformPoint(new Vector3(i*.157f,.5f,Mathf.Lerp(-.49f,.49f,k*.125f)));
                    var ray=new Ray(q+Vector3.up*3,Vector3.down);
                    bool g=terrain.Raycast(ray,out var ground,8),r=ramp.Raycast(ray,out var top,8);
                    rampRays++;rampSupport&=g&&r;if(!g||!r){missRamp++;Debug.Log($"Depot support missing ramp ray parcel={n} lane={i} sample={k} ground={g} top={r} point={q}");continue;}
                    rampIntrusion=Mathf.Max(rampIntrusion,ground.point.y-top.point.y);
                    if(k==0)lip=Mathf.Max(lip,Mathf.Abs(ground.point.y-top.point.y));
                    if(k==8)lip=Mathf.Max(lip,Mathf.Abs(b.max.y-top.point.y));
                }
                Debug.Log($"Depot support parcel={n} slab rays={slabRays-firstSlab} misses={missSlab} ramp rays={rampRays-firstRamp} misses={missRamp}");
            }
            Check(geometry&&verified==5&&vertices>1000&&slabRays>500&&rampRays==315,
                $"Depot support five actual terrain meshes/slabs/ramps: vertices {vertices}, slab rays {slabRays}, ramp rays {rampRays}");
            Check(slabSupport&&intrusion<=.025f,$"Depot actual slab no terrain penetration: {intrusion:F3}m");
            Check(rampSupport&&rampIntrusion<=.16f&&lip<=.38f,$"Depot actual ramp support intrusion {rampIntrusion:F3}m, lip {lip:F3}m");
        }
    }
}
