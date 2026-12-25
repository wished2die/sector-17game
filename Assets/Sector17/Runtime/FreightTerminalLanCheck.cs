using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string FreightLanPrefix="FT082_";
        const string FreightLanKey="house-crate/rt_freight_port/v1/2/container-0";
        static string FreightLanDigest(string text)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");
        }
        static string FreightLanVector(Vector3 v)=>string.Format(CultureInfo.InvariantCulture,"{0:R},{1:R},{2:R}",v.x,v.y,v.z);
        static string FreightLanCrateDigest(HouseCrateRecord box)=>box==null?"ABSENT":FreightLanDigest(
            box.key+"|"+string.Join(",",box.slots)+"|"+string.Join(",",box.counts));
        IEnumerator VerifyFreightTerminalLan(bool host)
        {
            if(!SaveDisk.TestMode||!verifying||lan!=null){Check(false,"082 LAN: requires isolated QA only");yield break;}
            int port=0;foreach(var arg in Environment.GetCommandLineArgs())
                if(arg.StartsWith("-sector17-lan-port=",StringComparison.Ordinal))int.TryParse(arg.Substring(19),out port);
            if(port<1024||port>65535){Check(false,"082 LAN: explicit loopback port required");yield break;}
            const int seed=781433;
            string oldDir=SaveDisk.SlotTestDirectory,isolated=Path.Combine(Application.temporaryCachePath,"PlayerCheck","FreightLAN-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=isolated;
            bool oldCreative=creativeMode,oldBase=verifyNoStarterBase,oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldShop=verifyShopVersion,oldBridge=verifyBridgeStyleVersion,
                oldUrban=verifyUrbanStyleVersion,oldLayout=verifyWorldLayoutVersion;
            Vector3 center=default,approach=default,landing=default;
            Transform cargo=null;Interaction crate=null;string plan=null,initial=null,hostAfter=null,guestAfter=null;
            LanPeer Remote()=>LanRoster.FirstOrDefault(x=>x.Id!=LanSelfId);
            bool Chat(string m)=>lanLines.Exists(x=>x.Body==FreightLanPrefix+m);
            bool A(bool ok,string label){Check(ok,"082 LAN: "+label);return ok;}
            IEnumerator Wait(Func<bool> done,float seconds=45){
                double end=Time.realtimeSinceStartupAsDouble+seconds;
                while(!done()&&Time.realtimeSinceStartupAsDouble<end&&LanActive)yield return null;
            }
            IEnumerator JoinWait(Func<bool> done,float seconds=160){
                double end=Time.realtimeSinceStartupAsDouble+seconds;
                while(!done()&&Time.realtimeSinceStartupAsDouble<end)yield return null;
            }
            double sentAt=-10;
            IEnumerator Send(string message){
                while(Time.realtimeSinceStartupAsDouble-sentAt<.60)yield return null;sentAt=Time.realtimeSinceStartupAsDouble;
                bool sent=LanSendText(FreightLanPrefix+message);
                Debug.Log($"082 LAN send={message}:{sent} area={LanLocalArea} space={LanLocalSpace} pos={PlayerPosition}");
                if(!sent)A(false,"send "+message);
            }
            IEnumerator Hope(string message,Func<bool> real,float seconds=65){
                yield return Wait(()=>Chat(message)&&real(),seconds);
                var p=Remote();Debug.Log($"082 LAN await={message} chat={Chat(message)} actual={real()} peer={p?.Id} area={p?.Area} space={p?.Space} pos={p?.Position} outside={p?.Outside}");
            }
            bool FreshNear(Vector3 at,float radius){
                var p=Remote();return p!=null&&lan.CarPoseFresh(p)&&p.Area==0&&p.Space=="0"&&Vector3.Distance(p.Position,at)<radius;
            }
            bool FreshInside(){
                var p=Remote();if(!cargo||p==null||!lan.CarPoseFresh(p)||p.Area!=0||p.Space!="0")return false;
                var q=cargo.InverseTransformPoint(p.Position);
                return Mathf.Abs(q.x)<1.5f&&q.z> -3.1f&&q.z<3.1f&&q.y>-.4f&&q.y<.8f;
            }
            bool CurrentV9()=>world!=null&&state.seed==seed&&state.worldLayoutVersion==9&&world.WorldLayoutVersion==9&&
                state.noStarterBase&&!world.HasStarterBase&&ExpandedScpWorld&&world.TryReclamationSite(out _,out _);
            bool PlanSite(){
                if(!CurrentV9()||!world.TryFreightTerminal(out center,out approach))return false;
                var rt=GetRtDestinations().FirstOrDefault(d=>d.Id=="rt_freight_port");
                if(rt==null||!TryGetRtLanding(rt,out landing,out _))return false;
                return true;
            }
            bool LoadSite(){
                for(int parcel=0;parcel<6;parcel++){
                    if(!world.FreightSupportParcel(parcel,out var plannedCenter,out _))return false;
                    world.LoadAround(plannedCenter,true);
                }
                world.LoadAround(center,true);Physics.SyncTransforms();
                var parcels=generated.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("rt_freight_port_",StringComparison.Ordinal)).OrderBy(t=>t.name,StringComparer.Ordinal).ToArray();
                var containers=generated.GetComponentsInChildren<Transform>().Where(t=>t.name=="rt_freight_container_open").ToArray();
                var actions=containers.SelectMany(c=>c.GetComponentsInChildren<Interaction>()).Where(a=>a.Kind==ActionKind.HouseCrate).OrderBy(a=>a.Key,StringComparer.Ordinal).ToArray();
                crate=actions.FirstOrDefault(a=>a.Key==FreightLanKey);
                cargo=crate?containers.FirstOrDefault(c=>crate.transform.IsChildOf(c)):null;
                if(parcels.Length!=6||containers.Length!=16||actions.Length!=16||!cargo||
                    actions.Select(a=>a.Key).Distinct().Count()!=16)return false;
                plan=FreightLanDigest(FreightLanVector(center)+"|"+FreightLanVector(approach)+"|"+
                    string.Join("|",parcels.Select(t=>t.name+":"+FreightLanVector(t.position)))+"|"+
                    string.Join("|",actions.Select(a=>a.Key+":"+FreightLanVector(a.transform.position)+":"+a.Variant)));
                Debug.Log($"082 LAN actual site seed={seed} center={center} approach={approach} landing={landing} parcels={parcels.Length} cargo={containers.Length} crate={crate.Key} planSHA={plan}");
                return true;
            }
            bool Supported(Vector3 near,Transform owner,out Vector3 feet){
                feet=default;
                if(!Physics.Raycast(near+Vector3.up*1f,Vector3.down,out var h,2.1f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||h.normal.y<.8f||!h.collider.transform.IsChildOf(owner))return false;
                feet=h.point+Vector3.up*.075f;
                return !Physics.CheckCapsule(feet+Vector3.up*.34f,feet+Vector3.up*1.42f,.31f,1<<8,QueryTriggerInteraction.Ignore);
            }
            bool WalkCargo(){
                Physics.SyncTransforms();
                var shell=cargo.GetComponent<MeshFilter>();var colliders=cargo.GetComponents<BoxCollider>();
                var leaves=cargo.GetComponentsInChildren<BoxCollider>().Where(c=>c.transform.parent==cargo&&c.transform!=cargo).ToArray();
                bool geometry=shell&&shell.sharedMesh&&shell.sharedMesh.vertexCount>500&&shell.sharedMesh.subMeshCount==3&&
                    colliders.Length==5&&colliders.All(c=>c.enabled&&!c.isTrigger)&&leaves.Length==2&&leaves.All(c=>c.enabled&&!c.isTrigger);
                bool open=!Physics.Raycast(cargo.TransformPoint(new Vector3(0,1.3f,-4.2f)),cargo.forward,3.5f,1<<8,QueryTriggerInteraction.Ignore);
                if(!geometry||!open||!Supported(cargo.TransformPoint(new Vector3(0,.15f,-4f)),cargo.parent,out var start))return false;
                Teleport(start,cargo.eulerAngles.y);
                bool walked=WalkCampus(cargo,new Vector2(0,-2.8f),new Vector2(0,0),new Vector2(0,1.3f));
                var local=cargo.InverseTransformPoint(PlayerPosition);
                bool floor=Physics.Raycast(PlayerPosition+Vector3.up*.3f,Vector3.down,out var hit,.8f,1<<8,QueryTriggerInteraction.Ignore)&&
                    hit.collider.transform==cargo&&hit.normal.y>.8f;
                Physics.SyncTransforms();UpdateLanPose();
                Debug.Log($"082 LAN real cargo walk shell={geometry} aperture={open} walked={walked} floor={floor} local={local}");
                return walked&&floor&&local.z>1&&Mathf.Abs(local.x)<.4f;
            }
            bool OpenCrate()=>crate&&LootStandingRay(crate,out var feet)&&LootActivate(crate,feet)&&
                activeHouseCrate!=null&&activeHouseCrate.key==FreightLanKey;
            HouseCrateRecord Record()=>state.houseCrates?.Find(c=>c!=null&&c.key==FreightLanKey);
            bool Transfer(){
                if(!OpenCrate())return false;
                var box=activeHouseCrate;initial=FreightLanCrateDigest(box);
                int moved=0;bool exact=false;
                for(int i=0;i<box.counts.Length&&moved==0;i++)if(box.slots[i]>0&&box.counts[i]>0){
                    int id=box.slots[i]-1,before=box.counts[i],packBefore=state.pack[id];
                    moved=TakeHouseStack(i);
                    if(moved>0)exact=state.pack[id]==packBefore+moved&&box.counts[i]==before-moved;
                }
                string after=FreightLanCrateDigest(box);if(host)hostAfter=after;else guestAfter=after;
                Debug.Log($"082 LAN private crate transfer role={(host?"host":"guest")} initialSHA={initial} afterSHA={after} moved={moved} exact={exact}");
                Open(null);UpdateLanPose();return moved>0&&exact&&after!=initial;
            }
            IEnumerator Travel(){
                yield return Wait(()=>FreshNear(landing,8),45);
                bool requested=FreshNear(landing,8)&&lan.RequestSelfTeleport(Remote().Id);
                yield return Wait(()=>requested&&Remote()!=null&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,45);
                A(requested&&Remote()!=null&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,"ordinary host-approved exterior TP arrived at actual port approach");
            }
            try{
                if(host){
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                    verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=9;verifyNoStarterBase=true;
                    if(!A(OpenWildFixture(1,seed)&&PlanSite()&&LoadSite(),"real V9 host, six parcels and 16 distinct cargo crates, V7/V8/no-base retained"))yield break;
                    if(!A(WalkCargo()&&Transfer(),"host actual supported cargo walk and private F loot transfers exact inventory stack"))yield break;
                    if(!A(WriteCurrentCheckpoint()&&FreightLanCrateDigest(SaveDisk.ReadSlot(1).State.houseCrates.Find(c=>c.key==FreightLanKey))==hostAfter,
                        "host actual slot contains exact depleted private crate"))yield break;
                    Teleport(landing,0);creativeMode=true;
                    if(!A(LanHost(port),"real loopback host started at valid RT approach"))yield break;
                    Debug.Log($"Sector17 FREIGHT TERMINAL LAN host ready {port} center={center} approach={approach}");
                    yield return Wait(()=>Remote()!=null,160);
                    if(!A(Remote()!=null,"actual peer roster"))yield break;
                    int id=Remote().Id,role=Remote().Origin;
                    yield return Send("READY:"+plan);yield return Send("LOOT:"+initial);
                    yield return Hope("AT_PORT",()=>FreshNear(landing,6),90);
                    if(!A(Chat("AT_PORT")&&FreshNear(landing,6),"host sees actual approved guest port pose"))yield break;
                    yield return Send("ARRIVED");
                    yield return Wait(()=>lanLines.Any(x=>x.Body.StartsWith(FreightLanPrefix+"GUEST_LOOT:",StringComparison.Ordinal))&&FreshInside(),110);
                    bool guestLoot=lanLines.Any(x=>x.Body.StartsWith(FreightLanPrefix+"GUEST_LOOT:",StringComparison.Ordinal));
                    if(!A(guestLoot&&FreshInside()&&FreightLanCrateDigest(Record())==hostAfter,
                        "guest actual crate pose and local transfer leave host private crate unchanged"))yield break;
                    yield return Send("HOST_UNCHANGED");
                    yield return Wait(()=>LanRoster.Count==1,60);
                    if(!A(LanRoster.Count==1&&LanActive&&FreightLanCrateDigest(Record())==hostAfter,"clean guest leave preserves host crate and live session"))yield break;
                    yield return Hope("REJOIN",()=>Remote()!=null&&Remote().Id==id&&Remote().Origin==role,150);
                    if(!A(Chat("REJOIN")&&Remote()!=null&&Remote().Id==id&&Remote().Origin==role,"same guest identity and origin via real reconnect"))yield break;
                    yield return Send("REJOIN_ACK:"+plan);
                    yield return Hope("REJOIN_PORT",()=>FreshNear(landing,6),95);
                    if(!A(Chat("REJOIN_PORT")&&FreshNear(landing,6),"rejoined actual port approach accepted"))yield break;
                    yield return Send("REJOIN_ARRIVED");
                    yield return Hope("GUEST_PRIVATE_RESET",FreshInside,110);
                    if(!A(Chat("GUEST_PRIVATE_RESET")&&FreshInside()&&FreightLanCrateDigest(Record())==hostAfter,
                        "rejoin private guest crate reconstruction does not reset or modify host crate"))yield break;
                    yield return Send("FINAL_ACK");yield return Wait(()=>LanRoster.Count==1,60);
                    if(!A(LanRoster.Count==1&&LanActive&&WriteCurrentCheckpoint(),"host final actual checkpoint after guest leaves"))yield break;
                    LanStop();BackToTitle();
                    if(!A(SelectWorldSlot(1)&&PlanSite()&&LoadSite()&&FreightLanCrateDigest(Record())==hostAfter,
                        "true host slot reload preserves V9, prior layouts, port plan and private depleted crate"))yield break;
                    A(WalkCargo()&&OpenCrate()&&FreightLanCrateDigest(activeHouseCrate)==hostAfter,
                        "host reload actual F opens exact persisted crate");Open(null);
                }else{
                    var prior=SlotFixtureSave(seed,47);prior.worldLayoutVersion=8;prior.mapVersion=1;prior.terrainVersion=4;
                    prior.shopVersion=prior.bridgeStyleVersion=1;prior.urbanStyleVersion=4;prior.noStarterBase=true;prior.found.Add("guest-local-v8-sentinel");
                    if(!A(SaveDisk.CreateSlot(3,prior)&&SaveDisk.Write(prior)&&MakeSurvivalLanSoloFogSentinel(seed),
                        "prior same-seed V8 slot, legacy expedition and actual solo fog journal"))yield break;
                    var baseline=SurvivalLanFiles(isolated);string endpoint="127.0.0.1:"+port.ToString(CultureInfo.InvariantCulture);
                    if(!A(baseline.Count>=5&&baseline.ContainsKey("/expedition-"+seed+".json")&&
                        baseline.ContainsKey("/world-slots-v1/slot-03/checkpoint.json")&&baseline.ContainsKey("/field-maps/solo-"+seed+".bin"),
                        "captures every prior save SHA"))yield break;
                    bool joined=LanJoin("127.0.0.1",port);yield return JoinWait(()=>started&&LanActive&&lanGuestWorld);
                    if(!A(joined&&started&&LanActive&&lanGuestWorld&&PlanSite(),"actual guest welcome accepts V9/no-base/old layouts"))yield break;
                    int id=LanSelfId,role=state.role;
                    yield return Travel();
                    if(!A(FreshNear(landing,8)&&Vector3.Distance(PlayerPosition,Remote().Position)<4f&&LoadSite(),
                        "guest materializes same six parcels, 16 crates and actual layout"))yield break;
                    yield return Hope("READY:"+plan,()=>true,60);
                    if(!A(Chat("READY:"+plan),"host and guest exact actual plan SHA including every parcel and crate seed/position"))yield break;
                    yield return Send("AT_PORT");yield return Hope("ARRIVED",()=>true);
                    if(!A(Chat("ARRIVED")&&WalkCargo()&&Transfer(),"guest physical open aperture walk and actual private F inventory transfer"))yield break;
                    yield return Hope("LOOT:"+initial,()=>true,60);
                    if(!A(Chat("LOOT:"+initial),"guest crate is deterministic private initial contents, not host-depleted shared state"))yield break;
                    yield return Send("GUEST_LOOT:"+guestAfter);yield return Hope("HOST_UNCHANGED",()=>true,60);
                    if(!A(Chat("HOST_UNCHANGED")&&FreightLanCrateDigest(Record())==guestAfter,"host acknowledged its crate unchanged by guest private transfer"))yield break;
                    if(!A(!WriteCurrentCheckpoint()&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"082 explicit denied"),
                        "guest gameplay crate cannot write original save, exact separate journal policy"))yield break;
                    verifying=false;LanStop();verifying=true;
                    if(!A(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"082 clean leave"),
                        "clean guest leave preserves every original save byte"))yield break;
                    joined=LanJoin("127.0.0.1",port);yield return JoinWait(()=>started&&LanActive&&lanGuestWorld);
                    if(!A(joined&&started&&LanActive&&lanGuestWorld&&LanSelfId==id&&state.role==role&&PlanSite(),
                        "fresh rejoin same identity, origin, V9/no-base layout"))yield break;
                    if(!A(Record()==null,"fresh guest runtime has no private prior crate record"))yield break;
                    yield return Send("REJOIN");yield return Hope("REJOIN_ACK:"+plan,()=>true,90);
                    if(!A(Chat("REJOIN_ACK:"+plan),"host confirms original plan fingerprint after reconnect"))yield break;
                    yield return Travel();
                    if(!A(FreshNear(landing,8)&&Vector3.Distance(PlayerPosition,Remote().Position)<4f&&LoadSite(),
                        "rejoin same actual port location and cargo plan"))yield break;
                    yield return Send("REJOIN_PORT");yield return Hope("REJOIN_ARRIVED",()=>true);
                    if(!A(Chat("REJOIN_ARRIVED")&&WalkCargo()&&OpenCrate()&&FreightLanCrateDigest(activeHouseCrate)==initial,
                        "fresh guest real F reconstructs deterministic private crate contents; no shared/persistent guest claim"))yield break;
                    Open(null);UpdateLanPose();yield return Send("GUEST_PRIVATE_RESET");yield return Hope("FINAL_ACK",()=>true,60);
                    if(!A(Chat("FINAL_ACK"),"host confirms its separate crate retained"))yield break;
                    verifying=false;LanStop();verifying=true;
                    A(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"082 final leave"),
                        "all original solo/save bytes remain unchanged after reconnect");
                }
            }finally{
                verifying=true;if(lan!=null)LanStop();if(started)BackToTitle();creativeMode=oldCreative;SaveDisk.SlotTestDirectory=oldDir;
                verifyNoStarterBase=oldBase;verifySketchWorld=oldSketch;verifyTerrainVersion=oldTerrain;verifyShopVersion=oldShop;
                verifyBridgeStyleVersion=oldBridge;verifyUrbanStyleVersion=oldUrban;verifyWorldLayoutVersion=oldLayout;
            }
        }
    }
}