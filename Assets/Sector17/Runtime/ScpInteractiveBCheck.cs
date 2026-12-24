using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string InteractiveBProof="SCP interactive B: ";
        IEnumerator VerifyScpInteractiveB()
        {
            const int seed=874321;
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);yield return null;
            bool Aim(Interaction use)
            {
                if(!use)return false;Open(null);
                foreach(var direction in new[]{Vector3.back,Vector3.forward,Vector3.left,Vector3.right})
                    if(NoclipGroundAt(use.transform.position+direction*1.35f,out var feet)&&TransportAim(use,feet))return true;
                return false;
            }
            bool Use(Interaction use)
            {if(!Aim(use))return false;AdvanceInteraction(FindInteraction(),true,true,.05f);return true;}
            const string labKey="QA/scp-b-lab";
            MoveTo(Location.Laboratory,labKey);
            var machine914=interior.First914();
            Check(machine914&&machine914.Control&&machine914.Intake&&machine914.Output,
                InteractiveBProof+"existing 914 rendered station has separate actual intake/output interactions");
            if(!machine914)yield break;
            Check(machine914.InToken&&machine914.OutToken&&Vector3.Distance(machine914.Intake.transform.position,machine914.Output.transform.position)>1.5f&&interior.Imported294Count>0,
                InteractiveBProof+"full-scale procedural 914 booths with distinct interaction and existing 294 model retained");
            Check(Use(machine914.Intake)&&panel==Panel.Workbench,InteractiveBProof+"F on intake opens mode-selecting workbench");
            int food=Supplies.Slot("food"),bandage=Supplies.Slot("bandage");
            state.pack[food]=Mathf.Max(state.pack[food],2);int before=state.pack[food],bandages=state.pack[bandage];
            var stable=machine914.StableKey;
            Check(Set914Mode(machine914.Intake,2)&&Insert914(machine914.Intake)&&state.pack[food]==before-1&&
                Read914(stable)?.phase==1&&machine914.InToken.gameObject.activeSelf&&!machine914.OutToken.gameObject.activeSelf,
                InteractiveBProof+"1:1 paid physical input committed once");
            Check(!Insert914(machine914.Intake)&&!Set914Mode(machine914.Intake,4),
                InteractiveBProof+"occupied intake refuses duplicate spend or mode switch");
            Check(Process914(machine914.Intake)&&!Process914(machine914.Intake)&&Read914(stable)?.phase==2&&
                machine914.OutToken.gameObject.activeSelf,
                InteractiveBProof+"machine processes exact once and output token appears");
            Open(null);
            Check(Use(machine914.Output)&&state.pack[bandage]==bandages+1&&Read914(stable)?.phase==0&&
                !machine914.OutToken.gameObject.activeSelf,
                InteractiveBProof+"F on actual output grants correct item once");
            Check(Use(machine914.Output)&&state.pack[bandage]==bandages+1,
                InteractiveBProof+"empty output cannot duplicate rewards");
            Check(Use(machine914.Intake)&&Set914Mode(machine914.Intake,2)&&Insert914(machine914.Intake)&&
                WriteCurrentCheckpoint(),InteractiveBProof+"paid input checkpointed before leaving");
            Begin(seed,-1,respawn:true);MoveTo(Location.Laboratory,labKey);
            machine914=interior.First914();
            Check(machine914&&Read914(machine914.StableKey)?.phase==1&&machine914.InToken.gameObject.activeSelf,
                InteractiveBProof+"Continue restores locked intake rather than returning spent material");
            if(machine914&&Aim(machine914.Intake)){Process914(machine914.Intake);Use(machine914.Output);}

            // The existing isolated lab/world fixture verifies the real upgraded inventory and power paths.
            if(machine914&&Aim(machine914.Intake)){
                var station=machine914.Intake;int cell=Supplies.Slot("cell"),scrap=Supplies.Slot("scrap"),sample=Supplies.Slot("sample");
                state.pack[cell]=2;state.pack[scrap]=0;state.pack[sample]=4;
                Check(Set914Mode(station,3)&&Set914Recipe(station,4)&&!Insert914(station)&&state.pack[cell]==2,
                    InteractiveBProof+"unsupported payment does not consume inventory");
                state.pack[scrap]=2;
                Check(Insert914(station)&&state.pack[cell]==1&&state.pack[scrap]==1&&Cancel914(station)&&state.pack[cell]==2&&state.pack[scrap]==2,
                    InteractiveBProof+"cancel paid input atomically returns all materials");
                Check(Insert914(station),InteractiveBProof+"fine battery cycle loads actual cell and scrap");
                relayDown=true;Check(!Process914(station)&&Read914(machine914.StableKey).phase==1,InteractiveBProof+"power loss leaves paid input safely locked");relayDown=false;blackout=0;
                Check(Process914(station)&&Collect914(station)&&state.pack[cell]==3&&state.pack[scrap]==1&&!Collect914(station),
                    InteractiveBProof+"fine yields exactly two cells once, zero duplication");
                state.pack[Supplies.Flashlight]=1;state.pack[cell]=4;state.pack[scrap]=10;state.pack[sample]=4;
                Check(Set914Recipe(station,5)&&Insert914(station)&&Process914(station)&&Collect914(station)&&ClockworkFlash==1&&ClockworkTorchRange==30&&ClockworkTorchDrain<1&&!Insert914(station),
                    InteractiveBProof+"flashlight calibration changes actual range/drain, cannot repeat tier");
                Check(Set914Recipe(station,6)&&Insert914(station)&&Process914(station)&&Collect914(station)&&ClockworkScanner==1&&ClockworkScanRange==32&&ClockworkScanCost==12,
                    InteractiveBProof+"scanner calibration changes actual range and energy cost");
                state.clearance=new bool[4];state.pack[cell]=3;state.pack[scrap]=6;state.pack[sample]=3;
                Check(Set914Recipe(station,7)&&!Insert914(station),InteractiveBProof+"cannot create first department credential from nothing");
                state.clearance[0]=true;Check(Insert914(station)&&Process914(station)&&Collect914(station)&&state.clearance[1]&&!state.clearance[2],
                    InteractiveBProof+"one actual previously locked department is granted");
                int failures=0;for(int n=1;n<=1000;n++)if(ClockworkRiskFailure(seed,machine914.StableKey,n))failures++;
                Check(failures>180&&failures<320&&ClockworkRiskFailure(seed,machine914.StableKey,77)==ClockworkRiskFailure(seed,machine914.StableKey,77),
                    InteractiveBProof+"very fine risk bounded and checkpoint-deterministic");
            }

            MoveTo(Location.Vault,"QA/scp-b-vault");var room=interior;
            var coffin=room.FindInteractiveScp("895");var glasses=room.FindInteractiveScp("178");
            var gasmask=room.FindInteractiveScp("1499");var bell=room.FindInteractiveScp("662");
            var paper=room.FindInteractiveScp("012");var pizza=room.FindInteractiveScp("458");
            Check(coffin&&glasses&&gasmask&&bell&&paper&&pizza,InteractiveBProof+"six new clickable exhibits, preserved B3 geometry");
            if(!coffin||!glasses||!gasmask||!bell||!paper||!pizza)yield break;
            Check(coffin.HasImportedVisual&&glasses.HasImportedVisual&&gasmask.HasImportedVisual&&bell.HasImportedVisual&&
                paper.HasImportedVisual&&pizza.HasImportedVisual,InteractiveBProof+"all six actual exhibits have licensed imported Resources prefab visuals");
            int feed=room.Feeds.FindIndex(f=>f.Lens==room.Coffin895Lens);
            Check(feed>=0,InteractiveBProof+"dedicated actual coffin CCTV lens");
            if(feed>=0)
            {
                Open(Panel.Security);feedIndex=feed;nextFeed=0;relayDown=false;blackout=0;
                RefreshSecurity();Check(feedTexture&&feedTexture.IsCreated()&&Active895,
                    InteractiveBProof+"actually rendered selected 895 CCTV activates low-frequency glitch");
                blackout=2;Check(!Active895,InteractiveBProof+"power loss immediately stops selected-feed glitch");blackout=0;Open(null);
            }
            Check(Use(glasses.Use)&&Wearing178,InteractiveBProof+"actual glasses interaction enables separate equipment visibility");
            var ghost=room.SpawnAt(room.Entrance+Vector3.forward*3,"178",Array.Find(Profiles,p=>p.code=="178"));
            ghost.TestSpawn=true;ghost.Tick(this,room,false,.02f);
            Check(ghost.GetComponent<CharacterController>().enabled,InteractiveBProof+"178-1 is active only with glasses equipped");
            Check(Use(glasses.Use)&&!Wearing178,InteractiveBProof+"remove real glasses through interaction");
            ghost.Tick(this,room,false,.02f);
            Check(!ghost.GetComponent<CharacterController>().enabled,
                InteractiveBProof+"invisible 178 does not create an invisible collision obstacle");
            Destroy(ghost.gameObject);

            if(Aim(gasmask.Use))
            {
                var oldRoom=interior;var oldPos=PlayerPosition;
                Check(Wear1499(gasmask.Key)&&location==Location.Anomaly1499&&wearing1499&&!LanActive,
                    InteractiveBProof+"safe separate solo 1499 dimension, not reused 106 Pocket");
                Check(interior?.Tower1499!=null&&interior.Tower1499.LayoutConnected(),InteractiveBProof+"1499 six-floor route graph, three clues, five buttons and reward built");
                Check(!Scp1499Tower.AttackReady(7.99f)&&Scp1499Tower.AttackReady(8f)&&
                    Scp1499Tower.PursuitFactor(false,false)==1f&&Scp1499Tower.PursuitFactor(true,false)==.5f&&
                    Scp1499Tower.PursuitFactor(false,true)==.25f,InteractiveBProof+"1499 timing and stair/puzzle speed boundaries");
                Check(Ring714DamageRule(24f,true)==1f&&Ring714DamageRule(0,true)==0&&Ring714DamageRule(24f,false)==24f&&
                    Ring714MoveRule(0,true)==.5f&&Ring714MoveRule(2,true)==.25f&&Ring714MoveRule(2,false)==1,
                    InteractiveBProof+"714 positive damage and movement rules");
                var tower=interior?.Tower1499;
                if(tower!=null)
                {
                    bool clues=true;for(int i=0;i<3;i++)clues &= Use(tower.ProofClue(i));
                    Check(clues&&tower.ReadCount==3,InteractiveBProof+"1499 symbols reachable by actual interaction rays");
                    bool cipher=true;for(int i=0;i<3;i++)cipher &= Use(tower.ProofCorrectButton(i));
                    Check(cipher&&tower.PuzzleSolved,InteractiveBProof+"1499 correct physical symbol sequence opens the safe");
                    int ringBefore=state.pack[Supplies.Scp714];
                    Check(Use(tower.ProofReward)&&state.pack[Supplies.Scp714]==ringBefore+1&&InteractiveScpState.ring714Claimed&&
                        known.Contains("1499")&&known.Contains("714"),InteractiveBProof+"1499 actual safe grants unique 714 and both dossiers");
                    Check(Use(tower.ProofReward)&&state.pack[Supplies.Scp714]==ringBefore+1,InteractiveBProof+"1499 safe cannot pay twice");
                }
                Check(!LanHost(27817),InteractiveBProof+"new Location cannot leak into older LAN protocol");
                Check(Remove1499()&&interior==oldRoom&&Vector3.Distance(PlayerPosition,oldPos)<.2f,
                    InteractiveBProof+"removing mask restores original room and exact return point");
            }
            else Check(false,InteractiveBProof+"1499 physical station reachable");
            room=interior;
            bell=room.FindInteractiveScp("662");
            Check(Use(bell.Use)&&active662&&active662.Body,InteractiveBProof+"ring actual bell stages one collidable local helper");
            var bellClip=Resources.Load<AudioClip>("Sector17/SCPInteractive/662Bell");
            var bellEmitter=bell.GetComponent<AudioSource>();
            Check(bellClip&&bellClip.length>.08f&&bellClip.channels==1&&bellClip.frequency>=22050&&bellEmitter&&
                bellEmitter.clip==bellClip&&bellEmitter.spatialBlend>.99f&&!bellEmitter.loop&&bellEmitter.isPlaying,
                InteractiveBProof+"physical ringing plays the actual imported CC0 bell recording once from its 3D station");
            var helper=active662;
            if(helper)
            {
                Check(helper.HasImportedRig&&helper.ImportedVisual.GetComponentInChildren<SkinnedMeshRenderer>(true)&&
                    helper.Rig.runtimeAnimatorController.animationClips.Length>=3,
                    InteractiveBProof+"662 helper uses the real rigged imported visual and authored animation controller");
                // Move the real player onto a free route farther from the helper. Observe actual CharacterController
                // displacement and the live Animator parameter/state through normal gameplay time, not mocked events.
                bool route=false;Open(null);
                foreach(var dir in new[]{Vector3.forward,Vector3.back,Vector3.right,Vector3.left})
                {
                    if(!NoclipGroundAt(helper.transform.position+dir*4.2f,out var feet)||
                        Vector3.Distance(feet,helper.transform.position)<3.3f||Physics.Linecast(helper.transform.position+Vector3.up*.85f,
                            feet+Vector3.up*.85f,1<<8,QueryTriggerInteraction.Ignore))continue;
                    Teleport(feet,0);Physics.SyncTransforms();route=true;break;
                }
                Check(route,InteractiveBProof+"helper has an actual clear route to player");
                Vector3 helperStart=helper.transform.position;bool movingClip=false;
                float until=Time.realtimeSinceStartup+4.5f;
                while(route&&helper&&Time.realtimeSinceStartup<until)
                {
                    if(helper.HasImportedRig&&helper.ActualMoveSpeed>.4f&&helper.Rig.GetFloat("Speed")>.2f&&
                        helper.Rig.GetCurrentAnimatorStateInfo(0).shortNameHash==Animator.StringToHash("Walk"))
                    {movingClip=true;break;}
                    yield return null;
                }
                Check(helper&&movingClip&&Vector3.Distance(helperStart,helper.transform.position)>.12f,
                    InteractiveBProof+"real helper walks toward player under collider and the actual Walk animation is active");
                if(helper&&Aim(helper.Use))
                {
                    bool greeting=false;until=Time.realtimeSinceStartup+2.5f;
                    while(helper&&Time.realtimeSinceStartup<until)
                    {if(helper.Greeted&&helper.Greeting){greeting=true;break;}yield return null;}
                    Check(greeting,InteractiveBProof+"approach triggers the real Greet animation once at conversational distance");
                    // Re-aim because the helper may have turned/moved during the actual greeting frames.
                    Check(Aim(helper.Use)&&Reward662(helper)&&InteractiveScpState.received662.Contains(bell.Key),
                        InteractiveBProof+"helper delivers one capacity-checked saved supply");
                }
                else Check(false,InteractiveBProof+"helper physically approachable");
            }
            paper=room.FindInteractiveScp("012");
            if(Aim(paper.Use))
            {
                var target=paper.Visual.transform.position;eye.transform.LookAt(target);
                float e=energy;TickInteractiveB(.8f);
                Check(InteractiveScpState.influence012>0&&energy<e,
                    InteractiveBProof+"gazing at abstract nonmusical document applies psychological gameplay pressure");
                eye.transform.rotation=Quaternion.LookRotation(-eye.transform.forward,Vector3.up);float old=InteractiveScpState.influence012;
                TickInteractiveB(1f);
                Check(InteractiveScpState.influence012<old,InteractiveBProof+"looking away reduces 012 effect");
            }
            pizza=room.FindInteractiveScp("458");int supplies=state.pack[food];
            Check(Use(pizza.Use)&&state.pack[food]==supplies+1,InteractiveBProof+"458 real interaction grants food with finite rate");
            Check(Use(pizza.Use)&&state.pack[food]==supplies+1,InteractiveBProof+"repeated 458 interaction respects persisted cooldown");
            yield return null;
        }
    }
}