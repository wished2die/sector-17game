using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ExtendedSurvivalTag="078 extended: ";

        IEnumerator VerifyContinuousSurvivalExtended()
        {
            if(!SaveDisk.TestMode||!verifying||lan!=null){Check(false,ExtendedSurvivalTag+"requires isolated test player without live LAN or real save directory");yield break;}
            if(started)BackToTitle();
            var priorDir=SaveDisk.SlotTestDirectory;
            bool priorBase=verifyNoStarterBase,priorSketch=verifySketchWorld;
            int priorTerrain=verifyTerrainVersion,priorShop=verifyShopVersion,priorBridge=verifyBridgeStyleVersion,
                priorUrban=verifyUrbanStyleVersion,priorLayout=verifyWorldLayoutVersion;
            string directory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","ContinuousExtended-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            SaveDisk.SlotTestDirectory=directory;
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;verifyNoStarterBase=true;
                yield return LegacyContinuousCheckpoint(directory);
                if(started)BackToTitle();
                foreach(int seed in new[]{781433,17,-135709}){
                    bool opened=Begin(seed,AntiMemory,newWorld:true,respawn:true);
                    Check(opened&&started&&world!=null&&state!=null,ExtendedSurvivalTag+"new physical world seed "+seed);
                    if(!opened||world==null||state==null)continue;
                    const string marker="078/extended/new-world";
                    var oldWorld=world;var oldGenerated=generated;var oldOutdoors=outdoors;var oldState=state;
                    var pos=PlayerPosition;
                    Check(state.noStarterBase&&!world.HasStarterBase&&ExteriorAllows(pos,PlayerBoundaryMargin)&&
                        !GetRtDestinations().Exists(d=>d.Id=="rt_home"),ExtendedSurvivalTag+"seed "+seed+" no starter base or home RT");
                    Check(SurvivalGroundProof(pos),ExtendedSurvivalTag+"seed "+seed+" actual supporting surface and free capsule at start");
                    collected.Add(marker);state.pack[Supplies.Wood]=13;clock=ShiftLength*.36f;var time=clock;
                    health=0;Lose();
                    if(seed==781433){
                        // Prove the real Update loop continues, not only a direct dt call.
                        survivalRetryAt=Time.unscaledTime+30f;
                        float deadClock=clock,expectedAdvance=0;
                        // Observe six actual updates, not a short wall-time interval that may
                        // contain fewer than two frames on a new DX12 world. Compare the same clamped dt.
                        for(int frame=0;frame<6;frame++){
                            yield return null;
                            expectedAdvance+=Mathf.Min(.05f,Time.deltaTime);
                        }
                        float observedAdvance=clock-deadClock;
                        Debug.Log($"078 EXT dead world frames: expected={expectedAdvance:F4} observed={observedAdvance:F4} scale={Time.timeScale:F2}");
                        Check(panel==Panel.Lost&&ContinuousRespawnPending&&health<=0&&Time.timeScale==1f&&
                            ReferenceEquals(oldWorld,world)&&expectedAdvance>.015f&&Mathf.Abs(observedAdvance-expectedAdvance)<.015f,
                            ExtendedSurvivalTag+"actual elapsed dead frames advance the same clock while safe landing is pending");
                        time=clock;
                    }
                    bool returned=RetryContinuousLanding();
                    Check(returned&&ReferenceEquals(oldWorld,world)&&oldGenerated==generated&&ReferenceEquals(oldState,state)&&
                        ReferenceEquals(oldOutdoors,outdoors)&&collected.Contains(marker)&&state.pack[Supplies.Wood]==13&&
                        Mathf.Abs(clock-time)<.02f&&Vector3.Distance(pos,PlayerPosition)>35,
                        ExtendedSurvivalTag+"seed "+seed+" real death keeps generation, state/loot/clock and moves away");
                    if(returned)Check(SurvivalGroundProof(PlayerPosition)&&viewArms.gameObject.activeSelf,
                        ExtendedSurvivalTag+"seed "+seed+" revived body on supported land with controls and hands");
                    if(started)BackToTitle();
                    yield return null;
                }
                // Independent proven seed/legacy base for vehicle and attached lab physical fixtures.
                verifyNoStarterBase=false;
                if(Begin(781433,AntiMemory,newWorld:true,respawn:true)){
                    yield return ContinuousCarDeath();
                    yield return ContinuousAttachedLabDeath();
                }else Check(false,ExtendedSurvivalTag+"cannot open real legacy-layout transport/lab fixture");
                if(started)BackToTitle();
                // Existing passenger and metro checks have verified real routes on a saved V5 world;
                // preserve those known fixtures, but exercise the new death transition instead.
                if(Begin(781433,AntiMemory,newWorld:true,respawn:true))yield return ContinuousPassengerDeath();
                else Check(false,ExtendedSurvivalTag+"cannot open passenger fixture");
                if(started)BackToTitle();
                if(Begin(718949,AntiMemory,newWorld:true,respawn:true))yield return ContinuousMetroDeath();
                else Check(false,ExtendedSurvivalTag+"cannot open metro fixture");
            }finally{
                if(started)BackToTitle();
                verifyNoStarterBase=priorBase;verifySketchWorld=priorSketch;
                verifyTerrainVersion=priorTerrain;verifyShopVersion=priorShop;verifyBridgeStyleVersion=priorBridge;
                verifyUrbanStyleVersion=priorUrban;verifyWorldLayoutVersion=priorLayout;
                SaveDisk.SlotTestDirectory=priorDir;
            }
        }

        bool RetryContinuousLanding()
        {
            // The shipping transition itself may report a failed candidate search.
            // One ordinary retry samples fresh candidates, the same retry behavior
            // as TickContinuousSurvival; never teleport or construct fallback geometry.
            if(TryContinuousRespawn())return true;
            return ContinuousRespawnPending&&TryContinuousRespawn();
        }

        bool SurvivalGroundProof(Vector3 at)
        {
            if(!controller.enabled||Indoor||!ExteriorAllows(at,PlayerBoundaryMargin))return false;
            Physics.SyncTransforms();
            bool was=controller.enabled;controller.enabled=false;
            try{
                return Physics.Raycast(at+Vector3.up*.27f,Vector3.down,out var h,.9f,NoclipGroundMask,QueryTriggerInteraction.Ignore)&&
                    h.normal.y>.65f&&Mathf.Abs(at.y-h.point.y)<.62f&&
                    !Physics.CheckCapsule(at+Vector3.up*.34f,at+Vector3.up*1.41f,.275f,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            }finally{controller.enabled=was;}
        }

        IEnumerator LegacyContinuousCheckpoint(string directory)
        {
            const int seed=7130781;
            var old=SlotFixtureSave(seed,18);old.mapVersion=1;old.terrainVersion=4;old.shopVersion=1;
            old.bridgeStyleVersion=1;old.urbanStyleVersion=4;old.worldLayoutVersion=5;
            old.noStarterBase=false;
            // Genuinely absent field in an actual old-format disk checkpoint; not just
            // assigning false to a new object. StorageRoot is this unique test directory.
            string bytes=JsonUtility.ToJson(old,true);
            bytes=Regex.Replace(bytes,@"(?m)^\s*""noStarterBase""\s*:\s*false,?\r?\n","");
            Check(!bytes.Contains("\"noStarterBase\""),ExtendedSurvivalTag+"fixture really predates noStarterBase field");
            string legacyPath=Path.Combine(directory,"expedition-"+seed+".json");
            File.WriteAllText(legacyPath,bytes);
            var original=SaveDisk.Read(seed);
            Check(original!=null&&!original.noStarterBase&&original.pack[Supplies.Wood]==18,
                ExtendedSurvivalTag+"old file really parsed with old base and inventory");
            var list=SaveDisk.WorldSlots();
            var imported=Array.Find(list,s=>s.Imported&&s.State!=null&&s.State.seed==seed);
            bool joined=imported.Id>0&&SelectFixtureWorld(imported.Id);
            Check(joined&&started&&world!=null&&world.HasStarterBase&&!state.noStarterBase&&
                state.pack[Supplies.Wood]==18&&GetRtDestinations().Exists(d=>d.Id=="rt_home"),
                ExtendedSurvivalTag+"real legacy save import/open retains the starting base, old inventory and RT");
            if(!joined||world==null)yield break;
            const string mark="078/extended/legacy-found";
            collected.Add(mark);known.Add(mark);state.pack[Supplies.Wood]=37;state.shifts=6;
            // Save a real surface position away from the legacy spawn using the existing
            // candidate sampler, not a synthetic height or a hard-coded random plaza.
            world.LoadAround(world.Base,true);Physics.SyncTransforms();
            bool was=controller.enabled;controller.enabled=false;
            bool landing=SurvivalLanding(world.Base,18,26,seed+7,out var feet);controller.enabled=was;
            Check(landing,ExtendedSurvivalTag+"legacy save has actual safe checkpoint terrain");
            if(!landing)yield break;
            Teleport(feet,17);clock=ShiftLength*.42f;float savedClock=clock;
            bool wrote=WriteCurrentCheckpoint();
            var saved=SaveDisk.ReadSlot(imported.Id).State;
            Check(wrote&&saved!=null&&saved.hasSavedWorldClock&&saved.hasSavedSurfacePosition&&
                Vector3.Distance(saved.savedSurfacePosition,feet)<.05f&&saved.pack[Supplies.Wood]==37&&
                saved.found.Contains(mark)&&saved.known.Contains(mark)&&!saved.noStarterBase,
                ExtendedSurvivalTag+"real checkpoint stores surface/clock/progress and legacy base flag");
            bool rejoined=SelectFixtureWorld(imported.Id);
            Check(rejoined&&world!=null&&world.HasStarterBase&&!state.noStarterBase&&state.shifts==6&&
                state.pack[Supplies.Wood]==37&&collected.Contains(mark)&&known.Contains(mark)&&
                Mathf.Abs(clock-savedClock)<.10f&&Vector3.Distance(PlayerPosition,feet)<3.6f&&SurvivalGroundProof(PlayerPosition),
                ExtendedSurvivalTag+"close and re-open slot resumes the real saved location, clock, base and progress");
            yield return null;
        }

        IEnumerator ContinuousCarDeath()
        {
            var originalWorld=world;var originalState=state;
            world.LoadAround(world.Base,true);world.RefreshVehicles(world.Base);Physics.SyncTransforms();
            var car=world.VehicleNear(world.Base,250f);
            Interaction door=car?car.GetComponentsInChildren<Interaction>(true).FirstOrDefault(d=>d.Kind==ActionKind.Vehicle&&d.Code!="road-repair"):null;
            bool boarded=door&&PhysicalUse(door)&&driving&&drivenCar==car&&!controller.enabled;
            Check(boarded,ExtendedSurvivalTag+"real driver door ray/F seats the player");
            if(!boarded)yield break;
            car.Damage=.314f;RememberVehicle(car);
            var record=car.Saved;if(record==null){Check(false,ExtendedSurvivalTag+"driver has actual saved vehicle record");yield break;}
            var savedPos=record.position;float savedDamage=record.damage;
            health=0;Lose();bool returned=RetryContinuousLanding();
            Check(returned&&ReferenceEquals(originalWorld,world)&&ReferenceEquals(originalState,state)&&
                !driving&&controller.enabled&&viewArms.gameObject.activeSelf&&seatedModel==null,
                ExtendedSurvivalTag+"death in real car clears seat/IK/camera and restores local controls");
            if(returned){
                var after=state.vehicles.FirstOrDefault(v=>v!=null&&v.id==record.id);
                Check(ReferenceEquals(record,after)&&Mathf.Abs(after.damage-savedDamage)<.005f&&
                    Vector3.Distance(after.position,savedPos)<.2f&&SurvivalGroundProof(PlayerPosition),
                    ExtendedSurvivalTag+"car death preserves existing vehicle record, damage and location");
            }
            yield return null;
        }

        IEnumerator ContinuousAttachedLabDeath()
        {
            if(world==null||!started||panel==Panel.Lost)yield break;
            var originalWorld=world;var originalState=state;
            var cells=world.ResearchSites;
            var cell=cells.Count>0?cells[0]:world.Sites.CellFor(SiteKind.Laboratory);
            var site=world.SiteCenter(cell.x,cell.y);world.LoadAround(site,true);Physics.SyncTransforms();
            var block=Array.Find(generated.GetComponentsInChildren<ResearchBlock>(),b=>(b.transform.position-site).sqrMagnitude<2);
            bool entered=block&&TestLabEntry(block.Access)&&OnResearchFloor&&openedBlock==block;
            Check(entered,ExtendedSurvivalTag+"real attached laboratory gate/F and physical walk enter chunk-owned B1");
            if(!entered)yield break;
            var room=interior;var rooms=block.Rooms;var before=state.clearance;
            health=0;Lose();bool returned=RetryContinuousLanding();
            Check(returned&&ReferenceEquals(originalWorld,world)&&ReferenceEquals(originalState,state)&&
                !Indoor&&controller.enabled&&ReferenceEquals(before,state.clearance)&&room.AttachedLab,
                ExtendedSurvivalTag+"attached lab death returns to same world without disposing lab progress");
            if(!returned)yield break;
            // Keep the already-open gate if the chunk is still resident. Walking
            // through it must re-establish B1 without manually assigning openedBlock,
            // enabling the old Access trigger, or teleporting into the lab volume.
            world.LoadAround(site,true);Physics.SyncTransforms();
            var same=Array.Find(generated.GetComponentsInChildren<ResearchBlock>(),b=>(b.transform.position-site).sqrMagnitude<2);
            if(same&&same==block){
                bool retainedGate=same.Rooms==rooms&&same.Fraction>=.4f&&same.Access&&!same.Access.gameObject.activeSelf;
                Check(retainedGate,ExtendedSurvivalTag+"same attached lab retains original open gate and rooms");
                Teleport(same.transform.position+Hv(0,.29f,-16.10f),0);
                Physics.SyncTransforms();
                bool reentered=retainedGate&&WalkLab(same.transform.position+Hv(0,.21f,-10.20f))&&
                    OnResearchFloor&&ReferenceEquals(interior,room)&&openedBlock==same;
                Check(reentered,ExtendedSurvivalTag+"walk through the already-open physical entrance re-enters the original lab");
            }else{
                bool reentered=same&&same.Access&&same.Access.gameObject.activeSelf&&TestLabEntry(same.Access)&&OnResearchFloor;
                Check(reentered,ExtendedSurvivalTag+"if chunk unloaded, real replacement gate remains physically re-enterable");
            }
            yield return null;
        }

        IEnumerator ContinuousPassengerDeath()
        {
            var oldWorld=world;var oldState=state;var rail=world?.RailTraffic;
            if(rail==null){Check(false,ExtendedSurvivalTag+"passenger fixture requires actual rail timetable");yield break;}
            const int train=0;
            Interaction door=null;SketchStop first=default;Transform carriage=null;
            for(int i=0;i<rail.StationCount;i++){
                first=rail.StationStop(i);LoadStopArea(first);
                var platform=first.Platform;Teleport(new Vector3(platform.x,world.DriveGround(platform.x,platform.y)+.3f,platform.y),0);
                rail.SetTrainPhaseForCheck(train,rail.StationPhase(i)+1.2f);
                yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();yield return null;
                carriage=rail.PassengerCar(train);Physics.SyncTransforms();
                if(carriage&&rail.TryBoardingStop(train,out var boarding)&&boarding.Index==first.Index&&TryBoardFromRealDeck(carriage,first,out door))break;
                door=null;
            }
            Check(door&&carriage,ExtendedSurvivalTag+"real train passenger entrance reachable from actual station deck");
            if(!door||!carriage)yield break;
            AdvanceInteraction(FindInteraction(),true,true,.02f);
            if(door.Hold>0&&holding==door)AdvanceInteraction(door,false,true,4+door.Hold);
            bool boarded=passengerRiding&&!controller.enabled&&!viewArms.gameObject.activeSelf;
            Check(boarded,ExtendedSurvivalTag+"actually seated through F on timetable train");
            if(!boarded)yield break;
            health=0;Lose();bool returned=RetryContinuousLanding();
            Check(returned&&!passengerRiding&&controller.enabled&&viewArms.gameObject.activeSelf&&
                ReferenceEquals(oldWorld,world)&&ReferenceEquals(oldState,state)&&ReferenceEquals(rail,world.RailTraffic)&&SurvivalGroundProof(PlayerPosition),
                ExtendedSurvivalTag+"passenger death resets seat/camera without replacing railway or simulation");
            yield return null;
        }

        IEnumerator ContinuousMetroDeath()
        {
            var oldWorld=world;var oldState=state;
            int site=SketchMetro.SiteIndices[0],target=SketchMetro.SiteIndices[1];
            bool platform=MetroEnterFromStreet(site,world.MetroEntry(site));
            Check(platform,ExtendedSurvivalTag+"walk real station stairs to actual platform");
            if(!platform)yield break;
            bool kiosk=MetroRealPress(ActionKind.MetroSchedule,site)&&panel==Panel.Metro&&SelectMetroDestination(target);
            Check(kiosk,ExtendedSurvivalTag+"real metro kiosk requests served destination");
            if(kiosk)CheckNativeMetroBody(ExtendedSurvivalTag+"legacy metro");
            if(!kiosk)yield break;
            yield return new WaitForSeconds(3.45f);
            var coach=metroCoach;
            bool boarded=MetroRealPress(ActionKind.MetroBoard,site)&&metroRiding&&!controller.enabled&&metroCoach==coach&&!viewArms.gameObject.activeSelf;
            Check(boarded,ExtendedSurvivalTag+"real train F boards actual moving metro coach");
            if(!boarded)yield break;
            health=0;Lose();bool returned=RetryContinuousLanding();
            Check(returned&&ReferenceEquals(oldWorld,world)&&ReferenceEquals(oldState,state)&&!metroRiding&&
                !metroScene&&!metroSound&&controller.enabled&&SurvivalGroundProof(PlayerPosition),
                ExtendedSurvivalTag+"metro death releases real coach/audio and revives on supported exterior");
            Check(returned&&viewArms.gameObject.activeSelf,ExtendedSurvivalTag+"metro death restores actual on-foot view arms and local FP skin visibility");
            yield return null;
        }
    }
}
