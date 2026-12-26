using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal const int MaxSummonedCars=4;
        internal SketchDriveCar LastSummonedCar {get;private set;}
        internal int SummonedCarCount
        {
            get {
                int count=0;
                foreach(var car in cars)if(car!=null && car.TestSpawned)count++;
                return count;
            }
        }
        Transform temporaryGarage;
        int temporaryCarSerial;

        internal SketchDriveCar SpawnSummonedCar(Vector3 position,Quaternion rotation,float yaw,int style)
        {
            if(SummonedCarCount>=MaxSummonedCars)return null;
            if(temporaryGarage==null)temporaryGarage=IndustrialArt.Group(root,"Тестовые машины",Vector3.zero);
            string id="test-car/"+(++temporaryCarSerial);
            LastSummonedCar=style==PickupStyle
                ? CreatePickup(temporaryGarage,position+rotation*Vector3.up*(PickupRideHeight-.035f),rotation,id,null,true)
                : BuildSketchCar(temporaryGarage,position,rotation,yaw,style,id,null,true);
            return LastSummonedCar;
        }

        internal int ClearSummonedCars()
        {
            int removed=0;
            for(int i=cars.Count-1;i>=0;i--){
                var car=cars[i];
                if(car==null || !car.TestSpawned)continue;
                cars.RemoveAt(i);car.gameObject.SetActive(false);Object.Destroy(car.gameObject);
                removed++;
            }
            LastSummonedCar=null;return removed;
        }
    }

    internal sealed partial class SectorGame
    {
        static readonly float[] SummonRadii={6.6f,9f,12.5f,16f,20f,24f};
        static readonly float[] SummonAngles={0f,30f,-30f,60f,-60f,90f,-90f,125f,-125f,160f,-160f,180f};
        static readonly float[] SummonHeadings={0f,90f,-90f};

        static bool CarCommandTarget(string word)=>word=="car" || word=="cars" || word=="машина" || word=="машину" ||
            word=="машины" || word=="машин" || word=="авто";

        string SummonCarCommand(string[] args)
        {
            const string use="Используйте summon car [jeep|pickup|rustcar] · например summon car rustcar.";
            if(args.Length<2 || args.Length>3 || !CarCommandTarget(args[1]))return use;
            int style=0;
            if(args.Length==3){
                switch(args[2]){
                    case "jeep": case "джип": case "внедорожник": break;
                    case "pickup": case "пикап": style=1;break;
                    case "rustcar": case "пикап17": style=ZoneWorld.PickupStyle;break;
                    default:return use;
                }
            }

            if(!started || world==null || Indoor)return "Вызвать машину можно только снаружи в Зоне.";
            if(world.SummonedCarCount>=ZoneWorld.MaxSummonedCars)
                return "Уже вызваны 4 машины. despawn cars уберёт только тестовые машины.";
            if(!TrySummonCar(style,out var car))
                return "Рядом нет сухой свободной площадки. Подойдите к ровному открытому месту.";
            return "Вызван "+car.gameObject.name.ToLowerInvariant()+$" · [{GameKeys.Label(KeyCode.F)}] сесть за руль. Тестовые машины не сохраняются.";
        }

        string ClearSummonedCarCommand()
        {
            if(world==null)return "Экспедиция не начата.";
            if(driving && drivenCar.TestSpawned)return "Выйдите из вызванной машины перед её удалением.";
            return "Убрано тестовых машин: "+world.ClearSummonedCars()+".";
        }

        bool TrySummonCar(int style,out SketchDriveCar car)
        {
            car=null;
            Vector3 from=PlayerPosition;
            float bearing=yaw;
            world.LoadAround(from,true);
            Physics.SyncTransforms();
            foreach(float radius in SummonRadii)
            foreach(float angle in SummonAngles){
                Vector3 p=from+Quaternion.Euler(0,bearing+angle,0)*Vector3.forward*radius;
                float floor=world.DriveGround(p.x,p.z);
                if(Mathf.Abs(floor-from.y)>5.5f || !SummonClearGround(p))continue;
                p.y=floor;
                if(!SummonVisible(from,p))continue;
                foreach(float turn in SummonHeadings){
                    float heading=Mathf.Repeat(bearing+turn,360);
                    bool pickup=style==ZoneWorld.PickupStyle;
                    if(!ExteriorAllows(p,pickup?ZoneWorld.PickupMargin:CarBoundaryMargin) || !TrySummonPose(p,heading,out var position,out var rotation,pickup))continue;
                    car=world.SpawnSummonedCar(position,rotation,heading,style);
                    if(car==null)return false;
                    Physics.SyncTransforms();return true;
                }
            }
            return false;
        }

        bool SummonClearGround(Vector3 p)
        {
            if(world.Sketch==null)return true;
            var flat=new Vector2(p.x,p.z);
            world.Sketch.Sample(flat,out float water,out _,out float rail);
            return water<-.8f && rail<-1.8f && !world.RailRoadsideReserved(flat,.2f);
        }

        bool SummonVisible(Vector3 from,Vector3 to)
        {
            Vector3 start=from+Vector3.up*.90f;
            Vector3 delta=to+Vector3.up*.90f-start;
            int n=Physics.RaycastNonAlloc(start,delta.normalized,carHits,delta.magnitude,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            if(n==carHits.Length)return false;
            for(int i=0;i<n;i++){
                var collider=carHits[i].collider;
                if(collider==controller || (driving && collider==drivenCar.Collider))continue;
                return false;
            }
            return true;
        }

        internal bool TrySummonPose(Vector3 p,float yaw,out Vector3 position,out Quaternion rotation,bool pickup=false)
        {
            position=default;rotation=default;
            Quaternion level=Quaternion.Euler(0,yaw,0);
            Vector3 front=level*Vector3.forward, right=level*Vector3.right;
            float length=pickup?1.644f:SketchCarArt.HalfWheelbase,track=pickup?.8802f:SketchCarArt.HalfTrack*.88f;
            bool Foot(float along,float across,out float h){
                var point=p+front*along+right*across;
                h=0;
                return SummonClearGround(point) && CarFoot(point,out h) && Mathf.Abs(h-p.y)<=.85f;
            }
            if(!Foot(length,-track,out float fl) || !Foot(length,track,out float fr) ||
                !Foot(-length,-track,out float rl) || !Foot(-length,track,out float rr))return false;
            float upZ=(fl+fr-rl-rr)/(4*length);
            // Left samples use -right in this coordinate convention.
            float upX=(fr+rr-fl-rl)/(4*track);
            if(Mathf.Abs(upZ)>.23f || Mathf.Abs(upX)>.21f)return false;
            for(int s=-1;s<=1;s+=2)
            for(int t=-1;t<=1;t+=2)
                if(!Foot(s*(pickup?2.76f:2.15f),t*(pickup?1.16f:1.10f),out _))return false;
            var climb=new Vector3(front.x,upZ,front.z);
            var across=new Vector3(right.x,upX,right.z);
            rotation=Quaternion.LookRotation(climb,Vector3.Cross(climb,across));
            position=new Vector3(p.x,(fl+fr+rl+rr)*.25f+.035f,p.z);
            Vector3 hull=position+rotation*(Vector3.up*(pickup?1.27f:1.04f));
            var extent=pickup?new Vector3(1.17f,1.15f,2.76f):new Vector3(1.13f,.89f,2.14f);
            const int solidMask=Physics.DefaultRaycastLayers & ~(1<<HoldLayer) & ~(1<<HazardLayer);
            int n=Physics.OverlapBoxNonAlloc(hull,extent,carSolids,rotation,solidMask,QueryTriggerInteraction.Ignore);
            if(n==carSolids.Length)return false;
            for(int i=0;i<n;i++)if(!CarSurface(carSolids[i]))return false;
            if(Physics.CheckBox(hull,extent,rotation,1<<HazardLayer,QueryTriggerInteraction.Collide))return false;
            for(int side=-1;side<=1;side+=2){
                var doorStep=p+right*(side*(pickup?2.12f:1.79f))+front*(pickup?.50f:.39f);
                if(!CarFoot(doorStep,out float h) || Mathf.Abs(h-p.y)>.75f)continue;
                doorStep.y=h;
                if(!Physics.CheckCapsule(doorStep+Vector3.up*.39f,doorStep+Vector3.up*1.43f,.34f,solidMask,QueryTriggerInteraction.Ignore))
                    return true;
            }
            return false;
        }
    }
}
