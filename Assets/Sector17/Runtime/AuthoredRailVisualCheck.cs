using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Diagnostic scan uses exactly the production surface samples/limits. It
        // does not change stock eligibility, spawn, geometry, collision or track.
        bool Rail084SurfaceSurvey(SketchRailTraffic rail,int seed)
        {
            if(!rail||rail.RouteLength<1)return false;
            int samples=0,rejected=0,degenerate=0;float mh=0,mv=0,hs=0,vs=0;
            for(float s=0;s<rail.RouteLength;s+=4f){
                Vector3 a=rail.PositionAt(s-6.25f),b=rail.PositionAt(s+6.25f);
                var axis=(b-a).normalized;var mid=(a+b)*.5f;
                if(axis.sqrMagnitude<.9f){degenerate++;continue;}
                for(int sign=-1;sign<=1;sign+=2){
                    Vector3 delta=rail.PositionAt(s+10*sign)-(mid+axis*10*sign);
                    float horizontal=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude,vertical=Mathf.Abs(delta.y);samples++;
                    if(horizontal>mh){mh=horizontal;hs=s;}if(vertical>mv){mv=vertical;vs=s;}
                    if(horizontal>.90f||vertical>.35f)rejected++;
                }
            }
            bool spacing=rail.RouteLength>=SketchRailTraffic.TrainCount*RailConsistGeometry.MinimumLeadGap;
            Debug.Log($"Rail084 SURVEY seed={seed} surface route={rail.RouteLength:F2}m spacing={spacing} samples={samples} rejected={rejected} degenerate={degenerate} worstH={mh:F3}m@{hs:F1} worstV={mv:F3}m@{vs:F1}; limits H=.90 V=.35");
            return spacing&&samples>0&&rejected==0&&degenerate==0;
        }
        bool Rail084MetroFullSurvey(int seed)
        {
            var net=world?.Metro;if(net==null||net.Stops.Length<2||net.Nodes.Length<2)return false;
            // Entire physical closed ring, not only shortest tickets between
            // adjacent stops; the latter could omit a longer leg. All values
            // are the existing actual MetroNetwork track polyline.
            float length=0;for(int i=1;i<net.Nodes.Length;i++)length+=Vector3.Distance(net.Nodes[i-1],net.Nodes[i]);
            int from=net.Stops[0],samples=0,rejected=0,degenerate=0;float mh=0,mv=0,hs=0,vs=0;
            for(float s=0;s<length;s+=3f){
                var a=net.Point3(from,s-6.25f,1);var b=net.Point3(from,s+6.25f,1);
                var axis=(b-a).normalized;var mid=(a+b)*.5f;
                if(axis.sqrMagnitude<.9f){degenerate++;continue;}
                for(int e=-1;e<=1;e++){
                    float z=e*9.86f;var delta=net.Point3(from,s+z,1)-(mid+axis*z);
                    float horizontal=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude,vertical=Mathf.Abs(delta.y);samples++;
                    if(horizontal>mh){mh=horizontal;hs=s;}if(vertical>mv){mv=vertical;vs=s;}
                    if(horizontal>.67f||vertical>.13f)rejected++;
                }
            }
            Debug.Log($"Rail084 SURVEY seed={seed} metro ring={length:F2}m samples={samples} rejected={rejected} degenerate={degenerate} worstH={mh:F3}m@{hs:F1} worstV={mv:F3}m@{vs:F1}; limits H=.67 V=.13");
            return length>0&&samples>0&&rejected==0&&degenerate==0;
        }
        IEnumerator Rail084Survey()
        {
            verifyWorldLayoutVersion=RailConsistGeometry.Layout;
            bool bank=AuthoredRailBankCheck();Check(bank,"Rail084 survey actual imported stock bank before route verdicts");
            int surfacePass=0,metroPass=0,allPass=0,worlds=0;
            var seeds=new[]{781433,17,30579,42};
            for(int i=0;i<seeds.Length;i++){
                int seed=seeds[i];
                bool loaded=OpenWildFixture(i+1,seed)&&state.worldLayoutVersion==11&&world.RailTraffic;
                Check(loaded,$"Rail084 survey seed {seed}: actual isolated V11 world");
                if(!loaded){if(started)BackToTitle();continue;}
                worlds++;
                bool surface=Rail084SurfaceSurvey(world.RailTraffic,seed);
                bool metro=Rail084MetroFullSurvey(seed);
                bool actualSurface=world.RailTraffic.AuthoredStock,actualMetro=MetroAuthoredRouteFits();
                Debug.Log($"Rail084 SURVEY seed={seed} bank={bank} surfaceEligible={surface} actualStock={actualSurface} metroComplete={metro} actualMetro={actualMetro}");
                if(surface&&actualSurface)surfacePass++;if(metro&&actualMetro)metroPass++;
                if(surface&&actualSurface&&metro&&actualMetro)allPass++;
                Check(bank&&surface&&actualSurface,$"Rail084 survey seed {seed}: full actual surface route eligible, no legacy fallback");
                Check(bank&&metro&&actualMetro,$"Rail084 survey seed {seed}: full actual metro ring eligible, no legacy fallback");
                Check(world.Rail084ResearchClearanceSurvey(seed),$"Rail084 survey seed {seed}: all actual metro shafts/platforms/tube spans separated from attached research B2/B3 and service dungeon envelopes");
                // The island/mainland generator deliberately reserves boarding parcels
                // inland. Validate all *generated* sides on every surveyed seed; neither
                // a nonexistent opposite platform nor an inactive door counts as boarding.
                var rail=world.RailTraffic;bool sideCoverage=surface&&actualSurface;
                var wanted=Enumerable.Range(0,rail.StationCount).GroupBy(n=>Rail084GeneratedSide(rail,rail.StationStop(n))).ToArray();
                int proven=0;
                if(sideCoverage)foreach(var group in wanted){
                    bool sideProof=false;
                    foreach(int n in group){bool boarded=false;int sign=0;yield return AuthoredRailBoardAt(n,(ok,v)=>{boarded=ok;sign=v;},false,false);
                        if(boarded&&sign==group.Key){sideProof=true;break;}}
                    if(sideProof)proven++;else sideCoverage=false;
                }
                Debug.Log($"Rail084 SURVEY platform sides seed={seed} generated={string.Join(",",wanted.Select(g=>g.Key).OrderBy(x=>x))} proven={proven}/{wanted.Length}");
                Check(sideCoverage&&wanted.Length>0&&proven==wanted.Length,$"Rail084 survey seed {seed}: all actual generated platform sides with physical selective doors and F exit");
                if(seed==17||seed==42){
                    bool actualWet=false;
                    if(surface&&actualSurface)yield return Rail084WetCrossingPhysical(seed,b=>actualWet=b);
                    Check(actualWet,$"Rail084 survey seed {seed}: actual reinforced wet crossing stock/rail/deck/pier and riverbed geometry");
                }
                BackToTitle();yield return null;
            }
            Debug.Log($"Rail084 SURVEY SUMMARY worlds={worlds}/4 surface={surfacePass}/4 metro={metroPass}/4 both={allPass}/4");
            Check(worlds==4&&allPass==4,"Rail084 all four sampled new worlds genuinely support authored rail and metro; fallback is not a successful release");
        }
        bool Rail084Visible(AuthoredRailVisual art)
        {
            if(!art||!art.Valid||!art.gameObject.activeInHierarchy)return false;
            var p=eye.WorldToViewportPoint(art.transform.TransformPoint(art.BodyBounds.center));
            return p.z>0&&p.x>-.15f&&p.x<1.15f&&p.y>-.15f&&p.y<1.15f&&
                art.GetComponentsInChildren<MeshRenderer>(true).Any(m=>m.enabled&&m.gameObject.activeInHierarchy&&
                    m.sharedMaterials.All(mat=>mat&&mat.shader&&mat.shader.name=="HDRP/Lit"));
        }
        IEnumerator Rail084Frame(string name)
        {
            var startedUtc=DateTime.UtcNow;
            string png=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"Clean-views",name+".png");
            yield return SaveSettledCleanView(name,20);
            var image=new Texture2D(2,2,TextureFormat.RGB24,false);
            try{
                bool decoded=File.Exists(png)&&File.GetLastWriteTimeUtc(png)>=startedUtc.AddSeconds(-1)&&
                    ImageConversion.LoadImage(image,File.ReadAllBytes(png),false)&&image.width==1440&&image.height==810;
                if(!decoded){Check(false,"Rail084 visual "+name+": no fresh actual 1440x810 GPU frame");yield break;}
                var px=image.GetPixels32();var rank=new int[256];int n=0,readable=0,white=0,pink=0;double sum=0;
                for(int y=40;y<770;y+=8)for(int x=72;x<1368;x+=8){
                    var c=px[y*1440+x];int l=(54*c.r+183*c.g+19*c.b)/256;
                    n++;sum+=l;rank[l]++;if(l>=12)readable++;
                    if(c.r>=250&&c.g>=250&&c.b>=250)white++;
                    if(c.r>=225&&c.b>=225&&c.g<=25)pink++;
                }
                int p90=0,count=0;for(int i=0;i<256;i++){count+=rank[i];if(count>=n*.9f){p90=i;break;}}
                double mean=sum/Math.Max(1,n);
                Debug.Log($"Rail084 physical receiver {name} railWeight={s17Lighting.CurrentRailWeight:F3} finalEV={s17Lighting.CurrentExposureEV:F2} coveredMetro={s17Lighting.CurrentCoveredMetroWeight:F3} sunDimmer={s17Lighting.CurrentSunRenderDimmer:F3} moonDimmer={s17Lighting.CurrentMoonRenderDimmer:F3} environmentProbe={s17Lighting.CurrentReflectionProbe:F4}");
            Debug.Log($"Rail084 actual GPU {name} ROI n={n} mean={mean:F2} p90={p90} readable={readable}/{n} white={white}/{n} error-magenta={pink}/{n} clock={clock:F2} weather={weatherOverride}");
                Check(n>0&&mean>=8&&p90>=20&&readable>=n*.12f&&white<=n*.15f&&pink<=Math.Max(2,n/1000),
                    "Rail084 visual "+name+": actual HDRP game frame readable without black/white clipping or error-magenta");
            }finally{Destroy(image);}
        }
        IEnumerator Rail084SurfacePlatform(SketchRailTraffic rail,int train,int station,Transform car,SketchStop stop,Interaction door)
        {
            var art=car.GetComponentInChildren<AuthoredRailVisual>(true);
            var oldFeet=PlayerPosition;float oldYaw=yaw,oldPitch=pitch,oldClock=clock;int mask=eye.cullingMask;
            bool oldCapture=captureWeaponPose;var oldWeather=weatherOverride;
            try{
                // Genuine supported platform, with the actual scheduled coach.
                // A diagonal platform view sees the whole body rather than a
                // close-up of the interaction sprite; the F stance is restored.
                Vector3 feet=default;bool supported=false;
                foreach(float along in new[]{13f,-13f,16f,-16f,10f,-10f}){
                    var p=world.StationDeckAt(stop,along);
                    var hits=Physics.RaycastAll(p+Vector3.up*1.35f,Vector3.down,2.7f,NoclipGroundMask,QueryTriggerInteraction.Ignore);
                    foreach(var h in hits){
                        var deck=h.collider.GetComponentInParent<SketchBoardingDeck>();float radius=controller.radius+.015f;
                        if(!deck||deck.StopIndex!=stop.Index||h.normal.y<.8f)continue;
                        var at=h.point+Vector3.up*.075f;
                        if(Physics.CheckCapsule(at+Vector3.up*radius,at+Vector3.up*(controller.height-radius),radius,NoclipGroundMask,QueryTriggerInteraction.Ignore))continue;
                        feet=at;supported=true;break;
                    }
                    if(supported)break;
                }
                Check(supported,"Rail084 visual surface actual platform collider and standing capsule");if(!supported)yield break;
                Teleport(feet,0);ReclamationLook(art.transform.TransformPoint(art.BodyBounds.center));Physics.SyncTransforms();
                captureWeaponPose=true;eye.cullingMask=mask&~(1<<11);noticeUntil=0;UpdateAmbience();
                bool actual=controller.enabled&&OnActualPassengerDeck(stop,PlayerPosition)&&Rail084Visible(art)&&
                    rail.TryBoardingStop(train,out var current)&&current.Index==stop.Index&&weatherOverride==oldWeather;
                Check(actual,"Rail084 visual actual stopped authored coach from real signed platform");if(!actual)yield break;
                Check(s17Lighting.CurrentRailWeight==0f,"Rail084 exterior standing surface platform retains original outside optics");
            yield return Rail084Frame("084-surface-platform-exterior");
                Check(Mathf.Abs(clock-oldClock)<.25f&&weatherOverride==oldWeather,
                    "Rail084 visual surface retained natural clock/weather while rendering");
            }finally{
                eye.cullingMask=mask;captureWeaponPose=oldCapture;Teleport(oldFeet,oldYaw);pitch=oldPitch;
                eye.transform.localRotation=Quaternion.Euler(oldPitch,0,0);Physics.SyncTransforms();
                UpdateAmbience();
            }
        }
        IEnumerator Rail084MetroPlatform(int station,Transform coach)
        {
            var board=MetroActionAt(ActionKind.MetroBoard,station);
            if(!board||!coach||!activeMetroArt){Check(false,"Rail084 visual actual docked authored Metro/boarding fixture");yield break;}
            var oldFeet=PlayerPosition;float oldYaw=yaw,oldPitch=pitch;int mask=eye.cullingMask;
            bool oldCapture=captureWeaponPose;var oldWeather=weatherOverride;
            try{
                bool aim=DungeonProbeAround(board,out var feet)&&DungeonAim(board,feet)&&FindInteraction()==board;
                Check(aim,"Rail084 visual real supported metro platform F ray");if(!aim)yield break;
                // A close F stance is not a suitable exterior picture. Move along the
                // genuine named station platform, away from the train's real outer hull.
                var nominal=world.MetroPlatformSpawn(station);
                var outward=Vector3.ProjectOnPlane(nominal-coach.position,Vector3.up);
                outward=Vector3.ProjectOnPlane(outward,coach.forward).normalized;
                var target=activeMetroArt.transform.TransformPoint(activeMetroArt.BodyBounds.center);
                bool external=false;
                foreach(float lateral in new[]{3.9f,4.6f,3.2f}){
                    foreach(float along in new[]{-4f,3.8f,0f,-6f,5.5f}){
                        var at=nominal+outward*lateral+Vector3.ProjectOnPlane(coach.forward,Vector3.up).normalized*along;
                        foreach(var h in Physics.RaycastAll(at+Vector3.up*.45f,Vector3.down,1.15f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                            if(h.collider.name!="Платформа"||h.normal.y<.8f)continue;
                            var foot=h.point+Vector3.up*.075f;Teleport(foot,0);Physics.SyncTransforms();
                            var local=activeMetroArt.transform.InverseTransformPoint(eye.transform.position);
                            if(activeMetroArt.BodyBounds.Contains(local)||Mathf.Abs(local.x)<activeMetroArt.BodyBounds.extents.x+2.0f||Vector3.Distance(eye.transform.position,target)<5.5f||
                                !Rail084MetroPlatformSupported(station,PlayerPosition))continue;
                            var delta=target-eye.transform.position;
                            if(Physics.Raycast(eye.transform.position,delta.normalized,out var obstruction,delta.magnitude,1<<8,QueryTriggerInteraction.Ignore)&&!obstruction.collider.transform.IsChildOf(coach))continue;
                            external=true;Debug.Log($"Rail084 true exterior metro platform id={station} feet={PlayerPosition} eyeLocal={local} distance={delta.magnitude:F3}");break;
                        }
                        if(external)break;
                    }
                    if(external)break;
                }
                Check(external,"Rail084 visual real named metro platform with unobstructed eye outside coach actual hull");if(!external)yield break;
                ReclamationLook(target);
                captureWeaponPose=true;eye.cullingMask=mask&~(1<<11);noticeUntil=0;UpdateAmbience();
                bool actual=controller.enabled&&!MetroTripActive&&Time.time>=metroBoardAt&&Rail084Visible(activeMetroArt)&&
                    Vector3.Distance(coach.position,world.Metro.TrackAt(station)+Vector3.up*.145f)<.30f&&weatherOverride==oldWeather;
                Check(actual,"Rail084 visual actual authored car docked in real subway station, gameplay eye");if(!actual)yield break;
                // The existing authored LOD0 body is now a concave runtime collision source.
                // Require the real mesh and a cooked physical aisle at surveyed floor points.
                var group=activeMetroArt.GetComponent<LODGroup>();
                var bodies=group?Array.FindAll(group.GetLODs()[0].renderers,r=>r&&r.name=="body"):Array.Empty<Renderer>();
                var bodyRenderer=bodies.Length==1?bodies[0]:null;
                var bodyMesh=bodyRenderer?bodyRenderer.GetComponent<MeshFilter>():null;
                var shell=bodyRenderer?bodyRenderer.GetComponent<MeshCollider>():null;
                var rigid=coach.GetComponent<Rigidbody>();
                int floorHits=0;
                Physics.SyncTransforms();
                if(shell&&shell.enabled&&!shell.isTrigger){
                    foreach(float z in new[]{-3f,-1f,1f,3f}){
                        var t=activeMetroArt.transform;
                        var ray=new Ray(t.TransformPoint(new Vector3(0,2.1f,z)),-t.up);
                        if(shell.Raycast(ray,out var hit,3f)&&hit.collider==shell&&Vector3.Dot(hit.normal,t.up)>.65f&&
                            Mathf.Abs(t.InverseTransformPoint(hit.point).y-1.105f)<.075f)floorHits++;
                    }
                }
                Check(bodies.Length==1&&bodyMesh&&bodyMesh.sharedMesh&&bodyMesh.sharedMesh.isReadable&&shell&&
                    shell.sharedMesh==bodyMesh.sharedMesh&&rigid&&rigid.isKinematic&&shell.attachedRigidbody==rigid&&floorHits==4,
                    "Rail084 actual authored LOD0 body collision: original mesh, readable, kinematic, surveyed aisle rays "+floorHits+"/4");
                Check(s17Lighting.CurrentRailWeight>.95f,"Rail084 real under-roof platform receives station optics before GPU frame");
                int fixtures=world.PhysicalRailPlatformTubeLights(station);
                Debug.Log($"Rail084 physical platform {station} native diffuse-fitting lights={fixtures}/5");
                Check(fixtures==5,"Rail084 actual V11 deep station owns five active native 1800-lumen ceiling fittings");
                yield return Rail084Frame("084-metro-platform-exterior");
            }finally{
                eye.cullingMask=mask;captureWeaponPose=oldCapture;Teleport(oldFeet,oldYaw);pitch=oldPitch;
                eye.transform.localRotation=Quaternion.Euler(oldPitch,0,0);Physics.SyncTransforms();UpdateAmbience();
            }
        }
        IEnumerator Rail084SeatedFrame(string name,Transform car,bool metro)
        {
            var art=metro?activeMetroArt:car.GetComponentInChildren<AuthoredRailVisual>(true);
            if(!art||!art.Valid){Check(false,"Rail084 visual "+name+": real authored coach absent");yield break;}
            float oldLook=metro?metroLook:passengerLook,oldPitch=pitch;int mask=eye.cullingMask;
            bool oldCapture=captureWeaponPose;var oldWeather=weatherOverride;
            try{
                // Rotate only the normal passenger mouse-look offset, not the
                // actual eye location, train or art. Look across the real aisle.
                pitch=-6f;
                if(metro){metroLook=-60f;SeatInMetro(0);}else{passengerLook=-45f;FollowPassengerTrain();}
                captureWeaponPose=true;eye.cullingMask=mask&~(1<<11);noticeUntil=0;UpdateAmbience();
                var seat=art.transform.TransformPoint(art.SeatEye);
                var local=art.transform.InverseTransformPoint(eye.transform.position);
                bool actual=!(controller.enabled||viewArms.gameObject.activeSelf)&&
                    (metro?MetroTripActive:passengerRiding)&&
                    Vector3.Distance(eye.transform.position,seat)<.30f&&
                    Mathf.Abs(local.x-1.02f)<.24f&&Mathf.Abs(local.y-2.52f)<.24f&&Mathf.Abs(local.z-.4f)<.24f&&weatherOverride==oldWeather;
                Debug.Log($"Rail084 visual {name} actual seat={seat} eye={eye.transform.position} local={local} native source seat cushion Y=1.595, eyeY=2.52");
                Check(actual,"Rail084 visual "+name+": real passenger seat, no free camera or on-foot controls");if(!actual)yield break;
                Check(art.PassengerFixtureCount==3&&s17Lighting.CurrentRailWeight>.99f,"Rail084 occupied actual rail coach: three mounted fittings and local passenger optics");
                yield return Rail084Frame(name);
                Check((metro?MetroTripActive:passengerRiding)&&Vector3.Distance(eye.transform.position,art.transform.TransformPoint(art.SeatEye))<.32f,
                    "Rail084 visual "+name+": player remains attached to real moving/parked coach seat");
            }finally{
                eye.cullingMask=mask;captureWeaponPose=oldCapture;pitch=oldPitch;
                if(metro){metroLook=oldLook;SeatInMetro(0);}else{passengerLook=oldLook;FollowPassengerTrain();}
                UpdateAmbience();
            }
        }
    }
}
