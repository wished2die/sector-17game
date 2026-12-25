using UnityEngine;

namespace Sector17
{
    /// <summary>Exclusive seat ownership and physically safe exits from the actual RustCar.</summary>
    public sealed class VehicleEnterExit : MonoBehaviour
    {
        readonly RaycastHit[] hits=new RaycastHit[24];
        readonly Collider[] overlaps=new Collider[20];
        RustPlayerController player;
        RustCarController rangeCar;
        RustCarAudio occupiedMotor;
        RustDriverHandIK hands;
        public RustCarController Occupied {get;private set;}
        public bool Driving=>Occupied!=null;
        public void Initialize(RustPlayerController controller,RustCarController car)
        {
            player=controller;rangeCar=car;occupiedMotor=null;
            if(car)
            {
                bool lamps=car.HeadlightsOn;car.SetDriver(false);
                var parked=car.GetComponent<RustCarAudio>();if(parked)parked.SetMotor(false,0);
                if(lamps&&!car.HeadlightsOn)car.ToggleHeadlights();
            }
        }
        public RustRangeInteractable Find(Camera camera)
        {
            if(Driving||!camera)return null;
            var origin=player.transform.position+player.transform.forward*.32f+Vector3.up*(player.Crouched?.88f:RustPlayerController.EyeHeight);
            int n=Physics.RaycastNonAlloc(origin,camera.transform.forward,hits,
                3.2f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=hits.Length)return null;
            Collider nearest=null;float best=float.MaxValue;
            for(int i=0;i<n;i++)
            {
                var h=hits[i];if(!h.collider||h.collider.transform.IsChildOf(player.transform)||h.distance>=best)continue;
                nearest=h.collider;best=h.distance;
            }
            return nearest?nearest.GetComponentInParent<RustRangeInteractable>():null;
        }
        public bool TryEnter(RustCarController car)
        {
            if(Driving||!car||(car!=rangeCar && !(car is RustVehiclePhysics))||Vector3.Distance(player.transform.position,car.transform.position)>4.8f)
                return false;
            Occupied=car;player.Controller.enabled=false;
            bool lamps=car.HeadlightsOn;car.SetDriver(true);
            occupiedMotor=car.GetComponent<RustCarAudio>();
            if(occupiedMotor)occupiedMotor.SetMotor(true,car.ForwardSpeed,car.AudioThrottle);
            if(lamps&&!car.HeadlightsOn)car.ToggleHeadlights();
            player.SetDrivingPose(true,car.transform.eulerAngles.y);
            var eye=car is RustVehiclePhysics rig ? rig.driverEye : new Vector3(-.3888f,.70f,-.25f);
            hands=RustDriverHandIK.Bind(player.Animator,car.SteeringWheel,car.transform,car.transform.TransformPoint(eye));
            player.Footsteps.Sit();return true;
        }
        bool ClearExit(Vector3 candidate,out Vector3 feet)
        {
            feet=default;
            int n=Physics.RaycastNonAlloc(candidate+Vector3.up*2.2f,Vector3.down,hits,5.5f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=hits.Length)return false;
            RaycastHit ground=default;float best=float.MaxValue;
            for(int i=0;i<n;i++)
            {
                var h=hits[i];if(!h.collider||h.collider.transform.IsChildOf(Occupied.transform)||
                    h.collider.transform.IsChildOf(player.transform)||h.normal.y<.707f||h.distance>=best)continue;
                ground=h;best=h.distance;
            }
            if(!ground.collider)return false;
            var at=ground.point+Vector3.up*.055f;
            if(!player.InRange(at)||Mathf.Abs(at.y-Occupied.transform.position.y)>1.75f)return false;
            int count=Physics.OverlapCapsuleNonAlloc(at+Vector3.up*.38f,at+Vector3.up*1.43f,.35f,
                overlaps,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count>=overlaps.Length)return false;
            for(int i=0;i<count;i++)if(overlaps[i]&&!overlaps[i].transform.IsChildOf(player.transform))return false;
            feet=at;return true;
        }
        public bool TryExit()
        {
            if(!Occupied)return false;
            if(Occupied.SpeedKmh>5.9f||Occupied.IsPushing){player.Status("Остановите машину, чтобы выйти");return false;}
            var car=Occupied;var flat=Quaternion.Euler(0,car.transform.eulerAngles.y,0);
            Vector3 p=car.transform.position,landing;
            var fleet=car as RustVehiclePhysics;
            float end=fleet ? fleet.bodySize.z*.5f+.9f : 3.35f, door=fleet ? fleet.driverEye.z : .4f;
            if(!ClearExit(p+flat*new Vector3(-2.20f,0,door),out landing)&&
                !ClearExit(p+flat*new Vector3(2.20f,0,door),out landing)&&
                !ClearExit(p+flat*new Vector3(0,0,-end),out landing)&&
                !ClearExit(p+flat*new Vector3(0,0,end),out landing))
            {player.Status("Вокруг нет безопасного места для выхода");return false;}
            bool lamps=car.HeadlightsOn;car.SetDriver(false);
            if(occupiedMotor)occupiedMotor.SetMotor(false,0);
            occupiedMotor=null;
            if(lamps&&!car.HeadlightsOn)car.ToggleHeadlights();
            if(hands)hands.Disconnect();hands=null;
            Occupied=null;player.SetDrivingPose(false,car.transform.eulerAngles.y);
            player.Warp(landing,car.transform.eulerAngles.y);player.Footsteps.Stand();return true;
        }
        public void Drive(Vector2 input,bool brake,bool lamps,bool reset)
        {
            if(!Occupied)return;
            Occupied.Drive(input,brake,lamps,reset);
            if(!occupiedMotor)occupiedMotor=Occupied.GetComponent<RustCarAudio>();
            // Range seat is actual physical authority; update existing recorded motor rig, never create a second one.
            if(occupiedMotor)occupiedMotor.SetMotor(true,Occupied.ForwardSpeed,Occupied.AudioThrottle);
        }
        void OnDisable(){if(hands)hands.Disconnect();hands=null;if(occupiedMotor)occupiedMotor.SetMotor(false,0);occupiedMotor=null;}
    }
}
