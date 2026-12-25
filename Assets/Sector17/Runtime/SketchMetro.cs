using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal static class SketchMetro
    {
        internal const string Prefix="metro/";
        internal static readonly int[] SiteIndices={2,8,14,16,1,9,3};
        // Transit-only ids do not index the story site's array.
        internal const int LabStop=7,DepotStop=17,CityStop=1,RidgeStop=18;
        // The seven original stations keep their cyclic order. Register their surfaces first.
        static readonly int[] PrototypeRing={2,8,14,16,LabStop,DepotStop,CityStop,RidgeStop,9,3};
        static readonly int[] PrototypePlacement={2,8,14,16,1,9,3,LabStop,DepotStop,RidgeStop};
        internal static int[] Route(int version)=>version>=4?PrototypeRing:SiteIndices;
        internal static int[] Placement(int version)=>version>=4?PrototypePlacement:SiteIndices;
        internal static int SpineIndex(int site)=>site==LabStop?0:site==DepotStop?1:site==CityStop?2:site==RidgeStop?3:-1;
        internal static bool Serves(int version,int site)=>Array.IndexOf(Route(version),site)>=0;
        internal const float BayLength=8;
    }

    internal sealed class MetroNetwork
    {
        internal readonly Vector2[] Line;
        internal readonly Vector3[] Nodes;
        internal readonly bool[] OpenHall;
        internal readonly int[] Stops;
        readonly float[] chain,list;
        readonly float length;
        internal float Length=>length;
        internal float NodeChainage(int index)=>chain[index];
        internal readonly bool V11GeometryValid;
        internal bool? V11AuthoredClearance;
        internal readonly int SpineFirst=-1,SpineLast=-1;
        internal bool HasSpine=>SpineFirst>=0 && SpineLast>SpineFirst;
        internal bool UsesSpine(int from,int to)=>HasSpine && SketchMetro.SpineIndex(from)>=0 && SketchMetro.SpineIndex(to)>=0;
        internal MetroNetwork(ZoneWorld w)
        {
            var valid=new List<int>();
            foreach(int id in SketchMetro.Route(w.WorldLayoutVersion))if(w.TryMetroEntry(id,out _))valid.Add(id);
            Stops=valid.ToArray();list=new float[Stops.Length];
            var pts=new List<Vector3>();var hall=new List<bool>();var stopIdx=new int[Stops.Length];
            V11GeometryValid=w.WorldLayoutVersion>=RailConsistGeometry.Layout&&MetroRailGeometryV11.TryBuild(w,Stops,pts,hall,stopIdx);
            // Old saved layout V0–10 is byte-for-byte its original construction.
            // If V11 cannot survey a valid new route, retain the legacy world for
            // access, but leave authored stock explicitly ineligible (QA must fail).
            Vector3 At(int n)=>w.MetroRailCentre(Stops[(n+Stops.Length)%Stops.Length]);
            Vector3 Dir(int n){
                Vector3 t=-w.MetroEntryForward(Stops[n]);Vector3 aim=At(n+1)-At(n-1);
                return Vector3.Dot(t,aim)>=0?t:-t;
            }
            void Add(Vector3 p,bool open){if(pts.Count>0 && (p-pts[pts.Count-1]).sqrMagnitude<.001f)return;pts.Add(p);hall.Add(open);}
            if(!V11GeometryValid)for(int i=0;i<Stops.Length;i++){
                int next=(i+1)%Stops.Length;var a=At(i);var b=At(next);var f=Dir(i);var g=Dir(next);
                if(i==0)Add(a,true);stopIdx[i]=pts.Count-1;
                Vector3 h=a+f*14,k=b-g*14;Add(h,true);
                // The first and last 54 metres from each portal are unobstructed, tangent approaches.
                // All other tracks must skirt the whole station rather than just its marker.
                const float lead=54f;
                Vector3 first=h+f*lead,last=k-g*lead;
                var outer=new List<Vector3>{first};
                Vector3 h0=first+f*85f,h1=last-g*85f;
                int count=Mathf.Max(8,Mathf.CeilToInt((last-first).magnitude/17f));
                for(int j=1;j<count;j++){
                    float t=(float)j/count,u=1-t;
                    outer.Add(u*u*u*first+3*u*u*t*h0+3*u*t*t*h1+t*t*t*last);
                }
                outer.Add(last);
                int ix=SketchMetro.SpineIndex(Stops[i]);
                if(w.WorldLayoutVersion>=4 && ix>=0 && ix<3 && SketchMetro.SpineIndex(Stops[next])==ix+1)
                    outer=MetroApproachRouting.SketchLeg(first,last,f,g,outer);
                for(int n=0;n<Stops.Length;n++)outer=MetroApproachRouting.Around(outer,At(n));
                void TubePoint(Vector3 p){p.y=Mathf.Min(p.y,w.Height(p.x,p.z)-13f);Add(p,false);}
                for(int j=1;j<5;j++)TubePoint(Vector3.Lerp(h,first,j/5f));
                foreach(var p in outer)TubePoint(p);
                for(int j=1;j<5;j++)TubePoint(Vector3.Lerp(last,k,j/5f));

                Add(k,false);Add(b,true);
            }
            Nodes=pts.ToArray();OpenHall=hall.ToArray();Line=new Vector2[Nodes.Length];chain=new float[Nodes.Length];
            // OpenHall[i] describes the span i-1 -> i. Keep stations level; limit grades outside them.
            if(!V11GeometryValid)for(int pass=0;pass<2;pass++)for(int k=0;k<Nodes.Length;k++){
                int i=pass==0?k:Nodes.Length-1-k,n=pass==0?i-1:i+1;
                if(n<0||n>=Nodes.Length||OpenHall[i]||(i+1<Nodes.Length&&OpenHall[i+1]))continue;
                float run=Vector2.Distance(new Vector2(Nodes[n].x,Nodes[n].z),new Vector2(Nodes[i].x,Nodes[i].z));
                Nodes[i].y=Mathf.Min(Nodes[i].y,Nodes[n].y+run*.12f);
            }
            // The densely sampled first curve cannot drop two metres in a single stride at a platform lip.
            // A station-fixed grade envelope prevents such intentional radius/spacing changes from becoming steps.
            if(!V11GeometryValid)for(int n=0;n<Stops.Length;n++){
                int a=stopIdx[n]+1,b=(n+1==Stops.Length?Nodes.Length-1:stopIdx[n+1])-1;
                float run=0;for(int i=a+1;i<b;i++){
                    Vector3 d=Nodes[i]-Nodes[i-1];run+=new Vector2(d.x,d.z).magnitude;
                    Nodes[i].y=Mathf.Max(Nodes[i].y,Nodes[a].y-.13f*run);}
                run=0;for(int i=b-1;i>a;i--){
                    Vector3 d=Nodes[i]-Nodes[i+1];run+=new Vector2(d.x,d.z).magnitude;
                    Nodes[i].y=Mathf.Max(Nodes[i].y,Nodes[b].y-.13f*run);}
            }
            for(int i=0;i<Nodes.Length;i++){Line[i]=new Vector2(Nodes[i].x,Nodes[i].z);
                if(i>0)chain[i]=chain[i-1]+Vector3.Distance(Nodes[i-1],Nodes[i]);}
            for(int i=0;i<Stops.Length;i++)list[i]=chain[stopIdx[i]];
            length=chain.Length>0?chain[chain.Length-1]:0;
            int firstStop=Array.IndexOf(Stops,SketchMetro.LabStop);
            if(w.WorldLayoutVersion>=4 && firstStop>=0 && firstStop+3<Stops.Length &&
               Stops[firstStop+1]==SketchMetro.DepotStop && Stops[firstStop+2]==SketchMetro.CityStop && Stops[firstStop+3]==SketchMetro.RidgeStop){
                SpineFirst=stopIdx[firstStop];SpineLast=stopIdx[firstStop+3];
            }
        }
        internal bool HasStop(int site)=>Array.IndexOf(Stops,site)>=0;
        float Arc(int site)=>list[Mathf.Max(0,Array.IndexOf(Stops,site))];
        internal float Distance(int from,int to,out int direction){
            if(length<1 || !HasStop(from)||!HasStop(to)){direction=1;return 0;}
            // Regional tickets follow the published service even if the old ring would be a shortcut.
            if(UsesSpine(from,to)){float delta=Arc(to)-Arc(from);direction=delta<0?-1:1;return Mathf.Abs(delta);}
            float c=Mathf.Repeat(Arc(to)-Arc(from),length);direction=c<=length*.5f?1:-1;return direction==1?c:length-c;
        }
        internal Vector3 Point3(int from,float metres,int direction){
            if(length<1||!HasStop(from))return Vector3.zero;
            float s=Mathf.Repeat(Arc(from)+direction*metres,length);
            int a=0,b=chain.Length-1;while(b-a>1){int m=(a+b)/2;if(chain[m]<=s)a=m;else b=m;}
            return Vector3.Lerp(Nodes[a],Nodes[b],(s-chain[a])/Mathf.Max(.001f,chain[b]-chain[a]));
        }
        /// <summary>Check every traversed polyline vertex and endpoint before starting a V5 ride.
        /// The rectangle is convex, so linear spans between valid vertices stay inside.</summary>
        internal bool RouteInside(int from,float metres,int direction)
        {
            if(length<1||!HasStop(from)||!WorldBounds.Contains(Point3(from,0,direction),3f)||
                !WorldBounds.Contains(Point3(from,metres,direction),3f))return false;
            float begin=Arc(from);
            for(int i=0;i<Nodes.Length;i++)
                if(Mathf.Repeat((chain[i]-begin)*direction,length)<=metres&&!WorldBounds.Contains(Nodes[i],3f))return false;
            return true;
        }
        internal Vector3 Heading(int from,float metres,int direction)=>(Point3(from,metres+1,direction)-Point3(from,metres-1,direction)).normalized;
        internal Vector3 TrackAt(int site)=>Point3(site,0,1);
        internal Vector2 Position(int from,float metres,int direction){var p=Point3(from,metres,direction);return new Vector2(p.x,p.z);}
        internal static float Seconds(float distance)=>Mathf.Clamp(12f+distance/85f,18,150);
    }

    internal sealed partial class ZoneWorld
    {
        MetroNetwork metro;
        internal bool MetroAvailable=>WorldLayoutVersion>=1;
        internal MetroNetwork Metro=>MetroAvailable?(metro ??= new MetroNetwork(this)):null;
        internal Vector2[] MetroLine=>Metro?.Line ?? Array.Empty<Vector2>();
        internal string MetroStopName(int id)=>WorldLayoutVersion>=4 && id==SketchMetro.DepotStop?"Складская":
            WorldLayoutVersion>=4 && id==SketchMetro.RidgeStop?"Горный пост":id>=0 && id<Sites.Points.Length?Sites.Points[id].Name:"Служебная линия";
    }

    internal sealed partial class Interior
    {
        void BuildMetroStation(int stop)
        {
            MetroStationArt.BuildStation(art,root,game.MetroTitle(stop));
            game.Attach(root,new Vector3(-2.35f,1.30f,-4),"Выход на поверхность",ActionKind.MetroExit,SketchMetro.Prefix+stop,variant:stop);
            game.Attach(root,new Vector3(2.25f,1.25f,1.6f),"Схема метро и выбор станции",ActionKind.MetroSchedule,SketchMetro.Prefix+stop,variant:stop);
            var board=game.Attach(root,new Vector3(3.60f,1.2f,4.7f),"Выберите станцию у схемы",ActionKind.MetroBoard,SketchMetro.Prefix+stop,variant:stop);
            board.GetComponent<SphereCollider>().radius=.59f;
            var coach=IndustrialArt.Group(root,"Состав на платформе",new Vector3(6.3f,-.16f,29.4f));
            MetroArt.BuildCoach(art,coach);
            coach.gameObject.SetActive(false);
            game.RegisterMetroPlatform(board,coach);
        }
    }

    internal sealed partial class SectorGame
    {
        int metroAt=-1,metroDestination=-1,metroDirection=1;
        float metroBoardAt,metroPulloutAt,metroElapsed,metroDuration,metroDistance,metroTrackTravel,metroLook,metroLabelAt;
        bool metroRiding,metroStopped;
        Transform metroScene,metroCoach;
        Interaction metroDoor;
        AudioSource metroSound;
        bool metroAudioPaused;
        internal bool MetroTripActive=>metroRiding;
        internal int MetroStationId=>metroAt;
        internal int MetroTargetId=>metroDestination;

        internal string MetroTitle(int site)=>world?.MetroStopName(site)??"Служебная линия";
        internal Vector3 MetroMapPosition=>metroCoach!=null && metroRiding?metroCoach.position:pawn.position;

        // Only retained for loading a legacy diagnostic interior, never used by a playable route.
        internal void RegisterMetroPlatform(Interaction board,Transform dock){}

        bool MetroControlInReach(Interaction action)
        {
            return action!=null && world!=null && world.MetroWalkable && !Indoor && !Frozen && !driving &&
                !passengerRiding && !noclipActive && !metroRiding && SketchMetro.Serves(world.WorldLayoutVersion,action.Variant) &&
                Vector3.SqrMagnitude(EyePosition-action.transform.position)<4.3f*4.3f;
        }
        void EnterMetro(Interaction action)
        {
            if(MetroControlInReach(action))Notice($"Спуститесь по лестнице к платформе. Схема у колонны [{GameKeys.Label(KeyCode.F)}].");
        }
        void ExitMetro(){if(!Indoor)Notice("Выход в город по лестнице.");}
        void OpenMetroKiosk(Interaction action)
        {
            if(!MetroControlInReach(action) || !world.Metro.HasStop(action.Variant))return;
            if(metroAt!=action.Variant){ResetMetroSession();metroAt=action.Variant;}
            metroDoor=action.Kind==ActionKind.MetroBoard?action:
                Array.Find(action.transform.parent.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.MetroBoard && i.Variant==metroAt);
            Open(Panel.Metro);
        }
        internal bool SelectMetroDestination(int targetSite)
        {
            if(Indoor || metroRiding || metroAt<0 || world?.Metro==null || !world.Metro.HasStop(targetSite) ||
                metroAt==targetSite || Vector3.Distance(pawn.position,world.MetroPlatformSpawn(metroAt))>22)return false;
            metroDistance=world.Metro.Distance(metroAt,targetSite,out metroDirection);
            if(metroDistance<2)return false;
            // V5 trains may only carry players along an in-bounds route.
            if(WorldBounds.Enabled(world.WorldLayoutVersion)&&!world.Metro.RouteInside(metroAt,metroDistance,metroDirection)){
                BoundaryNotice();return false;
            }
            ReleaseMetroCoach();
            metroDestination=targetSite;metroPulloutAt=0;metroBoardAt=Time.time+3.25f;metroLabelAt=0;
            CreateMetroCoach();
            PositionMetroCoach(metroAt,-22,metroDirection);
            Open(null);
            Notice($"Поезд подходит. Дождитесь остановки и нажмите [{GameKeys.Label(KeyCode.F)}] у края платформы.");
            return true;
        }

        string MetroPlatformText()
        {
            if(metroDestination<0)return "Схема метро и выбор станции";
            float wait=metroBoardAt-Time.time;
            return wait>.01f?"До посадки: "+Mathf.CeilToInt(wait)+" с · "+MetroTitle(metroDestination):
                "В вагон до станции «"+MetroTitle(metroDestination)+$"» [{GameKeys.Label(KeyCode.F)}]";
        }
        Transform metroBoardingRamp;
        Interaction metroSeatControl;
        // The metro dispatcher (not the visual prefab or an LOD) owns the moving
        // collision actor. Only the leading body mesh and moving door leaves are needed.
        void MountMetroCollision()
        {
            var body=metroCoach.gameObject.AddComponent<Rigidbody>();
            body.isKinematic=true;body.useGravity=false;
            if(!activeMetroArt){
                var legacy=metroCoach.GetComponentInChildren<MeshFilter>();
                if(legacy&&legacy.sharedMesh){
                    legacy.gameObject.layer=8;
                    legacy.gameObject.AddComponent<MeshCollider>().sharedMesh=legacy.sharedMesh;
                }
                return;
            }
            foreach(var r in activeMetroArt.GetComponent<LODGroup>().GetLODs()[0].renderers){
                if(!r||!r.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
                if(r.name=="body"){
                    // A convex hull (or one bounding box) would seal the doors and interior.
                    r.gameObject.layer=8;
                    r.gameObject.AddComponent<MeshCollider>().sharedMesh=filter.sharedMesh;
                }else if(r.name.StartsWith("door_",StringComparison.Ordinal)&&r.name.EndsWith("_mesh",StringComparison.Ordinal)){
                    var bounds=filter.sharedMesh.bounds;
                    r.gameObject.layer=8;
                    var leaf=r.gameObject.AddComponent<BoxCollider>();leaf.center=bounds.center;leaf.size=bounds.size;
                }
            }
        }

        // Reuse the station's own slab mesh/material/collider, not a new authored asset.
        // This is a fixed platform ramp while docked; it never stretches from a moving
        // train to the previous station. Its upper face meets the real doorway threshold.
        void SetMetroGangway(int station,bool deployed)
        {
            if(!deployed||!activeMetroArt){if(metroBoardingRamp)metroBoardingRamp.gameObject.SetActive(false);return;}
            if(metroBoardingRamp&&metroBoardingRamp.gameObject.activeSelf)return;
            var platform=world.MetroPlatformSlab(station);
            if(!platform)return;
            int side=MetroDoorSide(station);
            var artRoot=activeMetroArt.transform;
            var sill=activeMetroArt.DoorPoint(side);
            sill.x-=side*.18f;sill.y=1.105f; // actual Subway aisle survey (ArtSource/Rail/INTERIOR_QA.json)
            var high=artRoot.TransformPoint(sill);
            var outward=Vector3.ProjectOnPlane(metroCoach.right*side,Vector3.up).normalized;
            var low=high+outward*2.7f;
            low.y=platform.TransformPoint(Vector3.up*.5f).y-.025f;
            if(!metroBoardingRamp){
                metroBoardingRamp=Instantiate(platform.gameObject,metroScene).transform;
                metroBoardingRamp.name="Metro boarding ramp";
            }
            var run=high-low;
            var rot=Quaternion.LookRotation(run,Vector3.up);
            metroBoardingRamp.SetPositionAndRotation((low+high)*.5f-rot*Vector3.up*.055f,rot);
            metroBoardingRamp.localScale=new Vector3(1.05f,.11f,run.magnitude+.025f);
            metroBoardingRamp.gameObject.SetActive(true);
        }
        void CreateMetroCoach()
        {
            metroScene=IndustrialArt.Group(generated,"Состав на подземной линии",Vector3.zero);
            metroCoach=IndustrialArt.Group(metroScene,"Электровагон",Vector3.zero);
            activeMetroArt=null;
            if(MetroAuthoredRouteFits())activeMetroArt=AuthoredRailVisual.Mount(AuthoredRailVisual.Load("Subway"),metroCoach,1.14f);
            if(!activeMetroArt)MetroArt.BuildCoach(art,metroCoach);
            else{var ambient=art.Lamp(metroCoach,new Vector3(0,3.2f,.75f),new Color(.83f,.90f,.83f),5.65f,.73f);ambient.shadows=LightShadows.None;}
            MountMetroCollision();
            // The real seat is also a boarding control for pedestrians who enter the car;
            // this is a trigger only, not a second model or an invisible solid.
            if(activeMetroArt){
                var seat=activeMetroArt.SeatEye-Vector3.up*.62f;
                metroSeatControl=Attach(activeMetroArt.transform,seat,"Занять место в поезде",ActionKind.MetroBoard,
                    SketchMetro.Prefix+metroAt,variant:metroAt);
            }
        }
        void PositionMetroCoach(int from,float metres,int direction)
        {
            var line=world.Metro;
            var at=line.Point3(from,metres,direction);
            var heading=line.Heading(from,metres,direction);
            if(heading.sqrMagnitude<.1f)heading=Vector3.forward;
            if(activeMetroArt)
            {
                var f=line.Point3(from,metres+6.25f,direction);var b=line.Point3(from,metres-6.25f,direction);
                metroCoach.SetPositionAndRotation((f+b)*.5f+Vector3.up*.145f,Quaternion.LookRotation(f-b,Vector3.up));
            }
            else metroCoach.SetPositionAndRotation(at+Vector3.up*.90f,Quaternion.LookRotation(heading,Vector3.up));
        }
        void MetroPlatformTick()
        {
            if(metroAt<0 || metroRiding)return;
            if(Indoor || world==null || Vector3.SqrMagnitude(pawn.position-world.MetroPlatformSpawn(metroAt))>75*75){
                ResetMetroSession();return;
            }
            if(metroDoor!=null && Time.time>=metroLabelAt){metroDoor.Label=MetroPlatformText();metroLabelAt=Time.time+.22f;}
            if(metroCoach==null)return;
            if(metroDestination>=0){
                float phase=Mathf.Clamp01(1-(metroBoardAt-Time.time)/3.25f);
                PositionMetroCoach(metroAt,-22*(1-phase)*(1-phase),metroDirection);
                if(activeMetroArt)activeMetroArt.Doors(phase>=1?MetroDoorSide(metroAt):0);
                SetMetroGangway(metroAt,phase>=1);
            }else if(metroPulloutAt>0){
                // After a ride, keep a stopped coach available while someone walks
                // back into its doorway or is standing on the passenger floor/ramp.
                if(metroBoardingRamp&&metroBoardingRamp.gameObject.activeSelf){
                    var local=activeMetroArt.transform.InverseTransformPoint(pawn.position);
                    var ramp=metroBoardingRamp.InverseTransformPoint(pawn.position);
                    if((Mathf.Abs(local.x)<1.70f&&Mathf.Abs(local.z)<9.7f&&local.y>.70f&&local.y<3f)||
                        (Mathf.Abs(ramp.x)<.80f&&Mathf.Abs(ramp.z)<.65f&&ramp.y>-.6f&&ramp.y<4f))
                        metroPulloutAt=Mathf.Max(metroPulloutAt,Time.time+.75f);
                }
                float phase=Mathf.Clamp01((Time.time-metroPulloutAt)/3.4f);
                PositionMetroCoach(metroAt,32*phase*phase,metroDirection);
                if(activeMetroArt)activeMetroArt.Doors(phase>0?0:MetroDoorSide(metroAt));
                SetMetroGangway(metroAt,phase<=0);
                if(phase>=1){ReleaseMetroCoach();metroPulloutAt=0;}
            }
        }
        int MetroDoorSide(int stop)
        {return Vector3.Dot(metroCoach.right,world.MetroPlatformSpawn(stop)-metroCoach.position)<0?-1:1;}
        void BoardMetro(Interaction action)
        {
            if(!MetroControlInReach(action))return;
            if(metroAt!=action.Variant || metroDestination<0){OpenMetroKiosk(action);return;}
            if(Time.time<metroBoardAt){Notice("Дождитесь остановки поезда");return;}
            if(metroCoach==null)return;
            if(metroSeatControl)metroSeatControl.gameObject.SetActive(false);
            if(action!=metroSeatControl)metroDoor=action;
            SetMetroGangway(metroAt,false);
            metroDuration=MetroNetwork.Seconds(metroDistance);metroElapsed=metroTrackTravel=metroLook=0;
            metroStopped=false;metroRiding=true;if(activeMetroArt)activeMetroArt.Doors(0);
            ResetSprintCamera();ClearMetroHands();
            controller.enabled=false;vertical=rollClock=dashClock=phaseDelay=0;
            metroAudioPaused=false;
            var recorded=MetroSoundLoop();
            if(recorded){
                metroSound=metroCoach.gameObject.AddComponent<AudioSource>();metroSound.clip=recorded;
                metroSound.playOnAwake=false;metroSound.loop=true;metroSound.spatialBlend=0;metroSound.dopplerLevel=0;
                metroSound.volume=.16f*volume;metroSound.Play();
            }
            PositionMetroCoach(metroAt,0,metroDirection);pitch=-1;SeatInMetro(0);
            Notice("Следующая остановка: «"+MetroTitle(metroDestination)+"»");
        }
        void ClearMetroHands()
        {
            target=holding=null;interactionTime=0;
            ResetStrike();ClearTreeMark();HideWorkbenchPreview();
            viewArms.gameObject.SetActive(false);
        }
        void SeatInMetro(float sway)
        {
            var seat=activeMetroArt?activeMetroArt.transform.TransformPoint(activeMetroArt.SeatEye+Vector3.up*sway):metroCoach.TransformPoint(MetroArt.SeatEye+Vector3.up*sway);
            pawn.position=seat-Vector3.up*1.58f;
            yaw=metroCoach.eulerAngles.y+17+metroLook;
            pawn.rotation=Quaternion.Euler(0,yaw,0);
            eye.transform.localPosition=Vector3.up*1.58f;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,sway*22);
        }
        static float MetroTripFraction(float t)
        {
            // Integrated trapezoidal speed profile, continuous velocity at both ends.
            const float edge=.13f;
            if(t<edge)return t*t/(2*edge*(1-edge));
            if(t>1-edge){float f=1-t;return 1-f*f/(2*edge*(1-edge));}
            return (t-.5f*edge)/(1-edge);
        }
        internal void StepMetroRide(float dt,bool allowInput=true)
        {
            if(!metroRiding || metroCoach==null || world==null)return;
            if(allowInput&&!verifying){
                metroLook=Mathf.Clamp(metroLook+Input.GetAxisRaw("Mouse X")*sensitivity,-110,110);
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*sensitivity,-45,42);
            }
            if(metroStopped){
                SeatInMetro(0);
                if(allowInput&&!verifying && GameKeys.Down(KeyCode.F))LeaveMetroCoach();
                else if(!verifying && Time.time>=metroLabelAt){Notice($"[{GameKeys.Label(KeyCode.F)}] Выйти на платформу: "+MetroTitle(metroDestination));metroLabelAt=Time.time+4;}
                return;
            }
            metroElapsed=Mathf.Min(metroElapsed+Mathf.Clamp(dt,0,.2f),metroDuration);
            float progress=metroElapsed/metroDuration;
            float throttle=Mathf.Clamp01(Mathf.Min(progress,1-progress)/.13f);
            metroTrackTravel=metroDistance*MetroTripFraction(progress);
            PositionMetroCoach(metroAt,metroTrackTravel,metroDirection);
            // Real tunnel sections are streamed at their permanent map coordinates,
            // never cycled past a stationary carriage or parented to the passenger.
            world.RefreshMetroTube(metroCoach.position);
            SeatInMetro(Mathf.Sin(metroTrackTravel*.63f)*.012f*throttle);
            if(metroSound!=null){
                metroSound.pitch=.76f+.36f*throttle;metroSound.volume=(.072f+.13f*throttle)*volume;
            }
            if(progress>=1){
                metroStopped=true;if(activeMetroArt)activeMetroArt.Doors(MetroDoorSide(metroDestination));if(metroSound)metroSound.Stop();metroAudioPaused=false;world.LoadAround(world.MetroPlatformSpawn(metroDestination),true);
                world.RefreshMetroTube(metroCoach.position);SetMetroGangway(metroDestination,true);Physics.SyncTransforms();
                Notice("«"+MetroTitle(metroDestination)+$"». Поезд остановился. [{GameKeys.Label(KeyCode.F)}] Выйти на платформу.");metroLabelAt=Time.time+4;
            }
        }
        bool LeaveMetroCoach()
        {
            if(!metroRiding || !metroStopped || world==null || !metroCoach)return false;
            var intended=world.MetroPlatformSpawn(metroDestination);
            // Step only onto the adjacent physical platform at the stopped carriage.
            if(Vector3.Distance(metroCoach.position,intended)>11)return false;
            Vector3 axis=Vector3.ProjectOnPlane(metroCoach.forward,Vector3.up).normalized;
            foreach(float offset in new[]{0f,1.3f,-1.3f,2.4f,-2.4f}){
                var p=intended+axis*offset;
                foreach(var hit in Physics.RaycastAll(p+Vector3.up,Vector3.down,2.15f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    if(hit.normal.y<.8f || Mathf.Abs(hit.point.y-intended.y)>.37f)continue;
                    var land=hit.point+Vector3.up*.08f;float r=controller.radius+.016f;
                    if(!ExteriorAllows(land,PlayerBoundaryMargin))continue;
                    if(Physics.CheckCapsule(land+Vector3.up*r,land+Vector3.up*(1.76f-r),r,
                        Physics.DefaultRaycastLayers & ~(1<<HoldLayer) & ~(1<<11),QueryTriggerInteraction.Ignore))continue;
                    metroRiding=metroStopped=false;metroAt=metroDestination;metroDestination=-1;
                    metroPulloutAt=Time.time+5;metroDoor=null;metroLabelAt=0;
                    // The coach remains for its visible departure, but the passenger's 2D loop ends here.
                    if(metroSound){metroSound.Stop();metroSound.clip=null;Destroy(metroSound);metroSound=null;}
                    metroAudioPaused=false;
                    var outward=Vector3.ProjectOnPlane(land-metroCoach.position,Vector3.up);
                    Teleport(land,Mathf.Atan2(outward.x,outward.z)*Mathf.Rad2Deg);
                    viewArms.gameObject.SetActive(true);RefreshHeldItem();Sound("relay",.42f);
                    Notice("Выход в город по лестнице.");return true;
                }
            }
            Notice("У двери платформы нет свободного места.");return false;
        }
        void ReleaseMetroCoach()
        {
            if(metroSound!=null)metroSound.Stop();
            if(metroScene!=null){metroScene.gameObject.SetActive(false);Destroy(metroScene.gameObject);}
            metroSeatControl=null;metroScene=metroCoach=metroBoardingRamp=null;activeMetroArt=null;metroSound=null;metroAudioPaused=false;
        }
        void ResetMetroSession()
        {
            if(metroRiding && controller!=null)controller.enabled=true;
            if(metroDoor!=null)metroDoor.Label="Схема метро и выбор станции";
            ReleaseMetroCoach();metroDoor=null;metroRiding=metroStopped=false;
            metroAt=metroDestination=-1;metroBoardAt=metroPulloutAt=metroElapsed=0;
        }

        AudioClip MetroSoundLoop()
        {
            var bank=RustFullAudioBank.Current;
            return bank?bank.Clip(RustAudioCue.MetroTrainRunning):null;
        }

        // Match the exact existing simulation freeze rule. No re-start at a stopped train,
        // and no destruction of a shared imported bank clip during the session's cleanup.
        void SyncMetroRecordingPause(bool paused)
        {
            if(!metroSound||!metroSound.clip||!metroRiding||metroStopped)return;
            if(paused&&!metroAudioPaused){metroAudioPaused=true;metroSound.Pause();}
            else if(!paused&&metroAudioPaused){metroAudioPaused=false;metroSound.UnPause();}
        }

        void MetroScheduleScreen()
        {
            bool regional=world?.Metro?.HasSpine==true;
            Frame(regional?"Метро · выбор станции":"Метро · кольцевая линия","СТАНЦИЯ: "+MetroTitle(metroAt));
            if(world?.Metro==null){Label(150,205,900,32,"Метро недоступно в этой экспедиции.");return;}
            bool compact=world.Metro.Stops.Length>7;int row=0;
            foreach(int id in world.Metro.Stops){
                float y=(compact?147:170)+row++*(compact?37:52);
                string title=MetroTitle(id);
                if(id==metroAt){Label(130,y+4,850,33,title+"  ·  ВЫ ЗДЕСЬ",text,Moss);continue;}
                float distance=world.Metro.Distance(metroAt,id,out int direction);
                bool branch=world.Metro.UsesSpine(metroAt,id);
                string info=Mathf.RoundToInt(MetroNetwork.Seconds(distance))+" с  ·  "+(distance*.001f).ToString("0.0")+" км";
                if(Button(126,y,512,compact?34:43,title)) { SelectMetroDestination(id);return; }
                Label(665,y+4,420,32,branch?(direction>0?"Жёлтая · ":"Синяя · ")+info:info,small,
                    branch?(direction>0?(Color)MetroYellow:(Color)MetroBlue):Muted);
            }
            if(regional)Label(130,520,960,27,"Жёлтая: лаборатория → склад → город → горный пост. Синяя идёт обратно.",small,Color.white);
            Label(130,553,835,33,$"Выберите станцию, дождитесь вагона справа и нажмите {GameKeys.Label(KeyCode.F)}.",small,Muted);
        }
    }
}