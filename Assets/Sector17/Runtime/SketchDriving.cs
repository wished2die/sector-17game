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
        public Vector2 pickupTilt;
        public int pickupScaleVersion;
        public bool repaired; // Only procedurally restored roadside cars set this flag.
        public float damage;
        public List<BodyContact> marks;
        public int radio;
    }

    internal sealed class SketchDriveCar : MonoBehaviour
    {
        internal RustCarController Pickup;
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
        internal float Damage,Steer,ImpactTime,SeatJolt;
        internal int Radio;
        internal VehicleSoundEmitter AudioRig;
        internal float AudioThrottle,AudioEventLevel;
        internal byte AudioEventSeq,AudioEventKind;
        internal GameObject CrackedGlass;
        internal VehicleRecord Saved;
        internal readonly List<BodyContact> Marks=new List<BodyContact>();
        internal bool Wrecked=>Damage>=1f;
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
            ParkPickup(garage,state);
            for(int i=0;i<carLandmarks.Length;i++)
            {
                var cell=Sites.Points[carLandmarks[i]].Cell;
                Vector2 center=new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
                // Locate a dry verge next to this neighborhood, not on the rails or on someone's porch.
                for(int j=0;j<(Sketch.WorldLayoutVersion>=1?40:20);j++){
                    int oct=j%10;
                    float angle=oct*Mathf.PI/5, radius=27+(j/10)*16;
                    var p=center+new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*radius;
                    if(Sketch.Water(p)>-4.5f||Sketch.Rail(p)>-3.5f||RailRoadsideReserved(p,2.4f)||SketchOccupied(p))continue;
                    if(Sketch.WorldLayoutVersion>=1 && (SketchUrbanObstacle(p,.75f)||Sketch.Road(p)>-1f))continue;
                    float rough=Mathf.Abs(Ground(p.x+1.4f,p.y+2)-Ground(p.x-1.4f,p.y-2));
                    if(rough>1.3f)continue;
                    Park(i+1,p,oct*36f);break;
                }
            }
            PlanRoadWrecks(state,garage);
            PlaceFleet(garage,state);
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
            if(style==1 && !test)
                game.Attach(holder,new Vector3(-1.04f,1.12f,-.89f),"Ящик инструментов",ActionKind.Supply,id+"/tools","","scrap");
            car.Damage=Mathf.Clamp01(record?.damage??0);
            if(record?.marks!=null)
                foreach(var mark in record.marks){
                    if(car.Marks.Count>=16)break;
                    Bodywork.Add(art,car,mark);
                }
            car.Radio=Mathf.Clamp(record?.radio??0,0,3);
            car.CrackedGlass=SketchCarArt.Cracks(art,holder);
            car.CrackedGlass.SetActive(car.Damage>=.30f);
            for(int s=-1;s<=1;s+=2){
                var action=game.Attach(holder,new Vector3(s*1.12f,1.22f,.39f),car.Wrecked?"Машина разбита":holder.name+" · сесть за руль",ActionKind.Vehicle,id);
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
        SketchDriveCar drivenCar,lastSoundCar;
        CarLocalRadio cabinRadio=>drivenCar && drivenCar.AudioRig?drivenCar.AudioRig.Music:null;
        static VehicleSoundEmitter CarSpeaker(SketchDriveCar car)
        {
            if(car.AudioRig)return car.AudioRig;
            var holder=new GameObject("Звук машины");holder.transform.SetParent(car.transform,false);
            holder.transform.localPosition=car.Pickup?new Vector3(0,.1625f,.30f):new Vector3(0,1.05f,.24f);
            return car.AudioRig=holder.AddComponent<VehicleSoundEmitter>();
        }
        const float RadioHold=.28f;
        bool radioPress,radioMenu;
        float radioPressedAt;
        int radioChoice,radioLastPoll=-1;
        void CancelRadioMenu(){radioPress=radioMenu=false;}
        bool PollCabinRadio()
        {
            if(Time.frameCount-radioLastPoll>1)CancelRadioMenu();
            radioLastPoll=Time.frameCount;
            if(!drivenCar || drivenCar.Wrecked || !Application.isFocused || LanTyping){CancelRadioMenu();return false;}
            bool tune=GameKeys.Down(KeyCode.U),shift=GameKeys.Held(KeyCode.LeftShift);
            bool held=GameKeys.Held(KeyCode.U)&&shift;
            if(tune && shift){
                radioPress=true;radioPressedAt=Time.unscaledTime;radioMenu=false;
            }
            if(!radioPress)return false;
            var rig=CarSpeaker(drivenCar);
            if(held){
                float wheel=Input.mouseScrollDelta.y;
                if(!radioMenu && (Time.unscaledTime-radioPressedAt>=RadioHold || Mathf.Abs(wheel)>.01f)){
                    var deck=rig.EnsureDeck();deck.Refresh();radioChoice=deck.SelectedOption;radioMenu=true;
                }
                if(radioMenu && rig.Music.OptionCount>0 && Mathf.Abs(wheel)>.01f){
                    int step=Mathf.Max(1,Mathf.RoundToInt(Mathf.Abs(wheel)))*(wheel>0?-1:1);
                    int n=rig.Music.OptionCount;radioChoice=((radioChoice+step)%n+n)%n;
                }
            }else{
                if(radioMenu)rig.EnsureDeck().Select(radioChoice,Notice);
                else rig.EnsureDeck().TogglePersonal(Notice);
                CancelRadioMenu();
            }
            return true;
        }
        void CarOneShot(SketchDriveCar car,byte kind,float strength,float relativeSpeed=0f)
        {
            if(!car)return;
            car.AudioEventSeq=unchecked((byte)(car.AudioEventSeq+1));car.AudioEventKind=kind;
            car.AudioEventLevel=Mathf.Clamp01(strength);
            // Actual WheelCollider pickups play their own OnCollisionEnter. Legacy kinematic
            // swept impacts use the same real recording and cooldown, without a synthetic duplicate.
            if(kind>=3){if(!car.Pickup)CarSpeaker(car).PlayImpact(relativeSpeed);return;}
            Spatial("relay",CarSpeaker(car).transform.position,car.AudioEventLevel,13);
        }
        bool driving=>drivenCar!=null;
        int driveLeaveFrame=-1;
        float driverLook;
        const float CarTopSpeed=22, CarReverseSpeed=6;
        static readonly float[] RadioRanges={0,180,560,1200};
        readonly RaycastHit[] carHits=new RaycastHit[28];
        readonly Collider[] carSolids=new Collider[20];

        void EnterVehicle(Interaction action)
        {
            if(Indoor || Frozen || driving || noclipActive)return;
            if(action.Code=="road-repair"){RepairRoadWreck(action);return;}
            var car=action.GetComponentInParent<SketchDriveCar>();
            if(car==null || !car.gameObject.activeInHierarchy ||
                Vector3.Distance(PlayerPosition,car.transform.position)>4.85f)return;
            if(!ExteriorAllows(car.transform.position,car.Pickup ? ZoneWorld.PickupMargin : CarBoundaryMargin)){BoundaryNotice();return;}
            if(car.Wrecked){Notice("Машина разбита · найдите другую");return;}
            if(lastSoundCar && lastSoundCar!=car && lastSoundCar.AudioRig)lastSoundCar.AudioRig.PowerOff();
            drivenCar=lastSoundCar=car;driverLook=0;pitch=0;car.AudioThrottle=0;
            CarSpeaker(car).SetMotor(true,car.Speed);
            outsideDriverView=false;previousHeadMask=(eye.cullingMask & (1<<ActorLayer))!=0;
            ResetFootMotion();
            controller.enabled=false;
            if(car.Pickup)car.Pickup.SetDriver(true);
            Running=false;crouched=false;vertical=rollClock=dashClock=phaseDelay=0;
            recoil=Vector3.zero;pendingPocket=false;
            target=holding=null;interactionTime=0;
            ClearTreeMark();HideWorkbenchPreview();ResetStrike();viewArms.gameObject.SetActive(false);
            RememberVehicle(car);
            SeatDriver(car);
            BeginDriverVisual(car);
            CarOneShot(car,1,.42f);
        }

        void RememberVehicle(SketchDriveCar car)
        {
            if(state==null || car.TestSpawned)return;
            state.vehicles ??=new List<VehicleRecord>();
            if(car.Saved==null){car.Saved=new VehicleRecord{id=car.Id};state.vehicles.Add(car.Saved);}
            car.Saved.position=car.transform.position;
            car.Saved.yaw=Mathf.Repeat(car.Yaw,360);
            if(car.Pickup){
                var angles=car.transform.eulerAngles;
                car.Saved.pickupTilt=new Vector2(angles.x,angles.z);
                car.Saved.pickupScaleVersion=ZoneWorld.PickupScaleVersion;
            }
            car.Saved.damage=car.Damage;
            car.Saved.marks=car.Marks;
            car.Saved.radio=car.Radio;
        }


        // Only the rendered survivor is attached to the seat; the player's controller and networking stay on pawn.
        GameObject seatedModel;
        Animator seatedAnimator;
        RustDriverHandIK seatedHands;
        Vector3 seatedRestPosition;
        Quaternion seatedRestRotation;
        bool outsideDriverView, previousHeadMask;
        static readonly int DriverPoseKey=Animator.StringToHash("Driving");

        void BeginDriverVisual(SketchDriveCar car)
        {
            if(!dWorld || !car.Seat || !car.SteeringWheel)return;
            var rig=dWorld.GetComponentInChildren<Animator>(true);
            if(!rig || !rig.avatar || !rig.avatar.isValid || !rig.isHuman || !rig.runtimeAnimatorController)return;
            var parameters=rig.parameters;bool hasDriving=false;
            for(int i=0;i<parameters.Length;i++)
                if(parameters[i].nameHash==DriverPoseKey && parameters[i].type==AnimatorControllerParameterType.Bool){hasDriving=true;break;}
            if(!hasDriving)return;
            seatedModel=dWorld;seatedAnimator=rig;
            seatedRestPosition=dWorld.transform.localPosition;seatedRestRotation=dWorld.transform.localRotation;
            dWorld.transform.SetPositionAndRotation(car.Seat.position-car.transform.up*1.05f,car.transform.rotation);
            rig.SetBool(DriverPoseKey,true);seatedHands=RustDriverHandIK.Bind(rig,car.SteeringWheel,car.transform,car.Seat.position);
        }

        void EndDriverVisual()
        {
            if(seatedHands)seatedHands.Disconnect();
            if(seatedAnimator)seatedAnimator.SetBool(DriverPoseKey,false);
            if(seatedModel)seatedModel.transform.SetLocalPositionAndRotation(seatedRestPosition,seatedRestRotation);
            seatedModel=null;seatedAnimator=null;seatedHands=null;
        }

        void PositionDriverView(SketchDriveCar car,Vector3 seat)
        {
            if(seatedModel)
                seatedModel.transform.SetPositionAndRotation(seat-car.transform.up*1.05f,car.transform.rotation);
            if(!outsideDriverView)return;
            var centre=seat+car.transform.forward*.12f;
            var orbit=Quaternion.Euler(Mathf.Clamp(12-pitch,-12,44),car.Yaw+driverLook+24f,0);
            Vector3 offset=orbit*new Vector3(0,0,-5.4f);
            float max=offset.magnitude;
            int n=Physics.SphereCastNonAlloc(centre,.14f,offset/max,carHits,max,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=carHits.Length)max=.26f;
            for(int i=0;i<n;i++)
            {
                var h=carHits[i];if(!h.collider||h.collider.transform.IsChildOf(car.transform)||h.collider.transform.IsChildOf(pawn))continue;
                max=Mathf.Min(max,Mathf.Max(.26f,h.distance-.09f));
            }
            eye.transform.position=centre+offset.normalized*max;
            eye.transform.LookAt(centre,Vector3.up);
        }

        void SeatDriver(SketchDriveCar car)
        {
            var seat=car.Seat!=null ? car.Seat.position : car.transform.TransformPoint(new Vector3(-.44f,1.4f,-.21f));
            pawn.position=seat-Vector3.up*1.58f;
            yaw=car.Yaw+driverLook;
            pawn.rotation=Quaternion.Euler(0,yaw,0);
            eye.transform.localPosition=Vector3.up*1.58f+Vector3.forward*car.SeatJolt*.11f;
            float grade=Mathf.Clamp(Mathf.DeltaAngle(0,car.transform.eulerAngles.x),-28,28);
            eye.transform.localRotation=Quaternion.Euler(pitch+grade+car.SeatJolt*5,0,
                Mathf.Clamp(Mathf.DeltaAngle(0,car.transform.eulerAngles.z),-13,13));
            PositionDriverView(car,seat);
        }

        void ResetDriving()=>ReleaseSeat(false);
        void ReleaseSeat(bool leaveRunning)
        {
            if(!leaveRunning && lastSoundCar){
                if(lastSoundCar.AudioRig)lastSoundCar.AudioRig.PowerOff();
                lastSoundCar=null;
            }
            EndDriverVisual();
            if(outsideDriverView && eye){eye.transform.localPosition=Vector3.up*1.58f;eye.transform.localRotation=Quaternion.identity;if(previousHeadMask)eye.cullingMask|=1<<ActorLayer;else eye.cullingMask&=~(1<<ActorLayer);}
            outsideDriverView=false;
            if(!driving)return;
            var car=drivenCar;
            CancelRadioMenu();
            drivenCar=null;
            if(car.Pickup)car.Pickup.SetDriver(false);
            car.Speed=car.AudioThrottle=0;
            if(leaveRunning && !car.Wrecked)CarSpeaker(car).SetMotor(true,0);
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
            if(!forced && (car.Pickup ? car.Pickup.IsPushing || car.Pickup.SpeedKmh>5.94f : Mathf.Abs(car.Speed)>1.65f)){Notice("Остановите машину, чтобы выйти · Пробел — тормоз");return false;}
            Physics.SyncTransforms();
            Vector3 p=car.transform.position;
            var y=Quaternion.Euler(0,car.Yaw,0);
            bool Try(Vector3 offset,out Vector3 at)
            {
                if(!NoclipGroundAt(p+y*offset,out at) || Mathf.Abs(at.y-p.y)>1.65f)return false;
                Vector3 center=at+Vector3.up*.75f;
                return !car.Collider.bounds.Contains(center);
            }
            float sideStep=car.Pickup?2.12f:1.85f, endStep=car.Pickup?3.48f:2.95f;
            float doorZ=car.Pickup?.50f:.4f;
            if(car.Pickup is RustVehiclePhysics rig)
            {
                doorZ=rig.driverEye.z;
                endStep=rig.bodySize.z*.5f+.85f;
                sideStep=rig.bodySize.x*.5f+.92f;
            }
            bool safe=Try(new Vector3(-sideStep,0,doorZ),out var landing) ||
                Try(new Vector3(sideStep,0,doorZ),out landing) || Try(new Vector3(0,0,-endStep),out landing) ||
                Try(new Vector3(0,0,endStep),out landing);
            if(!safe && !forced){Notice("Рядом нет места для выхода");return false;}
            if(!safe)landing=world.Base;
            pawn.position=landing;ReleaseSeat(true);pitch=0;driveLeaveFrame=Time.frameCount;
            if(car.Pickup && safe)controller.Move(Vector3.down*.18f);
            eye.transform.localRotation=Quaternion.identity;
            damageGrace=Time.time+.38f;
            CarOneShot(car,1,.33f);return true;
        }

        void ToggleDriverView()
        {
            outsideDriverView=!outsideDriverView;
            if(outsideDriverView)eye.cullingMask|=1<<ActorLayer;
            else if(!previousHeadMask)eye.cullingMask&=~(1<<ActorLayer);
        }

        void DriveMovement(float dt)
        {
            bool fleet=drivenCar.Pickup is RustVehiclePhysics;
            if(GameKeys.Down(KeyCode.C))ToggleDriverView();
            if((!fleet && GameKeys.Down(KeyCode.F)) || GameKeys.Down(KeyCode.G)){if(ExitVehicle())return;}
            if(!verifying){
                driverLook=Mathf.Clamp(driverLook+Input.GetAxisRaw("Mouse X")*sensitivity,-92,92);
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*sensitivity,-41,32);
            }
            bool brake=GameKeys.Held(KeyCode.Space);
            if(!PollCabinRadio() && GameKeys.Down(KeyCode.U) && !GameKeys.Held(KeyCode.LeftShift))
            {
                drivenCar.Radio=(drivenCar.Radio+1)%RadioRanges.Length;
                RememberVehicle(drivenCar);
                CarOneShot(drivenCar,2,.28f);
                Notice(drivenCar.Radio==0?"Радио выключено":"Радио · радиус "+RadioRanges[drivenCar.Radio]+" м");
            }
            var input=new Vector2((GameKeys.Held(KeyCode.D)?1:0)-(GameKeys.Held(KeyCode.A)?1:0),
                (GameKeys.Held(KeyCode.W)?1:0)-(GameKeys.Held(KeyCode.S)?1:0));
            if(drivenCar.Pickup) DrivePickup(input,brake,GameKeys.Down(KeyCode.E)||(fleet && GameKeys.Down(KeyCode.F)),GameKeys.Down(KeyCode.R));
            else StepCar(input,dt,brake);
        }

        void StepCar(Vector2 input,float dt,bool brake)
        {
            var car=drivenCar;if(car==null || dt<=0)return;
            if(car.Wrecked){car.Speed=car.AudioThrottle=0;if(car.AudioRig && car.AudioRig.EngineRunning)car.AudioRig.PowerOff();car.SeatJolt=0;SeatDriver(car);return;}
            const float length=SketchCarArt.HalfWheelbase,track=SketchCarArt.HalfTrack*.88f;
            var pos=car.transform.position;
            car.ImpactTime=Mathf.Max(0,car.ImpactTime-dt);
            car.SeatJolt=Mathf.MoveTowards(car.SeatJolt,0,dt*2.7f);
            car.Steer=Mathf.MoveTowards(car.Steer,input.x,dt*3.1f);
            float health=1-car.Damage*.68f;
            float grade=car.transform.forward.y;
            float desired=input.y>0?CarTopSpeed*health:input.y<0?-CarReverseSpeed*health:0;
            float accel=Mathf.Abs(input.y)<.01f?1.15f:Mathf.Abs(car.Speed)<9?4.65f:1.75f;
            if(Mathf.Abs(car.Speed)>1 && desired*car.Speed<0)accel=6.5f;
            if(car.ImpactTime>0)desired=0;
            car.Speed=Mathf.MoveTowards(car.Speed,brake?0:desired,(brake?8.7f:accel)*dt);
            if(!brake && Mathf.Abs(car.Speed)>.2f && car.ImpactTime<=0)
                car.Speed=Mathf.Clamp(car.Speed-grade*4.3f*dt,-CarReverseSpeed,CarTopSpeed*health);
            float authority=Mathf.SmoothStep(0,1,Mathf.Abs(car.Speed)/3)*Mathf.Lerp(56,24,Mathf.Abs(car.Speed)/CarTopSpeed);
            float newYaw=car.Yaw+car.Steer*authority*dt*Mathf.Sign(car.Speed);
            var level=Quaternion.Euler(0,newYaw,0);
            var forward=level*Vector3.forward;var right=level*Vector3.right;
            float deltaDistance=car.Speed*dt;
            Vector3 next=pos+forward*deltaDistance;
            bool boundaryStopped=false;
            if(Mathf.Abs(deltaDistance)>.0001f)
            {
                if(!ExteriorAllows(next,CarBoundaryMargin)){
                    // The edge is not a crash: leave the body and wheel pose unchanged.
                    boundaryStopped=true;car.Speed=0;car.AudioThrottle=0;BoundaryNotice();
                }
                else if(!CarFoot(next+forward*length+right*track,out var fl)||!CarFoot(next+forward*length-right*track,out var fr)||
                   !CarFoot(next-forward*length+right*track,out var rl)||!CarFoot(next-forward*length-right*track,out var rr))
                    VehicleImpact(car,false);
                else
                {
                    float newY=.25f*(fl+fr+rl+rr);
                    float slopeZ=(fl+fr-rl-rr)/(4*length);
                    float slopeX=(fl+rl-fr-rr)/(4*track);
                    next.y=newY+.035f;
                    Vector3 climb=new Vector3(forward.x,slopeZ,forward.z);
                    Vector3 across=new Vector3(right.x,slopeX,right.z);
                    var tilt=Quaternion.LookRotation(climb,Vector3.Cross(climb,across));
                    impactPoint=Vector3.zero;impactNormal=Vector3.zero;
                    if(Mathf.Abs(next.y-pos.y)>.46f+Mathf.Abs(deltaDistance)*.9f ||
                        Mathf.Abs(slopeZ)>.85f || Mathf.Abs(slopeX)>.76f || VehicleBlocked(car,pos,next,tilt))
                    {
                        VehicleImpact(car,Mathf.Abs(slopeZ)<.85f && Mathf.Abs(slopeX)<.76f);
                    }
                    else
                    {
                        car.Yaw=newYaw;
                        var suspension=Quaternion.Slerp(car.transform.rotation,tilt,1-Mathf.Exp(-11*dt));
                        car.transform.SetPositionAndRotation(next,suspension);
                        car.WheelTravel+=deltaDistance;
                        RememberVehicle(car);
                    }
                }
            }
            if(car.SteeringWheel!=null){
                // Positive D means clockwise from the driver's side, also when the car is parked.
                car.SteeringWheelAngle=Mathf.MoveTowards(car.SteeringWheelAngle,-92f*car.Steer,240f*dt);
                car.SteeringWheel.localRotation=Quaternion.AngleAxis(car.SteeringWheelAngle,Vector3.forward);
            }
            if(car.Wheels!=null)for(int j=0;j<car.Wheels.Length;j++){
                var wheel=car.Wheels[j];if(wheel==null)continue;
                wheel.localRotation=Quaternion.Euler(car.WheelTravel*Mathf.Rad2Deg/SketchCarArt.TireRadius,0,0);
                if(j<2 && wheel.parent!=null && wheel.parent!=car.transform)
                    wheel.parent.localRotation=Quaternion.Euler(0,car.Steer*28,0);
            }
            car.AudioThrottle=brake||car.Wrecked||boundaryStopped?0:Mathf.Abs(input.y);
            CarSpeaker(car).SetMotor(!car.Wrecked,car.Speed,car.AudioThrottle);
            SeatDriver(car);
        }

        void VehicleImpact(SketchDriveCar car,bool solid)
        {
            float speed=Mathf.Abs(car.Speed);
            if(speed<.9f||car.ImpactTime>0){car.Speed=0;return;}
            car.Speed=-Mathf.Sign(car.Speed)*Mathf.Min(2.9f,speed*.26f);
            car.ImpactTime=.34f;
            car.SeatJolt=Mathf.Clamp01(speed/9);
            if(!solid)return;
            Vector3 local=impactPoint==Vector3.zero?Vector3.back*(Mathf.Sign(car.Speed)*2):car.transform.InverseTransformPoint(impactPoint);
            var normal=car.transform.InverseTransformDirection(impactNormal);
            float direct=normal.sqrMagnitude<.1f?1:Mathf.Abs(normal.z);
            float closing=speed*direct;
            bool dent=closing>=5;
            bool side=Mathf.Abs(normal.x)>.65f || Mathf.Abs(local.x)>.76f && Mathf.Abs(local.z)<1.86f;
            float cost=dent?.075f+(closing-5)*.043f:Mathf.Min(.075f,speed*.006f);
            car.Damage=Mathf.Clamp01(car.Damage+cost);
            if(car.CrackedGlass)car.CrackedGlass.SetActive(car.Damage>=.30f);
            Bodywork.Add(art,car,new BodyContact{point=local,side=side,dent=dent,force=Mathf.Clamp01(speed/17)});
            CarOneShot(car,(byte)(dent?3:4),Mathf.Clamp(.36f+speed*.04f,.4f,.95f),speed);
            if(car.Wrecked){
                car.AudioThrottle=0;CarSpeaker(car).PowerOff();
                car.Speed=0;
                foreach(var use in car.GetComponentsInChildren<Interaction>())if(use.Kind==ActionKind.Vehicle)use.Label="Машина разбита";
                Notice($"Машина разбита · [{GameKeys.Label(KeyCode.F)}] выйти и найти другую");
            }
            RememberVehicle(car);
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

        Vector3 impactPoint,impactNormal;
        bool VehicleBlocked(SketchDriveCar car,Vector3 from,Vector3 to,Quaternion q)
        {
            var movement=to-from;
            var extent=new Vector3(.86f,.52f,1.92f);
            const float lift=1.0f;
            var center=from+Vector3.up*lift;
            int n=Physics.BoxCastNonAlloc(center,extent,movement.normalized,carHits,q,movement.magnitude+.08f,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            float closest=float.PositiveInfinity;
            for(int i=0;i<n;i++){
                var h=carHits[i];
                if(h.collider==car.Collider || CarSurface(h.collider) || h.distance>=closest)continue;
                closest=h.distance;impactPoint=h.point;impactNormal=h.normal;
                if(h.distance<=0){
                    impactPoint=h.collider.bounds.ClosestPoint(center);
                    impactNormal=(center-impactPoint).normalized;
                }
            }
            if(closest<float.PositiveInfinity)return true;
            n=Physics.OverlapBoxNonAlloc(to+Vector3.up*lift,extent,carSolids,q,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){var c=carSolids[i];if(c!=car.Collider&&!CarSurface(c)){
                    impactPoint=c.bounds.ClosestPoint(center);
                    impactNormal=(center-impactPoint).normalized;return true;
                }}
            return n==carSolids.Length;
        }

        string DrivingReadout()
        {
            if(!driving)return "";
            var car=drivenCar;
            float range=RadioRanges[car.Radio];
            string radio="ВЫКЛ";
            if(range>0)
            {
                radio=range+" м";
                if(pinned||tracked!=SiteKind.None)
                {
                    float distance=Vector2.Distance(FlatPoint(PlayerPosition),FlatPoint(NavigationPoint));
                    if(distance<=range)radio=NavigationText+" · "+Mathf.RoundToInt(distance)+" м";
                }
                else if(world.Sketch!=null)
                {
                    var player=FlatPoint(PlayerPosition);
                    float nearest=range*range;
                    string station=null;
                    foreach(var point in world.Sites.Points)
                    {
                        if(point.Kind==SiteKind.None)continue;
                        var position=point.Place==SketchPlace.Base?world.Post:world.SiteCenter(point.Cell.x,point.Cell.y);
                        float distance=(FlatPoint(position)-player).sqrMagnitude;
                        if(distance>=nearest)continue;
                        nearest=distance;station=point.Name;
                    }
                    if(station!=null)radio=station+" · "+Mathf.RoundToInt(Mathf.Sqrt(nearest))+" м";
                }
            }
            if(car.Pickup is RustVehiclePhysics motor)return $"{motor.SpeedKmh:0} КМ/Ч   ·   {(motor.Gear<0?"R":motor.Gear.ToString())}   ·   [{GameKeys.Label(KeyCode.F)}] ФАРЫ   [{GameKeys.Label(KeyCode.U)}] РАДИО   [{GameKeys.Label(KeyCode.LeftShift)}+{GameKeys.Label(KeyCode.U)}] МУЗЫКА   [{GameKeys.Label(KeyCode.R)}] ПЕРЕВЕРНУТЬ   [{GameKeys.Label(KeyCode.Space)}] ТОРМОЗ   [{GameKeys.Label(KeyCode.G)}] ВЫХОД";
            if(car.Pickup)return $"{Mathf.RoundToInt(car.Pickup.SpeedKmh)} КМ/Ч   ·   {(car.Pickup.Gear<0?"R":car.Pickup.Gear.ToString())}   ·   [{GameKeys.Label(KeyCode.E)}] ФАРЫ   [{GameKeys.Label(KeyCode.R)}] ТОЛКНУТЬ   [{GameKeys.Label(KeyCode.U)}] РАДИО   [{GameKeys.Label(KeyCode.LeftShift)}+{GameKeys.Label(KeyCode.U)}] МУЗЫКА   [{GameKeys.Label(KeyCode.Space)}] ТОРМОЗ   [{GameKeys.Label(KeyCode.F)}] ВЫХОД";
            if(car.Wrecked)return $"МАШИНА РАЗБИТА   ·   [{GameKeys.Label(KeyCode.F)}] ВЫЙТИ";
            return Mathf.RoundToInt(Mathf.Abs(car.Speed)*3.6f)+" КМ/Ч   ·   КУЗОВ "+Mathf.RoundToInt((1-car.Damage)*100)+$"%   ·   [{GameKeys.Label(KeyCode.U)}] РАДИО "+radio+$"   ·   [{GameKeys.Label(KeyCode.LeftShift)}+{GameKeys.Label(KeyCode.U)}] "+
                "МУЗЫКА"+$"   ·   [{GameKeys.Label(KeyCode.Space)}] ТОРМОЗ   [{GameKeys.Label(KeyCode.F)}] ВЫХОД";
        }
    }
}
