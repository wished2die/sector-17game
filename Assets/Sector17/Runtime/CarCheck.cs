using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // StepCar drives the original jeep. Nearby fleet vehicles use a
        // separate WheelCollider controller with its own physical checks.
        SketchDriveCar StarterJeepForCheck() =>
            Array.Find(generated.GetComponentsInChildren<SketchDriveCar>(true),
                car=>car.Id=="car/0" && !car.Pickup && (car.transform.position-world.Base).sqrMagnitude<=18f*18f);

        IEnumerator VerifyCars()
        {
            var initialCars=generated.GetComponentsInChildren<SketchDriveCar>(true);
            var car=StarterJeepForCheck();
            Check(car!=null && initialCars.Length>=2 &&
                Vector2.Distance(new Vector2(car.transform.position.x,car.transform.position.z),new Vector2(world.Base.x,world.Base.z))<18,
                "car: working starter vehicle is nearby and the region has other vehicles");
            if(car==null) yield break;
            string id=car.Id;
            var parked=car.transform.position;
            Vector3 right=Vector3.ProjectOnPlane(car.transform.right,Vector3.up).normalized;
            Vector3 forward=Vector3.ProjectOnPlane(car.transform.forward,Vector3.up).normalized;
            var door=Array.Find(car.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Vehicle);
            Check(car.GetComponentInChildren<MeshRenderer>()!=null && car.Collider!=null && car.Collider.enabled &&
                !car.Collider.isTrigger && car.Seat!=null && door!=null,"car: starter has real model, solid collider, seat and door interaction");
            if(door==null || car.Seat==null || car.Collider==null) yield break;

            void StandAndLook(Vector3 view,Vector3 aim)
            {
                view.y=world.Height(view.x,view.z)+.24f;
                var heading=aim-view;
                Teleport(view,Mathf.Atan2(heading.x,heading.z)*Mathf.Rad2Deg);
                Vector3 look=aim-eye.transform.position;
                pitch=-Mathf.Atan2(look.y,new Vector2(look.x,look.z).magnitude)*Mathf.Rad2Deg;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                Physics.SyncTransforms();
            }
            SelectBelt(BeltCount-1);
            noticeUntil=0;clock=ShiftLength*.36f;UpdateAmbience();
            StandAndLook(parked + right*4.9f + forward*5.2f,parked+Vector3.up*.92f);
            yield return CaptureFrame("sketch-car-parked");

            // Read the same ray and submit through the same interaction handler as a physical F.
            Vector3 outward=Vector3.ProjectOnPlane(door.transform.position-car.transform.position,Vector3.up).normalized;
            if(outward.sqrMagnitude<.5f)outward=-right;
            StandAndLook(door.transform.position+outward*1.35f,door.transform.position);
            var aimed=FindInteraction();
            Check(aimed==door,"car: the actual interaction ray can target the driver door");
            AdvanceInteraction(aimed==door?aimed:door,true,true,.02f);
            Check(driving && drivenCar==car && !controller.enabled &&
                Vector3.Distance(eye.transform.position,car.Seat.position)<1.2f,"car: F seats the player and disables the walking controller");
            if(!driving) yield break;

            void Drive(float steer,float throttle,int steps,bool brake=false,float dt=.025f)
            {for(int i=0;i<steps;i++) StepCar(new Vector2(steer,throttle),dt,brake);}
            var before=car.transform.position;
            Drive(0,1,38);
            Check(Vector3.Dot(car.transform.position-before,forward)>1.05f && car.Speed>1 &&
                Vector3.Distance(eye.transform.position,car.Seat.position)<1.25f,
                "car: throttle accelerates the real vehicle and the seated camera follows");
            var steering=car.SteeringWheel;
            var top=steering==null?null:steering.Find("Верх руля");
            var hubView=steering==null?Vector3.zero:eye.WorldToViewportPoint(steering.position);
            var topView=top==null?Vector3.zero:eye.WorldToViewportPoint(top.position);
            Check(steering!=null && top!=null && steering.GetComponentInChildren<MeshRenderer>()!=null &&
                hubView.z>0 && hubView.x>.32f && hubView.x<.68f && hubView.y>.13f && hubView.y<.46f &&
                topView.z>0 && topView.y>hubView.y+.09f && topView.y<.64f,
                "car: rendered steering wheel hub and rim are visible with the driver's view centered");
            var straightWheel=steering==null?Quaternion.identity:steering.localRotation;
            yield return CaptureFrame("sketch-car-driving");
            Check(!viewArms.gameObject.activeSelf,"car: combat hands stay hidden in the driver cockpit");
            float oldHeading=car.transform.eulerAngles.y;
            Drive(.63f,.78f,23);
            Check(Mathf.Abs(Mathf.DeltaAngle(car.transform.eulerAngles.y,oldHeading))>1.2f &&
                steering!=null && Quaternion.Angle(straightWheel,steering.localRotation)>2,
                "car: input steers the moving body and rotates the visible steering wheel");
            float running=Mathf.Abs(car.Speed);
            Drive(0,0,35,true);
            Check(running>1f && Mathf.Abs(car.Speed)<Mathf.Max(.22f,running*.35f),
                "car: handbrake reduces speed");
            before=car.transform.position; var nose=car.transform.forward;
            Drive(0,-1,35);
            Check(car.Speed<-.45f && Vector3.Dot(car.transform.position-before,nose)<-.45f,
                "car: reverse drives the rendered vehicle backwards");

            // Keep the collision check local and reproducible with a genuine solid shape.
            Drive(0,0,40,true);
            before=car.transform.position;
            nose=Vector3.ProjectOnPlane(car.transform.forward,Vector3.up).normalized;
            var wall=art.Box(generated,"Проверка машины · преграда",before+nose*5.1f+Vector3.up*1.24f,
                new Vector3(8,3,.52f),art.Concrete,true);
            wall.transform.rotation=Quaternion.LookRotation(nose,Vector3.up);
            Physics.SyncTransforms();
            Drive(0,1,90);
            Check(Vector3.Dot(car.transform.position-before,nose)<4.4f,
                "car: an actual solid obstacle stops the vehicle instead of clipping through");
            wall.SetActive(false);Destroy(wall);
            Drive(0,0,56,true);

            // Use the real southern dirt road for sustained driving: an arbitrary line from the post
            // can correctly hit a tree. The earlier assertions already drove from native parking.
            var route=world.Sketch.Roads[5];
            var arcs=new float[route.Length];
            for(int j=1;j<route.Length;j++)arcs[j]=arcs[j-1]+Vector2.Distance(route[j-1],route[j]);
            Vector2 PointAt(float meters)
            {
                meters=Mathf.Clamp(meters,0,arcs[arcs.Length-1]);
                int i=1;while(i<arcs.Length-1 && arcs[i]<meters)i++;
                return Vector2.Lerp(route[i-1],route[i],(meters-arcs[i-1])/Mathf.Max(.001f,arcs[i]-arcs[i-1]));
            }
            float ClosestDistance(Vector2 position)
            {
                float best=float.MaxValue,where=0;
                for(int j=1;j<route.Length;j++)
                {
                    Vector2 v=route[j]-route[j-1];
                    float t=Mathf.Clamp01(Vector2.Dot(position-route[j-1],v)/Mathf.Max(.001f,v.sqrMagnitude));
                    float err=(route[j-1]+v*t-position).sqrMagnitude;
                    if(err<best){best=err;where=Mathf.Lerp(arcs[j-1],arcs[j],t);}
                }
                return where;
            }
            var roadStart=PointAt(65);
            var heading=PointAt(76)-roadStart;
            Vector3 departure=new Vector3(roadStart.x,world.DriveGround(roadStart.x,roadStart.y)+.035f,roadStart.y);
            car.Yaw=Mathf.Atan2(heading.x,heading.y)*Mathf.Rad2Deg;
            car.transform.SetPositionAndRotation(departure,Quaternion.Euler(0,car.Yaw,0));
            Physics.SyncTransforms();
            world.LoadAround(departure,true);
            Physics.SyncTransforms();
            Drive(0,0,1,true);
            float maxSpeed=0;
            for (int i=0;i<48;i++)
            {
                for(int j=0;j<5;j++)
                {
                    Vector3 pos=car.transform.position;
                    Vector2 at=new Vector2(pos.x,pos.z);
                    float progress=ClosestDistance(at);
                    var look=PointAt(progress+Mathf.Lerp(7,19,Mathf.Abs(car.Speed)/30))-at;
                    float targetYaw=Mathf.Atan2(look.x,look.y)*Mathf.Rad2Deg;
                    float steer=Mathf.Clamp(Mathf.DeltaAngle(car.Yaw,targetYaw)/17,-1,1);
                    Drive(steer,1,1,false,.05f);
                    maxSpeed=Mathf.Max(maxSpeed,car.Speed);
                }
                yield return null;
            }
            var destination=car.transform.position;
            bool streamed=false;
            float deadline=Time.realtimeSinceStartup+3;
            do
            {
                yield return null;
                Physics.SyncTransforms();
                var surfaces=Physics.RaycastAll(destination+Vector3.up*70,Vector3.down,120,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                streamed=Array.Exists(surfaces,h=>h.collider.GetComponent<BenchGround>()!=null);
            }
            while(!streamed && Time.realtimeSinceStartup<deadline);
            float trip=Vector2.Distance(new Vector2(destination.x,destination.z),roadStart);
            Debug.Log($"Sector 17 car route telemetry: traveled={trip:F1} m; max speed={maxSpeed:F1} m/s; destination terrain={streamed}");
            Check(trip>95 && maxSpeed>16 && world.Coordinate(destination)!=world.Coordinate(departure) && streamed && driving,
                "car: high-speed driving streams collidable ground through multiple chunks");
            Drive(0,0,120,true);
            bool outOfCar=ExitVehicle();
            Check(outOfCar && !driving && controller.enabled && Vector3.Distance(PlayerPosition,car.transform.position)<6,
                "car: safe exit restores the walking controller next to the parked vehicle");
            deadline=Time.realtimeSinceStartup+1.7f;
            while(!controller.isGrounded && Time.realtimeSinceStartup<deadline) yield return null;
            Check(controller.isGrounded,"car: grounded walking resumes after exit");

            Vector3 lastPosition=car.transform.position;float lastYaw=car.transform.eulerAngles.y;
            Check(state.vehicles!=null && state.vehicles.FindAll(v=>v.id==id).Count==1 &&
                state.vehicles.Exists(v=>v.id==id && Vector3.Distance(v.position,lastPosition)<1f) && SaveDisk.Write(state),
                "car: one saved parking record for the moved vehicle");
            int persistedSeed=state.seed;
            Begin(persistedSeed,-1,respawn:true);
            var rebuilt=generated.GetComponentsInChildren<SketchDriveCar>(true);
            var restored=Array.Find(rebuilt,v=>v.Id==id);
            Check(!driving && rebuilt.Length==initialCars.Length && Array.FindAll(rebuilt,v=>v.Id==id).Length==1 &&
                restored!=null && Vector3.Distance(restored.transform.position,lastPosition)<1f &&
                Mathf.Abs(Mathf.DeltaAngle(restored.transform.eulerAngles.y,lastYaw))<3,
                "car: continue restores the same parked vehicle once, with its position and heading");
        }
    }
}