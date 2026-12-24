using System;
using UnityEngine;

namespace Sector17
{
    // One world-space speaker per active car (or bounded remote proxy). Never attach to the player/camera.
    internal sealed class VehicleSoundEmitter : MonoBehaviour
    {
        internal const float NearRadius=RustCarAudio.NearDistance, EngineRadius=RustCarAudio.FarDistance, RadioRadius=36f, RadioNearRadius=2f;
        internal RustCarAudio Motor {get;private set;}
        internal AudioSource Engine => Motor ? Motor.EngineIdle : null;
        internal CarLocalRadio Music {get;private set;}
        internal bool EngineRunning {get;private set;}
        float lastSpeed,lastThrottle;

        internal bool WantsMusic=>false;
        internal float MusicSeconds=>0f;

        internal static void Configure(AudioSource source,float radius,float gain){
            source.playOnAwake=false;source.spatialBlend=1;source.dopplerLevel=0;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=radius==RadioRadius?RadioNearRadius:NearRadius;
            source.maxDistance=Mathf.Max(NearRadius+.01f,radius);source.volume=Mathf.Clamp01(gain);
        }
        // Pickups already own their physical rig on the Rigidbody. Older cars and network
        // proxies use the same recorded rig on this existing spatial speaker (never a second engine).
        void EnsureMotor()
        {
            if(Motor)return;
            var pickup=GetComponentInParent<RustCarController>();
            var anchor=pickup?pickup.gameObject:gameObject;
            Motor=anchor.GetComponent<RustCarAudio>()??anchor.AddComponent<RustCarAudio>();
            Motor.SetManaged(true);
        }
        internal void SetMotor(bool running,float speed,float throttle=0f)
        {
            EngineRunning=running;lastSpeed=speed;lastThrottle=throttle;
            if(!running){if(Motor)Motor.SetMotor(false,0);return;}
            EnsureMotor();
            if(isActiveAndEnabled)Motor.SetMotor(true,speed,throttle);
        }
        internal bool PlayImpact(float speed)
        {
            EnsureMotor();
            return Motor.PlayImpact(speed);
        }
        internal CarLocalRadio EnsureDeck(){if(!Music)Music=gameObject.AddComponent<CarLocalRadio>();return Music;}
        internal void ToggleMusic(bool personal,Action<string> say)=>EnsureDeck().TogglePersonal(say);
        // Preserve the wire API but never reinterpret a peer's legacy bundled bit as
        // authorization to replay a locally replaced DINASTIYA file.
        internal void SetBundledMusic(bool enabled,float seconds){ }
        internal void PowerOff(){SetMotor(false,0);if(Music)Music.StopTrack();}
        void OnEnable(){if(EngineRunning){EnsureMotor();Motor.SetMotor(true,lastSpeed,lastThrottle);}}
        void OnDisable(){if(Motor)Motor.SetMotor(false,0);}

    }
}
