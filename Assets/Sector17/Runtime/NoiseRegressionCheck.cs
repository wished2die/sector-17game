using System;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string NoiseCheckTag = "Noise 0.04: ";

        // This fixture never requests a microphone or opens a network connection.
        // Generate alternating PCM so zero mean/DC rejection is exercised through the real wire codec.
        static byte[] NoiseCheckFrame(float peak, ushort sequence=9)
        {
            var pcm=new float[LanSpeech.Samples];
            for(int i=0;i<pcm.Length;i++) pcm[i]=(i&7)<4?peak:-peak;
            return LanSpeech.Packet(sequence,pcm,pcm.Length,1);
        }

        static NoiseWear NoiseCheckExposure(byte kind,float received,int ticks)
        {
            var wear=new NoiseWear();
            for(int i=0;i<ticks;i++) NoiseAcoustics.Step(ref wear,kind,received,.02f);
            return wear;
        }

        void VerifyNoiseRegression()
        {
            // Simulate fresh host-assigned IDs over a long lobby session. The
            // actual pruning helper must retain only currently occupied slots.
            var slots=new System.Collections.Generic.Dictionary<long,GearHistory>();
            var retired=new System.Collections.Generic.List<long>();
            var retainedFace=new GearHistory{Id=31,Kind=1};
            var current=new[]{new LanPeer{Id=7},new LanPeer{Id=1001}};
            for(int id=1;id<=1001;id++){
                slots[(long)id<<1]=id==7?retainedFace:new GearHistory{Id=(uint)id};
                slots[((long)id<<1)|1]=new GearHistory{Id=(uint)id+1};
            }
            PruneNoiseGearState(slots,retired,current);
            Check(slots.Count==4&&retired.Count==0&&object.ReferenceEquals(slots[14],retainedFace)&&
                slots.ContainsKey(15)&&slots.ContainsKey(2002)&&slots.ContainsKey(2003),
                NoiseCheckTag+"FIX15 host discards disconnected slot pressure across 1001 lobby IDs, preserving live gear");

            if(!verifying || !SaveDisk.TestMode){
                Check(false,NoiseCheckTag+"fixture must run with disposable saves");
                return;
            }
            float silent=NoiseAcoustics.Level(NoiseCheckFrame(0));
            float low=NoiseAcoustics.Level(NoiseCheckFrame(.08f));
            float high=NoiseAcoustics.Level(NoiseCheckFrame(.98f));
            float wrapped=NoiseAcoustics.Level(NoiseCheckFrame(.98f,ushort.MaxValue));
            Check(silent==0 && low>=0 && low<high && high<=1 && high>.5f &&
                Mathf.Abs(high-wrapped)<.001f,NoiseCheckTag+"measures real encoded PCM, not voice sequence numbers");
            var stuck=new float[LanSpeech.Samples];for(int i=0;i<stuck.Length;i++)stuck[i]=.95f;
            Check(NoiseAcoustics.Level(LanSpeech.Packet(7,stuck,stuck.Length,1))==0 &&
                NoiseAcoustics.Level(null)==0 && NoiseAcoustics.Level(new byte[8])==0,
                NoiseCheckTag+"DC offset and malformed frames are not acoustic energy");
            var input=new NoiseFrames();
            input.Push(NoiseCheckFrame(.98f,65535),10.0);input.Push(NoiseCheckFrame(.98f,65535),10.001);
            input.Push(NoiseCheckFrame(.98f,0),10.02);
            float e1=input.Take(.02f,10.03),e2=input.Take(.02f,10.04),empty=input.Take(.02f,10.05);
            input.Push(NoiseCheckFrame(.98f,1),10.06);
            Check(e1>.5f && e2>.5f && empty<.001f && input.Take(.02f,10.40)==0,
                NoiseCheckTag+"microphone-frame energy is finite, expires, rejects duplicates, and survives sequence wrap");
            float near=NoiseAcoustics.At(high,1,false);
            float mid=NoiseAcoustics.At(high,NoiseAcoustics.Radius*.6f,false);
            float beyond=NoiseAcoustics.At(high,NoiseAcoustics.Radius+1f,false);
            Check(near>mid && mid>0 && beyond==0 && NoiseAcoustics.At(0,1,false)==0,
                NoiseCheckTag+"closer speech is stronger; silence and out-of-range speech carry no energy");
            Check(NoiseAcoustics.SameSpace(1,"1:123abc01",1,"1:123abc01") &&
                !NoiseAcoustics.SameSpace(1,"1:123abc01",1,"1:123abc02") &&
                !NoiseAcoustics.SameSpace(0,"0",1,"1:123abc01"),
                NoiseCheckTag+"equal coordinates in separate rooms and outside do not share noise");
            var wall=new GameObject("Noise regression: temporary occluder");
            try{
                var a=new Vector3(12800,1200,12800);var b=a+Vector3.right*6;
                wall.transform.position=(a+b)*.5f;
                var collider=wall.AddComponent<BoxCollider>();collider.size=new Vector3(.5f,4,4);
                collider.isTrigger=true;Physics.SyncTransforms();
                bool transparent=!NoiseAcoustics.Obstructed(a,b);
                collider.isTrigger=false;Physics.SyncTransforms();
                bool blocked=NoiseAcoustics.Obstructed(a,b);
                Check(transparent && blocked && NoiseAcoustics.At(high,6,blocked)<NoiseAcoustics.At(high,6,false),
                    NoiseCheckTag+"actual solid wall attenuates noise but a trigger in the same position does not");
            }finally{wall.SetActive(false);Destroy(wall);Physics.SyncTransforms();}
            var spike=NoiseCheckExposure(1,near,1);
            for(int i=0;i<450;i++)NoiseAcoustics.Step(ref spike,1,0,.02f);
            Check(!spike.Broken && spike.Damage==0 && spike.Pressure<=.001f,
                NoiseCheckTag+"one loud 20 ms packet followed by silence cannot crack a mask");
            var separated=new NoiseWear();
            for(int s=0;s<8;s++){
                for(int i=0;i<8;i++)NoiseAcoustics.Step(ref separated,1,near,.02f);
                for(int i=0;i<150;i++)NoiseAcoustics.Step(ref separated,1,0,.02f);
            }
            Check(!separated.Broken && separated.Damage==0,
                NoiseCheckTag+"short isolated bursts do not accumulate as continuous shouting");
            var w20=new NoiseWear();var w100=new NoiseWear();
            for(int i=0;i<200;i++)NoiseAcoustics.Step(ref w20,1,near,.02f);
            for(int i=0;i<40;i++)NoiseAcoustics.Step(ref w100,1,near,.1f);
            Check(w20.Damage>0 && Mathf.Abs(w20.Damage-w100.Damage)<.01f,
                NoiseCheckTag+"the same four seconds cause equal damage at different game update rates");
            var partial=new NoiseWear();
            for(int i=0;i<6000 && partial.Damage<.35f;i++)NoiseAcoustics.Step(ref partial,1,near,.02f);
            float damage=partial.Damage;
            for(int i=0;i<450;i++)NoiseAcoustics.Step(ref partial,1,0,.02f);
            Check(damage>0 && damage<1 && Mathf.Abs(partial.Damage-damage)<.002f && partial.Pressure<=.001f,
                NoiseCheckTag+"partial damage persists after silence while acoustic pressure recovers");
            for(byte kind=1;kind<=3;kind++){
                NoiseWear w=NoiseCheckExposure(kind,near,6000);
                Check(w.Broken && w.Damage>=1 && w.Damage<=1.001f,
                    NoiseCheckTag+"sustained close speech can break material "+kind+" without overflow");
            }
            NoiseWear solid=NoiseCheckExposure(0,near,6000);
            NoiseWear remote=NoiseCheckExposure(1,beyond,6000);
            Check(!solid.Broken && solid.Damage==0 && !remote.Broken && remote.Damage==0,
                NoiseCheckTag+"distance and non-fragile material prevent permanent damage");
            bool gearFixture=false;VerifyNoiseGearInWorld(ref gearFixture);
            Check(gearFixture,NoiseCheckTag+"inventory fixture was included in this player build");
        }

        partial void VerifyNoiseGearInWorld(ref bool invoked);
    }
}
