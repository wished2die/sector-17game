using System;
using UnityEngine;

namespace Sector17
{
    // One independent 20 ms mono frame. A lost frame cannot corrupt any later predictor.
    // 2 byte sequence, then 30 blocks of 16 samples: 1 scale/mode byte + 12 packed residual bytes.
    // A block uses direct PCM for transients, or closed-loop delta coding for smoother speech.
    internal static partial class LanSpeech
    {
        internal const int Rate=24000,Samples=480,Bytes=2+30*13;
        const int Block=16;
        static readonly float[] Scales=BuildScales();
        static float[] BuildScales(){
            var a=new float[128];for(int i=1;i<a.Length;i++)a[i]=(float)Math.Pow(10,(i-127)*.75/20d);return a;
        }
        static int ChooseScale(float peak){
            if(!(peak>0))return 0;
            int lo=1,hi=127;while(lo<hi){int m=(lo+hi)>>1;if(Scales[m]<peak)lo=m+1;else hi=m;}return lo;
        }
        internal static bool Valid(byte[] p)=>p!=null&&p.Length==Bytes;
        internal static int Seq(byte[] p)=>p[0]|(p[1]<<8);
        internal static byte[] Packet(ushort seq,float[] pcm,int samples,int channels){
            if(pcm==null||channels<1||channels>8||samples<1||samples>pcm.Length/channels)throw new ArgumentException("Invalid voice frame");
            if(channels==1&&samples==Samples)return PackMono(seq,pcm);
            var mono=new float[Samples];new VoiceResampler().Convert(pcm,samples,channels,samples*50,mono,Rate);
            return PackMono(seq,mono);
        }
        static float FiniteSample(float x)=>float.IsNaN(x)||float.IsInfinity(x)?0:Mathf.Clamp(x,-1,1);
        internal static byte[] PackMono(ushort seq,float[] mono){
            if(mono==null||mono.Length<Samples)throw new ArgumentException("Invalid mono voice frame");
            var p=new byte[Bytes];p[0]=(byte)seq;p[1]=(byte)(seq>>8);int offset=2;float previous=0;
            for(int start=0;start<Samples;start+=Block){
                float peak=0,dpeak=0,prior=previous;
                for(int j=0;j<Block;j++){float x=FiniteSample(mono[start+j]);peak=Mathf.Max(peak,Mathf.Abs(x));dpeak=Mathf.Max(dpeak,Mathf.Abs(x-prior));prior=x;}
                // Leave one residual quantization interval as feedback headroom.
                bool delta=dpeak*1.04f<peak*.88f;
                int scale=ChooseScale(delta?dpeak*1.04f:peak);
                p[offset++]=(byte)(scale|(delta?128:0));
                float step=Scales[scale]/31f,inv=scale==0?0:1f/step;int bits=0,nb=0;
                for(int j=0;j<Block;j++){
                    float basis=delta?previous:0;
                    int q=Mathf.Clamp(Mathf.RoundToInt((FiniteSample(mono[start+j])-basis)*inv),-31,31);
                    previous=Mathf.Clamp(basis+q*step,-1,1);
                    bits|=(q&63)<<nb;nb+=6;
                    if(nb>=8){p[offset++]=(byte)bits;nb-=8;bits>>=8;}
                }
            }return p;
        }
        internal static bool Unpack(byte[] p,float[] dst,int offset=0){
            if(!Valid(p)||dst==null||offset<0||offset>dst.Length-Samples)return false;
            float prev=0;int src=2;
            for(int b=0;b<Samples/Block;b++){
                int h=p[src++];float step=Scales[h&127]/31f;bool delta=(h&128)!=0;int bits=0,nb=0;
                for(int i=0;i<Block;i++){
                    if(nb<6){bits|=p[src++]<<nb;nb+=8;}int q=bits&63;bits>>=6;nb-=6;
                    if(q>=32)q-=64;prev=Mathf.Clamp((delta?prev:0)+q*step,-1,1);dst[offset++]=prev;
                }
            }return true;
        }
    }
}
