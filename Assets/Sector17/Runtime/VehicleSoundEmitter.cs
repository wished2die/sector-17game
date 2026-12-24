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
        bool bundledWanted,restartOnEnable;
        float songClock,lastSpeed,lastThrottle;

        internal bool WantsMusic=>bundledWanted && (!Music || Music.Status==CarLocalRadio.Mode.Off || Music.IsBundled);
        internal float MusicSeconds=>Music && Music.IsBundled && Music.Status==CarLocalRadio.Mode.Playing?
            Music.PlaybackSeconds:Mathf.Max(0,Time.unscaledTime-songClock);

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
        void EnsureDeck(){if(!Music)Music=gameObject.AddComponent<CarLocalRadio>();}
        internal void ToggleMusic(bool personal,Action<string> say){
            EnsureDeck();
            bool playing=Music.Status==CarLocalRadio.Mode.Playing || Music.Status==CarLocalRadio.Mode.Loading;
            if(playing){
                bool same=personal?!Music.IsBundled:Music.IsBundled;
                Music.StopTrack();bundledWanted=false;
                if(same){say?.Invoke("Музыка выключена");return;}
            }
            songClock=Time.unscaledTime;
            if(personal){bundledWanted=false;Music.TogglePersonal(say);}
            else{bundledWanted=true;Music.Toggle(say);}
        }
        internal void SetBundledMusic(bool enabled,float seconds){
            if(!enabled){
                if(bundledWanted && Music)Music.StopTrack();
                bundledWanted=false;restartOnEnable=false;return;
            }
            // Pose updates are frequent: avoid rewinding or re-decoding a song that is already playing.
            if(bundledWanted && !restartOnEnable)return;
            restartOnEnable=false;bundledWanted=true;
            float offset=float.IsNaN(seconds)||float.IsInfinity(seconds)?0:Mathf.Max(0,seconds);
            songClock=Time.unscaledTime-offset;EnsureDeck();Music.PlayBundled(offset);
        }
        internal void PowerOff(){
            SetMotor(false,0);bundledWanted=restartOnEnable=false;if(Music)Music.StopTrack();
        }
        void OnEnable(){
            if(EngineRunning){EnsureMotor();Motor.SetMotor(true,lastSpeed,lastThrottle);}
            if(bundledWanted && restartOnEnable)SetBundledMusic(true,Mathf.Max(0,Time.unscaledTime-songClock));
        }
        void OnDisable(){
            if(Motor)Motor.SetMotor(false,0);
            restartOnEnable=bundledWanted;
        }
    }
}
