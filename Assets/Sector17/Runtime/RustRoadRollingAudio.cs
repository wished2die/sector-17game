using UnityEngine;
namespace Sector17
{
    /// <summary>One additional licensed gravel rolling layer per physical car only, based on actual WheelHit surface and speed.</summary>
    [DisallowMultipleComponent]
    internal sealed class RustRoadRollingAudio : MonoBehaviour
    {
        RustCarController car;
        WheelCollider[] wheels;
        AudioSource source;
        float contactFraction,nextSurvey,nextSourceRetry;
        bool warnedMissingSource;
        internal int WheelCount=>wheels==null?0:wheels.Length;
        internal bool Configured=>car&&WheelCount>0;
        internal float ContactFraction=>contactFraction;
        internal int GroundedWheelCount{get;private set;}
        internal int LooseWheelCount{get;private set;}
        internal float SurveySpeed{get;private set;}
        internal float TargetGain{get;private set;}
        internal AudioSource RollingSource=>source;
        /// <summary>Called directly by the actual physical controller with its authored WheelCollider array.
        /// Awake/seat entry may both call this, but the root owns exactly one component and source.</summary>
        internal static RustRoadRollingAudio Attach(RustCarController owner,WheelCollider[] authoredContacts)
        {
            if(!owner)return null;
            var rolling=owner.GetComponent<RustRoadRollingAudio>()??owner.gameObject.AddComponent<RustRoadRollingAudio>();
            rolling.car=owner;
            rolling.wheels=authoredContacts;
            rolling.enabled=true;
            rolling.EnsureSource();
            return rolling;
        }
        void Awake()
        {
            // AddComponent invokes Awake immediately; the attaching physical controller supplies
            // its exact contacts next. Never permanently disable because of lifecycle ordering.
            car=GetComponent<RustCarController>();
        }
        bool EnsureSource()
        {
            if(source)return true;
            if(!Configured)return false;
            var bank=RustFullAudioBank.Current;
            var clip=bank?bank.Clip(RustAudioCue.TireRollGravel):null;
            if(!clip)
            {
                if(!warnedMissingSource){warnedMissingSource=true;Debug.LogWarning("Actual pickup wheel rolling recording missing; no artificial sound will be played.",this);}
                return false;
            }
            var node=new GameObject("Recorded rolling tyre on gravel");node.transform.SetParent(transform,false);
            node.transform.localPosition=new Vector3(0,-.32f,-.35f);
            source=node.AddComponent<AudioSource>();source.clip=clip;
            source.playOnAwake=false;source.loop=true;source.spatialBlend=1;source.dopplerLevel=0;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=2;source.maxDistance=30;source.volume=0;
            source.priority=138;
            Debug.Log($"Rust recorded physical wheel audio: owner={car.name} wheels={WheelCount} clip={clip.name} duration={clip.length:F2}s",this);
            return true;
        }
        void Update()
        {
            if(!Configured||!car.isActiveAndEnabled){ResetContact();return;}
            if(!source){
                if(Time.unscaledTime<nextSourceRetry)return;
                nextSourceRetry=Time.unscaledTime+1f;
                if(!EnsureSource())return;
            }
            float speed=car.SpeedKmh;
            // Do not run terrain/material queries at all if the actual body is stationary.
            if(speed<.9f){contactFraction=0;GroundedWheelCount=LooseWheelCount=0;SurveySpeed=speed;}
            else if(Time.unscaledTime>=nextSurvey){
                nextSurvey=Time.unscaledTime+.08f;
                int count=0,total=0,grounded=0;SurveySpeed=speed;
                foreach(var wheel in wheels){
                    if(!wheel||!wheel.enabled)continue;total++;
                    if(!wheel.GetGroundHit(out var hit)||!hit.collider)continue;
                    grounded++;
                    // The clip is rolling on gravel. Hard pavement, water, wood and steel must not reuse it.
                    if(RustSurfaceAudio.IsLooseWheelContact(hit.collider,hit.point))count++;
                }
                GroundedWheelCount=grounded;LooseWheelCount=count;
                contactFraction=total==0?0:(float)count/total;
            }
            // A slow roll over actual loose contact is audible without waiting for high RPM/speed.
            // Soft linear gain over speed, plus fade-in from a true near-stop: zero when physically stationary.
            float moving=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.9f,2.8f,speed));
            float target=.28f*contactFraction*moving*Mathf.Lerp(.07f,1f,Mathf.InverseLerp(.9f,28f,speed));
            TargetGain=target;
            source.volume=Mathf.MoveTowards(source.volume,target*RustCategoryVolume.Vehicle,1.8f*Time.unscaledDeltaTime);
            source.pitch=Mathf.Lerp(.85f,1.18f,Mathf.Clamp01(speed/45f));
            if(target>.001f&&!source.isPlaying)source.Play();
            if(target<=0&&source.volume<.002f&&source.isPlaying)source.Stop();
        }
        void ResetContact(){contactFraction=TargetGain=0;GroundedWheelCount=LooseWheelCount=0;if(source){source.Stop();source.volume=0;}}
        void OnDisable()=>ResetContact();
    }
}
