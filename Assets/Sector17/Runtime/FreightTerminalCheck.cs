using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyFreightTerminal()
        {
            if(!SaveDisk.TestMode||started||lan!=null){Check(false,"Freight requires disposable world");yield break;}
            bool visual=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-freight-terminal-visual")>=0;
            if(visual&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {Check(false,"Freight visual requires real graphics");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            bool oldBase=verifyNoStarterBase,oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldShop=verifyShopVersion,oldBridge=verifyBridgeStyleVersion,
                oldUrban=verifyUrbanStyleVersion,oldLayout=verifyWorldLayoutVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Freight082-"+Guid.NewGuid().ToString("N"));
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=8;verifyNoStarterBase=true;
                if(!OpenWildFixture(2,781433)){Check(false,"Freight prior V8 actual slot");yield break;}
                var oldLots=world.UrbanPlan.Buildings.ToArray();var oldStreets=world.UrbanPlan.Streets.ToArray();
                var oldLab=world.Sites.CellFor(SiteKind.Laboratory);var oldResearch=world.ResearchSites.ToArray();
                bool prior=world.TryReclamationSite(out var oldReclaim,out var oldGate);
                Check(prior&&ExpandedScpWorld&&!world.TryFreightTerminal(out _,out _)&&!world.HasStarterBase,
                    "Freight prior V8 retains V7 plant, B2 layout and no-base; no V9 freight");
                BackToTitle();verifyWorldLayoutVersion=ZoneWorld.FreightTerminalLayout;
                if(!OpenWildFixture(1,781433)){Check(false,"Freight actual V9 slot");yield break;}
                Check(world.WorldLayoutVersion==9&&state.noStarterBase&&!world.HasStarterBase&&ExpandedScpWorld,
                    "Freight V9 preserves continuous survival and V8 complex layout");
                Check(oldStreets.SequenceEqual(world.UrbanPlan.Streets)&&SameV3Lots(oldLots,world.UrbanPlan.Buildings,true,out _)&&
                    world.TryReclamationSite(out var newReclaim,out var newGate)&&newReclaim==oldReclaim&&newGate==oldGate&&
                    world.Sites.CellFor(SiteKind.Laboratory)==oldLab&&oldResearch.SequenceEqual(world.ResearchSites),
                    "Freight V9 preserves exact V6 roads/lots, V7 reservation and earlier research parcel");
                var bank=Resources.Load<FreightTerminalAssets>("Sector17/FreightTerminalAssets");
                Check(bank&&bank.Barrel&&bank.Crate&&bank.Barrier&&bank.Fence&&bank.Jerrycan,"Freight all five licensed imported prefabs resolved");
                if(!bank)yield break;
                bool plan=world.TryFreightTerminal(out var center,out var gate);
                Check(plan,"Freight compatible seeded footprint surveyed");
                if(!plan)yield break;
                Check(world.TryFreightTerminal(out var again,out var gateAgain)&&again==center&&gateAgain==gate,"Freight deterministic same-seed plan");
                var rt=GetRtDestinations().FirstOrDefault(d=>d.Id=="rt_freight_port");
                Check(rt!=null&&WorldBounds.Contains(gate,2)&&TryGetRtLanding(rt,out _,out _),"Freight RT stable, actual supported exterior arrival");
                world.LoadAround(center,true);Physics.SyncTransforms();
                var parcels=generated.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("rt_freight_port_",StringComparison.Ordinal)).ToArray();
                VerifyFreightPhysicalSupport();
                VerifyFreightNaturalRoutes();
                world.LoadAround(center,true);Physics.SyncTransforms();
                var cargo=generated.GetComponentsInChildren<Transform>().Where(t=>t.name=="rt_freight_container_open").ToArray();
                Check(cargo.Length==16&&cargo.All(c=>c.GetComponentsInChildren<Interaction>().Any(i=>i.Kind==ActionKind.HouseCrate)),
                    "Freight 16 actual hollow cargo interiors with persistent loot");
                if(cargo.Length!=16)yield break;
                var cargoLights=new System.Collections.Generic.List<Light>(16);int genuineFixtures=0;
                foreach(var c in cargo)
                {
                    var all=c.GetComponentsInChildren<Light>(true);
                    if(all.Length!=1)continue;
                    var l=all[0];cargoLights.Add(l);
                    var fixture=l.transform.parent;
                    var at=c.InverseTransformPoint(l.transform.position);
                    if(l.enabled&&l.type==LightType.Point&&l.lightUnit==UnityEngine.Rendering.LightUnit.Lumen&&
                        Mathf.Abs(l.intensity-2000f)<.1f&&Mathf.Abs(l.range-4f)<.01f&&l.shadows==LightShadows.Soft&&
                        at.y>1.8f&&at.y<2.486f&&at.z+FreightCargoShell.Length*.5f>l.range&&
                        fixture.name=="Freight cargo battery fixture"&&fixture.Find("Mounted battery pack")&&fixture.Find("Utility lamp diffuser")&&
                        fixture.GetComponentsInChildren<Collider>(true).All(hit=>!hit.enabled))genuineFixtures++;
                }
                Check(cargoLights.Count==16&&genuineFixtures==16,
                    "Freight sixteen actual attached 2000-lumen battery utility lamps, shielded rear range, visible diffuser and no new collision");
                if(visual)yield return VerifyFreightVisuals(center,cargo);
                int shells=0,walked=0;
                foreach(var c in cargo)
                {
                    var shell=c.GetComponent<MeshFilter>();var colliders=c.GetComponents<BoxCollider>();
                    if(shell&&shell.sharedMesh.vertexCount>500&&shell.sharedMesh.subMeshCount==3&&colliders.Length==5)shells++;
                    Teleport(c.TransformPoint(new Vector3(0,.15f,-4f)),c.eulerAngles.y);
                    if(WalkCampus(c,new Vector2(0,-2.8f),new Vector2(0,0),new Vector2(0,1.3f)))walked++;
                }
                Check(shells==16&&walked==16,"Freight all 16 corrugated shell meshes and real open cargo walk routes");
                var first=cargo[0].GetComponentsInChildren<Interaction>().FirstOrDefault(i=>i.Kind==ActionKind.HouseCrate);
                if(!first){Check(false,"Freight actual cargo crate");yield break;}
                bool opened=LootStandingRay(first,out var feet)&&LootActivate(first,feet);
                var record=activeHouseCrate;int moved=0;string key=first.Key;
                if(opened&&record!=null)for(int i=0;i<record.counts.Length&&moved==0;i++)if(record.counts[i]>0)moved=TakeHouseStack(i);
                Check(opened&&record!=null&&moved>0,"Freight actual supported F crate transfers real inventory stack");
                if(record==null||moved<=0)yield break;
                var slots=(int[])record.slots.Clone();var counts=(int[])record.counts.Clone();Open(null);
                Check(WriteCurrentCheckpoint(),"Freight crate inventory checkpoint persisted");
                var retiredCargoEye=cargo[0].TransformPoint(new Vector3(0,1.65f,0));
                world.LoadAround(world.Base,true);Teleport(world.Base,0);yield return null;
                Check(cargo.All(c=>!c),"Freight generated containers and shared mesh leases retire with old chunks");
                Check(cargoLights.Count==16&&cargoLights.All(l=>!l),"Freight actual sixteen battery emitters retire with streamed cargo roots");
                Check(world.FreightCargoExposureWeight(retiredCargoEye)==0f&&world.FreightCargoEyeRootCount==0,
                    "Freight streamed-out destroyed cargo roots no longer own exposure or retain stale registrations");
                world.LoadAround(center,true);Physics.SyncTransforms();
                var restored=generated.GetComponentsInChildren<Interaction>().FirstOrDefault(i=>i.Key==key);
                var stored=state.houseCrates.Find(r=>r.key==key);
                Check(restored!=null&&stored!=null&&stored.slots.SequenceEqual(slots)&&stored.counts.SequenceEqual(counts),
                    "Freight regenerated crate retains transferred stack, no duplicates");
                BackToTitle();
                Check(SelectWorldSlot(1)&&world.WorldLayoutVersion==9&&state.noStarterBase&&!world.HasStarterBase,
                    "Freight actual slot reload retains V9 and no-base");
                if(!started||world==null)yield break;
                stored=state.houseCrates.Find(r=>r.key==key);
                Check(world.TryFreightTerminal(out var after,out var afterGate)&&after==center&&afterGate==gate&&stored!=null&&
                    stored.slots.SequenceEqual(slots)&&stored.counts.SequenceEqual(counts),
                    "Freight true reload retains exact planned site and actual transferred crate state");
                BackToTitle();
                Check(SelectWorldSlot(2)&&world.WorldLayoutVersion==8&&ExpandedScpWorld&&!world.TryFreightTerminal(out _,out _)&&
                    world.TryReclamationSite(out var oldAgain,out var oldGateAgain)&&oldAgain==oldReclaim&&oldGateAgain==oldGate,
                    "Freight cannot migrate previous V8 save or V7 plant");
                BackToTitle();verifyWorldLayoutVersion=ZoneWorld.FreightTerminalLayout;verifyNoStarterBase=true;
                foreach(int probeSeed in new[]{17,30579,42}){
                    bool ok=Begin(probeSeed,RandomRole(),true,true);
                    Check(ok&&world.TryFreightTerminal(out var p,out var q)&&WorldBounds.Contains(p,100)&&WorldBounds.Contains(q,2),
                        "Freight deterministic additional seed "+probeSeed);
                    if(started)BackToTitle();yield return null;
                }
            }
            finally
            {
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;verifyNoStarterBase=oldBase;verifySketchWorld=oldSketch;
                verifyTerrainVersion=oldTerrain;verifyShopVersion=oldShop;verifyBridgeStyleVersion=oldBridge;verifyUrbanStyleVersion=oldUrban;verifyWorldLayoutVersion=oldLayout;
            }
        }
        // Optional isolated QA only. No replacement materials, lights, geometry, projection
        // or exposure: use the actual Expedition eye, physical support and ordinary daylight.
        bool FreightVisualStand(Transform owner,Vector3 probe,float reach,out Vector3 feet)
        {
            feet=default;
            if(!owner||!Physics.Raycast(probe,Vector3.down,out var h,reach,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                !h.collider.transform.IsChildOf(owner)||h.normal.y<.8f||
                h.collider is CharacterController||h.collider.attachedRigidbody!=null)return false;
            feet=h.point+Vector3.up*.075f;
            return !Physics.CheckCapsule(feet+Vector3.up*.34f,feet+Vector3.up*1.42f,.31f,1<<8,QueryTriggerInteraction.Ignore);
        }
        IEnumerator FreightVisualFrame(string name,Transform owner,Vector3 probe,float reach,Vector3 aim)
        {
            var oldFeet=PlayerPosition;float oldYaw=yaw,oldPitch=pitch,oldClock=clock;
            int oldMask=eye.cullingMask,weather=weatherOverride;
            bool oldCapture=captureWeaponPose;Texture2D image=null;
            try{
                captureWeaponPose=true;eye.cullingMask=oldMask&~(1<<11);noticeUntil=0;
                Physics.SyncTransforms();
                bool supported=FreightVisualStand(owner,probe,reach,out var feet);
                Check(supported,"Freight visual "+name+": real collider floor and clear standing capsule");
                if(!supported)yield break;
                Teleport(feet,0);ReclamationLook(aim);
                clock=ShiftLength*.36f;weatherOverride=0;UpdateAmbience();
                bool actual=controller.enabled&&location==Location.Zone&&Vector3.Distance(feet,PlayerPosition)<.20f&&
                    Vector3.Dot(eye.transform.forward,(aim-eye.transform.position).normalized)>.995f;
                Check(actual,"Freight visual "+name+": real supported exterior gameplay eye and correct aim");
                if(!actual)yield break;
                bool inCargo=name=="082-freight-cargo-interior";
                float cargoWeight=world.FreightCargoExposureWeight(eye.transform.position);
                bool localOptics=inCargo?
                    cargoWeight>.99f&&s17Lighting.CurrentCargoExposureWeight>.99f&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-HdrpWorldLighting.FreightCargoEV)<.06f&&
                    Mathf.Abs(s17Lighting.CurrentSunShadowDimmer-1f)<.01f&&s17Lighting.CurrentFogMeanFreePath>3990f:
                    cargoWeight==0f&&s17Lighting.CurrentCargoExposureWeight==0f&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-s17Lighting.CurrentUnadaptedCargoEV)<.06f&&
                    Mathf.Abs(s17Lighting.CurrentSunShadowDimmer-.89f)<.01f&&
                    Mathf.Abs(s17Lighting.CurrentFogMeanFreePath-s17Lighting.CurrentUnsealedFogMeanFreePath)<.06f;
                Check(localOptics,"Freight visual "+name+": actual cargo-only eye adaptation, physical full shadows/dry air inside and exact outside optics");
                string png=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"Clean-views",name+".png");
                var startedUtc=DateTime.UtcNow;
                yield return SaveSettledCleanView(name);
                image=new Texture2D(2,2,TextureFormat.RGB24,false);
                bool decoded=File.Exists(png)&&File.GetLastWriteTimeUtc(png)>=startedUtc.AddSeconds(-1)&&
                    ImageConversion.LoadImage(image,File.ReadAllBytes(png),false)&&image.width==1440&&image.height==810;
                if(!decoded){Check(false,"Freight visual "+name+": fresh actual captured PNG unreadable");yield break;}
                var px=image.GetPixels32();var rank=new int[256];int n=0,readable=0,white=0,pink=0;double sum=0;
                // Same actual 8-bit central ROI thresholds as V8, do not relax for interiors.
                for(int yy=40;yy<770;yy+=8)for(int xx=72;xx<1368;xx+=8){
                    var c=px[yy*1440+xx];int l=(54*c.r+183*c.g+19*c.b)/256;
                    rank[l]++;sum+=l;n++;if(l>=12)readable++;
                    if(c.r>=250&&c.g>=250&&c.b>=250)white++;
                    if(c.r>=225&&c.b>=225&&c.g<=25)pink++;
                }
                int p90=0,count=0;for(int i=0;i<256;i++){count+=rank[i];if(count>=n*.9f){p90=i;break;}}
                double mean=sum/Math.Max(1,n);
                Debug.Log($"Freight actual PNG {name} ROI n={n} mean={mean:F2} p90={p90} readable={readable}/{n} near-white={white}/{n} error-magenta={pink}/{n} gameplayEV={s17Lighting.CurrentExposureEV:F2}");
                Check(n>0&&mean>=8&&p90>=20&&readable>=n*.12f&&white<=n*.15f&&pink<=Math.Max(2,n/1000),
                    "Freight visual "+name+": daylight HDRP readable without broad black/white clipping or error-magenta");
            }finally{
                if(image)Destroy(image);eye.cullingMask=oldMask;
                Teleport(oldFeet,oldYaw);pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                Physics.SyncTransforms();weatherOverride=weather;clock=oldClock;captureWeaponPose=oldCapture;UpdateAmbience();
            }
        }
        IEnumerator VerifyFreightVisuals(Vector3 center,Transform[] cargo)
        {
            var lots=generated.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("rt_freight_port_",StringComparison.Ordinal)).ToArray();
            Transform Parcel(int n)=>lots.FirstOrDefault(t=>t.name=="rt_freight_port_"+n);
            var dock=Parcel(0);var office=Parcel(1);var container= cargo.FirstOrDefault(t=>t.parent==Parcel(2)&&t.localPosition.z<0&&t.localPosition.x<0);
            Check(lots.Length==6&&dock&&office&&container,"Freight visual: six real parcels, dock, office and chosen cargo present");
            if(lots.Length!=6||!dock||!office||!container)yield break;
            // Use authored roof-access markers, not an assumed height/undamaged east
            // roof. Every shown camera is a real supported standing location. A line
            // ending at actual gantry geometry must be allowed to hit THAT geometry:
            // a ray hitting any other solid before it still rejects the candidate.
            var gantry=dock.GetComponentsInChildren<BoxCollider>().FirstOrDefault(c=>c.enabled&&!c.isTrigger&&
                c.bounds.size.x>20f&&c.bounds.center.y>dock.position.y+7f&&c.bounds.size.z<2f);
            var roofs=cargo.Select(c=>c.GetComponents<BoxCollider>().FirstOrDefault(h=>h.enabled&&!h.isTrigger&&
                h.center.y>2.45f&&h.size.y<.2f)).Where(c=>c).ToArray();
            Transform overviewOwner=null;Vector3 overview=default,overviewLook=default;
            float best=float.NegativeInfinity;int tested=0,supportedCount=0,gantrySight=0,cargoSight=0,bestVisible=0,markers=0;
            bool Sees(Vector3 from,Collider feature){
                if(!feature)return false;
                Vector3 v=feature.bounds.center-from;
                return Physics.Raycast(from,v.normalized,out var hit,v.magnitude+.3f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider==feature;
            }
            foreach(var owner in new[]{office,Parcel(4)}){
                if(!owner)continue;
                var roofMarker=owner.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="Roof access | headhouse");
                if(!roofMarker)continue;markers++;
                // 5-ray support footprint rejects a narrow edge, broken stair, parapet
                // or a lucky point on a collider. Roof marker gives the real walking level.
                for(float x=-13;x<=13;x+=1.25f)for(float z=-12;z<=12;z+=1.25f){
                    tested++;
                    var p=new Vector3(owner.position.x+x,roofMarker.position.y+2.35f,owner.position.z+z);
                    if(!FreightVisualStand(owner,p,3.2f,out var standing)||
                        Mathf.Abs(standing.y-roofMarker.position.y)>.48f||standing.y<owner.position.y+5.25f)continue;
                    bool footprint=true;
                    foreach(var offset in new[]{new Vector3(.26f,0,0),new Vector3(-.26f,0,0),new Vector3(0,0,.26f),new Vector3(0,0,-.26f)}){
                        var sample=standing+offset+Vector3.up*.45f;
                        if(!Physics.Raycast(sample,Vector3.down,out var h,.9f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                            !h.collider.transform.IsChildOf(owner)||h.normal.y<.8f||
                            Mathf.Abs(h.point.y-(standing.y-.075f))>.12f){footprint=false;break;}
                    }
                    if(!footprint)continue;supportedCount++;
                    var from=standing+Vector3.up*eye.transform.localPosition.y;
                    if(!Sees(from,gantry))continue;gantrySight++;
                    var visible=roofs.Where(c=>Sees(from,c)).ToArray();
                    if(visible.Length==0)continue;cargoSight++;
                    // Keep both a real gantry and at least one real corrugated cargo in
                    // the normal camera FOV. No camera FOV/position overrides.
                    var far=visible.OrderByDescending(c=>Vector3.Distance(c.bounds.center,gantry.bounds.center)).First();
                    var dir=((gantry.bounds.center-from).normalized+(far.bounds.center-from).normalized).normalized;
                    float angle=eye.fieldOfView*.43f;
                    if(Vector3.Angle(dir,gantry.bounds.center-from)>angle||Vector3.Angle(dir,far.bounds.center-from)>angle)continue;
                    int inFrame=visible.Count(c=>Vector3.Angle(dir,c.bounds.center-from)<=angle);
                    float score=inFrame*100+standing.y+.02f*Vector3.Distance(far.bounds.center,gantry.bounds.center);
                    if(score>best){
                        best=score;bestVisible=inFrame;overviewOwner=owner;overview=standing+Vector3.up*.4f;
                        overviewLook=from+dir*40;
                    }
                }
            }
            bool roof=overviewOwner&&bestVisible>0;
            Debug.Log($"Freight overview actual geometry markers={markers} probes={tested} footprint={supportedCount} gantrySight={gantrySight} cargoSight={cargoSight} inFrame={bestVisible} owner={(overviewOwner?overviewOwner.name:"none")} feetProbe={overview} look={overviewLook}");
            Check(roof,"Freight visual: elevated real roof support with direct gantry and cargo collider sight in normal camera FOV");
            if(roof)yield return FreightVisualFrame("082-freight-overview",overviewOwner,overview,1f,overviewLook);
            // The authored cargo leaves stand open; prove they are independently solid,
            // not a painted texture. This is not a claim that the static leaves can toggle.
            var leaves=container.GetComponentsInChildren<BoxCollider>().Where(c=>c.transform.parent==container&&c.transform!=container).ToArray();
            bool opening=!Physics.Raycast(container.TransformPoint(new Vector3(0,1.3f,-4.2f)),container.forward,3.5f,1<<8,QueryTriggerInteraction.Ignore);
            int solid=0;
            foreach(var leaf in leaves){
                var normal=leaf.transform.forward;var c=leaf.transform.TransformPoint(leaf.center);
                if(leaf.enabled&&Physics.Raycast(c+normal*.6f,-normal,out var hit,1.2f,1<<8,QueryTriggerInteraction.Ignore)&&hit.collider==leaf)solid++;
            }
            Check(leaves.Length==2&&solid==2&&opening,"Freight visual: two actual solid open leaves and unobstructed central aperture");
            yield return FreightVisualFrame("082-freight-cargo-door",container.parent,
                container.TransformPoint(new Vector3(0,1.0f,-6.2f)),2.0f,container.TransformPoint(new Vector3(0,1.35f,.2f)));
            yield return FreightVisualFrame("082-freight-cargo-interior",container,
                container.TransformPoint(new Vector3(0,1f,-1.7f)),1.5f,container.TransformPoint(new Vector3(.35f,1.25f,2.4f)));
            // Real same-time walking exit through the existing open leaf aperture,
            // not a jump or sky/exposure manipulation by the capture helper.
            var oldCargoFeet=PlayerPosition;float oldCargoYaw=yaw,oldCargoPitch=pitch,oldCargoClock=clock;int oldCargoWeather=weatherOverride;
            try
            {
                bool supported=FreightVisualStand(container,container.TransformPoint(new Vector3(0,1f,-1.7f)),1.5f,out var cargoFeet);
                Check(supported&&world.FreightCargoEyeRootCount==16&&
                    world.FreightCargoExposureWeight(container.TransformPoint(new Vector3(0,3f,0)))==0f&&
                    world.FreightCargoExposureWeight(container.TransformPoint(new Vector3(1.3f,1.65f,0)))==0f&&
                    world.FreightCargoExposureWeight(container.TransformPoint(new Vector3(0,1.65f,3.2f)))==0f,
                    "Freight actual sixteen eye cavity roots, no effect on roof/side/rear outside physical walls");
                if(supported)
                {
                    Teleport(cargoFeet,container.eulerAngles.y);clock=ShiftLength*.36f;weatherOverride=0;UpdateAmbience();
                    float exteriorEV=s17Lighting.CurrentUnadaptedCargoEV,exteriorFog=s17Lighting.CurrentUnsealedFogMeanFreePath;
                    bool adapted=s17Lighting.CurrentCargoExposureWeight>.99f&&Mathf.Abs(s17Lighting.CurrentExposureEV-HdrpWorldLighting.FreightCargoEV)<.06f;
                    bool walked=WalkCampus(container,new Vector2(0,-2.8f),new Vector2(0,-4f),new Vector2(0,-6.2f));
                    UpdateAmbience();bool exited=container.InverseTransformPoint(PlayerPosition).z< -4f&&world.FreightCargoExposureWeight(eye.transform.position)==0f;
                    Check(adapted&&walked&&exited&&s17Lighting.CurrentCargoExposureWeight==0f&&
                        Mathf.Abs(s17Lighting.CurrentExposureEV-exteriorEV)<.06f&&
                        Mathf.Abs(s17Lighting.CurrentSunShadowDimmer-.89f)<.01f&&Mathf.Abs(s17Lighting.CurrentMoonShadowDimmer-.93f)<.01f&&
                        Mathf.Abs(s17Lighting.CurrentFogMeanFreePath-exteriorFog)<.06f,
                        "Freight real walked container exit restores same-time outdoor exposure, shadows and fog");
                }
            }
            finally
            {
                Teleport(oldCargoFeet,oldCargoYaw);pitch=oldCargoPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                clock=oldCargoClock;weatherOverride=oldCargoWeather;Physics.SyncTransforms();UpdateAmbience();
            }
            // Camera at the real office entrance/loot standing position rather than arbitrary
            // coordinates through a seeded generated wall. Ground-floor crate must be present.
            var officeLoot=office.GetComponentsInChildren<Interaction>().Where(i=>i.Kind==ActionKind.HouseCrate).OrderBy(i=>i.transform.position.y).FirstOrDefault();
            Vector3 officeFeet=default;
            bool officeStand=officeLoot&&LootStandingRay(officeLoot,out officeFeet)&&FreightVisualStand(office,officeFeet+Vector3.up*.5f,1.2f,out _);
            Check(officeStand,"Freight visual: generated office crate has real supported normal F ray in the office parcel");
            if(officeStand)yield return FreightVisualFrame("082-freight-office",office,officeFeet+Vector3.up*.5f,1.2f,
                Vector3.Lerp(officeLoot.transform.position,officeLoot.transform.position+Vector3.up*2f,.4f));
            yield return FreightVisualFrame("082-freight-dock",dock,dock.TransformPoint(new Vector3(0,1f,-8.5f)),2f,
                dock.TransformPoint(new Vector3(0,4.2f,4)));
        }
        // Actual CharacterController follows each verified natural route from the common
        // approach, over physical terrain and finally onto the corresponding real ramp/deck.
        // No teleport between waypoints, no replacing collisions or using analytic heights
        // as proof. Streaming is explicitly requested only when route moves >36m.
        void VerifyFreightNaturalRoutes()
        {
            var routes=world.FreightWalkRoutes;
            if(routes==null||routes.Length!=6){Check(false,"Freight natural six route tree absent");return;}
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
                var parcel=generated.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="rt_freight_port_"+r);
                if(!parcel)continue;
                var ramp=parcel.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==parcel&&
                    Mathf.Abs(c.transform.localScale.x-7)<.01f&&Mathf.Abs(c.transform.localScale.y-.28f)<.01f);
                if(!ramp)continue;
                var far=parcel.TransformPoint(new Vector3(ramp.transform.localPosition.x,.06f,-16));
                if(Walk(new Vector2(far.x,far.z))&&Mathf.Abs(PlayerPosition.y-far.y)<.45f)ramps++;
            }
            Check(walked==6&&nodes>=6&&ramps==6,$"Freight six actual inter-parcel routes and ramps via CharacterController: routes {walked}, nodes {nodes}, ramps {ramps}");
        }
        // Independent of the coarse planner: actual streamed terrain collider and slab/ramp collider.
        void VerifyFreightPhysicalSupport()
        {
            int vertices=0,slabRays=0,rampRays=0,verified=0;bool geometry=true,slabSupport=true,rampSupport=true;
            float intrusion=float.NegativeInfinity,rampIntrusion=float.NegativeInfinity,lip=0;
            for(int n=0;n<6;n++){
                if(!world.FreightSupportParcel(n,out var center,out float rampX)){geometry=false;Debug.Log($"Freight support parcel {n} absent from deterministic plan");continue;}
                // Immediate stream builds center + ring1 only. Sixth parcel at
                // (+2,0) must be deliberately streamed/reacquired like gameplay.
                world.LoadAround(center,true);Physics.SyncTransforms();
                var parcel=generated.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="rt_freight_port_"+n);
                var tag=parcel?parcel.parent.GetComponentInChildren<BenchGround>(true):null;
                var terrain=tag?tag.GetComponent<MeshCollider>():null;
                var slab=parcel?parcel.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==parcel&&
                    Mathf.Abs(c.transform.localScale.x-39.8f)<.01f&&Mathf.Abs(c.transform.localScale.z-37)<.01f):null;
                var ramp=parcel?parcel.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==parcel&&
                    Mathf.Abs(c.transform.localScale.x-7)<.01f&&Mathf.Abs(c.transform.localScale.y-.28f)<.01f):null;
                bool present=terrain&&terrain.sharedMesh&&slab&&ramp&&terrain.enabled&&slab.enabled&&ramp.enabled&&
                    Mathf.Abs(ramp.transform.localPosition.x-rampX)<.01f;
                Debug.Log($"Freight support parcel={n} center={center} plannedRampX={rampX:F2} parcel={parcel!=null} groundTag={tag!=null} mesh={terrain!=null&&terrain.sharedMesh!=null} terrainEnabled={terrain!=null&&terrain.enabled} slab={slab!=null} slabEnabled={slab!=null&&slab.enabled} ramp={ramp!=null} rampEnabled={ramp!=null&&ramp.enabled} actualRampX={(ramp?ramp.transform.localPosition.x:float.NaN):F2}");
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
                    rampRays++;rampSupport&=g&&r;if(!g||!r){missRamp++;Debug.Log($"Freight support missing ramp ray parcel={n} lane={i} sample={k} ground={g} top={r} point={q}");continue;}
                    rampIntrusion=Mathf.Max(rampIntrusion,ground.point.y-top.point.y);
                    if(k==0)lip=Mathf.Max(lip,Mathf.Abs(ground.point.y-top.point.y));
                    if(k==8)lip=Mathf.Max(lip,Mathf.Abs(b.max.y-top.point.y));
                }
                Debug.Log($"Freight support parcel={n} slab rays={slabRays-firstSlab} misses={missSlab} ramp rays={rampRays-firstRamp} misses={missRamp}");
            }
            Check(geometry&&verified==6&&vertices>1000&&slabRays>500&&rampRays==378,
                $"Freight support six actual terrain meshes/slabs/ramps: vertices {vertices}, slab rays {slabRays}, ramp rays {rampRays}");
            Check(slabSupport&&intrusion<=.025f,$"Freight actual slab no terrain penetration: {intrusion:F3}m");
            Check(rampSupport&&rampIntrusion<=.16f&&lip<=.38f,$"Freight actual ramp support intrusion {rampIntrusion:F3}m, lip {lip:F3}m");
        }
    }
}
