using System;
using System.Globalization;
using System.IO;
using UnityEngine;
namespace Sector17
{
    // Rev15 layout-conditioned extension: byte-for-byte unchanged on layouts 0..9.
    // A rev15 pre-V10 client rejects layout10 using its original max-layout check.
    internal static class StorageDepotWire
    {
        internal static int Bit(string part)=>part=="card"?1:part=="fuse"?2:part=="power"?4:part=="gate"?8:0;
        internal static bool ValidMask(byte m)=>m<16&&((m&4)==0||(m&2)!=0)&&((m&8)==0||(m&5)==5);
        internal static bool Valid(int layout,byte m)=>ValidMask(m)&&(layout>=ZoneWorld.StorageDepotLayout||m==0);
        internal static void Write(BinaryWriter w,int layout,byte mask)
        {
            if(!Valid(layout,mask))throw new IOException();
            if(layout>=ZoneWorld.StorageDepotLayout)w.Write(mask);
        }
        internal static byte Read(BinaryReader r,int layout)
        {
            if(layout<ZoneWorld.StorageDepotLayout)return 0;
            byte m=r.ReadByte();if(!ValidMask(m))throw new IOException();return m;
        }
    }
    internal sealed partial class SectorGame
    {
        Interior depotObservedRoom;
        byte depotObservedMask;
        static readonly string StorageDepotSpace=StorageDepotRoomSpace();
        static string StorageDepotRoomSpace()
        {
            unchecked{
                uint hash=2166136261;
                void Mix(string s){foreach(char c in s)hash=(hash^c)*16777619;}
                Mix(((int)Location.Zone).ToString(CultureInfo.InvariantCulture));Mix(StorageDepotKey);
                return ((int)Location.Dungeon).ToString(CultureInfo.InvariantCulture)+":"+hash.ToString("x8",CultureInfo.InvariantCulture);
            }
        }
        byte StorageDepotMask()
        {
            if(!StorageDepotWorld)return 0;
            byte m=0;
            if(collected.Contains(DepotToken("card")))m|=1;
            if(collected.Contains(DepotToken("fuse")))m|=2;
            if((m&2)!=0&&collected.Contains(DepotToken("power")))m|=4;
            if((m&5)==5&&collected.Contains(DepotToken("gate")))m|=8;
            return m;
        }
        bool GuestStorageDepotMarked(string part)=>LanActive&&lanGuestWorld&&
            (lan.World.StorageDepotProgress&StorageDepotWire.Bit(part))!=0;
        void CommitStorageDepotProgress()
        {
            if(LanIsHost)lan.World.StorageDepotProgress=StorageDepotMask();
        }
        void RefreshGuestStorageDepot()
        {
            if(!lanGuestWorld||!LanActive||!StorageDepotActive){depotObservedRoom=null;return;}
            byte mask=lan.World.StorageDepotProgress;
            if(depotObservedRoom==interior&&depotObservedMask==mask)return;
            bool instantly=depotObservedRoom!=interior;
            depotObservedRoom=interior;depotObservedMask=mask;
            foreach(var access in interior.Structure.GetComponentsInChildren<StorageDepotAccess>(true))access.Refresh(this,instantly);
        }
        // Real authored dungeon is in standard separate legacy instance space, but
        // access to its deterministic room hash must originate at the real surface hatch.
        // Old layouts and all other ordinary dungeon identities retain their exact prior rules.
        bool ValidateStorageDepotPose(LanPeer prior,LanPeer candidate)
        {
            if(!StorageDepotWorld)return true;
            bool from=prior.Space==StorageDepotSpace,to=candidate.Space==StorageDepotSpace;
            if(!from&&!to)return true;
            if(from&&!to)return candidate.Area==0&&candidate.Space=="0";
            if(candidate.Area!=(int)Location.Dungeon||!world.TryStorageDepot(out var site,out _))return false;
            var p=candidate.Position;
            if(!from){
                var hatch=site+new Vector3(0,.14f,2);
                return prior.Area==0&&prior.Space=="0"&&
                    Mathf.Abs(prior.Position.y-hatch.y)<1.9f&&
                    new Vector2(prior.Position.x-hatch.x,prior.Position.z-hatch.z).sqrMagnitude<4.2f*4.2f&&
                    Mathf.Abs(p.y+115)<1.9f&&new Vector2(p.x,p.z+1.15f).sqrMagnitude<3.2f*3.2f;
            }
            // Never accept a forged canonical pose beyond the host's closed gate.
            // These generous shell bounds retain normal movement, jumping and return.
            return Mathf.Abs(p.x)<=23.5f&&p.z>=-4.3f&&p.z<=153.5f&&p.y>=-116.2f&&p.y<=-110f&&
                (p.z<64.85f||(lan.World.StorageDepotProgress&8)!=0);
        }
    }
}
