using UnityEngine;

namespace Sector17
{
    internal sealed class SketchPassengerDoor : MonoBehaviour
    {
        internal SketchRailTraffic Traffic;
        internal int Train, Side;
    }

    internal sealed partial class SectorGame
    {
        SketchRailTraffic passengerTraffic;
        int passengerTrain, passengerLeaveFrame=-1;
        float passengerLook;
        Vector3 passengerOrigin;
        float passengerOriginYaw;
        Light passengerCabinLight;
        internal bool passengerRiding=>passengerTraffic!=null;

        void BeginPassengerRide(Interaction action)
        {
            if(Indoor||Frozen||driving||noclipActive||passengerRiding ||
                Time.frameCount==passengerLeaveFrame||world==null)return;
            var door=action.GetComponent<SketchPassengerDoor>();
            if(door==null||door.Traffic==null||door.Traffic!=world.RailTraffic || !action.gameObject.activeInHierarchy ||
                !door.Traffic.TryBoardingStop(door.Train,out var stop) ||
                door.Traffic.PlatformDoorSide(door.Train,stop)!=door.Side ||
                Vector3.Distance(action.transform.position,eye.transform.position)>3.75f ||
                !TryPlatformFloor(PlayerPosition,stop.Index,out var floor) || PlayerPosition.y-floor.y>.58f)return;

            if(!ExteriorAllows(floor,PlayerBoundaryMargin)){BoundaryNotice();return;}
            passengerOrigin=floor+Vector3.up*.08f;passengerOriginYaw=yaw;
            passengerTraffic=door.Traffic;passengerTrain=door.Train;passengerLook=-22;pitch=0;
            controller.enabled=false;
            flashOn=false;UpdateFlashlightPower();
            Running=false;crouched=false;vertical=rollClock=dashClock=phaseDelay=0;
            recoil=Vector3.zero;pendingPocket=false;target=holding=null;interactionTime=0;
            ResetSprintCamera();ClearTreeMark();HideWorkbenchPreview();ResetStrike();viewArms.gameObject.SetActive(false);
            if(passengerCabinLight==null)
            {
                passengerCabinLight=IndustrialArt.Group(eye.transform,"Свет пассажирского салона",Vector3.zero).gameObject.AddComponent<Light>();
                passengerCabinLight.type=LightType.Point;passengerCabinLight.range=5;
                HdrpWorldLighting.InitPunctual(passengerCabinLight);passengerCabinLight.color=new Color(1,.79f,.58f);passengerCabinLight.intensity=HdrpWorldLighting.Candela(.68f);
                passengerCabinLight.shadows=LightShadows.None;
            }
            passengerCabinLight.enabled=true;
            FollowPassengerTrain();
            Sound("relay",.42f);
        }

        void PassengerMovement()
        {
            if(GameKeys.Down(KeyCode.F)||GameKeys.Down(KeyCode.G))
                if(TryExitTrain())return;
            if(!verifying)
            {
                passengerLook=Mathf.Clamp(passengerLook+Input.GetAxisRaw("Mouse X")*sensitivity,-106,106);
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*sensitivity,-55,54);
            }
            FollowPassengerTrain();
        }

        void FollowPassengerTrain()
        {
            var car=passengerTraffic==null?null:passengerTraffic.PassengerCar(passengerTrain);
            if(car==null || world==null || passengerTraffic!=world.RailTraffic)
            {
                ResetPassenger(true);
                return;
            }
            var seat=car.TransformPoint(passengerTraffic.SeatEye(passengerTrain));
            if(!ExteriorAllows(seat,PlayerBoundaryMargin)){ResetPassenger(true);BoundaryNotice();return;}
            pawn.position=seat-Vector3.up*1.58f;
            yaw=car.eulerAngles.y+passengerLook;
            pawn.rotation=Quaternion.Euler(0,yaw,0);
            eye.transform.localPosition=Vector3.up*1.58f;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,Mathf.Clamp(Mathf.DeltaAngle(0,car.eulerAngles.z),-13,13));
            if(passengerCabinLight!=null)
                passengerCabinLight.transform.position=car.TransformPoint(new Vector3(0,2.77f,-.5f));
            pendingPocket=false;
        }

        bool TryExitTrain()
        {
            if(!passengerRiding)return false;
            if(!passengerTraffic.TryBoardingStop(passengerTrain,out var stop))
            {
                Notice("Выйти можно на остановке");
                return false;
            }
            var car=passengerTraffic.PassengerCar(passengerTrain);
            int side=passengerTraffic.PlatformDoorSide(passengerTrain,stop);
            var point=passengerTraffic.DoorPoint(passengerTrain,side);
            var door=car.TransformPoint(point);
            var across=(stop.Platform-stop.Track).normalized;
            var outwards=new Vector3(across.x,0,across.y);
            var tangent=new Vector3(stop.Forward.x,0,stop.Forward.y);
            Physics.SyncTransforms();
            bool StepOntoDeck(Vector3 p)
            {
                    if(!TryPlatformFloor(p,stop.Index,out var platform))return false;
                    var land=platform+Vector3.up*.09f;
                    if(!ExteriorAllows(land,PlayerBoundaryMargin))return false;
                    float radius=controller.radius+.026f;
                    if(Physics.CheckCapsule(land+Vector3.up*radius,land+Vector3.up*(1.76f-radius),radius,
                        Physics.DefaultRaycastLayers & ~(1<<HoldLayer) & ~(1<<11),QueryTriggerInteraction.Ignore))return false;
                    ResetPassenger();passengerLeaveFrame=Time.frameCount;
                    Teleport(land,Mathf.Atan2(outwards.x,outwards.z)*Mathf.Rad2Deg);
                    Sound("relay",.33f);return true;
            }
            foreach(float gap in new[]{2.85f,2.25f,3.55f})
                foreach(float along in new[]{0f,1.1f,-1.1f,2.1f,-2.1f})
                    if(StepOntoDeck(door+outwards*gap+tangent*along))return true;
            // On curved platforms the door tangent can miss the deck. Check the
            // actual station centreline, retaining the same floor and body tests.
            if(world!=null)for(int i=0;i<15;i++)
            {
                var middle=world.StationDeckAt(stop,((i+1)/2)*(i%2==0?1:-1)*1.24f);
                if(StepOntoDeck(middle)||StepOntoDeck(middle+outwards*.78f))return true;
            }
            Notice("У двери нет свободного места на платформе");
            return false;
        }

        bool TryPlatformFloor(Vector3 around,int stopIndex,out Vector3 floor)
        {
            floor=default;
            float highest=float.NegativeInfinity;
            foreach(var hit in Physics.RaycastAll(around+Vector3.up*.95f,Vector3.down,4.2f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                var deck=hit.collider.GetComponent<SketchBoardingDeck>();
                if(deck==null || (stopIndex>=0 && deck.StopIndex!=stopIndex) || hit.normal.y<.76f || hit.point.y<=highest)continue;
                floor=hit.point;highest=floor.y;
            }
            return !float.IsNegativeInfinity(highest);
        }

        internal bool PlayerOnBoardingPlatform()=>TryPlatformFloor(PlayerPosition,-1,out var floor) &&
            PlayerPosition.y-floor.y<.6f && PlayerPosition.y>=floor.y-.22f;

        void ResetPassenger(bool returnToPlatform=false)
        {
            if(!passengerRiding)return;
            passengerTraffic=null;
            if(passengerCabinLight!=null)passengerCabinLight.enabled=false;
            if(returnToPlatform && world!=null && !Indoor)
            {
                world.LoadAround(passengerOrigin,true);Physics.SyncTransforms();
                pawn.position=passengerOrigin;yaw=passengerOriginYaw;
                pawn.rotation=Quaternion.Euler(0,yaw,0);pitch=0;eye.transform.localRotation=Quaternion.identity;
            }
            controller.height=1.76f;controller.center=Vector3.up*.88f;
            controller.enabled=true;
            viewArms.gameObject.SetActive(started&&!driving);
            vertical=0;target=holding=null;interactionTime=0;pendingPocket=false;
        }

        string PassengerReadout()
        {
            if(!passengerRiding)return "";
            if(passengerTraffic.TryBoardingStop(passengerTrain,out var stop))return stop.Name+$"  ·  [{GameKeys.Label(KeyCode.F)}] ВЫЙТИ";
            return "В ПОЕЗДЕ  ·  СЛЕДУЮЩАЯ: "+passengerTraffic.NextStationName(passengerTrain);
        }
    }
}
