using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Explicit two-process check of the actual HTTPS/WSS service. Uses ephemeral identities,
        // never the user's profile/microphone/save. Only public, disposable fixture IDs are recorded.
        IEnumerator VerifyOnlinePair(bool host){
            Check(OnlineUiChecks(),"online UI: friend/room codes and private-error redaction");
            Check(OnlineIdentity.WindowsProtectionCheck(),"online: Windows-protected temporary credential round-trip without reading the real profile");
            string run=null;foreach(string a in Environment.GetCommandLineArgs())if(a.StartsWith("-sector17-online-run=",StringComparison.Ordinal))run=a.Substring("-sector17-online-run=".Length);
            if(!Guid.TryParseExact(run,"N",out _)){Check(false,"online: isolated run identifier supplied");yield break;}
            string folder=Path.Combine(Path.GetTempPath(),"Sector17-online-"+run);Directory.CreateDirectory(folder);
            string hand=Path.Combine(folder,"host.public"),own=Path.Combine(folder,host?"host.id":"guest.id");
            onlineTestKey=OnlineIdentity.RandomToken();onlineBooted=true;
            var oldDir=SaveDisk.SlotTestDirectory;SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Online-"+Guid.NewGuid().ToString("N"));
            const string first="полевой интернет",reply="сервер ответил",mark="forage/0/0/start/0";const int seed=15613025;
            IEnumerator Wait(Func<bool> done,float seconds=18,bool refresh=false){
                float end=Time.realtimeSinceStartup+seconds,next=0;while(!done()&&Time.realtimeSinceStartup<end){
                    if(refresh&&!OnlineBusy&&Time.realtimeSinceStartup>=next){next=Time.realtimeSinceStartup+2.2f;OnlineRefresh();}yield return null;
                }
            }
            try{
                OnlineRegister("S17Test-"+(host?"H":"G")+run.Substring(0,8));
                yield return Wait(()=>OnlineReady&&!OnlineBusy);
                Check(OnlineReady&&OnlineId(OnlineSelfId),"online: disposable HTTPS profile registered using a private per-client credential");
                if(!OnlineReady)yield break;File.WriteAllText(own,OnlineSelfId);
                if(host){
                    verifying=false;var defs=FreshWorldState(seed,AntiMemory);verifying=true;
                    verifySketchWorld=true;verifyTerrainVersion=defs.terrainVersion;verifyShopVersion=defs.shopVersion;
                    verifyBridgeStyleVersion=defs.bridgeStyleVersion;verifyUrbanStyleVersion=defs.urbanStyleVersion;verifyWorldLayoutVersion=defs.worldLayoutVersion;
                    if(!OpenWildFixture(1,seed)){Check(false,"online: isolated host world");yield break;}
                    OnlineHost();yield return Wait(()=>OnlineActive,24);
                    Check(OnlineActive&&LanIsHost&&OnlineRoom.Length>0,"online: creator opened an authenticated room without a LAN listener");
                    if(!OnlineActive)yield break;File.WriteAllText(hand,OnlineSelfId+"\n"+OnlineRoom);
                    yield return Wait(()=>OnlineInbound.Length>0&&!OnlineBusy,55,true);
                    if(OnlineInbound.Length==0){Check(false,"online: friend request reached host");yield break;}
                    string friend=OnlineInbound[0].id;OnlineAccept(friend);
                    yield return Wait(()=>Array.Exists(OnlineFriends,x=>x.id==friend)&&!OnlineBusy,15,true);
                    Check(Array.Exists(OnlineFriends,x=>x.id==friend),"online: accepted request becomes a mutual friend");
                    yield return Wait(()=>LanRoster.Count==2&&lanBodies.Count==1,35);
                    Check(LanRoster.Count==2&&lanBodies.Count==1,"online: actual remote guest avatar and distinct origins in hosted world");
                    yield return Wait(()=>collected.Contains(mark)&&lanCheckVoiceCount>0&&lanLines.Exists(x=>x.Body==first),20);
                    Check(collected.Contains(mark)&&lanCheckVoiceCount>0&&lanLines.Exists(x=>x.Body==first),"online: server-relayed chat, synthetic near voice and shared pickup reached creator");
                    Dispatch();Check(SaveDisk.ReadSlot(activeWorldSlot).State?.found.Contains(mark)==true,"online: shared pickup saved by creator in isolated slot");
                    LanSendText(reply);yield return Wait(()=>lanLines.Exists(x=>x.Body=="проверка отзыва"),15);
                    yield return Wait(()=>!OnlineBusy);OnlineRemove(friend);
                    yield return Wait(()=>LanRoster.Count==1&&!Array.Exists(OnlineFriends,x=>x.id==friend),20,true);
                    Check(LanRoster.Count==1&&!Array.Exists(OnlineFriends,x=>x.id==friend),"online: removing friendship revokes the existing guest and frees a seat");
                }else{
                    yield return Wait(()=>File.Exists(hand),40);if(!File.Exists(hand)){Check(false,"online: host room ready");yield break;}
                    string[] info=File.ReadAllLines(hand);if(info.Length!=2){Check(false,"online: synchronized public fixture");yield break;}
                    string friend=info[0],room=info[1];
                    OnlineJoin(room);yield return Wait(()=>!OnlineBusy,17);
                    Check(!OnlineActive&&!started&&OnlineStatus.Contains("друзья"),"online: non-friend denied even with a valid room code");
                    OnlineRequest(friend);yield return Wait(()=>Array.Exists(OnlineFriends,x=>x.id==friend&&!String.IsNullOrEmpty(x.room))&&!OnlineBusy,45,true);
                    bool mutual=Array.Exists(OnlineFriends,x=>x.id==friend&&x.room==room);
                    Check(mutual,"online: friend list exposes the accessible room only after acceptance");if(!mutual)yield break;
                    OnlineJoin(room);yield return Wait(()=>OnlineActive&&started&&lanBodies.Count==1,25);
                    Check(OnlineActive&&started&&lanGuestWorld&&state.seed==seed&&state.worldLayoutVersion==SketchRegion.CurrentLayout&&lanBodies.Count==1&&!WriteCurrentCheckpoint(),
                        "online: real second EXE entered same layout, rendered host and cannot overwrite a personal slot");
                    if(!OnlineActive||!started)yield break;
                    LanSendText(first);for(ushort seq=0;seq<5;seq++)LanSendVoice(LanSyntheticVoiceFrame(seq,false));
                    var a=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Gather&&i.Key==mark);
                    int before=state.pack[Supplies.Stone];if(a){var pt=a.transform.position;Teleport(new Vector3(pt.x,world.Height(pt.x,pt.z)+.1f,pt.z-1),0);}
                    float pause=Time.realtimeSinceStartup+.4f;yield return Wait(()=>Time.realtimeSinceStartup>=pause,1);if(a)Gather(a);
                    yield return Wait(()=>collected.Contains(mark)&&lanLines.Exists(x=>x.Body==reply),20);
                    Check(collected.Contains(mark)&&state.pack[Supplies.Stone]==before+1&&lanLines.Exists(x=>x.Body==reply),"online: one awarded item and bidirectional Cyrillic chat across WSS");
                    LanSendText("проверка отзыва");yield return Wait(()=>!LanActive&&!started,25);
                    Check(!LanActive&&!started&&panel==Panel.Main,"online: revocation disconnects guest cleanly without a personal save");
                }
            }finally{if(lan!=null)LanStop();else OnlineStop();if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;onlineKey=onlineTestKey="";}
        }
    }
}
