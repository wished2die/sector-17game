using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string SurvivalLanPrefix="078 LAN: ";
        static Dictionary<string,string> SurvivalLanFiles(string root)
        {
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            if(!Directory.Exists(root))return result;
            foreach(var path in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
            {
                string key=path.Substring(root.Length).Replace('\\','/');
                using(var hash=SHA256.Create())result[key]=BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path)));
            }
            return result;
        }
        static bool SurvivalLanGuestJournalValid(string path,int seed)
        {
            // Validate each newly created guest-scoped journal independently (including backup).
            // A corrupted backup must not pass merely because MapJournal.TryRead falls back.
            try
            {
                using var file=File.OpenRead(path);
                using var reader=new BinaryReader(file);
                if(file.Length<16||reader.ReadInt32()!=0x014D3753||reader.ReadInt32()!=seed)return false;
                int fog=reader.ReadInt32(),markers=reader.ReadInt32();
                if(fog<24||fog>2048*2048+128||markers<0||markers>64*1024||file.Length!=16L+fog+markers)return false;
                if(reader.ReadInt32()!=0x01464D57)return false;
                int width=reader.ReadInt32();
                if(width<1||width>2048||fog!=24+width*width)return false;
                float minX=reader.ReadSingle(),minZ=reader.ReadSingle(),maxX=reader.ReadSingle(),maxZ=reader.ReadSingle();
                if(!LanSession.Finite(minX)||!LanSession.Finite(minZ)||!LanSession.Finite(maxX)||!LanSession.Finite(maxZ)||
                    maxX<=minX||maxZ<=minZ)return false;
                file.Position=16L+fog;
                byte[] text=reader.ReadBytes(markers);
                return text.Length==markers && new System.Text.UTF8Encoding(false,true).GetString(text)!=null;
            }
            catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException){return false;}
        }

        static bool SurvivalLanProtectedFiles(string root,Dictionary<string,string> before,int seed,string expectedEndpoint,string phase)
        {
            var after=SurvivalLanFiles(root);
            string allowed="/field-maps/guest-"+WorldLayout.TextSeed(expectedEndpoint).ToString("x8")+
                "-"+seed.ToString(System.Globalization.CultureInfo.InvariantCulture)+".bin";
            bool intact=true;
            foreach(var prior in before)
            {
                bool exists=after.TryGetValue(prior.Key,out var current);
                bool same=exists&&current==prior.Value;intact &= same;
                Debug.Log($"{SurvivalLanPrefix}save audit {phase}: {prior.Key} before={prior.Value} after={(exists?current:"MISSING")} unchanged={same}");
            }
            foreach(var current in after)
            {
                if(before.ContainsKey(current.Key))continue;
                // Permit exactly the intended guest's personal map journal, never a new local
                // gameplay checkpoint, world slot, solo journal, temporary path or other endpoint.
                bool guestPath=current.Key==allowed||current.Key==allowed+".bak";
                bool allowedFile=guestPath&&SurvivalLanGuestJournalValid(Path.Combine(root,current.Key.TrimStart('/')),seed);
                intact &= allowedFile;
                Debug.Log($"{SurvivalLanPrefix}save audit {phase}: NEW {current.Key} sha={current.Value} exactGuestJournal={guestPath} valid={allowedFile}");
            }
            return intact;
        }

        static bool MakeSurvivalLanSoloFogSentinel(int seed)
        {
            // A real independent SOLO journal using actual MapFogOfWar serialization.
            // No fake image or unchecked bytes; the CPU Null case already supports this R8 map.
            var config=ScriptableObject.CreateInstance<Sector17.WorldMap.WorldMapConfig>();
            var fixture=new GameObject("QA isolated solo fog sentinel");
            fixture.SetActive(false);
            try
            {
                config.SetBounds(WorldBounds.Min,WorldBounds.Max);
                var fog=fixture.AddComponent<Sector17.WorldMap.MapFogOfWar>();
                fog.Configure(config,fixture.transform);fog.Reveal(new Vector3(123,0,-321));
                byte[] data=fog.SaveFogData();
                const string pins="{\"version\":1,\"markers\":[]}";
                var journal=new SaveDisk.MapJournal(0,null,seed,null);
                return data.Length>24&&journal.TryWrite(data,pins)&&journal.TryRead(out var read,out var text)&&
                    read.SequenceEqual(data)&&text==pins;
            }
            finally{UnityEngine.Object.Destroy(fixture);UnityEngine.Object.Destroy(config);}
        }

        IEnumerator VerifyContinuousSurvivalLan(bool host)
        {
            if(!SaveDisk.TestMode){Check(false,SurvivalLanPrefix+"requires disposable save path");yield break;}
            int port=0;
            foreach(var arg in Environment.GetCommandLineArgs())
                if(arg.StartsWith("-sector17-lan-port=",StringComparison.Ordinal))int.TryParse(arg.Substring(19),out port);
            if(port<1024||port>65535){Check(false,SurvivalLanPrefix+"valid explicitly selected loopback port required");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            string isolated=Path.Combine(Application.temporaryCachePath,"PlayerCheck","ContinuousLAN-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=isolated;
            const int seed=781433;
            const string marker="078/continuous-lan-host-checkpoint";
            IEnumerator Wait(Func<bool> done,float seconds=15)
            {
                float until=Time.realtimeSinceStartup+seconds;
                while(!done()&&Time.realtimeSinceStartup<until)yield return null;
            }
            bool ChatReceived(string message)=>lanLines.Exists(x=>x.Body==message);
            LanPeer Remote()=>LanRoster.FirstOrDefault(x=>x.Id!=LanSelfId);
            // Real host Op.Text accepts no more than one message per sender per 350ms.
            // Null clients can finish several physical transitions in a few frames. Use a
            // real monotonic wall-time gap so the QA does not silently lose its next token.
            double sentAt=-10;
            IEnumerator Send(string message)
            {
                while(Time.realtimeSinceStartupAsDouble-sentAt<.60)yield return null;
                sentAt=Time.realtimeSinceStartupAsDouble;
                bool sent=LanSendText(message);
                Debug.Log($"{SurvivalLanPrefix}send {message} queued={sent} t={sentAt:F3} localArea={LanLocalArea} localSpace={LanLocalSpace} pos={PlayerPosition}");
                if(!sent)Check(false,SurvivalLanPrefix+"chat handshake send "+message);
            }
            string PeerEvidence(LanPeer peer)=>
                peer==null?"peer absent":$"id={peer.Id} area={peer.Area} space={peer.Space} pos={peer.Position} outside={peer.Outside} hadOutside={peer.HadOutside} lastPose={peer.LastPose}";
            IEnumerator WaitHandshake(string token,Func<bool> actualState,float seconds)
            {
                double until=Time.realtimeSinceStartupAsDouble+seconds;
                int lastArea=int.MinValue;string lastSpace=null;bool lastToken=false;
                bool ready=false;
                do
                {
                    var peer=Remote();bool received=ChatReceived(token);
                    int area=peer?.Area??-1;string space=peer?.Space;
                    if(area!=lastArea||space!=lastSpace||received!=lastToken)
                    {
                        Debug.Log($"{SurvivalLanPrefix}await {token} chat={received} {PeerEvidence(peer)}");
                        lastArea=area;lastSpace=space;lastToken=received;
                    }
                    ready=received&&actualState();
                    if(ready||Time.realtimeSinceStartupAsDouble>=until||!LanActive)break;
                    yield return null;
                }while(true);
                Debug.Log($"{SurvivalLanPrefix}handshake {token} ready={ready} chat={ChatReceived(token)} {PeerEvidence(Remote())}");
            }
            try
            {
                if(host)
                {
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                    verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;verifyNoStarterBase=true;
                    bool open=OpenWildFixture(1,seed)&&state.noStarterBase&&!world.HasStarterBase&&LanHost(port);
                    Check(open,SurvivalLanPrefix+"host creates actual isolated no-starter-base world and opens localhost room");
                    if(!open)yield break;
                    Debug.Log("Sector17 CONTINUOUS LAN host ready "+port);
                    collected.Add(marker);var originalWorld=world;var originalState=state;var originalLan=lan;
                    var hostPack=state.pack;var hostDevices=state.devices;var hostCars=state.vehicles;
                    Check(WriteCurrentCheckpoint(),SurvivalLanPrefix+"host baseline checkpoint");
                    yield return Wait(()=>LanRoster.Count==2&&lanBodies.Count==1,120);
                    var remote=Remote();
                    Check(remote!=null,SurvivalLanPrefix+"guest has actual live avatar in world");
                    if(remote==null)yield break;
                    int remoteId=remote.Id,remoteRole=remote.Origin;
                    Vector3 guestOriginal=remote.Position;
                    // The guest signals only after its physical exterior respawn and sends the next normal pose.
                    yield return Send("CS078_READY");
                    yield return WaitHandshake("CS078_OUTSIDE",()=>Remote()!=null&&Remote().Area==0,60);
                    yield return Wait(()=>Remote()!=null&&(Remote().Position-guestOriginal).sqrMagnitude>4f,10);
                    remote=Remote();
                    bool first=ChatReceived("CS078_OUTSIDE")&&remote!=null&&remote.Id==remoteId&&remote.Origin==remoteRole&&remote.Area==0&&
                        (remote.Position-guestOriginal).sqrMagnitude>4f&&
                        (remote.Position-guestOriginal).sqrMagnitude<25*25&&ExteriorAllows(remote.Position,PlayerBoundaryMargin);
                    Check(first,SurvivalLanPrefix+"host accepts real guest exterior death landing within normal position gates, same identity/role");
                    if(!first)yield break;
                    yield return Send("CS078_OUTSIDE_ACK");
                    yield return WaitHandshake("CS078_INDOOR",()=>Remote()!=null&&Remote().Area==(int)Location.Wing&&Remote().HadOutside,45);
                    remote=Remote();bool entered=ChatReceived("CS078_INDOOR")&&remote!=null&&remote.Area==(int)Location.Wing&&remote.HadOutside;
                    Check(entered,SurvivalLanPrefix+"host receives canonical actual guest hub entrance and keeps outside anchor");
                    if(!entered)yield break;
                    Vector3 outside=remote.Outside;
                    yield return Send("CS078_INDOOR_ACK");
                    yield return WaitHandshake("CS078_RETURN",()=>Remote()!=null&&Remote().Area==0,45);
                    remote=Remote();bool validReturn=ChatReceived("CS078_RETURN")&&remote!=null&&remote.Id==remoteId&&remote.Area==0&&
                        (remote.Position-outside).sqrMagnitude<=80*80&&ExteriorAllows(remote.Position,PlayerBoundaryMargin);
                    Check(validReturn,SurvivalLanPrefix+"host accepts real indoor death return near existing host-owned outside anchor");
                    if(!validReturn)yield break;
                    // Host local death also leaves its actual guest connected and world untouched.
                    float beforeClock=clock;health=0;Lose();
                    Check(ContinuousRespawnPending&&ReferenceEquals(lan,originalLan)&&ReferenceEquals(world,originalWorld),SurvivalLanPrefix+"host death keeps live room and world");
                    TryContinuousRespawn();yield return Wait(()=>!ContinuousRespawnPending&&health>0,25);
                    Check(!Indoor&&health>0&&ReferenceEquals(state,originalState)&&ReferenceEquals(world,originalWorld)&&
                        ReferenceEquals(lan,originalLan)&&ReferenceEquals(state.pack,hostPack)&&ReferenceEquals(state.devices,hostDevices)&&
                        ReferenceEquals(state.vehicles,hostCars)&&LanRoster.Count==2,SurvivalLanPrefix+"host exterior death leaves guest membership, world and all gameplay lists intact");
                    Check(collected.Contains(marker)&&clock>=0&&Mathf.Repeat(clock-beforeClock,ShiftLength)<60,SurvivalLanPrefix+"host retains saved collected state and continuing clock");
                    MoveTo(Location.Wing,"078-lan-host-room");
                    var hostRoom=interior;health=0;Lose();TryContinuousRespawn();
                    yield return Wait(()=>!ContinuousRespawnPending&&health>0&&!Indoor,25);
                    Check(!Indoor&&health>0&&ReferenceEquals(world,originalWorld)&&ReferenceEquals(lan,originalLan)&&
                        hostRoom!=null&&!hostRoom.Structure.gameObject.activeSelf,SurvivalLanPrefix+"host real interior death retains room and network");
                    Check(WriteCurrentCheckpoint(),SurvivalLanPrefix+"host saves current checkpoint after both deaths");
                    var slot=SaveDisk.ReadSlot(1);
                    Check(slot.State!=null&&slot.State.seed==seed&&slot.State.noStarterBase&&slot.State.found.Contains(marker)&&
                        slot.State.hasSavedWorldClock&&slot.State.hasSavedSurfacePosition,SurvivalLanPrefix+"host checkpoint retained seed, collected marker, clock and physical surface state");
                    yield return Send("CS078_HOST_LIVES_ACK");
                    yield return Wait(()=>LanRoster.Count==1,45);
                    Check(LanRoster.Count==1&&LanActive&&ReferenceEquals(world,originalWorld),SurvivalLanPrefix+"clean guest disconnect frees roster, host stays in same world");
                    yield return WaitHandshake("CS078_REJOIN",()=>LanRoster.Count==2,75);
                    remote=Remote();Check(ChatReceived("CS078_REJOIN")&&remote!=null&&remote.Origin==remoteRole&&remote.Id==remoteId,SurvivalLanPrefix+"rejoin uses same available ticket, origin and peer ID");
                    if(remote==null||!ChatReceived("CS078_REJOIN"))yield break;
                    yield return Send("CS078_DROP_ARM");
                    yield return WaitHandshake("CS078_DROP_ARMED",()=>Remote()!=null,30);
                    Check(ChatReceived("CS078_DROP_ARMED"),SurvivalLanPrefix+"guest ready for production unexpected disconnect");
                    if(!ChatReceived("CS078_DROP_ARMED"))yield break;
                    // Flush queued traffic then close transport only: guest must take the actual unexpected-failure branch.
                    float flush=Time.realtimeSinceStartup+.4f;yield return Wait(()=>Time.realtimeSinceStartup>=flush,2);
                    originalLan.Dispose();
                    Check(ReferenceEquals(world,originalWorld)&&ReferenceEquals(state,originalState),SurvivalLanPrefix+"host local state still live on transport shutdown");
                }
                else
                {
                    // Same seed in BOTH an existing local slot and legacy checkpoint. No production path is read.
                    var fixture=SlotFixtureSave(seed,47);fixture.found.Add("guest-local-sentinel");
                    Check(SaveDisk.CreateSlot(3,fixture)&&SaveDisk.Write(fixture),SurvivalLanPrefix+"pre-existing guest same-seed slot and legacy file created");
                    Check(MakeSurvivalLanSoloFogSentinel(seed),SurvivalLanPrefix+"genuine pre-existing same-seed solo map journal created and read exactly");
                    var localBefore=SurvivalLanFiles(isolated);
                    string expectedEndpoint="127.0.0.1:"+port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    bool baselineOk=localBefore.Count>=5&&localBefore.ContainsKey("/expedition-"+seed+".json")&&
                        localBefore.ContainsKey("/world-slots-v1/slot-03/checkpoint.json")&&
                        localBefore.ContainsKey("/world-slots-v1/slot-03/world-id")&&
                        localBefore.ContainsKey("/field-maps/solo-"+seed+".bin");
                    Check(baselineOk,SurvivalLanPrefix+"byte baseline captures every original local save, slot ID and solo journal");
                    foreach(var prior in localBefore)Debug.Log($"{SurvivalLanPrefix}save baseline {prior.Key} sha={prior.Value}");
                    if(!baselineOk)yield break;
                    bool join=LanJoin("127.0.0.1",port);yield return Wait(()=>started&&LanActive&&lanGuestWorld&&ChatReceived("CS078_READY"),120);
                    Check(join&&started&&LanActive&&lanGuestWorld&&state.seed==seed&&state.noStarterBase&&!world.HasStarterBase,SurvivalLanPrefix+"guest adopts host NoStarterBase/seed via actual rev12 session");
                    if(!started||!LanActive)yield break;
                    var originalWorld=world;var originalState=state;var originalLan=lan;var originalPack=state.pack;
                    int id=LanSelfId,role=state.role;var ticket=lan.Ticket;var before=PlayerPosition;
                    health=0;Lose();TryContinuousRespawn();
                    yield return Wait(()=>!ContinuousRespawnPending&&health>0,30);
                    Check(health>0&&!Indoor&&ReferenceEquals(world,originalWorld)&&ReferenceEquals(state,originalState)&&ReferenceEquals(originalPack,state.pack)&&
                        ReferenceEquals(lan,originalLan)&&LanSelfId==id&&state.role==role&&lan.Ticket==ticket&&
                        (PlayerPosition-before).sqrMagnitude>4f&&ExteriorAllows(PlayerPosition,PlayerBoundaryMargin),
                        SurvivalLanPrefix+"guest real exterior death returns physically within same world/life inventory/session");
                    yield return Send("CS078_OUTSIDE");yield return WaitHandshake("CS078_OUTSIDE_ACK",()=>true,30);
                    Check(ChatReceived("CS078_OUTSIDE_ACK"),SurvivalLanPrefix+"host independently saw real exterior landing");
                    if(!ChatReceived("CS078_OUTSIDE_ACK"))yield break;
                    MoveTo(Location.Wing,"078-lan-guest-room");var room=interior;
                    Check(Indoor&&room!=null,SurvivalLanPrefix+"guest entered actual hub");
                    yield return Send("CS078_INDOOR");yield return WaitHandshake("CS078_INDOOR_ACK",()=>true,30);
                    Check(ChatReceived("CS078_INDOOR_ACK"),SurvivalLanPrefix+"host independently saw guest interior and outside anchor");
                    if(!ChatReceived("CS078_INDOOR_ACK"))yield break;
                    health=0;Lose();TryContinuousRespawn();yield return Wait(()=>!ContinuousRespawnPending&&health>0&&!Indoor,35);
                    Check(!Indoor&&health>0&&room!=null&&!room.Structure.gameObject.activeSelf&&ReferenceEquals(originalWorld,world)&&
                        ReferenceEquals(lan,originalLan)&&ReferenceEquals(state,originalState),SurvivalLanPrefix+"actual guest indoor death preserves hidden room/world/session");
                    yield return Send("CS078_RETURN");yield return WaitHandshake("CS078_HOST_LIVES_ACK",()=>LanActive,75);
                    Check(ChatReceived("CS078_HOST_LIVES_ACK")&&LanActive&&ReferenceEquals(lan,originalLan)&&ReferenceEquals(world,originalWorld),
                        SurvivalLanPrefix+"guest survives both host deaths; same connection and world");
                    if(!ChatReceived("CS078_HOST_LIVES_ACK")||!LanActive)yield break;
                    bool denied=!WriteCurrentCheckpoint();
                    Check(activeWorldSlot==0&&denied,SurvivalLanPrefix+"explicit network gameplay checkpoint denied");
                    Check(SurvivalLanProtectedFiles(isolated,localBefore,seed,expectedEndpoint,"checkpoint denied"),
                        SurvivalLanPrefix+"every pre-existing local file byte unchanged; only exact valid personal guest map journal allowed");
                    // Critical: toggling verifying off exercises actual production BackToTitle auto-save branch,
                    // while SaveDisk.TestMode remains true and StorageRoot remains isolated.
                    verifying=false;LanStop();verifying=true;
                    bool cleanFiles=SurvivalLanProtectedFiles(isolated,localBefore,seed,expectedEndpoint,"clean disconnect");
                    Check(!started&&!LanActive&&cleanFiles,
                        SurvivalLanPrefix+"clean production disconnect preserves all original gameplay/solo files and creates no unauthorized files");
                    join=LanJoin("127.0.0.1",port);
                    yield return Wait(()=>started&&LanActive&&lanGuestWorld,100);
                    Check(join&&started&&LanActive&&LanSelfId==id&&state.role==role,SurvivalLanPrefix+"actual guest rejoin after disconnect");
                    if(!started||!LanActive)yield break;
                    yield return Send("CS078_REJOIN");yield return WaitHandshake("CS078_DROP_ARM",()=>true,30);
                    Check(ChatReceived("CS078_DROP_ARM"),SurvivalLanPrefix+"host coordinated transport failure");
                    if(!ChatReceived("CS078_DROP_ARM"))yield break;
                    verifying=false;yield return Send("CS078_DROP_ARMED");
                    yield return Wait(()=>!started&&!LanActive,40);
                    verifying=true;
                    bool unexpectedFiles=SurvivalLanProtectedFiles(isolated,localBefore,seed,expectedEndpoint,"unexpected disconnect");
                    Check(!started&&!LanActive&&unexpectedFiles,
                        SurvivalLanPrefix+"unexpected production disconnect preserves every original same-seed byte; only exact valid guest personal map journal allowed");
                }
            }
            finally
            {
                verifying=true;if(lan!=null)LanStop();if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;
            }
        }
    }
}
