using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string SummonProof="summon car: ";

        string SubmitSummonCheck(string command)
        {
            Open(Panel.Console);
            consoleInput=command;
            SubmitConsoleCommand();
            string result=consoleResult;
            Open(null);
            return result;
        }

        bool TransportAim(Interaction action,Vector3 feet)
        {
            if(action==null)return false;
            var ray=action.transform.position-feet;
            Teleport(feet,Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg);
            ray=action.transform.position-eye.transform.position;
            pitch=-Mathf.Atan2(ray.y,Mathf.Sqrt(ray.x*ray.x+ray.z*ray.z))*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
            return FindInteraction()==action;
        }

        void TransportAt(Vector3 point,float facing=0)
        {
            world.LoadAround(point,true);Physics.SyncTransforms();Teleport(point,facing);
        }

        bool TestSummonSplashFree(SketchDriveCar car,int style,Vector3 near)
        {
            if(!car || !car.TestSpawned || car.Style!=style || car.Saved!=null || car.Collider==null ||
                !car.Collider.enabled || car.Collider.isTrigger || car.Seat==null || car.GetComponentInChildren<MeshRenderer>()==null)return false;
            var p=car.transform.position;
            if(Vector3.Distance(near,p)<2.4f || Vector3.Distance(near,p)>24.5f)return false;
            var body=car.Collider.bounds;
            foreach(var pos in new[]{p,body.min,body.max,new Vector3(body.min.x,p.y,body.max.z),new Vector3(body.max.x,p.y,body.min.z)})
                if(world.Sketch.Water(FlatPoint(pos))>=0)return false;
            return Mathf.Abs(world.DriveGround(p.x,p.z)-p.y)<.45f;
        }

        bool DriveSummonedWithRealDoor(SketchDriveCar car)
        {
            if(!car)return false;
            foreach(var door in car.GetComponentsInChildren<Interaction>())
            {
                if(door.Kind!=ActionKind.Vehicle)continue;
                var outward=Vector3.ProjectOnPlane(door.transform.position-car.transform.position,Vector3.up).normalized;
                var ground=door.transform.position+outward*1.35f;
                ground.y=world.DriveGround(ground.x,ground.z)+.20f;
                if(!TransportAim(door,ground))continue;
                var hit=FindInteraction();
                AdvanceInteraction(hit,true,true,.02f);
                if(!driving || drivenCar!=car || controller.enabled)return false;
                var was=car.transform.position;
                for(int i=0;i<32;i++)StepCar(new Vector2(0,1),.025f,false);
                if(Vector3.Distance(was,car.transform.position)<.6f)
                    for(int i=0;i<36;i++)StepCar(new Vector2(0,-1),.025f,false);
                bool moved=Vector3.Distance(was,car.transform.position)>.60f && car.SteeringWheel!=null &&
                    Vector3.Distance(eye.transform.position,car.Seat.position)<1.25f;
                for(int i=0;i<34;i++)StepCar(Vector2.zero,.025f,true);
                return moved && ExitVehicle() && !driving && controller.enabled;
            }
            return false;
        }

        IEnumerator VerifyVehicleSummon()
        {
            if(world?.Sketch==null){Check(false,SummonProof+"runs in a real seeded region");yield break;}
            int eventSeed=state.seed;
            bool retained=SaveDisk.Write(state);
            string oldDraft=consoleInput,oldLast=lastCommand,oldResult=consoleResult;
            const int seed=874321;
            try
            {
                Begin(seed,AntiMemory,newWorld:true,respawn:true);
                var spawn=world.Base;
                int originalRecords=state.vehicles.Count;
                SubmitSummonCheck("summon car helicopter");
                SubmitSummonCheck("summon car pickup jeep");
                SubmitSummonCheck("summon");
                Check(world.SummonedCarCount==0,SummonProof+"malformed commands and invalid liveries never create rolling stock");

                var lake=world.Sketch.Lake;
                var unsafeWater=new Vector3(lake.x,world.Height(lake.x,lake.y)+.3f,lake.y);
                TransportAt(unsafeWater);
                SubmitSummonCheck("summon car");
                Check(world.Sketch.Water(lake)>24 && world.SummonedCarCount==0,
                    SummonProof+"deep water is refused rather than silently spawning in a channel");
                MoveTo(Location.Laboratory,"test/summon-interior");
                SubmitSummonCheck("summon car pickup");
                Check(Indoor && world.SummonedCarCount==0,SummonProof+"indoors is refused and does not change location");
                if(Indoor)Leave();

                TransportAt(spawn,30);
                SubmitSummonCheck("summon car");
                var jeep=world.LastSummonedCar;
                Check(world.SummonedCarCount==1 && TestSummonSplashFree(jeep,0,spawn),
                    SummonProof+"default console command places a dry solid-field jeep within walking reach");
                Check(DriveSummonedWithRealDoor(jeep),SummonProof+"actual E and throttle operate the summoned jeep's physical model");

                TransportAt(spawn,-100);
                SubmitSummonCheck("summon car pickup");
                var pickup=world.LastSummonedCar;
                Check(world.SummonedCarCount==2 && pickup!=jeep && TestSummonSplashFree(pickup,1,spawn) &&
                    jeep!=null && jeep.transform.Find("Кузов · служебный внедорожник") && pickup.transform.Find("Кузов · полевой пикап"),SummonProof+"explicit pickup creates distinct usable bodywork and a separate solid chassis");

                TransportAt(spawn,124);
                SubmitSummonCheck("саммон машина джип");
                TransportAt(spawn,190);
                SubmitSummonCheck("spawn car pickup");
                int limit=world.SummonedCarCount;
                var last=world.LastSummonedCar;
                SubmitSummonCheck("summon car jeep");
                Check(limit==ZoneWorld.MaxSummonedCars && limit==4 && world.SummonedCarCount==limit && last==world.LastSummonedCar,
                    SummonProof+"localized and spawn aliases work, and the per-world cap refuses a fifth unit");
                Check(state.vehicles.Count==originalRecords && jeep && jeep.Saved==null &&
                    !state.vehicles.Exists(v=>v!=null && (v.id==jeep.Id || (pickup && v.id==pickup.Id))),
                    SummonProof+"driving a test car never adds a persistent parking record");

                bool saved=SaveDisk.Write(state);
                Begin(seed,-1,respawn:true);
                Check(saved && world.SummonedCarCount==0 &&
                    !Array.Exists(generated.GetComponentsInChildren<SketchDriveCar>(true),v=>v.TestSpawned) &&
                    state.vehicles.Count==originalRecords,SummonProof+"Continue restores normal traffic but never resurrects test-spawned cars");
                TransportAt(world.Base);
                SubmitSummonCheck("summon car jeep");
                bool hadOne=world.SummonedCarCount==1;
                SubmitSummonCheck("despawn cars");
                Check(hadOne && world.SummonedCarCount==0 && world.VehicleNear(world.Base,18)!=null,
                    SummonProof+"explicit cleanup removes only summoned cars and leaves the original starter vehicle");
            }
            finally
            {
                if(retained)Begin(eventSeed,-1,respawn:true);
                consoleInput=oldDraft;lastCommand=oldLast;consoleResult=oldResult;
            }
        }
    }
}
