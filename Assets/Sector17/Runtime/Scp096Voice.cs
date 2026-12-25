using UnityEngine;

namespace Sector17
{
    internal enum Scp096VoiceState { Idle, Distress, Chase }

    // Human voice recordings: jacobmathiassen (sobs, CC BY 3.0) and the original Sector17 cry by FngerSounds (CC0).
    // State is fed by the creature AI; audio never opens the mic or sends audio over the network.
    [DisallowMultipleComponent]
    internal sealed class Scp096Voice : MonoBehaviour
    {
        const string Sobs="Sector17/Shy096/recorded-sobs",Scream="Sector17/cry";
        static readonly string[] Paths={Sobs,Scream,"Sector17/Shy096/foot-l","Sector17/Shy096/foot-r"};
        static readonly AudioClip[] Clips=new AudioClip[4];
        static readonly bool[] Attempted=new bool[4];
        // Real takes, not a resynthesis of the old vocal. A quiet breath between calls leaves the warning readable.
        internal static string VoiceResource(Scp096VoiceState state,float age,int line){
            if(state==Scp096VoiceState.Chase)return Scream;
            if(state!=Scp096VoiceState.Distress||age<16f)return Sobs;
            return (age<38f ? line%3==2 : line%4!=3) ? Scream : Sobs;
        }
        AudioSource throat,feet;
        Transform mouth;
        Transform voiceAnchor;
        float cryStart,cryEnd;
        internal void Follow(Transform anchor)=>voiceAnchor=anchor;
        internal float CryEnvelope {
            get{
                float t=Time.time;
                if(t<=cryStart||t>=cryEnd)return 0;
                return Mathf.SmoothStep(0,1,(t-cryStart)/.20f)*Mathf.SmoothStep(0,1,(cryEnd-t)/.26f);
            }
        }
        Scp096VoiceState state;
        float speed,since,nextVoice,nextFoot,shroudTime;
        int line,foot;
        uint seed;
        bool active,paused;
        internal Scp096VoiceState Current=>state;

        internal static Scp096Voice Attach(GameObject actor){
            var v=actor.GetComponent<Scp096Voice>();return v?v:actor.AddComponent<Scp096Voice>();
        }
        static AudioClip Clip(int index){
            if(!Attempted[index]){Attempted[index]=true;Clips[index]=Resources.Load<AudioClip>(Paths[index]);}
            return Clips[index];
        }
        AudioSource Emitter(string label,float height,float radius,int priority){
            var child=new GameObject(label);child.transform.SetParent(transform,false);
            child.transform.localPosition=Vector3.up*(height*Shy096Rig.WorldScale);
            var a=child.AddComponent<AudioSource>();a.playOnAwake=false;a.loop=false;a.spatialBlend=1;
            a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=1.6f;a.maxDistance=radius;
            a.dopplerLevel=0;a.priority=priority;a.spread=0;return a;
        }
        void Awake(){
            seed=unchecked((uint)GetInstanceID()*747796405u+2891336453u);
            throat=Emitter("096: Voice",1.25f,22f,130);feet=Emitter("096: Footfalls",.17f,34f,144);
            mouth=throat.transform;
        }
        float Variation(){
            seed=unchecked(1664525u*seed+1013904223u);return (seed>>8)*(1f/16777216f);
        }
        internal void SetState(Scp096VoiceState value,float speed=0f){
            this.speed=float.IsNaN(speed)||float.IsInfinity(speed)?0:Mathf.Clamp(speed,0,40);
            if(active && value==state)return;
            state=value;active=true;line=0;since=Time.time;nextFoot=since+.10f;cryEnd=0;
            // Hide hard audio cuts when a close-range voice changes from a soft sob to a howl.
            shroudTime=throat.isPlaying?.055f:0;
            nextVoice=since+(value==Scp096VoiceState.Idle?.18f+.70f*Variation():.01f);
            if(value!=Scp096VoiceState.Chase)feet.Stop();
        }
        void LateUpdate(){
            if(!active)return;
            if(Time.timeScale<=0){
                if(!paused){throat.Pause();feet.Pause();paused=true;}return;
            }
            if(paused){throat.UnPause();feet.UnPause();paused=false;}
            float now=Time.time;
            if(shroudTime>0){
                throat.volume=Mathf.MoveTowards(throat.volume,0,Time.deltaTime*20);
                shroudTime-=Time.deltaTime;if(shroudTime>0)return;throat.Stop();
            }
            bool chase=state==Scp096VoiceState.Chase,distress=state==Scp096VoiceState.Distress;
            if(voiceAnchor)mouth.position=voiceAnchor.position;
            else mouth.localPosition=Vector3.up*(Shy096Rig.WorldScale*(chase?2.16f:distress?1.7f:1.04f));
            if(now>=nextVoice){
                // The AI warning lasts 60–120 s. Alternate breaths and moans rather than looping
                // a full-volume scream for the whole warning. By ~55 s it has reached its peak.
                float age=now-since,alarm=Mathf.Clamp01(age/55f);
                bool scream=VoiceResource(state,age,line)==Scream;
                var clip=Clip(scream?1:0);
                throat.priority=chase?80:distress?95:138;
                throat.maxDistance=chase?74:distress?48:22;
                throat.volume=(chase?.70f:distress?Mathf.Lerp(.41f,.68f,alarm):.28f)*RustCategoryVolume.Anomaly;
                throat.pitch=(scream?.94f:.97f)+Variation()*.06f;
                if(distress)throat.pitch+=alarm*.07f;
                if(clip){throat.clip=clip;throat.Play();}
                if(scream&&distress&&clip){cryStart=now;cryEnd=now+clip.length/throat.pitch;}
                float gap=chase?.35f+.55f*Variation():distress?Mathf.Lerp(1.7f,.45f,alarm)+.95f*Variation():1.20f+1.85f*Variation();
                nextVoice=now+(clip?clip.length/throat.pitch:1f)+gap;line++;
            }
            if(chase && speed>.35f && now>=nextFoot){
                var clip=Clip(2+(foot++&1));feet.pitch=.94f+.13f*Variation();
                feet.volume=Mathf.Lerp(.31f,.58f,Mathf.Clamp01(speed/9f))*RustCategoryVolume.Anomaly;
                if(clip)feet.PlayOneShot(clip);
                nextFoot=now+.5f/Shy096Rig.ChaseCadence;
            }
        }
        // Also clean up if only this component is removed while the actor itself survives.
        void OnDestroy(){
            if(throat)Destroy(throat.gameObject);
            if(feet)Destroy(feet.gameObject);
        }
        void OnDisable(){
            if(throat)throat.Stop();if(feet)feet.Stop();active=paused=false;shroudTime=0;
        }
    }
}
