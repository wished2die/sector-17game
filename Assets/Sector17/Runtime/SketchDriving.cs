using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    [Serializable]
    internal sealed class VehicleRecord
    {
        public string id;
        public Vector3 position;
        public float yaw;
        public bool repaired; // Only procedurally restored roadside cars set this flag.
    }

    internal sealed class SketchDriveCar : MonoBehaviour
    {
        internal string Id;
        internal int Style;
        internal bool TestSpawned;
        internal BoxCollider Collider;
        internal Transform Seat;
        internal Transform SteeringWheel;
        internal float SteeringWheelAngle;
        internal Transform[] Wheels;
        internal float Speed;
        internal float Yaw;
        internal float WheelTravel;
        internal VehicleRecord Saved;
    }

    internal sealed partial class ZoneWorld
    {
        readonly List<SketchDriveCar> cars=new List<SketchDriveCar>();
        static readonly int[] carLandmarks={1,2,3,4,5,8,9};
        internal SketchDriveCar VehicleNear(Vector3 p,float radius=18)
        {
            SketchDriveCar result=null;
            float best=radius*radius;
            foreach(var car in cars){
                float distance=(car.transform.position-p).sqrMagnitude;
                if(distance<=best){best=distance;result=car;}
            }
            return result;
        }
        internal void InitializeVehicles(ExpeditionSave state)
        {
            if(!IsSketch)return;
            state.vehicles ??=new List<VehicleRecord>();
            var garage=IndustrialArt.Group(root,"Машины Зоны",Vector3.zero);
            void Park(int index,Vector2 p,float yaw)
            {
                string id="car/"+index;
                VehicleRecord record=state.vehicles.Find(x=>x!=null && x.id==id);
                var position=new Vector3(p.x,Ground(p.x,p.y)+.035f,p.y);
                if(record!=null && Mathf.Abs(record.position.x)<100000 && Mathf.Abs(record.position.z)<100000 &&
                    Mathf.Abs(record.position.y)<250 && Mathf.Abs(record.yaw)<=360) { position=record.position;yaw=record.yaw; }
                BuildSketchCar(garage,position,Quaternion.Euler(0,yaw,0),yaw,index%2,id,record,false);
            }
            Park(0,new Vector2(13.1f,13.1f),180);
            for(int i=0;i<carLandmarks.Length;i++)
            {
                var cell=Sites.Points[carLandmarks[i]].Cell;
                Vector2 center=new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
                // Locate a dry verge next to this neighborhood, not on the rails or on someone's porch.
                for(int j=0;j<(Sketch.WorldLayoutVersion>=1?40:20);j++){
                    int oct=j%10;
                    float angle=oct*Mathf.PI/5, radius=27+(j/10)*16;
                    var p=center+new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*radius;
                    if(Sketch.Water(p)>-4.5f||Sketch.Rail(p)>-3.5f||SketchOccupied(p))continue;
                    if(Sketch.WorldLayoutVersion>=1 && (SketchUrbanObstacle(p,.75f)||Sketch.Road(p)>-1f))continue;
                    float rough=Mathf.Abs(Ground(p.x+1.4f,p.y+2)-Ground(p.x-1.4f,p.y-2));
                    if(rough>1.3f)continue;
                    Park(i+1,p,oct*36f);break;
                }
            }
            PlanRoadWrecks(state,garage);
            RefreshVehicles(Base);
        }
        SketchDriveCar BuildSketchCar(Transform garage,Vector3 position,Quaternion rotation,float yaw,int style,string id,VehicleRecord record,bool test)
        {
            var holder=IndustrialArt.Group(garage,style==0?"Полевой внедорожник":"Грузовой пикап",position);
            holder.localRotation=rotation;
            holder.gameObject.layer=8;
            var car=holder.gameObject.AddComponent<SketchDriveCar>();
            car.Id=id;car.Yaw=yaw;car.Style=style;car.TestSpawned=test;car.Saved=record;
            car.Collider=holder.gameObject.AddComponent<BoxCollider>();
            car.Collider.center=new Vector3(0,.84f,0);car.Collider.size=new Vector3(1.86f,1.58f,4.04f);
            SketchCarArt.Build(art,holder,style,out car.Wheels,out car.Seat,out car.SteeringWheel);
            for(int s=-1;s<=1;s+=2){
                var action=game.Attach(holder,new Vector3(s*1.12f,1.22f,.39f),holder.name+" · сесть за руль",ActionKind.Vehicle,id);
                action.GetComponent<SphereCollider>().radius=.59f;
            }
            cars.Add(car);
            return car;
        }

        internal void RefreshVehicles(Vector3 player)
        {
            StreamRoadWrecks(player);
            foreach(var car in cars){
                var d=car.transform.position-player;
                bool visible=d.x*d.x+d.z*d.z<168*168;
                if(car.gameObject.activeSelf!=visible)car.gameObject.SetActive(visible);
            }
        }
        internal float DriveGround(float x,float z)=>Ground(x,z);
    }

    internal sealed partial class SectorGame
    {
        SketchDriveCar drivenCar;
        bool driving=>drivenCar!=null;
        int driveLeaveFrame=-1;
        float driverLook;
        const float CarTopSpeed=30, CarReverseSpeed=8;
        readonly RaycastHit[] carHits=new RaycastHit[28];
        readonly Collider[] carSolids=new Collider[20];

        void EnterVehicle(Interaction action)
        {
            if(Indoor || Frozen || driving || noclipActive)return;
            if(action.Code=="road-repair"){RepairRoadWreck(action);return;}
            var car=action.GetComponentInParent<SketchDriveCar>();
            if(car==null || !car.gameObject.activeInHierarchy ||
                Vector3.Distance(PlayerPosition,car.transform.position)>4.85f)return;
            drivenCar=car;driverLook=0;pitch=0;
            controller.enabled=false;
            Running=false;crouched=false;vertical=rollClock=dashClock=phaseDelay=0;
            recoil=Vector3.zero;pendingPocket=false;
            target=holding=null;interactionTime=0;
            ClearTreeMark();HideWorkbenchPreview();ResetStrike();viewArms.gameObject.SetActive(false);
            RememberVehicle(car);
            SeatDriver(car);
            Sound("relay",.42f);
        }

        void RememberVehicle(SketchDriveCar car)
        {
            if(state==null || car.TestSpawned)return;
            state.vehicles ??=new List<VehicleRecord>();
            if(car.Saved==null){car.Saved=new VehicleRecord{id=car.Id};state.vehicles.Add(car.Saved);}
            car.Saved.position=car.transform.position;
            car.Saved.yaw=Mathf.Repeat(car.Yaw,360);
        }

        void SeatDriver(SketchDriveCar car)
        {
            var seat=car.Seat!=null ? car.Seat.position : car.transform.TransformPoint(new Vector3(-.44f,1.4f,-.21f));
            pawn.position=seat-Vector3.up*1.58f;
            yaw=car.Yaw+driverLook;
            pawn.rotation=Quaternion.Euler(0,yaw,0);
            eye.transform.localPosition=Vector3.up*1.58f;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,Mathf.Clamp(Mathf.DeltaAngle(0,car.transform.eulerAngles.z),-13,13));
        }

        void ResetDriving()
        {
            if(!driving)return;
            var car=drivenCar;
            drivenCar=null;
            car.Speed=0;
            RememberVehicle(car);
            controller.height=1.76f;controller.center=Vector3.up*.88f;
            controller.enabled=true;
            viewArms.gameObject.SetActive(true);
            vertical=0;target=holding=null;
        }

        bool ExitVehicle()=>ExitVehicle(false);
        bool ExitVehicle(bool forced)
        {
            if(!driving)return false;
            var car=drivenCar;
            if(!forced && Mathf.Abs(car.Speed)>1.65f){Notice("Остановите машину, чтобы выйти · Пробел — тормоз");return false;}
            Physics.SyncTransforms();
            Vector3 p=car.transform.position;
            var y=Quaternion.Euler(0,car.Yaw,0);
            bool Try(Vector3 offset,out Vector3 at)
            {
                if(!NoclipGroundAt(p+y*offset,out at) || Mathf.Abs(at.y-p.y)>1.65f)return false;
                Vector3 center=at+Vector3.up*.75f;
                return !car.Collider.bounds.Contains(center);
            }
            bool safe=Try(new Vector3(-1.85f,0,.4f),out var landing) ||
                Try(new Vector3(1.85f,0,.4f),out landing) || Try(new Vector3(0,0,-2.95f),out landing) ||
                Try(new Vector3(0,0,2.95f),out landing);
            if(!safe && !forced){Notice("Рядом нет места для выхода");return false;}
            if(!safe)landing=world.Base;
            pawn.position=landing;ResetDriving();pitch=0;driveLeaveFrame=Time.frameCount;
            eye.transform.localRotation=Quaternion.identity;
            damageGrace=Time.time+.38f;
            Sound("relay",.33f);return true;
        }

        void DriveMovement(float dt)
        {
            if(Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.G)){if(ExitVehicle())return;}
            if(!verifying){
                driverLook=Mathf.Clamp(driverLook+Input.GetAxisRaw("Mouse X")*sensitivity,-92,92);
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*sensitivity,-41,32);
            }
            bool brake=Input.GetKey(KeyCode.Space);
            var input=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            StepCar(input,dt,brake);
        }

        void StepCar(Vector2 input,float dt,bool brake)
        {
            var car=drivenCar;if(car==null || dt<=0)return;
            const float length=SketchCarArt.HalfWheelbase,track=SketchCarArt.HalfTrack*.88f;
            var pos=car.transform.position;
            float desired=input.y>0?CarTopSpeed:input.y<0?-CarReverseSpeed:0;
            float accel=Mathf.Abs(input.y)<.01f?3.7f:Mathf.Abs(car.Speed)<12?8.2f:5.2f;
            if(Mathf.Abs(car.Speed)>1 && desired*car.Speed<0)accel=18;
            car.Speed=brake?Mathf.MoveTowards(car.Speed,0,31*dt):Mathf.MoveTowards(car.Speed,desired,accel*dt);
            float authority=Mathf.SmoothStep(0,1,Mathf.Abs(car.Speed)/2)*Mathf.Lerp(69,29,Mathf.Abs(car.Speed)/CarTopSpeed);
            float newYaw=car.Yaw+input.x*authority*dt*Mathf.Sign(car.Speed);
            var level=Quaternion.Euler(0,newYaw,0);
            var forward=level*Vector3.forward;var right=level*Vector3.right;
            float deltaDistance=car.Speed*dt;
            Vector3 next=pos+forward*deltaDistance;
            if(Mathf.Abs(deltaDistance)>.0001f)
            {
                if(!CarFoot(next+forward*length+right*track,out var fl)||!CarFoot(next+forward*length-right*track,out var fr)||
                   !CarFoot(next-forward*length+right*track,out var rl)||!CarFoot(next-forward*length-right*track,out var rr))
                   car.Speed=0;
                else
                {
                    float newY=.25f*(fl+fr+rl+rr);
                    float slopeZ=(fl+fr-rl-rr)/(4*length);
                    float slopeX=(fl+rl-fr-rr)/(4*track);
                    next.y=newY+.035f;
                    Vector3 climb=new Vector3(forward.x,slopeZ,forward.z);
                    Vector3 across=new Vector3(right.x,slopeX,right.z);
                    var tilt=Quaternion.LookRotation(climb,Vector3.Cross(climb,across));
                    if(Mathf.Abs(next.y-pos.y)>.46f+Mathf.Abs(deltaDistance)*.9f ||
                        Mathf.Abs(slopeZ)>.85f || Mathf.Abs(slopeX)>.76f || VehicleBlocked(car,pos,next,tilt))
                    {
                        if(Mathf.Abs(car.Speed)>6)Sound("clang",.31f);
                        car.Speed=0;
                    }
                    else
                    {
                        car.Yaw=newYaw;
                        car.transform.SetPositionAndRotation(next,tilt);
                        car.WheelTravel+=deltaDistance;
                        RememberVehicle(car);
                    }
                }
            }
            if(car.SteeringWheel!=null){
                // Positive D means clockwise from the driver's side, also when the car is parked.
                car.SteeringWheelAngle=Mathf.MoveTowards(car.SteeringWheelAngle,-92f*input.x,285f*dt);
                car.SteeringWheel.localRotation=Quaternion.AngleAxis(car.SteeringWheelAngle,Vector3.forward);
            }
            if(car.Wheels!=null)for(int j=0;j<car.Wheels.Length;j++){
                var wheel=car.Wheels[j];if(wheel==null)continue;
                wheel.localRotation=Quaternion.Euler(car.WheelTravel*Mathf.Rad2Deg/SketchCarArt.TireRadius,0,0);
                if(j<2 && wheel.parent!=null && wheel.parent!=car.transform)
                    wheel.parent.localRotation=Quaternion.Euler(0,input.x*28,0);
            }
            SeatDriver(car);
        }

        static bool CarSurface(Collider c)=>c.GetComponent<BenchGround>()!=null || c.name=="Настил моста" || c.name=="Съезд";
        bool CarFoot(Vector3 p,out float h)
        {
            float ground=world.DriveGround(p.x,p.z);
            float top=Mathf.Max(p.y+2.6f,ground+3.4f);
            int n=Physics.RaycastNonAlloc(new Vector3(p.x,top,p.z),Vector3.down,carHits,7.7f,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            h=float.NegativeInfinity;
            for(int i=0;i<n;i++){
                var k=carHits[i];if(k.normal.y>.65f && CarSurface(k.collider) && k.point.y>h)h=k.point.y;
            }
            return !float.IsNegativeInfinity(h) && (world.Sketch==null ||
                world.Sketch.Water(new Vector2(p.x,p.z))<=0 || h>SketchRegion.WaterLevel+.09f);
        }

        bool VehicleBlocked(SketchDriveCar car,Vector3 from,Vector3 to,Quaternion q)
        {
            var movement=to-from;
            var extent=new Vector3(.86f,.52f,1.92f);
            const float lift=1.0f;
            var center=from+Vector3.up*lift;
            int n=Physics.BoxCastNonAlloc(center,extent,movement.normalized,carHits,q,movement.magnitude+.08f,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var c=carHits[i].collider;if(c!=car.Collider&&!CarSurface(c))return true;
            }
            n=Physics.OverlapBoxNonAlloc(to+Vector3.up*lift,extent,carSolids,q,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){var c=carSolids[i];if(c!=car.Collider&&!CarSurface(c))return true;}
            return n==carSolids.Length;
        }

        string DrivingReadout()=>driving ? Mathf.RoundToInt(Mathf.Abs(drivenCar.Speed)*3.6f)+" КМ/Ч  ·  [WASD] РУЛЬ  [ПРОБЕЛ] ТОРМОЗ  [E] ВЫЙТИ":"";
    }
}