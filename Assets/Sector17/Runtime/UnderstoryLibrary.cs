using UnityEngine;

namespace Sector17
{
    // One resident material/atlas; seven species x three imported, metre-scale FBX meshes.
    public sealed class UnderstoryLibrary : ScriptableObject
    {
        public const int Species = 7, Levels = 3;
        public static readonly string[] Names = { "Heather", "Juniper", "BrambleRust", "Redcurrant", "HazelGreen", "HazelOchre", "Fern" };
        public Material foliage;
        public Mesh[] models = new Mesh[Species * Levels];
    }
}
