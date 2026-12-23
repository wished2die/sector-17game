using UnityEngine;
using System;
using Random = System.Random;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        AmbientFlightHabitat fieldFlight;
        internal int VisibleWildBirds=>fieldFlight ? fieldFlight.Count(false) : 0;
        internal int VisibleWildInsects=>fieldFlight ? fieldFlight.Count(true) : 0;
        internal Transform AmbientWildlifeRoot=>fieldFlight ? fieldFlight.transform : null;
        internal bool TryWildBird(int ordinal,out Transform bird,out string species,out bool airborne)
        {
            if(fieldFlight)return fieldFlight.Find(ordinal,out bird,out species,out airborne);
            bird=null;species=null;airborne=false;return false;
        }
        internal void AmbientWildlifeReset()
        {
            if(fieldFlight){fieldFlight.gameObject.SetActive(false);Destroy(fieldFlight.gameObject);}
            fieldFlight=null;
        }
        void EnsureAmbientWildlife()
        {
            if(fieldFlight)return;
            fieldFlight=IndustrialArt.Group(world.WildlifeSurfaceRoot,"Surface birdlife and pollinators",Vector3.zero).gameObject.AddComponent<AmbientFlightHabitat>();
            fieldFlight.Setup(world,art,state.seed);
        }
        internal string SummonAmbientSpecies(string token)
        {
            if(!started||world==null||Indoor||metroRiding)return "Для вызова птицы или бабочки выйдите на поверхность.";
            EnsureAmbientWildlife();
            return fieldFlight.Summon(token,PlayerPosition,eye.transform.forward,Night);
        }
        internal int SummonedAmbientCount=>fieldFlight?fieldFlight.ManualCount:0;
        internal Transform SummonedAmbientActor(string token)=>fieldFlight?fieldFlight.ManualActor(token):null;
        internal int ClearSummonedAmbient()=>fieldFlight?fieldFlight.ClearManual():0;
        internal void AmbientWildlifeTick(float dt)
        {
            if(!started||world==null||Indoor||metroRiding){if(fieldFlight)fieldFlight.Sleep();return;}
            EnsureAmbientWildlife();
            fieldFlight.Advance(PlayerPosition,dt,Night,clock/ShiftLength);
        }
    }

    internal sealed partial class AmbientFlightHabitat : MonoBehaviour
    {
        static readonly string[] Names={"Raven","Magpie","Common sandpiper","Small tortoiseshell"};
        sealed class Flyer
        {
            internal Transform Root,Body,L,R;
            internal bool Flying; internal Vector3 Start,End;
            internal float Elapsed,Duration,Crown,Phase;
        }
        sealed class Group
        {
            internal int Kind;
            internal Transform Root;
            internal Flyer[] Members;
            internal Vector3 Home,Target,PlayerAt;
            internal bool Active,Flying,Planned,Manual;
            internal float Rest,Retry,Call;
            internal Random Rand;
            internal AudioSource Voice;
        }
        Group[] groups;
        readonly Group[] manual=new Group[4];
        AmbientFieldArt art;
        ZoneWorld world;
        int seed;
        float age,gate,habitatWait;
        bool outside;
        Vector3 lastGate;
        internal void Setup(ZoneWorld w,IndustrialArt a,int key)
        {
            world=w;seed=key;art=new AmbientFieldArt(a);groups=new Group[4];
            for(int i=0;i<4;i++)groups[i]=new Group{Kind=i};
        }
        static float U(Random r,float lo,float hi)=>lo+(float)r.NextDouble()*(hi-lo);
        static Vector3 Ring(float a,float radius)=>new Vector3(Mathf.Sin(a)*radius,0,Mathf.Cos(a)*radius);
        static float FlatSq(Vector3 a,Vector3 b){float dx=a.x-b.x,dz=a.z-b.z;return dx*dx+dz*dz;}
        const int GroundMask=(1<<8)|1;
        internal void Sleep() { if (gameObject.activeSelf)gameObject.SetActive(false);gate=0; }

        void Prepare(Group g)
        {
            if(g.Root)return;
            g.Root=IndustrialArt.Group(transform,Names[g.Kind]+(g.Manual?" / summoned":" habitat"),Vector3.zero);
            int k=g.Kind;
            int n=g.Manual?1:k==0?2:k==1?3:k==2?2:4;
            g.Members=new Flyer[n];
            for(int i=0;i<n;i++) {
                var f=g.Members[i]=new Flyer();
                f.Root=IndustrialArt.Group(g.Root,Names[k]+" "+(i+1),Vector3.zero);
                f.Body=art.Part(f.Root,k,0);
                f.L=art.Part(f.Root,k,1);f.R=art.Part(f.Root,k,2);
                for(int s=-1;s<=1;s+=2) (s<0?f.L:f.R).localPosition=k==3?new Vector3(.003f*s,0,0):new Vector3(.063f*s,.054f,0);
                float size=(k==0?1.12f:k==1?.86f:k==2?.61f:.85f)*(1-.038f*i);
                f.Root.localScale=Vector3.one*size;
            }
            if(k!=3) {
                g.Voice=IndustrialArt.Group(g.Root,"Spatial call",Vector3.zero).gameObject.AddComponent<AudioSource>();
                g.Voice.playOnAwake=false;g.Voice.loop=false;g.Voice.dopplerLevel=0;
                g.Voice.spatialBlend=1;g.Voice.rolloffMode=AudioRolloffMode.Linear;
                g.Voice.minDistance=2;g.Voice.maxDistance=k==0?65:k==1?45:33;
            }
        }
        void Voice(Group g,int clip,float level)
        {
            if(!g.Voice||!g.Active||g.Voice.isPlaying)return;
            g.Voice.pitch=U(g.Rand,.91f,1.08f);g.Voice.volume=level;
            g.Voice.clip=art.Sound(clip);g.Voice.Play();
        }
        // Never attach a flyer to the player. When the active neighbourhood streams out,
        // select a fresh seeded habitat at a fixed world position instead of translating the old flock.
        internal void Advance(Vector3 player,float dt,bool night,float period)
        {
            if(night&&!HasManual()){Sleep();return;}
            age+=dt; gate-=dt;
            if(gate<=0 || (lastGate-player).sqrMagnitude>100) {
                gate=.48f;lastGate=player;
                outside=IsOutside(player);
            }
            if(!outside){if(gameObject.activeSelf)gameObject.SetActive(false);return;}
            if(!gameObject.activeSelf)gameObject.SetActive(true);
            // Habitat queries are amortised. Never scan every streamed chunk/prop.
            habitatWait-=dt;
            for(int i=0;i<groups.Length;i++){
                var debug=manual[i];
                if(debug!=null&&debug.Active){
                    if(FlatSq(debug.PlayerAt,player)>96f*96f)Retire(debug);
                    else if(i==3)Insects(debug,player);else Birds(debug,player,dt,period);
                }
                var g=groups[i];
                if(night){if(g.Root&&g.Root.gameObject.activeSelf)g.Root.gameObject.SetActive(false);continue;}
                if(g.Active&&g.Root&&!g.Root.gameObject.activeSelf)g.Root.gameObject.SetActive(true);
                float range=i==3?32:i==2?82:78;
                if(g.Planned && FlatSq(g.PlayerAt,player)>range*range){g.Planned=false;g.Retry=0;if(g.Root)g.Root.gameObject.SetActive(false);g.Active=false;}
                if(!g.Active) {
                    if(g.Planned){g.Retry-=dt;if(g.Retry>0)continue;g.Planned=false;}
                    if(habitatWait>0)continue;
                    habitatWait=.09f;
                    Populate(g,player);if(!g.Active)continue;
                }
                if(i==3)Insects(g,player);else Birds(g,player,dt,period);
            }
        }
        internal int Count(bool insects) {
            if(!gameObject.activeInHierarchy||groups==null)return 0;
            int n=0;for(int pass=0;pass<2;pass++){var bank=pass==0?groups:manual;
                foreach(var g in bank)if(g!=null&&(g.Kind==3)==insects&&g.Active&&g.Root.gameObject.activeInHierarchy)n+=g.Members.Length;
            }return n;
        }
        internal bool Find(int index,out Transform bird,out string kind,out bool flying) {
            bird=null;kind=null;flying=false;
            if(!gameObject.activeInHierarchy||index<0||groups==null)return false;
            for(int pass=0;pass<2;pass++){var bank=pass==0?groups:manual;
                foreach(var g in bank)if(g!=null&&g.Kind<3&&g.Active&&g.Root.gameObject.activeInHierarchy) {
                    if(index<g.Members.Length){var f=g.Members[index];bird=f.Root;kind=Names[g.Kind];flying=f.Flying;return true;}index-=g.Members.Length;
                }
            }
            return false;
        }
        bool IsOutside(Vector3 p) {
            float above=p.y-world.Height(p.x,p.z);
            return above> -2.6f&&above<95&&!world.InMetroBore(p)&&
                !Physics.Raycast(p+Vector3.up*1.6f,Vector3.up,5.5f,1<<8,QueryTriggerInteraction.Ignore);
        }
        static readonly string[] Tokens={"raven","magpie","sandpiper","butterfly"};
        static readonly string[] Display={"Ворон","Сорока","Кулик-перевозчик","Бабочка-крапивница"};
        static readonly float[] AimSweep={0,-15,15,-32,32,-60,60,-90,90,-125,125,180};
        internal int ManualCount {get {int n=0;foreach(var g in manual)if(g!=null&&g.Active)n++;return n;}}
        internal Transform ManualActor(string token) {
            int k=Array.IndexOf(Tokens,token);
            var g=k>=0?manual[k]:null;return g!=null&&g.Active?g.Members[0].Root:null;
        }
        bool HasManual()=>ManualCount>0;
        static void Retire(Group g){
            g.Active=false;g.Flying=false;
            if(g.Voice)g.Voice.Stop();
            if(g.Root)g.Root.gameObject.SetActive(false);
        }
        internal int ClearManual(){
            int n=0;foreach(var g in manual)if(g!=null&&g.Active){n++;Retire(g);}return n;
        }
        internal string Summon(string token,Vector3 player,Vector3 sight,bool night) {
            int k=Array.IndexOf(Tokens,token);
            if(k<0)return "Неизвестный вид.";
            if(!IsOutside(player))return "Для вызова выйдите на открытое место на поверхности.";
            var dir=Vector3.ProjectOnPlane(sight,Vector3.up).normalized;
            if(dir.sqrMagnitude<.1f)dir=Vector3.forward;
            Vector3 spot=default;bool found=false;
            // Accept only loaded, collidable terrain. Seek a visible bank for a shorebird;
            // don't spawn it in open water or teleport the player to the nearest river.
            for(int band=0;band<(k==2?7:4)&&!found;band++){
                float distance=k==3?(3f+band*2.7f):k==2?(8.7f+band*7):9f+band*2.8f;
                foreach(float angle in AimSweep){
                    var desired=player+Quaternion.AngleAxis(angle,Vector3.up)*dir*distance;
                    if(!Accept(desired,k)||!Surface(desired,k,out var p))continue;
                    float ground=world.Height(p.x,p.z);
                    if(Mathf.Abs(p.y-ground)>1.1f||Mathf.Abs(p.y-player.y)>6.5f)continue;
                    if(!Physics.Raycast(p+Vector3.up*.45f,Vector3.down,.9f,GroundMask,QueryTriggerInteraction.Ignore))continue;
                    var aim=p+Vector3.up*(k==3?.6f:.36f)-(player+Vector3.up*1.55f);
                    if(Physics.Raycast(player+Vector3.up*1.55f,aim.normalized,Mathf.Max(.01f,aim.magnitude-.28f),GroundMask,QueryTriggerInteraction.Ignore))continue;
                    spot=p;found=true;break;
                }
            }
            if(!found)return k==2?"Кулик-перевозчик: подойдите к открытому берегу реки или озера.":
                k==3?"Бабочка-крапивница: нужен открытый сухой луг рядом.":"Нет свободной поверхности в поле зрения.";
            var g=manual[k]??(manual[k]=new Group{Kind=k,Manual=true});
            g.PlayerAt=player;g.Home=spot;
            g.Rand=new Random(unchecked((int)WorldLayout.Hash(seed,Mathf.RoundToInt(spot.x),Mathf.RoundToInt(spot.z),70331+k)));
            Prepare(g);
            g.Active=true;g.Flying=false;g.Planned=true;g.Call=U(g.Rand,4,8);g.Rest=U(g.Rand,10,19);
            var f=g.Members[0];f.Flying=false;f.Start=f.End=spot;f.Elapsed=0;f.Phase=U(g.Rand,0,6.28f);
            f.Root.position=spot+Vector3.up*(k==3?.6f:.164f*f.Root.localScale.x);
            f.Root.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(player-spot,Vector3.up).normalized,Vector3.up);
            f.Body.localRotation=Quaternion.identity;Wings(f,k==3?0:72,k==3?28:17);
            if(g.Voice)g.Voice.Stop();
            SetVoiceOrigin(g,spot);
            if(night)foreach(var natural in groups)if(natural.Root)natural.Root.gameObject.SetActive(false);
            if(!gameObject.activeSelf)gameObject.SetActive(true);
            g.Root.gameObject.SetActive(true);gate=0;
            return Display[k]+": вызов, "+Mathf.RoundToInt(Vector3.Distance(player,spot))+" м.";
        }
        bool Accept(Vector3 p,int k)
        {
            if(WorldBounds.Enabled(world.WorldLayoutVersion)&&!WorldBounds.Contains(p,2f))return false;
            if(world.Sketch==null)return k!=2;
            var q=new Vector2(p.x,p.z);world.Sketch.Sample(q,out float water,out float road,out float rail);
            if(k==2)return water> -10f&&water<-.15f&&road<-.5f&&rail<-.5f;
            if(water>-.6f)return false;
            if(k==0)return true;
            if(k==1)return world.Sketch.Mountain(q)<.74f;
            if(road> -1.7f||rail> -2.3f||world.Sketch.Mountain(q)>.45f||world.Sketch.Forest(q)>.91f)return false;
            return true;
        }
        bool Surface(Vector3 p,int k,out Vector3 hit)
        {
            hit=p;hit.y=world.Height(p.x,p.z);
            if(Physics.Raycast(hit+Vector3.up*38,Vector3.down,out var h,52,GroundMask,QueryTriggerInteraction.Ignore)){
                if(h.normal.y<(k==3?.77f:.52f))return false;
                if((k==3||k==2) && (h.collider.GetComponent<BenchGround>()==null || Mathf.Abs(h.point.y-hit.y)>1f))return false;
                hit=h.point;
            }else if(k==3||k==2)return false;
            return true;
        }
        bool Candidate(Group g,Vector3 from,float low,float high,out Vector3 src)
        {
            int k=g.Kind;
            int tries=k==2?14:7;
            for(int j=0;j<tries;j++) {
                Vector3 p=from+Ring(U(g.Rand,0,Mathf.PI*2),U(g.Rand,low,high));
                if(!Accept(p,k))continue;
                if(Surface(p,k,out src))return true;
            }
            src=default;return false;
        }
        void Populate(Group g,Vector3 player)
        {
            int k=g.Kind;g.PlayerAt=player;g.Planned=true;g.Retry=5;
            // Bird domains are 32 m; pollinator domains use 8 m so a meadow stays where it was seen.
            int step=k==3?8:32, x=Mathf.FloorToInt(player.x/step),z=Mathf.FloorToInt(player.z/step);
            g.Rand=new Random(unchecked((int)WorldLayout.Hash(seed,x,z,310407+k)));
            Vector3 center=new Vector3((x+.5f)*step,0,(z+.5f)*step);
            if(!Candidate(g,center,k==0?16:k==3?4:9,k==0?34:k==3?13:29,out g.Home))return;
            Prepare(g);
            for(int i=0;i<g.Members.Length;i++){
                var f=g.Members[i];Vector3 p=g.Home;
                if(i>0&&Candidate(g,g.Home,k==3?.5f:1.2f,k==3?2.1f:3.9f,out var offset))p=offset;
                f.Flying=false;f.Phase=U(g.Rand,0,6.28f);f.End=p;f.Start=p;
                f.Root.position=p+Vector3.up*(k==3?.7f:.164f*f.Root.localScale.x);
                f.Root.rotation=Quaternion.Euler(0,U(g.Rand,0,360),0);
            }
            // Voice belongs to the flock and has its own world-space origin; preserve child world poses.
            SetVoiceOrigin(g,g.Home);
            g.Active=true;g.Flying=false;g.Rest=U(g.Rand,k==0?3.5f:7f,k==0?6:15);g.Call=U(g.Rand,5.5f,13);
            g.Root.gameObject.SetActive(true);
            if(k==0)Depart(g,player,false);  // Ravens are conspicuous on the skyline; magpies forage below.
        }
        static void SetVoiceOrigin(Group g,Vector3 center)
        {
            // Moving the voice's group would drag the mesh children. Keep audio on its own transform.
            if(!g.Voice)return;
            g.Voice.transform.position=center;
        }
        void Depart(Group g,Vector3 player,bool flush)
        {
            int k=g.Kind;Vector3 first=g.Members[0].Root.position;
            Vector3 basis=g.Home;
            if(flush){
                var away=Vector3.ProjectOnPlane(first-player,Vector3.up);
                if(away.sqrMagnitude<.01f)away=Vector3.forward;basis=first+away.normalized*14;
            }
            if(!Candidate(g,basis,flush?5:k==0?16:9,k==0?34:20,out g.Target)) {
                if(k==2&&!flush){g.Rest=4;return;}
                g.Target=g.Home;
            }
            g.Flying=true;
            for(int i=0;i<g.Members.Length;i++){
                var f=g.Members[i];f.Start=f.Root.position;f.End=g.Target;
                if(i>0&&Candidate(g,g.Target,1.1f,3.8f,out var offset))f.End=offset;
                f.End.y+=.164f*f.Root.localScale.x;
                f.Duration=Mathf.Clamp(Vector3.Distance(f.Start,f.End)/(k==0?6.1f:k==1?5.8f:6.8f)+1.4f,2.4f,10f);
                f.Elapsed=-i*.093f;f.Flying=true;
                float crown=Mathf.Max(f.Start.y,f.End.y)+(k==0?10.5f:k==1?5.8f:1.8f);
                for(int h=1;h<=3;h++){
                    var mid=Vector3.Lerp(f.Start,f.End,h*.25f);float ground=world.Height(mid.x,mid.z);
                    if(Physics.Raycast(new Vector3(mid.x,ground+40,mid.z),Vector3.down,out var obs,50,GroundMask,QueryTriggerInteraction.Ignore))ground=Mathf.Max(ground,obs.point.y);
                    crown=Mathf.Max(crown,ground+(k==2?1.3f:2.6f));
                }
                f.Crown=crown;
            }
            if(flush){SetVoiceOrigin(g,first);Voice(g,3,.32f);}
        }
        void Birds(Group g,Vector3 player,float dt,float period)
        {
            int k=g.Kind;
            if(!g.Flying){
                bool flush=false;foreach(var f in g.Members) if((player-f.Root.position).sqrMagnitude<53){flush=true;break;}
                g.Rest-=dt;
                if(flush||g.Rest<=0)Depart(g,player,flush);
            }
            bool any=false;
            for(int i=0;i<g.Members.Length;i++){
                var f=g.Members[i];float flutter=age*(k==0?18:k==1?25:32)+f.Phase, t=0;
                if(f.Flying){
                    f.Elapsed+=dt;t=Mathf.Clamp01(f.Elapsed/f.Duration);
                    float ease=t*t*(3-2*t);
                    var pos=Vector3.Lerp(f.Start,f.End,ease);
                    float lift=Mathf.Sin(t*Mathf.PI);lift=1-(1-lift)*(1-lift);
                    pos.y=Mathf.Lerp(pos.y,f.Crown,lift);
                    var d=pos-f.Root.position;
                    if(d.x*d.x+d.z*d.z>.000001f) {
                        float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
                        float pitch=Mathf.Clamp(-d.y/Mathf.Max(.001f,new Vector2(d.x,d.z).magnitude)*19,-24,24);
                        float roll=Mathf.Sin(t*6.28f+f.Phase)*10*lift;
                        f.Root.rotation=Quaternion.Slerp(f.Root.rotation,Quaternion.Euler(pitch,yaw,roll),1-Mathf.Exp(-10*dt));
                    }
                    f.Root.position=pos;
                    if(t>=1){f.Flying=false;f.Root.rotation=Quaternion.Euler(0,f.Root.eulerAngles.y,0);}
                }
                if(f.Flying){
                    any=true;float flap=k==0 && t>.26f && t<.69f?7+Mathf.Sin(flutter*.22f)*4:Mathf.Sin(flutter)*(k==2?16:35)+8;
                    float fold=Mathf.Max(0,Mathf.Max(1-t*6,1-(1-t)*7))*59;
                    Wings(f,fold,flap);
                    f.Body.localRotation=Quaternion.identity;
                }else {
                    Wings(f,72,17);
                    float peck=k==2?13*Mathf.Sin(age*5.7f+f.Phase):Mathf.Max(0,Mathf.Sin(age*2.7f+f.Phase)-.7f)*48;
                    f.Body.localRotation=Quaternion.Euler(peck,0,0);
                }
            }
            if(g.Flying&&!any){g.Flying=false;g.Rest=U(g.Rand,9,24);SetVoiceOrigin(g,g.Members[0].Root.position);}
            g.Call-=dt;
            if(g.Call<=0) {
                g.Call=U(g.Rand,period<.24f?12:19,period<.24f?24:42);
                if(!g.Flying||k==0){SetVoiceOrigin(g,g.Members[0].Root.position);Voice(g,k,k==0?.30f:k==1?.20f:.15f);}
            }
        }
        static void Wings(Flyer f,float fold,float rise)
        {
            f.L.localRotation=Quaternion.Euler(0,-fold,-rise);
            f.R.localRotation=Quaternion.Euler(0,fold,rise);
        }
        void Insects(Group g,Vector3 player)
        {
            foreach(var f in g.Members) {
                float a=age*.92f+f.Phase;float activity=.5f+.5f*Mathf.Sin(a*.32f);
                float reach=Mathf.SmoothStep(0,1,(activity-.12f)*2.8f);
                var p=f.End+new Vector3(Mathf.Sin(a)*.69f*reach, .20f+(.59f+.24f*Mathf.Sin(2*a)) *reach,Mathf.Cos(1.38f*a)*.41f*reach);
                f.Root.position=p;
                float yaw=Mathf.Atan2(Mathf.Cos(a)*.69f,-.57f*Mathf.Sin(1.38f*a))*Mathf.Rad2Deg;
                f.Root.rotation=Quaternion.Euler(0,yaw,Mathf.Sin(2.4f*a)*11*reach);
                Wings(f,0,Mathf.Lerp(58,44+39*Mathf.Sin(24*age+f.Phase),reach));
            }
        }
        void OnDestroy(){art?.Dispose();}
    }
}