using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
namespace Sector17
{
    // Rev15: host-only monotonic progression per actual lab parcel. Maximum 16 authored
    // sites (primary + 15 research sites), fixed-size entries, no keys supplied by guests.
    internal static class ExpandedScpWire
    {
        internal const int MaximumSites=16;
        internal static bool ValidMask(byte m)=>m==1||m==3||m==7||m==15;
        internal static int Bit(string part)=>part=="card-lcz"?1:part=="gate-lcz"?2:part=="card-hcz"?4:part=="gate-hcz"?8:0;
        internal static string Key(Vector2Int cell)=>"zone/"+WorldLayout.Key(cell.x,cell.y)+"/lower";
        internal static bool TryCell(string key,out Vector2Int cell)
        {
            cell=default;
            if(key==null||!key.StartsWith("zone/",StringComparison.Ordinal)||!key.EndsWith("/lower",StringComparison.Ordinal))return false;
            int slash=key.IndexOf('/',5),last=key.Length-6;
            if(slash<6||slash>=last-1||
                !int.TryParse(key.AsSpan(5,slash-5),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int x)||
                !int.TryParse(key.AsSpan(slash+1,last-slash-1),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int z))return false;
            cell=new Vector2Int(x,z);return WorldBounds.ContainsCell(cell);
        }
        internal static bool Valid(int layout,Dictionary<Vector2Int,byte> values)
        {
            if(values==null||values.Count>MaximumSites||(layout<Interior.ExpandedComplexLayout&&values.Count!=0))return false;
            foreach(var pair in values)if(!WorldBounds.ContainsCell(pair.Key)||!ValidMask(pair.Value))return false;
            return true;
        }
        internal static void Write(BinaryWriter w,Dictionary<Vector2Int,byte> values)
        {
            w.Write((byte)values.Count);
            foreach(var pair in values){w.Write((short)pair.Key.x);w.Write((short)pair.Key.y);w.Write(pair.Value);}
        }
        internal static void Read(BinaryReader r,int layout,Dictionary<Vector2Int,byte> into)
        {
            int n=r.ReadByte();
            if(n>MaximumSites||(layout<Interior.ExpandedComplexLayout&&n!=0))throw new IOException();
            into.Clear();
            for(int i=0;i<n;i++){
                var cell=new Vector2Int(r.ReadInt16(),r.ReadInt16());byte m=r.ReadByte();
                if(!WorldBounds.ContainsCell(cell)||!ValidMask(m)||into.ContainsKey(cell))throw new IOException();
                into.Add(cell,m);
            }
        }
        internal static byte Mask(Dictionary<Vector2Int,byte> values,Vector2Int cell)=>values.TryGetValue(cell,out byte m)?m:(byte)0;
    }
    internal sealed partial class SectorGame
    {
        Interior expandedObservedRoom;
        byte expandedObservedMask;
        bool ExpandedGuestAccess(string key,string part)
        {
            int bit=ExpandedScpWire.Bit(part);
            return bit!=0&&LanActive&&lanGuestWorld&&ExpandedScpWire.TryCell(key,out var cell)&&
                (ExpandedScpWire.Mask(lan.World.ExpandedScpProgress,cell)&bit)!=0;
        }
        // Only a valid prefix of the original committed host token sequence is announced.
        byte ExpandedHostMask(string key)
        {
            if(!collected.Contains(ExpandedScpToken(key,"card-lcz")))return 0;
            if(!collected.Contains(ExpandedScpToken(key,"gate-lcz")))return 1;
            if(!collected.Contains(ExpandedScpToken(key,"card-hcz")))return 3;
            return collected.Contains(ExpandedScpToken(key,"gate-hcz"))?(byte)15:(byte)7;
        }
        void PopulateExpandedScpProgress(LanWorldData data)
        {
            data.ExpandedScpProgress.Clear();
            if(!ExpandedScpWorld||world==null)return;
            void Add(Vector2Int cell){
                if(!WorldBounds.ContainsCell(cell))return;
                byte mask=ExpandedHostMask(ExpandedScpWire.Key(cell));
                if(mask!=0)data.ExpandedScpProgress[cell]=mask;
            }
            Add(world.Sites.CellFor(SiteKind.Laboratory));
            foreach(var c in world.ResearchSites)Add(c);
        }
        void CommitExpandedScpProgress(string key,string part)
        {
            if(!LanIsHost||ExpandedScpWire.Bit(part)==0||!ExpandedScpWire.TryCell(key,out var cell))return;
            if(!world.ResearchSites.Contains(cell)&&world.Sites.CellFor(SiteKind.Laboratory)!=cell)return;
            byte mask=ExpandedHostMask(key);
            if(mask!=0)lan.World.ExpandedScpProgress[cell]=mask;
        }
        // No per-frame scene scan: refresh authored objects only when the room or small
        // mask changes, including cached instances restored after ordinary travel/death.
        void RefreshGuestExpandedScp()
        {
            if(!lanGuestWorld||!LanActive||!ExpandedScpActive){expandedObservedRoom=null;return;}
            if(!ExpandedScpWire.TryCell(interior.ExpandedComplexKey,out var cell)){expandedObservedRoom=null;return;}
            byte mask=ExpandedScpWire.Mask(lan.World.ExpandedScpProgress,cell);
            if(expandedObservedRoom==interior&&expandedObservedMask==mask)return;
            bool instantly=expandedObservedRoom!=interior;
            expandedObservedRoom=interior;expandedObservedMask=mask;
            foreach(var access in interior.Structure.GetComponentsInChildren<ExpandedScpAccess>(true))access.Refresh(this,instantly);
        }
        // The socket validator already authenticates room changes; this extra same-room
        // check prevents a malicious guest reporting beyond a still-closed host bulkhead.
        // All earlier layouts retain their existing movement/legacy-room behavior exactly.
        bool ValidateExpandedScpPose(LanPeer prior,LanPeer candidate)
        {
            if(!ExpandedScpWorld||candidate.Area!=(int)Location.Wing||prior.Area!=candidate.Area||prior.Space!=candidate.Space)return true;
            if(!prior.HadOutside)return false;
            var cell=world.Coordinate(prior.Outside);
            if(!world.ResearchSites.Contains(cell)&&world.Sites.CellFor(SiteKind.Laboratory)!=cell)return false;
            var center=world.SiteCenter(cell.x,cell.y);
            float z=candidate.Position.z-(center.z-5f);
            byte mask=ExpandedScpWire.Mask(lan.World.ExpandedScpProgress,cell);
            return (z<Interior.ExpandedLczBoundary-.12f||(mask&2)!=0)&&
                   (z<Interior.ExpandedHczBoundary-.12f||(mask&8)!=0);
        }
    }
}
