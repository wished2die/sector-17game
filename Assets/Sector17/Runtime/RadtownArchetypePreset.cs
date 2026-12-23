using System;
using UnityEngine;

namespace Sector17
{
    // Numeric values are stable: these are layout/save identifiers, not localized display names.
    public enum RadtownArchetype { Residential5=0, Residential9=1, Administration=2, Factory=3, Military=4, Railway=5 }

    [Serializable]
    public struct RadtownPresetValues
    {
        public RadtownArchetype Archetype;
        [Range(1,12)] public int FloorMin,FloorMax;
        [Min(2.4f)] public float FloorHeight;
        [Min(1.8f)] public float ModuleWidth;
        [Tooltip("Relative intact, shards, boards and open window weights before decay.")] public Vector4 WindowWeights;
        [Range(0,1)] public float BalconyChance,CanopyChance,UtilityChance,FireEscapeChance;
        [Range(0,1)] public float Decay;

        public static float Sample(int seed,int stream)
        {
            unchecked { uint x=(uint)seed^(0x9e3779b9u*(uint)(stream+1));x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;x^=x>>16;return (x>>8)*(1f/16777216f); }
        }
        public int Floors(int seed)
        {
            int lo=Mathf.Clamp(FloorMin,1,12),hi=Mathf.Clamp(FloorMax,lo,12);
            return lo+Mathf.Min(hi-lo,(int)(Sample(seed,12)*(hi-lo+1)));
        }
        public RadtownWindowState WindowFor(int seed,float decay)
        {
            float d=Mathf.Clamp01(decay);
            float a=Mathf.Max(0,WindowWeights.x)*Mathf.Lerp(1.6f,.18f,d);
            float b=Mathf.Max(0,WindowWeights.y)*Mathf.Lerp(.30f,1.8f,d);
            float c=Mathf.Max(0,WindowWeights.z)*Mathf.Lerp(.38f,1.35f,d);
            float e=Mathf.Max(0,WindowWeights.w)*Mathf.Lerp(.22f,1.9f,d), total=a+b+c+e;
            if(total<.001f)return RadtownWindowState.Open;
            float w=Sample(seed,1)*total;
            return w<a?RadtownWindowState.Intact:w<a+b?RadtownWindowState.Shards:w<a+b+c?RadtownWindowState.Boards:RadtownWindowState.Open;
        }
        public void Apply(ref RadtownModuleSettings module,int seed,bool upperFloor)
        {
            float d=Mathf.Clamp01(module.Decay);
            module.Seed=seed;module.WindowState=WindowFor(seed,d);
            module.BalconyKind=RadtownBalconyKind.None;
            if(upperFloor && Sample(seed,2)<BalconyChance){
                float k=Sample(seed,3);
                module.BalconyKind=d>.58f&&k<d*.26f?RadtownBalconyKind.Collapsed:
                    k<.35f?RadtownBalconyKind.Glazed:k<.57f?RadtownBalconyKind.Solid:
                    k<.88f?RadtownBalconyKind.Rail:RadtownBalconyKind.Juliet;
            }
            module.Canopy=!upperFloor && Sample(seed,4)<CanopyChance;
            module.FireEscape=upperFloor && Sample(seed,5)<FireEscapeChance;
            module.Utility=Sample(seed,6)<UtilityChance;
            module.EdgeDamage=Sample(seed,7)<d;
        }
    }

    [CreateAssetMenu(menuName="Sector 17/Radtown archetype",fileName="RadtownArchetype")]
    public sealed class RadtownArchetypePreset : ScriptableObject
    {
        public RadtownArchetype Archetype;
        [Tooltip("Unchecked uses shipped ranges; enable to supply the authoring values below. Use Reset to type defaults before editing.")] public bool UseCustomValues;
        public RadtownPresetValues Custom;
        public RadtownPresetValues Values {get{var v=UseCustomValues?Custom:For(Archetype);v.Archetype=Archetype;return v;}}
        [ContextMenu("Reset to type defaults")] void SetDefaults(){Custom=For(Archetype);UseCustomValues=true;}
        static RadtownPresetValues Make(RadtownArchetype a,int lo,int hi,float h,float w,Vector4 window,
            float balcony,float canopy,float utility,float escape,float decay)
        {
            return new RadtownPresetValues{Archetype=a,FloorMin=lo,FloorMax=hi,FloorHeight=h,ModuleWidth=w,WindowWeights=window,
                BalconyChance=balcony,CanopyChance=canopy,UtilityChance=utility,FireEscapeChance=escape,Decay=decay};
        }
        public static RadtownPresetValues For(RadtownArchetype a)
        {
            switch(a){
                case RadtownArchetype.Residential5: return Make(a,5,5,2.95f,3.35f,new Vector4(42,22,18,18),.57f,.14f,.22f,.045f,.52f);
                case RadtownArchetype.Residential9: return Make(a,9,9,2.95f,3.6f,new Vector4(53,21,13,13),.71f,.12f,.25f,.055f,.45f);
                case RadtownArchetype.Administration: return Make(a,3,5,3.35f,3.8f,new Vector4(59,20,7,14),.07f,.37f,.30f,.065f,.37f);
                case RadtownArchetype.Factory: return Make(a,1,3,4.4f,4.8f,new Vector4(24,30,17,29),.025f,.43f,.69f,.18f,.68f);
                case RadtownArchetype.Military: return Make(a,1,3,3.2f,3.4f,new Vector4(29,17,42,12),0f,.26f,.49f,.035f,.43f);
                case RadtownArchetype.Railway: return Make(a,1,2,4.15f,4.4f,new Vector4(26,24,21,29),.025f,.63f,.62f,.095f,.60f);
                default:throw new ArgumentOutOfRangeException(nameof(a),a,"Unknown Radtown archetype");
            }
        }
    }
}
