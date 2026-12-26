using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal SketchRailTraffic RailTraffic {get; private set;}
        void InitializeSketchTrains()
        {
            if(Sketch==null || RailTraffic!=null) return;
            var holder=IndustrialArt.Group(root,"Кольцевая грузовая линия",Vector3.zero);
            RailTraffic=holder.gameObject.AddComponent<SketchRailTraffic>();
            RailTraffic.Init(this,game,art);
            InitializeRoadsideRails();
        }
    }

    internal sealed partial class SectorGame
    {
        float railImpactUntil;
        int railImpactSerial;
        // Test actual carriage box geometry against the real player capsule during each
        // small simulated sweep. A proximity threshold is only a cheap cull, never a stop.
        internal void ResolveMovingRailContact(Rigidbody body,Vector3 position,Quaternion rotation,float dt)
        {
            if(!started||Indoor||noclipActive||passengerRiding||metroRiding||driving||health<=0||
                (Frozen&&!LanActive)||!controller||!controller.enabled||!body.detectCollisions||dt<=0)return;
            var from=body.position;
            float speed=Vector3.Distance(from,position)/dt;
            if(speed<.35f||!body.TryGetComponent<BoxCollider>(out var shell)||!shell.enabled)return;
            float reach=shell.bounds.extents.magnitude+2f;
            if((controller.bounds.center-position).sqrMagnitude>reach*reach)return;
            // A 26m/s train travels ~.52m in a normal physics tick. Sample no
            // farther than .15m, including rotation, so a standing capsule is not tunneled.
            int samples=Mathf.Clamp(Mathf.CeilToInt((Vector3.Distance(from,position)+
                shell.bounds.extents.magnitude*Quaternion.Angle(body.rotation,rotation)*Mathf.Deg2Rad)/.15f),1,16);
            for(int i=1;i<=samples;i++){
                float t=(float)i/samples;
                var at=Vector3.Lerp(from,position,t);var facing=Quaternion.Slerp(body.rotation,rotation,t);
                if(!Physics.ComputePenetration(shell,at,facing,controller,controller.transform.position,
                    controller.transform.rotation,out var normal,out float penetration)||penetration<.003f)continue;
                // Standing on a roof is not a frontal impact.
                if(normal.y<-.78f&&controller.bounds.min.y>=shell.bounds.max.y-.15f)continue;
                var away=Vector3.ProjectOnPlane(-normal,Vector3.up);
                if(away.sqrMagnitude<.015f){
                    away=Vector3.ProjectOnPlane(facing*Vector3.right,Vector3.up).normalized;
                    if(Vector3.Dot(away,controller.bounds.center-at)<0)away=-away;
                }else away.Normalize();
                // Use the ordinary character capsule; do not teleport or disable collisions.
                controller.Move(away*Mathf.Clamp(penetration+.16f,.16f,1.5f));
                if(Time.time>=railImpactUntil){
                    railImpactUntil=Time.time+.75f;railImpactSerial++;
                    Damage(Mathf.Clamp(5f+speed*3.1f,6f,90f),-1);
                }
                break;
            }
        }
    }

    // One world-owned dispatcher rather than one train per streamed chunk. Cars use chainage
    // independently, so the wagons follow yesterday's wheel path instead of cutting corners.
    internal sealed class SketchRailTraffic:MonoBehaviour
    {
        internal const int TrainCount=16, CarsPerTrain=4, PassengerCarIndex=3;
        const float Accel=1.5f, MaxSpeed=26f, Dwell=14f, Spacing=9.6f;
        internal int StationCount=>legs==null?0:legs.Length;
        internal float CycleSeconds{get;private set;}
        internal float RouteLength=>length;
        Vector2[] path;
        float[] cumulative;
        float length;
        Vector3 stockScale=Vector3.one;
        internal float CarSpacing=>Spacing*stockScale.z; // legacy test/API only
        internal bool AuthoredStock {get;private set;}
        readonly AuthoredRailVisual[,] visuals=new AuthoredRailVisual[TrainCount,CarsPerTrain];
        float PassengerOffset=>AuthoredStock?RailConsistGeometry.CoachOffset:PassengerCarIndex*CarSpacing;
        internal float CarOffset(int train,int car)=>AuthoredStock?RailConsistGeometry.Offset(train,car):car*CarSpacing;
        internal float CarHalfLength(int train,int car)=>AuthoredStock?RailConsistGeometry.HalfLength(train,car):4.175f*stockScale.z;
        internal float CarBogieHalf(int train,int car)=>AuthoredStock?RailConsistGeometry.BogieHalf(train,car):2.6f*stockScale.z;
        internal float HardLeadGap=>AuthoredStock?RailConsistGeometry.MinimumLeadGap:32*stockScale.z+CarSpacing;
        internal float SoftLeadGap=>AuthoredStock?RailConsistGeometry.BrakeLeadGap:47*stockScale.z+CarSpacing;
        internal Vector3 SeatEye(int train)=>AuthoredStock&&visuals[train,PassengerCarIndex]?PassengerCar(train).InverseTransformPoint(visuals[train,PassengerCarIndex].transform.TransformPoint(visuals[train,PassengerCarIndex].SeatEye)):SketchPassengerArt.SeatedEye;
        internal Vector3 DoorPoint(int train,int side)
        {
            if(AuthoredStock&&visuals[train,PassengerCarIndex])return PassengerCar(train).InverseTransformPoint(visuals[train,PassengerCarIndex].transform.TransformPoint(visuals[train,PassengerCarIndex].DoorPoint(side)));
            var p=SketchPassengerArt.DoorPoint;p.x*=side;return p;
        }
        bool SurfaceRouteFits()
        {
            // Long car chord follows measured bogie pivots, and the overhang must stay within the existing rail corridor.
            // V11 must have a valid physically supported shared grade; never
            // advertise authored rolling stock above an unengineered old route.
            if(game.AuthoredRailRequested&&!world.RailGradeReady)return false;
            if(length<TrainCount*RailConsistGeometry.MinimumLeadGap){Debug.LogWarning($"Rail stock clearance: loop {length:F2} below required {TrainCount*RailConsistGeometry.MinimumLeadGap:F2}");return false;}
            for(float s=0;s<length;s+=4f)
            {
                var a=PositionAt(s-6.25f);var b=PositionAt(s+6.25f);var axis=(b-a).normalized;var mid=(a+b)*.5f;
                if(axis.sqrMagnitude<.9f)return false;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 delta=PositionAt(s+10*sign)-(mid+axis*10*sign);
                    float horizontal=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude,vertical=Mathf.Abs(delta.y);
                      if(horizontal>.90f||vertical>.35f){Debug.LogWarning($"Rail stock clearance rejected surface chainage {s:F2}, end {sign}: horizontal={horizontal:F3}m vertical={vertical:F3}m");return false;}
                }
            }
            return true;
        }
        struct Leg{public float pos,start,length,accelTime,cruiseTime,speed;public SketchStop stop;public bool hasStop;}
        struct StopEntry{public float engineArc;public SketchStop stop;public bool valid;}
        Leg[] legs;
        ZoneWorld world;
        SectorGame game;
        readonly float[] phases=new float[TrainCount];
        readonly float[] motion=new float[TrainCount];
        readonly int[] lastFar=new int[TrainCount];
        readonly bool[] local=new bool[TrainCount];
        readonly MeshRenderer[,] renderers=new MeshRenderer[TrainCount,CarsPerTrain];
        int tick;
        readonly Rigidbody[,] bodies=new Rigidbody[TrainCount,CarsPerTrain];
        readonly SketchPassengerDoor[,] passengerDoors=new SketchPassengerDoor[TrainCount,2];
        readonly List<Mesh> owned=new List<Mesh>();
        internal Transform Engine(int i)=>bodies[i,0]!=null?bodies[i,0].transform:null;
        internal Transform CarAt(int train,int car)=>bodies[train,car]?bodies[train,car].transform:null;
        internal float Distance(int i)=>ChainageAt(phases[i]);
        internal float StationPhase(int i)=>legs[i].start;
        internal SketchStop StationStop(int i)=>legs[i].stop;
        internal Transform PassengerCar(int i)=>i>=0 && i<TrainCount && bodies[i,PassengerCarIndex]!=null?
            bodies[i,PassengerCarIndex].transform:null;

        int PhaseLeg(float phase)
        {
            int i=0;
            while(i+1<legs.Length && phase>=legs[i+1].start)i++;
            return i;
        }

        internal bool TryBoardingStop(int train,out SketchStop stop)
        {
            stop=default;
            if(legs==null || train<0 || train>=TrainCount || PassengerCar(train)==null)return false;
            float t=Mathf.Repeat(phases[train],CycleSeconds);
            var leg=legs[PhaseLeg(t)];
            float age=t-leg.start;
            if(!leg.hasStop || age<.10f || age>Dwell-.35f)return false;
            if(Vector2.Distance(XZ(Distance(train)-PassengerOffset),leg.stop.Track)>1.9f)return false;
            stop=leg.stop;return true;
        }

        internal int PlatformDoorSide(int train,SketchStop stop)
        {
            var car=PassengerCar(train);
            Vector2 to=stop.Platform-stop.Track;
            return car!=null && Vector3.Dot(car.right,new Vector3(to.x,0,to.y))<0?-1:1;
        }

        internal string NextStationName(int train)
        {
            if(legs==null || train<0 || train>=TrainCount)return "—";
            int i=PhaseLeg(Mathf.Repeat(phases[train],CycleSeconds));
            var leg=legs[(i+1)%legs.Length];
            return leg.hasStop?leg.stop.Name:"—";
        }

        internal void SetTrainPhaseForCheck(int train,float phase)
        {
            if(!SaveDisk.TestMode || legs==null || train<0||train>=TrainCount)return;
            phases[train]=Mathf.Repeat(phase,CycleSeconds);motion[train]=1;
            Pose(false);Physics.SyncTransforms();
        }

        internal void Init(ZoneWorld w,SectorGame g,IndustrialArt a)
        {
            world=w;game=g;path=w.Sketch.Boundary[0];
            // Keep the wheel contact plane at local y=0 and scale the tread gauge with the real track.
            stockScale=w.TerrainVersion>=3 ? new Vector3(w.Sketch.TrackScale,1.35f,1.35f) : Vector3.one;
            cumulative=new float[path.Length];
            for(int i=1;i<path.Length;i++) cumulative[i]=cumulative[i-1]+Vector2.Distance(path[i-1],path[i]);
            length=cumulative[cumulative.Length-1];
            var authored=game.AuthoredRailRequested?new[]{AuthoredRailVisual.Load("Diesel"),AuthoredRailVisual.Load("Workcart"),AuthoredRailVisual.Load("Flatbed"),AuthoredRailVisual.Load("Tanker"),AuthoredRailVisual.Load("Subway")}:null;
            AuthoredStock=authored!=null&&Array.TrueForAll(authored,r=>r&&r.Valid)&&SurfaceRouteFits();
            if(game.AuthoredRailRequested&&!AuthoredStock)Debug.LogWarning("Rail authored stock not enabled: entire asset bank or route clearance failed.");

            var distances=new List<StopEntry>();
            foreach(var station in w.Sites.Stops) distances.Add(new StopEntry{
                engineArc=Mathf.Repeat(station.Along+PassengerOffset,length),stop=station,valid=true});
            distances.Sort((left,right)=>left.engineArc.CompareTo(right.engineArc));
            for(int i=distances.Count-1;i>0;i--)
                if(distances[i].engineArc-distances[i-1].engineArc<3)distances.RemoveAt(i);
            if(distances.Count==0) distances.Add(default);
            legs=new Leg[distances.Count]; int nearest=0;
            Vector3 spawn=w.Base;float best=float.MaxValue;
            for(int i=0;i<legs.Length;i++)
            {
                float d=distances[(i+1)%legs.Length].engineArc-distances[i].engineArc;
                if(d<=0)d+=length;
                float peak=Mathf.Min(MaxSpeed,Mathf.Sqrt(d*Accel));
                float ta=peak/Accel,tc=Mathf.Max(0,(d-peak*ta)/peak);
                legs[i]=new Leg{pos=distances[i].engineArc,start=CycleSeconds,length=d,accelTime=ta,cruiseTime=tc,speed=peak,stop=distances[i].stop,hasStop=distances[i].valid};
                CycleSeconds+=Dwell+2*ta+tc;
                float dist=(XZ(distances[i].engineArc-PassengerOffset)-new Vector2(spawn.x,spawn.z)).sqrMagnitude;
                if(dist<best){best=dist;nearest=i;}
            }
            phases[0]=StationPhase(nearest)+Dwell-.35f;
            for(int t=0;t<TrainCount;t++){phases[t]=Mathf.Repeat(phases[0]+CycleSeconds*t/TrainCount,CycleSeconds);motion[t]=1;lastFar[t]=-100;}

            // Do not generate any primitive legacy stock when all real assets and track clearance are present.
            var loco=AuthoredStock?default:Stock(a,0);var loco2=AuthoredStock?default:Stock(a,3);var flat=AuthoredStock?default:Stock(a,1);var van=AuthoredStock?default:Stock(a,2);var coach=AuthoredStock?default:Stock(a,4);
            for(int train=0;train<TrainCount;train++)for(int car=0;car<CarsPerTrain;car++)
            {
                var carRoot=IndustrialArt.Group(transform,car==0?"Тепловоз С17-"+(train+1).ToString("00"):car==1?"Платформа с грузом":car==2?"Крытый вагон":"Пассажирский вагон",Vector3.zero);
                carRoot.gameObject.layer=8;
                carRoot.localScale=AuthoredStock?Vector3.one:stockScale;
                var shape=car==0?((train&1)==0?loco:loco2):car==1?flat:car==2?van:coach;
                if(AuthoredStock)visuals[train,car]=AuthoredRailVisual.Mount(authored[car==0?((train&1)==0?0:1):car+1],carRoot,stockScale.x);
                else{
                    var mf=carRoot.gameObject.AddComponent<MeshFilter>();mf.sharedMesh=shape.mesh;
                    var rend=carRoot.gameObject.AddComponent<MeshRenderer>();rend.sharedMaterials=shape.mats;renderers[train,car]=rend;
                }
                // One coarse collider per vehicle, not individual colliders on trim or wheels.
                var box=carRoot.gameObject.AddComponent<BoxCollider>();box.center=new Vector3(0,car==1?1.18f:1.55f,0);box.size=new Vector3(2.15f,car==1?1.75f:2.55f,8.35f);
                if(AuthoredStock){var b=visuals[train,car].BodyBounds;box.center=new Vector3(b.center.x*stockScale.x,b.center.y,b.center.z);box.size=new Vector3(b.size.x*stockScale.x,b.size.y,b.size.z);}
                var rb=carRoot.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                bodies[train,car]=rb;
                if(car==PassengerCarIndex)for(int side=-1;side<=1;side+=2)
                {
                    var p=DoorPoint(train,side);
                    p.x+=.12f*side;
                    var enter=game.Attach(carRoot,p,"Войти в пассажирский вагон",ActionKind.TrainDoor,"rail/coach/"+train+"/"+side);
                    var boarding=enter.gameObject.AddComponent<SketchPassengerDoor>();
                    boarding.Traffic=this;boarding.Train=train;boarding.Side=side;
                    enter.GetComponent<SphereCollider>().radius=.72f;
                    passengerDoors[train,side<0?0:1]=boarding;
                    enter.gameObject.SetActive(false);
                }
            }
            Pose(false);
        }

        void Evaluate(float t,out float distance,out float speed)
        {
            t=Mathf.Repeat(t,CycleSeconds);
            int i=PhaseLeg(t);
            var l=legs[i];float f=t-l.start-Dwell,travel=0;speed=0;
            if(f<=0){}
            else if(f<l.accelTime){speed=f*Accel;travel=.5f*speed*f;}
            else if(f<l.accelTime+l.cruiseTime){speed=l.speed;travel=.5f*l.speed*l.accelTime+l.speed*(f-l.accelTime);}
            else{float remain=Mathf.Clamp(2*l.accelTime+l.cruiseTime-f,0,l.accelTime);speed=remain*Accel;travel=l.length-.5f*remain*speed;}
            distance=Mathf.Repeat(l.pos+travel,length);
        }
        internal float ChainageAt(float t){Evaluate(t,out float d,out _);return d;}
        internal float SpeedAt(float t){Evaluate(t,out _,out float speed);return speed;}
        Vector2 XZ(float s)
        {
            s=Mathf.Repeat(s,length);
            int lo=0,hi=cumulative.Length-1;
            while(hi-lo>1){int m=(lo+hi)>>1;if(cumulative[m]<=s)lo=m;else hi=m;}
            return Vector2.Lerp(path[lo],path[hi],(s-cumulative[lo])/Mathf.Max(.00001f,cumulative[hi]-cumulative[lo]));
        }
        internal Vector3 PositionAt(float chainage){var v=XZ(chainage);return new Vector3(v.x,world.RailHeadAtChainage(chainage,v),v.y);}
        void FixedUpdate()
        {
            if(legs==null || bodies[1,PassengerCarIndex]==null)return;
            float dt=Time.fixedDeltaTime;tick++;
            for(int i=0;i<TrainCount;i++)
            {
                float d=Distance(i),aheadGap=length;
                for(int j=0;j<TrainCount;j++) if(j!=i)aheadGap=Mathf.Min(aheadGap,Mathf.Repeat(Distance(j)-d,length));
                // Block signalling protects consists, never halts for mere player proximity.
                bool blocked=aheadGap<SoftLeadGap;
                bool hard=aheadGap<HardLeadGap;
                motion[i]=hard?0:Mathf.MoveTowards(motion[i],blocked?0:1,dt*(blocked?2.3f:.65f));
                phases[i]=Mathf.Repeat(phases[i]+dt*motion[i],CycleSeconds);
            }
            Pose(true);
        }
        void Pose(bool advance)
        {
            for(int i=0;i<TrainCount;i++)
            {
                float d=Distance(i);var loc=XZ(d);var player=game.PlayerPosition;
                var focus=new Vector2(player.x,player.z);
                bool near=(loc-focus).sqrMagnitude<195*195;
                if(AuthoredStock&&!near)near=(XZ(d-PassengerOffset)-focus).sqrMagnitude<195*195;
                bool transition=!advance||near!=local[i];
                // Five nearby chunks are the visible world. Remote timetables are exact;
                // refresh dormant transforms at 1 Hz instead of simulating remote rolling stock.
                if(!near && !transition && tick-lastFar[i]<50)continue;
                if(!near) lastFar[i]=tick;
                if(transition){local[i]=near;for(int k=0;k<CarsPerTrain;k++){bodies[i,k].detectCollisions=near;if(AuthoredStock)visuals[i,k].Show(near);else renderers[i,k].enabled=near;}}
                for(int car=0;car<CarsPerTrain;car++)
                {
                    float s=d-CarOffset(i,car);float bogie=CarBogieHalf(i,car);var front=PositionAt(s+bogie);var back=PositionAt(s-bogie);
                    var pos=AuthoredStock?(front+back)*.5f:PositionAt(s);var v=front-back;
                    var q=v.sqrMagnitude>.00001f?Quaternion.LookRotation(v,Vector3.up):Quaternion.identity;
                    var rb=bodies[i,car];
                    if(advance&&near&&!transition){
                        game.ResolveMovingRailContact(rb,pos,q,Time.fixedDeltaTime);
                        rb.MovePosition(pos);rb.MoveRotation(q);
                    }else{rb.position=pos;rb.rotation=q;}
                }
                bool canBoard=near&&TryBoardingStop(i,out _);
                int openSide=canBoard&&TryBoardingStop(i,out var stop)?PlatformDoorSide(i,stop):0;
                if(AuthoredStock)visuals[i,PassengerCarIndex].Doors(openSide);
                for(int dIndex=0;dIndex<2;dIndex++)
                {
                    var door=passengerDoors[i,dIndex];
                    bool active=door.Side==openSide;
                    if(door.gameObject.activeSelf!=active)door.gameObject.SetActive(active);
                }
            }
        }
        void OnDestroy(){foreach(var mesh in owned) if(mesh!=null) Destroy(mesh);}
        struct CarShape{public Mesh mesh; public Material[] mats;}
        CarShape Stock(IndustrialArt a,int type)
        {
            var template=IndustrialArt.Group(transform,"Сборочный стапель",Vector3.zero);
            template.gameObject.SetActive(false);
            Material paint=a.Paint(type==3?"#9B4C3D":"#32615B",.64f), rusty=a.Paint("#87583F",.82f), iron=a.Paint("#50555A",.64f), ink=a.Paint("#20292C",.52f), glass=a.Paint("#335560",.12f,.06f,global::Sector17.Stock.Enamel),sand=a.Paint("#D1AE62",.44f), slip=a.Paint("#9FAB97",.56f);
            void B(string name,float x,float y,float z,float w,float h,float l,Material m){a.Box(template,name,new Vector3(x,y,z),new Vector3(w,h,l),m);}
            void C(string name,Vector3 pos,Vector3 size,Quaternion rot,Material mat){
                var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name;go.transform.SetParent(template,false);go.transform.localPosition=pos;
                go.transform.localRotation=rot;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;go.GetComponent<Collider>().enabled=false;
            }
            B("Хребтовая рама",0,.76f,0,1.9f,.32f,8.65f,ink);
            B("Настил",0,1.00f,0,2.52f,.27f,8.68f,iron);
            for(int end=-1;end<=1;end+=2){
                B("Автосцепка",0,.66f,4.52f*end,.31f,.29f,.45f,ink);
                B("Шкворневая балка",0,.51f,2.68f*end,1.66f,.4f,1.85f,iron);
                for(int side=-1;side<=1;side+=2)
                {
                    B("Листовая рессора",side*1.044f,.589f,end*2.68f,.068f,.094f,1.64f,ink);
                    for(int j=-1;j<=1;j++)
                        C("Пружина",new Vector3(side*1.057f,.482f,2.68f*end+.168f*j),new Vector3(.127f,.1f,.127f),Quaternion.identity,iron);
                    B("Буфер",side*.82f,.86f,4.355f*end,.31f,.281f,.12f,ink);
                    B("Отражатель",side*.82f,1.026f,4.36f*end,.22f,.054f,.075f,sand);
                    B("Балансир",side*.94f,.44f,end*2.7f,.13f,.24f,1.85f,ink);
                    for(int axle=-1;axle<=1;axle+=2)
                    {
                        float z=2.7f*end+.58f*axle;
                        C("Колесо",new Vector3(.73f*side,.36f,z),new Vector3(.72f,.09f,.72f),Quaternion.Euler(0,0,90),iron);
                        C("Букса",new Vector3(.97f*side,.37f,z),new Vector3(.31f,.085f,.31f),Quaternion.Euler(0,0,90),rusty);
                    }
                }
            }
            if(type==0||type==3)
            {
                B("Капот",0,1.73f,1.05f,1.72f,1.3f,4.86f,paint);
                B("Короткий капот",0,1.68f,-3.22f,1.72f,1.13f,1.4f,paint);
                B("Кабина",0,2.06f,-1.85f,2.25f,1.90f,1.72f,paint);
                B("Крыша",0,3.10f,-1.85f,2.43f,.19f,1.92f,iron);
                for(int side=-1;side<=1;side+=2){
                    B("Ступень",side*1.202f,.812f,-2.16f,.18f,.056f,.79f,sand);
                    B("Топливный бак",side*.82f,.56f,0,.37f,.445f,2.49f,iron);
                    for(int i=-1;i<=1;i+=2)
                    {
                        B("Хомут",side*1.009f,.568f,i*.836f,.046f,.411f,.101f,ink);
                        B("Поручень двери",side*1.198f,1.624f,-1.88f+i*.67f,.053f,.931f,.058f,sand);
                        B("Рамка двери",side*1.138f,2.603f,-1.85f+i*.632f,.056f,.63f,.063f,ink);
                        B("Обвязка",side*1.134f,2.607f+i*.287f,-1.85f,.065f,.052f,1.24f,ink);
                    }
                    B("Знак",side*1.141f,2.12f,-1.85f,.04f,.285f,.477f,ink);
                    B("Шильдик",side*1.17f,2.12f,-1.85f,.025f,.072f,.313f,sand);
                    for(int i=0;i<5;i++)
                    {
                        B("Сервисный люк",side*.877f,2.114f,-.682f+i*.41f,.045f,.419f,.38f,iron);
                        B("Крышка",side*.901f,2.117f,-.682f+i*.41f,.029f,.366f,.345f,paint);
                        B("Фиксатор",side*.924f,2.17f,-.76f+i*.41f,.03f,.06f,.084f,slip);
                    }
                    C("Сигнал",new Vector3(.31f*side,3.257f,-1.46f),new Vector3(.132f,.237f,.132f),Quaternion.Euler(90,0,0),sand);
                    C("Отражатель фары",new Vector3(.62f*side,1.793f,3.49f),new Vector3(.324f,.052f,.324f),Quaternion.Euler(90,0,0),iron);
                    B("Пояс кабины",side*1.135f,1.8f,-1.85f,.04f,.16f,1.70f,sand);
                    B("Боковое стекло",side*1.135f,2.61f,-1.84f,.04f,.52f,1.19f,glass);
                    B("Рама",side*1.159f,2.61f,-1.85f,.04f,.53f,.055f,iron);
                    B("Длинная полоса",side*.87f,1.8f,1.05f,.04f,.18f,4.83f,sand);
                    B("Поручень",side*1.19f,1.70f,1.53f,.06f,.06f,4.96f,sand);
                    for(int j=0;j<4;j++)B("Стойка",side*1.19f,1.42f,-.89f+1.62f*j,.055f,.57f,.055f,sand);
                    for(int j=0;j<7;j++)B("Жалюзи",side*.88f,2.04f,1.59f+j*.225f,.06f,.39f,.075f,ink);
                    for(int end=-1;end<=1;end+=2)B("Лобовое стекло",side*.53f,2.60f,-1.85f+end*.88f,.83f,.54f,.04f,glass);
                    B("Фонарь",side*.63f,1.79f,3.556f,.22f,.18f,.09f,a.White);
                    B("Буферный огонь",side*.81f,1.38f,-3.96f,.15f,.12f,.06f,a.Red);
                }
                B("Верхняя решётка",0,2.402f,2.172f,1.34f,.074f,1.418f,ink);
                for(int j=0;j<9;j++) B("Ребро решётки",0,2.447f,1.55f+j*.153f,1.26f,.04f,.044f,iron);
                B("Прожектор",0,2.95f,-.865f,.40f,.306f,.25f,iron);
                C("Линза",new Vector3(0,2.95f,-.73f),new Vector3(.213f,.026f,.213f),Quaternion.Euler(90,0,0),a.White);
                B("Радиатор",0,1.92f,3.51f,1.04f,.69f,.057f,ink);
                for(int i=0;i<5;i++)B("Ребро",0,1.66f+i*.12f,3.55f,1.04f,.034f,.064f,iron);
                C("Выхлоп",new Vector3(0,2.55f,.30f),new Vector3(.26f,.23f,.26f),Quaternion.identity,ink);
                B("Козырёк трубы",0,2.79f,.30f,.39f,.07f,.38f,iron);
            }
            else if(type==1)
            {
                B("Дощатая платформа",0,1.18f,0,2.47f,.16f,8.30f,rusty);
                for(int j=0;j<3;j++)
                {
                    var pos=j<2?new Vector3(j==0?-.47f:.47f,1.73f,0):new Vector3(0,2.49f,0);
                    for(int i=-1;i<=1;i++)
                        C("Бандаж",pos+Vector3.forward*2.37f*i,new Vector3(.909f,.063f,.909f),Quaternion.Euler(90,0,0),iron);
                    C("Промышленная труба",pos,new Vector3(.88f,3.50f,.88f),Quaternion.Euler(90,0,0),slip);
                    for(int end=-1;end<=1;end+=2)C("Торец",pos+Vector3.forward*3.505f*end,new Vector3(.69f,.013f,.69f),Quaternion.Euler(90,0,0),ink);
                }
                for(int side=-1;side<=1;side+=2)for(int j=-1;j<=1;j++){
                    B("Стойка",side*1.07f,1.76f,j*2.35f,.13f,1.16f,.16f,rusty);
                }
            }
            else if(type==4)
            {
                SketchPassengerArt.Build(a,template,out _,out _);
            }
            else
            {
                B("Кузов",0,2.09f,0,2.24f,1.96f,8.13f,rusty);
                B("Кровля",0,3.14f,0,2.48f,.19f,8.42f,iron);
                for(int side=-1;side<=1;side+=2){
                    for(int j=0;j<9;j++)B("Штамповка",1.14f*side,2.07f,-3.74f+j*.94f,.09f,1.85f,.09f,iron);
                    B("Дверь",1.18f*side,2.04f,.13f,.13f,1.74f,2.08f,paint);
                    B("Рельс двери",1.26f*side,2.95f,.13f,.085f,.09f,2.33f,ink);
                    for(int j=0;j<5;j++) B("Ступенька",1.246f*side,1.31f+j*.34f,-3.335f,.087f,.052f,.51f,sand);
                    for(int j=-1;j<=1;j+=2){
                        B("Лестница",1.238f*side,2.072f,-3.335f+j*.25f,.076f,1.79f,.054f,iron);
                        a.Pipe(template,new Vector3(side*1.25f,1.272f,.12f-j*.97f),new Vector3(side*1.25f,2.818f,.12f+j*.97f),.075f,iron);
                    }
                    B("Пломба",1.26f*side,1.83f,.73f,.07f,.36f,.08f,sand);
                }
            }
            // Bake one reusable mesh per body type; invisible construction parts never enter the simulation.
            var batches=new Dictionary<Material,List<CombineInstance>>();
            var toLocal=template.worldToLocalMatrix;
            foreach(var mf in template.GetComponentsInChildren<MeshFilter>(true)){
                var mr=mf.GetComponent<MeshRenderer>();if(mr==null)continue;var m=mr.sharedMaterial;
                if(!batches.TryGetValue(m,out var list)){list=new List<CombineInstance>();batches.Add(m,list);}
                list.Add(new CombineInstance{mesh=mf.sharedMesh,transform=toLocal*mf.transform.localToWorldMatrix});
            }
            var sub=new List<CombineInstance>();var mats=new List<Material>();
            foreach(var pair in batches){
                var tmp=new Mesh{indexFormat=IndexFormat.UInt32};tmp.CombineMeshes(pair.Value.ToArray(),true,true);
                sub.Add(new CombineInstance{mesh=tmp,transform=Matrix4x4.identity});mats.Add(pair.Key);
            }
            var all=new Mesh{name="Промышленный поезд "+type,indexFormat=IndexFormat.UInt32};all.CombineMeshes(sub.ToArray(),false,false);
            owned.Add(all);foreach(var c in sub)Destroy(c.mesh);Destroy(template.gameObject);
            return new CarShape{mesh=all,mats=mats.ToArray()};
        }
    }
}
