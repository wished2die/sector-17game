using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // This small Resources handle keeps the *same* authored Settings asset in the player
    // dependency graph. No duplicate VolumeProfile, no runtime dependency on UnityEditor.
    public sealed class WorldLookReference : ScriptableObject
    {
        public const string ResourceKey = "Sector17/WorldLook";
        [SerializeField] VolumeProfile profile;
        public VolumeProfile Profile => profile;
        public static VolumeProfile Load()
        {
            var handle = Resources.Load<WorldLookReference>(ResourceKey);
            return handle ? handle.profile : null;
        }
    }
}
