using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string EventProof="event contacts: ";

        void VerifyEventOrders()
        {
            var w=FixtureWar();
            var a=w.squads[0];var enemy=w.squads.First(t=>t.side!=a.side);
            foreach(var t in w.squads){t.hp=0;t.respawnAt=9999;}
            a.hp=100;a.position=Vector2.zero;a.order=FactionOrder.Patrol;
            Check(!FactionWar.ActiveEncounter(w,a),EventProof+"a quiet patrol is not an event");
            a.order=FactionOrder.Raid;a.target=enemy.id/2;
            Check(FactionWar.ActiveEncounter(w,a),EventProof+"an attacking squad is active en route, not only on arrival");
            var o=w.anomalies.First(x=>!x.isDClass);o.status=FactionObjectStatus.Wild;a.order=FactionOrder.Hunt;a.target=o.id;
            Check(FactionWar.ActiveEncounter(w,a),EventProof+"an active anomaly expedition includes its hunting party");
            SetCarried(o,a);a.order=FactionOrder.Return;a.target=0;
            Check(FactionWar.ActiveEncounter(w,a),EventProof+"a returning convoy retains its event");
            a.order=FactionOrder.Patrol;enemy.hp=100;enemy.order=FactionOrder.Patrol;enemy.position=a.position+Vector2.right*6;
            bool both=FactionWar.ActiveEncounter(w,a)&&FactionWar.ActiveEncounter(w,enemy);
            a.nextOrder=enemy.nextOrder=9999;a.waypoint=a.position;enemy.waypoint=enemy.position;
            FactionWar.Tick(w,1,a.position+Vector2.up*3,true,null,null,0,3,(x,y)=>true);
            Check(both&&a.hp<100&&enemy.hp<100,EventProof+"nearby players do not stop the two factions fighting each other");
        }

        // Run only inside the disposable world; lifted actors make this physics fixture independent of terrain and trees.
        void VerifyEventDamage()
        {
            var w=state.factionWar;var original=PlayerPosition;
            var stage=original+Vector3.up*85;var key=FlatPoint(original);
            bool all=true,stayed=true;int sides=0;
            state.role=AntiMemory;w.recruits[state.role]=true; // The active Chaos event must also attack its own recruit.
            foreach(var s in w.squads){s.hp=0;s.respawnAt=9999;}Open(null);
            creativeMode=false;invisible=0;damageGrace=0;
            void Ready(FactionSquadState unit){
                foreach(var other in w.squads)other.hp=0;
                unit.hp=100;unit.order=FactionOrder.Raid;unit.target=w.bases.First(b=>b.owner!=unit.side).id;
                unit.position=key+Vector2.up*6;unit.waypoint=unit.position;
                Teleport(stage,0);RefreshFactionViews(true,0);
                for(int member=0;member<2;member++){
                    var r=factionActors[2*unit.id+member];
                    if(r)r.Root.position=stage+Vector3.forward*6+Vector3.right*(member*.8f);
                    factionNextRound[2*unit.id+member]=0;
                }
                factionAttackAt[unit.id]=0;damageGrace=0;Physics.SyncTransforms();
            }
            foreach(var side in new[]{FactionId.Foundation,FactionId.Goc,FactionId.Chaos,FactionId.SerpentsHand}){
                var unit=w.squads.First(s=>s.side==side);Ready(unit);health=MaxHealth;var before=health;
                StepFactionContacts();all&=health<before&&health>0;stayed&=unit.order==FactionOrder.Raid;sides++;
            }
            Check(all&&sides==4,EventProof+"actual combat of every event faction damages a visible living player without provocation, including a Chaos recruit");
            Check(stayed,EventProof+"defending against a player does not replace the four raid orders");
            var focus=w.squads.First(s=>s.side==FactionId.SerpentsHand);Ready(focus);
            var wall=new GameObject("Event contact test cover");
            try{
                wall.layer=8;wall.transform.position=stage+Vector3.forward*3+Vector3.up;
                wall.AddComponent<BoxCollider>().size=new Vector3(12,6,.55f);Physics.SyncTransforms();
                float before=health;StepFactionContacts();
                Check(health==before,EventProof+"solid cover blocks the actual damage path");
            }finally{wall.SetActive(false);Destroy(wall);Physics.SyncTransforms();}
            Ready(focus);float baseline=health;invisible=2;StepFactionContacts();invisible=0;
            Check(health==baseline,EventProof+"a hidden avatar is not attacked");
            Ready(focus);creativeMode=true;StepFactionContacts();creativeMode=false;
            Check(health==baseline,EventProof+"creative protection remains intact");
            Ready(focus);health=0;StepFactionContacts();
            Check(health==0,EventProof+"dead local avatars receive no damage");health=MaxHealth;
            Ready(focus);focus.order=FactionOrder.Patrol;float quiet=health;StepFactionContacts();
            Check(health==quiet,EventProof+"a solitary unprovoked Hand patrol kept its old behaviour");
            var chaos=w.squads.First(t=>t.side==FactionId.Chaos);Ready(chaos);chaos.order=FactionOrder.PursuePlayer;chaos.playerTarget=FactionMe;chaos.aggressiveUntil=w.clock+10;quiet=health;StepFactionContacts();
            Check(health==quiet,EventProof+"outside an event the existing Chaos recruitment alliance still protects its player");
            Ready(focus);var hp=health;MoveTo(Location.Store,"test/event-room");StepFactionContacts();
            Check(Indoor&&health==hp,EventProof+"an actual interior is a different contact layer");Leave();
            Ready(focus);Teleport(stage+Vector3.forward*130,0);hp=health;StepFactionContacts();
            Check(health==hp,EventProof+"a player beyond the existing contact radius takes no damage");
            Teleport(original,0);
        }

        IEnumerator VerifyEventNetwork()
        {
            using(var host=new LanSession())using(var guest=new LanSession()){
                int port=TestFreeLanPort();var spawn=new Vector3(24,16,12);
                var worldInfo=new LanWorldData{Seed=781433,Map=1,Terrain=4,Shop=1,Bridge=1,Urban=2,Layout=3,Start=spawn,Clock=123,Shifts=3};
                if(!host.Host(worldInfo,5,port,true)||!guest.Join("127.0.0.1",port)){Check(false,EventProof+"isolated room did not open");yield break;}
                int confirmations=0;guest.FactionEffect=(kind,id,point)=>{if(kind==3&&id==2)confirmations++;};
                IEnumerator Wait(Func<bool> done){
                    float until=Time.realtimeSinceStartup+5;
                    do{host.SetPose(spawn,0,0,"0");host.Tick();guest.SetPose(spawn,0,0,"0");guest.Tick();if(done())yield break;yield return null;}while(Time.realtimeSinceStartup<until);
                }
                LanPeer Peer()=>host.Roster.FirstOrDefault(p=>p.Id==guest.Self&&p.LastPose>0);
                guest.LocalFactionUnavailable=true;
                yield return Wait(()=>guest.Active&&Peer()!=null&&Peer().FactionUnavailable);
                bool down=guest.Active&&Peer()!=null&&Peer().FactionUnavailable;
                Check(down&&!host.SendFactionEffect(guest.Self,0,2),EventProof+"the host does not issue event damage to an unavailable guest");
                if(!down)yield break;
                guest.LocalFactionUnavailable=false;yield return Wait(()=>Peer()!=null&&!Peer().FactionUnavailable);
                bool resumed=Peer()!=null&&!Peer().FactionUnavailable;
                bool issued=resumed&&host.SendFactionEffect(guest.Self,3,2);
                yield return Wait(()=>confirmations==1);
                Check(issued&&confirmations==1&&!guest.SendFactionEffect(host.Self,3,2),
                    EventProof+"a returned guest receives the second actor's host-issued contact exactly once");
            }
        }

        IEnumerator VerifyEventContactsSafely()
        {
            if(!verifying||!Application.isBatchMode||!SaveDisk.TestMode||started||lan!=null){Check(false,EventProof+"requires isolated batch mode");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-Event-"+Guid.NewGuid().ToString("N"));
            try{
                try{
                    VerifyEventOrders();
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
                    if(!OpenWildFixture(1,781433)||state.factionWar==null)Check(false,EventProof+"disposable world not ready");
                    else { VerifyFactionCampus(); VerifyEventDamage(); }
                }catch(Exception e){Check(false,EventProof+"world fixture exception: "+e);}
                if(started)BackToTitle();
                var network=VerifyEventNetwork();
                try{
                    while(true){bool next;object arg=null;try{next=network.MoveNext();if(next)arg=network.Current;}catch(Exception e){Check(false,EventProof+"network fixture exception: "+e);next=false;}if(!next)break;yield return arg;}
                }finally{(network as IDisposable)?.Dispose();}
            }finally{if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;}
        }
    }
}
