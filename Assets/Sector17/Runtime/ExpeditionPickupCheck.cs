using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        void CaptureTruck(string name)
        {
            const int w=1280,h=720;
            var old=eye.targetTexture;
            var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var frame=new Texture2D(w,h,TextureFormat.RGB24,false);
            try{
                eye.targetTexture=rt;
                eye.Render();
                eye.Render();
                RenderTexture.active=rt;
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                var folder=Path.Combine(Application.temporaryCachePath,"PlayerCheck");
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder,"expedition-pickup-"+name+".png"),frame.EncodeToPNG());
            }finally{
                eye.targetTexture=old;
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(frame);
            }
        }

        IEnumerator VerifyExpeditionPickup()
        {
            const int seed=874321;
            verifySketchWorld=true;
            verifyTerrainVersion=4;
            verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;
            verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);
            SubmitSummonCheck("creative on");
            SubmitSummonCheck("time 12:00");
            SubmitSummonCheck("creative off");
            yield return null;
            SketchDriveCar Truck() => Array.Find(generated.GetComponentsInChildren<SketchDriveCar>(true),
                v=>v.Id==ZoneWorld.PickupId);
            bool Aim(SketchDriveCar truck, float distance = 1.35f)
            {
                foreach(var door in truck.GetComponentsInChildren<Interaction>()){
                    if(door.Kind!=ActionKind.Vehicle)continue;
                    var outward=Vector3.ProjectOnPlane(door.transform.position-truck.transform.position,Vector3.up).normalized;
                    if(!NoclipGroundAt(door.transform.position+outward*distance,out var feet))continue;
                    if(TransportAim(door,feet))return true;
                }
                return false;
            }
            var car=Truck();
            Check(car && car.Pickup && !car.Pickup.enabled && car.GetComponent<Rigidbody>().isKinematic &&
                Vector3.Distance(world.Base,car.transform.position)<18,"pickup: parked at starting post");
            if(!car)yield break;
            var parked=car.transform.position;
            var view=parked+new Vector3(3.65f,0,-4.2f);
            var toward=parked-view;
            Teleport(new Vector3(view.x,world.Height(view.x,view.z)+.15f,view.z),Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg);
            noticeUntil=0;
            yield return null;
            CaptureTruck("parked");

            Check(Aim(car,.42f),"pickup: close approach at cab");
            bool aimed=Aim(car);
            Check(aimed,"pickup: driver door reachable through interaction ray");
            if(!aimed)yield break;
            var hit=FindInteraction();
            AdvanceInteraction(hit,false,false,.02f);
            noticeUntil=0;
            CaptureTruck("door");
            AdvanceInteraction(FindInteraction(),true,true,.02f);
            Check(drivenCar==car && !controller.enabled && car.Pickup.enabled && !viewArms.gameObject.activeSelf,
                "pickup: seat owns input and hides walking hands");
            if(!driving)yield break;
            DrivePickup(Vector2.zero,false,true,false);
            Check(car.Pickup.HeadlightsOn,"pickup: headlights toggle independently of exit");
            float start=Time.time;
            while(Time.time-start<1.6f){
                DrivePickup(Vector2.up,false,false,false);
                yield return null;
            }
            float trip=Vector3.Distance(parked,car.transform.position);
            Debug.Log($"Pickup telemetry: trip={trip:F2}, speed={car.Pickup.SpeedKmh:F1}, position={car.transform.position}");
            Check(trip>1.5f && car.Pickup.SpeedKmh>6 && !ExitVehicle() && driving,
                "pickup: physical drive and exit interlock at speed");
            noticeUntil=0;
            CaptureTruck("driver");
            float heading=car.Yaw;
            start=Time.time;
            while(Time.time-start<.54f){
                DrivePickup(new Vector2(.64f,.5f),false,false,false);
                yield return null;
            }
            Check(Mathf.Abs(Mathf.DeltaAngle(heading,car.Yaw))>1.5f,"pickup: steering changes heading");
            start=Time.time;
            while(car.Pickup.SpeedKmh>2 && Time.time-start<5){
                DrivePickup(Vector2.zero,true,false,false);
                yield return null;
            }
            Check(ExitVehicle() && controller.enabled && !driving && !car.Pickup.enabled &&
                !car.Pickup.HeadlightsOn && viewArms.gameObject.activeSelf,"pickup: brake, exit, restore hands and park");
            if(driving)yield break;
            var stop=car.transform.position;
            float deadline=Time.realtimeSinceStartup+2;
            do { yield return null; } while(!controller.isGrounded && Time.realtimeSinceStartup<deadline);
            Debug.Log($"Pickup exit: grounded={controller.isGrounded}, feet={PlayerPosition}, drift={Vector3.Distance(stop,car.transform.position):F4}");
            Check(controller.isGrounded && Vector3.Distance(stop,car.transform.position)<.01f,"pickup: grounded exit, truck stays parked");
            CaptureTruck("exit");
            Check(Aim(car),"pickup: can approach again");
            AdvanceInteraction(FindInteraction(),true,true,.02f);
            Check(drivenCar==car && ExitVehicle(),"pickup: re-enter and exit");
            TransportAt(world.Base);
            string result=SubmitSummonCheck("summon car rustcar");
            Debug.Log("Pickup command: "+result);
            var spawned=world.LastSummonedCar;
            Check(spawned && spawned.Pickup && spawned.TestSpawned && !spawned.Pickup.enabled &&
                world.SummonedCarCount==1 && Aim(spawned),"pickup: console spawns usable second truck");
            if(spawned){
                AdvanceInteraction(FindInteraction(),true,true,.02f);
                Check(drivenCar==spawned && !car.Pickup.enabled,"pickup: only summoned truck takes control");
                if(drivenCar==spawned){
                    start=Time.time;
                    while(Time.time-start<1.1f){
                        DrivePickup(Vector2.down,false,false,false);
                        yield return null;
                    }
                    Check(spawned.Pickup.Gear<0 && spawned.Pickup.ForwardSpeed<-.5f,
                        "pickup: summoned truck engages reverse and moves backwards");
                }
                if(driving)ExitVehicle(true);
            }
            SubmitSummonCheck("despawn cars");
            SubmitSummonCheck("summon car пикап17");
            Check(world.SummonedCarCount==1 && world.LastSummonedCar && world.LastSummonedCar.Pickup,
                "pickup: Russian summon alias");
            SubmitSummonCheck("despawn cars");
            Check(world.SummonedCarCount==0 && car && state.vehicles.FindAll(v=>v.id==ZoneWorld.PickupId).Count==1 &&
                !state.vehicles.Exists(v=>v.id.StartsWith("test-car/")) && SaveDisk.Write(state),"pickup: cleanup isolates test spawns");
            Begin(seed,-1,respawn:true);
            var restored=Truck();
            Check(restored && Vector3.Distance(restored.transform.position,stop)<.05f && !driving &&
                world.SummonedCarCount==0,"pickup: continue restores parking position");
            // Simulate upgrading an old save whose jeep was parked in the future pickup bay.
            state.vehicles.RemoveAll(v => v != null && (v.id == ZoneWorld.PickupId || v.id == "car/0"));
            var oldBay = new Vector3(9.3f, world.DriveGround(9.3f, 13.1f) + .035f, 13.1f);
            state.vehicles.Add(new VehicleRecord { id = "car/0", position = oldBay, yaw = 180f });
            bool wroteOld = SaveDisk.Write(state);
            Begin(seed, -1, respawn: true);
            var upgraded = Truck();
            var oldJeep = Array.Find(generated.GetComponentsInChildren<SketchDriveCar>(true), c => c.Id == "car/0");
            Check(wroteOld && upgraded && oldJeep && Vector3.Distance(oldJeep.transform.position,oldBay) < .02f &&
                !upgraded.Collider.bounds.Intersects(oldJeep.Collider.bounds) &&
                state.vehicles.FindAll(v=>v!=null && v.id==ZoneWorld.PickupId).Count==1,
                "pickup: old save keeps its jeep and receives a distinct free parking bay");
            yield return VerifyVehicleSummon();
        }
    }
}
