using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string RideProof="passenger train: ";

        bool TryBoardFromRealDeck(Transform carriage,SketchStop stop,out Interaction entry)
        {
            var side=(stop.Platform-stop.Track).normalized;
            var outside=new Vector3(side.x,0,side.y);
            entry=null;
            foreach(var door in carriage.GetComponentsInChildren<Interaction>())
            {
                if(door.GetComponent<SketchPassengerDoor>()==null ||
                    Vector3.Dot(door.transform.position-carriage.position,outside)<=0)continue;
                foreach(float d in new[]{2.85f,2.25f,3.55f,1.85f,2.65f,3.0f,1.45f,1.05f})
                foreach(float extra in new[]{0f,.42f,-.42f,1f,-1f})
                {
                    var x=door.transform.position+outside*d+carriage.forward*extra+Vector3.up*1.6f;
                    var rays=Physics.RaycastAll(x,Vector3.down,5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    foreach(var hit in rays)
                    {
                        var deck=hit.collider.GetComponentInParent<SketchBoardingDeck>();
                        if(!deck || deck.StopIndex!=stop.Index || hit.normal.y<.8f)continue;
                        var feet=hit.point+Vector3.up*.06f;
                        if(!TransportAim(door,feet))continue;
                        entry=door;return true;
                    }
                }
            }
            return false;
        }

        bool OnActualPassengerDeck(SketchStop stop,Vector3 feet)
        {
            var hits=Physics.RaycastAll(feet+Vector3.up*.35f,Vector3.down,1.7f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            return Array.Exists(hits,h=>h.collider.GetComponentInParent<SketchBoardingDeck>() is SketchBoardingDeck deck &&
                deck.StopIndex==stop.Index && h.normal.y>.8f && Mathf.Abs(h.point.y-feet.y)<.48f);
        }

        void LoadStopArea(SketchStop stop)
        {
            var p=stop.Platform;
            world.LoadAround(new Vector3(p.x,world.DriveGround(p.x,p.y),p.y),true);
            Physics.SyncTransforms();
        }

        IEnumerator VerifyPassengerTrain()
        {
            var tag=RideProof;
            var rail=world?.RailTraffic;
            if(rail==null){Check(false,tag+"requires a real world timetable");yield break;}
            int gameSeed=state.seed;
            bool retained=SaveDisk.Write(state);
            int parkedBefore=state.vehicles?.Count??0;
            const int train=0;
            try
            {
                int n=rail.StationCount,start=-1;
                Interaction door=null;SketchStop first=default;
                Transform carriage=null;
                for(int i=0;i<n;i++)
                {
                    first=rail.StationStop(i);
                    LoadStopArea(first);
                    var platform=first.Platform;
                    Teleport(new Vector3(platform.x,world.DriveGround(platform.x,platform.y)+.3f,platform.y),0);
                    rail.SetTrainPhaseForCheck(train,rail.StationPhase(i)+1.2f);
                    // This test jumps the timetable by kilometres in one frame.
                    // Give the interpolated kinematic carriage two fresh physics
                    // samples before testing the real door collider and platform.
                    yield return new WaitForFixedUpdate();
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    carriage=rail.PassengerCar(train);
                    Physics.SyncTransforms();
                    if(carriage && rail.TryBoardingStop(train,out var boarding) && boarding.Index==first.Index &&
                        TryBoardFromRealDeck(carriage,first,out door)){start=i;break;}
                }
                Check(n>=5 && start>=0 && door,tag+"a stopped scheduled train presents a real E interaction reachable from a station deck");
                if(start<0 || !door || !carriage)yield break;
                var building=Array.Find(generated.GetComponentsInChildren<Transform>(),t=>t.name==StructureNames.Prefix+"Платформа · "+first.Name);
                Check(building && building.GetComponentsInChildren<SketchBoardingDeck>().Length>4 &&
                    building.GetComponentInChildren<MeshRenderer>()!=null && building.GetComponentInChildren<TextMesh>()!=null,
                    tag+"the actual station has a signed, rendered platform with walkable sections");

                var mesh=carriage.GetComponent<MeshFilter>();
                var visible=carriage.GetComponent<MeshRenderer>();
                bool glass=visible && Array.Exists(visible.sharedMaterials,m=>m && m.name=="Пыльные окна пассажирского вагона");
                bool furniture=visible && Array.Exists(visible.sharedMaterials,m=>m && m.name=="#756057");
                var authored=carriage.GetComponentInChildren<AuthoredRailVisual>(true);
                bool detailed=rail.AuthoredStock?authored&&authored.Valid&&authored.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.sharedMesh&&m.sharedMesh.vertexCount>900):
                    mesh&&mesh.sharedMesh&&mesh.sharedMesh.vertexCount>900&&glass&&furniture;
                Check(detailed,tag+"the actual rolling carriage contains furnished interior meshes, upholstery and transparent passenger windows");

                noticeUntil=0;clock=ShiftLength*.36f;UpdateAmbience();
                AdvanceInteraction(FindInteraction(),true,true,.02f);
                if(door.Hold>0 && holding==door)AdvanceInteraction(door,false,true,4+door.Hold);
                yield return null;
                Vector3 seat=carriage.TransformPoint(rail.SeatEye(train));
                bool attached=passengerRiding && !controller.enabled && Vector3.Distance(eye.transform.position,seat)<.30f;
                Check(attached && !viewArms.gameObject.activeSelf,tag+"E uses the real passenger seat camera and disables on-foot control and combat arms");
                if(!attached)yield break;
                yield return CaptureFrame("sketch-passenger-coach");

                int next=(start+1)%n;
                var stop=rail.StationStop(next);
                float from=rail.StationPhase(start),until=rail.StationPhase(next);
                if(until<=from)until+=rail.CycleSeconds;
                float cruise=from;
                for(float t=from;t<until;t+=.25f)
                    if(rail.SpeedAt(t)>9){cruise=t;break;}
                Check(cruise>from,tag+"the route between actual successive platform stops has a moving section");
                if(cruise<=from)yield break;
                rail.SetTrainPhaseForCheck(train,cruise);
                FollowPassengerTrain();
                yield return null;
                Vector3 trainBefore=carriage.position;
                Vector3 eyeBefore=eye.transform.position;
                float distanceBefore=rail.Distance(train);
                yield return new WaitForSecondsRealtime(.42f);
                Vector3 trainTravel=carriage.position-trainBefore;
                Vector3 eyeTravel=eye.transform.position-eyeBefore;
                int nextAttempts=0;
                while(trainTravel.magnitude<.9f && ++nextAttempts<=2)
                {
                    yield return new WaitForSecondsRealtime(.24f);
                    trainTravel=carriage.position-trainBefore;
                    eyeTravel=eye.transform.position-eyeBefore;
                }
                float progress=Mathf.Repeat(rail.Distance(train)-distanceBefore,rail.RouteLength);
                seat=carriage.TransformPoint(rail.SeatEye(train));
                Check(passengerRiding && trainTravel.magnitude>.9f && progress>.25f && progress<60 &&
                    Vector3.Distance(eyeTravel,trainTravel)<1.9f && Vector3.Distance(eye.transform.position,seat)<.33f &&
                    Mathf.Abs(carriage.position.y-world.RailHead(FlatPoint(carriage.position)))<.30f,
                    tag+"the player advances with actual train simulation at rail height; the camera stays attached through track curves");
                Check(!TryExitTrain() && passengerRiding && !controller.enabled,
                    tag+"the E exit route never releases the player mid-trip");
                bool savedWhileRiding=SaveDisk.Write(state);

                LoadStopArea(stop);
                rail.SetTrainPhaseForCheck(train,rail.StationPhase(next)+1.2f);
                FollowPassengerTrain();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                yield return null;
                FollowPassengerTrain();
                LoadStopArea(stop);
                Check(rail.TryBoardingStop(train,out var station) && station.Index==stop.Index,
                    tag+"doors become available again at the actual next stop");
                bool exited=TryExitTrain();
                Check(exited && !passengerRiding && controller.enabled && OnActualPassengerDeck(stop,PlayerPosition),
                    tag+"exiting restores walking on the next station's solid tagged deck, not on live rails or underground");

                Begin(gameSeed,-1,respawn:true);
                Check(savedWhileRiding && !passengerRiding && controller.enabled && !Indoor &&
                    Vector3.Distance(PlayerPosition,world.Base)<3 && (state.vehicles?.Count??0)==parkedBefore,
                    tag+"Continue never saves an in-flight attachment or parked-vehicle record for the train");
            }
            finally
            {
                if(retained)Begin(gameSeed,-1,respawn:true);
            }
        }
    }
}
