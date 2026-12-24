using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal enum Stage5Kind : byte { Other, Reptile, Builder, Replica }
    internal enum Stage5Damage : byte { Generic, Contact, Ranged, Pulse }
    internal enum Stage5BossPhase : byte { Roam, Pursuit, Telegraph, Recovery, Regenerating }
    internal enum Stage5BearPhase : byte { Roam, Approach, Hug, Retreat, Construct, ScreamCharge, ScreamRecovery }

    [Serializable] internal sealed class ScpBuilderRecord
    {
        public string id;
        public bool defeated;
    }

    /// <summary>Query-only elongated hit volume for the 4.9 m imported reptile. It does
    /// not obstruct narrow corridors or change the CharacterController movement body.
    /// Only the existing projectile ray resolver opts in to this separate trigger layer.</summary>
    internal sealed class Stage5BossHitProxy : MonoBehaviour
    {
        internal const int Layer=18;
        internal static int Active { get; private set; }
        void OnEnable()=>Active++;
        void OnDisable()=>Active=Mathf.Max(0,Active-1);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()=>Active=0;
    }

    internal sealed partial class Creature
    {
        internal static Stage5Kind Stage5Type(string code,SpecimenProfile profile)
        {
            if(code=="682")return Stage5Kind.Reptile;
            if(code=="1048-A"||code=="1048"&&profile?.key=="ld_builder_bear_a")return Stage5Kind.Replica;
            if(code=="1048"&&(profile==null||profile.key=="ld_builder_bear"))return Stage5Kind.Builder;
            return Stage5Kind.Other; // 1048-C explicitly remains the old catalog entity.
        }
        internal Stage5Kind Stage5=>Stage5Type(Code,Profile);
        internal Stage5BossPhase Stage5BossState { get; private set; }
        internal Stage5BearPhase Stage5BearState { get; private set; }
        internal string Stage5ReplicaId;
        internal bool Stage5TransientBuilt { get; private set; }
        internal float Stage5Adaptation(Stage5Damage kind)
        {
            switch(kind){case Stage5Damage.Contact:return bossContact;case Stage5Damage.Ranged:return bossRanged;
                case Stage5Damage.Pulse:return bossPulse;default:return bossGeneric;}
        }
        float bossContact,bossRanged,bossPulse,bossGeneric,bossSinceHit,bossPhaseLeft,bossMemory;
        Vector3 bossClue;
        float bearTimer,bearTrust,bearWork,bearCooldown,stage5PlayerDistance;
        bool bearNotified,replicaNotified;
        internal const float BossHeight=1.22f,BossMovementRadius=.70f,BearHeight=.33f,BearMovementRadius=.115f;
        internal const float BossRegenTime=7.5f,BearBuildSeconds=12f;
        internal const float ScreamRadius=7.5f;
        internal bool Stage5Special=>Stage5!=Stage5Kind.Other;
        internal bool Stage5IsBuilder=>Stage5==Stage5Kind.Builder;
        internal bool Stage5ProxyEligible=>Stage5==Stage5Kind.Reptile&&body&&body.enabled&&gameObject.activeInHierarchy;

        /// <summary>Consistent spawn and CharacterController dimensions in authored metres.
        /// 682's wider movement capsule is intentionally shorter than its visual
        /// longitudinal projectile proxy. 1048/A match the 33 cm model.</summary>
        internal static bool Stage5Body(string code,SpecimenProfile profile,out float h,out float radius)
        {
            switch(Stage5Type(code,profile)){
                case Stage5Kind.Reptile:h=BossHeight;radius=BossMovementRadius;return true;
                case Stage5Kind.Builder:case Stage5Kind.Replica:h=BearHeight;radius=BearMovementRadius;return true;
                default:h=radius=0;return false;
            }
        }
        void Stage5SetUp()
        {
            if(!Stage5Body(Code,Profile,out float h,out float radius))return;
            height=h;body.radius=radius;body.height=Mathf.Max(h,radius*2+.02f);
            body.center=Vector3.up*(body.height*.5f);
            body.skinWidth=Mathf.Min(.035f,radius*.10f);
            body.stepOffset=Stage5==Stage5Kind.Reptile?.25f:.075f;
            if(Stage5!=Stage5Kind.Reptile)return;
            var target=new GameObject("682 | longitudinal projectile query only");
            target.layer=Stage5BossHitProxy.Layer;target.transform.SetParent(transform,false);
            var col=target.AddComponent<CapsuleCollider>();col.direction=2;col.center=new Vector3(0,.52f,0);
            col.radius=.48f;col.height=4.72f;col.isTrigger=true;
            target.AddComponent<Stage5BossHitProxy>();
        }
        internal static Vector3 Stage5ViewCentre(Creature who)
        {
            if(who.Stage5==Stage5Kind.Reptile)return who.Position+Vector3.up*.83f+who.transform.forward*1.52f;
            return who.Position+Vector3.up*.265f;
        }

        // All damage sources use the original HP access path for unconverted creatures.
        // For 682, repeated game damage classes get bounded adaptation, never permanent immunity.
        internal void Stage5ReceiveDamage(float amount,Stage5Damage kind)
        {
            if(!(amount>0)||float.IsNaN(amount)||float.IsInfinity(amount)||maxHealth<=0||Stage5!=Stage5Kind.Reptile)return;
            if(Stage5BossState==Stage5BossPhase.Regenerating)return;
            float resistance=Stage5Adaptation(kind);
            float effective=amount*(1-resistance);
            float grow=Mathf.Clamp(amount*.0024f,.025f,.14f);
            float next=Mathf.Min(.68f,resistance+grow);
            switch(kind){case Stage5Damage.Contact:bossContact=next;break;case Stage5Damage.Ranged:bossRanged=next;break;
                case Stage5Damage.Pulse:bossPulse=next;break;default:bossGeneric=next;break;}
            bossSinceHit=0;
            hitPoints=Mathf.Max(1f,hitPoints-effective);
            if(hitPoints>maxHealth*.045f)return;
            // Keep a positive HP sentinel because faction projections test HP before AI.
            // This is temporary incapacitation, never generic CreatureDown, permanent
            // room clearing, a loot award, or faction status mutation.
            hitPoints=1;
            Stage5BossState=Stage5BossPhase.Regenerating;bossPhaseLeft=BossRegenTime;
            bossMemory=0;attackTimer=0;recoil=Vector3.zero;stun=0;
        }
        internal bool Stage5DamageIfBoss(float amount,Stage5Damage kind)
        {
            if(Stage5!=Stage5Kind.Reptile)return false;
            Stage5ReceiveDamage(amount,kind);return true;
        }

        bool Stage5CanSeePlayer(SectorGame game,float distance,float range)
        {
            if(game.Hidden||game.Repel(Position)||distance>range||Mathf.Abs(Position.y-game.PlayerPosition.y)>2.0f)return false;
            Vector3 from=Stage5ViewCentre(this),target=game.EyePosition;
            return !Physics.Linecast(from,target,1<<8,QueryTriggerInteraction.Ignore)&&
                !Physics.Linecast(Position+Vector3.up*(Stage5==Stage5Kind.Reptile?.72f:.17f),
                    game.PlayerPosition+Vector3.up*.45f,1<<8,QueryTriggerInteraction.Ignore);
        }
        void Stage5Observe(SectorGame game,float distance)
        {
            if(observed||distance>12||!game.CanSee(Stage5ViewCentre(this),.66f))return;
            if(Profile!=null)game.LogSpecimen(Profile);else game.Discover(Code);
            observed=true;
        }
        void Stage5Move(Interior room,Vector3 goal,float speed,float dt,bool chase,bool stop=false,float turn=7f)
        {
            if(!body||!body.enabled)return;
            var raw=goal-Position;raw.y=0;
            if(!stop&&(Time.time>=routeAt||(route-Position).sqrMagnitude<.09f))
            {
                route=room.Navigate(Position,goal);routeAt=Time.time+.22f;
            }
            Vector3 heading=route-Position;heading.y=0;
            bool moving=!stop&&raw.sqrMagnitude>.015f&&heading.sqrMagnitude>.012f;
            Vector3 face=moving?heading:raw;
            if(face.sqrMagnitude>.008f&&!stop)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(face),1-Mathf.Exp(-turn*dt));
            if(body.isGrounded)vertical=-1;
            vertical=Mathf.Max(-8,vertical-dt*15);
            Vector3 delta=(moving?heading.normalized*Mathf.Min(speed,raw.magnitude/Mathf.Max(.001f,dt)):Vector3.zero)+Vector3.up*vertical;
            if(RosterVisual)RosterVisual.Motion(moving,chase,false,speed,stage5PlayerDistance);
            else if(limbs!=null)
            {
                walkClock+=moving?dt*speed*5:0;
                for(int i=0;i<limbs.Length;i++)if(limbs[i])limbs[i].localRotation=Quaternion.Euler(moving?Mathf.Sin(walkClock+i*Mathf.PI*.5f)*22:0,0,0);
            }
            body.Move(delta*dt);
        }
        void Stage5Look(Vector3 goal,float dt)
        {
            var d=goal-Position;d.y=0;
            if(d.sqrMagnitude>.004f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(d),1-Mathf.Exp(-8f*dt));
        }
        bool Stage5BossArc(SectorGame game,float range)
        {
            var p=game.PlayerPosition-Position;p.y=0;
            return p.sqrMagnitude<range*range&&p.sqrMagnitude>.001f&&Vector3.Dot(transform.forward,p.normalized)>.36f&&
                Stage5CanSeePlayer(game,p.magnitude,range);
        }
        void TickStage5Boss(SectorGame game,Interior room,float dt)
        {
            if(!body||!body.enabled)return;
            if(!(dt>0)||float.IsNaN(dt))return;
            dt=Mathf.Min(dt,.12f);
            bossSinceHit+=dt;
            if(bossSinceHit>9)
            {
                const float decay=.023f;
                bossContact=Mathf.Max(0,bossContact-dt*decay);bossRanged=Mathf.Max(0,bossRanged-dt*decay);
                bossPulse=Mathf.Max(0,bossPulse-dt*decay);bossGeneric=Mathf.Max(0,bossGeneric-dt*decay);
            }
            if(Stage5BossState==Stage5BossPhase.Regenerating)
            {
                bossPhaseLeft-=dt;
                hitPoints=Mathf.Min(maxHealth*.40f,hitPoints+maxHealth*.40f/BossRegenTime*dt);
                shell.localPosition=Vector3.down*.14f;
                if(RosterVisual)RosterVisual.Motion(false,false,true,0,0);
                if(body.isGrounded)vertical=-1;
                body.Move(Vector3.up*(vertical=Mathf.Max(-8,vertical-dt*15))*dt);
                if(bossPhaseLeft<=0){
                    hitPoints=Mathf.Max(maxHealth*.36f,hitPoints);shell.localPosition=Vector3.zero;
                    Stage5BossState=Stage5BossPhase.Recovery;bossPhaseLeft=.55f;
                    if(RosterVisual)RosterVisual.Restore();
                }
                return;
            }
            hitPoints=Mathf.Min(maxHealth,hitPoints+dt*(bossSinceHit>3?15f:2.5f));
            stun=Mathf.Max(0,stun-dt);attackTimer=Mathf.Max(0,attackTimer-dt);
            var player=game.PlayerPosition;
            float distance=stage5PlayerDistance=Vector3.Distance(Position,player);
            if(distance>72f){bossMemory=0;Stage5BossState=Stage5BossPhase.Roam;return;}
            Stage5Observe(game,distance);
            bool sees=Stage5CanSeePlayer(game,distance,42f);
            if(game.Erasing||Forgotten){
                if(Watching(game)){unseen=0;Forgotten=false;}
                else if(!Forgotten&&(unseen+=dt)>=2)Forgotten=true;
                if(Forgotten){sees=false;bossMemory=0;}
            }else unseen=0;
            if(game.Repel(Position)||game.Hidden||Forgotten){sees=false;bossMemory=0;}
            if(sees){bossClue=player;bossMemory=5.5f;}
            else if(InvestigatingVoice&&!game.Hidden&&!game.Repel(Position)&&!Forgotten){bossClue=LastHeardVoice;bossMemory=Mathf.Max(bossMemory,1.3f);}
            else bossMemory=Mathf.Max(0,bossMemory-dt);
            if(Stage5BossState==Stage5BossPhase.Telegraph)
            {
                bossPhaseLeft-=dt;
                // The attack direction is committed; moving aside, cover and range break it.
                Stage5Move(room,Position,0,dt,false,true);
                if(bossPhaseLeft<=0)
                {
                    if(Stage5BossArc(game,3.15f))game.Stage5BossStrike(this);
                    Stage5BossState=Stage5BossPhase.Recovery;bossPhaseLeft=1.05f;attackTimer=1.8f;
                }
                return;
            }
            if(Stage5BossState==Stage5BossPhase.Recovery)
            {
                bossPhaseLeft-=dt;Stage5Move(room,Position,0,dt,false,true);
                if(bossPhaseLeft>0)return;
            }
            bool pursuit=bossMemory>0;
            Stage5BossState=pursuit?Stage5BossPhase.Pursuit:Stage5BossPhase.Roam;
            if(pursuit&&sees&&attackTimer<=0&&distance<3.08f&&!game.Repel(Position)){
                Stage5Look(player,dt);
                if(Stage5BossArc(game,3.1f))
                {
                    Stage5BossState=Stage5BossPhase.Telegraph;bossPhaseLeft=.68f;
                    if(RosterVisual)RosterVisual.Attack();
                    else game.Spatial("beast",Position,.70f,17);
                    return;
                }
            }
            var goal=pursuit?bossClue:Home+new Vector3(Mathf.Sin(Time.time*.181f+Home.z)*1.25f,0,Mathf.Cos(Time.time*.143f)*1.25f);
            // Fast when pursuing but does not phase through existing doors or walls.
            float speed=pursuit?(hitPoints<maxHealth*.45f?4.7f:3.85f):.73f;
            Stage5Move(room,goal,speed*(stun>0?.80f:1f),dt,pursuit,false,5.3f);
        }

        void TickStage5Bear(SectorGame game,Interior room,float dt)
        {
            if(!body||!body.enabled||!(dt>0))return;
            dt=Mathf.Min(dt,.12f);
            bearCooldown=Mathf.Max(0,bearCooldown-dt);bearTimer=Mathf.Max(0,bearTimer-dt);
            stun=Mathf.Max(0,stun-dt);
            float distance=stage5PlayerDistance=Vector3.Distance(Position,game.PlayerPosition);
            if(distance>36)return;
            Stage5Observe(game,distance);
            bool sees=Stage5CanSeePlayer(game,distance,Stage5==Stage5Kind.Builder?9f:13f);
            if(game.Erasing||Forgotten){
                if(Watching(game)){unseen=0;Forgotten=false;}
                else if(!Forgotten&&(unseen+=dt)>=2)Forgotten=true;
                if(Forgotten){sees=false;if(Stage5BearState==Stage5BearPhase.ScreamCharge)
                    {Stage5BearState=Stage5BearPhase.ScreamRecovery;bearTimer=.65f;bearCooldown=2f;}}
            }else unseen=0;
            if(Stage5==Stage5Kind.Replica)
            {
                if(Stage5BearState==Stage5BearPhase.ScreamCharge)
                {
                    if(stun>0){Stage5BearState=Stage5BearPhase.ScreamRecovery;bearTimer=.65f;bearCooldown=2f;return;}
                    Stage5Move(room,Position,0,dt,false,true);
                    if(bearTimer>0)return;
                    game.Stage5SonicPulse(this); // Actual distance, wall and eligibility are rechecked now.
                    if(RosterVisual)RosterVisual.AttackCue(.90f); // real shriek only when the charge completes
                    Stage5BearState=Stage5BearPhase.ScreamRecovery;bearTimer=1.25f;bearCooldown=4.6f;
                    return;
                }
                if(Stage5BearState==Stage5BearPhase.ScreamRecovery&&bearTimer>0)
                {Stage5Move(room,Position,0,dt,false,true);return;}
                if(sees&&distance<ScreamRadius*.80f&&bearCooldown<=0&&stun<=0)
                {
                    Stage5BearState=Stage5BearPhase.ScreamCharge;bearTimer=.65f;
                    Stage5Look(game.PlayerPosition,dt);
                    if(RosterVisual)RosterVisual.Attack(false); // silent telegraph, not a premature shriek
                    if(!replicaNotified){game.Notice("SCP-1048-A: аномальный звук — укройтесь за стеной!");replicaNotified=true;}
                    return;
                }
                var clue=sees?game.PlayerPosition:InvestigatingVoice&&!Forgotten?LastHeardVoice:Home;
                var stop=sees&&distance<3.2f;
                Stage5BearState=sees?Stage5BearPhase.Approach:Stage5BearPhase.Roam;
                Stage5Move(room,clue,sees?2.45f:1.04f,dt,sees,stun>0||stop);
                return;
            }
            // Original 1048 never damages or steals from the player. A friendly close
            // encounter is followed by a quiet, abstract construction interval.
            if(HitPoints<maxHealth||Time.time<RetreatUntil)
            {
                Stage5BearState=Stage5BearPhase.Retreat;bearTrust=0;bearWork=0;
                var away=Vector3.ProjectOnPlane(Position-game.PlayerPosition,Vector3.up);
                Stage5Move(room,Position+(away.sqrMagnitude>.004f?away.normalized:transform.forward)*2.5f,2.1f,dt,true,stun>0||distance>9f);
                return;
            }
            if(room.Stage5ReplicaKnown(this))
            {
                room.Stage5RestoreReplica(this);
                Stage5TransientBuilt=true;
            }
            bool working=bearTrust>=4.5f&&!Stage5TransientBuilt;
            if(working)
            {
                // Out of the player's gaze; never spawn the replica on camera, in a
                // wall, off a ledge, or more than one per original.
                Stage5BearState=Stage5BearPhase.Construct;
                bool watched=distance<9&&game.CanSee(Stage5ViewCentre(this),.62f);
                if(watched){bearWork=Mathf.Max(0,bearWork-dt*.3f);Stage5Move(room,Home,1.6f,dt,true,stun>0);return;}
                if(distance>2.2f&&Vector3.Distance(Position,Home)<2.1f&&stun<=0){
                    bearWork=Mathf.Min(BearBuildSeconds,bearWork+dt);
                    Stage5Move(room,Position,0,dt,false,true);
                    if(bearWork>=BearBuildSeconds&&room.Stage5CreateReplica(this))Stage5TransientBuilt=true;
                }else Stage5Move(room,Home,1.3f,dt,false,stun>0);
                return;
            }
            if(Stage5BearState==Stage5BearPhase.Hug&&bearTimer>0)
            {
                if(sees&&distance<1.6f)bearTrust=Mathf.Min(4.5f,bearTrust+dt);
                Stage5Move(room,Position,0,dt,false,true);return;
            }
            if(sees&&distance<1.04f&&bearCooldown<=0)
            {
                Stage5BearState=Stage5BearPhase.Hug;bearTimer=1.05f;bearCooldown=2.4f;
                if(RosterVisual)RosterVisual.Hug();
                if(!bearNotified){game.Notice("SCP-1048 дружелюбно приветствует вас.");bearNotified=true;}
                return;
            }
            if(sees&&distance<1.6f)bearTrust=Mathf.Min(4.5f,bearTrust+dt);
            Stage5BearState=sees?Stage5BearPhase.Approach:Stage5BearPhase.Roam;
            var goal=sees?game.PlayerPosition:Home+new Vector3(Mathf.Sin(Time.time*.35f+Home.x)*.78f,0,Mathf.Cos(Time.time*.31f)*.71f);
            Stage5Move(room,goal,sees?1.26f:.52f,dt,sees,stun>0||sees&&distance<.72f);
        }
    }

    internal sealed partial class Interior
    {
        readonly Collider[] builderLandingHits=new Collider[20];
        internal string Stage5BuilderId(Creature original)
        {
            if(!original||original.Stage5!=Stage5Kind.Builder||original.TestSpawn||kind==Location.Zone)return null;
            var cell=TileAt(original.Home-root.position);
            unchecked
            {
                uint h=2166136261;
                foreach(char ch in key??""){h=(h^(byte)ch)*16777619;h=(h^(byte)(ch>>8))*16777619;}
                h=(h^(uint)interiorSeed)*16777619;h=(h^(uint)cell.x)*16777619;h=(h^(uint)cell.y)*16777619;
                return "b1048-"+h.ToString("x8")+"-"+cell.x+"-"+cell.y;
            }
        }
        internal bool Stage5ReplicaKnown(Creature original)
        {
            string id=Stage5BuilderId(original);
            return !string.IsNullOrEmpty(id)&&game.Stage5BuilderStatus(id)>0;
        }
        bool Stage5ReplicaLanding(Creature original,out Vector3 position)
        {
            position=default;
            for(int i=0;i<8;i++){
                var offset=Quaternion.Euler(0,i*45f,0)*Vector3.forward*1.20f;
                var at=original.Position+offset;
                if(!Physics.Raycast(at+Vector3.up*.65f,Vector3.down,out var hit,1.3f,1<<8,QueryTriggerInteraction.Ignore)||
                    hit.normal.y<.72f||Mathf.Abs(hit.point.y-original.Position.y)>.48f||
                    (kind!=Location.Zone&&!hit.collider.transform.IsChildOf(root))||Vector3.Distance(game.PlayerPosition,hit.point)<1.15f||
                    Physics.Linecast(original.Position+Vector3.up*.16f,hit.point+Vector3.up*.16f,1<<8,QueryTriggerInteraction.Ignore))continue;
                int n=Physics.OverlapCapsuleNonAlloc(hit.point+Vector3.up*.14f,hit.point+Vector3.up*.24f,.105f,builderLandingHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(n>=builderLandingHits.Length)continue;
                bool occupied=false;
                for(int j=0;j<n;j++){var c=builderLandingHits[j];if(c&&!c.transform.IsChildOf(original.transform)){occupied=true;break;}}
                if(occupied||game.CanSee(hit.point+Vector3.up*.25f,.62f))continue;
                position=hit.point;return true;
            }
            return false;
        }
        internal bool Stage5CreateReplica(Creature original)=>Stage5SpawnReplica(original,false);
        internal bool Stage5RestoreReplica(Creature original)=>Stage5SpawnReplica(original,true);
        bool Stage5SpawnReplica(Creature original,bool restore)
        {
            if(!original||original.Stage5!=Stage5Kind.Builder||!game.RosterPatientAuthority||(kind==Location.Zone&&!original.TestSpawn))return false;
            string id=Stage5BuilderId(original);
            int status=string.IsNullOrEmpty(id)?0:game.Stage5BuilderStatus(id);
            if(status==2)return true;
            if(restore&&status!=1)return false;
            if(!restore&&status!=0)return true;
            if(!restore&&original.Stage5TransientBuilt)return true;
            int active=0,tests=0;
            foreach(var c in Creatures)
            {
                if(!c||!c.gameObject.activeInHierarchy)continue;
                if(c.TestSpawn)tests++;
                if(c.Stage5!=Stage5Kind.Replica||string.IsNullOrEmpty(c.Stage5ReplicaId))continue;
                active++;if(c.Stage5ReplicaId==id)return true;
            }
            if(active>=4||original.TestSpawn&&tests>=60||!Stage5ReplicaLanding(original,out var at))return false;
            var p=Array.Find(game.Profiles,v=>v.key=="ld_builder_bear_a");
            if(p==null)return false;
            if(!original.TestSpawn&&(!restore&&!game.Stage5RecordBuilder(id,false)))return false;
            // Match streaming lifetime to the original tile, not a forever-resident root actor.
            var parent=original.transform.parent?original.transform.parent:root;
            var created=Creature.Create(art,parent,parent.InverseTransformPoint(at),"1048-A",p);
            created.Stage5ReplicaId=id??("test-"+original.GetInstanceID());
            created.TestSpawn=original.TestSpawn;
            Creatures.Add(created);return true;
        }
    }

    internal sealed partial class SectorGame
    {
        internal const int Stage5BuilderLimit=32;
        internal int Stage5BuilderStatus(string id)
        {
            if(string.IsNullOrEmpty(id)||state?.scpBuilderRecords==null)return 0;
            foreach(var r in state.scpBuilderRecords)if(r!=null&&r.id==id)return r.defeated?2:1;
            return 0;
        }
        internal bool Stage5RecordBuilder(string id,bool defeated)
        {
            if(!RosterPatientAuthority||state==null||!ValidStage5BuilderId(id))return false;
            state.scpBuilderRecords??=new List<ScpBuilderRecord>();
            foreach(var r in state.scpBuilderRecords)
                if(r!=null&&r.id==id){if(defeated)r.defeated=true;return true;}
            if(defeated||state.scpBuilderRecords.Count>=Stage5BuilderLimit)return false;
            state.scpBuilderRecords.Add(new ScpBuilderRecord{id=id});return true;
        }
        internal static bool ValidStage5BuilderId(string id)
        {
            if(string.IsNullOrEmpty(id)||id.Length>50||!id.StartsWith("b1048-",StringComparison.Ordinal))return false;
            foreach(char c in id)if(!(c>='0'&&c<='9'||c>='a'&&c<='f'||c=='b'||c=='-'))return false;
            return true;
        }
        internal bool Stage5PlayerDamageAllowed=>started&&state!=null&&health>0&&panel!=Panel.Lost&&
            !creativeMode&&!noclipActive&&!passengerRiding&&!metroRiding&&Time.time>=damageGrace;
        internal void Stage5BossStrike(Creature source)
        {
            if(!source||source.Stage5!=Stage5Kind.Reptile||!Stage5PlayerDamageAllowed)return;
            CreatureAttack("682",source.HitPoints<250?49f:38f,source.Position);
        }
        internal bool Stage5SonicPulse(Creature source)
        {
            if(!source||source.Stage5!=Stage5Kind.Replica||!Stage5PlayerDamageAllowed||Hidden||source.Forgotten||Repel(source.Position))return false;
            Vector3 from=source.Position+Vector3.up*.26f;
            float d=Vector3.Distance(source.Position,PlayerPosition);
            if(d>=Creature.ScreamRadius||Mathf.Abs(source.Position.y-PlayerPosition.y)>1.65f||
                Physics.Linecast(from,EyePosition,1<<8,QueryTriggerInteraction.Ignore))return false;
            // A supernatural gameplay status pulse; no recording, no mic, no real-world
            // acoustic levels. Distance/solid walls and the existing protection all matter.
            float strength=1-Mathf.Clamp01(d/Creature.ScreamRadius);
            float amount=Mathf.Lerp(6,28,strength)*(protection>0?.55f:1f);
            stamina=Mathf.Max(0,stamina-Mathf.Lerp(4,21,strength));
            energy=Mathf.Max(0,energy-Mathf.Lerp(3,14,strength));
            blinkClock=Mathf.Max(blinkClock,.12f+strength*.16f);
            Damage(amount*(1-Level(Perk.Armor)*.07f),-1);
            return true;
        }
        readonly RaycastHit[] stage5ProxyHits=new RaycastHit[12];
        bool Stage5ProxyRay(Vector3 origin,Vector3 direction,ref float closest,ref RaycastHit result)
        {
            if(Stage5BossHitProxy.Active<=0)return false;
            int n=Physics.RaycastNonAlloc(origin,direction,stage5ProxyHits,closest,1<<Stage5BossHitProxy.Layer,QueryTriggerInteraction.Collide);
            if(n>=stage5ProxyHits.Length)return false;
            bool found=false;
            for(int i=0;i<n;i++){
                var h=stage5ProxyHits[i];if(!h.collider||h.distance>closest)continue;
                var proxy=h.collider.GetComponent<Stage5BossHitProxy>();
                var creature=proxy?proxy.GetComponentInParent<Creature>():null;
                // Captured/carried faction projections disable their controller. Never
                // make their non-interactive visual proxy newly shootable.
                if(!creature||!creature.Stage5ProxyEligible)continue;
                result=h;closest=h.distance;found=true;
            }
            return found;
        }
    }
}
