using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string MetroProof="metro: ";

        Interaction MetroActionAt(ActionKind kind,int site)
        {
            return Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==kind &&
                i.Variant==site && i.gameObject.activeInHierarchy);
        }

        bool MetroRealPress(ActionKind kind,int site)
        {
            var action=MetroActionAt(kind,site);
            return DungeonProbeAround(action,out var stand) && DungeonUse(action,stand);
        }

        bool MetroWalkGoal(Vector3 goal)
        {
            // Use the real capsule; never snap feet to a synthetic height along these walks.
            int blocked=0;
            for(int step=0;step<330;step++){
                var before=PlayerPosition;
                var left=Vector3.ProjectOnPlane(goal-before,Vector3.up);
                if(left.sqrMagnitude<.045f){
                    controller.Move(Vector3.down*.24f);
                    return !Indoor && controller.enabled && Mathf.Abs(PlayerPosition.y-goal.y)<.62f;
                }
                controller.Move(Vector3.ClampMagnitude(left,.175f)+Vector3.down*.135f);
                var actual=Vector3.ProjectOnPlane(PlayerPosition-before,Vector3.up);
                if(actual.sqrMagnitude<.00014f){if(++blocked>9)return false;}else blocked=0;
            }
            return false;
        }
        // Route coordinates are only horizontal targets. Geometry, including every tread
        // and landing, must support the same capsule the player uses in normal gameplay.
        bool MetroWalkStairs(int site,bool down)
        {
            var route=world.MetroStairRoute(site);
            if(route==null || route.Length<16)return false;
            var center=world.GetDeepMetroLift(site);
            if(!center)return false;
            int first=down?0:route.Length-1,delta=down?1:-1;
            var root=generated;int scene=pawn.gameObject.scene.handle;
            float winding=0,walked=0;
            for(int j=0;j<route.Length;j++){
                int k=first+j*delta;var point=route[k];var prior=PlayerPosition;
                if(!MetroWalkGoal(point) || Indoor || !controller.enabled || root!=generated ||
                    scene!=pawn.gameObject.scene.handle || previous.Count!=0){
                    Debug.Log($"Sector 17 stair obstruction: site={site}, down={down}, waypoint={k}/{route.Length-1}, feet={PlayerPosition:F3}, target={point:F3}; colliders={MetroBlocker(point)}");return false;
                }
                if(j>0){
                    var a=Vector3.ProjectOnPlane(prior-center.UpperStop,Vector3.up);
                    var b=Vector3.ProjectOnPlane(PlayerPosition-center.UpperStop,Vector3.up);
                    if(a.magnitude>.8f && b.magnitude>.8f && Mathf.Abs(point.y-route[k-delta].y)>.3f)
                        winding+=Vector3.SignedAngle(a,b,Vector3.up);
                    walked+=Vector3.ProjectOnPlane(PlayerPosition-prior,Vector3.up).magnitude;
                }
            }
            bool valid=route[0].y-route[route.Length-1].y>24 && walked>60 && Mathf.Abs(winding)>360;
            if(!valid)Debug.Log($"Sector 17 stair shape: site={site}, run={walked:F1}, winding={winding:F0}, drop={route[0].y-route[route.Length-1].y:F1}");
            return valid;
        }
        string MetroBlocker(Vector3 goal)
        {
            var p=PlayerPosition;
            var d=Vector3.ProjectOnPlane(goal-p,Vector3.up).normalized;
            var blockers=Physics.CapsuleCastAll(p+Vector3.up*.39f,p+Vector3.up*1.35f,.295f,d,1f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            var hits=new List<string>();
            foreach(var h in blockers)if(!(h.collider is CharacterController))hits.Add(h.collider.name+" / "+h.collider.transform.parent?.name+" @"+h.distance.ToString("F2"));
            return string.Join(";",hits);
        }
        IEnumerator MetroViewShot(string label)
        {
            yield return null;
            var old=eye.targetTexture;var active=RenderTexture.active;bool arms=viewArms.gameObject.activeSelf;
            var rt=RenderTexture.GetTemporary(1120,700,24,RenderTextureFormat.ARGB32);
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try{
                viewArms.gameObject.SetActive(false);eye.targetTexture=rt;eye.Render();RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
                string path=System.IO.Path.Combine(string.IsNullOrEmpty(SaveDisk.SlotTestDirectory)?
                    System.IO.Path.Combine(Application.temporaryCachePath,"PlayerCheck"):SaveDisk.SlotTestDirectory,label+".png");
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());Debug.Log("Sector 17 captured "+path);
            }finally{viewArms.gameObject.SetActive(arms);eye.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);Destroy(tex);}
        }

        void MetroLookAt(Vector3 point)
        {
            var diff=point-eye.transform.position;
            yaw=Mathf.Atan2(diff.x,diff.z)*Mathf.Rad2Deg;
            pitch=-Mathf.Atan2(diff.y,Mathf.Sqrt(diff.x*diff.x+diff.z*diff.z))*Mathf.Rad2Deg;
            pawn.rotation=Quaternion.Euler(0,yaw,0);
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
        }
        bool MetroPressHere(Interaction action)
        {
            if(!action)return false;
            MetroLookAt(action.transform.position);
            if(FindInteraction()!=action){
                Debug.Log($"Sector 17 metro button ray missed {action.name}; feet={PlayerPosition:F3}, button={action.transform.position:F3}, hit={FindInteraction()?.name}");
                return false;
            }
            AdvanceInteraction(action,true,true,.02f);
            if(action.Hold>0 && holding==action)AdvanceInteraction(action,false,true,4+action.Hold);
            return true;
        }

        bool MetroCycleLift(DeepMetroLift lift,bool toUpper,bool aboard)
        {
            float y=lift.Floor.y,py=PlayerPosition.y,net=0,travel=0;int movingFrames=0;
            bool doorsClosed=false;var startWorld=world;int scene=pawn.gameObject.scene.handle;
            for(int tick=0;tick<650 && !lift.IsOpen(toUpper);tick++){
                StepDeepMetroLifts(.04f);
                float df=lift.Floor.y-y,dp=PlayerPosition.y-py;
                if(Mathf.Abs(df)>.001f){
                    movingFrames++;travel+=Mathf.Abs(df);net+=df;
                    if(Mathf.Abs(df)>.52f || (aboard && (Mathf.Abs(dp-df)>.23f || Mathf.Abs(PlayerPosition.y-lift.Floor.y)>.48f)) ||
                        (!aboard && Mathf.Abs(dp)>.12f) || (toUpper?df<-.008f:df>.008f) ||
                        lift.IsOpen(false) || lift.IsOpen(true)){
                        Debug.Log($"Sector 17 lift mismatch: up={toUpper}, aboard={aboard}, tick={tick}, dy={df:F3}, pawnDy={dp:F3}, cab={lift.Floor:F3}, feet={PlayerPosition:F3}");return false;
                    }
                    doorsClosed=true;
                }
                if(Indoor || previous.Count!=0 || !controller.enabled || world!=startWorld || pawn.gameObject.scene.handle!=scene)return false;
                y=lift.Floor.y;py=PlayerPosition.y;
            }
            bool good=doorsClosed && movingFrames>=30 && travel>24 && Mathf.Abs(net)>24 && lift.IsOpen(toUpper) && !lift.IsOpen(!toUpper) &&
                Mathf.Abs(lift.Floor.y-(toUpper?lift.UpperStop.y:lift.LowerStop.y))<.08f;
            if(!good)Debug.Log($"Sector 17 lift incomplete: upper={toUpper}, aboard={aboard}, frames={movingFrames}, metres={net:F2}, floor={lift.Floor:F3}, upperOpen={lift.IsOpen(true)}, lowerOpen={lift.IsOpen(false)}");
            return good;
        }
        bool MetroDoorBlocks(DeepMetroLift lift,bool upper)
        {
            var hall=lift.HallPoint(upper);var car=upper?lift.UpperStop:lift.LowerStop;
            var delta=Vector3.ProjectOnPlane(car-hall,Vector3.up);
            return Array.Exists(Physics.RaycastAll(hall+Vector3.up*1.1f,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),
                h=>!(h.collider is CharacterController) && Mathf.Abs(h.normal.y)<.35f && h.distance>.1f);
        }
        bool MetroStreetFixture(int site)
        {
            var street=world.MetroStreetApproach(site);
            world.LoadAround(street,true);world.RefreshMetroTube(street);Physics.SyncTransforms();
            Teleport(street+Vector3.up*.12f,world.MetroExitYaw(site)+180);
            controller.Move(Vector3.down*.33f);
            return world.GetDeepMetroLift(site)!=null;
        }
        bool MetroEnterFromStreet(int site,Vector3 entry)
        {
            return MetroStreetFixture(site) && MetroWalkStairs(site,true) && !Indoor &&
                Vector3.Distance(PlayerPosition,world.MetroPlatformSpawn(site))<.8f;
        }
        bool MetroExitToStreet(int site,Vector3 entry)
        {
            return MetroWalkStairs(site,false) && !Indoor && !MetroTripActive && controller.enabled &&
                Vector3.Distance(PlayerPosition,world.MetroStreetApproach(site))<.8f;
        }
        IEnumerator VerifyMetroLiftAndViews(int site)
        {
            if(!MetroStreetFixture(site)){Check(false,MetroProof+"streamed lift and lobby exist at the street entrance");yield break;}
            var lift=world.GetDeepMetroLift(site);var route=world.MetroStairRoute(site);
            var hall=lift.HallPoint(true);
            var street=world.MetroStreetApproach(site);var arrival=Vector3.ProjectOnPlane(street-hall,Vector3.up).normalized;
            var outside=street+arrival*8.0f;outside.y=world.Height(outside.x,outside.z)+.08f;
            if(MetroWalkGoal(outside)){MetroLookAt(hall+Vector3.up*1.8f);noticeUntil=0;yield return MetroViewShot("deep-metro-entrance");}
            if(!MetroWalkGoal(street)){Check(false,MetroProof+"walk from the pavilion forecourt back to the street doorway");yield break;}
            MetroLookAt(hall+Vector3.up*1.5f);noticeUntil=0;yield return MetroViewShot("deep-metro-vestibule");
            bool walked=true;
            int upperJoin=0;
            for(int j=1;j<route.Length;j++)
                if(Vector3.Distance(route[j],world.MetroStairLanding(site,true))<Vector3.Distance(route[upperJoin],world.MetroStairLanding(site,true)))upperJoin=j;
            for(int j=0;j<=upperJoin && walked;j++)walked=MetroWalkGoal(route[j]);
            bool hallReached=walked && MetroWalkGoal(hall);bool parked=lift.IsOpen(true),guarded=MetroDoorBlocks(lift,false);
            bool upper=hallReached && parked && guarded && MetroWalkGoal(lift.UpperStop);
            if(!upper)Debug.Log($"Metro elevator enter: site={site}, upperJoin={upperJoin}, walked={walked}, hall={hallReached}, open={parked}, guarded={guarded}, feetLocal={lift.transform.InverseTransformPoint(PlayerPosition):F3}, blockersTowardHall={MetroBlocker(hall)}, blockersTowardCab={MetroBlocker(lift.UpperStop)}");
            Check(upper,MetroProof+"walk from the street into the parked elevator; a solid landing door guards the empty shaft below");
            if(upper){
                MetroLookAt(lift.CarControl.transform.position);yield return MetroViewShot("deep-metro-lift");
                bool requested=MetroPressHere(lift.CarControl);
                bool doorway=requested && MetroWalkGoal(lift.DoorwayPoint(true));
                var before=lift.Floor;
                if(doorway)for(int i=0;i<55;i++)StepDeepMetroLifts(.04f);
                bool safe=doorway && Vector3.Distance(before,lift.Floor)<.035f && !MetroDoorBlocks(lift,true) &&
                    controller.enabled && !Indoor && MetroWalkGoal(lift.UpperStop);
                Check(safe,MetroProof+"a passenger in the doorway holds the doors open and prevents lift departure");
                bool down=safe && MetroCycleLift(lift,false,true) && MetroWalkGoal(lift.HallPoint(false));
                Check(down && MetroDoorBlocks(lift,true),MetroProof+"actual cab button lowers the standing player continuously, and opens only the bottom landing");
                bool back=down && MetroWalkGoal(lift.LowerStop) && MetroPressHere(lift.CarControl) && MetroCycleLift(lift,true,true) && MetroWalkGoal(hall);
                Check(back,MetroProof+"return ride carries the same capsule from concourse to street and lets the player walk out");
            }
            if(!walked || !MetroWalkGoal(world.MetroStairLanding(site,true))){
                Check(false,MetroProof+"upper lift landing connects to the stairs");yield break;
            }
            int middle=(upperJoin+route.Length-1)/2;
            for(int j=upperJoin;j<route.Length;j++){
                if(!MetroWalkGoal(route[j])){Check(false,MetroProof+"walk from upper lift through winding stairs to lower platform");yield break;}
                if(j==route.Length-2){
                    MetroLookAt(lift.LowerStop+lift.transform.right*13f+lift.transform.forward*26f+Vector3.up*1.52f);
                    noticeUntil=0;yield return MetroViewShot("deep-metro-station");
                }
                if(j==middle){MetroLookAt(Vector3.Lerp(route[j+1],new Vector3(lift.Floor.x,route[j+1].y,lift.Floor.z),.33f)+Vector3.up*.50f);noticeUntil=0;yield return MetroViewShot("deep-metro-stairwell");}
            }
            MetroLookAt(world.Metro.TrackAt(site)+world.Metro.Heading(site,0,1)*9+Vector3.up*1.45f);
            noticeUntil=0;yield return MetroViewShot("deep-metro-platform");
            int lowerJoin=route.Length-1;
            for(int j=route.Length-2;j>=0;j--)
                if(Vector3.Distance(route[j],world.MetroStairLanding(site,false))<Vector3.Distance(route[lowerJoin],world.MetroStairLanding(site,false)))lowerJoin=j;
            bool lower=true;
            for(int j=route.Length-1;j>=lowerJoin && lower;j--)lower=MetroWalkGoal(route[j]);
            lower=lower && MetroWalkGoal(lift.HallPoint(false));
            bool call=lower && !lift.IsOpen(false) && MetroDoorBlocks(lift,false) && MetroPressHere(lift.LowerCall) && MetroCycleLift(lift,false,false);
            if(!call)Debug.Log($"Metro lower hall: lower={lower}, feetLocal={lift.transform.InverseTransformPoint(PlayerPosition):F3}, blockers={MetroBlocker(lift.HallPoint(false))}, gated={MetroDoorBlocks(lift,false)}, open={lift.IsOpen(false)}");
            Check(call && MetroWalkGoal(lift.LowerStop),MetroProof+"the lower hall call summons the empty car while the passenger stays outside the locked shaft");
        }

        bool MetroMarkersMatch(HashSet<int> serving)
        {
            if(atlasMetroSpots.Length!=serving.Count)return false;
            var unmatched=new HashSet<int>(serving);
            foreach(var spot in atlasMetroSpots)
            {
                if(!unmatched.Remove(spot.Site) || !world.TryMetroEntry(spot.Site,out var resolved) ||
                    Vector3.Distance(spot.Entry,resolved)>.015f || Vector2.Distance(spot.Position,FlatPoint(resolved))>.015f ||
                    !spot.Name.Contains(MetroTitle(spot.Site)))return false;
            }
            return unmatched.Count==0;
        }

        IEnumerator VerifyMetro()
        {
            const string tag=MetroProof;
            const int seed=718949,legacySeed=718951;
            int restored=state.seed,layoutFlag=verifyWorldLayoutVersion;
            bool retained=SaveDisk.Write(state);
            try
            {
                verifyWorldLayoutVersion=1;
                Begin(seed,AntiMemory,newWorld:true,respawn:true);
                var serving=new HashSet<int>{2,8,14,16,1,9,3};
                bool valid=world.MetroAvailable && serving.SetEquals(SketchMetro.SiteIndices) && world.Metro!=null && serving.SetEquals(world.Metro.Stops);
                for(int id=0;id<world.Sites.Points.Length;id++)
                {
                    bool resolved=world.TryMetroEntry(id,out var entry);
                    valid &= resolved==serving.Contains(id);
                    if(resolved)valid &= world.Sketch.Water(FlatPoint(entry))<0;
                }
                Check(valid,tag+"exactly seven allowed stations resolve to dry surface entrances, with no service at excluded locations");
                if(!valid)yield break;

                Open(Panel.Map);atlasZoom=0;SketchChart();
                var px=mapImage.GetPixels32();
                int purple=0;foreach(var c in px)if(c.r>152 && c.b>192 && c.r>c.g*1.13f && c.b>c.r*1.10f)purple++;
                var line=world.MetroLine;
                bool endpoints=line.Length>18 && (line[0]-line[line.Length-1]).magnitude<.025f;
                foreach(int id in serving)endpoints &= Array.Exists(line,p=>Vector2.Distance(p,FlatPoint(world.Metro.TrackAt(id)))<.03f);
                bool liveMarkers=MetroMarkersMatch(serving);
                Debug.Log($"Sector 17 metro atlas telemetry: violet={purple}; markers={liveMarkers}; track anchors={endpoints}; route samples={line.Length}");
                Check(liveMarkers && purple>25 && endpoints,
                    tag+"the live violet line and all atlas markers use the exact same real entrance resolver");
                yield return CaptureFrame("sketch-metro-atlas");
                Open(null);

                int connected=0;
                foreach(int site in SketchMetro.SiteIndices)
                {
                    var entry=world.MetroEntry(site);
                    bool entered=MetroEnterFromStreet(site,entry);
                    bool exited=entered && MetroExitToStreet(site,entry);
                    if(exited)connected++;
                    else
                    {
                        Debug.Log($"Sector 17 metro failed surface roundtrip at site {site}: entered={entered}; exited={exited}");
                        if(Indoor)Leave();
                    }
                }
                Check(connected==serving.Count,tag+"the capsule walks the complete winding staircase in BOTH directions at every one of the seven real stations");

                int start=SketchMetro.SiteIndices[0],target=SketchMetro.SiteIndices[1];
                yield return VerifyMetroLiftAndViews(start);
                var startEntry=world.MetroEntry(start);
                var targetEntry=world.MetroEntry(target);
                if(!MetroEnterFromStreet(start,startEntry)){Check(false,tag+"reach the schedule kiosk by walking from the real street");yield break;}
                Check(controller.enabled && !Indoor && previous.Count==0 && PlayerPosition.y<startEntry.y-24,
                    tag+"the station remains under its actual city, without an interior transition");
                // Walk off the platform onto the line, through the station mouth into the
                // actual tunnel and back. The helper moves the same capsule a keypress uses.
                bool trackWalk=MetroWalkGoal(world.Metro.TrackAt(start)+Vector3.up*.08f);
                for(int d=6;d<=36 && trackWalk;d+=6){
                    Vector3 realTrack=world.Metro.Point3(start,d,1)+Vector3.up*.08f;
                    world.RefreshMetroTube(realTrack);Physics.SyncTransforms();
                    trackWalk=MetroWalkGoal(realTrack);
                }
                if(trackWalk){
                    Vector3 facing=world.Metro.Heading(start,36,1);
                    yaw=Mathf.Atan2(facing.x,facing.z)*Mathf.Rad2Deg;pitch=0;
                    pawn.rotation=Quaternion.Euler(0,yaw,0);eye.transform.localRotation=Quaternion.identity;
                    noticeUntil=0;yield return CaptureFrame("sketch-metro-walk");
                }
                bool tunnelWalk=trackWalk;
                for(int d=30;d>=0 && tunnelWalk;d-=6)tunnelWalk=MetroWalkGoal(world.Metro.Point3(start,d,1)+Vector3.up*.08f);
                tunnelWalk=tunnelWalk && MetroWalkGoal(world.MetroPlatformSpawn(start));
                Check(tunnelWalk && previous.Count==0 && !Indoor,tag+"one continuous controlled walk goes from platform along real rails into the tunnel and returns");
                bool kiosk=MetroRealPress(ActionKind.MetroSchedule,start) && panel==Panel.Metro;
                Check(kiosk && !SelectMetroDestination(start) && !SelectMetroDestination(0) && SelectMetroDestination(target) &&
                    MetroTargetId==target && !panel.HasValue,tag+"the real schematic kiosk selects only another served destination");
                if(MetroTargetId!=target)yield break;
                MetroRealPress(ActionKind.MetroBoard,start);
                Check(!MetroTripActive,tag+"the departure door cannot be used before the arriving train docks");
                yield return new WaitForSeconds(3.45f);
                bool docked=metroCoach && metroCoach.gameObject.activeInHierarchy && Vector3.Distance(metroCoach.position,world.Metro.TrackAt(start)+Vector3.up*.9f)<.18f;
                // The old layout's actual meshed cabin/salon now owns a kinematic collision shell.
                // A reference alone is not proof of cooking: raycast onto the real aisle collider.
                if(docked&&!activeMetroArt){
                    var mesh=metroCoach.GetComponentInChildren<MeshFilter>();
                    var shell=mesh?mesh.GetComponent<MeshCollider>():null;
                    var body=metroCoach.GetComponent<Rigidbody>();
                    Physics.SyncTransforms();
                    var floorRay=new Ray(metroCoach.TransformPoint(new Vector3(0,1.65f,0)),-metroCoach.up);
                    bool hits=shell&&shell.Raycast(floorRay,out var floorHit,3f)&&floorHit.collider==shell&&
                        Vector3.Dot(floorHit.normal,metroCoach.up)>.65f;
                    Check(mesh&&mesh.sharedMesh&&mesh.sharedMesh.isReadable&&shell&&shell.sharedMesh==mesh.sharedMesh&&
                        shell.enabled&&!shell.isTrigger&&body&&body.isKinematic&&hits,
                        tag+"legacy cabin retains original readable mesh and real cooked aisle collision");
                }
                var originalCoach=metroCoach;
                bool aboard=MetroRealPress(ActionKind.MetroBoard,start) && MetroTripActive && !controller.enabled && !viewArms.gameObject.activeSelf;
                Check(docked && aboard && !Indoor && !LeaveMetroCoach(),tag+"the train physically reaches the platform, admits E boarding and prevents mid-route exit");
                if(!aboard || !metroCoach)yield break;
                Vector3 from=metroCoach.position;
                // Exercise ordinary update frames first and then advance the identical movement tick.
                float elapsed=metroElapsed;yield return new WaitForSecondsRealtime(.32f);
                bool liveFrames=metroElapsed>elapsed && metroCoach==originalCoach;
                while(metroElapsed<metroDuration*.36f)StepMetroRide(.18f);
                Vector3 seat=metroCoach.TransformPoint(MetroArt.SeatEye);
                var coachMesh=metroCoach.GetComponentInChildren<MeshFilter>();
                var trackPoint=world.Metro.Point3(start,metroTrackTravel,metroDirection);
                Physics.SyncTransforms();
                bool physicalBed=Array.Exists(Physics.RaycastAll(trackPoint+Vector3.up*1.6f,Vector3.down,2.1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),
                    hit=>hit.normal.y>.65f && Mathf.Abs(hit.point.y-trackPoint.y)<.4f);
                Check(liveFrames && metroCoach==originalCoach && Vector3.Distance(MetroMapPosition,from)>35 &&
                    Vector3.Distance(metroCoach.position,trackPoint+Vector3.up*.9f)<.12f &&
                    Vector3.Distance(eye.transform.position,seat)<.07f && coachMesh && coachMesh.sharedMesh.vertexCount>250 &&
                    physicalBed && !Indoor && !LeaveMetroCoach(),
                    tag+"the same 3D coach and passenger travel on the atlas route above the real tunnel collider");
                yield return CaptureFrame("sketch-metro-coach");

                for(int i=0;i<1000 && !metroStopped;i++)StepMetroRide(.18f);
                var atStop=pawn.position;
                bool adjacent=metroStopped && MetroTripActive && Vector3.Distance(metroCoach.position,world.Metro.TrackAt(target)+Vector3.up*.9f)<.15f;
                bool left=LeaveMetroCoach();
                Check(adjacent && left && !MetroTripActive && MetroStationId==target && !Indoor && controller.enabled &&
                    previous.Count==0 && Vector3.Distance(PlayerPosition,atStop)<9 &&
                    Vector3.Distance(PlayerPosition,world.MetroPlatformSpawn(target))<3.2f,
                    tag+"the player stays on the stopped train until exiting locally onto the real destination platform");
                Check(left && MetroExitToStreet(target,targetEntry) && Vector3.Distance(PlayerPosition,startEntry)>100,
                    tag+"walking upstairs at the destination reaches that city's real street without a portal");

                // Beginning an expedition deliberately spawns at base. A reloaded seed
                // must still reconstruct the identical stair/track junctions after streaming.
                var expectedRoute=world.MetroStairRoute(target);var expectedTrack=world.Metro.TrackAt(target);
                bool reload=SaveDisk.Write(state) && Begin(seed,-1,respawn:true);
                var actualRoute=world.MetroStairRoute(target);
                reload &= actualRoute!=null && actualRoute.Length==expectedRoute.Length &&
                    Vector3.Distance(world.Metro.TrackAt(target),expectedTrack)<.03f;
                if(reload)for(int j=0;j<actualRoute.Length;j++)reload &= Vector3.Distance(actualRoute[j],expectedRoute[j])<.04f;
                bool streamed=reload && MetroEnterFromStreet(target,world.MetroEntry(target)) &&
                    MetroWalkGoal(world.Metro.TrackAt(target)+Vector3.up*.08f);
                Check(streamed,tag+"checkpoint reload and chunk streaming restore the same physical station, deep staircase and walkable railway");
                
                Begin(718977,AntiMemory,newWorld:true,respawn:true);
                int secondCount=0;
                foreach(int secondSite in SketchMetro.SiteIndices){
                    if(!world.TryMetroEntry(secondSite,out var secondEntry))continue;
                    if(MetroEnterFromStreet(secondSite,secondEntry) && MetroExitToStreet(secondSite,secondEntry))secondCount++;
                }
                Check(secondCount==serving.Count && Vector3.Distance(world.Metro.TrackAt(target),expectedTrack)>5f,
                    tag+"a second procedurally different world has a two-way physical staircase at each of its seven stations");
                verifyWorldLayoutVersion=0;
                Begin(legacySeed,AntiMemory,newWorld:true,respawn:true);
                Vector3 oldBase=world.Base;
                bool saved=SaveDisk.Write(state);
                verifyWorldLayoutVersion=1;
                Begin(legacySeed,-1,respawn:true);
                Open(Panel.Map);SketchChart();
                bool none=atlasMetroSpots.Length==0;
                foreach(int site in serving)none &= !world.TryMetroEntry(site,out _);
                Check(saved && world.WorldLayoutVersion==0 && !world.MetroAvailable && none &&
                    Vector3.Distance(world.Base,oldBase)<.02f,
                    tag+"continuing a legacy checkpoint leaves the surface, map and station set untouched");
                Open(null);
            }
            finally
            {
                verifyWorldLayoutVersion=layoutFlag;
                if(retained)Begin(restored,-1,respawn:true);
            }
        }
    }
}
