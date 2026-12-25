using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string MonumentLanQa="080 monument LAN: ";
        const string MonumentCityKey="urban-house/3/600348/portal-0";
        // Real authored interactors on the five ordinary streamed parcels, not QA substitutes.
        sealed class MonumentLanParts
        {
            internal Interaction Card,Fuse,Power,Reader;
            internal ReclamationPuzzle CardPuzzle,FusePuzzle,PowerPuzzle,Vault;
            internal int Count;
            internal bool Valid=>Count==5&&Card&&Fuse&&Power&&Reader&&CardPuzzle&&FusePuzzle&&PowerPuzzle&&Vault&&Vault.Gate&&Vault.Gate.GetComponent<Collider>();
        }
        MonumentLanParts MonumentParts()
        {
            var parts=new MonumentLanParts();
            foreach(var p in generated.GetComponentsInChildren<ReclamationPuzzle>(true)){
                parts.Count++;
                if(p.CardUse){parts.Card=p.CardUse;parts.CardPuzzle=p;}
                if(p.FuseUse){parts.Fuse=p.FuseUse;parts.FusePuzzle=p;}
                if(p.PowerUse){parts.Power=p.PowerUse;parts.PowerPuzzle=p;}
                if(p.GateUse){parts.Reader=p.GateUse;parts.Vault=p;}
            }
            return parts;
        }
        bool MonumentLanAim(Interaction item,bool press)
        {
            if(!item||!item.gameObject.activeInHierarchy||!LootStandingRay(item,out var feet)||!LootAim(item,feet))return false;
            var hit=FindInteraction(false);if(hit!=item)return false;
            UpdateLanPose();
            if(press){AdvanceInteraction(hit,true,true,.02f);if(hit.Hold>0&&holding==hit)AdvanceInteraction(hit,false,true,4+hit.Hold);}
            return true;
        }
        static bool MonumentGateClosed(MonumentLanParts p)
        {
            if(p==null||!p.Valid)return false;
            var gate=p.Vault.Gate;var solid=gate.GetComponent<Collider>();var inward=gate.transform.parent.forward;
            Physics.SyncTransforms();return gate.activeInHierarchy&&solid.enabled&&
                Physics.Raycast(new Ray(gate.transform.position-inward*2f,inward),out var hit,2.4f,1<<8,QueryTriggerInteraction.Ignore)&&hit.collider==solid;
        }
        static bool MonumentGateOpen(MonumentLanParts p)
        {
            if(p==null||!p.Valid)return false;
            var gate=p.Vault.Gate;var inward=gate.transform.parent.forward;Physics.SyncTransforms();
            return !gate.activeInHierarchy&&!Physics.Raycast(new Ray(gate.transform.position-inward*2f,inward),2.4f,1<<8,QueryTriggerInteraction.Ignore);
        }
        bool MonumentPhysicalState(MonumentLanParts p,byte mask)
        {
            if(p==null||!p.Valid)return false;
            bool card=(mask&1)!=0,fuse=(mask&2)!=0,power=(mask&4)!=0,door=(mask&8)!=0;
            return p.CardPuzzle.Card.activeSelf!=card&&p.FusePuzzle.Fuse.activeSelf!=fuse&&
                p.PowerPuzzle.PowerLamp.activeSelf==power&&p.PowerPuzzle.PowerLight&&p.PowerPuzzle.PowerLight.enabled==power&&
                p.Vault.PowerLight&&p.Vault.PowerLight.enabled==power&&p.Vault.AdditionalPowerLights!=null&&
                p.Vault.AdditionalPowerLights.Length==5&&p.Vault.AdditionalPowerLights.Distinct().Count()==5&&
                p.Vault.AdditionalPowerLights.All(light=>light&&light!=p.Vault.PowerLight&&light.enabled==power)&&
                (door?MonumentGateOpen(p):MonumentGateClosed(p))&&
                ReclamationMarked("card")==card&&ReclamationMarked("fuse")==fuse&&ReclamationMarked("power")==power&&ReclamationMarked("door")==door;
        }
        bool MonumentLanWalkThrough(MonumentLanParts p)
        {
            if(!MonumentGateOpen(p))return false;
            var gate=p.Vault.Gate;var parcel=gate.transform.parent;var portal=gate.transform.position;var inward=parcel.forward;
            if(!ReclamationStand(parcel.TransformPoint(new Vector3(0,0,-8.65f)),out var feet))return false;
            Teleport(feet,0);ReclamationLook(portal);var start=PlayerPosition;
            for(int i=0;i<42;i++)controller.Move(inward*.125f+Vector3.down*.045f);
            Physics.SyncTransforms();UpdateLanPose();
            return Vector3.Dot(PlayerPosition-start,inward)>4.4f&&Vector3.Dot(PlayerPosition-portal,inward)>1.1f&&
                Physics.Raycast(PlayerPosition+Vector3.up*.3f,Vector3.down,out var floor,.65f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                floor.collider.transform.IsChildOf(parcel);
        }
        IEnumerator VerifyReclamationLan(bool host)
        {
            if(!SaveDisk.TestMode||!verifying||lan!=null){Check(false,MonumentLanQa+"isolated QA only");yield break;}
            int port=0;foreach(var arg in Environment.GetCommandLineArgs())if(arg.StartsWith("-sector17-lan-port=",StringComparison.Ordinal))int.TryParse(arg.Substring(19),out port);
            if(port<1024||port>65535){Check(false,MonumentLanQa+"explicit loopback port required");yield break;}
            string previousDir=SaveDisk.SlotTestDirectory;
            string isolated=Path.Combine(Application.temporaryCachePath,"PlayerCheck","MonumentLAN-"+Guid.NewGuid().ToString("N"));SaveDisk.SlotTestDirectory=isolated;
            bool oldCreative=creativeMode;
            const int seed=781433;const string tag="RC080_";
            Vector3 site=default,approach=default,city=default;MonumentLanParts parts=null;
            LanPeer Remote()=>LanRoster.FirstOrDefault(x=>x.Id!=LanSelfId);
            bool Chat(string text)=>lanLines.Exists(x=>x.Body==tag+text);
            bool Assert(bool ok,string label){Check(ok,MonumentLanQa+label);return ok;}
            bool PeerNear(Interaction i)=>i&&Remote()!=null&&Remote().Area==0&&Remote().Space=="0"&&lan.CarPoseFresh(Remote())&&
                Vector3.Distance(Remote().Position+Vector3.up*1.1f,i.transform.position)<3.7f;
            IEnumerator Wait(Func<bool> done,float seconds=30){double end=Time.realtimeSinceStartupAsDouble+seconds;while(!done()&&Time.realtimeSinceStartupAsDouble<end)yield return null;}
            double sentAt=-10;
            IEnumerator Send(string message){while(Time.realtimeSinceStartupAsDouble-sentAt<.60)yield return null;sentAt=Time.realtimeSinceStartupAsDouble;
                bool sent=LanSendText(tag+message);Debug.Log($"{MonumentLanQa}send {message}={sent} local={PlayerPosition} mask={ReclamationMask()} wire={lan?.World?.ReclamationProgress}");if(!sent)Check(false,MonumentLanQa+"handshake send "+message);}
            IEnumerator Hope(string message,Func<bool> real,float seconds=45){yield return Wait(()=>Chat(message)&&real(),seconds);
                var p=Remote();Debug.Log($"{MonumentLanQa}await {message} chat={Chat(message)} actual={real()} remote={p?.Position} area={p?.Area} localMask={ReclamationMask()} wire={lan?.World?.ReclamationProgress}");}
            IEnumerator TravelToHost(){var to=Remote();bool requested=to!=null&&lan.RequestSelfTeleport(to.Id);
                // Roster snapshots replace LanPeer objects. Never wait on a captured old
                // position, especially after the host just crossed several kilometres.
                yield return Wait(()=>requested&&Remote()!=null&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,35);
                Debug.Log($"{MonumentLanQa}host-approved TP requested={requested} result={lan.LastTeleportResult} local={PlayerPosition} remote={Remote()?.Position}");}
            bool LoadSite(){if(!world.TryReclamationSite(out site,out approach))return false;world.LoadAround(site,true);Physics.SyncTransforms();parts=MonumentParts();return parts.Valid;}
            bool LoadCity(){var b=world.UrbanPlan.Buildings.FirstOrDefault(x=>x.City==3&&x.Id==600348&&!x.Dungeon);
                if(b.Id==0)return false;city=new Vector3(b.Center.x,b.Base+.10f,b.Center.y);world.LoadAround(city,true);Physics.SyncTransforms();return UrbanQaLeaf(MonumentCityKey);}
            bool CityOpen(){var d=UrbanQaLeaf(MonumentCityKey);return d&&!d.IsMoving&&Mathf.Abs(d.Angle)>90&&!UrbanQaBlocksCenter(d)&&Mathf.Abs(BranchDoorAngle(MonumentCityKey))>90;}
            bool CityClosed(){var d=UrbanQaLeaf(MonumentCityKey);return d&&!d.IsMoving&&Mathf.Abs(d.Angle)<.05f&&UrbanQaBlocksCenter(d)&&BranchDoorAngle(MonumentCityKey)==0;}
            bool GuestState(byte m)=>LanActive&&lanGuestWorld&&lan.World.ReclamationProgress==m&&ReclamationMask()==0&&MonumentPhysicalState(parts,m);
            bool HostState(byte m)=>LanIsHost&&ReclamationMask()==m&&MonumentPhysicalState(parts,m);
            try{
                if(host){
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                    verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=7;verifyNoStarterBase=true;
                    if(!Assert(OpenWildFixture(1,seed)&&state.worldLayoutVersion==7&&state.noStarterBase&&!world.HasStarterBase,"real isolated V7 no-base expedition"))yield break;
                    if(!Assert(LoadCity()&&CityClosed()&&UrbanQaPlaceAndAim(UrbanQaLeaf(MonumentCityKey),2.75f,true),"existing real city door opens via actual F before host launch"))yield break;
                    yield return Wait(CityOpen,20);
                    if(!Assert(CityOpen(),"old 079 city leaf physically open in V7"))yield break;
                    float cityAngle=BranchDoorAngle(MonumentCityKey);
                    if(!Assert(LoadSite()&&ReclamationMask()==0&&MonumentPhysicalState(parts,0),"five actual streamed parcels, physical locked gate and untouched state"))yield break;
                    if(!Assert(MonumentLanAim(parts.Power,true)&&MonumentLanAim(parts.Reader,true)&&ReclamationMask()==0&&MonumentGateClosed(parts),"host real F refuses power and gate without prerequisites"))yield break;
                    if(!Assert(MonumentLanAim(parts.Card,true)&&ReclamationMask()==1&&MonumentPhysicalState(parts,1),"host real F collects card and persists its physical absence"))yield break;
                    if(!Assert(MonumentLanAim(parts.Fuse,false),"host waits beside untouched physical fuse"))yield break;
                    creativeMode=true;
                    if(!Assert(LanHost(port),"real rev14 host started with partial mask and prior city door"))yield break;
                    Debug.Log($"Sector17 RECLAMATION LAN host ready {port} site={site} approach={approach} cityKey={MonumentCityKey} cityAngle={cityAngle}");
                    yield return Wait(()=>Remote()!=null,120); // guest originally spawns far outside avatar visibility radius
                    if(!Assert(Remote()!=null,"independent guest in actual roster"))yield break;
                    int peerId=Remote().Id,role=Remote().Origin;
                    yield return Send("READY");yield return Hope("FUSE_DENIED",()=>PeerNear(parts.Fuse)&&HostState(1),90);
                    if(!Assert(Chat("FUSE_DENIED")&&PeerNear(parts.Fuse)&&HostState(1),"guest fresh canonical pose and actual F cannot collect host-only fuse"))yield break;
                    if(!Assert(MonumentLanAim(parts.Fuse,true)&&HostState(3),"host actual fuse F advances only to mask3 and removes real fuse"))yield break;
                    yield return Send("FUSE_DONE");yield return Hope("FUSE_SEEN",()=>HostState(3),35);
                    if(!Assert(Chat("FUSE_SEEN")&&HostState(3),"guest confirmed live fuse and still locked gate"))yield break;
                    if(!Assert(MonumentLanAim(parts.Power,true)&&HostState(7),"host actual power F advances mask7 and turns on real lamps"))yield break;
                    yield return Send("POWER_DONE");yield return Hope("POWER_SEEN",()=>HostState(7),40);
                    if(!Assert(Chat("POWER_SEEN")&&HostState(7),"guest confirmed live power with still-solid gate"))yield break;
                    if(!Assert(MonumentLanAim(parts.Reader,false),"host stands at actual powered reader before unlock"))yield break;
                    yield return Send("AT_GATE");yield return Hope("GATE_DENIED",()=>PeerNear(parts.Reader)&&HostState(7),70);
                    if(!Assert(Chat("GATE_DENIED")&&PeerNear(parts.Reader)&&HostState(7),"actual guest F still cannot unlock host-only gate even powered with card"))yield break;
                    if(!Assert(MonumentLanAim(parts.Reader,true)&&HostState(15)&&MonumentGateOpen(parts),"host real reader F opens physical gate, completed mask15"))yield break;
                    var record=SaveDisk.ReadSlot(1).State;
                    if(!Assert(record!=null&&record.worldLayoutVersion==7&&record.noStarterBase&&new[]{reclaimCard,reclaimFuse,reclaimPower,reclaimDoor}.All(t=>record.found.Contains(t)),"automatic actual host slot checkpoint contains all four progress tokens"))yield break;
                    yield return Send("GATE_DONE");yield return Hope("WALKED",()=>HostState(15),45);
                    if(!Assert(Chat("WALKED")&&HostState(15),"guest received actual live unlock and traversed vault physical opening"))yield break;
                    yield return Send("SAVED");yield return Wait(()=>LanRoster.Count==1,45);
                    if(!Assert(LanRoster.Count==1&&LanActive&&HostState(15),"host world and completed gate persist through clean guest disconnect"))yield break;
                    yield return Hope("REJOIN",()=>Remote()!=null&&Remote().Id==peerId&&Remote().Origin==role,100);
                    if(!Assert(Chat("REJOIN")&&Remote()!=null&&Remote().Id==peerId&&Remote().Origin==role,"rejoin same actual peer identity and origin"))yield break;
                    yield return Send("REJOIN_ACK");yield return Hope("REBUILT",()=>HostState(15),75);
                    if(!Assert(Chat("REBUILT")&&HostState(15),"rejoined guest confirmed reconstructed real open gate"))yield break;
                    // Existing 079 protocol: physical leaf was saved before hosting and now
                    // streams in again. Real guest F is allowed for this door, unlike monument.
                    if(!Assert(LoadCity()&&CityOpen()&&BranchDoorAngle(MonumentCityKey)==cityAngle&&UrbanQaPlaceAndAim(UrbanQaLeaf(MonumentCityKey),2.75f,false),"host rematerialized existing independent signed city door"))yield break;
                    // Read-only actual gate diagnostics. Call the original authority callback
                    // exactly once; there is no replacement validation or forced state update.
                    var originalDoorValidator=lan.ValidateUrbanDoor;
                    bool CityPeerNearAndClear(){
                        var d=UrbanQaLeaf(MonumentCityKey);var p=Remote();
                        if(!d||p==null||p.Area!=0||p.Space!="0"||!lan.CarPoseFresh(p)||Vector3.Distance(p.Position+Vector3.up*1.1f,d.Solid.bounds.center)>3.55f)return false;
                        var half=d.Solid.size*.5f+new Vector3(.02f,.01f,.025f);
                        int n=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(d.Angle)/13));
                        for(int i=1;i<=n;i++){
                            float a=Mathf.Lerp(d.Angle,0,i/(float)n);
                            Quaternion rot=UrbanQaClosed(d)*Quaternion.Euler(0,a,0);
                            if(BranchDoorRemoteOccupied(UrbanQaCenter(d,a),rot,half))return false;
                        }
                        return true;
                    }
                    lan.ValidateUrbanDoor=(peer,doorKey)=>{
                        var d=UrbanQaLeaf(doorKey);
                        float dist=d&&peer!=null?Vector3.Distance(peer.Position+Vector3.up*1.1f,d.Solid.bounds.center):float.PositiveInfinity;
                        bool fresh=peer!=null&&lan.CarPoseFresh(peer),clear=CityPeerNearAndClear();
                        bool accepted=originalDoorValidator?.Invoke(peer,doorKey)??false;
                        Debug.Log($"{MonumentLanQa}city original validator key={doorKey} peer={peer?.Position} area={peer?.Area} space={peer?.Space} fresh={fresh} distance={dist:F2} remoteSweepClear={clear} leafActive={d!=null} accepted={accepted}");
                        return accepted;
                    };
                    yield return Send("AT_CITY");
                    yield return Hope("CITY_NEAR",()=>CityOpen()&&CityPeerNearAndClear(),90);
                    if(!Assert(Chat("CITY_NEAR")&&CityOpen()&&CityPeerNearAndClear(),"host independently sees fresh canonical city pose in range and outside swept arc"))yield break;
                    yield return Send("CITY_CAN_CLOSE");
                    yield return Hope("CITY_CLOSED",CityClosed,40);
                    if(!Assert(Chat("CITY_CLOSED")&&CityClosed()&&lan.UrbanDoorAngle(MonumentCityKey)==0&&ReclamationMask()==15,"existing rev13 city F live replication works on rev14 without changing puzzle"))yield break;
                    yield return Send("CITY_ACK");yield return Wait(()=>LanRoster.Count==1,45);
                    if(!Assert(LanRoster.Count==1&&LanActive&&ReclamationMask()==15,"final guest leave retains host puzzle"))yield break;
                    LanStop();bool wrote=WriteCurrentCheckpoint();bool reloaded=Begin(seed,-1,respawn:true);
                    if(!Assert(wrote&&reloaded&&state.worldLayoutVersion==7&&state.noStarterBase&&!world.HasStarterBase&&ReclamationMask()==15,"actual host checkpoint reload retains complete V7 no-base state"))yield break;
                    Assert(LoadSite()&&MonumentPhysicalState(parts,15)&&MonumentGateOpen(parts)&&BranchDoorAngle(MonumentCityKey)==0,"fresh host instance rebuilds open vault and preserves independent city close");
                }else{
                    var fixture=SlotFixtureSave(seed,47);fixture.worldLayoutVersion=6;fixture.mapVersion=1;fixture.terrainVersion=4;fixture.shopVersion=fixture.bridgeStyleVersion=1;fixture.urbanStyleVersion=4;fixture.noStarterBase=true;fixture.found.Add("guest-local-v6-sentinel");
                    if(!Assert(SaveDisk.CreateSlot(3,fixture)&&SaveDisk.Write(fixture)&&MakeSurvivalLanSoloFogSentinel(seed),"same-seed prior V6 slot, legacy and real solo map journal"))yield break;
                    var baseline=SurvivalLanFiles(isolated);string endpoint="127.0.0.1:"+port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if(!Assert(baseline.Count>=5&&baseline.ContainsKey("/expedition-"+seed+".json")&&baseline.ContainsKey("/world-slots-v1/slot-03/checkpoint.json")&&baseline.ContainsKey("/field-maps/solo-"+seed+".bin"),"captures all existing guest SHA-256 files"))yield break;
                    bool joined=LanJoin("127.0.0.1",port);yield return Wait(()=>started&&LanActive&&lanGuestWorld&&Chat("READY")&&lan.World.ReclamationProgress==1&&Mathf.Abs(lan.UrbanDoorAngle(MonumentCityKey))>90,150);
                    if(!Assert(joined&&started&&LanActive&&lanGuestWorld&&state.worldLayoutVersion==7&&state.noStarterBase&&!world.HasStarterBase&&lan.World.ReclamationProgress==1&&Mathf.Abs(lan.UrbanDoorAngle(MonumentCityKey))>90&&Chat("READY"),"rev14 welcome imports host V7 no-base partial progress and existing signed city snapshot"))yield break;
                    int id=LanSelfId,role=state.role;float cityAngle=lan.UrbanDoorAngle(MonumentCityKey);
                    yield return TravelToHost();
                    if(!Assert(LoadSite()&&GuestState(1)&&MonumentLanAim(parts.Fuse,true)&&GuestState(1),"guest physically loads partial mask and real F cannot collect fuse or create local token"))yield break;
                    yield return Send("FUSE_DENIED");yield return Hope("FUSE_DONE",()=>GuestState(3),45);
                    if(!Assert(Chat("FUSE_DONE")&&GuestState(3),"live rev14 roster removes actual guest fuse but gate stays physically closed"))yield break;
                    yield return Send("FUSE_SEEN");yield return Hope("POWER_DONE",()=>GuestState(7),45);
                    if(!Assert(Chat("POWER_DONE")&&GuestState(7),"live rev14 power enables actual lights but gate collider still blocks"))yield break;
                    yield return Send("POWER_SEEN");yield return Hope("AT_GATE",()=>GuestState(7),40);
                    if(!Assert(Chat("AT_GATE"),"host coordinated physical gate inspection"))yield break;
                    yield return TravelToHost();
                    if(!Assert(LoadSite()&&GuestState(7)&&MonumentLanAim(parts.Reader,true)&&GuestState(7),"guest actual F at powered reader cannot unlock or spoof local monument state"))yield break;
                    yield return Send("GATE_DENIED");yield return Hope("GATE_DONE",()=>GuestState(15),45);
                    if(!Assert(Chat("GATE_DONE")&&GuestState(15)&&MonumentGateOpen(parts),"live authoritative mask15 removes actual guest gate collider without local token"))yield break;
                    if(!Assert(MonumentLanWalkThrough(parts),"actual guest CharacterController crosses open vault onto original floor"))yield break;
                    yield return Send("WALKED");yield return Hope("SAVED",()=>GuestState(15),30);
                    if(!Assert(Chat("SAVED")&&GuestState(15),"host independently confirmed completed physical puzzle"))yield break;
                    bool denied=!WriteCurrentCheckpoint();
                    if(!Assert(denied&&activeWorldSlot==0&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"080 explicit guest checkpoint"),"guest checkpoint denied; every existing file byte intact"))yield break;
                    verifying=false;LanStop();verifying=true;
                    if(!Assert(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"080 clean leave"),"production clean leave preserves original V6 slot and solo map"))yield break;
                    joined=LanJoin("127.0.0.1",port);yield return Wait(()=>started&&LanActive&&lanGuestWorld&&lan.World.ReclamationProgress==15&&Mathf.Abs(lan.UrbanDoorAngle(MonumentCityKey)-cityAngle)<.01f,120);
                    if(!Assert(joined&&started&&LanActive&&LanSelfId==id&&state.role==role&&lan.World.ReclamationProgress==15&&Mathf.Abs(lan.UrbanDoorAngle(MonumentCityKey)-cityAngle)<.01f,"rejoin same identity, completed mask and previous city-door snapshot before streaming"))yield break;
                    yield return Send("REJOIN");yield return Hope("REJOIN_ACK",()=>true,35);
                    if(!Assert(Chat("REJOIN_ACK"),"host independently confirms same rejoin identity"))yield break;
                    yield return TravelToHost();
                    if(!Assert(LoadSite()&&GuestState(15)&&MonumentGateOpen(parts),"rejoined guest builds actual unlocked gate and power-state projection from snapshot"))yield break;
                    yield return Send("REBUILT");yield return Hope("AT_CITY",()=>true,90);
                    if(!Assert(Chat("AT_CITY"),"host loads original independent city parcel"))yield break;
                    // Text can reach us before the roster broadcasts the host's new outdoor
                    // city pose. Obtain deterministic parcel center without loading/warping.
                    var planned=world.UrbanPlan.Buildings.FirstOrDefault(b=>b.City==3&&b.Id==600348&&!b.Dungeon);
                    if(!Assert(planned.Id!=0,"guest resolves actual independent planned city parcel"))yield break;
                    city=new Vector3(planned.Center.x,planned.Base+.10f,planned.Center.y);
                    bool HostAtCity()=>Remote()!=null&&Remote().Area==0&&Remote().Space=="0"&&(Remote().Position-city).sqrMagnitude<35*35;
                    yield return Wait(HostAtCity,35);
                    if(!Assert(HostAtCity(),"guest waits for actual fresh city roster before cross-map TP"))yield break;
                    yield return TravelToHost();
                    if(!Assert(HostAtCity()&&(PlayerPosition-city).sqrMagnitude<35*35&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,"actual host-authorized cross-map TP committed before any city aim"))yield break;
                    if(!Assert(LoadCity()&&CityOpen()&&Mathf.Abs(BranchDoorAngle(MonumentCityKey)-cityAngle)<.01f,"guest reconstructs real open city leaf from signed welcome snapshot"))yield break;
                    // An attempted guest publication cannot change authoritative old door state.
                    lan.PublishUrbanDoor(MonumentCityKey,0);
                    if(!Assert(CityOpen()&&lan.UrbanDoorAngle(MonumentCityKey)==cityAngle,"guest cannot publish arbitrary existing city-door state"))yield break;
                    var door=UrbanQaLeaf(MonumentCityKey);
                    if(!Assert(UrbanQaPlaceAndAim(door,2.65f,false)&&CityOpen(),"guest aims actual loaded city leaf without dispatch until host sees accepted pose"))yield break;
                    yield return Send("CITY_NEAR");yield return Hope("CITY_CAN_CLOSE",CityOpen,60);
                    if(!Assert(Chat("CITY_CAN_CLOSE")&&CityOpen(),"host confirms fresh accepted city pose and unobstructed sweep"))yield break;
                    int cityDenials=0;var originalDenied=lan.UrbanDoorDenied;
                    lan.UrbanDoorDenied=k=>{originalDenied?.Invoke(k);if(k==MonumentCityKey)cityDenials++;
                        Debug.Log($"{MonumentLanQa}city wire denied key={k} local={PlayerPosition} remote={Remote()?.Position} angle={BranchDoorAngle(k)}");};
                    // No second Teleport: revalidate original physical ray and dispatch F.
                    Physics.SyncTransforms();var focused=FindInteraction(false);
                    bool aimed=focused&&focused==door.GetComponent<Interaction>();
                    if(aimed){UpdateLanPose();AdvanceInteraction(focused,true,true,.02f);}
                    if(!Assert(aimed&&CityOpen(),"guest uses permitted real city F without optimistic movement"))yield break;
                    yield return Wait(()=>CityClosed()||cityDenials>0,30);
                    Debug.Log($"{MonumentLanQa}city result local={PlayerPosition} remote={Remote()?.Position} denials={cityDenials} localAngle={BranchDoorAngle(MonumentCityKey)} closed={CityClosed()}");
                    if(!Assert(CityClosed()&&cityDenials==0&&lan.World.ReclamationProgress==15&&ReclamationMask()==0,"live city close restores collider while monument remains completed"))yield break;
                    yield return Send("CITY_CLOSED");yield return Hope("CITY_ACK",CityClosed,35);
                    if(!Assert(Chat("CITY_ACK")&&CityClosed(),"host confirms independent old wire state update"))yield break;
                    verifying=false;LanStop();verifying=true;
                    Assert(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"080 final leave"),"final leave preserves every prior V6 save and solo journal byte; only exact valid personal guest map journal allowed");
                }
            }finally{verifying=true;if(lan!=null)LanStop();if(started)BackToTitle();creativeMode=oldCreative;SaveDisk.SlotTestDirectory=previousDir;}
        }
    }
}