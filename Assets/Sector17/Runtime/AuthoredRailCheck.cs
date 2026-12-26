using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool AuthoredRailBankCheck()
        {
            string[] types={"Diesel","Workcart","Flatbed","Tanker","Subway"};
            float[] lengths={19.9f,7.477f,11.852f,12.70f,19.64f};
            int ok=0;
            for(int i=0;i<types.Length;i++){
                var a=AuthoredRailVisual.Load(types[i]);
                if(a&&a.Valid&&Mathf.Abs(a.BodyBounds.size.z-lengths[i])<.20f&&a.GetComponentInChildren<LODGroup>(true)?.lodCount==3&&
                    a.GetComponentsInChildren<MeshRenderer>(true).All(r=>r.sharedMaterials.All(m=>m&&m.shader&&m.shader.name=="HDRP/Lit")))ok++;
                Debug.Log($"Rail084 bank {types[i]} valid={a&&a.Valid} bounds={(a?a.BodyBounds.size:Vector3.zero)}");
            }
            return ok==5&&AuthoredRailVisual.BankReady();
        }
        IEnumerator Rail084AwaitInitialPose()
        {
            var rail=world?.RailTraffic;var first=rail?rail.CarAt(0,0):null;var body=first?first.GetComponent<Rigidbody>():null;
            Debug.Log($"Rail084 initial native pose before fixed: transform={(first?first.position:Vector3.zero)} rigidbody={(body?body.position:Vector3.zero)} frame={Time.frameCount}");
            // Init poses all actual kinematic bodies, but native interpolation can
            // publish their transforms on the next physics/presentation frame.
            // Observe ordinary physics here; do not repair or force pose/visibility.
            yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();yield return null;
            Physics.SyncTransforms();
            Debug.Log($"Rail084 initial native pose after fixed: transform={(first?first.position:Vector3.zero)} rigidbody={(body?body.position:Vector3.zero)} frame={Time.frameCount}");
        }
        bool AuthoredRailGeometry()
        {
            var rail=world?.RailTraffic;if(!rail||!rail.AuthoredStock)return false;
            int models=0,colliders=0,wheelFloor=0,bodyFloor=0,poseAgreement=0;
            float maxTransformY=0,maxBodyY=0,maxPoseDelta=0;
            for(int i=0;i<SketchRailTraffic.TrainCount;i++)
            for(int j=0;j<SketchRailTraffic.CarsPerTrain;j++){
                var c=rail.CarAt(i,j);if(!c)continue;
                var visual=c.GetComponentInChildren<AuthoredRailVisual>(true);if(!visual||!visual.Valid)continue;models++;
                var box=c.GetComponent<BoxCollider>();var size=visual.BodyBounds.size;size.x*=visual.transform.localScale.x;
                if(box&&Vector3.Distance(box.size,size)<.025f&&visual.GetComponentsInChildren<Collider>(true).All(x=>!x.enabled))colliders++;
                var rb=c.GetComponent<Rigidbody>();if(!rb||!rb.isKinematic)continue;
                float ty=Mathf.Abs(c.position.y-world.RailHead(FlatPoint(c.position)));
                float by=Mathf.Abs(rb.position.y-world.RailHead(FlatPoint(rb.position)));
                float delta=Vector3.Distance(rb.position,c.position);
                maxTransformY=Mathf.Max(maxTransformY,ty);maxBodyY=Mathf.Max(maxBodyY,by);maxPoseDelta=Mathf.Max(maxPoseDelta,delta);
                if(ty<.45f)wheelFloor++;if(by<.45f)bodyFloor++;
                // The independent rendered interpolation can lag one ordinary
                // fixed step; it must not be a stale origin or distant body.
                if(delta<.80f)poseAgreement++;
            }
            Debug.Log($"Rail084 actual stock models={models}/64, real body box + no visual duplicate={colliders}/64, rail head aligned={wheelFloor}/64, span={RailConsistGeometry.TotalSpan:F3}, hard gap={rail.HardLeadGap:F3}");
            Debug.Log($"Rail084 actual initialized native geometry rigidRail={bodyFloor}/64 rendered-body agreement={poseAgreement}/64 maxRenderedRailY={maxTransformY:F3} maxBodyRailY={maxBodyY:F3} maxPoseDelta={maxPoseDelta:F3}");
            return models==64&&colliders==64&&wheelFloor==64&&bodyFloor==64&&poseAgreement==64&&rail.HardLeadGap>=RailConsistGeometry.TotalSpan+7.9f;
        }
        string AuthoredRailFingerprint()
        {
            var rail=world.RailTraffic;
            unchecked{
                uint h=2166136261;
                void Mix(int x){h=(h^(uint)x)*16777619;}
                Mix(rail.AuthoredStock?1:0);Mix(state.railArtVersion);Mix(rail.StationCount);Mix(Mathf.RoundToInt(rail.RouteLength*100));
                foreach(var p in world.Sketch.Boundary[0]){Mix(Mathf.RoundToInt(p.x*100));Mix(Mathf.RoundToInt(p.y*100));}
                for(int i=0;i<rail.StationCount;i++){
                    var st=rail.StationStop(i);Mix(st.Index);Mix(Mathf.RoundToInt(st.Track.x*100));Mix(Mathf.RoundToInt(st.Track.y*100));Mix(Mathf.RoundToInt(rail.StationPhase(i)*100));
                }
                for(int i=0;i<2;i++)for(int j=0;j<SketchRailTraffic.CarsPerTrain;j++){
                    var c=rail.CarAt(i,j);var b=c?c.GetComponent<BoxCollider>():null;
                    if(!b){Mix(-1);continue;}
                    foreach(float value in new[]{b.size.x,b.size.y,b.size.z,rail.CarOffset(i,j)})Mix(Mathf.RoundToInt(value*100));
                }
                // A negotiated/rejoined peer must share the actual corrected rail
                // elevations and full metro XYZ nodes, not merely eligibility.
                for(float s=0;s<rail.RouteLength;s+=4f){var p=rail.PositionAt(s);Mix(Mathf.RoundToInt(p.y*100));}
                foreach(var p in world.Metro.Nodes){Mix(Mathf.RoundToInt(p.x*100));Mix(Mathf.RoundToInt(p.y*100));Mix(Mathf.RoundToInt(p.z*100));}
                foreach(int id in world.Metro.Stops){Mix(id);var p=world.Metro.TrackAt(id);Mix(Mathf.RoundToInt(p.x*100));Mix(Mathf.RoundToInt(p.y*100));Mix(Mathf.RoundToInt(p.z*100));}
                Mix(MetroAuthoredRouteFits()?1:0);return h.ToString("x8",System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        float Rail084Gap(SketchRailTraffic rail,int train,float lead,bool both)
        {
            float gap=rail.RouteLength;
            for(int i=0;i<SketchRailTraffic.TrainCount;i++)if(i!=train){
                float ahead=Mathf.Repeat(rail.Distance(i)-lead,rail.RouteLength);
                gap=Mathf.Min(gap,ahead);if(both)gap=Mathf.Min(gap,rail.RouteLength-ahead);
            }
            return gap;
        }
        int Rail084GeneratedSide(SketchRailTraffic rail,SketchStop stop)
        {
            var forward=rail.PositionAt(stop.Along+6.25f)-rail.PositionAt(stop.Along-6.25f);
            var right=Vector3.Cross(Vector3.up,forward).normalized;var outwards=stop.Platform-stop.Track;
            return Vector3.Dot(right,new Vector3(outwards.x,0,outwards.y))<0?-1:1;
        }
        bool Rail084ActualDoorState(Transform car,int side)
        {
            var doors=car.GetComponentsInChildren<SketchPassengerDoor>(true);
            var art=car.GetComponentInChildren<AuthoredRailVisual>(true);
            if(!art||doors.Length!=2||doors.Count(d=>d.Side==side&&d.gameObject.activeInHierarchy)!=1||
                doors.Count(d=>d.Side==-side&&!d.gameObject.activeInHierarchy)!=1)return false;
            // Inspect the actual animation landmarks and physical local leaf transforms;
            // do not infer open/closed solely from the interaction flag.
            var binding=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var type=typeof(AuthoredRailVisual);
            var leaves=(Transform[])type.GetField("doorLeaves",binding).GetValue(art);
            var sides=(int[])type.GetField("doorSides",binding).GetValue(art);
            var travel=(float[])type.GetField("doorTravel",binding).GetValue(art);
            var rest=(Vector3[])type.GetField("rest",binding).GetValue(art);
            if(leaves.Length!=16||sides.Length!=16||travel.Length!=16||rest.Length!=16)return false;
            int opening=0,closed=0;
            for(int i=0;i<leaves.Length;i++){
                if(!leaves[i])continue;
                var motion=leaves[i].localPosition-rest[i];
                var full=leaves[i].parent.InverseTransformVector(art.transform.TransformVector(Vector3.forward*travel[i]));
                if(sides[i]==side&&full.magnitude>.05f&&Vector3.Distance(motion,full)<.035f)opening++;
                if(sides[i]==-side&&motion.magnitude<.01f)closed++;
            }
            Debug.Log($"Rail084 actual platform-selective door leaves side={side} opened={opening}/8 oppositeClosed={closed}/8 oppositeFInactive=True");
            return opening==8&&closed==8;
        }
        IEnumerator AuthoredRailBoardAt(int station,Action<bool,int> result,bool ride,bool visual=false)
        {
            var rail=world.RailTraffic;
            int side=0;
            void Fail(string stage){
                Debug.Log($"Rail084 actual boarding station={station} side={side} stage={stage} passenger={passengerRiding} controller={controller.enabled} pos={PlayerPosition}");
                result(false,side);
            }
            if(station<0||station>=rail.StationCount){Fail("invalid station");yield break;}
            var stop=rail.StationStop(station);int next=(station+1)%rail.StationCount;
            float phase=rail.StationPhase(station)+1.2f,arrive=rail.StationPhase(next)+1.2f;
            float berth=rail.ChainageAt(phase),dest=rail.ChainageAt(arrive);
            // Do not insert test stock into another train's real safety envelope.
            // Choose the closest actual consist for which the desired stopped slot
            // is clear of every other live consist. The production dispatcher,
            // collision gates and timetable still control all ordinary movement.
            int train=-1;float best=float.PositiveInfinity;
            for(int i=0;i<SketchRailTraffic.TrainCount;i++){
                if(Rail084Gap(rail,i,berth,true)<rail.HardLeadGap+9f||
                    (ride&&Rail084Gap(rail,i,dest,true)<rail.HardLeadGap+30f))continue;
                float d=Mathf.Abs(Mathf.Repeat(rail.Distance(i)-berth+rail.RouteLength*.5f,rail.RouteLength)-rail.RouteLength*.5f);
                if(d<best){train=i;best=d;}
            }
            if(train<0){Fail("no safe free consist berth");yield break;}
            LoadStopArea(stop);
            // Test staging is onto the actual marked deck, never an analytic floor
            // nor directly onto the train interior.
            Vector3 feet=default;bool supported=false;
            foreach(float along in new[]{0f,2f,-2f,4f,-4f,6f,-6f}){
                if(!TryPlatformFloor(world.StationDeckAt(stop,along),stop.Index,out var floor))continue;
                var land=floor+Vector3.up*.075f;
                if(Physics.CheckCapsule(land+Vector3.up*.34f,land+Vector3.up*1.42f,.31f,1<<8,QueryTriggerInteraction.Ignore))continue;
                feet=land;supported=true;break;
            }
            if(!supported){Fail("no actual marked platform footing");yield break;}
            Teleport(feet,0);
            rail.SetTrainPhaseForCheck(train,phase);
            yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();yield return null;
            var car=rail.PassengerCar(train);Physics.SyncTransforms();
            bool boardStop=rail.TryBoardingStop(train,out var current)&&current.Index==stop.Index;
            if(!car||!boardStop){Fail("actual timetable not stopped at requested platform");yield break;}
            side=rail.PlatformDoorSide(train,stop);
            yield return new WaitForSeconds(.65f);Physics.SyncTransforms();
            int expectedSide=Rail084GeneratedSide(rail,stop);
            bool correctDoors=side==expectedSide&&rail.TryBoardingStop(train,out current)&&current.Index==stop.Index&&Rail084ActualDoorState(car,side);
            if(!correctDoors){Fail("physical leaves or supported/opposite F side mismatch");yield break;}
            Debug.Log($"Rail084 actual berth station={station} train={train} side={side} leadgap={Rail084Gap(rail,train,rail.Distance(train),true):F2} car={car.position} platform={feet}");
            if(!TryBoardFromRealDeck(car,stop,out var door)){Fail("no real F ray from deck");yield break;}
            if(visual&&ride){
                yield return Rail084SurfacePlatform(rail,train,station,car,stop,door);
                // Obtain a new actual F target after normal interpolation; never
                // reuse a stale ray/pose from before a rendered frame sequence.
                rail.SetTrainPhaseForCheck(train,phase);
                yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();yield return null;
                Physics.SyncTransforms();
                if(!rail.TryBoardingStop(train,out current)||current.Index!=stop.Index||!TryBoardFromRealDeck(car,stop,out door)){
                    Fail("post-capture no real F ray");yield break;
                }
            }
            var hit=FindInteraction(false);if(hit!=door||!OnActualPassengerDeck(stop,PlayerPosition)){Fail("F target/deck changed");yield break;}
            AdvanceInteraction(hit,true,true,.02f);if(hit.Hold>0&&holding==hit)AdvanceInteraction(hit,false,true,4+hit.Hold);
            yield return null;
            Vector3 seat=car.TransformPoint(rail.SeatEye(train));
            bool attached=passengerRiding&&passengerTraffic==rail&&passengerTrain==train&&!controller.enabled&&!viewArms.gameObject.activeSelf&&Vector3.Distance(eye.transform.position,seat)<.30f;
            Debug.Log($"Rail084 actual F boarding station={station} train={train} side={side} attached={attached} seatError={Vector3.Distance(eye.transform.position,seat):F3}");
            if(!attached){if(passengerRiding)ResetPassenger(true);Fail("actual boarding did not attach");yield break;}
            if(ride){
                if(visual)yield return Rail084SeatedFrame("084-surface-passenger-seat",car,false);
                else if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)yield return CaptureFrame("084-authored-rail-interior");
                float from=rail.StationPhase(station),until=rail.StationPhase(next);
                if(until<=from)until+=rail.CycleSeconds;
                float cruise=from;
                for(float s=from;s<until;s+=.25f){
                    float lead=rail.ChainageAt(s);
                    if(rail.SpeedAt(s)>9&&Rail084Gap(rail,train,lead,false)>rail.SoftLeadGap+35f&&
                        Rail084Gap(rail,train,lead,true)>rail.HardLeadGap+12f){cruise=s;break;}
                }
                if(cruise<=from){ResetPassenger(true);Fail("no safe ordinary cruise section");yield break;}
                rail.SetTrainPhaseForCheck(train,cruise);
                // Rigidbody interpolation is published by actual fixed updates;
                // follow the already attached real passenger only after it settles.
                FollowPassengerTrain();yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();yield return null;
                FollowPassengerTrain();
                var before=car.position;var eyeBefore=eye.transform.position;float arcBefore=rail.Distance(train);
                yield return new WaitForSecondsRealtime(.52f);
                var travel=car.position-before;
                float arcTravel=Mathf.Repeat(rail.Distance(train)-arcBefore,rail.RouteLength);
                float eyeDeltaError=Vector3.Distance(eye.transform.position-eyeBefore,travel);
                float seatError=Vector3.Distance(eye.transform.position,car.TransformPoint(rail.SeatEye(train)));
                bool movingAttached=passengerRiding&&passengerTraffic==rail&&passengerTrain==train;
                bool midExitDenied=movingAttached&&!TryExitTrain();
                bool moving=travel.magnitude>.9f&&arcTravel>.9f&&arcTravel<20f&&eyeDeltaError<1.9f&&seatError<.33f&&midExitDenied;
                Debug.Log($"Rail084 actual ordinary ride train={train} cruise={cruise:F2} speed={rail.SpeedAt(cruise):F2} travel={travel.magnitude:F3} chainTravel={arcTravel:F3} eyeDeltaError={eyeDeltaError:F3} seatError={seatError:F3} midExitDenied={midExitDenied} gap={Rail084Gap(rail,train,rail.Distance(train),false):F2} actual={moving}");
                if(!moving){if(passengerRiding)ResetPassenger(true);Fail("ordinary moving seat/exit denial");yield break;}
                LoadStopArea(rail.StationStop(next));
                if(Rail084Gap(rail,train,dest,true)<rail.HardLeadGap+4f){ResetPassenger(true);Fail("arrival berth became occupied");yield break;}
                rail.SetTrainPhaseForCheck(train,arrive);FollowPassengerTrain();
                yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();yield return null;
                FollowPassengerTrain();stop=rail.StationStop(next);LoadStopArea(stop);Physics.SyncTransforms();
            }
            bool stopped=rail.TryBoardingStop(train,out current)&&current.Index==stop.Index;
            bool exited=stopped&&TryExitTrain()&&!passengerRiding&&controller.enabled&&OnActualPassengerDeck(stop,PlayerPosition);
            Debug.Log($"Rail084 actual deck exit station={stop.Index} train={train} departureSide={side} stopped={stopped} exited={exited} pos={PlayerPosition}");
            if(!exited&&passengerRiding)ResetPassenger(true);
            result(exited,side);
        }
        void CheckNativeMetroBody(string tag)
        {
            var body=metroCoach?metroCoach.GetComponentInChildren<MeshCollider>(true):null;
            bool readable=body&&body.sharedMesh&&body.sharedMesh.isReadable;
            Physics.SyncTransforms();
            // Collider.Raycast asks PhysX for the actual cooked coach shell; a non-null
            // mesh reference alone does not establish that runtime cooking succeeded.
            bool solid=false;
            if(readable){
                var b=body.bounds;
                if(b.size.sqrMagnitude>.001f){
                    var above=b.center+Vector3.up*(b.extents.y+1f);
                    solid=body.Raycast(new Ray(above,Vector3.down),out _,b.size.y+2f)||
                        body.Raycast(new Ray(b.center,Vector3.down),out _,b.size.y+2f);
                }
            }
            Check(readable&&solid,tag+" real coach body readable and cooked collision ray; mesh="+(body&&body.sharedMesh?body.sharedMesh.name:"missing"));
        }
        IEnumerator AuthoredMetroProof(bool visual=false)
        {
            if(!MetroAuthoredRouteFits()){Check(false,"Rail084 whole actual metro route clearance rejected authored coach; no claimed metro upgrade");yield break;}
            var stops=world.Metro.Stops;if(stops.Length<2){Check(false,"Rail084 actual metro stops");yield break;}
            int start=stops[0],target=stops[1];
            var platform=world.MetroPlatformSpawn(start);world.LoadAround(platform,true);world.RefreshMetroTube(platform);
            Physics.SyncTransforms();Teleport(platform+Vector3.up*.08f,0);
            Check(Rail084MetroPlatformSupported(start,PlayerPosition),"Rail084 departure supported by real named station platform collider and standing capsule");
            bool selected=MetroRealPress(ActionKind.MetroSchedule,start)&&panel==Panel.Metro&&SelectMetroDestination(target);
            Check(selected&&activeMetroArt&&activeMetroArt.Valid,"Rail084 actual metro kiosk creates authored coach");
            if(selected)CheckNativeMetroBody("Rail084 authored metro");
            if(!selected||!activeMetroArt)yield break;
            yield return new WaitForSecondsRealtime(3.65f);
            var coach=metroCoach;
            if(visual)yield return Rail084MetroPlatform(start,coach);
            bool boarded=MetroRealPress(ActionKind.MetroBoard,start)&&MetroTripActive&&!controller.enabled;
            Check(boarded&&!LeaveMetroCoach(),"Rail084 actual authored metro boarded, no mid-route release");if(!boarded)yield break;
            yield return new WaitForSecondsRealtime(.35f);
            while(metroElapsed<metroDuration*.36f)StepMetroRide(.18f);
            var line=world.Metro;var a=line.Point3(start,metroTrackTravel-6.25f,metroDirection);var b=line.Point3(start,metroTrackTravel+6.25f,metroDirection);
            var at=(a+b)*.5f+Vector3.up*.145f;var seat=activeMetroArt.transform.TransformPoint(activeMetroArt.SeatEye);
            Check(metroCoach==coach&&Vector3.Distance(coach.position,at)<.12f&&Vector3.Distance(eye.transform.position,seat)<.18f,
                "Rail084 actual authored metro chord, camera seat and continuous route");
            Check(Rail084MetroPhysical(start),"Rail084 actual authored metro worst enclosed ring train/rail/tunnel clearance");
            if(visual)yield return Rail084SeatedFrame("084-metro-passenger-seat",coach,true);
            else if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)yield return CaptureFrame("084-authored-metro-interior");
            for(int i=0;i<1000&&!metroStopped;i++)StepMetroRide(.18f);
            Check(metroStopped&&MetroTripActive&&LeaveMetroCoach()&&!MetroTripActive&&controller.enabled&&MetroStationId==target,
                "Rail084 authored metro physical arrival and platform exit");
            Check(!MetroTripActive&&Rail084MetroPlatformSupported(target,PlayerPosition),"Rail084 arrival actual exit onto matching named station platform collider");
        }
        IEnumerator RailContactFix15Proof()
        {
            var rail=world.RailTraffic;
            if(rail==null||!rail.AuthoredStock){Check(false,"FIX15 actual authored stock unavailable");yield break;}
            int train=-1;float phase=0;Vector3 feet=default;
            for(float t=0;t<rail.CycleSeconds&&train<0;t+=.7f){
                float speed=rail.SpeedAt(t),arc=rail.ChainageAt(t);
                if(speed<10||speed>21)continue;
                var point=rail.PositionAt(arc+31f);
                world.Sketch.Sample(new Vector2(point.x,point.z),out float water,out float road,out _);
                if(water>-15||road>-8||!WorldBounds.Contains(point,15f))continue;
                for(int i=0;i<SketchRailTraffic.TrainCount;i++){
                    if(Rail084Gap(rail,i,arc,true)<rail.SoftLeadGap+65f)continue;
                    train=i;phase=t;feet=point+Vector3.up*.03f;break;
                }
            }
            if(train<0){Check(false,"FIX15 isolated clear dry running section unavailable");yield break;}
            creativeMode=false;health=100;world.LoadAround(feet,true);
            Teleport(feet,0);rail.SetTrainPhaseForCheck(train,phase);Physics.SyncTransforms();
            damageGrace=railImpactUntil=0;
            float initialHealth=health,first=rail.Distance(train);int serial=railImpactSerial;
            var at=PlayerPosition;
            for(int i=0;i<Mathf.CeilToInt(5.5f/Time.fixedDeltaTime)&&railImpactSerial==serial;i++)
                yield return new WaitForFixedUpdate();
            float advance=Mathf.Repeat(rail.Distance(train)-first,rail.RouteLength);
            bool hit=railImpactSerial!=serial&&health<initialHealth;
            Debug.Log($"FIX15 rail actual contact train={train} advance={advance:F3} moved={(PlayerPosition-at).magnitude:F3} health={initialHealth:F2}->{health:F2}");
            Check(advance>12f,"FIX15 train advances despite player standing in the swept rail path");
            Check(hit,"FIX15 actual moving carriage-to-player capsule contact and damage, not a proximity trigger");
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield return CaptureFrame("FIX15-moving-rail-contact");
        }

        IEnumerator RailRoadsideFix15Proof()
        {
            var routes=world.RoadsideRailPaths;
            Check(world.WorldLayoutVersion>=12&&routes.Count>0&&routes.Count<=3,
                "FIX15 actual new world roadside routes, not a fake overlay or untested fallback");
            if(routes.Count==0)yield break;
            bool safe=true;
            foreach(var route in routes){
                safe &= route.Length>=95f&&route.Length<=210f;
                for(float s=0;s<=route.Length;s+=1.25f){
                    var at=route.Point(s);var p=new Vector2(at.x,at.z);
                    world.Sketch.Sample(p,out float water,out float road,out float rail);
                    safe &= WorldBounds.Contains(p,15)&&water<-8f&&road<-4.3f&&rail<-8.8f&&world.RailRoadsideReserved(p);
                    safe &= Mathf.Abs(at.y-(world.DriveGround(p.x,p.y)+.24f))<.13f;
                }
            }
            Check(safe,"FIX15 all actual auxiliary route samples supported and isolated from road lanes, water and main ring");
            var nearCells=new System.Collections.Generic.HashSet<Vector2Int>();
            foreach(var route in routes)for(float distance=0;distance<=route.Length+12f;distance+=12f){
                var cell=world.Coordinate(route.Point(Mathf.Min(distance,route.Length)));
                for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)nearCells.Add(cell+new Vector2Int(x,z));
            }
            int ruinCount=0,ruinConflicts=0;
            foreach(var cell in nearCells)if(world.TryWildernessRuin(cell,out var site)){
                ruinCount++;if(world.RailRoadsideReserved(site.Center,site.Radius+5f))ruinConflicts++;
            }
            Check(nearCells.Count>0 && ruinConflicts==0,"FIX15 nearby rural ruins respect auxiliary track reservation; cells="+nearCells.Count+", sites="+ruinCount+", conflicts="+ruinConflicts);
            var wrecks=world.RoadWreckSites;
            Check(wrecks.Count>0 && wrecks.All(w=>!world.RailRoadsideReserved(new Vector2(w.Position.x,w.Position.z),5.1f)),
                "FIX15 roadside wreck survey stays outside actual auxiliary track reservations; sites="+wrecks.Count);
            var first=routes[0];var centre=first.Point(first.Length*.5f);
            var side=Vector3.Cross(Vector3.up,first.Point(first.Length)-first.Point(0)).normalized;
            var feet=centre+side*7f;feet.y=world.DriveGround(feet.x,feet.z)+.08f;
            world.LoadAround(feet,true);Teleport(feet,0);Physics.SyncTransforms();
            var cart=UnityEngine.Object.FindObjectsByType<RailRoadsideShuttle>(FindObjectsSortMode.None)
                .OrderBy(x=>(x.transform.position-centre).sqrMagnitude).FirstOrDefault();
            bool stock=cart&&cart.GetComponent<Rigidbody>()&&cart.GetComponent<BoxCollider>()&&
                cart.GetComponentInChildren<AuthoredRailVisual>(true);
            Vector3 initial=cart?cart.transform.position:Vector3.zero;
            yield return new WaitForSecondsRealtime(1.3f);
            bool moved=stock&&Vector3.Distance(initial,cart.transform.position)>.12f;
            Check(stock&&moved,"FIX15 real imported workcart moves on its separate surveyed siding");
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null&&cart){
                var q=cart.transform.position-eye.transform.position;
                yaw=Mathf.Atan2(q.x,q.z)*Mathf.Rad2Deg;
                pawn.rotation=Quaternion.Euler(0,yaw,0);
                yield return CaptureFrame("FIX15-roadside-rail");
            }
        }

        IEnumerator VerifyAuthoredRail()
        {
            if(!SaveDisk.TestMode||started||lan!=null){Check(false,"Rail084 isolated QA only");yield break;}
            bool visual=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-authored-rail-visual")>=0;
            bool survey=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-authored-rail-survey")>=0;
            if(visual&&SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null){Check(false,"Rail084 visual requires a real graphics device");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;bool oldBase=verifyNoStarterBase,oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldShop=verifyShopVersion,oldBridge=verifyBridgeStyleVersion,oldUrban=verifyUrbanStyleVersion,oldLayout=verifyWorldLayoutVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Rail084-"+Guid.NewGuid().ToString("N"));
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=4;verifyNoStarterBase=true;verifyWorldLayoutVersion=10;
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-rail-contact-only")>=0){
                    verifyWorldLayoutVersion=11;
                    if(!OpenWildFixture(1,781433)){Check(false,"FIX15 isolated moving rail fixture unavailable");yield break;}
                    Check(world.RoadsideRailPaths.Count==0,"FIX15 V11 world keeps old live ring only");
                    yield return RailContactFix15Proof();yield break;
                }
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-roadside-rail-only")>=0){
                    verifyWorldLayoutVersion=12;
                    if(!OpenWildFixture(1,781433)){Check(false,"FIX15 isolated V12 roadside fixture unavailable");yield break;}
                    yield return RailRoadsideFix15Proof();yield break;
                }
                if(survey){yield return Rail084Survey();yield break;}
                if(!OpenWildFixture(2,781433)){Check(false,"Rail084 prior V10 actual slot");yield break;}
                var oldLine=world.Sketch.Boundary[0].ToArray();var oldMetro=world.Metro.Nodes.ToArray();
                var oldMetroStops=world.Metro.Stops.ToArray();
                var oldMetroCentres=oldMetroStops.Select(id=>world.Metro.TrackAt(id)).ToArray();
                var oldMetroPlatforms=oldMetroStops.Select(id=>world.MetroPlatformSpawn(id)).ToArray();
                var oldMetroEntries=oldMetroStops.Select(id=>world.MetroEntry(id)).ToArray();
                var oldRailHeights=oldLine.Select(x=>world.RailHead(x)).ToArray();
                var oldStops=world.Sites.Stops.ToArray();
                var oldLots=world.UrbanPlan.Buildings.ToArray();var oldStreets=world.UrbanPlan.Streets.ToArray();
                bool prior=world.TryReclamationSite(out var plant,out var plantGate)&&world.TryFreightTerminal(out var port,out var portGate)&&
                    world.TryStorageDepot(out var depot,out var depotGate);
                // Definite assignment for short-circuit out values in later pure comparison.
                world.TryFreightTerminal(out port,out portGate);world.TryStorageDepot(out depot,out depotGate);
                Check(prior&&!world.RailTraffic.AuthoredStock&&state.railArtVersion==0&&!AuthoredRailRequested,
                    "Rail084 prior V10 slot retains exact legacy stock and all three monuments");
                int deepSite=oldMetroStops.OrderBy(id=>world.MetroPlatformSpawn(id).y).First();
                bool oldFixture=MetroStreetFixture(deepSite);
                DeepMetroLift oldLift=null;
                bool oldStructure=oldFixture&&Rail084DeepStructure(deepSite,15,out oldLift);
                Check(oldStructure&&world.MetroDrop==31.5f&&world.DeepFlights==15,"Rail084 prior V10 actual 31.5m datum, 15 flights and physical stair/lift geometry");
                if(!oldStructure||!oldLift)yield break;
                var oldUpper=oldLift.UpperStop;var oldLower=oldLift.LowerStop;var oldStreet=world.MetroStreetApproach(deepSite);
                var oldStairRoute=world.MetroStairRoute(deepSite);
                BackToTitle();verifyWorldLayoutVersion=RailConsistGeometry.Layout;
                if(!OpenWildFixture(1,781433)){Check(false,"Rail084 actual new layout11 slot");yield break;}
                Check(state.worldLayoutVersion==11&&state.railArtVersion==1&&state.noStarterBase&&AuthoredRailRequested&&!world.HasStarterBase,
                    "Rail084 new layout11 compatibility marker, no map redesign");
                // V11 retains every horizontal station coordinate/entrance and prior
                // monument; only the station rail/platform Y datum is 24m deeper.
                // The exact historic V10 rail/station geometry is checked on reload.
                bool DeepShift(Vector3 old,Vector3 now)=>old.x==now.x&&old.z==now.z&&Mathf.Abs(old.y-now.y-24f)<.003f;
                Check(oldLine.SequenceEqual(world.Sketch.Boundary[0])&&oldMetroStops.SequenceEqual(world.Metro.Stops)&&
                    oldMetroCentres.Select((p,i)=>DeepShift(p,world.Metro.TrackAt(oldMetroStops[i]))).All(v=>v)&&
                    oldMetroPlatforms.Select((p,i)=>DeepShift(p,world.MetroPlatformSpawn(oldMetroStops[i]))).All(v=>v)&&
                    oldMetroEntries.SequenceEqual(oldMetroStops.Select(id=>world.MetroEntry(id)))&&
                    oldStops.Select(t=>(t.Index,t.Track,t.Platform,t.Forward)).SequenceEqual(world.Sites.Stops.Select(t=>(t.Index,t.Track,t.Platform,t.Forward)))&&
                    oldStreets.SequenceEqual(world.UrbanPlan.Streets)&&SameV3Lots(oldLots,world.UrbanPlan.Buildings,true,out _)&&
                    world.TryReclamationSite(out var p,out var q)&&p==plant&&q==plantGate&&
                    world.TryFreightTerminal(out var f,out var g)&&f==port&&g==portGate&&
                    world.TryStorageDepot(out var d,out var e)&&d==depot&&e==depotGate,
                    "Rail084 exact surface XZ/street entrances, metro platforms and centres shifted only 24m down, urban and all prior monuments retained");
                Check(AuthoredRailBankCheck(),"Rail084 all five actual licensed imported bank prefabs, expected scale/LOD/HDRP");
                Check(world.RailTraffic.AuthoredStock,"Rail084 full actual route supports authored stock; fallback is not a successful upgrade");
                if(!world.RailTraffic.AuthoredStock)yield break;
                yield return Rail084AwaitInitialPose();
                Check(AuthoredRailGeometry(),"Rail084 all 64 actual model/body pairs, rail height and separation");
                bool surfacePhysical=false;yield return Rail084SurfacePhysical(v=>surfacePhysical=v);
                Check(surfacePhysical,"Rail084 supported real surface stock/mesh/terrain proof at worst H/V/grade and bridge");
                var sides=new System.Collections.Generic.HashSet<int>();var expectedSides=new System.Collections.Generic.HashSet<int>();bool moved=false;
                var realRail=world.RailTraffic;int boardedStations=0;
                for(int i=0;i<realRail.StationCount;i++){
                    int expected=Rail084GeneratedSide(realRail,realRail.StationStop(i));expectedSides.Add(expected);
                    int side=0;bool ok=false;
                    yield return AuthoredRailBoardAt(i,(a,b)=>{ok=a;side=b;},!moved,visual);
                    if(ok&&side==expected){sides.Add(side);moved=true;boardedStations++;}
                }
                Debug.Log($"Rail084 actual generated seed={state.seed} platforms={boardedStations}/{realRail.StationCount} expectedSides={string.Join(",",expectedSides.OrderBy(x=>x))} provenSides={string.Join(",",sides.OrderBy(x=>x))}");
                Check(moved&&boardedStations==realRail.StationCount&&sides.SetEquals(expectedSides),"Rail084 all actual generated platform sides, selective doors, ordinary moving camera and safe exit");
                yield return Rail084DeepStationProof(deepSite,oldUpper,oldLower,oldStreet);
                yield return AuthoredMetroProof(visual);
                Check(WriteCurrentCheckpoint(),"Rail084 saves actual layout11");
                BackToTitle();
                Check(SelectWorldSlot(1)&&world.WorldLayoutVersion==11&&state.railArtVersion==1&&world.RailTraffic.AuthoredStock,
                    "Rail084 true layout11 slot reload selects authored geometry");
                BackToTitle();
                Check(SelectWorldSlot(2)&&world.WorldLayoutVersion==10&&state.railArtVersion==0&&!world.RailTraffic.AuthoredStock,
                    "Rail084 old slot reload stays legacy, no implicit migration");
                Check(started&&world.WorldLayoutVersion==10&&oldLine.SequenceEqual(world.Sketch.Boundary[0])&&
                    oldMetro.SequenceEqual(world.Metro.Nodes)&&oldRailHeights.SequenceEqual(oldLine.Select(x=>world.RailHead(x)))&&
                    oldMetroStops.SequenceEqual(world.Metro.Stops)&&oldMetroCentres.SequenceEqual(oldMetroStops.Select(id=>world.Metro.TrackAt(id)))&&
                    oldMetroPlatforms.SequenceEqual(oldMetroStops.Select(id=>world.MetroPlatformSpawn(id)))&&oldMetroEntries.SequenceEqual(oldMetroStops.Select(id=>world.MetroEntry(id)))&&
                    oldStops.Select(t=>(t.Index,t.Track,t.Platform,t.Forward,t.Along)).SequenceEqual(world.Sites.Stops.Select(t=>(t.Index,t.Track,t.Platform,t.Forward,t.Along))),
                    "Rail084 true V10 reload exact XZ/rail head samples, complete old metro node geometry and station identity unchanged");
                DeepMetroLift recalledLift=null;
                bool oldPhysical=started&&world.WorldLayoutVersion==10&&MetroStreetFixture(deepSite)&&Rail084DeepStructure(deepSite,15,out recalledLift);
                Check(oldPhysical&&recalledLift&&world.MetroDrop==31.5f&&world.DeepFlights==15&&recalledLift.UpperStop==oldUpper&&recalledLift.LowerStop==oldLower&&
                    world.MetroStreetApproach(deepSite)==oldStreet&&oldStairRoute.SequenceEqual(world.MetroStairRoute(deepSite)),
                    "Rail084 true V10 reload preserves exact old 15-flight route and real cab endpoints, no depth migration");
            }finally{
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;verifyNoStarterBase=oldBase;verifySketchWorld=oldSketch;
                verifyTerrainVersion=oldTerrain;verifyShopVersion=oldShop;verifyBridgeStyleVersion=oldBridge;verifyUrbanStyleVersion=oldUrban;verifyWorldLayoutVersion=oldLayout;
            }
        }
    }
}
