using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Does not open any device. This fixture may also be sent by an explicitly selected LAN test client.
        internal static byte[] LanSyntheticVoiceFrame(ushort sequence,bool tone){
            var pcm=new float[LanSpeech.Samples];
            if(tone)for(int i=0;i<pcm.Length;i++)pcm[i]=.6f*Mathf.Sin(2*Mathf.PI*400*i/LanSpeech.Rate);
            return LanSpeech.Packet(sequence,pcm,pcm.Length,1);
        }
        internal static bool LanVoiceCodecChecks(out string problem){
            problem=null;
            var silence=LanSyntheticVoiceFrame(65535,false);var tone=LanSyntheticVoiceFrame(0,true);
            if(!LanSpeech.Valid(silence)||LanSpeech.Seq(silence)!=65535 || LanSpeech.Valid(null) ||
                LanSpeech.Valid(new byte[161]) || LanSpeech.Valid(new byte[163])){problem="wire bounds";return false;}
            float error=0;
            for(int i=0;i<LanSpeech.Samples;i++){
                if(LanSpeech.Decode(silence[i+2])!=0){problem="silence";return false;}
                error=Mathf.Max(error,Mathf.Abs(LanSpeech.Decode(tone[i+2])-.6f*Mathf.Sin(2*Mathf.PI*400*i/LanSpeech.Rate)));
            }
            if(error>.035f){problem="tone quantization";return false;}
            var stereo=new float[44100/50*2];
            for(int i=0;i<stereo.Length;i+=2){stereo[i]=.75f;stereo[i+1]=-.25f;}
            var converted=LanSpeech.Packet(7,stereo,stereo.Length/2,2);
            if(!LanSpeech.Valid(converted) || Math.Abs(LanSpeech.Decode(converted[110])-.25f)>.02f){problem="stereo downsample";return false;}
            float near=LanSpeech.Gain(1),mid=LanSpeech.Gain(24);
            if(near!=1 || mid<=0 || mid>=near || LanSpeech.Gain(44)<=0 || LanSpeech.Gain(45)!=0 ||
                LanSpeech.Gain(999)!=0 || LanSpeech.Gain(float.NaN)!=0){problem="distance cutoff";return false;}
            var w=new LanSpeech.Window();var outPcm=new float[LanSpeech.Samples];
            if(!w.Offer(tone) || !w.Offer(silence) || w.Offer(tone) || !w.Read(outPcm,0) || outPcm[4]!=0 ||
                !w.Read(outPcm,0) || outPcm[4]<.4 || w.Offer(silence)){problem="reorder, duplicate, wrap";return false;}
            if(!w.Offer(LanSyntheticVoiceFrame(2,true)) || w.Read(outPcm,0) || outPcm[4]!=0 ||
                !w.Read(outPcm,0) || outPcm[4]<.4){problem="lost packet concealment";return false;}
            for(ushort i=3;i<51;i++)w.Offer(LanSyntheticVoiceFrame(i,false));
            if(w.Count<1 || w.Count>16){problem="bounded jitter";return false;}
            w.Clear();if(w.HasData || w.Read(outPcm,0) || outPcm[4]!=0){problem="disconnect cleanup";return false;}
            return true;
        }
    }
}
