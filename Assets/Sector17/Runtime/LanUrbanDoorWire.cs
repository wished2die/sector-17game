using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class LanSession
    {
        const int DoorStateCap=16384,DoorKeyLimit=96,DoorBatch=24;
        readonly Dictionary<string,sbyte> urbanDoorStates=new Dictionary<string,sbyte>(StringComparer.Ordinal);
        internal Func<LanPeer,string,bool> ValidateUrbanDoor;
        internal Action<string,float,bool> UrbanDoorChanged;
        internal Action<string> UrbanDoorDenied;

        // Strict namespace and stable parcel ID; never accept arbitrary world keys.
        internal static bool ValidUrbanDoorKey(string key){
            if(string.IsNullOrEmpty(key)||key.Length>DoorKeyLimit)return false;
            var p=key.Split('/');
            if(p.Length!=4||p[0]!="urban-house"||
                !int.TryParse(p[1],NumberStyles.None,CultureInfo.InvariantCulture,out int city)||city<1||city>3||
                !int.TryParse(p[2],NumberStyles.None,CultureInfo.InvariantCulture,out int id)||id<600000||id>=800000)return false;
            if(city.ToString(CultureInfo.InvariantCulture)!=p[1]||id.ToString(CultureInfo.InvariantCulture)!=p[2])return false;
            if(p[3]=="roof")return true;
            if(!p[3].StartsWith("portal-",StringComparison.Ordinal)||
                !int.TryParse(p[3].Substring(7),NumberStyles.None,CultureInfo.InvariantCulture,out int portal)||portal<0||portal>4096)return false;
            // A canonical string prevents multiple spellings from becoming separate state keys.
            return city.ToString(CultureInfo.InvariantCulture)==p[1]&&id.ToString(CultureInfo.InvariantCulture)==p[2]&&
                "portal-"+portal.ToString(CultureInfo.InvariantCulture)==p[3];
        }
        bool UrbanDoorWorld=>World!=null&&World.Layout>=6;
        internal float UrbanDoorAngle(string key)=>urbanDoorStates.TryGetValue(key,out var state)?state*94:0;
        internal bool CanOpenUrbanDoor(string key)=>urbanDoorStates.ContainsKey(key)||urbanDoorStates.Count<DoorStateCap;
        internal void ImportUrbanDoors(IEnumerable<string> entries){
            if(Active||Connecting||entries==null)return;
            urbanDoorStates.Clear();
            foreach(var e in entries){
                if(string.IsNullOrEmpty(e)||e.Length>DoorKeyLimit+1||(e[0]!='+'&&e[0]!='-'))continue;
                string key=e.Substring(1);
                if(ValidUrbanDoorKey(key)&&CanOpenUrbanDoor(key))urbanDoorStates[key]=(sbyte)(e[0]=='+'?1:-1);
            }
        }
        bool SetUrbanDoor(string key,sbyte value){
            if(!ValidUrbanDoorKey(key)||value< -1||value>1)return false;
            if(value==0){urbanDoorStates.Remove(key);return true;}
            if(!CanOpenUrbanDoor(key))return false;
            urbanDoorStates[key]=value;return true;
        }
        internal bool RequestUrbanDoor(string key){
            if(!Active||Hosting||!UrbanDoorWorld||!ValidUrbanDoorKey(key))return false;
            Enqueue(upstream,Frame(Op.UrbanDoorRequest,w=>Str(w,key,DoorKeyLimit)));return true;
        }
        internal void PublishUrbanDoor(string key,float angle){
            if(!Active||!Hosting||!UrbanDoorWorld)return;
            sbyte value=(sbyte)(angle>45?1:angle< -45?-1:0);
            if(!SetUrbanDoor(key,value))return;
            Broadcast(Frame(Op.UrbanDoorState,w=>{
                w.Write((byte)1);w.Write((byte)1);Str(w,key,DoorKeyLimit);w.Write(value);
            }));
        }
        void HandleUrbanDoorRequest(Link l,BinaryReader r,long now){
            if(!Hosting||l.Peer==null||!UrbanDoorWorld)throw new IOException();
            string key=Str(r,DoorKeyLimit);
            if(!ValidUrbanDoorKey(key)||r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();
            if(l.LastUrbanDoor>0&&now-l.LastUrbanDoor<300)return;
            l.LastUrbanDoor=now;
            var p=l.Peer;
            bool ok=p.Area==0&&p.Space=="0"&&now-p.LastPose<=1500&&now>=p.LastPose&&
                CanOpenUrbanDoor(key)&&(ValidateUrbanDoor?.Invoke(p,key)??false);
            if(!ok)Enqueue(l,Frame(Op.UrbanDoorDenied,w=>Str(w,key,DoorKeyLimit)));
        }
        void ReadUrbanDoorState(BinaryReader r){
            if(Hosting||!UrbanDoorWorld)throw new IOException();
            byte live=r.ReadByte(),count=r.ReadByte();
            if(live>1||count<1||count>DoorBatch)throw new IOException();
            for(int i=0;i<count;i++){
                string key=Str(r,DoorKeyLimit);sbyte value=r.ReadSByte();
                if(!SetUrbanDoor(key,value))throw new IOException();
                UrbanDoorChanged?.Invoke(key,value*94,live==1);
            }
        }
        void ReadUrbanDoorDenied(BinaryReader r){
            string key=Str(r,DoorKeyLimit);
            if(Hosting||!UrbanDoorWorld||!ValidUrbanDoorKey(key))throw new IOException();
            UrbanDoorDenied?.Invoke(key);
        }
        void PrepareUrbanDoorSnapshot(Link l){
            if(!Hosting||!UrbanDoorWorld||urbanDoorStates.Count==0)return;
            l.UrbanDoorSnapshot=new string[urbanDoorStates.Count];
            urbanDoorStates.Keys.CopyTo(l.UrbanDoorSnapshot,0);l.UrbanDoorAt=0;
        }
        void TickUrbanDoorSnapshot(Link l){
            if(!Hosting||l.UrbanDoorSnapshot==null||l.Bytes>=8192)return;
            int start=l.UrbanDoorAt,count=Math.Min(DoorBatch,l.UrbanDoorSnapshot.Length-start);
            // Snapshot captures key list but values are read at send time. A door closed
            // during admission sends an absolute zero, never stale open state.
            Enqueue(l,Frame(Op.UrbanDoorState,w=>{
                w.Write((byte)0);w.Write((byte)count);
                for(int i=0;i<count;i++){
                    string key=l.UrbanDoorSnapshot[start+i];Str(w,key,DoorKeyLimit);
                    w.Write(urbanDoorStates.TryGetValue(key,out var current)?current:(sbyte)0);
                }
            }));
            l.UrbanDoorAt+=count;
            if(l.UrbanDoorAt>=l.UrbanDoorSnapshot.Length)l.UrbanDoorSnapshot=null;
        }
        void ClearUrbanDoorWire()=>urbanDoorStates.Clear();
    }

    internal sealed partial class SectorGame
    {
        readonly Dictionary<string,BranchDoorLeaf> branchDoorRegistry=new Dictionary<string,BranchDoorLeaf>(System.StringComparer.Ordinal);
        internal void RegisterBranchDoor(string key,BranchDoorLeaf leaf){if(LanSession.ValidUrbanDoorKey(key)&&leaf)branchDoorRegistry[key]=leaf;}
        internal void UnregisterBranchDoor(string key,BranchDoorLeaf leaf){
            if(key!=null&&branchDoorRegistry.TryGetValue(key,out var current)&&current==leaf)branchDoorRegistry.Remove(key);
        }
        void BindUrbanDoors(LanSession session){
            session.ValidateUrbanDoor=ValidateUrbanDoor;
            session.UrbanDoorChanged=(key,angle,live)=>{
                if(branchDoorRegistry.TryGetValue(key,out var leaf)&&leaf)leaf.ApplyAuthorityAngle(angle,live);
            };
            session.UrbanDoorDenied=key=>Notice("Дверь недоступна: отойдите или дождитесь подгрузки у хозяина мира");
        }
        bool ValidateUrbanDoor(LanPeer peer,string key){
            if(!LanIsHost||!started||world==null||state==null||state.worldLayoutVersion<6||peer==null||
                peer.Area!=0||peer.Space!="0"||!branchDoorRegistry.TryGetValue(key,out var door)||!door||
                !door.gameObject.activeInHierarchy||!door.Solid)return false;
            // Guest supplies only the stable address, never its position, desired angle or key ownership.
            if(Vector3.Distance(peer.Position+Vector3.up*1.1f,door.Solid.bounds.center)>3.55f)return false;
            return door.Toggle(peer.Position);
        }
        internal bool BranchDoorRemoteOccupied(Vector3 center,Quaternion rotation,Vector3 half){
            if(!LanIsHost)return false;
            foreach(var p in LanRoster){
                if(p.Id==LanSelfId||p.Area!=0||p.Space!="0"||!lan.CarPoseFresh(p))continue;
                Vector3 q=Quaternion.Inverse(rotation)*(p.Position-center);
                if(q.y>half.y||q.y+1.78f< -half.y)continue;
                float dx=Mathf.Max(0,Mathf.Abs(q.x)-half.x),dz=Mathf.Max(0,Mathf.Abs(q.z)-half.z);
                if(dx*dx+dz*dz<.34f*.34f)return true;
            }
            return false;
        }
        internal bool RouteBranchDoor(Interaction action,BranchDoorLeaf door){
            if(!LanActive)return false;
            if(!LanIsHost){UpdateLanPose();if(!lan.RequestUrbanDoor(action.Key))Notice("Дверь недоступна");return true;}
            if(!lan.CanOpenUrbanDoor(action.Key)){Notice("Достигнут предел сохранённых дверей");return true;}
            return false;
        }
    }
}
