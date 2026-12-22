using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Does not open any device. Used by the transport fixture and explicit loopback test clients.
        internal static byte[] LanSyntheticVoiceFrame(ushort sequence,bool tone){
            var pcm=new float[LanSpeech.Samples];
            if(tone)for(int i=0;i<pcm.Length;i++)pcm[i]=.6f*Mathf.Sin(2*Mathf.PI*400*i/LanSpeech.Rate);
            return LanSpeech.Packet(sequence,pcm,pcm.Length,1);
        }
        static float WindowPower(float[] a,int first,int count){
            float p=0;for(int i=first;i<first+count;i++)p+=a[i]*a[i];return p/count;
        }
        internal static bool LanVoiceCodecChecks(out string problem){
            problem=null;int n=LanSpeech.Samples;
            var silence=LanSyntheticVoiceFrame(65535,false);var tone=LanSyntheticVoiceFrame(0,true);
            if(!LanSpeech.Valid(silence)||LanSpeech.Seq(silence)!=65535 || LanSpeech.Valid(null) ||
                LanSpeech.Valid(new byte[LanSpeech.Bytes-1])||LanSpeech.Valid(new byte[LanSpeech.Bytes+1])||LanSpeech.Valid(new byte[162])){problem="wire bounds";return false;}
            var pcm=new float[n];
            if(!LanSpeech.Unpack(silence,pcm)||WindowPower(pcm,0,n)>1e-8f){problem="decoded silence";return false;}
            if(!LanSpeech.Unpack(tone,pcm)){problem="decode";return false;}
            float error=0;for(int i=0;i<n;i++)error+=Mathf.Pow(pcm[i]-.6f*Mathf.Sin(2*Mathf.PI*400*i/LanSpeech.Rate),2);
            if(Mathf.Sqrt(error/n)>.035f){problem="tone quantization";return false;}
            var stereo=new float[44100/50*2];
            for(int i=0;i<stereo.Length;i+=2){stereo[i]=.75f;stereo[i+1]=-.25f;}
            var converted=LanSpeech.Packet(7,stereo,stereo.Length/2,2);
            if(!LanSpeech.Unpack(converted,pcm)||Math.Abs(pcm[n/2]-.25f)>.025f){problem="stereo downsample";return false;}
            float near=LanSpeech.Gain(1),mid=LanSpeech.Gain(24);
            if(near!=1 || mid<=0 || mid>=near || LanSpeech.Gain(44)<=0 || LanSpeech.Gain(45)!=0 ||
                LanSpeech.Gain(999)!=0 || LanSpeech.Gain(float.NaN)!=0){problem="distance cutoff";return false;}
            var w=new LanSpeech.Window();
            if(!w.Offer(tone)||!w.Offer(silence)||w.Offer(tone)||!w.Read(pcm,0)||WindowPower(pcm,0,n)>1e-8f||
                !w.Read(pcm,0)||WindowPower(pcm,0,n)<.08f||w.Offer(silence)){problem="reorder, duplicate, wrap";return false;}
            if(!w.Offer(LanSyntheticVoiceFrame(2,true))||w.Read(pcm,0)||WindowPower(pcm,n*3/4,n/4)>WindowPower(pcm,0,n/4)+.0001f||
                !w.Read(pcm,0)||WindowPower(pcm,n/2,n/2)<.08f){problem="loss concealment and recovery";return false;}
            for(ushort i=3;i<51;i++)w.Offer(LanSyntheticVoiceFrame(i,false));
            if(w.Count<1||w.Count>8){problem="bounded jitter";return false;}
            w.Clear();if(w.HasData||w.Read(pcm,0)||WindowPower(pcm,0,n)>1e-8f){problem="disconnect cleanup";return false;}
            return true;
        }
    }
}
