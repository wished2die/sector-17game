using System;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal struct NoiseSlot
    {
        internal byte Kind;
        internal uint Id;
        internal ushort Units;
        internal float Fraction=>Units*.001f;
        internal bool Equipped=>Kind!=0&&Id!=0;
        internal static ushort Pack(float wear){if(float.IsNaN(wear)||wear<=0)return 0;return wear>=1?(ushort)1000:(ushort)Mathf.Min(999,Mathf.FloorToInt(wear*1000f+.0001f));}
        internal static NoiseSlot Of(byte kind,uint id,float wear)=>kind>0&&kind<=3&&id!=0?new NoiseSlot{Kind=kind,Id=id,Units=Pack(wear)}:default;
        internal bool Same(NoiseSlot b)=>Kind==b.Kind&&Id==b.Id;
        internal static NoiseSlot Merge(NoiseSlot old,NoiseSlot report){if(report.Same(old)&&report.Units<old.Units)report.Units=old.Units;return report;}
        internal void Write(BinaryWriter w){w.Write(Kind);if(Kind!=0){w.Write(Id);w.Write(Units);}}
        internal static NoiseSlot Read(BinaryReader r){
            byte kind=r.ReadByte();if(kind==0)return default;if(kind>3)throw new IOException();
            var value=new NoiseSlot{Kind=kind,Id=r.ReadUInt32(),Units=r.ReadUInt16()};if(value.Id==0||value.Units>1000)throw new IOException();return value;
        }
    }

    // Only the wearer's own line-of-sight observations can affect their own equipment.
    // The host still validates both poses/rooms, distance, voice level, sustained time and all damage.
    internal struct NoiseWitness
    {
        int count,a,b,c,d;
        internal void Allow(int id){if(id<=0||count>=4||Has(id))return;switch(count++){case 0:a=id;break;case 1:b=id;break;case 2:c=id;break;default:d=id;break;}}
        internal bool Has(int id)=>id>0&&(count>0&&a==id||count>1&&b==id||count>2&&c==id||count>3&&d==id);
        internal void Write(BinaryWriter w){w.Write((byte)count);for(int i=0;i<count;i++)w.Write(i==0?a:i==1?b:i==2?c:d);}
        internal static NoiseWitness Read(BinaryReader r){int n=r.ReadByte();if(n>4)throw new IOException();var v=new NoiseWitness();
            for(int i=0;i<n;i++){int id=r.ReadInt32();if(id<1||v.Has(id))throw new IOException();v.Allow(id);}return v;}
    }
    internal static class NoiseKeys
    {
        internal static bool Valid(string s){if(String.IsNullOrEmpty(s)||s.Length>100||!(s.StartsWith("glass/",StringComparison.Ordinal)||s.StartsWith("drop/",StringComparison.Ordinal)))return false;
            foreach(char c in s)if(!(c>='0'&&c<='9'||c>='a'&&c<='z'||c>='A'&&c<='Z'||c=='/'||c=='-'||c=='_'||c=='.'||c==':'))return false;
            return !s.Contains("..");}
    }
}
