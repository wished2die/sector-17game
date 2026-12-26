using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal enum FactionId { Foundation, Goc, Chaos, SerpentsHand }
    internal delegate bool FactionCrossingGuide(Vector2 from,Vector2 to,out Vector2 near,out Vector2 far);
    internal enum FactionOrder { Patrol, Hunt, Return, Raid, PursuePlayer, Down }
    internal enum FactionObjectStatus { Wild, Carried, Held, Destroyed, Freed, Evacuated }
    internal struct FactionPlayerPoint { public int id,origin; public Vector2 position; }
    [Serializable] internal sealed class FactionBaseState {
        public int id; public FactionId creator,owner; public Vector2 position; public float integrity=100;
    }
    [Serializable] internal sealed class FactionSquadState {
        public int navLeg; public Vector2 navEntry,navExit,navGoal; public float navUntil;
        public int id,target=-1,playerTarget=-1,serial; public FactionId side; public Vector2 position,waypoint;
        public float hp=100,nextOrder,respawnAt,aggressiveUntil,evacReady; public FactionOrder order;
    }
    [Serializable] internal sealed class FactionObjectState {
        public int id,baseId=-1,carrier=-1; public string code,key;
        public bool sentient,isDClass;public Vector2 position; public FactionObjectStatus status;
    }
    [Serializable] internal sealed class FactionWarSave {
        public int version=1,seed,revision,evacuations; public float clock,accumulator;
        public FactionBaseState[] bases;public FactionSquadState[] squads;public FactionObjectState[] anomalies;
        public bool[] defeated=new bool[4];public bool[] recruits=new bool[8];public string[] events=new string[6];public string lastEvent="";
    }

    // A small host-owned simulation. All authoritative positions are X/Z and all timers are world seconds,
    // not frame numbers or wall-clock time. Scene objects are disposable views of these records.
    internal static class FactionWar
    {
        internal const int MaxObjects=24;
        internal static string Name(FactionId f){
            switch(f){case FactionId.Foundation:return "Фонд SCP";case FactionId.Goc:return "ГОК";
                case FactionId.Chaos:return "Повстанцы Хаоса";case FactionId.SerpentsHand:return "Длань Змея";default:return "?";}
        }
        static readonly string[] InitialCodes={"131","173","049","529","966","096","D","D"};
        static bool Fin(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static bool Pos(Vector2 p)=>Fin(p.x)&&Fin(p.y)&&Mathf.Abs(p.x)<=1000000&&Mathf.Abs(p.y)<=1000000;
        static bool Side(FactionId f)=>(uint)f<4u;
        static float R(int seed,int a,int b,int salt)=>(WorldLayout.Hash(seed,a,b,salt)&0x00ffffffu)/16777216f;
        static Vector2 Dir(float angle)=>new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        static float Dist(Vector2 a,Vector2 b)=>(a-b).sqrMagnitude;
        static bool Usable(Func<Vector2,bool> check,Vector2 p)=>Pos(p)&&(check==null||check(p));
        static void Note(FactionWarSave w,string s){
            if(w.revision>=int.MaxValue-1)w.revision=0;
            w.lastEvent=s;w.events[w.revision%w.events.Length]=s;w.revision++;
        }
        internal static FactionWarSave Create(int seed,Vector2 start,Func<Vector2,bool> usable,Func<Vector2,bool> objectSite=null){
            bool large=objectSite!=null;
            if(!Pos(start))return null;
            var w=new FactionWarSave{version=large?2:1,seed=seed,bases=new FactionBaseState[4],squads=new FactionSquadState[8],anomalies=new FactionObjectState[8]};
            float rotation=R(seed,0,0,7649)*6.283185f;
            for(int i=0;i<4;i++){
                bool placed=false;Vector2 p=default;
                // Try a seed-rotated arc for variety, then the whole circumference if a district is submerged.
                for(int k=0;k<(large?80:256);k++){
                    float a=rotation+i*1.570796f+(R(seed,i,k,7563)-.5f)*(k<48?1.15f:6.283185f);
                    float radius=(k<48?230f:150f)+R(seed,i,k,9631)*(k<48?310f:880f);
                    if(large&&k>=48)radius=320f+R(seed,i,k,9631)*(k<240?960f:2050f);
                    p=start+Dir(a)*radius;bool apart=true;float spacing=large?322f:120f;
                    for(int j=0;j<i;j++)if(Dist(p,w.bases[j].position)<spacing*spacing){apart=false;break;}
                    if(apart&&Usable(usable,p)){placed=true;break;}
                }
                if(!placed&&large){
                    // A 224 m lot is bigger than the 144 m ruin grid. Random polar probes can
                    // miss narrow but perfectly dry gaps. Cover each square ring without replacement.
                    const float step=32;const int maxRing=160;
                    var origin=new Vector2(Mathf.Round(start.x/step),Mathf.Round(start.y/step))*step;
                    float phase=rotation/(2*Mathf.PI)+i*.25f;
                    for(int ring=4;ring<=maxRing&&!placed;ring++){
                        int side=ring*2,n=side*4,offset=Mathf.FloorToInt(Mathf.Repeat(phase,1)*n);
                        for(int j=0;j<n;j++){
                            int t=(j+offset)%n;
                            var delta=t<side?new Vector2(ring,t-ring):
                                t<2*side?new Vector2(3*ring-t,ring):
                                t<3*side?new Vector2(-ring,5*ring-t):new Vector2(t-7*ring,-ring);
                            var probe=origin+delta*step;bool apart=true;
                            for(int b=0;b<i;b++)if(Dist(probe,w.bases[b].position)<322f*322f){apart=false;break;}
                            if(!apart||!Usable(usable,probe))continue;p=probe;placed=true;break;
                        }
                    }
                }
                if(!placed)return null; // No usable site: do not silently put a base underwater or on the spawn.
                w.bases[i]=new FactionBaseState{id=i,creator=(FactionId)i,owner=(FactionId)i,position=p};
                for(int j=0;j<2;j++){int n=i*2+j;
                    w.squads[n]=new FactionSquadState{id=n,side=(FactionId)i,position=p,waypoint=p,nextOrder=1+j*2};}
            }
            for(int i=0;i<w.anomalies.Length;i++){
                int home=i<4?i:i==4?1:i==5?0:2;
                Vector2 center=w.bases[home].position;
                // Bound landmark probes; the base center is already validated if every nearby sample fails.
                Vector2 p=center;
                for(int k=0;k<32;k++){
                    float ring=(large?156f:42f)+R(seed,i,k,8832)*93f;
                    var test=center+Dir(R(seed,i,k,8312)*6.283185f)*ring;
                    if(large&&Array.Exists(w.bases,b=>Mathf.Abs(b.position.x-test.x)<115&&Mathf.Abs(b.position.y-test.y)<91))continue;
                    if(Usable(objectSite??usable,test)){p=test;break;}
                }
                string code=InitialCodes[i];w.anomalies[i]=new FactionObjectState{id=i,code=code,key="campaign/"+i,
                    sentient=code=="131"||code=="049"||code=="529"||code=="096",isDClass=code=="D",position=p};
            }
            Note(w,"Четыре фракции развернули базы в Зоне.");return w;
        }
        internal static bool Valid(FactionWarSave w,int seed){
            if(w==null||(w.version!=1&&w.version!=2)||w.seed!=seed||!Fin(w.clock)||w.clock<0||!Fin(w.accumulator)||w.accumulator<0||w.accumulator>8||
                w.bases==null||w.bases.Length!=4||w.squads==null||w.squads.Length!=8||w.anomalies==null||
                w.anomalies.Length<1||w.anomalies.Length>MaxObjects||w.defeated==null||w.defeated.Length!=4||
                w.recruits==null||w.recruits.Length!=8||w.events==null||w.events.Length!=6||w.revision<0||w.evacuations<0||w.lastEvent==null||w.lastEvent.Length>128)return false;
            for(int i=0;i<w.events.Length;i++)if(w.events[i]!=null&&w.events[i].Length>128)return false;
            for(int i=0;i<4;i++){
                var b=w.bases[i];if(b==null||b.id!=i||(int)b.creator!=i||!Side(b.owner)||w.defeated[(int)b.owner]||
                    !Pos(b.position)||!Fin(b.integrity)||b.integrity<0||b.integrity>100)return false;
            }
            for(int i=0;i<8;i++){
                var s=w.squads[i];if(s==null||s.id!=i||(int)s.side!=i/2||!Pos(s.position)||!Pos(s.waypoint)||
                    !Fin(s.hp)||s.hp<0||s.hp>100||(uint)s.order>(uint)FactionOrder.Down||!Fin(s.nextOrder)||!Fin(s.respawnAt)||
                    s.navLeg<0||s.navLeg>2||(s.navLeg!=0&&(!Pos(s.navEntry)||!Pos(s.navExit)||!Pos(s.navGoal)||!Fin(s.navUntil)))||
                    !Fin(s.aggressiveUntil)||!Fin(s.evacReady)||s.serial<0||s.target< -1||s.target>=MaxObjects||s.playerTarget< -1||
                    (s.order==FactionOrder.Hunt&&(s.target<0||s.target>=w.anomalies.Length))||
                    (s.order==FactionOrder.Raid&&(s.target<0||s.target>=4))||
                    (w.defeated[(int)s.side]&&(s.hp>0||s.order!=FactionOrder.Down)))return false;
            }
            for(int i=0;i<w.anomalies.Length;i++){
                var o=w.anomalies[i];if(o==null||o.id!=i||!Pos(o.position)||string.IsNullOrEmpty(o.code)||o.code.Length>10||
                    string.IsNullOrEmpty(o.key)||o.key.Length>64||(uint)o.status>(uint)FactionObjectStatus.Evacuated||
                    o.baseId< -1||o.baseId>=4||o.carrier< -1||o.carrier>=8||
                    (o.status==FactionObjectStatus.Held&&o.baseId<0)||(o.status==FactionObjectStatus.Carried&&o.carrier<0))return false;
            }
            return true;
        }
        static int Home(FactionWarSave w,FactionId side,Vector2 at){
            float d=float.MaxValue;int home=-1;
            foreach(var b in w.bases)if(b.owner==side){float a=Dist(b.position,at);if(a<d){d=a;home=b.id;}}
            return home;
        }
        static void Order(FactionSquadState s,FactionOrder order,int target=-1){
            if(s.order!=order||s.target!=target)s.navLeg=0;s.order=order;s.target=target;s.playerTarget=-1;
        }
        static void Idle(FactionWarSave w,FactionSquadState s,float delay=1){
            Order(s,FactionOrder.Patrol);s.waypoint=s.position;s.nextOrder=w.clock+delay;
        }
        static void ReleaseCarried(FactionWarSave w,FactionSquadState s){
            foreach(var o in w.anomalies)if(o.status==FactionObjectStatus.Carried&&o.carrier==s.id){
                o.status=FactionObjectStatus.Wild;o.carrier=o.baseId=-1;o.position=s.position;}
        }
        static void Down(FactionWarSave w,FactionSquadState s){
            ReleaseCarried(w,s);s.hp=0;Order(s,FactionOrder.Down);s.respawnAt=w.clock+65+R(w.seed,s.id,s.serial,7627)*31;
        }
        internal static void HitSquad(FactionWarSave w,int squadId,float damage){
            if(w==null||squadId<0||squadId>=w.squads.Length||!Fin(damage)||damage<=0)return;
            var s=w.squads[squadId];if(s.hp<=0||w.defeated[(int)s.side])return;
            s.aggressiveUntil=w.clock+23;s.hp=Mathf.Max(0,s.hp-Mathf.Min(damage,120));
            if(s.hp<=0)Down(w,s);
        }
        static string Label(FactionObjectState o)=>o.isDClass?"сотрудника класса D":"SCP-"+o.code;
        static void Outcome(FactionWarSave w,FactionObjectState o,FactionSquadState s,int home){
            o.carrier=-1;o.baseId=-1;o.position=s.position;
            if(o.isDClass&&s.side==FactionId.Chaos){o.status=FactionObjectStatus.Evacuated;w.evacuations++;Note(w,"Хаос эвакуировал сотрудника класса D.");}
            else if(!o.isDClass&&s.side==FactionId.Goc&&Dangerous(o.code)){o.status=FactionObjectStatus.Destroyed;Note(w,"ГОК уничтожила "+Label(o)+".");}
            else if(!o.isDClass&&Protected(o)&&s.side==FactionId.SerpentsHand){o.status=FactionObjectStatus.Freed;Note(w,"Длань Змея освободила "+Label(o)+".");}
            else if(home>=0){o.status=FactionObjectStatus.Held;o.baseId=home;o.position=w.bases[home].position;Note(w,Name(s.side)+" удерживает "+Label(o)+".");}
            else o.status=FactionObjectStatus.Wild;
        }
        internal static bool ArriveObject(FactionWarSave w,int squadId){
            if(w==null||squadId<0||squadId>=w.squads.Length)return false;var s=w.squads[squadId];
            if(s.hp<=0||w.defeated[(int)s.side])return false;
            int h=Home(w,s.side,s.position);if(h<0||Dist(w.bases[h].position,s.position)>12*12)return false;
            bool any=false;foreach(var o in w.anomalies)if(o.status==FactionObjectStatus.Carried&&o.carrier==s.id){Outcome(w,o,s,h);any=true;}
            if(any)Idle(w,s,3);return any;
        }
        // A designation alone does not make an anomaly a hostile target.
        internal static bool Dangerous(string code){
            switch(code){case "173":case "049":case "966":case "096":case "106":case "939":case "682":case "280":case "3008-2":return true;default:return false;}
        }
        internal static bool Protected(FactionObjectState o)=>o.sentient||o.code=="131"||o.code=="529"||o.code=="999"||o.code=="2295";
        internal static bool Ally(FactionWarSave w,FactionId side,int origin)=>side==FactionId.Chaos&&origin>=3&&origin<=7&&w.recruits[origin];
        static bool Eligible(FactionId f,FactionObjectState o){
            if(o.status!=FactionObjectStatus.Wild)return false;
            if(o.isDClass)return f==FactionId.Chaos;
            if(f==FactionId.Goc)return Dangerous(o.code);return f!=FactionId.SerpentsHand||Protected(o);
        }
        static void EngageObject(FactionWarSave w,FactionSquadState s,FactionObjectState o){
            if(!Eligible(s.side,o)){Idle(w,s);return;}
            if(s.side==FactionId.Goc||s.side==FactionId.SerpentsHand){Outcome(w,o,s,-1);Idle(w,s,4);return;}
            int h=Home(w,s.side,s.position);if(h<0){Idle(w,s);return;}
            o.status=FactionObjectStatus.Carried;o.carrier=s.id;o.position=s.position;Order(s,FactionOrder.Return,h);
            Note(w,Name(s.side)+" сопровождает "+Label(o)+" на базу.");
        }
        internal static bool EvacuatePlayer(FactionWarSave w,int squadId,int origin=0){
            if(w==null||squadId<0||squadId>=w.squads.Length)return false;var s=w.squads[squadId];
            if(s.side!=FactionId.Chaos||w.defeated[(int)s.side]||s.hp<=0||w.clock<s.evacReady)return false;
            if(origin!=0&&(origin<3||origin>7||w.recruits[origin]))return false;if(origin!=0)w.recruits[origin]=true;s.evacReady=w.clock+25;w.evacuations++;Note(w,"Хаос эвакуировал игрока класса D.");Idle(w,s,4);return true;
        }
        internal static bool ResolveCapture(FactionWarSave w,int baseId,FactionId winner){
            if(w==null||baseId<0||baseId>=4||!Side(winner)||w.defeated[(int)winner])return false;
            var b=w.bases[baseId];var loser=b.owner;if(loser==winner)return false;
            bool hq=b.creator==loser; b.owner=winner;b.integrity=80;
            // Taking a former outpost changes only that territory. Losing the founding HQ eliminates the side.
            if(hq){
                w.defeated[(int)loser]=true;
                foreach(var field in w.bases)if(field.owner==loser){field.owner=winner;field.integrity=80;}
                // Captured cargo in transit also surrenders; other defeats only drop the convoy's cargo.
                foreach(var o in w.anomalies)if(o.status==FactionObjectStatus.Carried&&o.carrier>=0&&w.squads[o.carrier].side==loser){
                    o.status=FactionObjectStatus.Held;o.carrier=-1;o.baseId=b.id;o.position=b.position;
                }
                foreach(var team in w.squads)if(team.side==loser){Down(w,team);team.respawnAt=0;}
            }
            // Held objects use baseId as the authoritative owner lookup: all holdings transfer atomically.
            foreach(var team in w.squads)if(team.hp>0&&team.order==FactionOrder.Raid&&team.target>=0){
                bool takingPost=team.side==winner&&(w.bases[team.target].owner==winner||Dist(team.position,b.position)<30*30);
                // Withdraw en-route assaults after an HQ falls. Already contested enemy bases continue their siege.
                if(takingPost||(hq&&Dist(team.position,w.bases[team.target].position)>22*22))Idle(w,team,takingPost?58f:18f);
            }
            Note(w,hq?Name(winner)+" захватывает штаб. "+Name(loser)+" выбывает.":Name(winner)+" захватывает базу.");return true;
        }

        // Register scene-only specimens once by their stable spawn key if an encounter system opts in.
        // Authored campaign targets use campaign/N keys. Unregistered actors do not disappear into this simulation.
        internal static int RegisterEncounter(FactionWarSave w,string code,Vector2 p,bool sentient,string stableKey=null){
            if(w==null||!Pos(p)||string.IsNullOrEmpty(code)||code.Length>10)return -1;
            foreach(char c in code)if(c!='-'&&c!='D'&&(c<'0'||c>'9'))return -1;
            string key=stableKey??("scene/"+code+"/"+Mathf.RoundToInt(p.x/8)+"/"+Mathf.RoundToInt(p.y/8));
            if(key.Length==0||key.Length>64)return -1;
            foreach(var o in w.anomalies)if(o.key==key)return o.id;
            int id=w.anomalies.Length;if(id>=MaxObjects)return -1;
            Array.Resize(ref w.anomalies,id+1);w.anomalies[id]=new FactionObjectState{id=id,key=key,code=code,sentient=sentient,isDClass=code=="D",position=p};
            return id;
        }
        static void Patrol(FactionWarSave w,FactionSquadState s){
            int h=Home(w,s.side,s.position);if(h<0){Down(w,s);return;}
            Order(s,FactionOrder.Patrol);s.waypoint=w.bases[h].position+
                Dir(R(w.seed,s.id,s.serial,2519)*6.283185f)*FactionNpcRoles.PatrolRadius(FactionNpcRoles.For((int)s.side,s.id,0),R(w.seed,s.id,s.serial,9182));
            s.nextOrder=w.clock+16+R(w.seed,s.id,s.serial,7314)*12;
        }
        static int RaidTarget(FactionWarSave w,FactionSquadState s){
            int id=-1;float best=float.MaxValue;
            foreach(var b in w.bases)if(b.owner!=s.side){
                float score=Dist(s.position,b.position)*(.72f+.56f*R(w.seed,s.id,b.id+s.serial,6391));
                if(score<best){best=score;id=b.id;}
            }
            return id;
        }
        static void Choose(FactionWarSave w,FactionSquadState s){
            if(s.serial>=int.MaxValue-1)s.serial=0;s.serial++;
            bool raider=(s.id&1)!=0;
            // Do not collapse all camps at spawn. One patrol from each side may start an assault after the opening.
            int lost=0;foreach(bool outOfWar in w.defeated)if(outOfWar)lost++;
            // Give the player time to meet each side. Each elimination opens the next major campaign window.
            float campaignOpens=360f+lost*270f+R(w.seed,s.id,0,4567)*180f;
            bool raid=w.clock>campaignOpens && (raider?s.serial%3!=0:s.serial%4==0);
            if(raid){int b=RaidTarget(w,s);if(b>=0){Order(s,FactionOrder.Raid,b);return;}}
            int id=-1;float best=float.MaxValue;
            foreach(var o in w.anomalies){
                if(!Eligible(s.side,o))continue;
                bool taken=false;foreach(var other in w.squads)if(other!=s&&other.side==s.side&&other.hp>0&&other.order==FactionOrder.Hunt&&other.target==o.id){taken=true;break;}
                if(taken)continue;
                float score=Dist(s.position,o.position);
                if(s.side==FactionId.Chaos){if(o.isDClass)score*=.035f;else if(Dangerous(o.code))score*=.4f;}
                score*=FactionNpcRoles.ResearchScore(FactionNpcRoles.For((int)s.side,s.id,0),Dangerous(o.code));
                if(score<best){best=score;id=o.id;}
            }
            if(id>=0){Order(s,FactionOrder.Hunt,id);return;}
            Patrol(w,s);
        }
        static void Move(FactionWarSave w,FactionSquadState s,Vector2 to,float distance,Func<Vector2,bool> walkable,FactionCrossingGuide guide){
            Vector2 start=s.position;
            if(s.navLeg!=0&&(w.clock>s.navUntil||Dist(to,s.navGoal)>85*85))s.navLeg=0;
            if(s.navLeg==1&&Dist(start,s.navEntry)<.7f*.7f)s.navLeg=2;
            if(s.navLeg==2&&Dist(start,s.navExit)<.7f*.7f)s.navLeg=0;
            Vector2 dest=s.navLeg==1?s.navEntry:s.navLeg==2?s.navExit:to;
            Vector2 goal=Vector2.MoveTowards(start,dest,distance);
            if((goal-start).sqrMagnitude<.0001f)return;
            if(walkable==null||(walkable(goal)&&walkable((start+goal)*.5f))){s.position=goal;return;}
            if(s.navLeg==0 && guide!=null && guide(start,to,out var entry,out var exit) && Pos(entry)&&Pos(exit)){
                s.navEntry=entry;s.navExit=exit;s.navGoal=to;s.navLeg=Dist(start,entry)<.49f?2:1;
                s.navUntil=w.clock+90+Vector2.Distance(start,entry)/2;
                goal=Vector2.MoveTowards(start,s.navLeg==1?entry:exit,distance);
                if(walkable==null||(walkable(goal)&&walkable((start+goal)*.5f))){s.position=goal;return;}
            }
            // Try each bank/roadside after the bridge waypoint is known.
            float heading=Mathf.Atan2(goal.y-start.y,goal.x-start.x);int sign=((s.id+(int)(w.clock/19))&1)==0?1:-1;
            for(int k=1;k<=5;k++)for(int j=0;j<2;j++){
                var turn=start+Dir(heading+(.38f*k)*(j==0?sign:-sign))*distance;
                if(walkable(turn)&&walkable((start+turn)*.5f)){s.position=turn;return;}
            }
        }
        // Keep campaign orders intact while these participants defend themselves against nearby players.
        internal static bool ActiveEncounter(FactionWarSave w,FactionSquadState s){
            if(w==null||s==null||s.hp<=0||w.defeated[(int)s.side])return false;
            if(s.order==FactionOrder.Raid&&(uint)s.target<(uint)w.bases.Length&&w.bases[s.target].owner!=s.side)return true;
            if(s.order==FactionOrder.Hunt&&(uint)s.target<(uint)w.anomalies.Length&&Eligible(s.side,w.anomalies[s.target]))return true;
            if(s.order==FactionOrder.Return){
                foreach(var o in w.anomalies)if(o.status==FactionObjectStatus.Carried&&o.carrier==s.id)return true;
            }
            foreach(var other in w.squads){
                if(other==s||other.hp<=0||other.side==s.side||w.defeated[(int)other.side])continue;
                if(Dist(s.position,other.position)<=16f*16f)return true;
                if(other.order==FactionOrder.Raid&&(uint)other.target<(uint)w.bases.Length){
                    var b=w.bases[other.target];
                    if(b.owner==s.side&&Dist(other.position,b.position)<=24f*24f&&Dist(s.position,b.position)<=24f*24f)return true;
                }
            }
            return false;
        }
        internal static float ContactRadius(FactionSquadState s,float clock)=>clock<s.aggressiveUntil?52:s.side==FactionId.Goc?32:s.side==FactionId.Foundation?26:18;
        static bool Player(FactionSquadState s,FactionWarSave w,Vector2 local,bool outdoors,IReadOnlyList<FactionPlayerPoint> guests,int localId,int localOrigin,
            Func<Vector2,Vector2,bool> sight,out Vector2 nearest,out int id){
            nearest=default;id=-1;float best=float.MaxValue;
            float radius=ContactRadius(s,w.clock);
            if(s.order==FactionOrder.PursuePlayer)radius*=1.35f;
            float radiusSq=radius*radius;
            if(outdoors&&Pos(local)&&!Ally(w,s.side,localOrigin)&&Dist(s.position,local)<radiusSq&&(sight==null||sight(s.position,local))){
                best=Dist(s.position,local);nearest=local;id=localId;}
            if(guests!=null)for(int i=0;i<guests.Count&&i<5;i++){
                var q=guests[i];if(q.id<0||!Pos(q.position)||Ally(w,s.side,q.origin))continue;float d=Dist(s.position,q.position);
                if(d<best&&d<radiusSq&&(sight==null||sight(s.position,q.position))){best=d;nearest=q.position;id=q.id;}
            }
            return id>=0 && best<radiusSq && (s.side!=FactionId.SerpentsHand||w.clock<s.aggressiveUntil)&&
                (s.side!=FactionId.Chaos||w.clock>=s.evacReady);
        }
        static void SquadTick(FactionWarSave w,FactionSquadState s,Vector2 local,bool field,IReadOnlyList<FactionPlayerPoint> guests,int localId,int localOrigin,Func<Vector2,bool> ground,Func<Vector2,Vector2,bool> sight,FactionCrossingGuide guide){
            if(w.defeated[(int)s.side])return;
            if(s.hp<=0){
                if(w.clock<s.respawnAt)return;
                int h=Home(w,s.side,s.position);if(h<0)return;
                s.position=w.bases[h].position;s.hp=100;Idle(w,s,3);return;
            }
            if(s.order!=FactionOrder.Return&&s.order!=FactionOrder.Raid&&!ActiveEncounter(w,s)&&Player(s,w,local,field,guests,localId,localOrigin,sight,out var candidate,out int playerId)){
                Order(s,FactionOrder.PursuePlayer);s.playerTarget=playerId;
                if(Dist(s.position,candidate)>3*3)Move(w,s,candidate,5.25f,ground,guide);return;
            }
            if(s.order==FactionOrder.PursuePlayer)Idle(w,s);
            switch(s.order){
                case FactionOrder.Patrol:
                    if(w.clock>=s.nextOrder){Choose(w,s);break;}
                    Move(w,s,s.waypoint,3.8f,ground,guide);break;
                case FactionOrder.Hunt:{
                    if(s.target<0||s.target>=w.anomalies.Length){Idle(w,s);break;}
                    var o=w.anomalies[s.target];if(!Eligible(s.side,o)){Idle(w,s);break;}
                    Move(w,s,o.position,4.7f,ground,guide);
                    if(Dist(s.position,o.position)<6*6)EngageObject(w,s,o);break;
                }
                case FactionOrder.Return:{
                    int h=Home(w,s.side,s.position);if(h<0){Down(w,s);break;}
                    s.target=h;Move(w,s,w.bases[h].position,4.1f,ground,guide);
                    bool carrying=false;foreach(var o in w.anomalies)if(o.carrier==s.id&&o.status==FactionObjectStatus.Carried){o.position=s.position;carrying=true;}
                    if(!carrying)Idle(w,s);else ArriveObject(w,s.id);break;
                }
                case FactionOrder.Raid:{
                    if(s.target<0||s.target>=4||w.bases[s.target].owner==s.side){Idle(w,s,4);break;}
                    var b=w.bases[s.target];Move(w,s,b.position,5.3f,ground,guide);
                    if(Dist(s.position,b.position)>13*13)break;
                    b.integrity=Mathf.Max(0,b.integrity-(1.03f+s.hp*.0115f));
                    if(b.integrity<=0){ResolveCapture(w,b.id,s.side);break;}
                    s.hp=Mathf.Max(0,s.hp-.49f);if(s.hp<=0)Down(w,s);break;
                }
                default: Idle(w,s);break;
            }
        }
        static void Skirmish(FactionWarSave w,Func<Vector2,Vector2,bool> sight){
            // Pair interactions are bounded (8 groups = at most 28 pairs), use symmetric damage before cleanup.
            for(int a=0;a<w.squads.Length;a++){var left=w.squads[a];if(left.hp<=0)continue;
                for(int b=a+1;b<w.squads.Length;b++){var right=w.squads[b];if(left.hp<=0)break;
                    if(right.hp<=0||left.side==right.side||Dist(left.position,right.position)>16f*16f||(sight!=null&&!sight(left.position,right.position)))continue;
                    float l=1.5f+left.hp*.021f+R(w.seed,a,b+(int)(w.clock%100000),5419)*2;
                    float r=1.5f+right.hp*.021f+R(w.seed,b,a+(int)(w.clock%100000),5419)*2;
                    left.hp=Mathf.Max(0,left.hp-r);right.hp=Mathf.Max(0,right.hp-l);
                    if(left.hp<=0)Down(w,left);if(right.hp<=0)Down(w,right);
                }
            }
        }
        static void BaseTick(FactionWarSave w){
            foreach(var b in w.bases){bool raid=false;foreach(var s in w.squads)
                if(s.hp>0&&s.order==FactionOrder.Raid&&s.target==b.id&&Dist(s.position,b.position)<24*24){raid=true;break;}
                if(raid)continue;b.integrity=Mathf.Min(100,b.integrity+.12f);
                FactionSquadState guard=null;foreach(var s in w.squads)if(s.side==b.owner&&s.hp>0&&Dist(s.position,b.position)<22*22){guard=s;s.hp=Mathf.Min(100,s.hp+.4f);}
                if(guard==null||((int)w.clock+b.id)%40!=0)continue;
                foreach(var o in w.anomalies)if(o.status==FactionObjectStatus.Held&&o.baseId==b.id&&
                    ((b.owner==FactionId.Goc&&!o.isDClass&&Dangerous(o.code))||(b.owner==FactionId.SerpentsHand&&Protected(o)&&!o.isDClass)||(b.owner==FactionId.Chaos&&o.isDClass))){
                    Outcome(w,o,guard,b.id);break;
                }
            }
        }
        internal static void Tick(FactionWarSave w,float dt,Vector2 player,bool fieldPlayer,Func<Vector2,bool> walkable=null,
            IReadOnlyList<FactionPlayerPoint> others=null,int localId=0,int localOrigin=0,Func<Vector2,Vector2,bool> combatSight=null,FactionCrossingGuide bridges=null){
            if(w==null||!Fin(dt)||dt<=0)return;
            // One simulated second per tick. Bound catch-up after suspension and never accrue time offline.
            w.accumulator=Mathf.Min(w.accumulator+dt,8f);
            while(w.accumulator>=1f){w.accumulator-=1f;w.clock+=1f;
                for(int i=0;i<w.squads.Length;i++)SquadTick(w,w.squads[i],player,fieldPlayer,others,localId,localOrigin,walkable,combatSight,bridges);
                Skirmish(w,combatSight);BaseTick(w);
            }
        }
    }
}
