using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Only the LAN transport carries these frames. No recordings are ever saved.
    internal static partial class LanSpeech
    {
        internal const float Radius=45f;
        internal static float Gain(float metres){
            if(!(metres>=0) || metres>=Radius)return 0;
            float t=Mathf.Clamp01((metres-3f)/(Radius-3f));return 1f-t*t*(3f-2f*t);
        }
        // 8 frames (160 ms) maximum reorder span; skip stale prefixes instead of flushing fresh data.
        internal sealed class Window
        {
            internal const int Capacity=8;
            readonly byte[][] slots=new byte[Capacity][];
            readonly float[] history=new float[Samples];
            int head,count;bool seen,started,lastReal,recover;
            internal bool HasData=>count>0;
            internal int Count=>count;
            internal bool Offer(byte[] p){
                if(!Valid(p))return false;
                int s=Seq(p);if(!seen){head=s;seen=true;}
                int d=(short)(s-head);
                if(d<0){
                    if(started||d< -3)return false;
                    for(int i=Capacity+d;i<Capacity;i++)if(slots[(head+i)&(Capacity-1)]!=null)return false;
                    head=s;
                }else if(d>=Capacity){
                    if(d>=2*Capacity){Clear();seen=true;head=s;}
                    else for(int i=0;i<=d-Capacity;i++){
                        int old=head&(Capacity-1);if(slots[old]!=null){slots[old]=null;count--;}
                        head=(head+1)&65535;recover=true;
                    }
                }
                int slot=s&(Capacity-1);if(slots[slot]!=null)return false;
                slots[slot]=p;count++;return true;
            }
            void Conceal(float[] dst,int offset){
                if(!lastReal){Array.Clear(dst,offset,Samples);recover=true;return;}
                // Continue one recent pitch period, tapering to zero in at most one frame.
                int best=80;double cost=double.MaxValue;
                for(int lag=60;lag<=300;lag+=2){
                    double err=0;for(int j=Samples-40;j<Samples;j+=2){float d=history[j]-history[j-lag];err+=d*d;}
                    if(err<cost){best=lag;cost=err;}
                }
                for(int i=0;i<Samples;i++)dst[offset+i]=history[Samples-best+i%best]*(1-i/(Samples-1f));
                lastReal=false;recover=true;
            }
            internal bool Read(float[] dst,int offset){
                if(!HasData){if(started)head=(head+1)&65535;Conceal(dst,offset);return false;}
                started=true;int slot=head&(Capacity-1);head=(head+1)&65535;
                var p=slots[slot];if(p==null){Conceal(dst,offset);return false;}
                Unpack(p,dst,offset);
                if(recover){for(int i=0;i<48;i++)dst[offset+i]*=(i+1)/48f;recover=false;}
                Array.Copy(dst,offset,history,0,Samples);lastReal=true;
                slots[slot]=null;count--;return true;
            }
            internal void Clear(){Array.Clear(slots,0,Capacity);Array.Clear(history,0,Samples);count=0;seen=started=lastReal=recover=false;}
        }
    }

    internal sealed partial class SectorGame
    {
        // Schedule 40 ms clips on the audio clock, not frame time. Prime briefly and bound egress latency.
        sealed class SpeechPlayer
        {
            internal const int Blocks=2, Chunks=4;
            internal const double PrimeSeconds=.060, AheadSeconds=.085;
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
                if(LastPacket>0&&(now-LastPacket>.24||(!queue.HasData&&now>playAt&&now-LastPacket>.07))){queue.Clear();primed=false;}
                if(!queue.Offer(packet))return false;
                if(!primed && queue.Count==1)firstAt=now;LastPacket=now;return true;
            }
            internal void Tick(Vector3 pos,float gain,double now){
                obj.transform.position=pos;
                for(int i=0;i<Chunks;i++)emitters[i].volume=gain;
                if(!queue.HasData){if(now>playAt+.12)primed=false;return;}
                if(!primed && queue.Count<3 && now-firstAt<PrimeSeconds)return;
                primed=true;if(playAt<now+.004)playAt=now+.020;
                for(int j=0;j<3 && playAt<now+AheadSeconds && queue.HasData;j++){
                    if(busy[next]>now || (queue.Count<Blocks && now-LastPacket<.035 && playAt>now+.008))break;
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
        readonly VoiceResampler speechResampler=new VoiceResampler();
        readonly float[] speechMono=new float[LanSpeech.Samples];
        float[] lanPcmShort,lanPcmLong;int lanMicRead,lanMicRem,lanMicLastPos;ushort lanVoiceSeq;
        double lanMicLastMoved,lanMicLastTick;
        internal bool LanVoiceTransmitting=>lanVoiceLive;
        internal bool LanVoiceMuted=>lanVoiceMuted;
        internal string LanVoiceStatus=>(VoiceMimicConsent?"SCP-939: имитация разрешена · ":"")+LanVoiceStatusBase;
        string LanVoiceStatusBase=>lanVoiceMuted?"Голос выключен":lanVoiceLive?(LanActive?"Передача · ":"Слышно в мире · ")+Mathf.RoundToInt(MicNoiseLevel*100)+"%":
            Time.unscaledTime<lanFaultUntil?lanVoiceFault:lanMic?(voiceAuto?"Микрофон слушает · ожидание речи":"Микрофон открыт · тихо"):
            voiceAuto?"Автоактивация · на паузе":GameKeys.Label(KeyCode.V)+" · говорить";
        internal bool LanVoiceHears(int peerId)=>lanSpeakers.TryGetValue(peerId,out var p) && AudioSettings.dspTime-p.LastPacket<.25;
        internal void ToggleLanVoiceMute(){
            lanVoiceMuted=!lanVoiceMuted;
            if(lanVoiceMuted)StopLanVoice();StoreVoicePrefs();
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
            if(!LanSpeech.Valid(frame)||!LanVoicePosition(senderId,out var p,out var gain))return;
            // Solo/host run their own simulation; a guest's separately simulated creatures hear only
            // actual nearby frames the relay delivered, independently of local playback volume/mute.
            if(!LanIsHost)NoiseFrame(senderId,frame);
            if(lanVoiceMuted)return;
            if(!lanSpeakers.TryGetValue(senderId,out var speaker)){
                if(lanSpeakers.Count>=16)return;
                lanSpeakers.Add(senderId,speaker=new SpeechPlayer(transform,p+Vector3.up*1.5f));
            }
            speaker.Offer(frame,AudioSettings.dspTime);
        }
        partial void TickLanVoice(){
            NoiseTestTick();Tick939Voice();if(NoiseOnly)return;
            TickNoiseEffects();
            if(!started){if(lanMic || lanMicDevice!=null || lanSpeakers.Count!=0 || lanVoiceArmed)StopLanVoice();return;}
            LoadVoicePrefs();
            bool textInput=LanTyping||lanOtherTextFocus||panel==Panel.Console||panel==Panel.Keypad||panel==Panel.Terminal;
            bool binding=panel==Panel.Settings&&bindingMenu;
            KeyCode muteKey=GameKeys.Physical(KeyCode.F8);
            if(Application.isFocused&&!voicePaused&&!binding&&(!textInput||(muteKey>=KeyCode.F2&&muteKey<=KeyCode.F12))&&GameKeys.Down(KeyCode.F8))
                ToggleLanVoiceMute();
            bool allowed=VoiceGate.CanCapture(started,Application.isFocused,lanVoiceMuted,voicePaused,!VoicePrefSafe,binding);
            bool want=VoiceGate.WantsCapture(allowed,voiceAuto,!textInput&&GameKeys.Held(KeyCode.V),!textInput&&GameKeys.Down(KeyCode.V),ref lanVoiceArmed);
            if(!want){if(lanMic||lanMicDevice!=null)EndLanMic();}
            else{
                if(!lanMic && Time.unscaledTime>=lanFaultUntil)BeginLanMic();
                if(lanMic)PumpLanMic();
            }
            double now=AudioSettings.dspTime;lanVoiceExpired.Clear();
            foreach(var pair in lanSpeakers){
                if(lanVoiceMuted || !LanVoicePosition(pair.Key,out var p,out var gain) || now-pair.Value.LastPacket>1){
                    pair.Value.Close();lanVoiceExpired.Add(pair.Key);
                }else pair.Value.Tick(p+Vector3.up*1.5f,gain,now);
            }
            foreach(int id in lanVoiceExpired)lanSpeakers.Remove(id);
        }
        partial void StopLanVoice(){
            Disable939Voice();EndLanMic();lanVoiceArmed=false;lanFaultUntil=0;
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
                int rate=Mathf.Max(48000,min);if(max>0)rate=Mathf.Min(rate,max);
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
            lanMic=null;lanMicDevice=null;lanPcmShort=lanPcmLong=null;lanVoiceLive=false;voiceMeter=-100;noiseLevel=0;voiceGate.Reset();speechResampler.Reset();Array.Clear(speechMono,0,speechMono.Length);
        }
        // The same entry point is exercised by synthetic fixtures; it does not open a device.
        void ConsumeVoiceSamples(float[] buf,int samples,int channels){
            speechResampler.Convert(buf,samples,channels,lanMic?lanMic.frequency:samples*50,speechMono,LanSpeech.Rate);
            voiceMeter=VoiceGate.Db(buf,samples,channels);
            bool emit=voiceAuto?voiceGate.Pass(voiceMeter,voiceThreshold):voiceMeter>=VoiceGate.PttFloor;
            lanVoiceLive=emit;
            if(emit){
                var packet=LanSpeech.PackMono(lanVoiceSeq++,speechMono);
                NoiseLocalPacket(packet);
                if(LanActive){bool sent=LanSendVoice(packet);if(sent&&lanMic&&VoiceMimicConsent)Capture939Voice(LanSelfId,PlayerPosition,packet);}
                else if(lanMic&&VoiceMimicConsent)Capture939Voice(0,PlayerPosition,packet);
            }else noiseLevel=0;
        }
        void PumpLanMic(){
            try{
                int pos=Microphone.GetPosition(lanMicDevice);double now=Time.realtimeSinceStartupAsDouble;
                if(pos<0){VoiceFault("Микрофон отключён");return;}
                if(pos!=lanMicLastPos){lanMicLastMoved=now;lanMicLastPos=pos;}
                if(now-lanMicLastMoved>1.5){VoiceFault("Микрофон не отвечает");return;}
                int cap=lanMic.samples,rate=lanMic.frequency,baseSize=rate/50,available=(pos-lanMicRead+cap)%cap;
                if(now-lanMicLastTick>.3 || available>baseSize*10){lanMicRead=pos;available=0;lanMicRem=0;speechResampler.Reset();voiceGate.Reset();}
                lanMicLastTick=now;
                for(int i=0;i<6;i++){
                    int rem=lanMicRem+rate%50,n=baseSize+(rem>=50?1:0);if(available<n)break;
                    var buf=n==baseSize?lanPcmShort:lanPcmLong;
                    if(!lanMic.GetData(buf,lanMicRead)){VoiceFault("Не удалось прочитать микрофон");return;}
                    ConsumeVoiceSamples(buf,n,lanMic.channels);
                    lanMicRem=rem%50;lanMicRead=(lanMicRead+n)%cap;available-=n;
                }
            }catch(Exception){VoiceFault("Микрофон недоступен");}
        }
    }
}
