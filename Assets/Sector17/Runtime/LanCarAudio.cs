using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sector17
{
    // One byte while quiet, eleven while sounding. No file names, URLs, PCM or arbitrary effect names on wire.
    internal struct LanCarAudio
    {
        byte flags,speed,load; short x,y,z; ushort cursor;
        internal bool Motor=>(flags&1)!=0;
        internal bool Radio=>(flags&2)!=0;
        internal Vector3 Offset=>new Vector3(x,y,z)*.25f;
        internal float Seconds=>cursor*.125f;
        internal float Speed=>speed*.125f;
        internal float Throttle=>load/255f;
        internal static LanCarAudio Pack(bool motor,bool radio,Vector3 offset,float speed,float throttle,float seconds){
            if((!motor&&!radio)||!(offset.sqrMagnitude<=75f*75f))return default;
            return new LanCarAudio{flags=(byte)((motor?1:0)|(radio?2:0)),x=(short)Mathf.RoundToInt(offset.x*4),
                y=(short)Mathf.RoundToInt(offset.y*4),z=(short)Mathf.RoundToInt(offset.z*4),
                speed=(byte)Mathf.RoundToInt(Mathf.Clamp(Mathf.Abs(speed)*8,0,255)),load=(byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.Abs(throttle))*255),
                cursor=(ushort)Mathf.RoundToInt(Mathf.Clamp(seconds*8,0,65535))};
        }
        internal void Write(BinaryWriter w){
            w.Write(flags);if(flags==0)return;
            w.Write(x);w.Write(y);w.Write(z);w.Write(speed);w.Write(load);w.Write(cursor);
        }
        internal static LanCarAudio Read(BinaryReader r){
            var v=new LanCarAudio{flags=r.ReadByte()};if(v.flags==0)return v;
            if(v.flags>3)throw new IOException("Unknown car audio flags");
            v.x=r.ReadInt16();v.y=r.ReadInt16();v.z=r.ReadInt16();v.speed=r.ReadByte();v.load=r.ReadByte();v.cursor=r.ReadUInt16();
            // Quantizing three axes can increase the offset by up to 0.217 m.
            if(v.Offset.sqrMagnitude>75.25f*75.25f)throw new IOException("Car audio out of range");
            return v;
        }
    }

    internal sealed partial class SectorGame
    {
        readonly Dictionary<int,VehicleSoundEmitter> remoteCarSpeakers=new Dictionary<int,VehicleSoundEmitter>();
        readonly List<int> retiredCarSpeakers=new List<int>();
        LanCarAudio LocalCarSound(){
            var car=lastSoundCar;
            if(!car||!car.AudioRig||LanLocalArea!=0||!car.gameObject.activeInHierarchy)return default;
            var rig=car.AudioRig;
            return LanCarAudio.Pack(rig.EngineRunning,rig.WantsMusic,rig.transform.position-PlayerPosition,
                car.Speed,car.AudioThrottle,rig.MusicSeconds);
        }
        void ClearRemoteCarSounds(){
            foreach(var s in remoteCarSpeakers.Values)if(s){s.gameObject.SetActive(false);Destroy(s.gameObject);}
            remoteCarSpeakers.Clear();retiredCarSpeakers.Clear();
        }
        void UpdateRemoteCarSounds(){
            retiredCarSpeakers.Clear();foreach(var id in remoteCarSpeakers.Keys)retiredCarSpeakers.Add(id);
            foreach(var p in LanRoster){
                if(p.Id==LanSelfId||p.Area!=0||LanLocalArea!=0||p.Space!=LanLocalSpace||!lan.CarPoseFresh(p))continue;
                var c=p.CarAudio;if(!c.Motor&&!c.Radio)continue;
                var pos=p.Position+c.Offset;float d=(PlayerPosition-pos).sqrMagnitude;
                float radius=c.Motor?VehicleSoundEmitter.EngineRadius:VehicleSoundEmitter.RadioRadius;
                if(d>(radius+2)*(radius+2))continue;
                if(!remoteCarSpeakers.TryGetValue(p.Id,out var rig)||!rig){
                    var obj=new GameObject("Remote car audio "+p.Id);obj.transform.SetParent(transform,false);
                    obj.transform.position=pos;rig=obj.AddComponent<VehicleSoundEmitter>();remoteCarSpeakers[p.Id]=rig;
                }
                retiredCarSpeakers.Remove(p.Id);
                rig.transform.position=pos;rig.SetMotor(c.Motor,c.Speed,c.Throttle);rig.SetBundledMusic(c.Radio,c.Seconds);
            }
            foreach(var id in retiredCarSpeakers){
                var rig=remoteCarSpeakers[id];if(rig){rig.gameObject.SetActive(false);Destroy(rig.gameObject);}
                remoteCarSpeakers.Remove(id);
            }
        }
    }
}
