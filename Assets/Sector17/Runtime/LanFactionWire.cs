using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class LanSession
    {
        // Fixed four bases and eight squads. IDs that must equal their array slot are
        // implicit. Even with 24 objects and worst-case UTF-8 this fits the 16 KiB relay frame.
        internal static class FactionWire
        {
            static void V(BinaryWriter w,Vector2 p){w.Write(p.x);w.Write(p.y);}
            static Vector2 V(BinaryReader r)=>new Vector2(r.ReadSingle(),r.ReadSingle());
            internal static void Write(BinaryWriter w,FactionWarSave f){
                w.Write((byte)f.version);w.Write(f.seed);w.Write(f.revision);w.Write(f.evacuations);w.Write(f.clock);w.Write(f.accumulator);
                int gone=0,notes=0,recruits=0;
                for(int i=0;i<8;i++)if(f.recruits[i])recruits|=1<<i;
                for(int i=0;i<4;i++)if(f.defeated[i])gone|=1<<i;
                for(int i=0;i<6;i++)if(f.events[i]!=null)notes|=1<<i;
                w.Write((byte)gone);w.Write((byte)notes);w.Write((byte)recruits);Str(w,f.lastEvent,512);
                for(int i=0;i<6;i++)if((notes&(1<<i))!=0)Str(w,f.events[i],512);
                foreach(var b in f.bases){w.Write((byte)b.owner);V(w,b.position);w.Write(b.integrity);}
                foreach(var s in f.squads){
                    w.Write((sbyte)s.target);w.Write(s.playerTarget);w.Write(s.serial);V(w,s.position);V(w,s.waypoint);
                    w.Write(s.hp);w.Write(s.nextOrder);w.Write(s.respawnAt);w.Write(s.aggressiveUntil);w.Write(s.evacReady);
                    w.Write((byte)s.order);
                }
                w.Write((byte)f.anomalies.Length);
                foreach(var o in f.anomalies){
                    Str(w,o.code,40);Str(w,o.key,256);V(w,o.position);w.Write((byte)o.status);
                    w.Write((sbyte)o.baseId);w.Write((sbyte)o.carrier);w.Write((byte)((o.sentient?1:0)|(o.isDClass?2:0)));
                }
            }
            internal static FactionWarSave Read(BinaryReader r){
                var f=new FactionWarSave{version=r.ReadByte(),seed=r.ReadInt32(),revision=r.ReadInt32(),evacuations=r.ReadInt32(),
                    clock=r.ReadSingle(),accumulator=r.ReadSingle(),bases=new FactionBaseState[4],squads=new FactionSquadState[8]};
                int gone=r.ReadByte(),notes=r.ReadByte(),recruits=r.ReadByte();if((f.version!=1&&f.version!=2)||gone>=16||notes>=64)throw new IOException();
                f.lastEvent=Str(r,512);
                for(int i=0;i<4;i++)f.defeated[i]=(gone&(1<<i))!=0;
                for(int i=0;i<8;i++)f.recruits[i]=(recruits&(1<<i))!=0;
                for(int i=0;i<6;i++)if((notes&(1<<i))!=0)f.events[i]=Str(r,512);
                for(int i=0;i<4;i++)f.bases[i]=new FactionBaseState{id=i,creator=(FactionId)i,
                    owner=(FactionId)r.ReadByte(),position=V(r),integrity=r.ReadSingle()};
                for(int i=0;i<8;i++)f.squads[i]=new FactionSquadState{id=i,side=(FactionId)(i/2),target=r.ReadSByte(),
                    playerTarget=r.ReadInt32(),serial=r.ReadInt32(),position=V(r),waypoint=V(r),
                    hp=r.ReadSingle(),nextOrder=r.ReadSingle(),respawnAt=r.ReadSingle(),aggressiveUntil=r.ReadSingle(),
                    evacReady=r.ReadSingle(),order=(FactionOrder)r.ReadByte()};
                int n=r.ReadByte();if(n<1||n>FactionWar.MaxObjects)throw new IOException();
                f.anomalies=new FactionObjectState[n];for(int i=0;i<n;i++){
                    var o=new FactionObjectState{id=i,code=Str(r,40),key=Str(r,256),position=V(r),status=(FactionObjectStatus)r.ReadByte(),
                        baseId=r.ReadSByte(),carrier=r.ReadSByte()};int flags=r.ReadByte();if(flags>3)throw new IOException();
                    o.sentient=(flags&1)!=0;o.isDClass=(flags&2)!=0;f.anomalies[i]=o;
                }
                return f;
            }
        }
    }
}
