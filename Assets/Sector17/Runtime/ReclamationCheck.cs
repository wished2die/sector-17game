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
        IEnumerator VerifyReclamation()
        {
            if(!SaveDisk.TestMode||started||lan!=null){Check(false,"Reclamation requires isolated check world");yield break;}
            bool visual=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-reclamation-visual")>=0;
            if(visual&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {Check(false,"Reclamation visual requires real graphics");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            bool oldBase=verifyNoStarterBase,oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldShop=verifyShopVersion,oldBridge=verifyBridgeStyleVersion,
                oldUrban=verifyUrbanStyleVersion,oldLayout=verifyWorldLayoutVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Reclamation080-"+Guid.NewGuid().ToString("N"));
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=6;verifyNoStarterBase=true;
                // Build an actual earlier layout first, then verify V7 does not replace its city topology.
                if(!OpenWildFixture(2,781433)){Check(false,"Reclamation old V6 fixture starts");yield break;}
                var v6Lots=world.UrbanPlan.Buildings.ToArray();var v6Streets=world.UrbanPlan.Streets.ToArray();
                Check(world.WorldLayoutVersion==6&&!world.TryReclamationSite(out _,out _)&&!world.HasStarterBase,
                    "Reclamation absent in old V6, preserves its no-starter-base choice");
                BackToTitle();
                verifyWorldLayoutVersion=ZoneWorld.ReclamationLayout;
                if(!OpenWildFixture(1,781433)){Check(false,"Reclamation V7 slot starts");yield break;}
                Check(world!=null&&world.WorldLayoutVersion==7&&state.noStarterBase&&!world.HasStarterBase,
                    "Reclamation new procedural layout preserves continuous survival");
                Check(v6Streets.SequenceEqual(world.UrbanPlan.Streets)&&SameV3Lots(v6Lots,world.UrbanPlan.Buildings,true,out _),
                    "Reclamation V7 reuses exact V6 roads and property addresses");
                bool planned=world.TryReclamationSite(out var site,out var gate);
                Check(planned,"Reclamation deterministic 5-parcel plan exists");
                if(!planned)yield break;
                Check(world.TryReclamationSite(out var repeat,out var again)&&repeat==site&&again==gate&&WorldBounds.Contains(gate,2),
                    "Reclamation planner re-entry stable and RT approach bounded");
                Check(GetRtDestinations().Exists(d=>d.Id=="rt_reclamation"),"Reclamation stable RT id");
                world.LoadAround(site,true);Physics.SyncTransforms();
                Teleport(gate,0);
                var puzzles=generated.GetComponentsInChildren<ReclamationPuzzle>(true);
                Interaction card=null,fuse=null,power=null,door=null;GameObject locked=null;
                foreach(var p in puzzles)
                {
                    if(p.CardUse)card=p.CardUse;
                    if(p.FuseUse)fuse=p.FuseUse;
                    if(p.PowerUse)power=p.PowerUse;
                    if(p.GateUse){door=p.GateUse;locked=p.Gate;}
                }
                Check(puzzles.Length==5&&card&&fuse&&power&&door&&locked&&locked.GetComponent<Collider>(),
                    "Reclamation actual streamed puzzle components and solid gate");
                if(!card||!fuse||!power||!door||!locked)yield break;
                var vault=locked.transform.parent.GetComponent<ReclamationPuzzle>();
                Check(ReclamationVaultLightState(vault,false),"Reclamation actual powered vault fixture array is off before fuse");
                VerifyReclamationPhysicalSupport(puzzles);
                VerifyReclamationWallOcclusion(puzzles);
                if(visual)yield return ReclamationVisualOverview(site,locked);
                if(!ReclamationVisualUse(power,visual)||!ReclamationVisualUse(door,visual))yield break;
                Check(locked.activeSelf&&!ReclamationMarked("power")&&!ReclamationMarked("door"),"Reclamation missing fuse/card refuses access");
                if(!ReclamationVisualUse(fuse,visual)||!ReclamationVisualUse(power,visual)||
                    !ReclamationVisualUse(door,visual))yield break;
                Check(locked.activeSelf&&ReclamationMarked("power")&&!ReclamationMarked("door"),"Reclamation powered door still requires access card");
                Check(ReclamationVaultLightState(vault,true),"Reclamation real F power switch enables every physical vault fixture");
                if(!ReclamationVisualUse(card,visual)||!ReclamationVisualUse(door,visual))yield break;
                Check(!locked.activeSelf&&ReclamationMarked("door")&&ReclamationMask()==15,"Reclamation access unlocks real gate collider");
                int count=collected.Count;
                if(!ReclamationVisualUse(door,visual))yield break;
                Check(collected.Count==count,"Reclamation repeated unlock does not duplicate progress");
                if(visual)yield return ReclamationVisualEnter(locked);
                var crates=generated.GetComponentsInChildren<Interaction>(true).Where(x=>x.Kind==ActionKind.HouseCrate&&
                    x.Key.StartsWith("house-crate/rt_reclamation/",StringComparison.Ordinal)).ToArray();
                Check(crates.Length>=7&&crates.Select(x=>x.Key).Distinct().Count()==crates.Length,
                    "Reclamation real distinct loot crates inside vault, halls and tanks");
                string lootKey=null;int[] lootSlots=null,lootCounts=null;
                var crate=crates.FirstOrDefault(x=>x.Key.Contains("/vault/"));
                if(crate)
                {
                    if(visual)
                    {
                        bool opened=LootStandingRay(crate,out var lootFeet)&&LootActivate(crate,lootFeet);
                        Check(opened,"Reclamation visual: vault loot uses actual supported F input");
                        if(!opened)yield break;
                    }
                    else Activate(crate);
                    var record=activeHouseCrate;int moved=0;
                    if(record!=null)
                        for(int i=0;i<record.counts.Length&&moved==0;i++)
                            if(record.counts[i]>0)moved=TakeHouseStack(i);
                    Check(record!=null&&moved>0,"Reclamation vault loot actually transfers through standard inventory");
                    if(record!=null){lootKey=record.key;lootSlots=(int[])record.slots.Clone();lootCounts=(int[])record.counts.Clone();}
                    Open(null);
                }
                Check(WriteCurrentCheckpoint(),"Reclamation completed slot checkpoint written");
                world.LoadAround(world.Base,true);Teleport(world.Base,0);yield return null;
                Check(!locked,"Reclamation original locked shell retired with its chunk");
                world.LoadAround(site,true);Physics.SyncTransforms();
                Check(generated.GetComponentsInChildren<ReclamationPuzzle>(true).Any(p=>p.Gate&&!p.Gate.activeSelf),
                    "Reclamation gate persists through ordinary stream-out/in");
                BackToTitle();
                verifyWorldLayoutVersion=5;verifyNoStarterBase=false;
                Check(SelectWorldSlot(1)&&world.WorldLayoutVersion==7&&state.noStarterBase&&!world.HasStarterBase&&ReclamationMask()==15,
                    "Reclamation real slot reload preserves V7, completed tokens and no-base choice");
                if(!started||world==null)yield break;
                Check(world.TryReclamationSite(out var reloadedSite,out var reloadedGate)&&reloadedSite==site&&reloadedGate==gate,
                    "Reclamation real slot reload preserves exact coordinates");
                world.LoadAround(site,true);Physics.SyncTransforms();
                Check(generated.GetComponentsInChildren<ReclamationPuzzle>(true).Any(p=>p.Gate&&!p.Gate.activeSelf),
                    "Reclamation gate remains physically open on a fresh world instance");
                var restoredVault=generated.GetComponentsInChildren<ReclamationPuzzle>(true).FirstOrDefault(p=>p.Gate);
                Check(ReclamationVaultLightState(restoredVault,true),"Reclamation real saved power restores all vault fixtures after reload");
                if(lootKey!=null)
                {
                    var saved=state.houseCrates.Find(r=>r.key==lootKey);
                    Check(saved!=null&&saved.slots.SequenceEqual(lootSlots)&&saved.counts.SequenceEqual(lootCounts),
                        "Reclamation actual vault inventory is not rerolled by save/reload");
                }
                BackToTitle();
                Check(SelectWorldSlot(2)&&world.WorldLayoutVersion==6&&state.noStarterBase&&!world.TryReclamationSite(out _,out _)&&
                    v6Streets.SequenceEqual(world.UrbanPlan.Streets)&&SameV3Lots(v6Lots,world.UrbanPlan.Buildings,true,out _),
                    "Reclamation default V7 cannot mutate existing V6 checkpoint or city");
                BackToTitle();verifyWorldLayoutVersion=5;verifyNoStarterBase=false;
                Check(Begin(781433,RandomRole(),true,true)&&world.HasStarterBase&&!world.TryReclamationSite(out _,out _),
                    "Reclamation old V5 base and geography remain unmodified");
                BackToTitle();
                verifyWorldLayoutVersion=ZoneWorld.ReclamationLayout;verifyNoStarterBase=true;
                foreach(int probeSeed in new[]{17,30579,42})
                {
                    bool ok=Begin(probeSeed,RandomRole(),true,true);
                    Check(ok&&world.TryReclamationSite(out var p,out var q)&&WorldBounds.Contains(p,70)&&WorldBounds.Contains(q,2),
                        "Reclamation deterministic additional seed "+probeSeed);
                    if(started)BackToTitle();
                    yield return null;
                }
                yield return VerifyReclamationWire();
            }
            finally
            {
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=oldDir;verifyNoStarterBase=oldBase;verifySketchWorld=oldSketch;
                verifyTerrainVersion=oldTerrain;verifyShopVersion=oldShop;verifyBridgeStyleVersion=oldBridge;
                verifyUrbanStyleVersion=oldUrban;verifyWorldLayoutVersion=oldLayout;
            }
        }

        // Optional capture uses the real Expedition camera and the same physics, assets,
        // lights, streamed chunks and F interaction dispatch as normal play.
        bool ReclamationVisualUse(Interaction item,bool visual)
        {
            if(!visual){Activate(item);return true;}
            if(!item||!item.gameObject.activeInHierarchy||!LootStandingRay(item,out var feet)||!LootAim(item,feet))
            {Check(false,"Reclamation visual: no real supported F ray to "+(item?item.Key:"missing action"));return false;}
            var focused=FindInteraction(false);
            if(focused!=item){Check(false,"Reclamation visual: actual F ray is blocked "+item.Key);return false;}
            AdvanceInteraction(focused,true,true,.02f);
            if(focused.Hold>0&&holding==focused)AdvanceInteraction(focused,false,true,4+focused.Hold);
            Check(true,"Reclamation visual: actual supported F interaction "+item.Key);
            return true;
        }

        // The Expedition F ray reads only HoldLayer and solid layer 8. Prove an
        // actual streamed hall wall occludes a genuine crate behind it rather
        // than merely passing an isolated MeshCollider.Raycast.
        void VerifyReclamationWallOcclusion(ReclamationPuzzle[] puzzles)
        {
            var structural=puzzles.Where(p=>p).SelectMany(p=>p.GetComponentsInChildren<MeshCollider>())
                .Where(c=>c.enabled&&!c.isTrigger&&c.sharedMesh).ToArray();
            Check(structural.Length>0&&structural.All(c=>c.gameObject.layer==8),
                "Reclamation hall structures participate in the normal solid interaction mask");
            if(structural.Length==0){Check(false,"Reclamation no actual hall wall probe");return;}
            var crates=puzzles.Where(p=>p).SelectMany(p=>p.GetComponentsInChildren<Interaction>())
                .Where(c=>c.Kind==ActionKind.HouseCrate&&c.Key.StartsWith("house-crate/rt_reclamation/v1/hall/",StringComparison.Ordinal))
                .OrderBy(c=>c.transform.position.y).ThenBy(c=>c.Key,StringComparer.Ordinal).ToArray();
            var old=PlayerPosition;float oldYaw=yaw,oldPitch=pitch;
            bool sampled=false,blocked=false;
            try{
                foreach(var crate in crates){
                    var trigger=crate.GetComponent<Collider>();
                    if(!trigger)continue;
                    foreach(float radius in new[]{1.65f,2.2f,2.7f,3.05f}){
                        for(int i=0;i<16&&!sampled;i++){
                            var near=crate.transform.position+Quaternion.Euler(0,22.5f*i,0)*Vector3.forward*radius;
                            if(!ReclamationStand(near,out var feet))continue;
                            Teleport(feet,0);ReclamationLook(crate.transform.position);
                            var ray=new Ray(eye.transform.position,eye.transform.forward);
                            if(!trigger.Raycast(ray,out var itemHit,3.55f)||itemHit.distance<.05f)continue;
                            // Find the actual first solid independently of the interaction mask.
                            // Ignore unsuitable probes with another prompt before that wall.
                            if(!Physics.Raycast(ray,out var realWall,itemHit.distance-.025f,
                                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                                !structural.Contains(realWall.collider))continue;
                            if(Physics.RaycastAll(ray,Mathf.Max(.001f,realWall.distance-.005f),
                                (1<<8)|(1<<HoldLayer),QueryTriggerInteraction.Collide).Any(h=>!structural.Contains(h.collider)))continue;
                            sampled=true;
                            blocked=Physics.Raycast(ray,out var wallHit,3.55f,(1<<8)|(1<<HoldLayer),QueryTriggerInteraction.Collide)&&
                                structural.Contains(wallHit.collider)&&wallHit.distance<itemHit.distance&&FindInteraction(false)==null;
                        }
                        if(sampled)break;
                    }
                    if(sampled)break;
                }
            }finally{
                Teleport(old,oldYaw);pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                Physics.SyncTransforms();
            }
            Check(sampled&&blocked,"Reclamation real F ray cannot reach an actual hall crate through its solid wall");
        }

        bool ReclamationStand(Vector3 near,out Vector3 stand)
        {
            stand=default;
            if(!Physics.Raycast(near+Vector3.up*1.1f,Vector3.down,out var hit,3f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.8f||
                hit.collider is CharacterController||hit.collider.attachedRigidbody!=null)return false;
            stand=hit.point+Vector3.up*.075f;
            return !Physics.CheckCapsule(stand+Vector3.up*.34f,stand+Vector3.up*1.42f,.31f,1<<8,QueryTriggerInteraction.Ignore);
        }

        void ReclamationLook(Vector3 focus)
        {
            var dir=focus-eye.transform.position;
            yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            pawn.rotation=Quaternion.Euler(0,yaw,0);
            pitch=-Mathf.Atan2(dir.y,new Vector2(dir.x,dir.z).magnitude)*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);Physics.SyncTransforms();PoseHeldHand(0);
        }

        IEnumerator ReclamationFrame(string name)
        {
            int mask=eye.cullingMask,weather=weatherOverride;
            float priorClock=clock;bool priorCapture=captureWeaponPose;
            try
            {
                // Freeze the verification camera pose during 28 real HDRP render requests,
                // without manipulating world geometry, creating additional cameras or images.
                captureWeaponPose=true;eye.cullingMask=mask&~(1<<11);
                weatherOverride=0;clock=ShiftLength*.36f;UpdateAmbience();noticeUntil=0;
                yield return SaveSettledCleanView(name);
            }
            finally
            {
                eye.cullingMask=mask;clock=priorClock;weatherOverride=weather;
                captureWeaponPose=priorCapture;UpdateAmbience();
            }
        }

        IEnumerator ReclamationVisualOverview(Vector3 site,GameObject gate)
        {
            if(!gate)yield break;
            bool priorCapture=captureWeaponPose;
            try
            {
                captureWeaponPose=true;
                var overview=site+new Vector3(-115,72,-117);
                overview.y=Mathf.Max(overview.y,world.Height(overview.x,overview.z)+68);
                // The exact site was loaded before this camera move. Leave all five
                // real parcels resident, rather than asking the distant view to rebuild.
                Teleport(overview,0);ReclamationLook(site+Vector3.up*3);
                yield return ReclamationFrame("080-reclamation-overview");
                var parcel=gate.transform.parent;
                var apron=parcel.TransformPoint(new Vector3(0,0,-10.0f));
                if(!ReclamationStand(apron,out var standing)){Check(false,"Reclamation visual: entrance apron lacks standing floor");yield break;}
                Teleport(standing,0);ReclamationLook(gate.transform.position);
                var solid=gate.GetComponent<Collider>();
                var ray=new Ray(gate.transform.position-parcel.forward*2f,parcel.forward);
                bool closed=solid&&solid.enabled&&gate.activeInHierarchy&&
                    Physics.Raycast(ray,out var blocked,2.4f,1<<8,QueryTriggerInteraction.Ignore)&&blocked.collider==solid;
                Check(closed,"Reclamation visual: physical locked leaf occludes aperture");
                yield return ReclamationFrame("080-reclamation-entrance-locked");
            }
            finally{captureWeaponPose=priorCapture;}
        }

        IEnumerator ReclamationVisualEnter(GameObject gate)
        {
            if(!gate)yield break;
            var parcel=gate.transform.parent;
            var portal=gate.transform.position;
            var inward=parcel.forward;
            var apron=parcel.TransformPoint(new Vector3(0,0,-8.65f));
            if(!ReclamationStand(apron,out var feet)){Check(false,"Reclamation visual: no actual outside support for walk-through");yield break;}
            Teleport(feet,0);ReclamationLook(portal);
            Check(!gate.activeInHierarchy,"Reclamation visual: actual F unlock removes collider");
            yield return ReclamationFrame("080-reclamation-entrance-open");
            var start=PlayerPosition;
            for(int i=0;i<42;i++)controller.Move(inward*.125f+Vector3.down*.045f);
            Physics.SyncTransforms();
            bool entered=Vector3.Dot(PlayerPosition-start,inward)>4.4f&&
                Vector3.Dot(PlayerPosition-portal,inward)>1.1f&&
                Physics.Raycast(PlayerPosition+Vector3.up*.3f,Vector3.down,out var floor,.65f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                floor.collider.transform.IsChildOf(parcel);
            Check(entered,"Reclamation visual: character capsule crosses real unlocked vault opening onto its physical floor");
            if(!entered)yield break;
            ReclamationLook(parcel.TransformPoint(new Vector3(-2,1.3f,4)));
            yield return VerifyReclamationVaultLighting(parcel.GetComponent<ReclamationPuzzle>());
        }

        // Four physical luminaires use one real power token. Verify actual authored
        // units and lifecycle separately from the temporary on/off camera diagnostic.
        static Light[] ReclamationVaultLights(ReclamationPuzzle vault)
        {
            if(!vault||!vault.PowerLight||vault.AdditionalPowerLights==null)return Array.Empty<Light>();
            return new[]{vault.PowerLight}.Concat(vault.AdditionalPowerLights).ToArray();
        }

        static bool ReclamationVaultLightState(ReclamationPuzzle vault,bool powered)
        {
            var lights=ReclamationVaultLights(vault);
            return lights.Length==6&&lights.All(l=>l&&l.gameObject.activeInHierarchy&&l.enabled==powered&&
                    l.lightUnit==LightUnit.Lumen&&l.shadows!=LightShadows.None)&&
                lights.Count(l=>l.type==LightType.Spot&&Mathf.Abs(l.intensity-18000f)<1f&&
                    Vector3.Dot(l.transform.forward,Vector3.down)>.90f&&Mathf.Abs(l.spotAngle-150f)<.1f&&l.range<=8.6f)==4&&
                lights.Count(l=>l.type==LightType.Point&&Mathf.Abs(l.intensity-6000f)<1f&&l.range<=5.3f)==2;
        }

        IEnumerator VerifyReclamationVaultLighting(ReclamationPuzzle vault)
        {
            var lamps=ReclamationVaultLights(vault);
            if(!ReclamationVaultLightState(vault,true))
            {Check(false,"Reclamation visual: all six native powered vault fixtures exist");yield break;}
            bool oldCapture=captureWeaponPose;
            int oldMask=eye.cullingMask,weather=weatherOverride;
            float priorClock=clock,insideYaw=yaw,insidePitch=pitch;
            Vector3 insideFeet=PlayerPosition;
            Texture2D off=null,on=null,nightOff=null,nightOn=null;
            bool IsLocalEV()=>world.ReclamationVaultExposureWeight(eye.transform.position)>.99f&&
                Mathf.Abs(s17Lighting.CurrentExposureEV-HdrpWorldLighting.ReclamationVaultEV)<.05f&&
                s17Lighting.CurrentIndirectDiffuse<=.04f&&s17Lighting.CurrentReflectionProbe<=.04f&&
                s17Lighting.CurrentSunShadowDimmer>=.999f&&s17Lighting.CurrentMoonShadowDimmer>=.999f&&
                s17Lighting.CurrentFogMeanFreePath>=3900f&&s17Lighting.CurrentFogTintMax<=.04f;
            void Measure(Texture2D aTex,Texture2D bTex,string phase,bool darkNight)
            {
                var a=aTex.GetPixels32();var b=bTex.GetPixels32();
                int n=0,brighter=0,clipped=0;
                double sumA=0,sumB=0;
                var bins=new int[256];
                int Luma(Color32 c)=>Mathf.Clamp(Mathf.RoundToInt(.2126f*c.r+.7152f*c.g+.0722f*c.b),0,255);
                for(int y=42;y<258;y+=2)for(int x=36;x<476;x+=2){
                    int i=y*512+x,old=Luma(a[i]),now=Luma(b[i]);
                    n++;sumA+=old;sumB+=now;bins[now]++;
                    if(now-old>=12)brighter++;
                    if(b[i].r>=250&&b[i].g>=250&&b[i].b>=250)clipped++;
                }
                int accumulated=0,p90=0;
                for(int i=0;i<bins.Length;i++){accumulated+=bins[i];if(accumulated>=n*.9f){p90=i;break;}}
                double darkMean=sumA/n,litMean=sumB/n;
                Debug.Log($"Reclamation vault actual {phase} ROI luma off/on {darkMean:F2}/{litMean:F2}, p90={p90}, changed={brighter}/{n}, near-white={clipped}/{n}");
                Check(litMean>=12&&litMean-darkMean>=6&&darkMean<=litMean*.72&&darkMean<=(darkNight?12:20)&&
                    p90>=24&&brighter>=n*.12f&&clipped<=n*.06f,
                    $"Reclamation visual: {phase} real same-camera off/on remains dark unpowered, reveals powered storage without broad clipped-white surfaces");
            }
            try{
                captureWeaponPose=true;eye.cullingMask=oldMask&~(1<<11);noticeUntil=0;weatherOverride=0;
                // This diagnostic changes actual scene luminaires only, not saved
                // power tokens, the gate, camera position, exposure or any global light.
                foreach(var light in lamps)light.enabled=false;
                clock=ShiftLength*.36f;UpdateAmbience();
                bool dayOffAdapted=IsLocalEV();
                // Real hull supports a complete light shadow. Check the actual
                // sun direction from three interior samples, not a fake screen mask.
                var roof=vault.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==vault.transform&&
                    Mathf.Abs(c.transform.localScale.x-13.45f)<.01f&&Mathf.Abs(c.transform.localScale.z-11.5f)<.01f);
                var roofRenderer=roof?roof.GetComponent<MeshRenderer>():null;
                int occluded=0;
                for(int x=-1;x<=1;x++){
                    var sample=vault.transform.TransformPoint(new Vector3(x*2.7f,1.1f,1.5f));
                    if(!Physics.Raycast(sample,-sun.transform.forward,out var blocker,20f,1<<8,QueryTriggerInteraction.Ignore)||
                        blocker.collider.transform.parent!=vault.transform)continue;
                    var r=blocker.collider.GetComponent<MeshRenderer>();
                    var size=blocker.collider.transform.localScale;
                    if(r&&r.enabled&&r.shadowCastingMode==ShadowCastingMode.On&&
                        (blocker.collider==roof||Mathf.Abs(size.y-3.8f)<.02f))occluded++;
                }
                Check(roof&&roof.enabled&&roofRenderer&&roofRenderer.enabled&&roofRenderer.shadowCastingMode==ShadowCastingMode.On&&
                    sun.enabled&&sun.shadows!=LightShadows.None&&occluded==3,
                    "Reclamation actual enabled roof/wall shadow casters physically occlude all 3 sunward rays from storage");
                yield return SaveSettledCleanView("080-reclamation-vault-lights-off");
                off=CleanFrame(eye,512,288);
                foreach(var light in lamps)light.enabled=true;
                clock=ShiftLength*.36f;UpdateAmbience();
                Check(dayOffAdapted&&IsLocalEV(),"Reclamation local daytime vault exposure is physically inside and independent of power");
                yield return SaveSettledCleanView("080-reclamation-vault-interior");
                on=CleanFrame(eye,512,288);
                Measure(off,on,"day",false);
                // The same fixed physical fixtures and same local eye adaptation
                // must work at night. No global solar/fog/ambient compensation.
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-reclamation-night-proof")>=0){
                    foreach(var light in lamps)light.enabled=false;
                    clock=ShiftLength*.96f;UpdateAmbience();
                    bool nightOffAdapted=IsLocalEV();
                    yield return SaveSettledCleanView("080-reclamation-vault-night-lights-off");
                    nightOff=CleanFrame(eye,512,288);
                    foreach(var light in lamps)light.enabled=true;
                    clock=ShiftLength*.96f;UpdateAmbience();
                    Check(nightOffAdapted&&IsLocalEV(),"Reclamation local nighttime vault exposure matches daytime regardless of power");
                    yield return SaveSettledCleanView("080-reclamation-vault-night-powered");
                    nightOn=CleanFrame(eye,512,288);
                    Measure(nightOff,nightOn,"night",true);
                }
                // Actually walk back across the already tested physical gate;
                // the normal surface camera must stop using the local EV.
                var towardOutside=-vault.transform.forward;
                var start=PlayerPosition;
                for(int i=0;i<42;i++)controller.Move(towardOutside*.125f+Vector3.down*.045f);
                Physics.SyncTransforms();
                bool outside=Vector3.Dot(PlayerPosition-start,towardOutside)>4.4f&&world.ReclamationVaultExposureWeight(eye.transform.position)==0;
                clock=ShiftLength*.36f;UpdateAmbience();float exitDay=s17Lighting.CurrentExposureEV;
                float exitDiffuse=s17Lighting.CurrentIndirectDiffuse,exitProbe=s17Lighting.CurrentReflectionProbe;
                float exitDayFog=s17Lighting.CurrentFogMeanFreePath,exitDayExpected=s17Lighting.CurrentUnsealedFogMeanFreePath;
                clock=ShiftLength*.96f;UpdateAmbience();float exitNight=s17Lighting.CurrentExposureEV;
                float exitNightFog=s17Lighting.CurrentFogMeanFreePath,exitNightExpected=s17Lighting.CurrentUnsealedFogMeanFreePath;
                Check(outside&&exitDay>HdrpWorldLighting.ReclamationVaultEV+1.5f&&exitNight<HdrpWorldLighting.ReclamationVaultEV-4f&&
                    exitDiffuse>.4f&&exitProbe>.4f&&Mathf.Abs(s17Lighting.CurrentSunShadowDimmer-.89f)<.001f&&
                    Mathf.Abs(s17Lighting.CurrentMoonShadowDimmer-.93f)<.001f&&
                    Mathf.Abs(exitDayFog-exitDayExpected)<.001f&&Mathf.Abs(exitNightFog-exitNightExpected)<.001f&&
                    exitDayFog<1000f&&exitNightFog<150f,
                    $"Reclamation actual physical exit restores ordinary outdoor day/night exposure, sky probes and fog ({exitDay:F2}/{exitNight:F2}, {exitDiffuse:F2}/{exitProbe:F2}, {exitDayFog:F1}/{exitNightFog:F1}m)");
            }finally{
                if(off)Destroy(off);if(on)Destroy(on);if(nightOff)Destroy(nightOff);if(nightOn)Destroy(nightOn);
                // Actual puzzle state remains powered. Do not lose a fixture if
                // a diagnostic render throws or yields out.
                vault.Refresh(this);
                Teleport(insideFeet,insideYaw);pitch=insidePitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                Physics.SyncTransforms();
                eye.cullingMask=oldMask;clock=priorClock;weatherOverride=weather;
                captureWeaponPose=oldCapture;UpdateAmbience();
            }
        }
        // Independent of the planner and Height(): inspect the actual streamed MeshCollider
        // vertices and raycast the physical terrain, slab and ramp from the real world.
        void VerifyReclamationPhysicalSupport(ReclamationPuzzle[] parcels)
        {
            int vertices=0,slabRays=0,rampRays=0;
            float maxIntrusion=float.NegativeInfinity,maxRampAbove=float.NegativeInfinity,maxRampLip=0;
            bool geometry=parcels.Length==5,slabSupport=true,rampSupport=true;
            foreach(var parcel in parcels)
            {
                var groundTag=parcel.transform.parent.GetComponentInChildren<BenchGround>(true);
                var terrain=groundTag?groundTag.GetComponent<MeshCollider>():null;
                var slab=parcel.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==parcel.transform&&
                    Mathf.Abs(c.transform.localScale.x-39)<.01f&&Mathf.Abs(c.transform.localScale.z-37)<.01f);
                var ramp=parcel.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==parcel.transform&&
                    Mathf.Abs(c.transform.localScale.x-5)<.01f&&Mathf.Abs(c.transform.localScale.y-.28f)<.01f);
                bool present=terrain&&terrain.sharedMesh&&slab&&ramp&&terrain.enabled&&slab.enabled&&ramp.enabled;
                geometry&=present;if(!present)continue;
                var b=slab.bounds;
                foreach(var local in terrain.sharedMesh.vertices)
                {
                    var q=terrain.transform.TransformPoint(local);
                    if(q.x<b.min.x||q.x>b.max.x||q.z<b.min.z||q.z>b.max.z)continue;
                    vertices++;maxIntrusion=Mathf.Max(maxIntrusion,q.y-b.max.y);
                }
                for(float x=b.min.x+.25f;x<b.max.x-.25f;x+=2)
                for(float z=b.min.z+.25f;z<b.max.z-.25f;z+=2)
                {
                    var ray=new Ray(new Vector3(x,b.max.y+5,z),Vector3.down);
                    bool terrainHit=terrain.Raycast(ray,out var g,10),slabHit=slab.Raycast(ray,out var f,10);
                    slabRays++;slabSupport&=terrainHit&&slabHit;
                    if(terrainHit&&slabHit)maxIntrusion=Mathf.Max(maxIntrusion,g.point.y-f.point.y);
                }
                // Compare exact ramp top to underlying terrain at three lateral lanes.
                // The front edge should meet the ground; the back edge should meet the slab.
                for(int i=-1;i<=1;i++)
                for(int k=0;k<=4;k++)
                {
                    var q=ramp.transform.TransformPoint(new Vector3(i*.43f,.5f,Mathf.Lerp(-.45f,.45f,k*.25f)));
                    var ray=new Ray(q+Vector3.up*3,Vector3.down);
                    bool groundHit=terrain.Raycast(ray,out var g,8),rampHit=ramp.Raycast(ray,out var r,8);
                    rampRays++;rampSupport&=groundHit&&rampHit;
                    if(!groundHit||!rampHit)continue;
                    maxRampAbove=Mathf.Max(maxRampAbove,g.point.y-r.point.y);
                    if(k==0)maxRampLip=Mathf.Max(maxRampLip,Mathf.Abs(g.point.y-r.point.y));
                    if(k==4)maxRampLip=Mathf.Max(maxRampLip,Mathf.Abs(b.max.y-r.point.y));
                }
            }
            Check(geometry&&vertices>1000&&slabRays>500&&rampRays==75,
                $"Reclamation support: five actual terrain meshes/slabs/ramps; vertices {vertices}, slab rays {slabRays}, ramp rays {rampRays}");
            Check(slabSupport&&maxIntrusion<=.025f,
                $"Reclamation support: no terrain penetrates physical slab; max intrusion {maxIntrusion:F3}m");
            Check(rampSupport&&maxRampAbove<=.16f&&maxRampLip<=.38f,
                $"Reclamation support: actual approach ramps clear terrain and meet slab; terrain rise {maxRampAbove:F3}m, edge lip {maxRampLip:F3}m");
        }

        IEnumerator VerifyReclamationWire()
        {
            Check(LanSession.ValidReclamation(0)&&LanSession.ValidReclamation(3)&&LanSession.ValidReclamation(6)&&
                LanSession.ValidReclamation(15)&&!LanSession.ValidReclamation(8)&&!LanSession.ValidReclamation(4)&&!LanSession.ValidReclamation(16),
                "Reclamation LAN masks reject impossible progress");
            var host=new LanSession();var guest=new LanSession();var late=new LanSession();
            const string urbanKey="urban-house/1/600000/roof";
            int port=TestFreeLanPort();var spawn=new Vector3(24,16,12);
            var data=new LanWorldData{Seed=781433,Map=1,Terrain=4,Shop=1,Bridge=1,Urban=4,Layout=6,
                NoStarterBase=true,Start=spawn,Clock=12,ReclamationProgress=3};
            void Pump(){host.Tick();guest.Tick();late.Tick();}
            IEnumerator Until(Func<bool> ready,float seconds=5){
                float end=Time.realtimeSinceStartup+seconds;
                do{Pump();if(ready())yield break;yield return null;}while(Time.realtimeSinceStartup<end);
            }
            try
            {
                Check(!host.Host(data,3,port,true),"Reclamation rev14 rejects nonzero V6 progress");
                data.Layout=7;host.ImportUrbanDoors(new[]{"+"+urbanKey});
                bool open=host.Host(data,3,port,true)&&guest.Join("127.0.0.1",port);
                Check(open,"Reclamation rev14 real localhost host and client");
                if(!open)yield break;
                yield return Until(()=>guest.Active&&guest.World.ReclamationProgress==3&&guest.UrbanDoorAngle(urbanKey)==94);
                Check(guest.Active&&guest.World.Layout==7&&guest.World.NoStarterBase&&guest.World.ReclamationProgress==3&&
                    guest.UrbanDoorAngle(urbanKey)==94,"Reclamation rev14 welcome transmits mask, 078 no-base and signed 079 door state");
                if(!guest.Active)yield break;
                data.ReclamationProgress=15;
                yield return Until(()=>guest.World.ReclamationProgress==15);
                Check(guest.World.ReclamationProgress==15,"Reclamation rev14 roster propagates real host progress");
                bool joined=late.Join("127.0.0.1",port);
                yield return Until(()=>late.Active&&late.World.ReclamationProgress==15&&late.UrbanDoorAngle(urbanKey)==94);
                Check(joined&&late.Active&&late.World.ReclamationProgress==15&&late.World.NoStarterBase&&late.UrbanDoorAngle(urbanKey)==94,
                    "Reclamation rev14 late join receives completed puzzle and independent city-door snapshot");
            }
            finally{host.Dispose();guest.Dispose();late.Dispose();}
        }
    }
}
