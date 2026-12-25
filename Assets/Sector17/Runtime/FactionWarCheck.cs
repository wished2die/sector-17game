using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string FactionProof="factions: ";
        const int FactionProofSeed=781433;
        static readonly Vector2 FactionTestStart=new Vector2(33,-61);
        static bool FactionTestGround(Vector2 p)=>p.x<FactionTestStart.x-11f||p.x>FactionTestStart.x+11f;
        static FactionWarSave FixtureWar(int seed=FactionProofSeed)=>FactionWar.Create(seed,FactionTestStart,FactionTestGround);
        static string WarBytes(FactionWarSave w)=>JsonUtility.ToJson(w);
        static bool ValidWar(FactionWarSave w,int seed)=>w!=null&&FactionWar.Valid(w,seed);
        static void SetCarried(FactionObjectState item,FactionSquadState unit){
            item.status=FactionObjectStatus.Carried;item.carrier=unit.id;item.baseId=-1;
            item.position=unit.position;
        }

        void VerifyFactionPlans(){
            int[] seeds={1823,781433,371924,30301,50718,191613};
            bool valid=true,repeat=true,usable=true,different=false;
            var layouts=new HashSet<string>();
            foreach(int seed in seeds){
                var w=FixtureWar(seed);valid&=ValidWar(w,seed);
                if(!ValidWar(w,seed))continue;
                valid&=w.bases.Length==4&&w.squads.Length==8&&w.bases.Select(b=>b.creator).Distinct().Count()==4&&
                    w.squads.Select(s=>s.id).Distinct().Count()==8&&w.bases.All(b=>b.creator==b.owner&&w.squads.Count(s=>s.side==b.owner)==2)&&
                    w.anomalies.Any(a=>a.isDClass)&&w.anomalies.Any(a=>a.sentient&&!a.isDClass)&&w.anomalies.Any(a=>!a.sentient&&!a.isDClass);
                usable&=w.bases.All(b=>FactionTestGround(b.position))&&w.bases.Select(b=>b.position).Distinct().Count()==4;
                repeat&=WarBytes(FixtureWar(seed))==WarBytes(w);
                layouts.Add(string.Join(";",w.bases.Select(b=>b.position.x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+":"+b.position.y.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));
            }
            different=layouts.Count==seeds.Length;
            Check(valid,FactionProof+"six worlds each contain four distinct rival sides, two live squads per side and eligible SCP/D-class targets");
            Check(repeat&&different,FactionProof+"same seed recreates the complete plan; six different seeds give six different base layouts");
            Check(FactionWar.Create(19,FactionTestStart,p=>false)==null,FactionProof+"an entirely excluded map is rejected rather than placing an inaccessible base");
            Check(usable,FactionProof+"all four distinct base sites respect the supplied exclusion strip across six seeds");
        }

        void VerifyFactionPolicies(){
            FactionId[] sides={FactionId.Foundation,FactionId.Goc,FactionId.SerpentsHand,FactionId.Chaos};
            foreach(var side in sides){
                var w=FixtureWar();var unit=w.squads.First(s=>s.side==side);
                var home=w.bases.First(b=>b.owner==side);
                var item=side==FactionId.Chaos?w.anomalies.First(a=>a.isDClass):
                    side==FactionId.Goc?w.anomalies.First(a=>a.code=="173"):w.anomalies.First(a=>a.sentient&&!a.isDClass);
                unit.position=home.position;SetCarried(item,unit);
                int evacuated=w.evacuations;FactionWar.ArriveObject(w,unit.id);
                var expected=side==FactionId.Foundation?FactionObjectStatus.Held:side==FactionId.Goc?FactionObjectStatus.Destroyed:
                    side==FactionId.Chaos?FactionObjectStatus.Evacuated:FactionObjectStatus.Freed;
                Check(item.status==expected&&item.carrier<0&&(expected!=FactionObjectStatus.Held||item.baseId==home.id)&&
                    w.evacuations==evacuated+(side==FactionId.Chaos?1:0),FactionProof+side+" applies its real objective at home: "+expected);
                FactionWar.ArriveObject(w,unit.id);
                Check(item.status==expected&&w.evacuations==evacuated+(side==FactionId.Chaos?1:0),
                    FactionProof+side+" completed target is not credited or transformed twice");
            }
            {
                var w=FixtureWar();var unit=w.squads.First(s=>s.side==FactionId.Foundation);
                var item=w.anomalies.First(a=>!a.isDClass);
                SetCarried(item,unit);FactionWar.HitSquad(w,unit.id,100000f);
                Check(unit.hp<=0&&item.status==FactionObjectStatus.Wild&&item.carrier<0,FactionProof+"a downed carrier drops the still-available objective");
            }
        }

        void VerifyFactionCapture(){
            var w=FixtureWar();var foundation=w.bases.First(b=>b.creator==FactionId.Foundation);
            var other=w.bases.First(b=>b.creator==FactionId.Goc);
            FactionWar.ResolveCapture(w,other.id,FactionId.Foundation);
            var captive=w.anomalies.First(a=>a.sentient&&!a.isDClass);
            captive.status=FactionObjectStatus.Held;captive.baseId=foundation.id;captive.carrier=-1;captive.position=foundation.position;
            var convoy=w.squads.First(t=>t.side==FactionId.Foundation);var cargo=w.anomalies.First(a=>a.isDClass);SetCarried(cargo,convoy);
            bool won=FactionWar.ResolveCapture(w,foundation.id,FactionId.SerpentsHand);
            Check(won&&foundation.owner==FactionId.SerpentsHand&&w.defeated[(int)FactionId.Foundation]&&
                w.squads.Where(s=>s.side==FactionId.Foundation).All(s=>s.hp<=0)&&captive.status==FactionObjectStatus.Held&&captive.baseId==foundation.id&&other.owner==FactionId.SerpentsHand,
                FactionProof+"HQ capture transfers every outpost and its captive to the victor and removes the defeated side's squads");
            Check(cargo.status==FactionObjectStatus.Held&&cargo.carrier<0&&cargo.baseId==foundation.id,
                FactionProof+"cargo from a defeated convoy also belongs to the conqueror rather than disappearing or duplicating");
            int originalBases=w.bases.Length;
            for(int i=0;i<800;i++)FactionWar.Tick(w,.5f,FactionTestStart,false);
            Check(w.defeated[(int)FactionId.Foundation]&&w.bases.Length==originalBases&&w.bases.All(b=>b.owner!=FactionId.Foundation)&&
                w.squads.Where(s=>s.side==FactionId.Foundation).All(s=>s.hp<=0),
                FactionProof+"400 simulated seconds never respawn an eliminated side, replace its base or retake any outpost");
        }

        void VerifyFactionAutonomy(){
            var w=FixtureWar(); // intentionally no physical player present
            int moved=0;var outcomes=new HashSet<FactionObjectStatus>();
            bool raidSeen=false;int winners=0;
            for(int i=0;i<4800;i++){
                FactionWar.Tick(w,.5f,FactionTestStart,false);
                if(i==32)moved=w.squads.Count(s=>(s.position-w.bases[(int)s.side].position).sqrMagnitude>4f);
                foreach(var a in w.anomalies)outcomes.Add(a.status);
                raidSeen|=w.squads.Any(t=>t.order==FactionOrder.Raid);
                if(w.defeated.Count(x=>x)==3){winners=1;break;}
            }
            Check(moved>=3&&w.clock>=360&&ValidWar(w,FactionProofSeed),FactionProof+"multiple autonomous squads actually leave their bases and run a valid long campaign without player input");
            Check(raidSeen&&winners==1&&w.bases.Select(b=>b.owner).Distinct().Count()==1,FactionProof+"autonomous field decisions lead to a siege and a single victorious faction within 2,400 simulated seconds");
            Check(outcomes.Contains(FactionObjectStatus.Carried)&&outcomes.Contains(FactionObjectStatus.Held)&&
                (outcomes.Contains(FactionObjectStatus.Freed)||outcomes.Contains(FactionObjectStatus.Destroyed)||outcomes.Contains(FactionObjectStatus.Evacuated)),
                FactionProof+"ordinary ticks cause field pickup, transport, settlement and a rival objective without setting entity orders");
        }

        void VerifyFactionFieldOrders(){
            {
                var w=FixtureWar();var chaos=w.squads.First(t=>t.side==FactionId.Chaos);int mark=w.evacuations;
                bool ok=FactionWar.EvacuatePlayer(w,chaos.id,AntiMemory);
                Check(ok&&FactionWar.Ally(w,FactionId.Chaos,AntiMemory)&&!FactionWar.Ally(w,FactionId.Chaos,Statue)&&
                    !FactionWar.EvacuatePlayer(w,chaos.id,AntiMemory)&&w.evacuations==mark+1,FactionProof+"Chaos recruits only the evacuated player's origin, once");
                chaos.evacReady=0;FactionWar.Tick(w,1,chaos.position+Vector2.right*5,true,null,null,0,AntiMemory);
                Check(chaos.order!=FactionOrder.PursuePlayer,FactionProof+"Chaos does not pursue its own recent recruit");
            }
            {
                var w=FixtureWar();var safe=w.anomalies.First(o=>o.code=="131");var goc=w.squads.First(t=>t.side==FactionId.Goc);
                goc.order=FactionOrder.Hunt;goc.target=safe.id;goc.position=safe.position;
                FactionWar.Tick(w,1,FactionTestStart,false);
                Check(safe.status==FactionObjectStatus.Wild&&goc.order!=FactionOrder.Hunt,FactionProof+"GOC does not destroy a harmless SCP even when its patrol comes upon it");
            }
            {
                var w=FixtureWar();var wing=w.squads.First(t=>t.side==FactionId.Goc);
                Vector2 player=wing.position+new Vector2(6,0);
                FactionWar.Tick(w,1,player,true);
                Check(wing.order==FactionOrder.PursuePlayer&&wing.playerTarget==0,FactionProof+"a hostile patrol chooses the actual nearby outdoor player");
                FactionWar.Tick(w,1,player,false);
                Check(wing.order!=FactionOrder.PursuePlayer,FactionProof+"the same patrol cannot pursue a player now in a different space");
            }
            {
                var w=FixtureWar();// The first squad leaves on a hunt at tick 1. Test the patrol
                // still on guard, since an active mission retains its own orders.
                var hand=w.squads.First(t=>t.side==FactionId.SerpentsHand && t.nextOrder>2);
                var player=hand.position+Vector2.right*6;FactionWar.Tick(w,1,player,true);
                bool peaceful=hand.order!=FactionOrder.PursuePlayer;
                FactionWar.HitSquad(w,hand.id,4);FactionWar.Tick(w,1,player,true);
                Check(peaceful&&hand.hp<100&&hand.order==FactionOrder.PursuePlayer,FactionProof+"the Hand is not generically hostile but reacts when attacked");
            }
            {
                var w=FixtureWar();var raid=w.squads.First(t=>t.side==FactionId.Foundation);
                var hq=w.bases.First(b=>b.owner==FactionId.Chaos);
                // Fix only initial positions/orders. Actual waves damage the stronghold and cause its capture.
                hq.integrity=10;raid.position=hq.position;raid.order=FactionOrder.Raid;raid.target=hq.id;
                foreach(var squad in w.squads.Where(t=>t.side==FactionId.Chaos)){
                    squad.position=hq.position+Vector2.one*65;squad.waypoint=squad.position;squad.nextOrder=50;
                }
                FactionWar.Tick(w,1,FactionTestStart,false);
                bool damaged=hq.integrity<10&&hq.owner==FactionId.Chaos;
                // Pace may be tuned: require continuing real damage until capture, not a particular second.
                float prior=hq.integrity;int ticks=1;bool continuous=prior>0;
                while(hq.owner==FactionId.Chaos&&ticks<60){
                    FactionWar.Tick(w,1,FactionTestStart,false);ticks++;
                    if(hq.owner==FactionId.Chaos)continuous&=hq.integrity>0&&hq.integrity<prior;
                    prior=hq.integrity;
                }
                Debug.Log("Sector 17 staged siege: ticks="+ticks+" owner="+hq.owner+" fallen="+w.defeated[(int)FactionId.Chaos]);
                Check(damaged&&continuous&&hq.owner==FactionId.Foundation&&w.defeated[(int)FactionId.Chaos],
                    FactionProof+"actual ongoing siege damages the camp before capturing it and eliminating its founding side");
            }
            {
                var w=FixtureWar();var own=w.bases[(int)FactionId.Goc];
                FactionWar.ResolveCapture(w,own.id,FactionId.Foundation);
                bool captured=FactionWar.ResolveCapture(w,own.id,FactionId.Chaos);
                Check(captured&&own.owner==FactionId.Chaos&&!w.defeated[(int)FactionId.Foundation]&&w.bases[(int)FactionId.Foundation].owner==FactionId.Foundation,
                    FactionProof+"stealing a captured outpost alone never eliminates the owner of another surviving headquarters");
            }
        }

        void VerifyFactionTerrainCampaign(){
            // The production terrain callback rejects open water, obstructed town lots and damaged spans.
            // Simulate a copy so accelerated time cannot alter the player's actual runtime projection.
            var w=JsonUtility.FromJson<FactionWarSave>(WarBytes(state.factionWar));Vector2 start=FlatPoint(world.Base);
            int steps=0,moved=0;bool raid=false,unsafeStep=false;float firstCapture=-1;
            var advanced=new HashSet<int>();var phases=new HashSet<FactionObjectStatus>();
            for(;steps<3600;steps++){
                FactionWar.Tick(w,1,start,false,world.FactionStepAllowed,bridges:world.TryFactionGateOrCrossing);
                foreach(var unit in w.squads){
                    if(Vector2.Distance(unit.position,w.bases[(int)unit.side].position)>25)advanced.Add(unit.id);
                    raid|=unit.order==FactionOrder.Raid;
                    if((steps%32)==0&&unit.hp>0&&!world.FactionStepAllowed(unit.position))unsafeStep=true;
                }
                foreach(var a in w.anomalies)phases.Add(a.status);
                if(firstCapture<0&&w.defeated.Any(d=>d))firstCapture=w.clock;
                if(w.defeated.Count(d=>d)==3)break;
            }
            moved=advanced.Count;int sides=4-w.defeated.Count(d=>d);
            Debug.Log("Sector 17 actual terrain war: seed="+w.seed+" seconds="+w.clock+" firstHQ="+firstCapture+" survivingSides="+sides+
                " mobileSquads="+moved+" orders="+string.Join(",",w.squads.Select(t=>t.id+":"+t.order+"@"+t.position))+
                " outcomes="+string.Join(",",phases));
            Check(ValidWar(w,FactionProofSeed)&&!unsafeStep&&moved>=4&&raid&&phases.Contains(FactionObjectStatus.Carried),
                FactionProof+"squads traverse the actual world's dry terrain and ordinary bridges, carry objectives and launch raids");
            Check(firstCapture>=0&&sides<4,FactionProof+"an unassisted siege changes headquarters ownership on the actual generated map");
        }

        void VerifyFactionEquipment(){
            var w=state.factionWar;bool catalog=true,geometry=true,soundsOk=true,fx=true,bounds=true;
            var codes=new HashSet<string>();var labels=new HashSet<string>();
            foreach(var b in w.bases){
                var p=b.position;Teleport(new Vector3(p.x,world.Height(p.x,p.y)+.11f,p.y),0);RefreshFactionViews(true,.1f);
                var unit=w.squads.First(t=>t.side==b.owner);
                for(int member=0;member<2;member++){
                    var rig=factionActors[2*unit.id+member];if(!rig||!rig.gameObject.activeInHierarchy){geometry=false;continue;}
                    var spec=rig.Weapon;int variant=FactionVariant(unit.id,member);
                    var issued=FactionVisuals.Issue(unit.side,variant);
                    var repeat=FactionVisuals.Issue(unit.side,variant);
                    catalog&=RangedCatalog.TryGet(spec.Item,out var source)&&issued.Item==spec.Item&&repeat.Item==spec.Item&&
                        source.Code==spec.Code&&source.Label==spec.Label&&!string.IsNullOrEmpty(spec.Label);
                    codes.Add(spec.Code);labels.Add(spec.Label);
                    var model=rig.Held;var tip=rig.Muzzle;
                    geometry&=model&&model.transform.IsChildOf(rig.Root)&&tip&&model.Front==tip&&tip.IsChildOf(model.transform)&&
                        model.GetComponentsInChildren<MeshFilter>().Any(m=>m.sharedMesh&&m.sharedMesh.vertexCount>0)&&
                        model.GetComponentsInChildren<Renderer>().Any(r=>r.enabled&&r.gameObject.activeInHierarchy);
                    float reach=FactionFireReach(spec),damage=FactionContactDamage(spec),interval=FactionFireDelay(spec);
                    bounds&=reach>0&&reach<=spec.Range+.01f&&damage>0&&interval>0;
                    var soundA=FactionReportClip(spec,0);var soundB=FactionReportClip(spec,1);
                    var clipA=clips.TryGetValue(soundA,out var knownA)?knownA:null;
                    var clipB=clips.TryGetValue(soundB,out var knownB)?knownB:null;
                    soundsOk&=soundA=="fire-"+spec.Code+"-0"&&soundB=="fire-"+spec.Code+"-1"&&
                        clipA&&clipA.samples>0&&clipB&&clipB.samples>0;
                    if(!tip){fx=false;continue;}
                    var from=tip.position;int head=surfaceHead;
                    bool tooFar=FactionVolley(unit.id,member,from+Vector3.up*(reach+5));
                    bool fired=FactionVolley(unit.id,member,from+Vector3.up*1.6f+rig.Root.forward*.2f);
                    var emitter=surfaceVoices[head%surfaceVoices.Length];
                    fx&=!tooFar&&fired&&surfaceHead==head+1&&emitter&&emitter.spatialBlend>.5f&&emitter.clip&&
                        (emitter.clip==clipA||emitter.clip==clipB)&&Vector3.Distance(emitter.transform.position,tip.position)<.02f;
                }
            }
            Check(catalog&&codes.Count==8&&labels.Count==8,FactionProof+"the two issued variants per faction are eight distinct existing, named inventory items; selection is stable");
            Check(geometry,FactionProof+"each patrol member holds a visible mesh with the original inventory model's front attachment");
            Check(bounds,FactionProof+"the game's encounter range is bounded by the equipped item's catalogue range, with positive game damage and cooldown");
            Check(soundsOk,FactionProof+"both existing game report samples load for every equipped item by its catalogue code");
            Check(fx,FactionProof+"the real NPC presentation emits its own spatial report at the attachment on its held item");
        }

        void VerifyFactionProjection(){
            var w=state.factionWar;var meshes=new HashSet<Mesh>();var topology=new HashSet<int>();
            bool baseArt=true,soldiers=true,animated=true,pads=true,terminals=true;FactionNpcRig last=null;
            foreach(var b in w.bases){
                Vector2 p=b.position;float y=world.Height(p.x,p.y);
                bool validSite=world.CanPlaceFactionBase(p);
                float rise=Mathf.Abs(y-world.Height(p.x+5,p.y-4));
                if(!validSite||rise>=.1f)Debug.Log($"Faction pad {b.id} at {p}: placement={validSite}, level delta={rise}, object={world.CanPlaceFactionObject(p)}, outpost={world.HasOutpost(b.id)}");
                pads&=validSite&&rise<.1f;
                Teleport(new Vector3(p.x,y+.3f,p.y),0);RefreshFactionViews(true,.1f);
                var view=factionBases[b.id];
                baseArt&=view&&view.gameObject.activeInHierarchy&&view.GetComponentsInChildren<Renderer>().Length>0&&
                    view.GetComponentsInChildren<Interaction>().Any(i=>i.Code=="fw/base");
                var sign=factionSigns[b.id];bool used=false;
                if(sign){
                    var signPos=sign.transform.position;
                    foreach(var offset in new[]{Vector3.forward*1.35f,Vector3.right*1.15f,Vector3.left*1.15f}){
                        var groundPoint=signPos+offset;groundPoint.y=world.Height(groundPoint.x,groundPoint.z)+.09f;
                        Teleport(groundPoint,180);eye.transform.rotation=Quaternion.LookRotation(signPos-eye.transform.position);
                        Physics.SyncTransforms();var focused=FindInteraction();
                        if(focused!=sign)continue;
                        notice="";AdvanceInteraction(focused,true,true,1);
                        used=notice.Contains(FactionWar.Name(b.owner))&&notice.Contains("%");if(used)break;
                    }
                }
                terminals&=used;
                var pawn=factionActors.FirstOrDefault(r=>r&&r.gameObject.activeInHierarchy&&
                    r.GetComponent<FactionSoldier>()&&w.squads[r.GetComponent<FactionSoldier>().Squad].side==b.owner);
                if(!pawn){soldiers=false;continue;}last=pawn;
                var skin=pawn.GetComponentInChildren<SkinnedMeshRenderer>();
                if(!skin||!skin.sharedMesh){soldiers=false;continue;}
                meshes.Add(skin.sharedMesh);topology.Add(skin.sharedMesh.vertexCount);
                soldiers&=skin.bones.Length>=8&&skin.sharedMesh.vertexCount>=250&&skin.sharedMaterial&&pawn.Head&&
                    pawn.GetComponentInChildren<Collider>();
                var hip=skin.bones[7];pawn.SetPose(0f,true);var rot=hip.localRotation;
                pawn.SetPose(Mathf.PI*.5f,true);animated&=Quaternion.Angle(rot,hip.localRotation)>10f;
            }
            Check(pads,FactionProof+"the four actual generated camp sites meet terrain exclusions and have flat accessible pads");
            Check(baseArt,FactionProof+"approaching each camp streams real labelled interactable structures, not only map markers");
            Check(terminals,FactionProof+"the real player interaction ray and F action read the current owner and defence at all four entrances");
            Check(soldiers&&meshes.Count==4&&topology.Count>=2,FactionProof+"four visually distinct faction meshes provide actual skinned collidable patrol actors (not one recoloured mesh)");
            Check(animated&&meshes.Count==4,FactionProof+"the real gameplay skeletons move their legs between two walking poses");
            RefreshFactionViews(false,.1f);
            Check(!last||!last.gameObject.activeInHierarchy,FactionProof+"leaving the outdoor space hides the streamed patrols");
            RefreshFactionViews(true,.1f);
            var active=factionActors.FirstOrDefault(r=>r&&r.gameObject.activeInHierarchy&&r.GetComponent<FactionSoldier>());
            if(!active){Check(false,FactionProof+"outdoor patrol returns after indoor hide");return;}
            var unit=w.squads[active.GetComponent<FactionSoldier>().Squad];
            var col=active.GetComponentInChildren<Collider>();float before=unit.hp;
            Check(col&&HitFactionCollider(col,7,active.transform.position)&&Mathf.Abs(before-unit.hp-7)<.01f,
                FactionProof+"hitting the streamed NPC collider damages exactly its authoritative squad");
            var obj=w.anomalies.First(a=>a.code=="131");var at=obj.position;
            Teleport(new Vector3(at.x,world.Height(at.x,at.y)+.4f,at.y),0);RefreshFactionViews(true,.1f);
            var monster=factionSpecimens[obj.id];var feet=monster?monster.GetComponent<CharacterController>():null;
            bool wild=monster&&monster.gameObject.activeInHierarchy&&feet&&feet.enabled&&
                factionObjects[obj.id].GetComponentsInChildren<Interaction>().Any(i=>i.Code=="fw/object");
            var cell=w.bases[(int)FactionId.Foundation];obj.baseId=cell.id;obj.status=FactionObjectStatus.Held;at=cell.position;
            Teleport(new Vector3(at.x,world.Height(at.x,at.y)+.4f,at.y),0);RefreshFactionViews(true,.1f);
            bool held=monster&&monster.gameObject.activeInHierarchy&&feet&&!feet.enabled&&
                Vector2.Distance(FlatPoint(monster.transform.position),at)<14;
            obj.baseId=-1;obj.status=FactionObjectStatus.Destroyed;RefreshFactionViews(true,.1f);
            Check(wild&&held&&!monster.gameObject.activeInHierarchy,FactionProof+"a real SCP is active in the field, restrained in containment and absent when destroyed");
        }

        IEnumerator VerifyFactionWarSafely(){
            var check=VerifyFactionWar();
            try{
                while(true){
                    bool next;object current=null;
                    try{next=check.MoveNext();if(next)current=check.Current;}
                    catch(Exception failure){Check(false,FactionProof+"fixture threw "+failure);next=false;}
                    if(!next)yield break;yield return current;
                }
            }finally{(check as IDisposable)?.Dispose();}
        }

        // Test actual persisted schema backwards and forwards, not just memory or the DTO alone.
        IEnumerator VerifyFactionWar(){
            if(!verifying||!Application.isBatchMode||!SaveDisk.TestMode||started||lan!=null){Check(false,FactionProof+"requires a clean isolated standalone world");yield break;}
            VerifyFactionPlans();VerifyFactionPolicies();VerifyFactionCapture();VerifyFactionAutonomy();VerifyFactionFieldOrders();
            var oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-Factions-"+Guid.NewGuid().ToString("N"));
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
                // Real flat legacy JSON; the faction field is absent (not merely null).
                Directory.CreateDirectory(SaveDisk.SlotTestDirectory);
                string json="{\"version\":1,\"seed\":"+FactionProofSeed+",\"role\":"+AntiMemory+
                    ",\"mapVersion\":1,\"terrainVersion\":4,\"shopVersion\":1,\"bridgeStyleVersion\":1,\"urbanStyleVersion\":2,\"worldLayoutVersion\":3,"+
                    "\"secured\":37,\"pack\":[1,2,1,0,0,0,0,0,0,0,0,0],\"ranks\":[0,0,0],\"clearance\":[false,false,false,false],"+
                    "\"locker\":[0,0,0,0,0],\"known\":[],\"found\":[],\"notes\":[],\"encounters\":[],\"doses\":[],\"devices\":[]}";
                string original=Path.Combine(SaveDisk.SlotTestDirectory,"expedition-"+FactionProofSeed+".json");
                File.WriteAllText(original,json);
                bool legacy=SaveDisk.ReadSlot(1).Imported;
                OpenWorldSlots();legacy=legacy&&SelectWorldSlot(1)&&started;
                Check(legacy&&File.ReadAllText(original)==json&&state.secured==37&&ValidWar(state.factionWar,FactionProofSeed),FactionProof+"a real legacy slot enters the game with its previous progress and a valid generated war");
                if(!legacy||!ValidWar(state.factionWar,FactionProofSeed))yield break;
                Open(null);yield return null;
                VerifyFactionTerrainCampaign();
                VerifyFactionEquipment();VerifyFactionProjection();
                var savedWar=state.factionWar;var target=savedWar.bases.First(b=>b.creator==FactionId.Foundation);
                bool route=TryPinWarBase(target.id)&&TryFactionPinLabel(out string first)&&first.Contains(FactionWar.Name(target.owner));
                var yard=factionCamps[target.id];var mast=yard?yard.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m=>m.name=="Colours hoist"):null;
                var beforeBanner=mast?mast.sharedMesh:null;
                bool resolved=FactionWar.ResolveCapture(savedWar,target.id,FactionId.Chaos);
                RefreshFactionViews(true,.1f);
                Check(mast&&beforeBanner&&mast.sharedMesh!=beforeBanner&&factionCamps[target.id]==yard&&factionFlags[target.id]==FactionId.Chaos,
                    FactionProof+"the existing camp changes its physical banner after capture without replacing its buildings");
                Check(route&&TryFactionPinLabel(out string updated)&&updated.Contains(FactionWar.Name(FactionId.Chaos))&&pinned,
                    FactionProof+"the same atlas destination continues to point to a captured base under its new owner's name");
                bool stored=WriteCurrentCheckpoint();var disk=SaveDisk.ReadSlot(1);
                Check(resolved&&stored&&disk.Occupied&&disk.State.secured==37&&ValidWar(disk.State.factionWar,FactionProofSeed)&&
                    WarBytes(disk.State.factionWar)==WarBytes(savedWar),FactionProof+"production checkpoint round-trips the campaign state, ownership and casualties without losing world progress");
                BackToTitle();OpenWorldSlots();bool loaded=SelectWorldSlot(1)&&started;
                Check(loaded&&state.secured==37&&state.factionWar.defeated[(int)FactionId.Foundation]&&
                    state.factionWar.bases.First(b=>b.id==target.id).owner==FactionId.Chaos,
                    FactionProof+"reopening the same saved slot does not resurrect a defeated side or reset ownership");
            }finally{if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;}
        }
    }
}
