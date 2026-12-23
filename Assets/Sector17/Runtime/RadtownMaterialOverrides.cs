using UnityEngine;

namespace Sector17
{
    /// <summary>Optional project palette. Save as Resources/Sector17/RadtownMaterialOverrides.asset.
    /// Empty slots use deterministic generated materials; assigned assets keep their own shaders and are never modified.</summary>
    [CreateAssetMenu(fileName="RadtownMaterialOverrides", menuName="Sector 17/Radtown material overrides")]
    public sealed class RadtownMaterialOverrides : ScriptableObject
    {
        public Material dirtyConcrete, oxidizedSteel, timber, cloudedGlass;
        internal Material At(int slot)
        {
            switch(slot) { case 0: return dirtyConcrete; case 1: return oxidizedSteel; case 2: return timber; default: return cloudedGlass; }
        }
    }
}
