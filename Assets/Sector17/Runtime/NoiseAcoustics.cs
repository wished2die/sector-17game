using UnityEngine;

namespace Sector17
{
    // Voice signal only: normalized RMS, not the instantaneous peak of a microphone sample.
    // Pressure is short-lived; damage and cracks remain on the physical item.
    internal struct NoiseWear
    {
        public float Pressure,Damage;
        public bool Broken=>Damage>=1f;
    }

    internal static class NoiseAcoustics
    {
        internal const float Radius=14f;
        static readonly RaycastHit[] obstacles=new RaycastHit[24];
        [System.ThreadStatic] static float[] voiceScratch;
        internal static float Level(byte[] voice){
            if(!LanSpeech.Valid(voice))return 0;
            var pcm=voiceScratch??(voiceScratch=new float[LanSpeech.Samples]);LanSpeech.Unpack(voice,pcm);
            double mean=0,power=0;
            for(int i=0;i<pcm.Length;i++){double x=pcm[i];mean+=x;power+=x*x;}
            mean/=LanSpeech.Samples;
            // A stuck input or DC offset is not a shout. Log RMS makes the response predictable across microphones.
            float variance=Mathf.Max(0,(float)(power/LanSpeech.Samples-mean*mean));
            if(variance<.00025f)return 0;
            float db=10f*Mathf.Log10(variance);
            return Mathf.InverseLerp(-35f,-5f,db);
        }
        internal static float At(float level,float meters,bool obstructed){
            if(float.IsNaN(level)||!(meters>=0)||meters>=Radius)return 0;
            float t=Mathf.Clamp01((meters-.8f)/(Radius-.8f));
            return Mathf.Clamp01(level)*(1-t*t*(3-2*t))*(obstructed?.38f:1f);
        }
        internal static bool SameSpace(int areaA,string spaceA,int areaB,string spaceB)
            =>areaA==areaB&&spaceA!=null&&spaceA==spaceB;
        internal static bool Obstructed(Vector3 sourceEar,Vector3 target){
            var v=target-sourceEar;float distance=v.magnitude;if(distance<=.08f)return false;
            v/=distance;float margin=Mathf.Min(.09f,distance*.15f);
            int n=Physics.RaycastNonAlloc(sourceEar+v*margin,v,obstacles,distance-2*margin,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==obstacles.Length)return true;
            for(int i=0;i<n;i++){var c=obstacles[i].collider;if(c!=null&&!(c is CharacterController))return true;}
            return false;
        }
        internal static void Step(ref NoiseWear wear,byte kind,float received,float dt){
            if(float.IsNaN(dt)||float.IsNaN(received))return;
            dt=Mathf.Clamp(dt,0,.25f);received=Mathf.Clamp01(received);
            if(kind<1||kind>3||wear.Broken){wear.Pressure=0;return;}
            float threshold=kind==1?.66f:kind==2?.82f:.57f;
            float effort=Mathf.InverseLerp(threshold,1f,received);
            if(received<=threshold){wear.Pressure=Mathf.Max(0,wear.Pressure-1.65f*dt);return;}
            // Integrate continuous time above the onset threshold; frame rate cannot change onset/damage.
            float charge=.32f+.22f*effort,old=wear.Pressure;
            wear.Pressure=Mathf.Min(1,old+dt*charge);const float onset=.78f;
            float damageTime=old>=onset ? dt : Mathf.Max(0,dt-(onset-old)/charge);
            float rate=kind==1?.21f:kind==2?.09f:.32f;
            wear.Damage=Mathf.Min(1,wear.Damage+damageTime*rate*effort);
        }
    }

    // Only actual, fresh 20-ms voice frames add energy; one short burst cannot turn into a held scream.
    internal sealed class NoiseFrames
    {
        float total,seconds;double last=-999;int sequence=-1;
        internal void Push(byte[] packet,double now){
            if(!LanSpeech.Valid(packet))return;
            int seq=LanSpeech.Seq(packet);if(now-last>.35){sequence=-1;total=seconds=0;}
            if(sequence>=0&&(short)(seq-sequence)<=0)return;
            sequence=seq;last=now;
            if(seconds>=.30f)return;total+=NoiseAcoustics.Level(packet)*.02f;seconds+=.02f;
        }
        internal float Take(float dt,double now){
            if(dt<=0||seconds<.00001f||now-last>.30){total=seconds=0;return 0;}
            float used=Mathf.Min(dt,seconds),mean=total/seconds;
            seconds-=used;total=Mathf.Max(0,total-mean*used);
            return Mathf.Clamp01(mean*used/dt);
        }
    }
}
