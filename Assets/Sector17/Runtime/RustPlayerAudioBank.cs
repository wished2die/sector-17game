using UnityEngine;

namespace Sector17
{
    public enum RustSurface : byte { Dirt, Grass, Stone, Wood, Metal, Water }

    [CreateAssetMenu(menuName="Sector 17/Rust Player Audio")]
    public sealed class RustPlayerAudioBank : ScriptableObject
    {
        public AudioClip[] dirt,grass,stone,wood,metal,water;
        public AudioClip breathing,breathingHeavy,jump,landDirt,landGrass,sit,stand,scanner,heal;
        public static RustPlayerAudioBank Current=>Resources.Load<RustPlayerAudioBank>("Sector17/RustPlayerAudioBank");
        public AudioClip[] Surface(RustSurface kind)=>kind==RustSurface.Grass?grass:kind==RustSurface.Stone?stone:
            kind==RustSurface.Wood?wood:kind==RustSurface.Metal?metal:kind==RustSurface.Water?water:dirt;
    }

}
