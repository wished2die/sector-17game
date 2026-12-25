using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string DepotLanTag="SD083_";
        bool DepotWireCodec()
        {
            // Old layout payload has exactly zero added bytes; V10 has exactly one.
            for(int layout=0;layout<=10;layout++)
            for(int value=0;value<=15;value++){
                bool valid=StorageDepotWire.Valid(layout,(byte)value);
                using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
                    w.Write((byte)77);bool wrote=true;
                    try{StorageDepotWire.Write(w,layout,(byte)value);}catch(IOException){wrote=false;}
                    if(wrote!=valid)return false;
                    if(!valid)continue;
                    w.Write((byte)99);w.Flush();
                    if(m.Length!=(layout<10?2:3))return false;
                    m.Position=1;using(var r=new BinaryReader(m)){
                        if(StorageDepotWire.Read(r,layout)!=(layout<10?0:value)||r.ReadByte()!=99||m.Position!=m.Length)return false;
                    }
                }
            }
            using(var m=new MemoryStream(new byte[]{8}))using(var r=new BinaryReader(m)){
                try{StorageDepotWire.Read(r,10);return false;}catch(IOException){}
            }
            return true;
        }
        // Real loopback Hello from a V9-format client, real host Welcome read with
        // the unchanged rev15 pre-V10 decoder prefix and max-layout=9. This is a
        // wire-level old-client proof; also run the actual released .082 EXE.
        IEnumerator DepotLegacyWelcome(int port,Action<bool> result)
        {
            bool rejected=false;var bytes=new List<byte>();
            using(var sock=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp))
            {
                bool connected=false;
                try{
                    sock.Connect(IPAddress.Loopback,port);
                    using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
                        w.Write((ushort)0);w.Write((byte)1);w.Write(15);
                        w.Write((ushort)0);w.Write((byte)0);w.Write((byte)0);w.Write((byte)0);w.Write((ushort)0);
                        ushort n=(ushort)(m.Length-2);m.Position=0;w.Write(n);var data=m.ToArray();
                        connected=sock.Send(data)==data.Length;
                    }
                    sock.Blocking=false;
                }catch(SocketException){}
                double end=Time.realtimeSinceStartupAsDouble+15;
                while(connected&&Time.realtimeSinceStartupAsDouble<end){
                    int available=0;try{available=sock.Available;}catch(SocketException){break;}
                    if(available>0){
                        var block=new byte[Math.Min(available,16384)];
                        int n=0;try{n=sock.Receive(block);}catch(SocketException){break;}
                        for(int i=0;i<n;i++)bytes.Add(block[i]);
                    }
                    if(bytes.Count>=2){
                        int size=bytes[0]|bytes[1]<<8;
                        if(size>0&&size<=16384&&bytes.Count>=size+2){
                            try{
                                using(var m=new MemoryStream(bytes.Skip(2).Take(size).ToArray()))using(var r=new BinaryReader(m)){
                                    if(r.ReadByte()!=2||r.ReadInt32()!=15)throw new IOException();
                                    int id=r.ReadInt32(),role=r.ReadByte();int ticketLength=r.ReadUInt16();r.ReadBytes(ticketLength);
                                    r.ReadInt32();int map=r.ReadByte(),terrain=r.ReadByte(),shop=r.ReadByte(),bridge=r.ReadByte(),urban=r.ReadByte(),layout=r.ReadByte();
                                    r.ReadSingle();r.ReadSingle();r.ReadSingle();r.ReadSingle();r.ReadInt32();r.ReadBoolean();byte plant=r.ReadByte();
                                    var complex=new Dictionary<Vector2Int,byte>();ExpandedScpWire.Read(r,layout,complex);
                                    // Actual prior rev15 guard: layout>SketchRegion.CurrentLayout (9).
                                    rejected=id>=2&&role>=3&&role<=7&&map<=1&&terrain<=4&&shop<=1&&bridge<=1&&urban<=4&&
                                        layout==10&&layout>9&&LanSession.ValidReclamation(plant)&&m.Length-m.Position==1;
                                }
                            }catch(IOException){}
                            break;
                        }
                    }
                    yield return null;
                }
            }
            result(rejected);
        }
        IEnumerator VerifyStorageDepotLan(bool host)
        {
            if(!SaveDisk.TestMode||!verifying||lan!=null){Check(false,"083 LAN: isolated QA only");yield break;}
            int port=0;foreach(var arg in Environment.GetCommandLineArgs())
                if(arg.StartsWith("-sector17-lan-port=",StringComparison.Ordinal))int.TryParse(arg.Substring(19),out port);
            if(port<1024||port>65535){Check(false,"083 LAN: explicit loopback port required");yield break;}
            const int seed=781433;
            string oldDir=SaveDisk.SlotTestDirectory,isolated=Path.Combine(Application.temporaryCachePath,"PlayerCheck","DepotLAN-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=isolated;bool oldCreative=creativeMode;
            Vector3 site=default,hatchFeet=default,entryPoint=default;Interaction hatch=null;Interior room=null;
            string space=null;
            LanPeer Remote()=>LanRoster.FirstOrDefault(x=>x.Id!=LanSelfId);
            bool Chat(string m)=>lanLines.Exists(x=>x.Body==DepotLanTag+m);
            bool A(bool ok,string label){Check(ok,"083 LAN: "+label);return ok;}
            IEnumerator Wait(Func<bool> done,float seconds=40){double end=Time.realtimeSinceStartupAsDouble+seconds;while(!done()&&Time.realtimeSinceStartupAsDouble<end&&LanActive)yield return null;}
            IEnumerator JoinWait(Func<bool> done,float seconds=130){double end=Time.realtimeSinceStartupAsDouble+seconds;while(!done()&&Time.realtimeSinceStartupAsDouble<end)yield return null;}
            double sentAt=-10;
            IEnumerator Send(string m){
                while(Time.realtimeSinceStartupAsDouble-sentAt<.60)yield return null;sentAt=Time.realtimeSinceStartupAsDouble;
                bool sent=LanSendText(DepotLanTag+m);
                Debug.Log($"083 LAN send={m}:{sent} area={LanLocalArea} space={LanLocalSpace} pos={PlayerPosition} wire={lan?.World?.StorageDepotProgress}");
                if(!sent)A(false,"send "+m);
            }
            IEnumerator Hope(string m,Func<bool> real,float seconds=45){
                yield return Wait(()=>Chat(m)&&real(),seconds);
                var p=Remote();Debug.Log($"083 LAN await={m} chat={Chat(m)} actual={real()} peer={p?.Id} area={p?.Area} space={p?.Space} pos={p?.Position} outside={p?.Outside}");
            }
            bool Fresh(int area,string s,Vector3 position,float radius){
                var p=Remote();return p!=null&&lan.CarPoseFresh(p)&&p.Area==area&&p.Space==s&&Vector3.Distance(p.Position,position)<radius;
            }
            bool AtHatch()=>Fresh(0,"0",site+new Vector3(0,.14f,2),4.2f);
            bool AtEntry()=>room!=null&&Fresh((int)Location.Dungeon,space,entryPoint,4.2f)&&Remote().HadOutside;
            // Host waits on the actual level concrete apron, not an arbitrary natural
            // slope 20-45m away (one safe standing point does not guarantee a legal
            // adjacent ordinary TP proposal). All ordinary TP validation remains intact.
            Vector3 Apron()=>site+new Vector3(0,.075f,-10);
            bool HostApron(){
                world.LoadAround(site,true);Physics.SyncTransforms();
                var owner=generated.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="rt_storage_depot_0"&&
                    Vector3.Distance(t.position,site)<.25f);
                if(!DepotVisualStand(owner,Apron()+Vector3.up*1.35f,2.7f,out var feet)||
                    (feet-Apron()).sqrMagnitude>.04f)return false;
                // Independently prove the first ordinary side candidate is walkable.
                var beside=feet+Vector3.right*1.45f;
                if(!DepotVisualStand(owner,beside+Vector3.up*1.35f,2.7f,out var side)||
                    Mathf.Abs(side.y-feet.y)>.15f||Physics.Linecast(feet+Vector3.up*.8f,side+Vector3.up*.8f,
                        NoclipGroundMask,QueryTriggerInteraction.Ignore))return false;
                Teleport(feet,0);Physics.SyncTransforms();UpdateLanPose();
                Debug.Log($"083 LAN host real apron={PlayerPosition} side={side} site={site}");
                return true;
            }
            IEnumerator TravelToHost(string phase,Action<bool> done){
                yield return Wait(()=>Fresh(0,"0",Apron(),1.2f),45);
                var peer=Remote();bool fresh=Fresh(0,"0",Apron(),1.2f);
                bool layers=fresh&&CanTpLayers(LanFind(LanSelfId),peer);
                Debug.Log($"083 LAN {phase} preTP fresh={fresh} layers={layers} local={PlayerPosition} area={LanLocalArea} space={LanLocalSpace} remote={peer?.Position} remoteArea={peer?.Area}");
                if(!fresh||!layers){done(false);yield break;}
                // Observe the actual host confirmation while invoking the original
                // production callback unchanged. A mere near-peer position cannot pass.
                int commits=0;Vector3 confirmed=default;
                var originalConfirm=lan.ConfirmSelfTeleport;
                var session=lan;
                session.ConfirmSelfTeleport=at=>{originalConfirm?.Invoke(at);confirmed=at;commits++;};
                bool requested=false;
                try{
                    requested=session.RequestSelfTeleport(peer.Id);
                    yield return Wait(()=>commits==1&&Remote()!=null&&Vector3.Distance(PlayerPosition,Remote().Position)<4f,45);
                }finally{session.ConfirmSelfTeleport=originalConfirm;}
                peer=Remote();
                bool near=peer!=null&&Vector3.Distance(PlayerPosition,peer.Position)<4f;
                bool actual=commits==1&&Vector3.Distance(PlayerPosition,confirmed)<.5f&&LanLocalArea==0&&LanLocalSpace=="0";
                Debug.Log($"083 LAN {phase} TP requested={requested} commits={commits} confirmed={confirmed} actual={actual} near={near} result={session.LastTeleportResult} local={PlayerPosition} remote={peer?.Position}");
                done(requested&&actual&&near);
            }
            bool AimHatch(){
                world.LoadAround(site,true);Physics.SyncTransforms();
                hatch=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.DungeonEnter&&i.Key==StorageDepotKey);
                bool found=hatch,aimed=found&&DungeonProbeAround(hatch,out hatchFeet);
                bool actual=aimed&&FindInteraction()==hatch&&LanLocalArea==0&&LanLocalSpace=="0"&&
                    Vector3.Distance(PlayerPosition,site+new Vector3(0,.14f,2))<4.2f;
                Debug.Log($"083 LAN hatch found={found} aimed={aimed} actual={actual} target={(found?hatch.transform.position:default)} feet={hatchFeet} local={PlayerPosition}");
                if(actual)UpdateLanPose();return actual;
            }
            bool Enter(){
                if(!hatch||!DungeonUse(hatch,hatchFeet)||!StorageDepotActive)return false;
                room=interior;space=LanLocalSpace;entryPoint=PlayerPosition;
                UpdateLanPose();return space==StorageDepotSpace;
            }
            bool HostState(byte m)=>LanIsHost&&StorageDepotMask()==m&&lan.World.StorageDepotProgress==m;
            bool GuestState(byte m)=>lanGuestWorld&&LanActive&&lan.World.StorageDepotProgress==m&&StorageDepotMask()==0;
            bool Use(string part){var d=DepotDevice(part);if(!d||!DepotUse(d.Use))return false;UpdateLanPose();return true;}
            bool Gate(bool open){
                var gate=DepotDevice("gate");var leaf=DepotVisualLeaf(gate);
                return leaf&&DepotPhysicalGate(open)&&(open?DepotVisualGateReady(gate):leaf.enabled);
            }
            bool ClosedRt(){
                var p=room.Structure.TransformPoint(new Vector3(0,.06f,73));
                var forged=new RtDestination("rt_depot_closed","closed",p,p,world,room,true);
                return !TryGetRtLanding(forged,out _,out _)&&!TryTeleportRt(forged,out _);
            }
            bool WalkGate(bool open){
                var t=room.Structure;Teleport(t.TransformPoint(new Vector3(0,.06f,62)),0);
                bool walked=true;
                if(open)walked=WalkCampus(t,new Vector2(0,70));
                else for(int i=0;i<60;i++)controller.Move(t.forward*.13f+Vector3.down*.05f);
                Physics.SyncTransforms();UpdateLanPose();
                float z=t.InverseTransformPoint(PlayerPosition).z;
                Debug.Log($"083 LAN actual gate walk open={open} walked={walked} z={z:F3} controller={controller.enabled}");
                return open?walked&&z>69.65f:z<64.8f;
            }
            bool Exit(){
                var exit=interior.Structure.GetComponentsInChildren<Interaction>().FirstOrDefault(i=>i.Kind==ActionKind.Exit&&i.Key==StorageDepotKey+"/exit");
                return exit&&DepotUse(exit)&&!Indoor;
            }
            try{
                if(!A(DepotWireCodec(),"layout0–9 exact zero-byte extension, V10 one valid byte, invalid masks rejected"))yield break;
                if(host){
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                    verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=10;verifyNoStarterBase=true;
                    if(!A(OpenWildFixture(1,seed)&&state.worldLayoutVersion==10&&state.noStarterBase&&!world.HasStarterBase&&world.TryStorageDepot(out site,out _),"real V10 host no-base slot and depot"))yield break;
                    if(!A(HostApron(),"actual supported clear level depot apron and safe ordinary TP side candidate"))yield break;
                    creativeMode=true;
                    if(!A(LanHost(port)&&HostState(0),"actual rev15 V10 host starts empty depot mask"))yield break;
                    bool legacy=false;yield return DepotLegacyWelcome(port,v=>legacy=v);yield return Wait(()=>LanRoster.Count==1,20);
                    if(!A(legacy&&LanRoster.Count==1,"actual socket rev15 legacy reader sees V10 and rejects old max-layout9 without joining gameplay"))yield break;
                    Debug.Log($"Sector17 STORAGE DEPOT LAN host ready {port} site={site}");
                    yield return Wait(()=>Remote()!=null,120);
                    if(!A(Remote()!=null,"actual peer roster"))yield break;
                    int id=Remote().Id,role=Remote().Origin;
                    yield return Send("READY");
                    yield return Hope("HATCH_NEAR",AtHatch,85);
                    if(!A(Chat("HATCH_NEAR")&&AtHatch(),"host sees fresh canonical real surface hatch F pose"))yield break;
                    if(!A(AimHatch()&&Enter()&&Gate(false)&&HostState(0),"host actual hatch to locked canonical depot room"))yield break;
                    yield return Send("HATCH_ACK");yield return Hope("ROOM",AtEntry,60);
                    if(!A(Chat("ROOM")&&AtEntry(),"host accepts actual guest entry at unique canonical depot room and outside anchor"))yield break;
                    int deniedWire=0,acceptedWire=0;var originalPose=lan.ExpandedPose;
                    lan.ExpandedPose=(prior,candidate)=>{
                        bool pass=originalPose?.Invoke(prior,candidate)??true;
                        if(prior.Space==space&&candidate.Space==space&&candidate.Position.z>70){if(pass)acceptedWire++;else deniedWire++;}
                        return pass;
                    };
                    yield return Send("ROOM_ACK");yield return Hope("DENIED",()=>HostState(0)&&Remote()!=null&&Remote().Space==space&&lan.CarPoseFresh(Remote()),60);
                    Debug.Log($"083 LAN forged pose observation denied={deniedWire} accepted={acceptedWire} remoteZ={Remote()?.Position.z} wire={lan.World.StorageDepotProgress}");
                    A(Chat("DENIED")&&HostState(0)&&Gate(false)&&deniedWire>0&&acceptedWire==0&&Remote().Position.z<65,
                        "actual guest F/RT/wire forgery cannot mutate host or report beyond sealed depot gate");
                    lan.ExpandedPose=originalPose;
                    if(!A(Use("card")&&HostState(1)&&Use("fuse")&&HostState(3),"host actual card and fuse committed"))yield break;
                    yield return Send("TOKENS");yield return Hope("TOKENS_SEEN",()=>HostState(3),50);
                    if(!A(Chat("TOKENS_SEEN")&&Use("power")&&HostState(7),"host actual cabinet energizes mask7"))yield break;
                    yield return Send("POWER");yield return Hope("POWER_SEEN",()=>HostState(7),50);
                    if(!A(Chat("POWER_SEEN")&&Use("gate")&&HostState(15),"host actual reader opens gate mask15"))yield break;
                    yield return Wait(()=>Gate(true));yield return Send("OPEN");
                    yield return Hope("DEEP",()=>Remote()!=null&&Remote().Space==space&&lan.CarPoseFresh(Remote())&&Remote().Position.z>67,60);
                    if(!A(Chat("DEEP")&&Remote()!=null&&Remote().Position.z>67&&HostState(15),"host accepts actual guest walking beyond synchronized physical gate"))yield break;
                    var saved=SaveDisk.ReadSlot(1).State;
                    A(saved!=null&&new[]{"card","fuse","power","gate"}.All(k=>saved.found.Contains(DepotToken(k))),"host actual saved all progress");
                    yield return Send("DEEP_ACK");yield return Hope("DEATH",()=>Remote()!=null&&Remote().Area==0&&Remote().Space=="0"&&
                        lan.CarPoseFresh(Remote())&&Vector3.Distance(Remote().Position,site)<80,65);
                    if(!A(Chat("DEATH")&&Remote()!=null&&Remote().Area==0&&HostState(15),"guest death returns real exterior without host change"))yield break;
                    yield return Send("DEATH_ACK");yield return Hope("RETURN_HATCH",AtHatch,75);
                    if(!A(Chat("RETURN_HATCH")&&AtHatch(),"same guest actual hatch after death"))yield break;
                    yield return Send("RETURN_ACK");yield return Hope("RETURN_ROOM",AtEntry,60);
                    if(!A(Chat("RETURN_ROOM")&&AtEntry(),"same canonical depot room after death"))yield break;
                    yield return Send("RETURN_ROOM_ACK");yield return Wait(()=>LanRoster.Count==1,55);
                    if(!A(LanRoster.Count==1&&HostState(15)&&Exit(),"guest clean disconnect preserves host; actual exit returns surface"))yield break;
                    if(!A(HostApron(),"host returns to same actual supported exterior apron before rejoin"))yield break;
                    yield return Hope("REJOIN",()=>Remote()!=null&&Remote().Id==id&&Remote().Origin==role,120);
                    if(!A(Chat("REJOIN")&&Remote()!=null&&Remote().Id==id&&Remote().Origin==role,"actual rejoin identity and role"))yield break;
                    yield return Send("REJOIN_ACK");yield return Hope("REJOIN_HATCH",AtHatch,90);
                    if(!A(Chat("REJOIN_HATCH")&&AtHatch()&&AimHatch()&&Enter(),"host sees rejoin actual hatch and reopens canonical room"))yield break;
                    yield return Send("REJOIN_HATCH_ACK");yield return Hope("REJOIN_ROOM",AtEntry,60);
                    A(Chat("REJOIN_ROOM")&&AtEntry()&&HostState(15)&&Gate(true),"rejoin actual canonical room and completed host gate");yield return Send("FINAL_ACK");
                    yield return Wait(()=>LanRoster.Count==1,50);
                }else{
                    var fixture=SlotFixtureSave(seed,47);fixture.worldLayoutVersion=9;fixture.mapVersion=1;fixture.terrainVersion=4;
                    fixture.shopVersion=fixture.bridgeStyleVersion=1;fixture.urbanStyleVersion=4;fixture.noStarterBase=true;fixture.found.Add("guest-local-v9-sentinel");
                    if(!A(SaveDisk.CreateSlot(3,fixture)&&SaveDisk.Write(fixture)&&MakeSurvivalLanSoloFogSentinel(seed),"prior same-seed V9 world/legacy and solo map journal"))yield break;
                    var baseline=SurvivalLanFiles(isolated);string endpoint="127.0.0.1:"+port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if(!A(baseline.Count>=5&&baseline.ContainsKey("/expedition-"+seed+".json")&&baseline.ContainsKey("/world-slots-v1/slot-03/checkpoint.json")&&baseline.ContainsKey("/field-maps/solo-"+seed+".bin"),"captures prior save SHAs"))yield break;
                    bool joined=LanJoin("127.0.0.1",port);yield return JoinWait(()=>started&&LanActive&&lanGuestWorld&&Chat("READY"));
                    if(!A(joined&&started&&LanActive&&lanGuestWorld&&state.worldLayoutVersion==10&&state.noStarterBase&&GuestState(0)&&world.TryStorageDepot(out site,out _),"actual V10 welcome empty depot mask"))yield break;
                    var liveWorld=world;var liveSession=lan;int id=LanSelfId,role=state.role;
                    bool arrived=false;yield return TravelToHost("initial",v=>arrived=v);
                    if(!A(arrived,"ordinary host-approved real TP confirmed at supported exterior apron"))yield break;
                    if(!A(AimHatch(),"actual supported surface hatch F aim at canonical world coordinates"))yield break;
                    yield return Send("HATCH_NEAR");yield return Hope("HATCH_ACK",()=>true,60);
                    if(!A(Chat("HATCH_ACK")&&Enter()&&Gate(false),"guest actual hatch after strict host ACK"))yield break;
                    yield return Send("ROOM");yield return Hope("ROOM_ACK",()=>true);
                    bool denied=Chat("ROOM_ACK")&&Use("card")&&GuestState(0)&&DepotDevice("card").Token.activeSelf&&Use("gate")&&Gate(false)&&ClosedRt()&&WalkGate(false);
                    A(denied,"guest real F and closed RT/physical walk cannot bypass host gate");
                    var forged=room.Structure.TransformPoint(new Vector3(0,.06f,74));
                    // Explicit actual send cadence, not only an overwritten optimistic local pose.
                    for(int i=0;i<4;i++){System.Threading.Thread.Sleep(110);lan.SetPose(forged,yaw,LanLocalArea,space);lan.Tick();yield return null;}
                    UpdateLanPose();yield return Send("DENIED");yield return Hope("TOKENS",()=>GuestState(3),55);
                    if(!A(Chat("TOKENS")&&GuestState(3)&&!DepotDevice("card").Token.activeSelf&&!DepotDevice("fuse").Token.activeSelf&&Gate(false),"host tokens synchronize actual guest visuals without local token creation"))yield break;
                    yield return Send("TOKENS_SEEN");yield return Hope("POWER",()=>GuestState(7),55);
                    if(!A(Chat("POWER")&&GuestState(7)&&DepotDevice("power").PowerLights.All(l=>l&&l.enabled)&&Gate(false),"host power synchronizes actual guest lights; gate remains closed"))yield break;
                    yield return Send("POWER_SEEN");yield return Hope("OPEN",()=>GuestState(15)&&Gate(true),55);
                    if(!A(Chat("OPEN")&&GuestState(15)&&Gate(true)&&WalkGate(true),"host physical gate opens guest real colliders and permits crossing"))yield break;
                    yield return Send("DEEP");yield return Hope("DEEP_ACK",()=>true);
                    if(!A(Chat("DEEP_ACK"),"host independently received actual deep pose"))yield break;
                    var cached=room;string oldSpace=space;
                    health=0;Lose();TryContinuousRespawn();yield return Wait(()=>!ContinuousRespawnPending&&health>0&&!Indoor,35);
                    if(!A(!Indoor&&health>0&&ReferenceEquals(liveWorld,world)&&ReferenceEquals(liveSession,lan)&&survivalRooms.Values.Contains(cached),"guest death retains exact existing room/session"))yield break;
                    yield return Send("DEATH");yield return Hope("DEATH_ACK",()=>true);
                    if(!A(Chat("DEATH_ACK")&&AimHatch(),"guest actual hatch after death"))yield break;
                    yield return Send("RETURN_HATCH");yield return Hope("RETURN_ACK",()=>true);
                    if(!A(Chat("RETURN_ACK")&&Enter()&&ReferenceEquals(cached,room)&&space==oldSpace&&Gate(true)&&GuestState(15),"same cached depot room and open host gate after death"))yield break;
                    yield return Send("RETURN_ROOM");yield return Hope("RETURN_ROOM_ACK",()=>true);
                    A(Chat("RETURN_ROOM_ACK")&&!WriteCurrentCheckpoint()&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"083 explicit denied"),"guest prior saves never written");
                    verifying=false;LanStop();verifying=true;
                    A(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"083 clean leave"),"clean leave preserves every prior save byte");
                    joined=LanJoin("127.0.0.1",port);yield return JoinWait(()=>started&&LanActive&&lanGuestWorld);
                    if(!A(joined&&started&&LanActive&&LanSelfId==id&&state.role==role&&GuestState(15),"actual rejoin welcome completed mask and identity"))yield break;
                    yield return Send("REJOIN");yield return Hope("REJOIN_ACK",()=>Remote()!=null&&Remote().Area==0,75);
                    arrived=false;if(!A(Chat("REJOIN_ACK"),"rejoin host ACK"))yield break;
                    yield return TravelToHost("rejoin",v=>arrived=v);
                    if(!A(arrived,"rejoin actual approved ordinary TP"))yield break;
                    if(!A(AimHatch(),"rejoin actual supported hatch F aim"))yield break;
                    yield return Send("REJOIN_HATCH");yield return Hope("REJOIN_HATCH_ACK",()=>true);
                    if(!A(Chat("REJOIN_HATCH_ACK")&&Enter()&&space==oldSpace&&GuestState(15)&&Gate(true)&&!DepotDevice("card").Token.activeSelf&&!DepotDevice("fuse").Token.activeSelf,
                        "fresh rejoin reconstructs completed host physical gate and cards without local state"))yield break;
                    yield return Send("REJOIN_ROOM");yield return Hope("FINAL_ACK",()=>true);
                    verifying=false;LanStop();verifying=true;
                    A(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,endpoint,"083 final leave"),"every prior solo/save byte preserved after rejoin");
                }
            }finally{verifying=true;if(lan!=null)LanStop();if(started)BackToTitle();creativeMode=oldCreative;SaveDisk.SlotTestDirectory=oldDir;}
        }
    }
}
