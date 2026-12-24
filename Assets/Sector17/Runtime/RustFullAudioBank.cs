using UnityEngine;
namespace Sector17
{
    /// <summary>Names are stable indices in the build-time bank. All clips are recorded, licensed sounds.</summary>
    internal enum RustAudioCue
    {
        MetalCreakWind,WoodCreakIndoor,FluorescentHum,GeneratorLoop,WindmillCreak,
        DoorMetalOpen,DoorMetalClose,DoorWoodOpen,DoorWoodClose,CodeBeep,CodeSuccess,CodeDenied,
        BarrelHitMetal,BarrelBreak,CrateOpen,CampfireLoop,FurnaceFire,GeigerClick,WindOpenWorld,ForestBirdsDay,ForestCrickets,TireRollGravel,
        LiftDoorOpen,LiftDoorClose,LiftDriveLoop,MetroTrainRunning,
        Count
    }
    public sealed class RustFullAudioBank : ScriptableObject
    {
        [SerializeField] AudioClip[] recordings;
        [SerializeField] AudioClip[] footsteps;
        static RustFullAudioBank cached;
        static bool tried;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache(){cached=null;tried=false;}
        internal static RustFullAudioBank Current
        {
            get {
                if(!tried){tried=true;cached=Resources.Load<RustFullAudioBank>("Sector17/RustFullAudioBank");
                    if(!cached) Debug.LogWarning("Rust recorded environment bank missing. New audio remains silent.");}
                return cached;
            }
        }
        internal AudioClip Clip(RustAudioCue cue){int i=(int)cue;return recordings!=null&&i>=0&&i<recordings.Length?recordings[i]:null;}
        /// <summary>Fixed order dirt, grass, wood, metal, concrete/stone, water, three unique recorded events per surface.</summary>
        internal AudioClip Step(RustSurface surface,int variant)
        {
            int k;
            switch(surface){case RustSurface.Grass:k=1;break;case RustSurface.Wood:k=2;break;case RustSurface.Metal:k=3;break;
                case RustSurface.Stone:k=4;break;case RustSurface.Water:k=5;break;default:k=0;break;}
            int i=k*3+Mathf.Clamp(variant,0,2);return footsteps!=null&&i<footsteps.Length?footsteps[i]:null;
        }
    }
}
