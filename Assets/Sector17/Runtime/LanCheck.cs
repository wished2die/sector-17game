using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static int TestFreeLanPort(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();int p=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
        IEnumerator VerifyLanTransport(){
            VerifyLanFieldUi();Check(LanSession.Canonical(0,"0")&&LanSession.Canonical(10,"10:feed01ab")&&!LanSession.Canonical(11,"11:feed01ab")&&!LanSession.Canonical(0,"3:feed01ab")&&!LanSession.Canonical(3,"2:feed01ab")&&!LanSession.Canonical(3,"3:xxxxxx00"),"LAN: only canonical areas and room tags accepted");Check(LanVoiceCodecChecks(out string problem),"LAN synthetic voice: "+(problem??"format, distance, jitter and cleanup"));
            int port=TestFreeLanPort();var h=new LanSession();
            var clients=new List<LanSession>();var places=new Dictionary<LanSession,(Vector3,int,string)>();
            var start=new Vector3(24,16,12);var w=new LanWorldData{Seed=514783,Map=1,Terrain=4,Shop=1,Bridge=1,Urban=2,Layout=3,Start=start,Clock=123,Shifts=3};
            for(int i=0;i<5800;i++)w.Taken.Add("forage/"+i+"/0/wild/2");w.Taken.Add("forage/0/0/start/3");int won=0,recipient=0;string key="forage/0/0/start/1";
            try{
                Check(h.Host(w,5,port,true),"LAN: an explicit loopback-only host opens the world");
                h.ValidateGather=(p,k)=>k==key && (p.Position-start).sqrMagnitude<36?Supplies.Stick:-1;
                h.Gathered=(id,k,item)=>{won++;recipient=id;};
                void Pump(){h.SetPose(start,0,0,"0");h.Tick();foreach(var c in clients){if(places.TryGetValue(c,out var v))c.SetPose(v.Item1,0,v.Item2,v.Item3);c.Tick();}}
                IEnumerator Wait(Func<bool> done,float seconds=5){
                    float until=Time.realtimeSinceStartup+seconds;do{Pump();if(done())yield break;yield return null;}while(Time.realtimeSinceStartup<until);
                }
                LanSession Add(string old=""){var c=new LanSession();clients.Add(c);places[c]=(start,0,"0");c.Join("127.0.0.1",port,old);return c;}
                var a=Add();var b=Add();var far=Add();var room=Add();yield return Wait(()=>room.Active&&h.Roster.Count==5&&a.Roster.Count==5);
                LanPeer Peer(LanSession c){foreach(var p in h.Roster)if(p.Id==c.Self)return p;return null;}
                yield return Wait(()=>a.World!=null&&a.World.Taken.Count==w.Taken.Count,12);
                var roles=new HashSet<int>();foreach(var p in h.Roster)roles.Add(p.Origin);
                Check(roles.Count==5&&h.Roster.Count==5&&roles.SetEquals(new[]{3,4,5,6,7}),"LAN: simultaneous admissions give five unique origins, including host");
                Check(a.World?.Seed==w.Seed&&a.World.Layout==3&&a.World.Shifts==3&&a.World.Taken.Count==5801&&a.World.Taken.Contains("forage/0/0/start/3"),"LAN: seed, layout, host clock and already taken world items reach late joiners");
                if(!a.Active||!b.Active||!far.Active||!room.Active)yield break;
                var overflow=Add();yield return Wait(()=>!overflow.Connecting);
                Check(!overflow.Active&&overflow.Status.Contains("пять")&&h.Roster.Count==5,"LAN: sixth player rejected without replacing an existing peer");
                places[far]=(start+Vector3.right*12,0,"0");places[room]=(new Vector3(0,-115,0),1,"1:00000123");
                yield return Wait(()=>Peer(far)?.Position.x>=35);places[far]=(start+Vector3.right*26,0,"0");
                yield return Wait(()=>Peer(far)?.Position.x>=49);places[far]=(start+Vector3.right*40,0,"0");
                yield return Wait(()=>Peer(far)?.Position.x>=63);places[far]=(start+Vector3.right*50,0,"0");
                yield return Wait(()=>Peer(far)?.Position.x>70&&Peer(room)?.Area==1);
                int hostChat=0,chatA=0,chatB=0;
                h.Chat=(id,label,msg)=>{if(id==a.Self&&msg=="bПолевой привет/b")hostChat++;};
                a.Chat=(id,label,msg)=>chatA++;b.Chat=(id,label,msg)=>chatB++;
                a.SendText("<b>Полевой привет</b>");yield return Wait(()=>chatB>0&&chatA>0);
                Check(hostChat==1&&chatA==1&&chatB==1,"LAN: server relays sanitized Cyrillic chat once to sender, host and other clients");
                int va=0,vb=0,vh=0,vf=0,vr=0;
                a.Voice=(id,bytes)=>va++;b.Voice=(id,bytes)=>{if(id==a.Self&&LanSpeech.Valid(bytes))vb++;};
                far.Voice=(id,bytes)=>vf++;room.Voice=(id,bytes)=>vr++;h.Voice=(id,bytes)=>vh++;
                bool invalid=!a.SendVoice(new byte[8]);a.SendVoice(LanSyntheticVoiceFrame(20,false));yield return Wait(()=>vb>0&&vh>0);
                Check(invalid&&vb==1&&vh==1&&va==0&&vf==0&&vr==0,"LAN: synthetic voice reaches nearby peers, never self, beyond 45 m, or a different physical space");
                yield return VerifyFactionReplication(h,a,b,room,Wait,pos=>places[a]=(pos,0,"0"));
                a.Claim(key);b.Claim(key);yield return Wait(()=>a.World.Taken.Contains(key)&&b.World.Taken.Contains(key));
                Check(won==1&&(recipient==a.Self||recipient==b.Self)&&w.Taken.Contains(key),"LAN: simultaneous claims are awarded once by host and broadcast to both peers");
                int rid=room.Self,oldOrigin=0;foreach(var p in room.Roster)if(p.Id==rid)oldOrigin=p.Origin;
                string ticket=room.Ticket;room.Dispose();yield return Wait(()=>h.Roster.Count==4);
                var back=Add(ticket);yield return Wait(()=>back.Active&&back.Roster.Count==5&&back.World.Taken.Contains(key),12);
                int resumed=0;foreach(var p in back.Roster)if(p.Id==back.Self)resumed=p.Origin;
                Check(back.Self==rid&&resumed==oldOrigin&&back.World.Taken.Contains(key),"LAN: disconnect frees a seat, valid ticket restores available origin/ID and shared world state");
                yield return Wait(()=>back.FactionSnapshot!=null,5);
                Check(back.FactionSnapshot!=null && back.FactionSnapshot.bases[1].owner==FactionId.Foundation && back.FactionSnapshot.squads[3].hp==91,
                    "LAN factions: reconnect receives the current host state, not the initial generated campaign");
                var nonlocal=new LanSession();Check(!nonlocal.Join("8.8.8.8",port)&&!new LanSession().Join("127.0.0.1",80),"LAN: public destinations and invalid gameplay ports are refused");nonlocal.Dispose();
                h.Dispose();yield return Wait(()=>!a.Active&&!b.Active);
                Check(!a.Active&&!b.Active,"LAN: host shutdown releases clients instead of leaving a frozen session");
            }finally{h.Dispose();foreach(var c in clients)c.Dispose();}
        }

        IEnumerator VerifyLanTwoPlayers(bool host){
            int port=0;foreach(var arg in Environment.GetCommandLineArgs())if(arg.StartsWith("-sector17-lan-port=",StringComparison.Ordinal))int.TryParse(arg.Substring(19),out port);
            if(port<1024||port>65535){Check(false,"LAN: test port supplied");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","LocalNet-"+Guid.NewGuid().ToString("N"));
            IEnumerator Wait(Func<bool> f,float seconds=12){float until=Time.realtimeSinceStartup+seconds;while(!f()&&Time.realtimeSinceStartup<until)yield return null;}
            const int seed=15613025;const string pick="forage/0/0/start/0";
            try{
                if(host){
                    verifying=false;var defs=FreshWorldState(seed,AntiMemory);verifying=true;
                    verifySketchWorld=true;verifyTerrainVersion=defs.terrainVersion;verifyShopVersion=defs.shopVersion;verifyBridgeStyleVersion=defs.bridgeStyleVersion;
                    verifyUrbanStyleVersion=defs.urbanStyleVersion;verifyWorldLayoutVersion=defs.worldLayoutVersion;
                    bool open=OpenWildFixture(1,seed)&&LanHost(port);
                    Check(open,"LAN process host: existing isolated world opens on demand");if(!open)yield break;
                    Debug.Log("Sector17 LAN process ready "+port);
                    yield return Wait(()=>LanRoster.Count==2&&lanBodies.Count>0,35);
                    Check(LanRoster.Count==2&&lanBodies.Count==1,"LAN process host: sees a real remote avatar in its world");
                    yield return Wait(()=>collected.Contains(pick)&&lanLines.Exists(x=>x.Body=="из второго процесса"),18);
                    Check(lanCheckVoiceCount>0,"LAN process host: synthetic voice received from the second player without microphone access");
                    Check(collected.Contains(pick)&&lanLines.Exists(x=>x.Body=="из второго процесса"),"LAN process host: guest gathered an actual world pickup and sent chat");
                    Dispatch();var disk=SaveDisk.ReadSlot(activeWorldSlot);
                    Check(disk.State!=null&&disk.State.found.Contains(pick),"LAN process host: shared claim is persisted only in the host checkpoint");
                    LanSendText("пост подтверждает");yield return Wait(()=>LanRoster.Count==1,16);Check(LanRoster.Count==1,"LAN process host: guest leaving removes its avatar and frees the slot");
                }else{
                    bool join=LanJoin("127.0.0.1",port);yield return Wait(()=>LanActive&&started&&lanBodies.Count>0,18);
                    Check(join&&started&&LanActive&&lanGuestWorld&&state.seed==seed&&state.worldLayoutVersion==SketchRegion.CurrentLayout&&LanRoster.Count==2&&lanBodies.Count==1,
                        "LAN process guest: enters host seed/layout, sees host avatar and an assigned unique role");
                    if(!started||!LanActive)yield break;
                    bool noSave=activeWorldSlot==0&&!WriteCurrentCheckpoint()&&SaveDisk.Read(seed)==null;
                    Check(noSave,"LAN process guest: a network expedition cannot overwrite the guest machine's slot or legacy save");
                    LanSendText("из второго процесса");for(ushort seq=0;seq<5;seq++)LanSendVoice(LanSyntheticVoiceFrame(seq,false));
                    var a=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Gather&&i.Key==pick);
                    int before=state.pack[Supplies.Stone];if(a){var pt=a.transform.position;Teleport(new Vector3(pt.x,world.Height(pt.x,pt.z)+.1f,pt.z-1),0);}
                    float pause=Time.realtimeSinceStartup+.4f;yield return Wait(()=>Time.realtimeSinceStartup>=pause,1);if(a)Gather(a);
                    yield return Wait(()=>collected.Contains(pick)&&lanLines.Exists(x=>x.Body=="пост подтверждает"),15);
                    Check(a!=null||collected.Contains(pick),"LAN process guest: real starter pickup reached");
                    Check(collected.Contains(pick)&&state.pack[Supplies.Stone]==before+1&&lanLines.Exists(x=>x.Body=="пост подтверждает"),"LAN process guest: one item enters inventory on authoritative award, host chat returns");
                    LanStop();Check(!started&&!LanActive&&panel==Panel.Main,"LAN process guest: clean disconnect to title without a save");
                }
            }finally{if(lan!=null)LanStop();if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;}
        }
    }
}
