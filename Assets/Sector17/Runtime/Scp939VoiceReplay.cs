using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Session RAM only. No capture device, text recognition, disk, network or identity data here.
    internal sealed class Phrase939
    {
        internal const int MaxFrames=150, MinFrames=50;
        const int Frame=LanSpeech.Samples;
        readonly float[] pcm=new float[MaxFrames*Frame], scratch=new float[Frame];
        int frames, speech, quiet, lastSeq=-1, tail;
        float minLevel=1,maxLevel;
        double last=-1;
        internal double Last=>last;
        // Heuristic speech activity: reject silence, clipped/DC signal and high crossing broadband noise.
        // Not speech recognition: structured non-speech can still pass.
        internal static bool SpeechLike(float[] x,out float level)
        {
            double mean=0,e=0;int zeros=0;float peak=0;
            for(int i=0;i<Frame;i++)mean+=x[i];
            mean/=Frame;
            float prev=x[0]-(float)mean;
            for(int i=0;i<Frame;i++){float q=x[i]-(float)mean;e+=q*q;peak=Math.Max(peak,Math.Abs(q));
                if(i>0&&(q>0)!=(prev>0))zeros++;prev=q;}
            level=(float)Math.Sqrt(e/Frame);
            if(level<.012f||level>.62f||peak>.995f||zeros<1||zeros>150)return false;
            double maxCorr=0;
            // Lagged normalized energy: modest voicing or spectrum continuity, not exact pitch.
            for(int lag=32;lag<=200;lag+=8){double ab=0,aa=0,bb=0;
                for(int i=lag;i<Frame;i+=2){double a=x[i]-mean,b=x[i-lag]-mean;ab+=a*b;aa+=a*a;bb+=b*b;}
                double v=ab/Math.Sqrt(Math.Max(1e-12,aa*bb));if(v>maxCorr)maxCorr=v;}
            return maxCorr>.30;
        }
        internal float[] Finish()
        {
            float[] result=null;
            // At least 1s, meaningful voicing occupancy and modulated envelope; reject steady tones.
            if(tail>=MinFrames && speech>=tail*.66f && maxLevel-minLevel>=Math.Max(.008f,maxLevel*.18f)){
                result=new float[tail*Frame];Array.Copy(pcm,result,result.Length);
            }
            Reset();return result;
        }
        internal void Reset()
        {
            Array.Clear(pcm,0,pcm.Length);Array.Clear(scratch,0,scratch.Length);
            frames=speech=quiet=tail=0;minLevel=1;maxLevel=0;lastSeq=-1;last=-1;
        }
        internal float[] Offer(byte[] frame,double now)
        {
            if(!LanSpeech.Valid(frame))return null;
            int seq=LanSpeech.Seq(frame);
            if(lastSeq>=0){int gap=(short)(seq-lastSeq);if(gap<=0)return null;
                if(gap>3||now-last>.30)Reset();}
            last=now;lastSeq=seq;
            LanSpeech.Unpack(frame,scratch);
            bool voiced=SpeechLike(scratch,out float level);
            if(voiced||frames>0){
                if(voiced){speech++;quiet=0;minLevel=Math.Min(minLevel,level);maxLevel=Math.Max(maxLevel,level);}
                else quiet++;
                Array.Copy(scratch,0,pcm,frames*Frame,Frame);frames++;
                if(voiced)tail=frames;
            }
            Array.Clear(scratch,0,scratch.Length);
            if(quiet>=9||frames>=MaxFrames)return Finish();
            return null;
        }
    }

    internal sealed partial class SectorGame
    {
        const double Voice939Ttl=45;
        const int Voice939Limit=6;
        sealed class VoiceCandidate {internal int Id;internal Creature Actor;internal Phrase939 Phrase=new Phrase939();}
        sealed class VoiceFragment {internal int Id;internal Creature Actor;internal float[] Pcm;internal double Until;}
        sealed class VoicePlaying {internal int Id;internal AudioSource Source;internal Creature Actor;internal AudioClip Clip;internal double Until;}
        readonly List<VoiceCandidate> mimicPending=new List<VoiceCandidate>();
        readonly List<VoiceFragment> mimicFragments=new List<VoiceFragment>();
        readonly List<VoicePlaying> mimicPlaying=new List<VoicePlaying>();
        bool mimicConsent,mimicConfirm;
        int mimicShift,mimicArea,mimicSelf;
        string mimicSpace;
        bool mimicLan;
        internal bool VoiceMimicConsent=>mimicConsent&&started&&!lanVoiceMuted&&!verifying&&!VoiceAutomation;
        internal string VoiceMimicCommand(string[] args)
        {
            const string disclosure="SCP-939: короткие фразы из передаваемого голосового чата 1–3 с могут воспроизводиться рядом с существом. Только оперативная память, до 45 секунд, удаление при смене, выходе, F8 или отзыве. Никаких файлов или дополнительных отправок голоса.";
            if(args.Length==2&&args[1]=="off"){Disable939Voice();return "Имитация выключена; фразы удалены.";}
            if(args.Length==3&&args[1]=="on"&&args[2]=="agree")return Enable939Voice()?"Имитация разрешена до следующих игровых суток. F8 или mimic off — отозвать.":"Недоступно: начните экспедицию и включите голос.";
            if(args.Length==2&&args[1]=="on")return disclosure+" Для согласия: mimic on agree";
            return (VoiceMimicConsent?"Включено. ":"Выключено. ")+disclosure+" mimic on / off / status";
        }
        bool Enable939Voice()
        {
            if(!started||verifying||VoiceAutomation||lanVoiceMuted||panel==Panel.Lost||state==null)return false;
            Clear939Voice();
            mimicShift=LanActive&&!LanIsHost?lan.World.Shifts:state.shifts; mimicArea=LanLocalArea;mimicSpace=LanLocalSpace;
            mimicLan=LanActive;mimicSelf=LanSelfId;mimicConsent=true; return true;
        }
        void Disable939Voice()
        {
            if(mimicConsent)lan?.RevokeVoiceMimic();
            mimicConsent=mimicConfirm=false;Clear939Voice();
        }
        void Clear939Voice()
        {
            foreach(var c in mimicPending)c.Phrase.Reset();mimicPending.Clear();
            foreach(var f in mimicFragments)Array.Clear(f.Pcm,0,f.Pcm.Length);mimicFragments.Clear();
            for(int i=mimicPlaying.Count-1;i>=0;i--)Dispose939Clip(i);
        }
        void Revoke939Voice(int id)
        {
            for(int i=mimicPending.Count-1;i>=0;i--)if(mimicPending[i].Id==id){mimicPending[i].Phrase.Reset();mimicPending.RemoveAt(i);}
            for(int i=mimicFragments.Count-1;i>=0;i--)if(mimicFragments[i].Id==id)Remove939Fragment(i);
            for(int i=mimicPlaying.Count-1;i>=0;i--)if(mimicPlaying[i].Id==id)Dispose939Clip(i);
        }
        void Remove939Fragment(int i)
        {
            var f=mimicFragments[i];Array.Clear(f.Pcm,0,f.Pcm.Length);mimicFragments.RemoveAt(i);
        }
        void Dispose939Clip(int i)
        {
            var p=mimicPlaying[i];
            if(p.Source&&p.Source.clip==p.Clip){p.Source.Stop();p.Source.clip=null;}
            if(p.Clip)Destroy(p.Clip);mimicPlaying.RemoveAt(i);
        }
        internal void Stop939Voice(AudioSource source)
        {
            for(int i=mimicPlaying.Count-1;i>=0;i--)if(mimicPlaying[i].Source==source)Dispose939Clip(i);
        }
        bool Same939Context()=>VoiceMimicConsent&&state!=null&&panel!=Panel.Lost&&
            mimicShift==(LanActive&&!LanIsHost?lan.World.Shifts:state.shifts)&&mimicArea==LanLocalArea&&mimicSpace==LanLocalSpace&&mimicLan==LanActive&&mimicSelf==LanSelfId;
        bool SenderPresent939(int id)
        {
            if(id==(LanActive?LanSelfId:0))return true;
            return LanVoicePosition(id,out _,out _);
        }
        bool Live939(Creature c)=>c&&c.Code=="939"&&c.HitPoints>0&&!c.Minion&&c.gameObject.activeInHierarchy;
        void Tick939Voice()
        {
            if(!mimicConsent)return;
            if(!Same939Context()){Disable939Voice();return;}
            double now=Time.realtimeSinceStartupAsDouble;
            for(int i=mimicPending.Count-1;i>=0;i--){
                var c=mimicPending[i];
                if(!SenderPresent939(c.Id)||!Live939(c.Actor)){c.Phrase.Reset();mimicPending.RemoveAt(i);}
                else if(now-c.Phrase.Last>.30){Store939Fragment(c,c.Phrase.Finish(),now);mimicPending.RemoveAt(i);}
            }
            for(int i=mimicFragments.Count-1;i>=0;i--)if(now>=mimicFragments[i].Until||!Live939(mimicFragments[i].Actor)||!SenderPresent939(mimicFragments[i].Id))Remove939Fragment(i);
            for(int i=mimicPlaying.Count-1;i>=0;i--)if(now>=mimicPlaying[i].Until||!Live939(mimicPlaying[i].Actor)||!mimicPlaying[i].Source||!mimicPlaying[i].Source.isPlaying||!SenderPresent939(mimicPlaying[i].Id))Dispose939Clip(i);
        }
        void Receive939Voice(int id,byte[] frame)
        {
            if(!Same939Context()||!LanVoicePosition(id,out var p,out _))return;
            Capture939Voice(id,p,frame);
        }
        void Capture939Voice(int id,Vector3 pos,byte[] frame)
        {
            if(!Same939Context()||metroRiding||Encounter==null||!LanSpeech.Valid(frame))return;
            Creature closest=null;float best=45*45;
            foreach(var c in Encounter.Creatures){
                if(!Live939(c)||Mathf.Abs(c.Position.y-pos.y)>10)continue;
                float d=(c.Position-pos).sqrMagnitude;if(d>=best||(!Interior.Clear(c.Position,pos)&&d>=100))continue;
                best=d;closest=c;
            }
            var pending=mimicPending.Find(c=>c.Id==id);
            if(pending!=null&&pending.Actor!=closest){pending.Phrase.Reset();mimicPending.Remove(pending);pending=null;}
            if(!closest)return;
            if(pending==null){if(mimicPending.Count>=5)return;pending=new VoiceCandidate{Id=id,Actor=closest};mimicPending.Add(pending);}
            double now=Time.realtimeSinceStartupAsDouble;
            Store939Fragment(pending,pending.Phrase.Offer(frame,now),now);
        }
        void Store939Fragment(VoiceCandidate c,float[] pcm,double now)
        {
            if(pcm==null)return;
            // Rate limit and bounded memory: one fragment per source, six total.
            for(int i=mimicFragments.Count-1;i>=0;i--)if(mimicFragments[i].Id==c.Id)Remove939Fragment(i);
            if(mimicFragments.Count>=Voice939Limit)Remove939Fragment(0);
            mimicFragments.Add(new VoiceFragment{Id=c.Id,Actor=c.Actor,Pcm=pcm,Until=now+Voice939Ttl});
        }
        internal bool Play939Voice(Creature actor,AudioSource source)
        {
            if(!Same939Context()||!source||!Live939(actor))return false;
            double now=Time.realtimeSinceStartupAsDouble;
            for(int i=mimicFragments.Count-1;i>=0;i--){
                var f=mimicFragments[i];
                if(f.Actor!=actor||now>=f.Until||!SenderPresent939(f.Id))continue;
                if(mimicPlaying.Count>=4)Dispose939Clip(0);
                AudioClip a=AudioClip.Create("939 temporary voice",f.Pcm.Length,1,LanSpeech.Rate,false);
                if(!a||!a.SetData(f.Pcm,0)){if(a)Destroy(a);Remove939Fragment(i);return false;}
                source.clip=a;source.Play();mimicPlaying.Add(new VoicePlaying{Id=f.Id,Source=source,Actor=actor,Clip=a,Until=Math.Min(f.Until,now+f.Pcm.Length/(double)LanSpeech.Rate+.20)});
                Remove939Fragment(i);return true;
            }
            return false;
        }
    }
}
