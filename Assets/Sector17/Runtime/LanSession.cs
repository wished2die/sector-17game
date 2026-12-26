using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed class LanPeer
    {
        internal int Id,Origin,Area,Face,Skin,Hair; internal LanCarAudio CarAudio;
        internal string Space="0",Label;
        internal Vector3 Position;internal float Yaw;
        internal long LastPose,LastTransition;internal Vector3 Outside;internal bool HadOutside,FactionUnavailable;
        internal NoiseSlot NoiseFace,NoiseHand;internal NoiseWitness NoiseSight;
    }
    internal sealed class LanWorldData
    {
        internal int Seed,Map,Terrain,Shop,Bridge,Urban,Layout,Shifts;internal float Clock;
        internal Vector3 Start;
        internal byte ReclamationProgress,StorageDepotProgress;
        internal readonly Dictionary<Vector2Int,byte> ExpandedScpProgress=new Dictionary<Vector2Int,byte>();
        internal bool NoStarterBase;
        internal HashSet<string> Taken=new HashSet<string>(StringComparer.Ordinal);
    }
    // LAN only. Bounded nonblocking IO drained on the game thread, so admission and shared claims are atomic.
    internal sealed partial class LanSession:IDisposable
    {
        const int Revision=15,MaxFrame=16384,MaxQueue=98304;
        enum Op:byte {Hello=1,Welcome,Reject,Roster,Pose,Text,Voice,Claim,Award,SyncTaken,Bye,MimicRevoke,UrbanDoorRequest=13,UrbanDoorState=14,UrbanDoorDenied=15}
        sealed class Link{
            internal Socket Sock;internal int Channel=-1;internal LanPeer Peer;internal string Ticket;
            internal readonly byte[] Rx=new byte[MaxFrame+2];internal int N,Offset,Bytes;
            internal readonly Queue<byte[]> Tx=new Queue<byte[]>();
            internal long Since,Last,RateStart,LastText,LastClaim;
            internal int Messages,Voices,Poses,TpTarget;internal bool Closing;
            internal uint TpSeq,FactionRequestSeq;internal long TpUntil,LastTp,LastFactionRequest;internal Vector3 TpAnchor,FactionGate;internal long FactionGateUntil;
            internal string[] Snapshot;internal int SnapshotAt;
            internal KeyValuePair<string,ushort>[] NoiseSnapshot;internal int NoiseAt;
            internal string[] UrbanDoorSnapshot;internal int UrbanDoorAt;internal long LastUrbanDoor;
        }
        sealed class Prior{internal int Id,Role;internal long Time;}
        readonly Dictionary<string,Prior> prior=new Dictionary<string,Prior>();
        readonly List<Link> links=new List<Link>();
        readonly List<LanPeer> peers=new List<LanPeer>();
        internal IReadOnlyList<LanPeer> Roster=>peers;
        internal LanCarAudio LocalCarAudio;
        internal bool LocalFactionUnavailable; // Avatar state only; no client-supplied target or damage.
        internal bool CarPoseFresh(LanPeer p)=>time.ElapsedMilliseconds-p.LastPose<1800;
        readonly Stopwatch time=Stopwatch.StartNew();
        OnlineTransport relay;
        Socket listener,pending;IAsyncResult dialing;long began,nextRoster,nextPose;int serial=1;
        string ticket;Link upstream;
        internal bool Hosting,Connecting,Active;
        internal int Self,Port;internal string Status="",Address="";
        internal LanWorldData World;
        internal readonly Dictionary<string,ushort> NoiseWorldDamage=new Dictionary<string,ushort>(StringComparer.Ordinal);
        internal Action<int,byte[]> NoiseMeasured;
        internal Action<int,string,string> Chat;internal Action<int,byte[]> Voice;internal Action<int,byte[]> MimicFrame;internal Action<int> MimicRevoked;
        internal Action<int,string,int> Gathered;
        internal Func<LanPeer,string,int> ValidateGather;
        internal string Ticket=>ticket;internal int Face,Skin,Hair;internal string Nick="";
        static string PublicName(string nick,int id){string s=Clean(nick);if(s.Length>24)s=s.Substring(0,24);return string.IsNullOrWhiteSpace(s)?"Игрок "+id:s;}
        internal static bool Local(IPAddress a){
            if(a==null || a.AddressFamily!=AddressFamily.InterNetwork)return false;
            var b=a.GetAddressBytes();return b[0]==10 || b[0]==127 || (b[0]==192&&b[1]==168) ||
                (b[0]==172&&b[1]>=16&&b[1]<=31) || (b[0]==169&&b[1]==254);
        }
        internal static bool GoodSpace(string s){if(string.IsNullOrEmpty(s)||s.Length>24)return false;
            foreach(char c in s)if(!((c>='0'&&c<='9')||(c>='a'&&c<='f')||c==':'))return false;return true;}
        internal static bool Canonical(int area,string space){
            if(area==0)return space=="0";
            if(area<1||area>10||space==null)return false;
            string prefix=area.ToString(System.Globalization.CultureInfo.InvariantCulture)+":";
            if(!space.StartsWith(prefix,StringComparison.Ordinal)||space.Length!=prefix.Length+8)return false;
            for(int i=prefix.Length;i<space.Length;i++){char c=space[i];if(!((c>='0'&&c<='9')||(c>='a'&&c<='f')))return false;}return true;
        }
        internal static bool ValidReclamation(byte m)=>m<16&&((m&4)==0||(m&2)!=0)&&((m&8)==0||(m&5)==5);
        internal static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        static bool ValidPos(Vector3 p)=>Finite(p.x)&&Finite(p.y)&&Finite(p.z)&&Mathf.Abs(p.x)<=1000000&&Mathf.Abs(p.z)<=1000000&&Mathf.Abs(p.y)<=100000;
        bool ValidWorldPose(Vector3 p,int area)=>ValidPos(p)&&(area!=0||World==null||!WorldBounds.Enabled(World.Layout)||WorldBounds.Contains(p));
        static bool AllowedPort(int p)=>p>=1024&&p<=65535;
        internal static string Clean(string s){
            if(s==null)return "";var b=new StringBuilder();foreach(char c in s){
                if(b.Length>=180)break;
                if(!char.IsControl(c)&&!char.IsSurrogate(c)&&c!='<'&&c!='>'&&char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format)b.Append(c);
            }return b.ToString().Trim();
        }
        static void Str(BinaryWriter w,string s,int max){var b=Encoding.UTF8.GetBytes(s??"");if(b.Length>max)throw new IOException();w.Write((ushort)b.Length);w.Write(b);}
        static string Str(BinaryReader r,int max){int n=r.ReadUInt16();if(n>max || n>r.BaseStream.Length-r.BaseStream.Position)throw new IOException();return new UTF8Encoding(false,true).GetString(r.ReadBytes(n));}
        static void Vec(BinaryWriter w,Vector3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
        static Vector3 Vec(BinaryReader r){var p=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());if(!ValidPos(p))throw new IOException();return p;}
        static byte[] Frame(Op op,Action<BinaryWriter> payload=null){
            using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){w.Write((ushort)0);w.Write((byte)op);payload?.Invoke(w);int n=(int)m.Length-2;if(n>MaxFrame)throw new IOException();m.Position=0;w.Write((ushort)n);return m.ToArray();}
        }
        static void Enqueue(Link l,byte[] b,bool lossy=false){
            if(l==null||(l.Sock==null&&l.Channel<0))return;if(lossy&&l.Bytes>8192)return;
            if(l.Bytes+b.Length>MaxQueue){l.Closing=true;return;}l.Tx.Enqueue(b);l.Bytes+=b.Length;
        }
        void Broadcast(byte[] b,bool lossy=false){foreach(var l in links)if(l.Peer!=null&&!l.Closing)Enqueue(l,b,lossy);}
        // An administrative clock seek is published promptly over the existing authoritative roster.
        // Reliable queueing avoids dropping the first update on either a LAN or online connection.
        internal void PublishHostClock(float value,int shifts){
            if(!Active||!Hosting||World==null||!Finite(value)||value<0f||shifts<0)return;
            World.Clock=value;World.Shifts=shifts;
            Broadcast(PackRoster());nextRoster=time.ElapsedMilliseconds+100;
        }
        LanPeer Find(int id)=>peers.Find(x=>x.Id==id);
        static LanPeer Person(int id,int role,Vector3 p,int face,int skin,int hair)=>new LanPeer{Id=id,Origin=role,Position=p,Label="Игрок "+id,Face=Mathf.Clamp(face,0,DClassArt.FaceCount-1),Skin=Mathf.Clamp(skin,0,DClassArt.SkinCount-1),Hair=Mathf.Clamp(hair,0,DClassArt.HairCount-1)};
        static void Close(Socket s){try{s?.Dispose();}catch(SocketException){}}
        internal bool Host(LanWorldData data,int role,int port,bool loopback=false,OnlineTransport via=null){
            if(Active||Connecting||data==null||role<3||role>7||!AllowedPort(port)||
                data.Layout<0||data.Layout>SketchRegion.CurrentLayout||!ExpandedScpWire.Valid(data.Layout,data.ExpandedScpProgress)||!StorageDepotWire.Valid(data.Layout,data.StorageDepotProgress)||!ValidReclamation(data.ReclamationProgress)||(data.Layout<ZoneWorld.ReclamationLayout&&data.ReclamationProgress!=0)||
                (WorldBounds.Enabled(data.Layout)&&!WorldBounds.Contains(data.Start)))return false;
            relay=via;
            if(relay==null)try{
                listener=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);listener.ExclusiveAddressUse=true;
                listener.Bind(new IPEndPoint(loopback?IPAddress.Loopback:IPAddress.Any,port));listener.Listen(6);listener.Blocking=false;
            }catch(SocketException){Close(listener);listener=null;Status="Не удалось открыть TCP-порт";return false;}
            World=data;Port=port;Active=Hosting=true;Self=1;var me=Person(1,role,data.Start,Face,Skin,Hair);me.Label=PublicName(Nick,1);peers.Add(me);Status=via==null?"Мир открыт для локальной сети":"Мир открыт для друзей через сервер";
            return true;
        }
        internal bool Join(string ip,int port,string previous=""){
            if(Active||Connecting||!AllowedPort(port)||!IPAddress.TryParse(ip,out var addr)||!Local(addr)){Status="Нужен локальный IPv4 и порт 1024–65535";return false;}
            try{
                pending=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);dialing=pending.BeginConnect(addr,port,null,null);
                Connecting=true;Address=addr.ToString();Port=port;ticket=previous??"";began=time.ElapsedMilliseconds;Status="Подключение…";return true;
            }catch(SocketException){Close(pending);pending=null;Status="Не удалось подключиться";return false;}
        }
        internal bool JoinRelay(OnlineTransport via,string previous){
            if(via==null||!via.Open||Active||Connecting)return false;relay=via;Connecting=true;ticket=previous??"";
            upstream=AddChannel(0);SendHello();began=time.ElapsedMilliseconds;Status="Подключение к миру друга…";return true;
        }
        void SendHello(){Enqueue(upstream,Frame(Op.Hello,w=>{w.Write(Revision);Str(w,ticket,40);w.Write((byte)Face);w.Write((byte)Skin);w.Write((byte)Hair);Str(w,PublicName(Nick,0)=="Игрок 0"?"":PublicName(Nick,0),96);}));}
        Link AddChannel(int c){var l=new Link{Channel=c,Since=time.ElapsedMilliseconds,Last=time.ElapsedMilliseconds};links.Add(l);return l;}
        bool PumpRelay(long now){
            if(relay.Closed){Fail("Связь с сервером потеряна");return false;}
            for(int i=0;i<192&&relay.TryRead(out var msg);i++){
                int c=OnlineTransport.Channel(msg);if(c<0||(!Hosting&&c!=0)){Fail("Некорректный канал сервера");return false;}
                var l=links.Find(x=>x.Channel==c);
                if(msg[0]==1&&Hosting&&c>0){if(l==null&&links.Count<4)AddChannel(c);else relay.Send(4,c);continue;}
                if(msg[0]==2&&Hosting){if(l!=null)Remove(l);continue;}
                if(msg[0]!=3||l==null||l.Closing)continue;
                try{using(var m=new MemoryStream(msg,7,msg.Length-7,false))using(var r=new BinaryReader(m)){
                    Handle(l,(Op)r.ReadByte(),r,now);if(m.Position!=m.Length)throw new IOException();}l.Last=now;}
                catch(Exception e) when(e is IOException||e is ArgumentException||e is OverflowException){
                    if(!Hosting){Fail("Несовместимый ответ мира");return false;}relay.Send(4,c);Remove(l);
                }
            }return true;
        }
        Link Add(Socket s){s.NoDelay=true;s.Blocking=false;var l=new Link{Sock=s,Since=time.ElapsedMilliseconds,Last=time.ElapsedMilliseconds};links.Add(l);return l;}
        internal void Tick(){
            long now=time.ElapsedMilliseconds;
            if(tpWanted!=0&&now>tpDeadline){tpWanted=0;TpNote("Хозяин не подтвердил телепорт вовремя.");}
            if(relay!=null&&!PumpRelay(now))return;
            if(Connecting&&pending!=null){
                if(now-began>6000){Fail("Хост не отвечает");return;}
                if(dialing.IsCompleted)try{pending.EndConnect(dialing);upstream=Add(pending);pending=null;
                    SendHello();
                }catch(SocketException){Fail("Не удалось подключиться к хосту");return;}
            }
            if(Hosting&&listener!=null)try{for(int i=0;i<3&&listener.Poll(0,SelectMode.SelectRead);i++){
                var s=listener.Accept();if(!Local(((IPEndPoint)s.RemoteEndPoint).Address)||links.Count>=9){Close(s);continue;}Add(s);
            }}catch(SocketException){}
            for(int i=links.Count-1;i>=0;i--){
                var l=links[i];bool keep=true;
                try{
                    int calls=0;
                    while(l.Sock!=null && !l.Closing && calls++<48){
                        if(l.N>=3){int size=l.Rx[0]|(l.Rx[1]<<8);if(size<1||size>MaxFrame)throw new IOException();
                            if(l.N>=size+2){
                                using(var m=new MemoryStream(l.Rx,2,size,false))using(var r=new BinaryReader(m)){
                                    Handle(l,(Op)r.ReadByte(),r,now);
                                    if(m.Position!=m.Length)throw new IOException();
                                }
                                Buffer.BlockCopy(l.Rx,size+2,l.Rx,0,l.N-size-2);l.N-=size+2;l.Last=now;continue;
                            }}
                        if(!l.Sock.Poll(0,SelectMode.SelectRead))break;
                        int n=l.Sock.Receive(l.Rx,l.N,l.Rx.Length-l.N,SocketFlags.None);if(n==0){keep=false;break;}l.N+=n;
                    }
                    if(Hosting&&l.Snapshot!=null&&l.Bytes<8192){
                        int end=Math.Min(l.Snapshot.Length,l.SnapshotAt+48);
                        var batch=new List<string>(end-l.SnapshotAt);while(l.SnapshotAt<end)batch.Add(l.Snapshot[l.SnapshotAt++]);SendTaken(l,batch);
                        if(end==l.Snapshot.Length)l.Snapshot=null;
                    }
                    if(Hosting&&l.NoiseSnapshot!=null&&l.Bytes<8192){
                        int take=Math.Min(12,l.NoiseSnapshot.Length-l.NoiseAt);int start=l.NoiseAt;
                        Enqueue(l,Frame(Op.SyncTaken,w=>{w.Write((byte)255);w.Write((byte)take);for(int j=0;j<take;j++){
                            var v=l.NoiseSnapshot[start+j];Str(w,v.Key,100);w.Write(v.Value);}}));
                        l.NoiseAt+=take;if(l.NoiseAt==l.NoiseSnapshot.Length)l.NoiseSnapshot=null;
                    }
                    TickUrbanDoorSnapshot(l);
                    int budget=24576;
                    while(l.Tx.Count>0 && budget>0 && (l.Channel>=0||l.Sock.Poll(0,SelectMode.SelectWrite))){
                        var b=l.Tx.Peek();if(l.Channel>=0){if(!relay.Send(3,l.Channel,b)){keep=false;break;}l.Tx.Dequeue();l.Bytes-=b.Length;budget-=b.Length;continue;}int n=l.Sock.Send(b,l.Offset,Math.Min(b.Length-l.Offset,budget),SocketFlags.None);
                        if(n<=0){keep=false;break;}l.Offset+=n;l.Bytes-=n;budget-=n;if(l.Offset==b.Length){l.Tx.Dequeue();l.Offset=0;}
                    }
                }catch(SocketException e){if(e.SocketErrorCode!=SocketError.WouldBlock)keep=false;}
                 catch(Exception e) when(e is IOException||e is ArgumentException||e is ObjectDisposedException){keep=false;}
                if(l.Closing&&l.Tx.Count==0)keep=false;
                if(now-l.Last>(Hosting&&l.Peer==null||!Hosting&&Connecting?6500:30000))keep=false;
                if(!keep){if(Hosting&&l.Channel>=0)relay.Send(4,l.Channel);if(!Hosting){Fail(Status.StartsWith("Отказ")?Status:"Связь с хостом потеряна");return;}Remove(l);}
            }
            if(Hosting&&now>=nextRoster){nextRoster=now+100;Broadcast(PackRoster(),true);}
            if(Hosting)TickFactionSnapshots(now);
        }
        void Reject(Link l,string reason){Enqueue(l,Frame(Op.Reject,w=>Str(w,reason,240)));l.Closing=true;}
        void Remove(Link l){Close(l.Sock);links.Remove(l);if(l.Peer!=null){peers.Remove(l.Peer);
            RevokeMimic(l.Peer.Id);if(prior.Count>=24)prior.Clear();prior[l.Ticket]=new Prior{Id=l.Peer.Id,Role=l.Peer.Origin,Time=time.ElapsedMilliseconds};}}
        void Fail(string reason){Dispose();Status=reason;}
        internal Func<LanPeer,LanPeer,bool> AuthoredSiteLift,ExpandedPose;
        internal void SetPose(Vector3 pos,float yaw,int area,string space){
            if(!Active||!ValidWorldPose(pos,area)||!Finite(yaw)||!Canonical(area,space))return;
            var me=Find(Self);if(me==null)return;
            me.CarAudio=area==0?LocalCarAudio:default;me.Position=pos;me.Yaw=Mathf.Repeat(yaw,360);me.Area=area;me.Space=space;me.LastPose=time.ElapsedMilliseconds;
            if(!Hosting&&tpWanted==0&&time.ElapsedMilliseconds>=nextPose){nextPose=time.ElapsedMilliseconds+85;Enqueue(upstream,Frame(Op.Pose,w=>{w.Write((byte)0);Pose(w,me);w.Write(LocalFactionUnavailable);}),true);}
        }
        static void Pose(BinaryWriter w,LanPeer p){Vec(w,p.Position);w.Write(p.Yaw);w.Write((byte)p.Area);Str(w,p.Space,24);p.NoiseFace.Write(w);p.NoiseHand.Write(w);p.NoiseSight.Write(w);p.CarAudio.Write(w);}
        static void Pose(BinaryReader r,LanPeer p){var v=Vec(r);float yaw=r.ReadSingle();int area=r.ReadByte();string sp=Str(r,24);
            if(!Finite(yaw)||!Canonical(area,sp))throw new IOException();p.Position=v;p.Yaw=Mathf.Repeat(yaw,360);p.Area=area;p.Space=sp;
            p.NoiseFace=NoiseSlot.Read(r);p.NoiseHand=NoiseSlot.Read(r);p.NoiseSight=NoiseWitness.Read(r);p.CarAudio=LanCarAudio.Read(r);}
        byte[] PackRoster()=>Frame(Op.Roster,w=>{w.Write(World.Clock);w.Write(World.Shifts);w.Write(World.ReclamationProgress);ExpandedScpWire.Write(w,World.ExpandedScpProgress);StorageDepotWire.Write(w,World.Layout,World.StorageDepotProgress);w.Write((byte)peers.Count);
            foreach(var p in peers){if(!CarPoseFresh(p))p.CarAudio=default;w.Write(p.Id);w.Write((byte)p.Origin);w.Write((byte)p.Face);w.Write((byte)p.Skin);w.Write((byte)p.Hair);Str(w,PublicName(p.Label,p.Id),96);Pose(w,p);}});
        void Welcome(Link l,string old,int face,int skin,int hair,string nick,long now){
            if(peers.Count>=5){Reject(l,"В мире уже пять игроков");return;}
            if(old.Length>0&&links.Exists(v=>v.Peer!=null&&v.Ticket==old)){Reject(l,"Этот игрок уже подключён");return;}
            int id=0,role=0;
            if(old.Length>0&&prior.TryGetValue(old,out var past)&&now-past.Time<120000){id=past.Id;if(!peers.Exists(p=>p.Origin==past.Role))role=past.Role;prior.Remove(old);}
            if(id==0)id=++serial;if(role==0){for(int n=3;n<=7;n++)if(!peers.Exists(p=>p.Origin==n)){role=n;break;}}
            if(role==0){Reject(l,"Нет свободного происхождения");return;}
            var p=Person(id,role,World.Start,face,skin,hair);p.Label=PublicName(nick,id);l.Peer=p;l.Ticket=Guid.NewGuid().ToString("N");peers.Add(p);
            Enqueue(l,Frame(Op.Welcome,w=>{w.Write(Revision);w.Write(id);w.Write((byte)role);Str(w,l.Ticket,40);w.Write(World.Seed);
                foreach(int v in new[]{World.Map,World.Terrain,World.Shop,World.Bridge,World.Urban,World.Layout})w.Write((byte)v);
                Vec(w,World.Start);w.Write(World.Clock);w.Write(World.Shifts);w.Write(World.NoStarterBase);w.Write(World.ReclamationProgress);ExpandedScpWire.Write(w,World.ExpandedScpProgress);StorageDepotWire.Write(w,World.Layout,World.StorageDepotProgress);}));
            if(NoiseWorldDamage.Count>0)l.NoiseSnapshot=new List<KeyValuePair<string,ushort>>(NoiseWorldDamage).ToArray();
            PrepareUrbanDoorSnapshot(l);
            if(World.Taken.Count>0){l.Snapshot=new string[World.Taken.Count];World.Taken.CopyTo(l.Snapshot);}Enqueue(l,PackRoster());
        }
        // SyncTaken is the bounded world-state snapshot. v2 reserves record kind 255 for fragile-item wear.
        // Guests never originate these updates; absolute monotonic values make duplicate/late snapshots harmless.
        internal void PublishNoiseDamage(string key,ushort units){
            if(!Hosting||!Active||units<1||units>1000||!NoiseKeys.Valid(key))return;
            NoiseWorldDamage.TryGetValue(key,out var old);
            if(old>=units||units<1000&&old>0&&units/40==old/40||old==0&&NoiseWorldDamage.Count>=8192)return;
            NoiseWorldDamage[key]=units;Broadcast(Frame(Op.SyncTaken,w=>{w.Write((byte)255);w.Write((byte)1);Str(w,key,100);w.Write(units);}));
        }
        void SendTaken(Link l,List<string> keys)=>Enqueue(l,Frame(Op.SyncTaken,w=>{w.Write((byte)keys.Count);foreach(var k in keys)Str(w,k,80);}));
        void Handle(Link l,Op op,BinaryReader r,long now){
            if(now-l.RateStart>=1000){l.Messages=l.Voices=l.Poses=0;l.RateStart=now;}
            if(++l.Messages>130 && Hosting)throw new IOException();
            if(Hosting&&l.Peer==null){
                if(op!=Op.Hello||r.ReadInt32()!=Revision){Reject(l,"Несовместимая версия игры. Обновите игру у всех участников.");r.BaseStream.Position=r.BaseStream.Length;return;}
                string old=Str(r,40);int f=r.ReadByte(),s=r.ReadByte(),h=r.ReadByte();string nick=Str(r,96);if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();Welcome(l,old,f,s,h,nick,now);return;
            }
            if(!Hosting&&!Active){
                if(op==Op.Reject){Status="Отказ: "+Str(r,240);l.Closing=true;return;}
                if(op!=Op.Welcome||r.ReadInt32()!=Revision)throw new IOException();
                Self=r.ReadInt32();int role=r.ReadByte();ticket=Str(r,40);
                var w=new LanWorldData{Seed=r.ReadInt32(),Map=r.ReadByte(),Terrain=r.ReadByte(),Shop=r.ReadByte(),Bridge=r.ReadByte(),Urban=r.ReadByte(),Layout=r.ReadByte(),Start=Vec(r),Clock=r.ReadSingle(),Shifts=r.ReadInt32(),NoStarterBase=r.ReadBoolean(),ReclamationProgress=r.ReadByte()};
                ExpandedScpWire.Read(r,w.Layout,w.ExpandedScpProgress);
                w.StorageDepotProgress=StorageDepotWire.Read(r,w.Layout);
                if(!ValidReclamation(w.ReclamationProgress)||(w.Layout<ZoneWorld.ReclamationLayout&&w.ReclamationProgress!=0)||role<3||role>7||Self<2||w.Map>1||w.Layout>SketchRegion.CurrentLayout||w.Terrain>4||w.Shop>1||w.Bridge>1||w.Urban>4||!Finite(w.Clock)||w.Shifts<0)throw new IOException();
                if(WorldBounds.Enabled(w.Layout)&&!WorldBounds.Contains(w.Start))throw new IOException();
                World=w;peers.Add(Person(Self,role,w.Start,Face,Skin,Hair));Active=true;Connecting=false;Status="Подключено к миру";return;
            }
            if(Hosting){var p=l.Peer;
                if(op==Op.Pose){
                    int type=r.ReadByte();if(type==FactionActionKind){ReadFactionRequest(l,r,now);return;}if(type!=0){HostTp(l,type,r,now);return;}
                    if(++l.Poses>35)throw new IOException();var candidate=new LanPeer();Pose(r,candidate);byte inactive=r.ReadByte();if(inactive>1||r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();
                    int area=candidate.Area;var pos=candidate.Position;bool changed=p.Space!=candidate.Space;
                    // Reject exterior boundary violations without accepting movement or transition timestamps.
                    if(!ValidWorldPose(pos,area)||ExpandedPose!=null&&!ExpandedPose(p,candidate))return;
                    if(changed){
                        if(p.LastTransition>0&&now-p.LastTransition<450)return;
                        if(area>0){
                            // All interior portals materialize at a deterministic room entrance below the world.
                            // One cannot change an instance tag to teleport across the surface.
                            if(area==p.Area)return;
                            bool legacyRoom=pos.y<=-55 && pos.y>=-240 && Mathf.Abs(pos.x)<=550 && Mathf.Abs(pos.z)<=550;
                            if((!legacyRoom||World.Layout>=Interior.ExpandedComplexLayout&&(area==(int)Location.Wing||area==(int)Location.Vault)) && (AuthoredSiteLift==null || !AuthoredSiteLift(p,candidate)))return;
                            if(p.Area==0){p.Outside=p.Position;p.HadOutside=true;}
                        }else if(!p.HadOutside || ((p.Outside-pos).sqrMagnitude>80*80 && (World.Start-pos).sqrMagnitude>12*12))return;
                        p.LastTransition=now;l.FactionGateUntil=0;
                    }else{
                        float limit=18+Mathf.Min(8,Mathf.Max(0,now-p.LastPose)/1000f)*95;
                        bool gate=area==0&&l.FactionGateUntil>0&&now<=l.FactionGateUntil&&(pos-l.FactionGate).sqrMagnitude<=9;
                        if(!gate&&(p.Position-pos).sqrMagnitude>limit*limit && (area!=0||(pos-World.Start).sqrMagnitude>12*12))return;
                        if(gate)l.FactionGateUntil=0;
                    }
                    p.Position=pos;p.Space=candidate.Space;p.Area=area;p.Yaw=candidate.Yaw;p.LastPose=now;p.FactionUnavailable=inactive!=0;
                    // The owner supplies the initial saved wear only when equipping a different physical item.
                    // A client pose can never advance or repair an already tracked item's authoritative wear.
                    if(!p.NoiseFace.Same(candidate.NoiseFace))p.NoiseFace=candidate.NoiseFace;
                    if(!p.NoiseHand.Same(candidate.NoiseHand))p.NoiseHand=candidate.NoiseHand;
                    p.NoiseSight=candidate.NoiseSight;p.CarAudio=area==0?candidate.CarAudio:default;return;
                }
                if(op==Op.Text){var msg=Clean(Str(r,720));if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();if(msg.Length>0&&(l.LastText==0||now-l.LastText>=350)){l.LastText=now;ServerText(p,msg);}return;}
                if(op==Op.Voice){if(r.BaseStream.Length-r.BaseStream.Position!=LanSpeech.Bytes+1)throw new IOException();byte consent=r.ReadByte();if(consent>1)throw new IOException();var b=r.ReadBytes(LanSpeech.Bytes);if(!LanSpeech.Valid(b))throw new IOException();if(++l.Voices<=60)ServerVoice(p,b,consent==1);return;}
                if(op==Op.MimicRevoke){if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();RevokeMimic(p.Id);return;}
                if(op==Op.UrbanDoorRequest){HandleUrbanDoorRequest(l,r,now);return;}
                if(op==Op.Claim){var k=Str(r,80);if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();if(l.LastClaim==0||now-l.LastClaim>=100){l.LastClaim=now;Grant(p,k);}return;}
                if(op==Op.Bye){l.Closing=true;return;}throw new IOException();
            }
            if(op==Op.Pose){int kind=r.ReadByte();if(kind==FactionEffectKind)ReadFactionEffect(r);else GuestTp(kind,r);return;}
            if(op==Op.Roster){
                float clock=r.ReadSingle();int shifts=r.ReadInt32();byte reclamation=r.ReadByte();ExpandedScpWire.Read(r,World.Layout,World.ExpandedScpProgress);byte depot=StorageDepotWire.Read(r,World.Layout);int n=r.ReadByte();if(!ValidReclamation(reclamation)||(World.Layout<ZoneWorld.ReclamationLayout&&reclamation!=0)||n<1||n>5||!Finite(clock)||shifts<0)throw new IOException();
                World.Clock=clock;World.Shifts=shifts;World.ReclamationProgress=reclamation;World.StorageDepotProgress=depot;var fresh=new List<LanPeer>(n);int roles=0;
                for(int i=0;i<n;i++){int id=r.ReadInt32(),v=r.ReadByte();if(id<1||v<3||v>7||(roles&(1<<v))!=0||fresh.Exists(p=>p.Id==id))throw new IOException();
                    roles|=1<<v;var p=Person(id,v,default,r.ReadByte(),r.ReadByte(),r.ReadByte());p.Label=PublicName(Str(r,96),id);Pose(r,p);if(!ValidWorldPose(p.Position,p.Area))throw new IOException();p.LastPose=now;fresh.Add(p);}
                if(!fresh.Exists(p=>p.Id==Self))throw new IOException();peers.Clear();peers.AddRange(fresh);return;
            }
            if(op==Op.Text){int id=r.ReadInt32();string msg=Clean(Str(r,720));if(msg.Length>0)Chat?.Invoke(id,Find(id)?.Label??("Игрок "+id),msg);return;}
            if(op==Op.Voice){int id=r.ReadInt32();if(r.BaseStream.Length-r.BaseStream.Position!=LanSpeech.Bytes+1)throw new IOException();byte consent=r.ReadByte();if(consent>1)throw new IOException();var b=r.ReadBytes(LanSpeech.Bytes);if(!LanSpeech.Valid(b))throw new IOException();if(consent==1)MimicFrame?.Invoke(id,b);else MimicRevoked?.Invoke(id);Voice?.Invoke(id,b);return;}
            if(op==Op.MimicRevoke){int id=r.ReadInt32();if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();MimicRevoked?.Invoke(id);return;}
            if(op==Op.SyncTaken){int n=r.ReadByte();if(n==FactionSnapshotKind){ReadFactionSnapshot(r);return;}if(n==255){n=r.ReadByte();if(n<1||n>12)throw new IOException();for(int i=0;i<n;i++){
                    string k=Str(r,100);ushort wear=r.ReadUInt16();if(!NoiseKeys.Valid(k)||wear<1||wear>1000||NoiseWorldDamage.Count>=8192&&!NoiseWorldDamage.ContainsKey(k))throw new IOException();
                    NoiseWorldDamage.TryGetValue(k,out var old);if(wear>old)NoiseWorldDamage[k]=wear;}return;}if(n>96)throw new IOException();for(int i=0;i<n;i++){string key=Str(r,80);if(World.Taken.Count>=8192&&!World.Taken.Contains(key))throw new IOException();World.Taken.Add(key);}return;}
            if(op==Op.UrbanDoorState){ReadUrbanDoorState(r);return;}
            if(op==Op.UrbanDoorDenied){ReadUrbanDoorDenied(r);return;}
            if(op==Op.Award){int winner=r.ReadInt32();string k=Str(r,80);int item=r.ReadInt32();if(item!=Supplies.Stone&&item!=Supplies.Stick)throw new IOException();
                if(World.Taken.Count<8192&&World.Taken.Add(k))Gathered?.Invoke(winner,k,item);return;}
            if(op==Op.Bye){l.Closing=true;return;}throw new IOException();
        }
        void ServerText(LanPeer p,string m){Chat?.Invoke(p.Id,p.Label,m);Broadcast(Frame(Op.Text,w=>{w.Write(p.Id);Str(w,m,720);}));}
        internal bool SendText(string s){s=Clean(s);if(!Active||s.Length==0)return false;if(Hosting)ServerText(Find(Self),s);else Enqueue(upstream,Frame(Op.Text,w=>Str(w,s,720)));return true;}
        static bool Near(LanPeer a,LanPeer b)=>a.Area==b.Area&&a.Space==b.Space&&(a.Position-b.Position).sqrMagnitude<45*45;
        void ServerVoice(LanPeer sender,byte[] b,bool consent){
            NoiseMeasured?.Invoke(sender.Id,b);
            if(!consent)MimicRevoked?.Invoke(sender.Id);
            if(sender.Id!=Self&&Near(sender,Find(Self))){if(consent)MimicFrame?.Invoke(sender.Id,b);Voice?.Invoke(sender.Id,b);}
            var msg=Frame(Op.Voice,w=>{w.Write(sender.Id);w.Write((byte)(consent?1:0));w.Write(b);});foreach(var l in links)if(l.Peer!=null&&l.Peer.Id!=sender.Id&&Near(sender,l.Peer))Enqueue(l,msg,true);
        }
        internal bool SendVoice(byte[] b,bool consent=false){if(!Active||!LanSpeech.Valid(b))return false;if(Hosting)ServerVoice(Find(Self),b,consent);else Enqueue(upstream,Frame(Op.Voice,w=>{w.Write((byte)(consent?1:0));w.Write(b);}),true);return true;}
        void RevokeMimic(int id){MimicRevoked?.Invoke(id);Broadcast(Frame(Op.MimicRevoke,w=>w.Write(id)));}
        internal void RevokeVoiceMimic(){if(!Active)return;if(Hosting)RevokeMimic(Self);else Enqueue(upstream,Frame(Op.MimicRevoke,w=>{}));}
        void Grant(LanPeer p,string key){if(World.Taken.Count>=8192||World.Taken.Contains(key)||p.Area!=0||p.Space!="0")return;
            int item=ValidateGather?.Invoke(p,key)??-1;if(item!=Supplies.Stone&&item!=Supplies.Stick)return;
            World.Taken.Add(key);Gathered?.Invoke(p.Id,key,item);Broadcast(Frame(Op.Award,w=>{w.Write(p.Id);Str(w,key,80);w.Write(item);}));}
        internal bool Claim(string key){if(!Active||string.IsNullOrEmpty(key)||key.Length>80)return false;if(Hosting)Grant(Find(Self),key);else Enqueue(upstream,Frame(Op.Claim,w=>Str(w,key,80)));return true;}
        public void Dispose(){relay?.Dispose();relay=null;foreach(var l in links)Close(l.Sock);links.Clear();Close(listener);Close(pending);listener=pending=null;upstream=null;peers.Clear();prior.Clear();NoiseWorldDamage.Clear();ClearUrbanDoorWire();ClearFactionTransport();Active=Connecting=Hosting=false;Self=0;}
    }
}
