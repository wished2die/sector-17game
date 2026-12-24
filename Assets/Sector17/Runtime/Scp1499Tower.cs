using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // All geometry, actors and puzzle state belong to this Interior instance.
    // No global spawning, NavMesh baking, imported art, or changes to overworld generation.
    internal sealed class Scp1499Tower
    {
        internal const float SafeSeconds=5f, EarliestAttack=8f;
        internal const float FloorHeight=3.2f, PuzzleBudgetSeconds=8f;
        internal const int Floors=6;
        static readonly string[] Names={"ОКО","КЛИН","УЗЕЛ","КОЛЬЦО","РАЗЛОМ"};
        static readonly string[] Marks={"O","V","X","+","="};
        readonly SectorGame game;
        readonly IndustrialArt art;
        readonly Transform root;
        readonly string key;
        readonly int[] sequence=new int[3];
        readonly Interaction[] clueUses=new Interaction[3],buttonUses=new Interaction[5];
        Interaction rewardUse;
        GameObject reward;
        readonly List<Node> nodes=new List<Node>();
        readonly List<Chaser> actors=new List<Chaser>();
        readonly List<int> launchNodes=new List<int>();
        bool launched,solved;
        int readMask,step;
        float entered,slowUntil,slowBudget=PuzzleBudgetSeconds;
        Material black,steel,trim,mark,jade;
        sealed class Node { internal Vector3 P; internal readonly List<int> Links=new List<int>();}
        sealed class Chaser
        {
            internal Transform Root,LeftLeg,RightLeg,LeftArm,RightArm;
            internal CharacterController Body;
            internal float AttackAt,RouteAt,Phase;
            internal Vector3 Waypoint;
        }

        internal Scp1499Tower(SectorGame game,IndustrialArt art,Transform root,string key,int seed)
        {
            this.game=game;this.art=art;this.root=root;this.key=key;
            int[] pool={0,1,2,3,4};var rng=new System.Random(seed);
            for(int i=0;i<3;i++){int j=rng.Next(i,pool.Length);int swap=pool[i];pool[i]=pool[j];pool[j]=swap;sequence[i]=pool[i];}
            black=art.Paint("#15191A",.82f,0,Stock.Masonry);
            steel=art.Paint("#292F2C",.65f,0,Stock.Steel);
            trim=art.Paint("#665A42",.70f,0,Stock.Steel);
            mark=art.Paint("#B0A77D",.5f,0,Stock.Enamel);
            jade=art.Paint("#537F61",.25f,0,Stock.Enamel);
            Build();
        }
        internal void Begin(){entered=Time.time;launched=false;}
        internal float Elapsed=>Mathf.Max(0,Time.time-entered);
        internal int ReadCount=>(readMask&1)+((readMask>>1)&1)+((readMask>>2)&1);
        internal int FloorOf(Vector3 world)=>Mathf.Clamp(Mathf.RoundToInt(root.InverseTransformPoint(world).y/FloorHeight),0,Floors-1);
        internal static float PursuitFactor(bool stairs,bool puzzle)=>puzzle?.25f:stairs?.5f:1f;
        internal static bool AttackReady(float elapsed)=>elapsed>=EarliestAttack;
        internal bool LayoutConnected()
        {
            if(nodes.Count<30||clueUses.Length!=3||buttonUses.Length!=5||!rewardUse||
                sequence[0]==sequence[1]||sequence[0]==sequence[2]||sequence[1]==sequence[2])return false;
            foreach(var c in clueUses)if(!c)return false;
            foreach(var c in buttonUses)if(!c)return false;
            var pending=new Queue<int>();var visited=new bool[nodes.Count];pending.Enqueue(0);visited[0]=true;
            int count=0;while(pending.Count>0){int i=pending.Dequeue();count++;
                foreach(int n in nodes[i].Links)if(!visited[n]){visited[n]=true;pending.Enqueue(n);}}
            return count==nodes.Count;
        }
        internal float RemainingPuzzleSlow=>Mathf.Max(0,slowBudget);
        internal bool PuzzleSlow=>!solved && slowBudget>0 && Time.time<slowUntil &&
            TopReach(game.PlayerPosition);
        internal string ClueText
        {
            get {
                string r="";
                for(int i=0;i<3;i++)r+=(i>0?" · ":"")+((readMask&(1<<i))!=0?Names[sequence[i]]:"?");
                return r;
            }
        }
        internal string PuzzleText=>solved?"СЕЙФ ОТКРЫТ":"КОД "+step+"/3";
        // Exact interaction handles for the existing automated Unity QA fixture.
        internal Interaction ProofClue(int i)=>i>=0&&i<clueUses.Length?clueUses[i]:null;
        internal Interaction ProofCorrectButton(int i)=>i>=0&&i<sequence.Length?buttonUses[sequence[i]]:null;
        internal Interaction ProofReward=>rewardUse;
        internal bool PuzzleSolved=>solved;

        bool TopReach(Vector3 p)
        {
            var a=root.InverseTransformPoint(p);
            return Mathf.Abs(a.y-(Floors-1)*FloorHeight)<.85f &&
                Mathf.Abs(a.x-2.75f)<2.25f && Mathf.Abs(a.z-9.5f)<3.1f;
        }
        int AddNode(Vector3 p)
        {nodes.Add(new Node{P=root.TransformPoint(p)});return nodes.Count-1;}
        void Link(int a,int b)
        {nodes[a].Links.Add(b);nodes[b].Links.Add(a);}
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        GameObject Box(string name,Vector3 centre,Vector3 size,Material m,bool solid=true)
            => art.Box(root,name,centre,size,m,solid);
        void Build()
        {
            Box("Серый горизонт",P(0,-.18f,0),P(39,.36f,39),art.Paint("#535A56",.91f,0,Stock.Masonry));
            // Tall physical boundaries, no walkable holes beyond the alternate space.
            foreach(int s in new[]{-1,1})
            {
                Box("Граница пространства",P(s*19.5f,11.5f,0),P(.6f,23,39),black);
                Box("Граница пространства",P(0,11.5f,s*19.5f),P(39,23,.6f),black);
                for(int i=0;i<4;i++)Box("Дальний силуэт",P(s*18.8f,4+i,(-12+i*8)),P(.7f,8+2*i,1.15f),steel,false);
            }

            // Six floors: two alternating stair lanes. Each ramp is a collision-tested slope
            // with visible non-colliding treads. Floor plates never cover the stair openings.
            const float a=-3.45f,b=-.75f,walk=2.5f,front=4.70f,back=14.25f;
            const float low=5.55f,high=13.40f;
            var ends=new int[Floors,2,3];
            float[] lanes={a,b,walk};
            for(int f=0;f<Floors;f++)
            {
                float y=f*FloorHeight;
                Box("Этаж "+(f+1)+" · настил",P(2.77f,y-.12f,9.44f),P(4.12f,.24f,9.8f),steel);
                Box("Передняя площадка",P(0,y-.12f,4.71f),P(10,.24f,1.70f),steel);
                Box("Задняя площадка",P(0,y-.12f,14.28f),P(10,.24f,1.76f),steel);
                // Guardrails keep players on the route and leave both stair landings open.
                Box("Ограждение шахты",P(.67f,y+.48f,9.48f),P(.12f,.96f,7.60f),trim);
                // Leave the last stair opening clear too: an overhead full-width slab
                // would obstruct the final ascent. The top puzzle is on the right platform.
                for(int side=0;side<2;side++)
                {
                    float z=side==0?front:back;
                    for(int lane=0;lane<3;lane++)
                    {
                        ends[f,side,lane]=AddNode(P(lanes[lane],y+.04f,z));
                        launchNodes.Add(ends[f,side,lane]);
                        if(lane>0)Link(ends[f,side,lane-1],ends[f,side,lane]);
                    }
                }
                int centre=AddNode(P(walk,y+.04f,9.45f));launchNodes.Add(centre);
                Link(ends[f,0,2],centre);Link(centre,ends[f,1,2]);
                // Low-cost industrial levels with vertical columns and openings.
                foreach(int side in new[]{-1,1})
                {
                    Box("Наружная стена",P(side*5.18f,y+1.60f,9.43f),P(.36f,3.20f,11.30f),black);
                    Box("Ребро башни",P(side*4.91f,y+1.60f,9.45f),P(.30f,3.20f,.45f),trim);
                }
                Box("Задняя стена",P(0,y+1.60f,15.06f),P(10.45f,3.20f,.35f),black);
                if(f==0)
                {
                    Box("Вход · левая стена",P(-3.37f,1.60f,3.84f),P(3.63f,3.20f,.35f),black);
                    Box("Вход · правая стена",P(3.37f,1.60f,3.84f),P(3.63f,3.20f,.35f),black);
                    Box("Вход · перемычка",P(0,2.82f,3.84f),P(3.1f,.76f,.35f),trim);
                }
                else Box("Фасад",P(0,y+1.60f,3.84f),P(10.45f,3.20f,.35f),black);
                var plate=IndustrialArt.Group(root,"Отметка этажа",P(3.95f,y+.77f,14.80f));
                IndustrialArt.Sign(plate,"ЭТАЖ "+(f+1),P(0,.18f,-.08f),.115f,new Color(.75f,.70f,.55f));
                var glow=art.Lamp(root,P(2.7f,y+2.70f,9.4f),new Color(.65f,.72f,.64f),8,1.3f);
                // Local independent dim lamps keep route cues legible through power events.
                glow.shadows=LightShadows.None;
            }
            Box("Крыша чёрной башни",P(0,Floors*FloorHeight-.1f,9.45f),P(10.66f,.25f,11.55f),black);

            for(int f=0;f<Floors-1;f++)
            {
                int lane=f%2,fromSide=f%2,toSide=1-fromSide;
                float x=lanes[lane],y=f*FloorHeight;
                Vector3 p0=P(x,y,fromSide==0?low:high),p1=P(x,y+FloorHeight,toSide==0?low:high);
                Vector3 dv=p1-p0;
                var ramp=Box("Лестничный марш "+(f+1),(p0+p1)*.5f,P(2.25f,.22f,dv.magnitude),steel);
                var rot=Quaternion.LookRotation(dv.normalized,Vector3.up);ramp.transform.localRotation=rot;
                ramp.transform.localPosition-=rot*Vector3.up*.11f;
                for(int i=0;i<16;i++)
                {
                    float t=(i+.5f)/16f;
                    Box("Ступень",Vector3.Lerp(p0,p1,t)+Vector3.up*.035f,P(2.22f,.065f,.48f),i%4==0?trim:steel,false);
                }
                int previous=ends[f,fromSide,lane];
                for(int i=0;i<=4;i++)
                {int n=AddNode(Vector3.Lerp(p0,p1,i/4f)+Vector3.up*.04f);Link(previous,n);previous=n;launchNodes.Add(n);}
                Link(previous,ends[f+1,toSide,lane]);
            }
            // Open-ground route and paths around the tower, not through it.
            int e=AddNode(P(0,.04f,1.9f));Link(e,ends[0,0,1]);launchNodes.Add(e);
            int[] around=new int[6];
            Vector3[] coords={P(-10,.04f,1),P(-10,.04f,9),P(-10,.04f,17),P(10,.04f,17),P(10,.04f,9),P(10,.04f,1)};
            for(int i=0;i<coords.Length;i++){around[i]=AddNode(coords[i]);launchNodes.Add(around[i]);if(i>0)Link(around[i-1],around[i]);}
            Link(e,around[0]);Link(e,around[5]);

            BuildClue(0,1);BuildClue(1,2);BuildClue(2,4);
            var panel=IndustrialArt.Group(root,"1499 | панель символов",P(2.77f,(Floors-1)*FloorHeight,10.1f));
            art.Box(panel,"Панель башни",P(0,1.15f,0),P(3.70f,.82f,.14f),black);
            IndustrialArt.Sign(panel,"КОД · 3 ЗНАКА",P(0,1.55f,-.10f),.13f,new Color(.80f,.75f,.58f));
            for(int i=0;i<Names.Length;i++)
            {
                var button=IndustrialArt.Group(panel,Names[i],P((i-2)*.68f,1.12f,-.12f));
                art.Box(button,"Клавиша",Vector3.zero,P(.55f,.48f,.13f),jade);
                IndustrialArt.Sign(button,Marks[i],P(0,0,-.085f),.16f,Color.white);
                buttonUses[i]=game.Attach(button,P(0,0,-.09f),"Знак: "+Names[i],ActionKind.Exhibit,key+"/cipher/"+i,"1499",variant:160+i);
                var trigger=buttonUses[i].GetComponent<SphereCollider>();if(trigger)trigger.radius=.27f;
            }
            var stand=IndustrialArt.Group(root,"1499 | сейф",P(3.65f,(Floors-1)*FloorHeight,12.10f));
            art.Box(stand,"Сейф башни",P(0,.49f,0),P(.84f,.97f,.69f),black,false);
            art.Box(stand,"Рамка сейфа",P(0,.56f,-.36f),P(.72f,.53f,.05f),trim,false);
            IndustrialArt.Sign(stand,"SCP-714",P(0,.61f,-.40f),.095f,new Color(.75f,.84f,.68f));
            var gem=IndustrialArt.Group(stand,"Нефритовое кольцо",P(0,1.05f,-.06f));Scp714Art.Build(art,gem);
            gem.localScale=Vector3.one*.48f;reward=gem.gameObject;reward.SetActive(false);
            rewardUse=game.Attach(stand,P(0,.85f,-.38f),"Сейф закрыт · код из трёх знаков",ActionKind.Exhibit,key+"/reward","1499",variant:170);

            // Entry marker remains, and the original vitals menu can remove the mask anywhere.
            var marker=IndustrialArt.Group(root,"1499 | возврат",P(1.80f,0,1.05f));
            art.Box(marker,"Возвратный ориентир",P(0,.52f,0),P(.55f,1.04f,.55f),trim,false);
            IndustrialArt.Sign(marker,"СНЯТЬ SCP-1499",P(0,.93f,-.32f),.083f,Color.white);
            game.Attach(marker,P(0,.97f,-.34f),"Снять SCP-1499",ActionKind.Exhibit,key+"/return","1499",variant:95);
            var lamp=art.Lamp(root,P(0,3.6f,1.5f),new Color(.64f,.72f,.78f),12,2.2f);lamp.shadows=LightShadows.None;
        }
        void BuildClue(int clue,int floor)
        {
            float y=floor*FloorHeight,z=floor%2==1?13.15f:5.65f;
            var plaque=IndustrialArt.Group(root,"Символ "+(clue+1),P(3.75f,y,z));
            if(floor%2==1)plaque.localRotation=Quaternion.Euler(0,180,0);
            art.Box(plaque,"Чёрная табличка",P(0,1.16f,0),P(.76f,.83f,.15f),black);
            art.Box(plaque,"Рамка",P(0,1.16f,-.09f),P(.64f,.67f,.045f),trim);
            IndustrialArt.Sign(plaque,Marks[sequence[clue]],P(0,1.18f,-.125f),.24f,new Color(.90f,.82f,.55f));
            clueUses[clue]=game.Attach(plaque,P(0,1.16f,-.16f),"Изучить символ "+(clue+1),ActionKind.Exhibit,key+"/clue/"+clue,"1499",variant:150+clue);
        }
        internal bool Interact(Interaction item)
        {
            if(!item||Vector3.Distance(game.EyePosition,item.transform.position)>3.4f)return false;
            for(int i=0;i<3;i++)if(item==clueUses[i])
            {
                readMask|=1<<i;game.Notice("ЗНАК "+(i+1)+" · "+Names[sequence[i]]);
                return true;
            }
            for(int i=0;i<5;i++)if(item==buttonUses[i])
            {
                if(!TopReach(game.PlayerPosition)){game.Notice("Подойдите к панели");return true;}
                if(solved){game.Notice("Сейф уже открыт");return true;}
                if(readMask!=7){game.Notice("Изучите три символа на этажах 2, 3 и 5");return true;}
                if(slowBudget>0)slowUntil=Time.time+1.6f; // finite shared budget: spam never replenishes it.
                if(i!=sequence[step]){step=0;game.Notice("Ошибка · последовательность сброшена");return true;}
                if(++step==3)
                {
                    solved=true;slowUntil=0;
                    bool claimed=game.Scp1499RewardClaimed;reward.SetActive(!claimed);
                    rewardUse.Label=claimed?"Сейф уже пуст":"Забрать SCP-714";
                    game.Notice(claimed?"Сейф открыт · награда уже забрана":"Сейф открыт · SCP-714");
                }
                else game.Notice("Код: "+step+"/3");
                return true;
            }
            if(item==rewardUse)
            {
                if(!solved){game.Notice("Сейф закрыт");return true;}
                if(game.Scp1499RewardClaimed){game.Notice("Награда уже забрана в этом мире");return true;}
                if(game.Claim1499Ring()){reward.SetActive(false);rewardUse.Label="Сейф уже пуст";}
                return true;
            }
            return false;
        }
        bool Clear(Vector3 from,Vector3 to)
            =>!Physics.Linecast(from+Vector3.up*.80f,to+Vector3.up*.80f,1<<8,QueryTriggerInteraction.Ignore);
        bool IsStair(Vector3 world)
        {
            var p=root.InverseTransformPoint(world);
            for(int f=0;f<Floors-1;f++)
            {
                float x=f%2==0?-3.45f:-.75f;
                if(Mathf.Abs(p.x-x)>1.15f)continue;
                float t=f%2==0?(p.z-5.55f)/(13.40f-5.55f):(13.40f-p.z)/(13.40f-5.55f);
                if(t>.035f&&t<.965f&&Mathf.Abs(p.y-(f+t)*FloorHeight)<.8f)return true;
            }
            return false;
        }
        int NearestNode(Vector3 at)
        {
            float best=float.PositiveInfinity;int found=-1;
            // Visible candidates prevent shortcuts through tower walls/rails/floors.
            for(int i=0;i<nodes.Count;i++)
            {
                var delta=nodes[i].P-at;
                if(Mathf.Abs(delta.y)>1.2f)continue;
                float d=delta.sqrMagnitude;if(d>=best||!Clear(at,nodes[i].P))continue;
                found=i;best=d;
            }
            if(found>=0)return found;
            for(int i=0;i<nodes.Count;i++){float d=(nodes[i].P-at).sqrMagnitude;if(d<best){best=d;found=i;}}
            return found;
        }
        Vector3 NextWaypoint(Vector3 actor,Vector3 player)
        {
            if(Mathf.Abs(actor.y-player.y)<.65f&&Clear(actor,player))return player;
            int start=NearestNode(actor),goal=NearestNode(player),count=nodes.Count;
            if(start<0||goal<0)return actor;
            if((nodes[start].P-actor).sqrMagnitude>.30f*.30f&&!Clear(actor,nodes[start].P))return actor;
            if(start==goal)
            {
                if(Clear(actor,player)&&Mathf.Abs(actor.y-player.y)<1.1f)return player;
                return nodes[start].P;
            }
            // Dijkstra on small static physical route: no jumping through upper floors.
            var dist=new float[count];var previous=new int[count];var done=new bool[count];
            for(int i=0;i<count;i++){dist[i]=float.PositiveInfinity;previous[i]=-1;}
            dist[start]=0;
            for(int pass=0;pass<count;pass++)
            {
                int best=-1;float d=float.PositiveInfinity;
                for(int i=0;i<count;i++)if(!done[i]&&dist[i]<d){d=dist[i];best=i;}
                if(best<0||best==goal)break;done[best]=true;
                foreach(int k in nodes[best].Links)
                {
                    float next=d+Vector3.Distance(nodes[best].P,nodes[k].P);
                    if(next<dist[k]){dist[k]=next;previous[k]=best;}
                }
            }
            if(previous[goal]<0)return nodes[start].P;
            int step=goal;while(previous[step]>=0&&previous[step]!=start)step=previous[step];
            // First reach the actual visible route if actor is far from the selected node.
            if((nodes[start].P-actor).sqrMagnitude>1.1f*1.1f)return nodes[start].P;
            return nodes[step].P;
        }
        bool SpawnFree(Vector3 p)
        {
            if(!Physics.Raycast(p+Vector3.up*.45f,Vector3.down,out var floor,1.05f,1<<8,QueryTriggerInteraction.Ignore))return false;
            if(floor.normal.y<.80f)return false;
            return !Physics.CheckCapsule(p+Vector3.up*.35f,p+Vector3.up*1.55f,.27f,1<<8,QueryTriggerInteraction.Ignore);
        }
        void Launch(Vector3 player)
        {
            launched=true;
            // First candidate 4–8 m away on the same reachable surface. At sprint speed a
            // stationary player can be reached by the eight-second attack gate.
            var candidates=new List<Vector3>();
            var local=root.InverseTransformPoint(player);
            if(local.y<.8f)
            {
                for(int i=0;i<8;i++)
                {
                    var d=Quaternion.Euler(0,45*i,0)*Vector3.forward;
                    var p=player+d*6.0f;p.y=root.position.y+.08f;
                    var q=root.InverseTransformPoint(p);
                    if(Mathf.Abs(q.x)<18&&Mathf.Abs(q.z)<18&&Clear(p,player))candidates.Add(p);
                }
            }
            foreach(int n in launchNodes)candidates.Add(nodes[n].P);
            candidates.Sort((a,b)=>Rank(a,player).CompareTo(Rank(b,player)));
            foreach(var p in candidates)
            {
                if(actors.Count>=2)break;
                float d=Vector3.Distance(p,player);if(d<2.5f||!SpawnFree(p))continue;
                bool distinct=true;foreach(var c in actors)if((c.Root.position-p).sqrMagnitude<4f)distinct=false;
                if(distinct)actors.Add(MakeChaser(p));
            }
        }
        float Rank(Vector3 p,Vector3 player)
        {
            float d=Vector3.Distance(p,player);
            return Mathf.Abs(d-6f)+Mathf.Abs(p.y-player.y)*3+(Clear(p,player)?0:10)+(d<2.5f?100:0);
        }
        Chaser MakeChaser(Vector3 p)
        {
            var holder=IndustrialArt.Group(root,"SCP-1499-1 · тень",root.InverseTransformPoint(p));
            var c=new Chaser{Root=holder,AttackAt=entered+EarliestAttack,RouteAt=0,Waypoint=p};
            // Silhouette with layered face markings and animated limbs; no borrowed character art.
            art.Box(holder,"Плащ",P(0,.99f,0),P(.51f,.79f,.32f),black);
            art.Round(holder,P(0,1.60f,.035f),P(.36f,.43f,.34f),steel);
            for(int i=0;i<3;i++)
                art.Box(holder,"Глаз",P((i-1)*.089f,1.64f+(i%2)*.09f,.207f),P(.050f,.035f,.017f),mark);
            art.Box(holder,"Рот",P(0,1.50f,.216f),P(.19f,.062f,.017f),black);
            Transform Limb(string n,Vector3 at,Vector3 size)
            {
                var limb=IndustrialArt.Group(holder,n,at);
                art.Box(limb,n,-Vector3.up*size.y*.5f,size,black);
                return limb;
            }
            c.LeftLeg=Limb("Левая нога",P(-.125f,.73f,0),P(.20f,.70f,.22f));
            c.RightLeg=Limb("Правая нога",P(.125f,.73f,0),P(.20f,.70f,.22f));
            c.LeftArm=Limb("Левая рука",P(-.34f,1.30f,0),P(.16f,.69f,.18f));
            c.RightArm=Limb("Правая рука",P(.34f,1.30f,0),P(.16f,.69f,.18f));
            c.Body=holder.gameObject.AddComponent<CharacterController>();c.Body.radius=.27f;c.Body.height=1.84f;
            c.Body.center=Vector3.up*.92f;c.Body.stepOffset=.31f;c.Body.slopeLimit=48;
            return c;
        }
        internal void Tick(float dt)
        {
            if(!(dt>0))return;
            if(PuzzleSlow)slowBudget=Mathf.Max(0,slowBudget-Time.deltaTime);
            if(Elapsed<SafeSeconds)return;
            if(!launched)Launch(game.PlayerPosition);
            // A failed spawn (e.g. exact overlap during a jump) is retried; no random spawn chance.
            if(actors.Count==0){launched=false;return;}
            float sprint=game.Scp1499SprintSpeed;
            Vector3 player=game.PlayerPosition;
            foreach(var c in actors)
            {
                if(!c.Root||!c.Body||!c.Body.enabled)continue;
                var at=c.Root.position;float distance=Vector3.Distance(at,player);
                if(Time.time>=c.RouteAt)
                {c.RouteAt=Time.time+.16f;c.Waypoint=NextWaypoint(at,player);}
                var delta=c.Waypoint-at;delta.y=0;
                float speed=sprint*PursuitFactor(IsStair(at),PuzzleSlow);
                if(distance<1.25f&&Clear(at,player)&&Mathf.Abs(at.y-player.y)<.85f)speed=0;
                var direction=delta.sqrMagnitude>.025f?delta.normalized:Vector3.zero;
                if(direction!=Vector3.zero)c.Root.rotation=Quaternion.RotateTowards(c.Root.rotation,Quaternion.LookRotation(direction),dt*650);
                float move=Mathf.Min(delta.magnitude,speed*dt);
                c.Body.Move(direction*move+Vector3.down*(2.2f*dt));
                c.Phase+=move*5.5f;float swing=Mathf.Sin(c.Phase)*(move>.001f?29:0);
                c.LeftLeg.localRotation=Quaternion.Euler(swing,0,0);c.RightLeg.localRotation=Quaternion.Euler(-swing,0,0);
                c.LeftArm.localRotation=Quaternion.Euler(-swing*.75f,0,0);c.RightArm.localRotation=Quaternion.Euler(swing*.75f,0,0);
                at=c.Root.position;distance=Vector3.Distance(at,player);
                if(AttackReady(Elapsed)&&Time.time>=c.AttackAt&&distance<1.48f&&Mathf.Abs(at.y-player.y)<.85f&&Clear(at,player)&&game.Scp1499CanAttack)
                {
                    c.AttackAt=Time.time+1.35f;game.CreatureAttack("1499",25,at);
                }
            }
        }
    }

    internal sealed partial class Interior
    {
        internal Scp1499Tower Tower1499{get;private set;}
        void Build1499Tower()=>Tower1499=new Scp1499Tower(game,art,root,key,interiorSeed);
    }

    internal sealed partial class SectorGame
    {
        bool In1499=>started&&wearing1499&&location==Location.Anomaly1499&&interior?.Tower1499!=null;
        internal bool Scp1499RewardClaimed=>state?.scpInteractive?.ring714Claimed==true;
        internal bool Scp1499CanAttack=>In1499&&!Hidden&&!creativeMode&&!noclipActive&&!Frozen&&health>0;
        // Use actual sprint speed before ring/crouch and without modifying player's base statistics.
        internal float Scp1499SprintSpeed=>Mathf.Max(1.5f,FootMoveSpeed(true)/(crouched?.53f:1f));
        void Begin1499Session(){if(In1499)interior.Tower1499.Begin();}
        void Reset1499Session(){wearing1499=false;}
        void Tick1499Session(float dt)
        {
            if(In1499&&!Frozen&&health>0)interior.Tower1499.Tick(dt);
        }
        bool Try1499TowerInteraction(Interaction item)
        {
            if(!In1499||item.Code!="1499"||item.Variant<150||item.Variant>170)return false;
            // These exact interactions belong only to this generated tower.
            if(noclipActive){Notice("Покиньте режим полёта для решения кода");return true;}
            interior.Tower1499.Interact(item);return true;
        }
        void Draw1499Hud(float left,float top)
        {
            if(!In1499)return;
            var tower=interior.Tower1499;
            float x=left+22,y=top+166,w=280;
            Fill(new Rect(x,y,w,87),new Color(.038f,.044f,.040f,.94f));
            Fill(new Rect(x,y,4,87),Signal);
            Label(x+12,y+2,w-18,22,"SCP-1499 / ЧЁРНАЯ БАШНЯ",visorText,Signal);
            string state=tower.Elapsed<Scp1499Tower.SafeSeconds?"ТИШИНА · "+Mathf.Max(0,Scp1499Tower.SafeSeconds-tower.Elapsed).ToString("0.0")+" с":
                tower.Elapsed<Scp1499Tower.EarliestAttack?"ДВИЖЕНИЕ В ТЕНИ":"SCP-1499-1 · ПРЕСЛЕДОВАНИЕ";
            Label(x+12,y+25,w-20,19,state,small,Signal);
            Label(x+12,y+44,w-20,19,"Этаж "+(tower.FloorOf(PlayerPosition)+1)+" / 6 · "+tower.ClueText,small,Moss);
            Label(x+12,y+64,w-20,19,tower.PuzzleText+" · запас замедления "+tower.RemainingPuzzleSlow.ToString("0.0")+" с",small,Moss);
        }
    }
}
