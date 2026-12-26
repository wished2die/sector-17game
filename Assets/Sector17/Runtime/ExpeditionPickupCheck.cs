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

        // Convert every enabled model renderer's local bounds to the pickup's physical axes,
        // not a rotated world AABB (which would incorrectly count orientation as size).
        static Bounds PickupRendererBounds(SketchDriveCar truck)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var renderer in truck.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled) continue;
                var matrix = truck.transform.worldToLocalMatrix * renderer.localToWorldMatrix;
                var b = renderer.localBounds;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var p = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,new Vector3(x,y,z)));
                    if (first) { bounds = new Bounds(p,Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
            }
            return bounds;
        }

        static Bounds PickupSolidBounds(SketchDriveCar truck)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var part in truck.GetComponentsInChildren<BoxCollider>())
            {
                if (!part.enabled || part.isTrigger) continue;
                var matrix = truck.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var extents = part.size * .5f;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var p = matrix.MultiplyPoint3x4(part.center + Vector3.Scale(extents,new Vector3(x,y,z)));
                    if (first) { bounds = new Bounds(p,Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
            }
            return bounds;
        }

        void VerifyPickupDimensions(SketchDriveCar truck)
        {
            var dimensions = PickupRendererBounds(truck).size;
            var hull = PickupSolidBounds(truck).size;
            var body = truck.GetComponent<Rigidbody>();
            Debug.Log($"Pickup dimensions: length={dimensions.z:F3}m, width={dimensions.x:F3}m, height={dimensions.y:F3}m, solid hull={hull}, mass={body.mass:F0}kg");
            Check(Vector3.Distance(truck.transform.lossyScale,Vector3.one)<.001f &&
                dimensions.z>=5.05f && dimensions.z<=5.50f &&
                dimensions.x>=2.02f && dimensions.x<=2.30f &&
                dimensions.y>=1.88f && dimensions.y<=2.30f,
                "pickup: full-size visual geometry in metres without scaling the rigidbody root");
            Check(body.mass>=1650 && body.mass<=2400 && hull.z>=4.90f && hull.z<=5.50f &&
                hull.x>=1.75f && hull.x<=2.30f && hull.y>=1.40f,
                "pickup: solid chassis follows full-size body rather than old miniature collision");
            var wheels = truck.GetComponentsInChildren<WheelCollider>(true);
            bool validWheels = wheels.Length==4 && truck.Wheels!=null && truck.Wheels.Length==4;
            int front=0,rear=0,left=0,right=0;
            foreach (var wheel in wheels)
            {
                var point=truck.transform.InverseTransformPoint(wheel.transform.TransformPoint(wheel.center));
                if(point.z>1.45f && point.z<1.85f)front++;
                if(point.z< -1.45f && point.z> -1.85f)rear++;
                if(point.x< -.78f && point.x> -1.00f)left++;
                if(point.x> .78f && point.x<1.00f)right++;
                bool match=false;
                foreach(var mesh in truck.Wheels ?? Array.Empty<Transform>())
                {
                    if(!mesh)continue;
                    var m=truck.transform.InverseTransformPoint(mesh.position);
                    if(Mathf.Abs(m.x-point.x)<.10f && Mathf.Abs(m.z-point.z)<.10f &&
                        Mathf.Abs(m.y-point.y)<.45f)match=true;
                }
                validWheels &= Mathf.Abs(wheel.radius-.50f)<.03f &&
                    Mathf.Abs(wheel.suspensionDistance-.35f)<.03f &&
                    Vector3.Distance(wheel.transform.lossyScale,Vector3.one)<.001f && match;
                Debug.Log($"Pickup wheel: {wheel.name}, axle={point}, radius={wheel.radius:F2}m, travel={wheel.suspensionDistance:F2}m, mesh aligned={match}");
            }
            Check(validWheels && front==2 && rear==2 && left==2 && right==2,
                "pickup: four correctly sized physical wheels with real wheelbase, track and aligned visual hubs");
            int doors=0;
            bool driverSide=false,passengerSide=false;
            foreach(var door in truck.GetComponentsInChildren<Interaction>())
            {
                if(door.Kind!=ActionKind.Vehicle)continue;
                var p=truck.transform.InverseTransformPoint(door.transform.position);
                var panel=door.GetComponent<BoxCollider>();
                if(panel && panel.enabled && panel.isTrigger && Mathf.Abs(p.x)>.80f &&
                    Mathf.Abs(p.x)<1.02f && p.y>.38f && p.y<.53f &&
                    panel.size.y>=1.30f && panel.size.z>=1.45f)
                {
                    doors++;
                    driverSide |= p.x<0; passengerSide |= p.x>0;
                }
            }
            Check(doors==2 && driverSide && passengerSide,
                "pickup: both door interaction panels match enlarged cabin");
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
            VerifyPickupDimensions(car);
            var parked=car.transform.position;
            var view=parked+new Vector3(3.65f,0,-4.2f);
            var toward=parked-view;
            Teleport(new Vector3(view.x,world.Height(view.x,view.z)+.15f,view.z),Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg);
            noticeUntil=0;
            yield return null;
            CaptureTruck("parked");
            // Also record a wider comparison image so the enlarged body is not cropped.
            var wide=parked+new Vector3(-4.8f,0,-6.2f);
            var wideToward=parked-wide;
            Teleport(new Vector3(wide.x,world.Height(wide.x,wide.z)+.15f,wide.z),
                Mathf.Atan2(wideToward.x,wideToward.z)*Mathf.Rad2Deg);
            yield return null;
            CaptureTruck("parked-wide");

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
            var cameraHeight=eye.transform.position.y-world.DriveGround(eye.transform.position.x,eye.transform.position.z);
            Debug.Log($"Pickup driver eye: height above road={cameraHeight:F3}m");
            Check(car.Seat && Vector3.Distance(eye.transform.position,car.Seat.position)<.06f &&
                cameraHeight>=1.65f && cameraHeight<=2.15f,
                "pickup: realistic elevated driver eye matches the full-size seat");
            DrivePickup(Vector2.zero,false,true,false);
            Check(car.Pickup.HeadlightsOn,"pickup: headlights toggle independently of exit");
            if(!Application.isBatchMode&&Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-driver-visual077")>=0)
            {
                // Explicit standalone visual fixture: use the same validated real entry above,
                // and do not advance the old physics regression after waiting for animation.
                // The actual main-world seated avatar, its animator and rim-bound hand IK must run on
                // rendered frames. Use the same switch as the physical C binding and return to driving.
                float until=Time.realtimeSinceStartup+2.0f;
                while(Time.realtimeSinceStartup<until){DrivePickup(Vector2.zero,true,false,false);yield return null;}
                Check(seatedAnimator&&seatedAnimator.isHuman&&seatedHands&&seatedHands.IsBound&&seatedHands.AppliedFrames>0&&seatedHands.Weight>.8f,
                    "077 main-world seated humanoid/real steering-wheel IK is evaluated");
                float priorLook=driverLook;driverLook=85f;
                ToggleDriverView();SeatDriver(car);yield return null;
                var head=seatedModel?Array.Find(seatedModel.GetComponentsInChildren<SkinnedMeshRenderer>(true),r=>r.name=="Head_Mesh"):null;
                Check(outsideDriverView&&head&&head.enabled&&(eye.cullingMask&(1<<head.gameObject.layer))!=0&&Vector3.Distance(eye.transform.position,car.Seat.position)>.35f,
                    "077 main-world external driving camera renders the seated detailed head");
                if(SurvivorLooks088.Ready)Check(seatedModel==dWorld&&SurvivorLooks088.Ready.Matches(seatedModel,state.dFace,state.dSkin,state.dHair),LookProof+"actual seated driver retains selected face and shared skin atlases");
                yield return CaptureFrame("077-expedition-seated-driver");
                ToggleDriverView();driverLook=priorLook;SeatDriver(car);
                Check(ExitVehicle()&&!driving&&controller.enabled,"077 independent safe exit restores the player controller");
                yield break;
            }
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
            var feetLocal=car.transform.InverseTransformPoint(PlayerPosition);
            var hullAtExit=PickupRendererBounds(car);
            Check(feetLocal.x<hullAtExit.min.x-.05f || feetLocal.x>hullAtExit.max.x+.05f ||
                feetLocal.z<hullAtExit.min.z-.05f || feetLocal.z>hullAtExit.max.z+.05f,
                "pickup: stopped driver lands clear of the enlarged body and tyres");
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
                VerifyPickupDimensions(spawned);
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
            // Exercise a pre-0.45 record: preserve its horizontal parking position, yaw and
            // radio, correct the former ride height once, and never raise it again on reload.
            var scaleRecord=state.vehicles.Find(v=>v!=null && v.id==ZoneWorld.PickupId);
            if(scaleRecord!=null)
            {
                var oldPickupHeight=scaleRecord.position-Vector3.up*.23f;
                var oldYaw=scaleRecord.yaw;
                scaleRecord.position=oldPickupHeight;
                scaleRecord.pickupScaleVersion=0;
                scaleRecord.radio=2;
                bool wroteScale=SaveDisk.Write(state);
                Begin(seed,-1,respawn:true);
                var migrated=Truck();
                var migratedRecord=state.vehicles.Find(v=>v!=null && v.id==ZoneWorld.PickupId);
                var raised=oldPickupHeight+Vector3.up*.23f;
                Check(wroteScale && migrated && migratedRecord!=null &&
                    migratedRecord.pickupScaleVersion==1 && migratedRecord.radio==2 &&
                    Vector3.Distance(migrated.transform.position,raised)<.06f &&
                    Mathf.Abs(Mathf.DeltaAngle(migrated.Yaw,oldYaw))<.5f,
                    "pickup: old pickup record adopts the new ride height without losing parking or radio");
                bool persistedScale=SaveDisk.Write(state);
                Begin(seed,-1,respawn:true);
                var loadedAgain=Truck();
                Check(persistedScale && loadedAgain &&
                    Vector3.Distance(loadedAgain.transform.position,raised)<.06f,
                    "pickup: scale migration is not applied twice on subsequent Continue");
            }else Check(false,"pickup: persistent pickup record required for scale migration check");
            // Simulate upgrading an old save whose jeep was parked in the future pickup bay.
            state.vehicles.RemoveAll(v => v != null && (v.id == ZoneWorld.PickupId || v.id == "car/0"));
            var oldBay = new Vector3(parked.x, world.DriveGround(parked.x, parked.z) + .035f, parked.z);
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
