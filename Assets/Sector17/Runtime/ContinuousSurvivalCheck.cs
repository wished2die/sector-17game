using System.Collections;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyContinuousSurvival()
        {
            // Existing test sandbox, no production save or external network connection.
            if(!started){verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;Begin(781433,RandomRole(),true,true);}
            Check(started&&state!=null&&world!=null,"078 fixture started");
            if(!started||world==null)yield break;
            bool oldHasBase=world.HasStarterBase;
            var oldWorld=world;var oldGenerated=generated;var oldState=state;var oldOutdoors=outdoors;
            var oldPack=state.pack;var oldDevices=state.devices;var oldVehicles=state.vehicles;
            const string sample="078/continuous-survival-test";
            bool added=collected.Add(sample);
            var priorClock=clock;var priorPosition=PlayerPosition;
            health=0;Lose();
            Check(panel==Panel.Lost&&ContinuousRespawnPending,"078 death queues transition, does not recreate world");
            Check(oldGenerated==generated&&ReferenceEquals(oldWorld,world)&&ReferenceEquals(oldState,state),"078 no Begin/world disposal on death");
            var finish=TryContinuousRespawn();
            Check(finish,"078 fixture contains a safe physical respawn");
            if(finish)
            {
                Check(!Indoor&&controller.enabled&&health>0&&panel!=Panel.Lost&&!ContinuousRespawnPending,"078 live surface pawn restored");
                Check(ReferenceEquals(oldOutdoors,outdoors)&&ReferenceEquals(oldPack,state.pack)&&ReferenceEquals(oldVehicles,state.vehicles)&&ReferenceEquals(oldDevices,state.devices),"078 simulation, inventory, vehicles and build records retained");
                Check(collected.Contains(sample)&&Mathf.Abs(clock-priorClock)<.01f,"078 collected state & solar clock unchanged");
                Check((PlayerPosition-priorPosition).sqrMagnitude>4f&&world.HasStarterBase==oldHasBase,"078 new spawn is different; legacy base flag retained");
                Check(ExteriorAllows(PlayerPosition,PlayerBoundaryMargin),"078 physical spawn within playable world");
                var instance=world;
                clock=ShiftLength-.01f;lastNight=Night;AdvanceShiftClock(.12f);
                Check(clock<.1f&&ReferenceEquals(instance,world)&&panel!=Panel.Debrief,"078 midnight wraps without ending expedition");
            }
            // Explicitly test the retry branch's independent clock. A dead host does not stop world time.
            if(finish)
            {
                float beforeDeadClock=clock;QueueSurvivalRespawn();health=0;Open(Panel.Lost);
                TickDeadContinuousWorld(.04f);
                Check(Mathf.Repeat(clock-beforeDeadClock,ShiftLength)>.006f&&Mathf.Repeat(clock-beforeDeadClock,ShiftLength)<.016f&&ReferenceEquals(oldWorld,world),
                    "078 failed safe-landing wait advances world time while pawn is dead");
                Check(TryContinuousRespawn(),"078 dead retry can return without recreating prior world");

                // Use the real existing hub and its actual door, not a synthetic collider or a mock room.
                const string roomKey="078-review-real-hub";
                var car=world.VehicleNear(world.Base,250f);
                VehicleRecord carRecord=null;Vector3 carPosition=default;float carDamage=0;
                if(car){car.Damage=.314f;RememberVehicle(car);carRecord=car.Saved;carPosition=car.transform.position;carDamage=car.Damage;}
                MoveTo(Location.Wing,roomKey);
                var oldRoom=interior;var door=oldRoom.Structure.GetComponentsInChildren<Interaction>(true)
                    .Select(x=>x.Door).FirstOrDefault(d=>d!=null);
                Check(door!=null,"078 real hub has a gameplay door fixture");
                if(door!=null){door.Open=true;door.Tick(1f);}
                health=0;Lose();
                bool indoorReturn=TryContinuousRespawn();
                Check(indoorReturn&&!Indoor&&ReferenceEquals(oldWorld,world)&&!oldRoom.Structure.gameObject.activeSelf,
                    "078 actual interior death exits to same surface and hides rather than destroys room");
                if(indoorReturn)
                {
                    if(carRecord!=null)Check(ReferenceEquals(car.Saved,carRecord)&&Mathf.Abs(car.Damage-carDamage)<.0001f&&
                        (car.transform.position-carPosition).sqrMagnitude<.0001f,
                        "078 actual vehicle object, saved record, position and damage survive an interior death");
                    MoveTo(Location.Wing,roomKey);
                    Check(ReferenceEquals(oldRoom,interior)&&door!=null&&door.Open,
                        "078 re-entry resumes the same actual interior and its open door");
                    if(Indoor)Leave();
                }
            }
            if(added)collected.Remove(sample);
            // Old JSON's absent noStarterBase field remains false; new explicit flag round-trips.
            var fixture=JsonUtility.FromJson<ExpeditionSave>("{\"seed\":5,\"version\":1}");
            Check(!fixture.noStarterBase,"078 legacy save defaults to retained starting base");
            fixture.noStarterBase=true;
            Check(JsonUtility.FromJson<ExpeditionSave>(JsonUtility.ToJson(fixture)).noStarterBase,"078 new layout choice round-trips without changing save version");
            BackToTitle();verifyNoStarterBase=true;Begin(781433,RandomRole(),true,true);
            Check(world!=null&&!world.HasStarterBase&&state.noStarterBase,"078 newly generated test world has no starter base");
            Check(!GetRtDestinations().Exists(d=>d.Id=="rt_home"),"078 new world cannot select removed base from RT directory");
            yield return null;
        }
    }
}
