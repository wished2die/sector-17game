using UnityEngine;
using System.Collections.Generic;

namespace Sector17
{
    public sealed class VehicleSpawnerManager : MonoBehaviour
    {
        public RustVehiclePhysics[] vehicles;
        [Range(0,6)] public int selected;
        public KeyCode cycleKey=KeyCode.F6, spawnKey=KeyCode.F7;
        public Transform player;
        internal SectorGame expedition;
        readonly List<RustVehiclePhysics> localCars=new();
        internal static VehicleSpawnerManager Create(Transform parent)
        {
            return Instantiate(Resources.Load<VehicleSpawnerManager>("Sector17/VehicleSpawnerManager"),parent);
        }
        void Update()
        {
            if (Time.timeScale<=0 || vehicles.Length==0 || (expedition && !expedition.FleetAvailable)) return;
            if (Input.GetKeyDown(cycleKey))
            {
                selected=(selected+1)%vehicles.Length;
                string msg=vehicles[selected].vehicleName+" · "+spawnKey+" вызвать";
                if (expedition) expedition.FleetMessage(msg);
                else if (player && player.TryGetComponent<RustPlayerController>(out var controller)) controller.Status(msg);
            }
            if (Input.GetKeyDown(spawnKey)) SpawnSelected();
        }
        [ContextMenu("Spawn selected vehicle in Play Mode")]
        public void SpawnSelected()
        {
            if (!Application.isPlaying || selected<0 || selected>=vehicles.Length) return;
            var model=vehicles[selected];
            if (expedition) { expedition.SummonFleet(model); return; }
            if (!player) return;
            var owner=player.GetComponent<RustPlayerController>();
            if (owner && owner.Vehicle.Driving) return;
            localCars.RemoveAll(car=>!car);
            if (localCars.Count>=7) { if(owner)owner.Status("На полигоне уже 7 машин"); return; }
            for(int i=0;i<9;i++)
            {
                var rot=Quaternion.Euler(0,player.eulerAngles.y+(i%3-1)*32,0);
                var p=player.position+rot*Vector3.forward*(8+i/3*6);
                if (!Physics.Raycast(p+Vector3.up*4,Vector3.down,out var hit,9,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                    hit.normal.y<.97f || hit.rigidbody || (owner&&!owner.InRange(hit.point))) continue;
                rot=Quaternion.FromToRotation(Vector3.up,hit.normal)*rot;
                var extent=model.bodySize*.5f;
                if (Physics.CheckBox(hit.point+rot*Vector3.up*(extent.y+.23f),extent,rot,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                localCars.Add(Instantiate(model,hit.point+hit.normal*.035f,rot,transform));
                if(owner)owner.Status(model.vehicleName);
                return;
            }
            if(owner)owner.Status("Нужна свободная ровная площадка");
        }
    }

    internal sealed partial class ZoneWorld
    {
        internal SketchDriveCar RegisterFleet(Transform parent,RustVehiclePhysics model,Vector3 at,Quaternion rotation,string id,VehicleRecord saved,bool temporary)
        {
            var motor=Object.Instantiate(model,at,rotation,parent);
            motor.name=model.vehicleName;
            var car=motor.gameObject.AddComponent<SketchDriveCar>();
            car.Id=id;car.Style=PickupStyle;car.Pickup=motor;car.TestSpawned=temporary;
            car.Saved=saved;car.Radio=Mathf.Clamp(saved?.radio??0,0,3);
            car.Yaw=rotation.eulerAngles.y;car.SteeringWheel=motor.SteeringWheel;car.Wheels=motor.WheelMeshes;
            car.Seat=IndustrialArt.Group(motor.transform,"Driver",motor.driverEye);
            car.Collider=motor.transform.Find("Colliders/Cab").GetComponent<BoxCollider>();
            for(int side=-1;side<=1;side+=2)
            {
                var pos=new Vector3(side*(model.bodySize.x*.5f-.08f),1.1f,model.driverEye.z);
                var door=game.Attach(motor.transform,pos,model.vehicleName+" · сесть за руль",ActionKind.Vehicle,id);
                door.GetComponent<SphereCollider>().enabled=false;
                var trigger=door.gameObject.AddComponent<BoxCollider>();trigger.isTrigger=true;
                trigger.size=new Vector3(.35f,1.42f,1.19f);
            }
            cars.Add(car);
            if(temporary) LastSummonedCar=car;
            return car;
        }

        internal void PlaceFleet(Transform garage,ExpeditionSave state)
        {
            var manager=VehicleSpawnerManager.Create(root);
            manager.expedition=game;
            int[] models={1,0,3,4};
            for(int i=0;i<models.Length;i++)
            {
                var model=manager.vehicles[models[i]];
                string id="fleet/"+model.name;
                var record=state.vehicles.Find(v=>v!=null && v.id==id);
                if (record!=null && AllowsExteriorPoint(record.position,5) && Mathf.Abs(record.position.y)<1000)
                {
                    RegisterFleet(garage,model,record.position,Quaternion.Euler(record.pickupTilt.x,record.yaw,record.pickupTilt.y),id,record,false);
                    continue;
                }
                var cell=Sites.Points[carLandmarks[i]].Cell;
                Vector2 center=i<2?new Vector2(i==0?22:-18,14):new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
                for(int j=0;j<240;j++)
                {
                    if(j==128)center=new Vector2(0,0);
                    float angle=j*2.4f,rad=j<128?(i<2?0:30)+j*.66f:28+(j-128)*.72f;
                    var p=center+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*rad;
                    var point=new Vector3(p.x,Ground(p.x,p.y)+.035f,p.y);
                    if(!AllowsExteriorPoint(point,5)||Sketch.Water(p)>-5||Sketch.Rail(p)>-5||SketchOccupied(p)||
                       SketchUrbanObstacle(p,3)||VehicleNear(point,8))continue;
                    float yaw=i%2==0?180:0;
                    float slope=(Ground(p.x,p.y+3)-Ground(p.x,p.y-3))/6;
                    float bank=(Ground(p.x+1,p.y)-Ground(p.x-1,p.y))/2;
                    if(Mathf.Abs(slope)>.13f||Mathf.Abs(bank)>.13f)continue;
                    var rot=Quaternion.FromToRotation(Vector3.up,new Vector3(-bank,1,-slope).normalized)*Quaternion.Euler(0,yaw,0);
                    RegisterFleet(garage,model,point,rot,id,null,false);break;
                }
            }
        }
        internal void SpawnFleet(RustVehiclePhysics model,Vector3 p,Quaternion q)
        {
            if(!temporaryGarage)temporaryGarage=IndustrialArt.Group(root,"Тестовые машины",Vector3.zero);
            RegisterFleet(temporaryGarage,model,p,q,"test-car/"+(++temporaryCarSerial),null,true);
        }
    }

    internal sealed partial class SectorGame
    {
        internal bool FleetAvailable=>started && world!=null && !Indoor && !Frozen && !driving && !verifying;
        internal void FleetMessage(string message)=>Notice(message);
        internal void SummonFleet(RustVehiclePhysics model)
        {
            if(!FleetAvailable)return;
            if(world.SummonedCarCount>=ZoneWorld.MaxSummonedCars){Notice("Лимит 4 машины · despawn cars");return;}
            world.LoadAround(PlayerPosition,true);Physics.SyncTransforms();
            foreach(bool forward in new[]{true,false})
            foreach(float radius in SummonRadii)
            foreach(float angle in SummonAngles)
            foreach(float turn in SummonHeadings)
            {
                if(forward!=(Mathf.Abs(angle)<90))continue;
                float heading=yaw+angle;
                Vector3 p=PlayerPosition+Quaternion.Euler(0,heading,0)*Vector3.forward*radius;
                p.y=world.DriveGround(p.x,p.z);
                if(!ExteriorAllows(p,5)||!SummonClearGround(p)||!SummonVisible(PlayerPosition,p)||
                   !TrySummonPose(p,heading+turn,out var at,out var rotation,true))continue;
                var half=model.bodySize*.5f;
                var center=at+rotation*Vector3.up*(half.y+.15f);
                int n=Physics.OverlapBoxNonAlloc(center,half,carSolids,rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                bool clear=n<carSolids.Length;
                for(int j=0;j<n;j++)if(!CarSurface(carSolids[j]))clear=false;
                if(!clear)continue;
                world.SpawnFleet(model,at,rotation);
                Notice(model.vehicleName+" · ["+GameKeys.Label(KeyCode.F)+"] сесть");return;
            }
            Notice("Нужна сухая свободная площадка");
        }
    }
}
