using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Only the LAN transport carries these frames. No recordings are ever saved.
    internal static class LanSpeech
    {
        internal const int Rate=8000, Samples=160, Bytes=Samples+2;
        internal const float Radius=45f;
        internal static float Gain(float metres){
            if(!(metres>=0) || metres>=Radius)return 0;
            float t=Mathf.Clamp01((metres-3f)/(Radius-3f));return 1f-t*t*(3f-2f*t);
        }
        internal static byte Encode(float x){
            int pcm=(int)(Mathf.Clamp(x,-1,1)*32767f), sign=pcm<0?128:0;
            int v=Math.Min(32635,Math.Abs(pcm))+132, exp=7, bit=0x4000;
            while(exp>0 && (v&bit)==0){exp--;bit>>=1;}
            return (byte)(255^(sign|(exp<<4)|((v>>(exp+3))&15)));
        }
        internal static float Decode(byte b){
            int u=255^b; int v=((((u&15)<<3)+132)<<((u>>4)&7))-132;
            return ((u&128)!=0?-v:v)/32768f;
        }
        internal static bool Valid(byte[] p)=>p!=null && p.Length==Bytes;
        internal static int Seq(byte[] p)=>p[0]|(p[1]<<8);
        internal static byte[] Packet(ushort seq,float[] pcm,int samples,int channels){
            var p=new byte[Bytes];p[0]=(byte)seq;p[1]=(byte)(seq>>8);
            for(int i=0;i<Samples;i++){
                int a=i*samples/Samples,b=(i+1)*samples/Samples;
                float sum=0;for(int n=a*channels;n<b*channels;n++)sum+=pcm[n];
                p[2+i]=Encode(sum/((b-a)*channels));
            }
            return p;
        }

        // Fixed-size reorder window; missing time slots are silent. Late and duplicate data never grows a queue.
        internal sealed class Window
        {
            const int N=16;
            readonly byte[][] slots=new byte[N][];
            int head,count;bool seen,started;
            internal bool HasData=>count>0;
            internal int Count=>count;
            internal bool Offer(byte[] p){
                if(!Valid(p))return false;
                int s=Seq(p);if(!seen){head=s;seen=true;}
                int d=(short)(s-head);
                if(d<0){
                    if(started || d < -3)return false;
                    for(int i=N+d;i<N;i++)if(slots[(head+i)&(N-1)]!=null)return false;
                    head=s;
                }else if(d>=N){
                    Array.Clear(slots,0,N);count=0;head=s;started=false;
                }
                int slot=s&(N-1);if(slots[slot]!=null)return false;
                slots[slot]=p;count++;return true;
            }
            internal bool Read(float[] dst,int offset){
                if(!HasData){Array.Clear(dst,offset,Samples);return false;}
                started=true;int slot=head&(N-1);head=(head+1)&65535;
                var p=slots[slot];if(p==null){Array.Clear(dst,offset,Samples);return false;}
                for(int i=0;i<Samples;i++)dst[offset+i]=Decode(p[2+i]);
                slots[slot]=null;count--;return true;
            }
            internal void Clear(){Array.Clear(slots,0,N);count=0;seen=started=false;}
        }
    }

    internal sealed partial class SectorGame
    {
        // Four packets fit each short clip. Scheduled on the audio clock; bounded latency and no audio-thread locks.
        sealed class SpeechPlayer
        {
            const int Blocks=4, Chunks=3;
            const double Duration=(double)(Blocks*LanSpeech.Samples)/LanSpeech.Rate;
            readonly GameObject obj;
            readonly AudioSource[] emitters=new AudioSource[Chunks];readonly AudioClip[] clips=new AudioClip[Chunks];
            readonly float[] scratch=new float[Blocks*LanSpeech.Samples];
            readonly LanSpeech.Window queue=new LanSpeech.Window();
            readonly double[] busy=new double[Chunks];
            int next;double playAt,firstAt;bool primed;
            internal double LastPacket {get;private set;}
            internal SpeechPlayer(Transform owner,Vector3 position){
                obj=new GameObject("LAN voice");obj.transform.SetParent(owner,true);obj.transform.position=position;
                var flat=AnimationCurve.Linear(0,1,1,1);
                for(int i=0;i<Chunks;i++){
                    var a=emitters[i]=obj.AddComponent<AudioSource>();a.playOnAwake=false;a.loop=false;
                    a.spatialBlend=1;a.dopplerLevel=0;a.spread=0;a.rolloffMode=AudioRolloffMode.Custom;
                    a.minDistance=1;a.maxDistance=LanSpeech.Radius;a.SetCustomCurve(AudioSourceCurveType.CustomRolloff,flat);
                    a.clip=clips[i]=AudioClip.Create("LAN speech buffer",scratch.Length,1,LanSpeech.Rate,false);
                }
            }
            internal bool Offer(byte[] packet,double now){
                if(!queue.Offer(packet))return false;
                if(!primed && queue.Count==1)firstAt=now;LastPacket=now;return true;
            }
            internal void Tick(Vector3 pos,float gain,double now){
                obj.transform.position=pos;
                for(int i=0;i<Chunks;i++)emitters[i].volume=gain;
                if(!queue.HasData){if(now>playAt+.12)primed=false;return;}
                if(!primed && queue.Count<3 && now-firstAt<.07)return;
                primed=true;playAt=Math.Max(now+.025,playAt);
                for(int j=0;j<2 && playAt<now+.14 && queue.HasData;j++){
                    if(busy[next]>now || (queue.Count<Blocks && now-LastPacket<.045 && playAt>now+.045))break;
                    for(int i=0;i<Blocks;i++)queue.Read(scratch,i*LanSpeech.Samples);
                    clips[next].SetData(scratch,0);emitters[next].PlayScheduled(playAt);
                    playAt+=Duration;busy[next]=playAt;next=(next+1)%Chunks;
                }
            }
            internal void Close(){
                queue.Clear();for(int i=0;i<Chunks;i++){emitters[i].Stop();emitters[i].clip=null;UnityEngine.Object.Destroy(clips[i]);}
                UnityEngine.Object.Destroy(obj);
            }
        }

        readonly Dictionary<int,SpeechPlayer> lanSpeakers=new Dictionary<int,SpeechPlayer>();
        readonly List<int> lanVoiceExpired=new List<int>();
        bool lanVoiceMuted,lanVoiceArmed,lanVoiceLive;
        AudioClip lanMic;string lanMicDevice,lanVoiceFault;float lanFaultUntil;
        float[] lanPcmShort,lanPcmLong;int lanMicRead,lanMicRem,lanMicLastPos;ushort lanVoiceSeq;
        double lanMicLastMoved,lanMicLastTick;
        internal bool LanVoiceTransmitting=>lanVoiceLive;
        internal bool LanVoiceMuted=>lanVoiceMuted;
        internal string LanVoiceStatus=>lanVoiceMuted?"Голос выключен":lanVoiceLive?"Передача · "+Mathf.RoundToInt(MicNoiseLevel*100)+"%":
            lanMic?"Подключение микрофона…":Time.unscaledTime<lanFaultUntil?lanVoiceFault:GameKeys.Label(KeyCode.V)+" · говорить";
        internal bool LanVoiceHears(int peerId)=>lanSpeakers.TryGetValue(peerId,out var p) && AudioSettings.dspTime-p.LastPacket<.25;
        internal void ToggleLanVoiceMute(){
            lanVoiceMuted=!lanVoiceMuted;
            if(lanVoiceMuted)StopLanVoice();
        }
        bool LanVoicePosition(int id,out Vector3 p,out float gain){
            p=default;gain=0;if(!LanActive || id==LanSelfId)return false;
            var peers=LanRoster;for(int i=0;i<peers.Count;i++){
                var peer=peers[i];if(peer.Id!=id || peer.Area!=LanLocalArea || peer.Space!=LanLocalSpace)continue;
                p=peer.Position;
                gain=LanSpeech.Gain(Vector3.Distance(LanLocalPosition,p));return gain>0;
            }return false;
        }
        partial void OnLanVoice(int senderId,byte[] frame){
            if(lanVoiceMuted || !LanSpeech.Valid(frame) || !LanVoicePosition(senderId,out var p,out var gain))return;
            if(!lanSpeakers.TryGetValue(senderId,out var speaker)){
                if(lanSpeakers.Count>=16)return;
                lanSpeakers.Add(senderId,speaker=new SpeechPlayer(transform,p+Vector3.up*1.5f));
            }
            speaker.Offer(frame,AudioSettings.dspTime);
        }
        partial void TickLanVoice(){
            NoiseTestTick();if(NoiseOnly)return;
            TickNoiseEffects();
            // Single-player may opt into local sound effects by holding the same PTT key. No audio leaves the PC.
            if(!LanActive&&!started){if(lanMic || lanSpeakers.Count!=0 || lanVoiceArmed)StopLanVoice();return;}
            bool focused=Application.isFocused && !LanTyping;
            if(focused && started && !Frozen && panel!=Panel.Settings && GameKeys.Down(KeyCode.F8))ToggleLanVoiceMute();
            // The input edge must occur in gameplay, never while typing or while unfocused.
            bool canTalk=!verifying && !Application.isBatchMode && focused && started && !Frozen && !lanVoiceMuted;
            bool held=canTalk && GameKeys.Held(KeyCode.V);
            if(!held){lanVoiceArmed=false;if(lanMic)EndLanMic();}
            else if(GameKeys.Down(KeyCode.V)){lanVoiceArmed=true;BeginLanMic();}
            if(lanVoiceArmed && lanMic)PumpLanMic();
            double now=AudioSettings.dspTime;lanVoiceExpired.Clear();
            foreach(var pair in lanSpeakers){
                if(lanVoiceMuted || !LanVoicePosition(pair.Key,out var p,out var gain) || now-pair.Value.LastPacket>1){
                    pair.Value.Close();lanVoiceExpired.Add(pair.Key);
                }else pair.Value.Tick(p+Vector3.up*1.5f,gain,now);
            }
            foreach(int id in lanVoiceExpired)lanSpeakers.Remove(id);
        }
        partial void StopLanVoice(){
            EndLanMic();lanVoiceArmed=false;lanFaultUntil=0;
            foreach(var x in lanSpeakers.Values)x.Close();
            lanSpeakers.Clear();lanVoiceExpired.Clear();
        }
        void VoiceFault(string msg){
            EndLanMic();lanVoiceArmed=false;lanVoiceFault=msg;lanFaultUntil=Time.unscaledTime+3f;
        }
        void BeginLanMic(){
            if(lanMic)return;
            try{
                var devices=Microphone.devices;if(devices==null || devices.Length==0){VoiceFault("Микрофон не найден");return;}
                lanMicDevice=devices[0];Microphone.GetDeviceCaps(lanMicDevice,out int min,out int max);
                int rate=Mathf.Max(16000,min);if(max>0)rate=Mathf.Min(rate,max);
                if(rate<8000 || rate>96000){VoiceFault("Частота микрофона не поддерживается");return;}
                lanMic=Microphone.Start(lanMicDevice,true,1,rate);
                if(!lanMic || lanMic.frequency<8000 || lanMic.frequency>96000 || lanMic.channels<1 || lanMic.channels>8){
                    VoiceFault("Микрофон недоступен");return;
                }
                int n=lanMic.frequency/50,c=lanMic.channels;lanPcmShort=new float[n*c];lanPcmLong=new float[(n+1)*c];
                lanMicRead=lanMicRem=lanMicLastPos=0;lanMicLastTick=lanMicLastMoved=Time.realtimeSinceStartupAsDouble;
                lanFaultUntil=0;
            }catch(Exception){VoiceFault("Нет доступа к микрофону");}
        }
        void EndLanMic(){
            if(lanMicDevice!=null)try{Microphone.End(lanMicDevice);}catch(Exception){}
            if(lanMic)UnityEngine.Object.Destroy(lanMic);
            lanMic=null;lanMicDevice=null;lanPcmShort=lanPcmLong=null;lanVoiceLive=false;
        }
        void PumpLanMic(){
            try{
                int pos=Microphone.GetPosition(lanMicDevice);double now=Time.realtimeSinceStartupAsDouble;
                if(pos<0){VoiceFault("Микрофон отключён");return;}
                if(pos!=lanMicLastPos){lanMicLastMoved=now;lanMicLastPos=pos;}
                if(now-lanMicLastMoved>1.5){VoiceFault("Микрофон не отвечает");return;}
                int cap=lanMic.samples,rate=lanMic.frequency,baseSize=rate/50,available=(pos-lanMicRead+cap)%cap;
                if(now-lanMicLastTick>.3 || available>baseSize*10){lanMicRead=pos;available=0;lanMicRem=0;}
                lanMicLastTick=now;
                for(int i=0;i<6;i++){
                    int rem=lanMicRem+rate%50,n=baseSize+(rem>=50?1:0);if(available<n)break;
                    var buf=n==baseSize?lanPcmShort:lanPcmLong;
                    if(!lanMic.GetData(buf,lanMicRead)){VoiceFault("Не удалось прочитать микрофон");return;}
                    var packet=LanSpeech.Packet(lanVoiceSeq++,buf,n,lanMic.channels);
                    NoiseLocalPacket(packet);if(LanActive)LanSendVoice(packet);lanVoiceLive=true;
                    lanMicRem=rem%50;lanMicRead=(lanMicRead+n)%cap;available-=n;
                }
            }catch(Exception){VoiceFault("Микрофон недоступен");}
        }
    }
}
