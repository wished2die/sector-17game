using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string Stage5Proof="SCP stage 5: ";
        IEnumerator VerifyScpStage5()
        {
            const int seed=874582;
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);yield return null;
            MoveTo(Location.Wing,"qa/scp-stage5/wing");yield return null;
            var room=interior;Check(room!=null,Stage5Proof+"production B2 room");if(room==null)yield break;
            Open(Panel.Tablet);Time.timeScale=1f;
            var fixture=IndustrialArt.Group(room.Structure,"QA only | stage5 real collider arena",new Vector3(122,0,-60));
            void Box(Vector3 pos,Vector3 size,out GameObject item){
                item=GameObject.CreatePrimitive(PrimitiveType.Cube);item.layer=8;
                item.transform.SetParent(fixture,false);item.transform.localPosition=pos;item.transform.localScale=size;
            }
            Box(new Vector3(0,-.15f,0),new Vector3(18,.3f,18),out var floor);
            Vector3 At(float x,float z)=>fixture.position+new Vector3(x,.045f,z);
            var bossProfile=Array.Find(Profiles,p=>p.code=="682");
            var bearProfile=Array.Find(Profiles,p=>p.key=="ld_builder_bear");
            var replicaProfile=Array.Find(Profiles,p=>p.key=="ld_builder_bear_a");
            var otherProfile=Array.Find(Profiles,p=>p.key=="ld_builder_bear_c");
            Check(bossProfile!=null&&bearProfile!=null&&replicaProfile!=null&&otherProfile!=null,Stage5Proof+"catalog stable keys retained");
            var boss=room.SpawnAt(At(0,0),"682",bossProfile);boss.TestSpawn=true;
            var bear=room.SpawnAt(At(-4,0),"1048",bearProfile);
            var replica=room.SpawnAt(At(4,0),"1048",replicaProfile);replica.TestSpawn=true;
            Check(boss.Stage5==Stage5Kind.Reptile&&bear.Stage5==Stage5Kind.Builder&&replica.Stage5==Stage5Kind.Replica&&
                Creature.Stage5Type("1048",otherProfile)==Stage5Kind.Other,Stage5Proof+"682 / normal / A dispatch; C untouched");
            bool Rig(Creature who,string code){
                var v=who.RosterVisual;return v&&v.Valid&&v.sourceCode==code&&v.animator&&v.hasWalk&&
                    v.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(m=>m&&m.sharedMesh&&m.sharedMesh.vertexCount>0)&&
                    !v.GetComponentInChildren<Collider>(true)&&v.transform.localScale==Vector3.one;
            }
            Check(Rig(boss,"682")&&boss.RosterVisual.hasAttack,Stage5Proof+"authored-size skinned 4.9m reptile and attack state");
            Check(Rig(bear,"1048")&&bear.RosterVisual.hasHug&&Rig(replica,"1048-A")&&replica.RosterVisual.hasAttack,
                Stage5Proof+"distinct 33cm real toy rigs and hug/scream clips");
            var bank=SCPVisualRegistry.Bank;
            var bossVoice=bank?bank.Find("682"):null;var replicaVoice=bank?bank.Find("1048-A"):null;
            Check(boss.RosterVisual&&boss.RosterVisual.HasVoice&&boss.RosterVisual.HasAttackSounds&&bossVoice!=null&&
                bossVoice.voiceSounds.Length>0&&bossVoice.attackSounds.Length>0&&replica.RosterVisual&&
                replica.RosterVisual.HasAttackSounds&&!replica.RosterVisual.HasVoice&&replicaVoice!=null&&replicaVoice.attackSounds.Length>0,
                Stage5Proof+"recorded 682 growl/hiss and 1048-A only event-driven shriek, no ambient scream");
            var cb=boss.GetComponent<CharacterController>();var ct=bear.GetComponent<CharacterController>();var ca=replica.GetComponent<CharacterController>();
            var proxy=boss.GetComponentInChildren<Stage5BossHitProxy>();
            Check(cb&&Mathf.Abs(cb.radius-Creature.BossMovementRadius)<.001f&&proxy&&proxy.GetComponent<CapsuleCollider>().isTrigger&&
                Mathf.Abs(proxy.GetComponent<CapsuleCollider>().height-4.72f)<.01f,Stage5Proof+"separate movement capsule and longitudinal projectile-only hit volume");
            Check(Mathf.Abs(ct.height-.33f)<.001f&&Mathf.Abs(ca.height-.33f)<.001f,
                Stage5Proof+"1048/A hitboxes match 33cm authored size");
            void Place(Creature c,Vector3 at,Quaternion facing){
                var body=c.GetComponent<CharacterController>();body.enabled=false;c.transform.SetPositionAndRotation(at,facing);body.enabled=true;Physics.SyncTransforms();
            }
            void Player(Vector3 at,Vector3 view){
                Teleport(at,0);controller.Move(Vector3.down*.14f);eye.transform.LookAt(view);Physics.SyncTransforms();
                damageGrace=0;rollClock=0;blinkClock=0;
            }
            void Step(Creature c,float dt){c.Tick(this,room,false,dt);Physics.SyncTransforms();}
            void Many(Creature c,int n,float dt=.12f){for(int i=0;i<n;i++)Step(c,dt);}
            var initialPack=(int[])state.pack.Clone();
            var factionJson=JsonUtility.ToJson(state.factionWar);
            int priorPatients=state.scpRosterPatients.Count;
            try
            {
                Place(boss,At(0,0),Quaternion.identity);
                Player(At(0,-6),At(0,-8)+Vector3.up);
                Check(RangedRay(boss.Position+new Vector3(0,.52f,-3.6f),Vector3.forward,5f,out var ray)&&ray.collider.GetComponent<Stage5BossHitProxy>(),
                    Stage5Proof+"actual tail/body query receives projectile before torso capsule");
                Box(new Vector3(0,.7f,-3f),new Vector3(2f,1.4f,.12f),out var obstruction);Physics.SyncTransforms();
                Check(RangedRay(boss.Position+new Vector3(0,.52f,-3.6f),Vector3.forward,5f,out ray)&&ray.collider.gameObject==obstruction,
                    Stage5Proof+"solid wall wins over query-only reptile hit volume");
                obstruction.SetActive(false);Destroy(obstruction);Physics.SyncTransforms();

                float hp=boss.HitPoints;boss.Stage5ReceiveDamage(70,Stage5Damage.Ranged);float first=hp-boss.HitPoints;hp=boss.HitPoints;
                boss.Stage5ReceiveDamage(70,Stage5Damage.Ranged);float second=hp-boss.HitPoints;hp=boss.HitPoints;
                boss.Stage5ReceiveDamage(70,Stage5Damage.Contact);float mixed=hp-boss.HitPoints;
                Check(first>second&&mixed>second&&boss.Stage5Adaptation(Stage5Damage.Ranged)>boss.Stage5Adaptation(Stage5Damage.Contact),
                    Stage5Proof+"bounded repeated-class adaptation; other class remains effective");
                for(int i=0;i<20&&boss.Stage5BossState!=Stage5BossPhase.Regenerating;i++)boss.Stage5ReceiveDamage(160,Stage5Damage.Pulse);
                Check(boss.Stage5BossState==Stage5BossPhase.Regenerating&&boss.HitPoints==1&&boss.gameObject.activeSelf,
                    Stage5Proof+"682 incapacitation instead of death or faction Destroyed");
                Many(boss,70);
                Check(boss.HitPoints>100&&boss.Stage5BossState!=Stage5BossPhase.Regenerating&&boss.gameObject.activeSelf&&initialPack.SequenceEqual(state.pack),
                    Stage5Proof+"682 rises after bounded regeneration, no loot or destruction");
                Place(boss,At(0,0),Quaternion.identity);
                Player(At(0,2.4f),At(0,0)+Vector3.up*.83f);
                int bossCues=boss.RosterVisual?boss.RosterVisual.PriorityAttackCueCount:-1;
                for(int i=0;i<35&&boss.Stage5BossState!=Stage5BossPhase.Telegraph;i++)Step(boss,.12f);
                Check(boss.RosterVisual&&bossVoice!=null&&bossVoice.attackSounds.Length>0&&
                    boss.RosterVisual.PriorityAttackCueCount==bossCues+1&&boss.RosterVisual.LastPriorityAttackCue==bossVoice.attackSounds[0],
                    Stage5Proof+"one real priority hiss on committed 682 telegraph");
                Check(boss.Stage5BossState==Stage5BossPhase.Telegraph,Stage5Proof+"nearby target starts telegraphed boss attack");
                float prior=health;
                Player(boss.Position+boss.transform.right*4f,boss.Position+Vector3.up*.83f);
                Many(boss,8);
                Check(health==prior,Stage5Proof+"side-step during committed telegraph avoids damage");
                boss.gameObject.SetActive(false);

                Place(bear,At(-4,0),Quaternion.identity);
                Player(At(-4,.88f),At(-4,0)+Vector3.up*.25f);prior=health;
                Step(bear,.12f);
                Check(bear.Stage5BearState==Stage5BearPhase.Hug&&health==prior,Stage5Proof+"original real close friendly gesture is harmless");
                Many(bear,56); // 6.72s friendly contact drives real trust timer.
                Player(At(-1.1f,3.4f),At(3,8)+Vector3.up*3f);
                for(int i=0;i<150&&!bear.Stage5ReplicaKnownForTest(room);i++)Step(bear,.12f);
                string id=room.Stage5BuilderId(bear);
                var copy=room.Creatures.Find(c=>c&&c.Stage5ReplicaId==id&&!string.IsNullOrEmpty(id));
                Check(copy&&copy.Stage5==Stage5Kind.Replica&&Stage5BuilderStatus(id)==1,Stage5Proof+"actual timed construction produces one safe physical copy and stable marker");
                if(copy){
                    Check(room.Stage5CreateReplica(bear)&&room.Creatures.Count(c=>c&&c.Stage5ReplicaId==id)==1,
                        Stage5Proof+"same original cannot duplicate copies");
                    copy.HitPoints=0;Step(copy,.025f);
                    Check(!copy.gameObject.activeSelf&&Stage5BuilderStatus(id)==2,Stage5Proof+"replica defeat is persisted, no parent-room clearing");
                }
                bool previousGuest=lanGuestWorld;lanGuestWorld=true;
                try{Check(!Stage5RecordBuilder("b1048-78654321-0-0",false),Stage5Proof+"guest cannot create persistent builder records");}
                finally{lanGuestWorld=previousGuest;}
                Check(SaveDisk.Write(state),Stage5Proof+"additive builder state saves");
                var loaded=SaveDisk.Read(seed);
                Check(loaded!=null&&loaded.scpBuilderRecords!=null&&
                    loaded.scpBuilderRecords.Any(r=>r.id==id&&r.defeated)&&loaded.scpRosterPatients.Count==priorPatients,
                    Stage5Proof+"save round-trip retains only bounded builder record and pre-existing 049 patient state");
                bear.gameObject.SetActive(false);
                Place(replica,At(4,0),Quaternion.identity);
                Player(At(4,2.5f),At(4,0)+Vector3.up*.25f);
                prior=health;float staminaPrior=stamina;
                int screamCues=replica.RosterVisual?replica.RosterVisual.PriorityAttackCueCount:-1;
                Step(replica,.12f);
                Check(replica.Stage5BearState==Stage5BearPhase.ScreamCharge&&replica.RosterVisual&&replica.RosterVisual.PriorityAttackCueCount==screamCues,
                    Stage5Proof+"A enters visible silent charge before anomalous pulse");
                replica.Stun=.48f;Step(replica,.12f);
                Check(replica.Stage5BearState==Stage5BearPhase.ScreamRecovery&&replica.RosterVisual&&replica.RosterVisual.PriorityAttackCueCount==screamCues&&health==prior,
                    Stage5Proof+"interrupting a charge cancels recorded shriek and damage");
                Player(At(-7.5f,7.5f),At(-8,8)+Vector3.up);Many(replica,24);
                Place(replica,At(4,0),Quaternion.identity);
                Player(At(4,2.5f),At(4,0)+Vector3.up*.25f);prior=health;staminaPrior=stamina;
                Step(replica,.12f);
                Check(replica.Stage5BearState==Stage5BearPhase.ScreamCharge,Stage5Proof+"A can charge again after cooldown");
                Many(replica,7);
                Check(health<prior&&stamina<staminaPrior,Stage5Proof+"actual A pulse damages nearby player game stats");
                Check(replica.RosterVisual&&replicaVoice!=null&&replicaVoice.attackSounds.Length>0&&
                    replica.RosterVisual.PriorityAttackCueCount==screamCues+1&&replica.RosterVisual.LastPriorityAttackCue==replicaVoice.attackSounds[0],
                    Stage5Proof+"one exact recorded shriek only on successful charge completion");
                prior=health;
                Box(new Vector3(4,1.0f,1.25f),new Vector3(3,2,.25f),out obstruction);Physics.SyncTransforms();
                Check(!Stage5SonicPulse(replica)&&health==prior,Stage5Proof+"solid wall blocks A pulse");
                obstruction.SetActive(false);Destroy(obstruction);
                Player(At(4,8.5f),At(4,0)+Vector3.up*.25f);
                Check(!Stage5SonicPulse(replica)&&health==prior,Stage5Proof+"out of range A cannot affect player");
                Check(JsonUtility.ToJson(state.factionWar)==factionJson,Stage5Proof+"faction simulation state untouched");
            }
            finally
            {
                foreach(var c in new[]{boss,bear,replica})if(c){c.gameObject.SetActive(false);Destroy(c.gameObject);}
                fixture.gameObject.SetActive(false);Destroy(fixture.gameObject);Open(null);
            }
            yield return null;
        }
    }

    internal sealed partial class Creature
    {
        internal bool Stage5ReplicaKnownForTest(Interior room)=>room.Stage5ReplicaKnown(this);
    }
}
