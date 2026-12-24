using UnityEngine;

namespace Sector17
{
    internal sealed partial class Creature : MonoBehaviour
    {
        internal string Code { get; private set; }
        internal Vector3 Eyes => rig096&&rig096.Eyes?rig096.Eyes.position:Stage5==Stage5Kind.Reptile?Stage5ViewCentre(this):transform.position + Vector3.up * (height * .84f);
        internal Vector3 Face => rig096&&rig096.Face?rig096.Face.position:transform.position + Vector3.up * (height * .925f) + transform.forward * .15f;
        internal bool FaceVisible(SectorGame game) => Code=="096"?game.Direct096Face(this):game.CanSee(Face,.985f) &&
            Vector3.Dot(transform.forward, (game.EyePosition-Face).normalized) > .27f;
        internal Vector3 Home { get; private set; }
        internal Vector3 Position => transform.position;
        internal bool TestSpawn;
        float stun,hitPoints;
        internal float Stun {get=>stun;set=>stun=Code=="096"?0:Stage5==Stage5Kind.Reptile?Mathf.Clamp(value,0,.24f):value;}
        internal float HitPoints {get=>hitPoints;set{if(Code=="682"&&maxHealth>0&&value<hitPoints){Stage5ReceiveDamage(hitPoints-value,Stage5Damage.Generic);return;}if(Code!="096"||value>=hitPoints)hitPoints=value;}}
        internal SpecimenProfile Profile { get; private set; }
        bool phaseHidden;
        float maxHealth, specialAt;
        CharacterController body;
        Transform shell;
        internal SCPVisualActor RosterVisual { get; private set; }
        Transform[] limbs;
        bool roster178Concealed;
        float height, windup = -1, stepTime, attackTimer, walkClock, routeAt;
        Vector3 route;
        float vertical;
        bool observed;
        Vector3 recoil;
        internal float RetreatUntil;

        internal void Knockback(Vector3 origin)
        {
            if(Code=="096"||Code=="682")return;
            Vector3 impulse = Position-origin;
            impulse.y=0;
            recoil = impulse.normalized*7;
        }

        internal static Creature Create(IndustrialArt art, Transform parent, Vector3 position, string code, SpecimenProfile profile = null)
        {
            var node = IndustrialArt.Group(parent, "SCP-" + code, position + Vector3.up * .03f);
            var entity = node.gameObject.AddComponent<Creature>();
            if(code=="017"&&profile==null)profile=SectorGame.Shadow017Profile;
            entity.Code = code;
            entity.Profile = profile;
            entity.Home = node.position;
            entity.height = code == "096" ? Shy096Rig.StandingHeight : code == "173" ? 1.74f : code == "243" ? .69f : 2.05f;
            entity.HitPoints = code == "173" || code == "096" ? 175 : 65;
            if (profile != null && code!="096")
            {
                entity.height = Mathf.Clamp(profile.height, .4f, 2.71f);
                entity.HitPoints = Mathf.Clamp(profile.health, 7, 620);
            }
            if(profile==null&&entity.Stage5==Stage5Kind.Reptile)entity.HitPoints=500;
            else if(profile==null&&(entity.Stage5==Stage5Kind.Builder||entity.Stage5==Stage5Kind.Replica))entity.HitPoints=40;
            if(code=="939")
            {
                entity.height=Scp939Config.BodyHeight;
                entity.HitPoints=Scp939Config.Health;
            }
            entity.maxHealth = entity.HitPoints;
            entity.body = node.gameObject.AddComponent<CharacterController>();
            entity.body.height = entity.height;
            entity.body.radius = code=="939" ? Scp939Config.BodyRadius : code=="096" ? Shy096Rig.BodyRadius : Mathf.Min(entity.height * .44f, profile == null ? .31f : Mathf.Clamp(profile.width * .45f, .14f, .48f));
            entity.body.center = Vector3.up * (entity.height * .5f);
            entity.body.skinWidth=Mathf.Min(.035f,entity.body.radius*.12f);
            entity.body.slopeLimit = 51;
            entity.body.stepOffset = Mathf.Min(entity.height * .39f, .27f);
            entity.body.minMoveDistance = 0;
            entity.Stage5SetUp();
            entity.RosterNextSetUpBody();
            entity.RosterSafeSetUpBody();
            if(code=="939")entity.scp939=new Scp939Agent(entity);
            entity.shell = IndustrialArt.Group(node, "Каркас", Vector3.zero);
            if(code=="096")entity.BuildShy096();
            else if ((entity.RosterVisual=SCPVisualRegistry.Attach(SCPVisualRegistry.VisualCode(code,profile?.key),entity.shell,entity.height))!=null)
                entity.limbs=System.Array.Empty<Transform>();
            else if(code=="939"){entity.Build939(art);entity.shell.localScale=Vector3.one*(entity.height/1.4f);}
            else if (profile == null || profile.form == "walker" || profile.form == "armour") entity.Draw(art);
            else entity.DrawSpecimen(art);
            entity.RosterNextSetUpVisual();
            return entity;
        }

        void Draw(IndustrialArt art)
        {
            bool echo = Code == "096", statue = Code == "173", employee = Code == "3008-2", doctor = Code == "049";
            Material skin = art.Paint(echo ? "#ABA798" : statue ? "#9A947E" : employee ? "#826D52" :
                Code=="106" || Code=="280" ? "#302C2A" : Code=="811" ? "#577265" : "#6F7562", .58f,0,statue?Stock.Masonry:Stock.Hide);
            Material suit = echo || statue ? skin : art.Paint(employee ? "#414D72" : doctor ? "#353435" : "#262B2A", .7f,0,Stock.Canvas);
            if (Profile != null && !echo && !statue && !doctor) suit = Coat(art);
            if (Profile?.form=="armour") suit=art.Paint("#293136",.73f);
            if (Code=="811") suit=skin;
            if (Code=="106" || Code=="280" || Code=="2521") suit=art.Paint("#231F1E");
            if (Code=="008") suit=art.Paint("#BF502F",.66f,0,Stock.Canvas);
            Material light = Code == "280" || Code=="106" || Code=="966" ? art.White : statue ? art.Red : art.Rubber;
            float w = echo ? .405f : statue ? .7f : Code=="1000"? .97f : Mathf.Clamp(height*.288f,.21f,.55f);
            float h = height;
            if (Code == "243")
            {
                for (int i = 0; i < 6; i++)
                    art.Facet(shell, "Ячейка", new Vector3(Mathf.Sin(i) * .28f, .35f + .2f * Mathf.Cos(i), Mathf.Cos(i) * .23f),
                        new Vector3(.21f, .31f, .22f), i % 2 == 0 ? art.Amber : art.Beam);
                limbs = new Transform[0];
                return;
            }

            art.Facet(shell, "Грудная клетка", new Vector3(0, .69f * h, 0),
                new Vector3(w, h * (doctor ? .46f : .273f), .34f), suit, profile:art.Chest);
            art.Facet(shell, "Талия", new Vector3(0, .546f * h, 0),
                new Vector3(w*(echo?.52f:.81f), h*.187f, .29f), suit);
            art.Facet(shell, "Таз", new Vector3(0, .461f * h, 0),
                new Vector3(w*.93f, h*.129f, .32f), suit);
            art.Pipe(shell,new Vector3(0,.744f*h,-.035f),new Vector3(0,.904f*h,.009f),.177f,skin);
            art.Round(shell, new Vector3(0, .91f * h, .015f),
                new Vector3(echo ? .32f : .39f, h * .18f, .33f), doctor ? art.Concrete : skin);
            if (statue)
            {
                art.Facet(shell, "Балласт", Vector3.up * (h * .53f), new Vector3(.84f, .74f, .58f), skin);
                art.Box(shell, "Смотровая щель", new Vector3(0,h * .926f,.163f), new Vector3(.367f,.117f,.083f),art.Beam);
                art.Round(shell,new Vector3(0,h * .926f,.217f),Vector3.one * .105f,art.Red);
                for (int i = 0; i < 3; i++)
                    art.Pipe(shell, new Vector3(-.25f,.98f + .12f*i,.18f), new Vector3(.264f,1.14f + .12f*i,.18f),.061f,art.Beam);
            }
            if (Profile != null && Profile.form == "armour")
            {
                art.Round(shell, new Vector3(0,h * .95f,0), new Vector3(.50f,.32f,.48f),art.Rubber);
                art.Box(shell, "Забрало", new Vector3(0,h * .91f,.211f), new Vector3(.31f,.057f,.055f),art.Red);
                art.Box(shell, "Бронеплита", new Vector3(0,h * .655f,.19f), new Vector3(.45f,.40f,.13f),art.Metal);
            }
            if (Code == "280")
                for (int i = -2; i <= 2; i++)
                    art.Cone(shell,new Vector3(i*.104f,.51f,0),new Vector3(.21f,1.14f,.22f),art.Rubber)
                        .localRotation = Quaternion.Euler(180,0,i*6);
            if (doctor)
            {
                art.Facet(shell, "Клюв", new Vector3(0, .87f * h, .234f), new Vector3(.24f, .20f, .37f), art.Concrete)
                    .transform.localRotation = Quaternion.Euler(23, 0, 0);
                art.Facet(shell, "Головной убор", new Vector3(0, .98f * h, -.02f), new Vector3(.59f, .16f, .48f), suit);
            }
            if (!employee && !statue && Code!="008" && Profile?.form!="armour")
                for (int side = -1; side <= 1; side += 2)
                    art.Facet(shell, "Глаз", new Vector3(side * .078f, .926f * h, .162f),
                        new Vector3(doctor?.098f:.067f, doctor?.089f:.061f, .045f), light);
            DressWalker(art,skin,h,w);
            if (Code=="008") PressureSuit(art,h,w,suit);
            if (Profile?.form=="armour") Reinforce(art,h,w);
            if (employee)
            {
                art.Box(shell, "Светоотражающий жилет", new Vector3(0, .64f * h, .19f),
                    new Vector3(.39f, .11f, .025f), art.Amber);
                art.Box(shell, "Бирка", new Vector3(.14f, .74f * h, .19f), new Vector3(.11f, .088f, .035f), art.White);
            }

            limbs = new Transform[4];
            for (int index = 0; index < limbs.Length; index++)
            {
                int side = index % 2 == 0 ? -1 : 1;
                bool arm = index < 2;
                float limbLength = h * (arm ? echo ? .54f : Code=="966"?.42f : .323f : .431f);
                limbs[index] = IndustrialArt.Group(shell, arm ? "Плечо" : "Бедро",
                    new Vector3(side * w * (arm ? .59f : .24f), h * (arm ? .78f : .45f), 0));
                DrawLimb(index,art,limbLength,suit,skin);
            }
        }

        float unseen, gaze, fallen, life;
        internal bool Forgotten { get; private set; }
        internal bool Minion => life > 0;
        internal bool Companion => Code == "131" || Code == "529" || Code == "2295";
        bool Friendly => Minion || Companion || Stage5IsBuilder || (Profile != null && Profile.passive && HitPoints >= maxHealth);
        internal bool Treatable => gameObject.activeInHierarchy && !Minion &&
            (Companion ? HitPoints <= maxHealth * .25f : fallen > 0);

        internal bool Watching(SectorGame game)
        {
            if (Code=="939" || HitPoints <= 0 || !gameObject.activeInHierarchy || game.Hidden) return false;
            Vector3 offset = game.EyePosition - Eyes;
            return offset.sqrMagnitude <= 35 * 35 && Vector3.Dot(transform.forward, offset.normalized) > .5f &&
                !Physics.Linecast(Eyes, game.EyePosition, 1 << 8, QueryTriggerInteraction.Ignore);
        }

        internal void Stabilize()
        {
            scp939?.Reset();
            fallen = 0;
            if(restTarget){restTarget.gameObject.SetActive(false);Destroy(restTarget.gameObject);restTarget=null;}
            shell.localPosition=Vector3.zero;
            HitPoints = maxHealth;
            shell.localRotation = Quaternion.identity;
            if(RosterVisual)RosterVisual.Restore();
            shell.gameObject.SetActive(true);
            body.enabled = true;
        }

        internal void Raise()
        {
            if(Code=="096"||Code=="682")return;
            life = 30;
            HitPoints = maxHealth = 20;
        }

        void TickMinion(SectorGame game, Interior interior, float dt)
        {
            life -= dt;
            if (life <= 0 || HitPoints <= 0) { Destroy(gameObject); return; }
            Creature enemy = null;
            float best = 10;
            foreach (var other in interior.Creatures)
            {
                if (other == null || other.Friendly || other.HitPoints <= 0 || !other.gameObject.activeInHierarchy) continue;
                float distance = Vector3.Distance(Position,other.Position);
                if (distance >= best || !Interior.Clear(Position,other.Position)) continue;
                best = distance;
                enemy = other;
            }
            attackTimer -= dt;
            if (enemy != null && best < 1.5f && attackTimer <= 0)
            {
                if(RosterVisual)RosterVisual.Attack();
                enemy.HitPoints -= 7;
                attackTimer = 1.25f;
            }
            var goal = enemy != null ? enemy.Position : game.PlayerPosition;
            var heading = interior.Navigate(Position,goal) - Position;
            heading.y = 0;
            if (heading.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(heading);
            bool move = Vector3.Distance(Position,goal) > (enemy != null ? 1.2f : 2);
            if(RosterVisual)RosterVisual.Motion(move,move,false,3,Vector3.Distance(Position,game.PlayerPosition));
            body.Move(((move ? heading.normalized * 3 : Vector3.zero) + Vector3.down * 3) * dt);
        }

        internal void Tick(SectorGame game, Interior interior, bool night, float dt)
        {
            if (!gameObject.activeInHierarchy) return;
            if(Code=="096"){TickShy096(game,interior,dt);return;}
            if (Minion) { TickMinion(game,interior,dt); return; }
            if(Stage5==Stage5Kind.Reptile){TickStage5Boss(game,interior,dt);return;}
            if (fallen > 0)
            {
                fallen -= dt;
                if (fallen <= 0) Destroy(gameObject);
                return;
            }
            if (HitPoints <= 0)
            {
                scp939?.Reset();
                if(Code=="280")ShadowResetFade();
                if(Stage5==Stage5Kind.Replica&&!string.IsNullOrEmpty(Stage5ReplicaId))
                {
                    if(!TestSpawn)game.Stage5RecordBuilder(Stage5ReplicaId,true);
                    if(RosterVisual)RosterVisual.Fall();
                    FallenArrowSurface(false);
                    gameObject.SetActive(false);Destroy(gameObject);return;
                }
                if (Code=="049-2") game.Spatial("patient_end0",Position,.78f,15);
                if (!TestSpawn && (!game.CanRevive || !Companion))
                {
                    interior.ClearRoom(Home);
                    game.CreatureDown(this);
                }
                // Keep test remains under their root so despawn can remove them immediately.
                bool keepForRole=game.CanRevive || (TestSpawn && scp939!=null);
                if(RosterVisual)RosterVisual.Fall();
                FallenArrowSurface(keepForRole);
                if (keepForRole) { fallen=15; return; }
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            // 178-1 has no collision or attack while not admitted by the wearer's glasses.
            // Retain scanner behavior for 966 and the independent 096 special dispatch.
            if(Code=="178")
            {
                if(!game.Wearing178)
                {
                    if(body.enabled){body.enabled=false;roster178Concealed=true;}
                    if(shell.gameObject.activeSelf)shell.gameObject.SetActive(false);
                    phaseHidden=true;return;
                }
                if(roster178Concealed){body.enabled=true;roster178Concealed=false;}
                phaseHidden=false;
                if(!shell.gameObject.activeSelf)shell.gameObject.SetActive(true);
            }
            if(Stage5==Stage5Kind.Builder||Stage5==Stage5Kind.Replica){TickStage5Bear(game,interior,dt);return;}
            if(scp939!=null){scp939.Tick(game,interior,dt);return;}
            if(Code=="017"){Shadow017Tick(game,interior,dt);return;}
            if(Code=="280"){Shadow280Tick(game,interior,dt);return;}
            if(Code=="966"){TickSleep966(game,interior,dt);return;}
            if(Code=="529"){TickJosie(game,interior,dt);return;}
            if(Code=="2295"){TickKairos(game,interior,dt);return;}
            if(Code=="524"){TickWalter(game,interior,dt);return;}
            Stun = Mathf.Max(0, Stun - dt);
            attackTimer -= dt;
            var player = game.PlayerPosition;
            float distance = Vector3.Distance(player, Position);
            if (distance > 35) { gaze = 0; if (!game.Erasing && !InvestigatingVoice) { unseen = 0; return; } }

            bool statue = Code == "173", echo = Code == "096", employee = Code == "3008-2", shade = Code == "280";
            if (Profile != null) SpecimenEffects(game, distance, dt);
            bool visible = !phaseHidden && (statue?game.StatueObserved(this):game.CanSee(Eyes,echo?.986f:.66f));
            if(statue&&visible)recoil=Vector3.zero;
            if (visible && distance < 8 && !observed)
            {
                if (Profile != null) game.LogSpecimen(Profile);
                else game.Discover(Code);
                observed = true;
            }

            // 280 direct-light retreat/fade is handled by Shadow280Tick before the generic path.
            bool frozen = Stun > 0 || (statue && visible) || (Profile != null && Profile.speed <= 0);
            bool peaceful = (game.CanRevive && Companion) || (Profile != null && Profile.passive && HitPoints >= maxHealth);
            float acquire = Profile != null ? Mathf.Clamp(Profile.range, 5, 16) : shade ? 15 : Code == "049" && game.Infected ? 24 : 12;
            bool chasing = !game.Hidden && (echo ? windup == 0 : (employee ? night && distance < 20 :
                distance < acquire && !peaceful && (distance < 3.2f || Interior.Clear(Position,player) || game.Running)));
            if (Code == "049" && !game.Infected && HitPoints >= maxHealth) chasing = false;
            if(Code=="106"&&!peaceful&&!game.Hidden&&distance<14&&Mathf.Abs(player.y-Position.y)<1.4f)
                chasing=true;
            if (game.Repel(Position)) chasing = false;
            if (game.Erasing || Forgotten)
            {
                if (Watching(game)) { unseen = 0; Forgotten = false; }
                else if (!Forgotten && (unseen += dt) >= 2)
                {
                    Forgotten = true;
                    windup = -1;
                    routeAt = 0;
                }
                if (Forgotten) chasing = false;
            }
            else unseen = 0;
            if (game.CanEnrage && !Friendly && Watching(game) &&
                Vector3.Dot(transform.forward,(game.EyePosition-Eyes).normalized) > .92f)
            {
                gaze += dt;
                if (gaze >= 3) { game.Enrage(this); gaze = 0; }
            }
            else gaze = 0;
            bool follow = peaceful && (Code == "131" || Code == "529" || (Code == "2295" && game.Hurt)) && distance > 1.67f;
            // A heard voice is a temporary search clue, never an attack/visual lock on its speaker.
            bool investigate = !chasing && !follow && InvestigatingVoice && !Forgotten && !game.Repel(Position);
            var patient=Code=="049"&&!frozen?interior.RosterPatientFor(this):null;
            bool patientWorking=patient&&interior.StepRosterPatient(patient,this);
            if(patient){chasing=false;investigate=false;follow=false;}
            if(Code=="106"&&chasing&&!frozen)TryRoster106Phase(interior,player);
            Vector3 destination = patient ? patient.Position : chasing || follow ? player : investigate ? LastHeardVoice : Home + new Vector3(Mathf.Sin(Time.time * .24f + Home.z) * 1.6f, 0, Mathf.Cos(Time.time * .19f) * 1.4f);
            if (Time.time >= routeAt || (route - Position).sqrMagnitude < .24f)
            {
                route = interior.Navigate(Position, destination);
                routeAt = Time.time + .22f;
            }
            Vector3 heading = route - Position;
            heading.y = 0;
            bool moving = !frozen && !patientWorking && (chasing || !echo && !statue) && heading.sqrMagnitude > .32f;
            float speed = chasing ? echo ? 5.85f : statue ? 5.3f : shade ? 3.8f : 3.25f : .83f;
            if (Profile != null && chasing && !echo && !statue) speed = Mathf.Clamp(Profile.speed * 10, .45f, 5);
            if (follow) speed = 2.5f;
            if (investigate){
                var toClue=LastHeardVoice-Position;toClue.y=0;
                if(toClue.sqrMagnitude<1.1f*1.1f)moving=false;
                speed=Profile!=null?Mathf.Clamp(Profile.speed*7f,.45f,1.9f):1.65f;
            }
            if (!patient&&(!statue||!frozen)&&game.Marked != null && game.Marked != this && Vector3.Distance(game.Marked.Position, Position) < 10)
            {
                destination = game.Marked.Position;
                heading = interior.Navigate(Position, destination) - Position;
                heading.y = 0;
                moving = !frozen && heading.sqrMagnitude > .5f;
                if (Vector3.Distance(destination, Position) < 1.45f && attackTimer <= 0)
                {
                    game.Marked.HitPoints -= 17;
                    attackTimer = 1.2f;
                }
            }

            if(!statue && Time.time<RetreatUntil){
                heading=Position-player;
                heading.y=0;
                chasing=false;
                speed=3.6f;
                moving=!frozen && heading.sqrMagnitude>.001f;
            }
            if (moving)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(heading.normalized), dt * 10);
                walkClock += dt * speed * 4.4f;
                if (chasing && Time.time >= stepTime && distance < 14)
                {
                    if(!RosterVisual||!RosterVisual.HasFootsteps)
                        game.Spatial(statue ? "clang" : Code=="049-2"?"patient_step"+Random.Range(0,3) : "step", Position, statue ? .58f : .30f, 13);
                    stepTime = Time.time + (statue ? .20f : .41f);
                }
            }
            else if (!frozen && (chasing || echo && windup>0) && distance>.05f)
            {
                Vector3 look = player-Position;
                look.y=0;
                if (look.sqrMagnitude>.001f) transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(look.normalized),dt*8);
            }
            float swing = moving ? Mathf.Sin(walkClock) * (chasing ? 31 : 18) : 0;
            if (Profile != null && (Profile.form == "wing" || Profile.form == "eye"))
                shell.localPosition = Vector3.up * ((Profile.form == "wing" ? .56f : .10f) + .084f * Mathf.Sin(Time.time * 2.7f));
            for (int index = 0; index < limbs.Length; index++)
            {
                float pose = swing * (index == 0 || index == 3 ? 1 : -1);
                if (joints!=null)
                {
                    PoseLimb(index,pose,moving,chasing,distance);
                    continue;
                }
                if (Profile != null && Profile.form == "wing")
                    limbs[index].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 10) * (index == 0 ? 26 : -26));
                else limbs[index].localRotation = Quaternion.Euler(pose, 0, index == 0 ? 9 : index == 1 ? -9 : 0);
            }
            if (body.isGrounded) vertical = -1;
            vertical -= dt * 15;
            var delta = (moving ? heading.normalized * speed : Vector3.zero) + Vector3.up * vertical;
            if(RosterVisual)RosterVisual.Motion(moving,chasing||speed>2.7f,frozen,speed,distance);
            body.Move((delta+recoil)*dt);
            recoil = Vector3.Lerp(recoil,Vector3.zero, dt*7);

            if (!frozen && !patient && (chasing||Code=="049") && distance < 1.53f && attackTimer <= 0 && Interior.Clear(Position, player))
            {
                float damage = echo ? 75 : statue ? 46 : Code == "106" ? 13 : 19;
                if (Profile != null) damage = Mathf.Clamp(Profile.damage * 2.15f, 4, 75);
                if (Code == "049-2") game.Spatial("patient_strike"+Random.Range(0,2), Position,.74f,10);
                if (employee) game.Spatial("staff_call0",Position,.42f,14);
                if(RosterVisual)RosterVisual.Attack();
                if(Code=="173"||Code=="049")game.RosterFatalContact(this);
                else game.CreatureAttack(Code, damage, Position);
                attackTimer = 1.15f;
            }
        }
    }
}
