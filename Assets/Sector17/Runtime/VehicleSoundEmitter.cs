using System;
using UnityEngine;

namespace Sector17
{
    // One world-space speaker per active car (or bounded remote proxy). Never attach to the player/camera.
    internal sealed class VehicleSoundEmitter : MonoBehaviour
    {
        internal const float NearRadius=2f, EngineRadius=65f, RadioRadius=36f;
        internal AudioSource Engine {get;private set;}
        internal CarLocalRadio Music {get;private set;}
        internal bool EngineRunning {get;private set;}
        bool motorPlaying,ownedMotor,bundledWanted,restartOnEnable;
        float songClock;
        static AudioClip loop;
        static int motorUsers;

        internal bool WantsMusic=>bundledWanted && (!Music || Music.Status==CarLocalRadio.Mode.Off || Music.IsBundled);
        internal float MusicSeconds=>Music && Music.IsBundled && Music.Status==CarLocalRadio.Mode.Playing?
            Music.PlaybackSeconds:Mathf.Max(0,Time.unscaledTime-songClock);

        internal static void Configure(AudioSource source,float radius,float gain){
            source.playOnAwake=false;source.spatialBlend=1;source.dopplerLevel=0;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=NearRadius;
            source.maxDistance=Mathf.Max(NearRadius+.01f,radius);source.volume=Mathf.Clamp01(gain);
        }
        // A periodic four-cylinder idle, harmonics and exhaust/intake throbs. Shared by every car on this client.
        static AudioClip MotorClip(){
            if(loop)return loop;
            const int rate=22050,n=rate*2;
            var samples=new float[n];
            for(int i=0;i<n;i++){
                float t=2f*Mathf.PI*i/rate;
                float variation=.16f*Mathf.Sin(3*t)+.07f*Mathf.Sin(6.5f*t);
                float ignition=31*t+variation, pulse=.65f+.35f*Mathf.Sin(15.5f*t);
                samples[i]=.38f*Mathf.Sin(ignition)+.19f*Mathf.Sin(ignition*2f+.18f)+
                    pulse*(.13f*Mathf.Sin(ignition*3f)+.09f*Mathf.Sin(ignition*5f)+.045f*Mathf.Sin(ignition*8f))+
                    .028f*Mathf.Sin(295*t+.8f*Mathf.Sin(ignition));
            }
            loop=AudioClip.Create("Полевой двигатель",n,1,rate,false);loop.SetData(samples,0);return loop;
        }
        void EnsureMotor(){
            if(Engine)return;
            Engine=gameObject.AddComponent<AudioSource>();Configure(Engine,EngineRadius,.39f);Engine.loop=true;
            Engine.priority=120;Engine.clip=MotorClip();motorUsers++;ownedMotor=true;
        }
        internal void SetMotor(bool running,float speed,float throttle=0f){
            EngineRunning=running;
            if(!running){
                if(Engine && motorPlaying)Engine.Stop();motorPlaying=false;return;
            }
            EnsureMotor();
            float rev=Mathf.Clamp01(Mathf.Abs(speed)/22f),load=Mathf.Clamp01(Mathf.Abs(throttle));
            Engine.pitch=1f+rev*.98f+load*.16f;Engine.volume=.37f+.16f*rev+.06f*load;
            if(!motorPlaying && isActiveAndEnabled){Engine.Play();motorPlaying=true;}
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
            if(EngineRunning && Engine && !motorPlaying){Engine.Play();motorPlaying=true;}
            if(bundledWanted && restartOnEnable)SetBundledMusic(true,Mathf.Max(0,Time.unscaledTime-songClock));
        }
        void OnDisable(){
            if(Engine)Engine.Stop();motorPlaying=false;restartOnEnable=bundledWanted;
        }
        void OnDestroy(){
            if(!ownedMotor)return;
            if(--motorUsers==0 && loop){Destroy(loop);loop=null;}
        }
    }
}
