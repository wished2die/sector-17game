using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Transparent, test-only adapter for the two local LanSessions. Observes the
        // encoder's actual output (including fragmented TCP reads) without synthesizing game packets.
        sealed class NoiseWireTap : IDisposable
        {
            readonly TcpListener listen=new TcpListener(IPAddress.Loopback,0);
            readonly int hostPort;
            readonly List<byte> a=new List<byte>(),b=new List<byte>();
            readonly byte[] read=new byte[4096];
            TcpClient fromGuest,toHost;
            internal bool LegacyEnvelope=true;
            internal int UpOps,DownOps;
            internal int Port=>((IPEndPoint)listen.LocalEndpoint).Port;
            internal NoiseWireTap(int gamePort){hostPort=gamePort;listen.Start(1);}
            internal void Tick(){
                if(fromGuest==null){
                    if(!listen.Pending())return;
                    fromGuest=listen.AcceptTcpClient();fromGuest.NoDelay=true;
                    toHost=new TcpClient(AddressFamily.InterNetwork){NoDelay=true};
                    toHost.Connect(IPAddress.Loopback,hostPort);
                    fromGuest.SendTimeout=toHost.SendTimeout=1000;
                }
                Copy(fromGuest,toHost,a,ref UpOps);Copy(toHost,fromGuest,b,ref DownOps);
            }
            void Copy(TcpClient src,TcpClient dst,List<byte> rest,ref int ops){
                var input=src.GetStream();var output=dst.GetStream();
                for(int n=0;n<16 && input.DataAvailable;n++){
                    int got=input.Read(read,0,read.Length);if(got<=0)return;
                    for(int i=0;i<got;i++)rest.Add(read[i]);
                    while(rest.Count>=3){
                        int len=rest[0]|(rest[1]<<8);
                        if(len<1 || len>16384){LegacyEnvelope=false;rest.Clear();break;}
                        if(rest.Count<len+2)break;
                        int op=rest[2];
                        if(op<1||op>11)LegacyEnvelope=false;
                        else ops|=1<<op;
                        rest.RemoveRange(0,len+2);
                    }
                    output.Write(read,0,got);
                }
            }
            public void Dispose(){fromGuest?.Close();toHost?.Close();listen.Stop();}
        }

        static LanPeer NoiseCheckPeer(LanSession s,int id){
            foreach(var p in s.Roster)if(p.Id==id)return p;
            return null;
        }

        IEnumerator VerifyNoiseWireRegression()
        {
            int port=TestFreeLanPort();
            var host=new LanSession();var guest=new LanSession();var late=new LanSession();
            var start=new Vector3(7,14,9);
            Vector3 hostPosition=start,guestPosition=start+Vector3.right;
            using(var tap=new NoiseWireTap(port)){
                try{
                    var w=new LanWorldData{Start=start,Seed=884031,Map=1,Terrain=4,Layout=3};
                    if(!host.Host(w,5,port,true) || !guest.Join("127.0.0.1",tap.Port)){
                        Check(false,NoiseCheckTag+"could not start isolated loopback client and host");yield break;
                    }
                    const uint faceId=112244,handId=335566;
                    void Pump(){
                        var me=NoiseCheckPeer(guest,guest.Self);
                        if(guest.Active && me!=null){
                            me.NoiseFace=NoiseSlot.Of(1,faceId,.28f);
                            me.NoiseHand=NoiseSlot.Of(3,handId,.42f);
                            me.NoiseSight.Allow(host.Self);
                            guest.SetPose(guestPosition,10,0,"0");
                        }
                        host.SetPose(hostPosition,0,0,"0");tap.Tick();host.Tick();tap.Tick();guest.Tick();late.Tick();
                    }
                    IEnumerator Wait(Func<bool> done,float limit=6f){
                        float until=Time.realtimeSinceStartup+limit;
                        do{Pump();if(done())yield break;yield return null;}while(Time.realtimeSinceStartup<until);
                    }
                    yield return Wait(()=>guest.Active && NoiseCheckPeer(host,guest.Self)?.NoiseFace.Id==faceId);
                    var other=NoiseCheckPeer(host,guest.Self);
                    bool equipped=other!=null && other.NoiseFace.Kind==1 && other.NoiseFace.Units==NoiseSlot.Pack(.28f) &&
                        other.NoiseHand.Kind==3 && other.NoiseHand.Id==handId && other.NoiseSight.Has(host.Self);
                    Check(equipped,NoiseCheckTag+"real guest pose carries worn/held identity, wear and witnessed host");
                    if(!guest.Active || !equipped)yield break;
                    int measures=0;host.NoiseMeasured=(id,packet)=>{
                        if(id==guest.Self && LanSpeech.Seq(packet)==271 && NoiseAcoustics.Level(packet)>.5f)measures++;
                    };
                    guest.SendVoice(NoiseCheckFrame(.98f,271));
                    yield return Wait(()=>measures==1);
                    Check(measures==1,NoiseCheckTag+"one guest voice frame becomes a host-authoritative sample");
                    string key="glass/fixture17";
                    host.PublishNoiseDamage(key,684);
                    bool Mark(LanSession x)=>x.NoiseWorldDamage.TryGetValue(key,out var wear) && wear==684;
                    yield return Wait(()=>Mark(guest));
                    Check(Mark(host) && Mark(guest),NoiseCheckTag+"authoritative world crack travels to connected guest");
                    other.NoiseFace=NoiseSlot.Of(1,faceId,.72f);
                    if(!late.Join("127.0.0.1",port)){
                        Check(false,NoiseCheckTag+"late guest cannot join isolated session");yield break;
                    }
                    yield return Wait(()=>late.Active && Mark(late) && NoiseCheckPeer(late,guest.Self)?.NoiseFace.Units==NoiseSlot.Pack(.72f));
                    var view=NoiseCheckPeer(late,guest.Self);
                    Check(late.Active && Mark(late) && view!=null && view.NoiseFace.Id==faceId &&
                        view.NoiseFace.Units==NoiseSlot.Pack(.72f) && view.NoiseHand.Id==handId && other.NoiseFace.Units==NoiseSlot.Pack(.72f),
                        NoiseCheckTag+"late guest gets authoritative cracks and gear; stale owner report cannot heal the same mask");
                    if(!late.Active || view==null){Check(false,NoiseCheckTag+"teleport fixture needs three connected peers");yield break;}
                    bool At(LanSession session,int id,Vector3 position){
                        var peer=NoiseCheckPeer(session,id);
                        return peer!=null && (peer.Position-position).sqrMagnitude<.04f;
                    }
                    var names=new List<LanPeer>{new LanPeer{Id=1,Label="Тайга"},new LanPeer{Id=2,Label="Гость"},
                        new LanPeer{Id=3,Label="Тень"},new LanPeer{Id=4,Label="Тень"}};
                    bool identified=TryTpTarget(names,2,"#1",out var byId,out _) && byId.Id==1 &&
                        TryTpTarget(names,2,"Тайга",out var byName,out _) && byName==byId;
                    bool rejected=!TryTpTarget(names,2,"НетТакого",out _,out var unknown) && !string.IsNullOrEmpty(unknown) &&
                        !TryTpTarget(names,2,"Тень",out _,out var ambiguous) && !string.IsNullOrEmpty(ambiguous) &&
                        !TryTpTarget(names,2,"#2",out _,out _);
                    Check(identified && rejected,NoiseCheckTag+"tp resolves a real ID or exact name and refuses unknown, ambiguous and self targets");
                    bool permitted=false;int confirmed=0,unexpected=0;
                    host.CanConsoleTeleport=()=>permitted;
                    guest.CanConsoleTeleport=late.CanConsoleTeleport=()=>true;
                    guest.FindTpLanding=late.FindTpLanding=p=>p.Position+Vector3.right*1.5f;
                    guest.ConfirmSelfTeleport=p=>{guestPosition=p;confirmed++;};
                    late.ConfirmSelfTeleport=p=>{unexpected++;};
                    hostPosition=start+Vector3.forward*180;
                    yield return Wait(()=>NoiseCheckPeer(guest,host.Self)?.Position.z>start.z+170);
                    var initialLate=NoiseCheckPeer(host,late.Self);
                    if(initialLate==null){Check(false,NoiseCheckTag+"late guest missing from host roster");yield break;}
                    var lateStart=initialLate.Position;
                    late.RequestSelfTeleport(host.Self);
                    float until=Time.realtimeSinceStartup+.65f;
                    yield return Wait(()=>Time.realtimeSinceStartup>=until,2);
                    Check(unexpected==0 && At(host,late.Self,lateStart),
                        NoiseCheckTag+"guest cannot teleport when the host has not permitted console teleportation");
                    permitted=true;
                    guest.RequestSelfTeleport(host.Self);
                    yield return Wait(()=>confirmed==1 && At(host,guest.Self,guestPosition) &&
                        At(late,guest.Self,guestPosition));
                    Check(confirmed==1 && (guestPosition-start).magnitude>150 &&
                        (guestPosition-hostPosition).magnitude<3 && At(host,host.Self,hostPosition) &&
                        At(late,guest.Self,guestPosition) && At(host,late.Self,lateStart),
                        NoiseCheckTag+"tp moves only the requester over a long distance, after host acknowledgement, also visible to a third player");
                    bool sent=(tap.UpOps&(1<<5))!=0 && (tap.UpOps&(1<<7))!=0;
                    bool received=(tap.DownOps&(1<<4))!=0 && (tap.DownOps&(1<<10))!=0;
                    Check(tap.LegacyEnvelope && sent && received,NoiseCheckTag+"actual Pose, Voice, Roster and SyncTaken preserve deployed relay opcode and 16 KiB envelope");
                }finally{guest.Dispose();late.Dispose();host.Dispose();}
            }
        }
    }
}
