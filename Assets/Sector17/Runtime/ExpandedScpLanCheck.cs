using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ExpandedLanTag="SC081_";
        ExpandedScpAccess ExpandedLanDevice(string part)=>interior==null?null:
            Array.Find(interior.Structure.GetComponentsInChildren<ExpandedScpAccess>(true),x=>x.Part==part);
        bool ExpandedLanGate(string part,bool open)
        {
            var a=ExpandedLanDevice(part);
            if(!a||a.Gate==null||a.Gate.Open!=open)return false;
            Physics.SyncTransforms();
            var t=interior.Structure;
            float z=part=="gate-lcz"?Interior.ExpandedLczBoundary:Interior.ExpandedHczBoundary;
            var ray=new Ray(t.TransformPoint(new Vector3(0,1.25f,z-1.6f)),t.forward);
            bool blocked=Physics.Raycast(ray,out var hit,3.2f,1<<8,QueryTriggerInteraction.Ignore);
            return open?!blocked:blocked&&hit.collider.transform.IsChildOf(a.transform);
        }
        bool ExpandedLanClosedRt(string id,float z)
        {
            var p=interior.Structure.TransformPoint(new Vector3(0,.06f,z));
            var target=new RtDestination(id,id,p,p,world,interior,true);
            var prior=PlayerPosition;
            bool hidden=!GetRtDestinations().Any(d=>d.Id==id);
            bool probeDenied=!TryGetRtLanding(target,out _,out string probeReason);
            bool teleportDenied=!TryTeleportRt(target,out string tpReason);
            bool stationary=(PlayerPosition-prior).sqrMagnitude<.01f;
            Debug.Log($"081 LAN closed RT {id}: hidden={hidden} probeDenied={probeDenied} teleportDenied={teleportDenied} stationary={stationary} prior={prior} actual={PlayerPosition} probe={probeReason} tp={tpReason}");
            return hidden&&probeDenied&&teleportDenied&&stationary;
        }
        bool ExpandedLanAim(Interaction action)
        {
            if(!action||!action.gameObject.activeInHierarchy||!LootStandingRay(action,out var feet)||
                !LootAim(action,feet)||FindInteraction(false)!=action)return false;
            UpdateLanPose();return true;
        }
        bool ExpandedLanPress(Interaction action)
        {
            if(!action||FindInteraction(false)!=action)return false;
            AdvanceInteraction(action,true,true,.02f);
            if(action.Hold>0&&holding==action)AdvanceInteraction(action,false,true,4+action.Hold);
            UpdateLanPose();return true;
        }
        IEnumerator VerifyExpandedScpLan(bool host)
        {
            if(!SaveDisk.TestMode||!verifying||lan!=null){Check(false,"081 LAN: isolated QA only");yield break;}
            int port=0;foreach(var arg in Environment.GetCommandLineArgs())
                if(arg.StartsWith("-sector17-lan-port=",StringComparison.Ordinal))int.TryParse(arg.Substring(19),out port);
            if(port<1024||port>65535){Check(false,"081 LAN: explicit loopback port required");yield break;}
            const int seed=781433;
            string oldDir=SaveDisk.SlotTestDirectory,isolated=Path.Combine(Application.temporaryCachePath,"PlayerCheck","ExpandedLAN-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=isolated;
            bool oldCreative=creativeMode;
            Vector3 site=default;ResearchBlock block=null;Interior wing=null,vault=null;
            string wingSpace=null,vaultSpace=null,key=null;Vector3 panel=default,wingEntry=default,vaultEntry=default;
            LanPeer Remote()=>LanRoster.FirstOrDefault(x=>x.Id!=LanSelfId);
            bool Chat(string m)=>lanLines.Exists(x=>x.Body==ExpandedLanTag+m);
            bool A(bool ok,string label){Check(ok,"081 LAN: "+label);return ok;}
            IEnumerator Wait(Func<bool> done,float seconds=40){double end=Time.realtimeSinceStartupAsDouble+seconds;while(!done()&&Time.realtimeSinceStartupAsDouble<end&&LanActive)yield return null;}
            IEnumerator JoinWait(Func<bool> done,float seconds=130){double end=Time.realtimeSinceStartupAsDouble+seconds;while(!done()&&Time.realtimeSinceStartupAsDouble<end)yield return null;}
            double sentAt=-10;
            IEnumerator Send(string m){
                while(Time.realtimeSinceStartupAsDouble-sentAt<.60)yield return null;sentAt=Time.realtimeSinceStartupAsDouble;
                bool sent=LanSendText(ExpandedLanTag+m);
                Debug.Log($"081 LAN send={m}:{sent} area={LanLocalArea} space={LanLocalSpace} pos={PlayerPosition}");
                if(!sent)A(false,"send "+m);
            }
            IEnumerator Hope(string m,Func<bool> real,float seconds=45){
                yield return Wait(()=>Chat(m)&&real(),seconds);
                var p=Remote();Debug.Log($"081 LAN await={m} chat={Chat(m)} actual={real()} peer={p?.Id} area={p?.Area} space={p?.Space} pos={p?.Position} outside={p?.Outside}");
            }
            bool Fresh(int area,string space,Vector3 position,float radius){
                var p=Remote();return p!=null&&lan.CarPoseFresh(p)&&p.Area==area&&p.Space==space&&Vector3.Distance(p.Position,position)<radius;
            }
            bool AtWing()=>wing!=null&&Fresh((int)Location.Wing,wingSpace,wingEntry,8)&&Remote().HadOutside;
            bool AtVault()=>vault!=null&&Fresh((int)Location.Vault,vaultSpace,vaultEntry,8)&&Remote().HadOutside;
            bool HostFlags(byte mask){
                if(key==null)return false;
                string[] parts={"card-lcz","gate-lcz","card-hcz","gate-hcz"};
                byte got=0;for(int n=0;n<parts.Length;n++)if(collected.Contains(ExpandedScpToken(key,parts[n])))got|=(byte)(1<<n);
                return got==mask;
            }
            bool GuestNoToken()=>HostFlags(0);
            byte WireMask()=>key!=null&&ExpandedScpWire.TryCell(key,out var cell)&&LanActive?
                ExpandedScpWire.Mask(lan.World.ExpandedScpProgress,cell):(byte)255;
            bool PeerBeyond(float boundary,float max)
            {
                var p=Remote();
                return p!=null&&p.Area==(int)Location.Wing&&p.Space==wingSpace&&lan.CarPoseFresh(p)&&
                    wing.ExpandedComplexZ(p.Position)>boundary+1.5f&&wing.ExpandedComplexZ(p.Position)<max;
            }
            bool OpenRt(string id,float min,float max)
            {
                var d=GetRtDestinations().FirstOrDefault(v=>v.Id==id);
                bool ok=false;Vector3 at=default;string why="absent";
                if(d!=null)ok=TryGetRtLanding(d,out at,out why);
                bool correct=ok&&wing.ExpandedComplexZ(at)>min&&wing.ExpandedComplexZ(at)<max;
                Debug.Log($"081 LAN open RT {id}: exists={d!=null} probe={ok} correct={correct} landing={at} reason={why}");
                return d!=null&&correct;
            }
            bool B1Panel(){
                if(!ExpandedScpEnterB1(site,out block))return false;
                state.clearance[0]=true;relayDown=false;blackout=0;
                var lower=FindDevice(interior.Structure,ActionKind.LowerLevel);
                if(!ExpandedLanAim(lower))return false;
                panel=PlayerPosition;return true;
            }
            bool EnterWing(){
                var lower=FindDevice(interior.Structure,ActionKind.LowerLevel);
                if(!ExpandedLanPress(lower)||!ExpandedScpActive)return false;
                wing=interior;wingSpace=LanLocalSpace;key=wing.ExpandedComplexKey;wingEntry=PlayerPosition;return true;
            }
            bool Use(string part){
                var a=ExpandedLanDevice(part);if(!a||!ExpandedScpUse(a.Use))return false;UpdateLanPose();return true;
            }
            bool ClosedWalk(float boundary){
                var t=wing.Structure;Teleport(t.TransformPoint(new Vector3(0,.06f,boundary-2)),0);
                for(int i=0;i<42;i++)controller.Move(t.forward*.13f+Vector3.down*.04f);
                Physics.SyncTransforms();UpdateLanPose();
                return wing.ExpandedComplexZ(PlayerPosition)<boundary-.12f;
            }
            bool OpenWalk(float boundary){
                var t=wing.Structure;
                // The exact same physically supported center aisle used by the
                // real solo V8 traversal (farther destination, not a weaker check).
                Teleport(t.TransformPoint(new Vector3(0,.06f,boundary-3)),0);
                var from=PlayerPosition;
                bool walked=WalkCampus(t,new Vector2(0,boundary+4));
                Physics.SyncTransforms();UpdateLanPose();
                float z=wing.ExpandedComplexZ(PlayerPosition);
                Debug.Log($"081 LAN open walk boundary={boundary:F2} from={t.InverseTransformPoint(from)} actual={t.InverseTransformPoint(PlayerPosition)} walked={walked} delta={z-(boundary-3):F3} controller={controller.enabled}");
                return walked&&z>boundary+3.65f;
            }
            bool FreightAim()=>ExpandedLanAim(FindDevice(wing.Structure,ActionKind.Freight));
            bool EnterVault(){
                if(!ExpandedLanPress(FindDevice(wing.Structure,ActionKind.Freight))||location!=Location.Vault)return false;
                vault=interior;vaultSpace=LanLocalSpace;vaultEntry=PlayerPosition;return vault.Resident049!=null&&vault.Resident096!=null;
            }
            try{
                if(host){
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                    verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=8;verifyNoStarterBase=true;
                    if(!A(OpenWildFixture(1,seed)&&state.worldLayoutVersion==8&&state.noStarterBase&&!world.HasStarterBase,"real V8 host no-base slot"))yield break;
                    site=world.Nearest(PlayerPosition,SiteKind.Laboratory);world.LoadAround(site,true);
                    // Host invite is made outside. Guest uses the original actual approved TP.
                    if(!A(StandingExteriorNear(site,out var feet),"host lab exterior safe footing"))yield break;
                    Teleport(feet,0);creativeMode=true;
                    if(!A(LanHost(port),"real loopback host started"))yield break;
                    Debug.Log($"Sector17 EXPANDED SCP LAN host ready {port} site={site}");
                    yield return Wait(()=>Remote()!=null,120);
                    if(!A(Remote()!=null,"actual peer roster"))yield break;
                    int id=Remote().Id,role=Remote().Origin;
                    yield return Send("READY");
                    yield return Hope("AT_LAB",()=>Fresh(0,"0",PlayerPosition,5),75);
                    if(!A(Chat("AT_LAB")&&Fresh(0,"0",PlayerPosition,5),"host sees actual approved exterior TP"))yield break;
                    if(!A(B1Panel(),"host real entrance/standing F aim at B1 lower panel"))yield break;
                    if(!A(EnterWing()&&ExpandedLanGate("gate-lcz",false)&&ExpandedLanGate("gate-hcz",false)&&HostFlags(0),"host real B2 initially closed"))yield break;
                    yield return Send("HOST_WING");
                    yield return Hope("GUEST_PANEL",()=>Fresh(0,"0",panel,4.2f),75);
                    if(!A(Chat("GUEST_PANEL")&&Fresh(0,"0",panel,4.2f),"strict canonical guest B1 pre-lift accepted"))yield break;
                    yield return Send("PANEL_ACK");yield return Hope("GUEST_WING",AtWing,60);
                    if(!A(Chat("GUEST_WING")&&AtWing(),"actual canonical guest B2 socket accepted with matching room and outside anchor"))yield break;
                    // Read-only observation of the original production validator. Never relax
                    // or replace its decision. Guest will actually transmit a forged pose.
                    int deniedWire=0,acceptedWire=0;
                    var originalPose=lan.ExpandedPose;
                    lan.ExpandedPose=(prior,candidate)=>{
                        bool pass=originalPose?.Invoke(prior,candidate)??true;
                        if(prior.Space==wingSpace&&candidate.Space==wingSpace&&wing.ExpandedComplexZ(candidate.Position)>Interior.ExpandedHczBoundary+1){
                            if(pass)acceptedWire++;else deniedWire++;
                        }
                        return pass;
                    };
                    yield return Send("WING_ACK");
                    yield return Hope("DENIED",()=>Remote()!=null&&Remote().Space==wingSpace&&lan.CarPoseFresh(Remote())&&HostFlags(0),50);
                    A(Chat("DENIED")&&HostFlags(0)&&ExpandedLanGate("gate-lcz",false)&&ExpandedLanGate("gate-hcz",false),"guest real F/direct RT do not mutate host gates or flags");
                    Debug.Log($"081 LAN forged pose observation denied={deniedWire} accepted={acceptedWire} remoteZ={(Remote()!=null?wing.ExpandedComplexZ(Remote().Position):float.NaN):F3} wire={WireMask()}");
                    if(!A(deniedWire>0&&acceptedWire==0&&Remote()!=null&&wing.ExpandedComplexZ(Remote().Position)<Interior.ExpandedLczBoundary,
                        "actual untrusted guest wire pose beyond locked HCZ was received and rejected by unmodified host validator"))yield break;
                    lan.ExpandedPose=originalPose;
                    if(!A(Use("card-lcz")&&HostFlags(1)&&WireMask()==1&&Use("gate-lcz")&&HostFlags(3)&&WireMask()==3,
                        "host actual card/reader commit LCZ and exact wire mask"))yield break;
                    yield return Wait(()=>ExpandedLanGate("gate-lcz",true));yield return Send("LCZ_DONE");
                    yield return Hope("LCZ_SEEN",()=>HostFlags(3)&&WireMask()==3&&PeerBeyond(9,37),55);
                    if(!A(Chat("LCZ_SEEN")&&HostFlags(3)&&WireMask()==3&&PeerBeyond(9,37),
                        "guest acknowledged synchronized LCZ and host independently sees fresh actual guest beyond LCZ, before HCZ"))yield break;
                    if(!A(Use("card-hcz")&&HostFlags(7)&&WireMask()==7&&Use("gate-hcz")&&HostFlags(15)&&WireMask()==15,
                        "host actual second card/reader commit HCZ and exact wire mask"))yield break;
                    yield return Wait(()=>ExpandedLanGate("gate-hcz",true));yield return Send("HCZ_DONE");
                    yield return Hope("FREIGHT_NEAR",()=>Remote()!=null&&Remote().Space==wingSpace&&lan.CarPoseFresh(Remote())&&
                        Vector3.Distance(Remote().Position,FindDevice(wing.Structure,ActionKind.Freight).transform.position)<3.5f,75);
                    if(!A(Chat("FREIGHT_NEAR")&&Remote()!=null&&Remote().Space==wingSpace&&lan.CarPoseFresh(Remote())&&
                        Vector3.Distance(Remote().Position,FindDevice(wing.Structure,ActionKind.Freight).transform.position)<3.5f,"host independently accepts canonical guest HCZ freight pose"))yield break;
                    if(!A(FreightAim()&&EnterVault(),"host enters original actual B3 freight/actors"))yield break;
                    yield return Send("FREIGHT_ACK");yield return Hope("GUEST_VAULT",AtVault,65);
                    if(!A(Chat("GUEST_VAULT")&&AtVault(),"host receives real guest B3 transition and same room ancestry"))yield break;
                    yield return Send("VAULT_ACK");yield return Hope("DEATH_OUTSIDE",()=>Remote()!=null&&Remote().Area==0&&Remote().Space=="0"&&
                        lan.CarPoseFresh(Remote())&&Vector3.Distance(Remote().Position,site)<80,65);
                    if(!A(Chat("DEATH_OUTSIDE")&&Remote()!=null&&Remote().Area==0&&HostFlags(15),"guest death returns real exterior without host progression mutation"))yield break;
                    yield return Send("DEATH_ACK");
                    yield return Hope("RETURN_PANEL",()=>Fresh(0,"0",panel,4.2f),75);
                    if(!A(Chat("RETURN_PANEL")&&Fresh(0,"0",panel,4.2f),"same guest canonical B1 panel after death"))yield break;
                    yield return Send("RETURN_ACK");yield return Hope("RETURN_WING",AtWing,55);
                    if(!A(Chat("RETURN_WING")&&AtWing(),"reentered canonical original B2 after death"))yield break;
                    yield return Send("RETURN_WING_ACK");yield return Wait(()=>LanRoster.Count==1,60);
                    if(!A(LanRoster.Count==1&&LanActive&&HostFlags(15),"clean disconnect keeps host and flags"))yield break;
                    // Rejoin spawns exterior; host must return there for ordinary approved TP.
                    health=0;Lose();TryContinuousRespawn();yield return Wait(()=>!ContinuousRespawnPending&&health>0&&!Indoor,35);world.LoadAround(site,true);
                    if(StandingExteriorNear(site,out feet))Teleport(feet,0);
                    yield return Hope("REJOIN",()=>Remote()!=null&&Remote().Id==id&&Remote().Origin==role,120);
                    if(!A(Chat("REJOIN")&&Remote()!=null&&Remote().Id==id&&Remote().Origin==role,"rejoin retains actual peer identity and origin"))yield break;
                    yield return Send("REJOIN_ACK");yield return Hope("REJOIN_PANEL",()=>Fresh(0,"0",panel,4.2f),80);
                    if(!A(Chat("REJOIN_PANEL")&&Fresh(0,"0",panel,4.2f),"rejoined actual canonical panel"))yield break;
                    yield return Send("REJOIN_PANEL_ACK");yield return Hope("REJOIN_WING",AtWing,55);
                    A(Chat("REJOIN_WING")&&AtWing()&&HostFlags(15),"rejoined original B2 room hash and host flags");
                    yield return Send("REJOIN_WING_ACK");yield return Wait(()=>LanRoster.Count==1,50);
                    var saved=SaveDisk.ReadSlot(1).State;
                    A(saved!=null&&new[]{"card-lcz","gate-lcz","card-hcz","gate-hcz"}.All(p=>saved.found.Contains(ExpandedScpToken(key,p))),"host actual checkpoint includes all four flags");
                }else{
                    var fixture=SlotFixtureSave(seed,47);fixture.worldLayoutVersion=7;fixture.mapVersion=1;fixture.terrainVersion=4;fixture.shopVersion=fixture.bridgeStyleVersion=1;fixture.urbanStyleVersion=4;fixture.noStarterBase=true;fixture.found.Add("guest-local-v7-sentinel");
                    if(!A(SaveDisk.CreateSlot(3,fixture)&&SaveDisk.Write(fixture)&&MakeSurvivalLanSoloFogSentinel(seed),"prior same-seed V7 save and real solo map journal"))yield break;
                    var baseline=SurvivalLanFiles(isolated);string endpoint="127.0.0.1:"+port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if(!A(baseline.Count>=5&&baseline.ContainsKey("/expedition-"+seed+".json")&&baseline.ContainsKey("/world-slots-v1/slot-03/checkpoint.json")&&baseline.ContainsKey("/field-maps/solo-"+seed+".bin"),"captures prior save SHAs"))yield break;
                    bool joined=LanJoin("127.0.0.1",port);yield return JoinWait(()=>started&&LanActive&&lanGuestWorld&&Chat("READY"));
                    if(!A(joined&&started&&LanActive&&lanGuestWorld&&state.worldLayoutVersion==8&&state.noStarterBase&&!world.HasStarterBase&&Chat("READY"),"real V8 welcome"))yield break;
                    var liveWorld=world;var liveSession=lan;int id=LanSelfId,role=state.role;
                    var hostPeer=Remote();site=world.Nearest(hostPeer.Position,SiteKind.Laboratory);
                    bool requested=lan.RequestSelfTeleport(hostPeer.Id);yield return Wait(()=>Remote()!=null&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,45);
                    if(!A(requested&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,"ordinary host-authorized real exterior TP"))yield break;
                    yield return Send("AT_LAB");yield return Hope("HOST_WING",()=>true,60);
                    if(!A(Chat("HOST_WING")&&B1Panel(),"guest actual B1 panel standing aim"))yield break;
                    yield return Send("GUEST_PANEL");yield return Hope("PANEL_ACK",()=>true);
                    if(!A(Chat("PANEL_ACK")&&EnterWing(),"guest actual authored lower F after host pose ACK"))yield break;
                    yield return Send("GUEST_WING");yield return Hope("WING_ACK",()=>true);
                    if(!A(Chat("WING_ACK")&&ExpandedLanGate("gate-lcz",false)&&ExpandedLanGate("gate-hcz",false),"guest initial real physical gates closed"))yield break;
                    bool denied=Use("card-lcz")&&GuestNoToken()&&ExpandedLanDevice("card-lcz").Token.activeSelf&&Use("gate-lcz")&&ExpandedLanGate("gate-lcz",false);
                    bool blocked=ClosedWalk(9)&&ExpandedLanClosedRt("rt_scp_lcz",13)&&ExpandedLanClosedRt("rt_scp_hcz",40)&&!ExpandedScpCanFreight();
                    A(denied&&blocked&&GuestNoToken(),"guest actual F, physical walk and forged exact RT target cannot bypass closed LCZ/HCZ or manufacture authority");
                    // Send untrusted candidate with the exact current room hash while physically
                    // remaining at the entrance. Normal local Update also keeps sending true pose.
                    var forged=wing.Structure.TransformPoint(new Vector3(0,.06f,40));
                    for(int i=0;i<4;i++){
                        // Normal Update consumes the 85ms pose slot; deterministic QA
                        // waits one cadence without a normal Update, then pumps actual
                        // queued socket data. The real host validator remains unchanged.
                        System.Threading.Thread.Sleep(110);
                        lan.SetPose(forged,yaw,LanLocalArea,wingSpace);lan.Tick();yield return null;
                    }
                    UpdateLanPose();
                    yield return Send("DENIED");yield return Hope("LCZ_DONE",()=>WireMask()==3&&ExpandedLanGate("gate-lcz",true),55);
                    bool lczWire=Chat("LCZ_DONE")&&WireMask()==3;
                    bool lczCard=ExpandedLanDevice("card-lcz")&& !ExpandedLanDevice("card-lcz").Token.activeSelf;
                    bool lczGate=ExpandedLanGate("gate-lcz",true),hczClosed=ExpandedLanGate("gate-hcz",false);
                    bool noLocal=GuestNoToken();
                    A(lczWire&&noLocal,$"LCZ exact host wire mask3 and no guest tokens (wire {WireMask()}, localEmpty {noLocal})");
                    A(lczCard&&lczGate&&hczClosed,$"LCZ live card removed and gate physical open; HCZ remains solid (card {lczCard}, LCZ {lczGate}, HCZ {hczClosed})");
                    // Wait for the ordinary door animation to settle to its full
                    // raised pose; do not invoke Door.Tick or bypass collision in QA.
                    yield return Wait(()=>ExpandedLanDevice("gate-lcz").transform.GetComponentsInChildren<BoxCollider>(true)
                        .Any(c=>Mathf.Abs(c.transform.localScale.x-4.2f)<.01f&&Mathf.Abs(c.transform.localScale.y-2.9f)<.01f&&
                            !c.enabled&&c.transform.localPosition.y>3.97f),10);
                    bool lczWalk=lczGate&&OpenWalk(9);
                    bool lczRt=lczGate&&OpenRt("rt_scp_lcz",9,37);
                    bool hczRt=ExpandedLanClosedRt("rt_scp_hcz",40);
                    A(lczWalk,$"LCZ actual controller traversal (result {lczWalk})");
                    A(lczRt&&hczRt,$"LCZ valid physical RT and HCZ still denied (LCZ {lczRt}, HCZ closed {hczRt})");
                    if(!A(lczWire&&lczCard&&lczGate&&hczClosed&&noLocal&&lczWalk&&lczRt&&hczRt,
                        "host LCZ state synchronizes actual guest collider/card, physical walking and RT"))yield break;
                    yield return Send("LCZ_SEEN");yield return Hope("HCZ_DONE",()=>WireMask()==15&&ExpandedLanGate("gate-hcz",true),55);
                    bool hczWire=Chat("HCZ_DONE")&&WireMask()==15,noLocal2=GuestNoToken();
                    bool hczCard=ExpandedLanDevice("card-hcz")&&!ExpandedLanDevice("card-hcz").Token.activeSelf;
                    bool hczGate=ExpandedLanGate("gate-hcz",true);
                    A(hczWire&&noLocal2,$"HCZ exact host wire mask15 and no guest tokens (wire {WireMask()}, localEmpty {noLocal2})");
                    A(hczCard&&hczGate,$"HCZ real card removed and gate open (card {hczCard}, gate {hczGate})");
                    yield return Wait(()=>ExpandedLanDevice("gate-hcz").transform.GetComponentsInChildren<BoxCollider>(true)
                        .Any(c=>Mathf.Abs(c.transform.localScale.x-4.2f)<.01f&&Mathf.Abs(c.transform.localScale.y-2.9f)<.01f&&
                            !c.enabled&&c.transform.localPosition.y>3.97f),10);
                    bool hczWalk=hczGate&&OpenWalk(37),freightAllowed=ExpandedScpCanFreight(),hczOpenRt=OpenRt("rt_scp_hcz",37,170);
                    A(hczWalk,$"HCZ actual controller traversal (result {hczWalk})");
                    A(freightAllowed&&hczOpenRt,$"HCZ real freight permission and safe RT (freight {freightAllowed}, RT {hczOpenRt})");
                    if(!A(hczWire&&noLocal2&&hczCard&&hczGate&&hczWalk&&freightAllowed&&hczOpenRt,
                        "host HCZ synchronizes actual guest collider/card and opens physical route"))yield break;
                    if(!A(FreightAim(),"guest actual HCZ freight F aim"))yield break;
                    yield return Send("FREIGHT_NEAR");yield return Hope("FREIGHT_ACK",()=>true,60);
                    if(!A(Chat("FREIGHT_ACK")&&EnterVault(),"guest actual B3 freight after strict host ACK"))yield break;
                    yield return Send("GUEST_VAULT");yield return Hope("VAULT_ACK",()=>true);
                    if(!A(Chat("VAULT_ACK"),"host confirmed real guest B3 canonical pose"))yield break;
                    health=0;Lose();TryContinuousRespawn();yield return Wait(()=>!ContinuousRespawnPending&&health>0&&!Indoor,35);
                    if(!A(!Indoor&&health>0&&ReferenceEquals(liveWorld,world)&&ReferenceEquals(liveSession,lan)&&survivalRooms.Values.Contains(wing)&&survivalRooms.Values.Contains(vault)&&ExpandedHiddenRooms()<=2,"guest death retains exact bounded B2/B3 room instances"))yield break;
                    yield return Send("DEATH_OUTSIDE");yield return Hope("DEATH_ACK",()=>true);
                    if(!A(Chat("DEATH_ACK")&&B1Panel(),"guest real B1 panel after death"))yield break;
                    yield return Send("RETURN_PANEL");yield return Hope("RETURN_ACK",()=>true);
                    var priorWing=wing;string oldSpace=wingSpace;
                    if(!A(Chat("RETURN_ACK")&&EnterWing()&&ReferenceEquals(priorWing,wing)&&wingSpace==oldSpace&&ExpandedLanGate("gate-hcz",true),"same actual cached B2 after death, open gate persists"))yield break;
                    yield return Send("RETURN_WING");yield return Hope("RETURN_WING_ACK",()=>true);
                    A(Chat("RETURN_WING_ACK")&&!WriteCurrentCheckpoint()&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"081 explicit denied"),"guest cannot write prior world/solo journal");
                    verifying=false;LanStop();verifying=true;
                    A(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"081 clean leave"),"clean leave preserves every prior save byte");
                    joined=LanJoin("127.0.0.1",port);yield return JoinWait(()=>started&&LanActive&&lanGuestWorld);
                    if(!A(joined&&started&&LanActive&&LanSelfId==id&&state.role==role,"actual clean rejoin retains peer identity"))yield break;
                    yield return Send("REJOIN");yield return Hope("REJOIN_ACK",()=>Remote()!=null&&Remote().Area==0,75);
                    requested=lan.RequestSelfTeleport(Remote().Id);yield return Wait(()=>Remote()!=null&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,45);
                    if(!A(Chat("REJOIN_ACK")&&requested&&Vector3.Distance(PlayerPosition,Remote().Position)<4f&&B1Panel(),"rejoined normal TP and actual B1 panel"))yield break;
                    yield return Send("REJOIN_PANEL");yield return Hope("REJOIN_PANEL_ACK",()=>true);
                    if(!A(Chat("REJOIN_PANEL_ACK")&&EnterWing()&&wingSpace==oldSpace&&ExpandedLanGate("gate-lcz",true)&&ExpandedLanGate("gate-hcz",true)&&GuestNoToken(),"fresh rejoin reconstructs both host open colliders without local save mutation"))yield break;
                    yield return Send("REJOIN_WING");yield return Hope("REJOIN_WING_ACK",()=>true);
                    verifying=false;LanStop();verifying=true;
                    A(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"081 final leave"),"all prior solo/save bytes remain unchanged after rejoin");
                }
            }finally{verifying=true;if(lan!=null)LanStop();if(started)BackToTitle();creativeMode=oldCreative;SaveDisk.SlotTestDirectory=oldDir;}
        }
        // Real terrain support near the actual lab. Does not fabricate or force a pose.
        bool StandingExteriorNear(Vector3 site,out Vector3 feet)
        {
            return SurvivalLanding(site,18,42,unchecked(state.seed+8301),out feet);
        }
    }
}
