using System;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class LanSession
    {
        // Explicit v4 subtypes of existing ops: the relay forwards ops 1..11 unchanged.
        // TCP/WSS preserve ordering. Snapshots replace complete state and can be dropped
        // under send backpressure; the next one repairs any gap, including on late join.
        const byte FactionSnapshotKind=254,FactionActionKind=7,FactionEffectKind=8;
        internal Func<FactionWarSave> FactionSource;
        internal Func<LanPeer,int,int,bool> FactionAction;
        internal Action<int,int,Vector3> FactionEffect;
        internal FactionWarSave FactionSnapshot {get; private set;}
        long nextFactionSnapshot,nextFactionRequest;
        uint sentFactionRequest;
        void ClearFactionTransport(){
            FactionSnapshot=null;nextFactionSnapshot=nextFactionRequest=0;sentFactionRequest=0;
        }
        void TickFactionSnapshots(long now){
            if(!Active||peers.Count<2||FactionSource==null||now<nextFactionSnapshot)return;
            nextFactionSnapshot=now+350;
            var state=FactionSource();
            if(state==null||!FactionWar.Valid(state,World.Seed))return;
            Broadcast(Frame(Op.SyncTaken,w=>{w.Write(FactionSnapshotKind);FactionWire.Write(w,state);}),true);
        }
        void ReadFactionSnapshot(BinaryReader r){
            if(Hosting||!Active||World==null)throw new IOException();
            var state=FactionWire.Read(r);
            if(r.BaseStream.Position!=r.BaseStream.Length||!FactionWar.Valid(state,World.Seed))throw new IOException();
            FactionSnapshot=state;
        }
        static bool SquadField(int id)=>id>=0&&id<8;
        internal bool SendFactionRequest(int squad,int kind){
            long now=time.ElapsedMilliseconds;
            if(Hosting||!Active||upstream==null||!SquadField(squad)||kind<0||kind>1||now<nextFactionRequest)return false;
            var me=Find(Self);if(me==null||me.Area!=0||me.Space!="0")return false;
            nextFactionRequest=now+330;
            if(++sentFactionRequest==0)sentFactionRequest++;
            Enqueue(upstream,Frame(Op.Pose,w=>{w.Write(FactionActionKind);w.Write(sentFactionRequest);w.Write((ushort)squad);w.Write((byte)kind);}));return true;
        }
        void ReadFactionRequest(Link l,BinaryReader r,long now){
            uint seq=r.ReadUInt32();int squad=r.ReadUInt16(),kind=r.ReadByte();
            if(r.BaseStream.Position!=r.BaseStream.Length||!Hosting||seq==0||kind>1||!SquadField(squad))throw new IOException();
            var p=l.Peer;
            if(seq<=l.FactionRequestSeq)return;
            l.FactionRequestSeq=seq;
            if(p==null||p.Area!=0||p.Space!="0"||p.LastPose<=0||now-p.LastPose>1800||
                (l.LastFactionRequest!=0&&now-l.LastFactionRequest<300))return;
            l.LastFactionRequest=now;
            // Do not accept client health, target position, allegiance or damage. The runtime
            // checks its own loaded target, accepted pose, line of sight and action restrictions.
            FactionAction?.Invoke(p,squad,kind);
        }
        internal bool SendFactionEffect(int recipient,int kind,int squad,Vector3? destination=null){
            if(!Hosting||!Active||recipient==Self||kind<0||kind>3||!SquadField(squad))return false;
            var l=links.Find(x=>!x.Closing&&x.Peer!=null&&x.Peer.Id==recipient);
            if(l==null||((kind==0||kind==3)&&l.Peer.FactionUnavailable)||l.Peer.Area!=0||l.Peer.Space!="0"||l.Peer.LastPose<=0||time.ElapsedMilliseconds-l.Peer.LastPose>1800)return false;
            if(kind==1||kind==2){if(!destination.HasValue||!ValidWorldPose(destination.Value,0))return false;
                l.FactionGate=destination.Value;l.FactionGateUntil=time.ElapsedMilliseconds+5000;
            }
            Enqueue(l,Frame(Op.Pose,w=>{w.Write(FactionEffectKind);w.Write((byte)kind);w.Write((ushort)squad);if(kind==1||kind==2)Vec(w,l.FactionGate);}));return true;
        }
        void ReadFactionEffect(BinaryReader r){
            int kind=r.ReadByte(),squad=r.ReadUInt16();var target=kind==1||kind==2?Vec(r):Vector3.zero;
            if(r.BaseStream.Position!=r.BaseStream.Length||Hosting||!Active||kind>3||!SquadField(squad))throw new IOException();
            FactionEffect?.Invoke(kind,squad,target);
        }
    }

    internal sealed partial class SectorGame
    {
        void BindLanFactions(LanSession s){
            s.FactionSource=()=>s==lan&&started?state?.factionWar:null;
            s.FactionAction=(peer,id,kind)=>s==lan&&s.Hosting&&started&&state?.factionWar!=null&&HostFactionAction(peer,id,kind);
            s.FactionEffect=(kind,id,destination)=>{
                if(s==lan&&lanGuestWorld&&started&&state?.factionWar!=null&&LanLocalArea==0&&LanLocalSpace=="0"&&
                    !OnResearchFloor&&panel!=Panel.Lost)ReceiveFactionEffect(kind,id,destination);
            };
        }
        bool RequestFactionAction(int squadId,int kind,float damage=0f){
            if(!lanGuestWorld||!LanActive||!started||state?.factionWar==null||OnResearchFloor||panel==Panel.Lost)return false;
            UpdateLanPose();
            return lan.SendFactionRequest(squadId,kind);
        }
        bool SendFactionEffect(int peerId,int kind,int squadId){
            if(!LanIsHost)return false;
            if(kind==0||kind==3)return lan.SendFactionEffect(peerId,kind,squadId);
            if(kind<1||kind>2)return false;
            foreach(var p in lan.Roster)if(p.Id==peerId && TryFactionGate(kind==1?FactionId.Chaos:FactionId.Foundation,p.Position,out var target))
                return lan.SendFactionEffect(peerId,kind,squadId,target);
            return false;
        }
    }
}
