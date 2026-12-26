using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        sealed class GearHistory{internal byte Kind;internal uint Id;internal NoiseWear Wear;}
        struct Shout{internal int Id,Area;internal string Space;internal float Level;internal Vector3 Ear;}
        readonly Dictionary<int,NoiseFrames> noiseFrames=new Dictionary<int,NoiseFrames>();
        readonly List<Shout> noiseShouts=new List<Shout>(5);
        readonly Dictionary<long,GearHistory> noiseGearState=new Dictionary<long,GearHistory>();
        readonly List<long> noiseDepartedGear=new List<long>(10);
        readonly Dictionary<ulong,ushort> noiseGearLedger=new Dictionary<ulong,ushort>();
        readonly Dictionary<string,NoiseWear> noiseWorldState=new Dictionary<string,NoiseWear>(StringComparer.Ordinal);
        readonly HashSet<string> noiseSeen=new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> noiseGone=new List<string>();
        readonly List<int> noiseOldTalkers=new List<int>();
        LanSession noiseSession;ExpeditionSave noiseSave;double noiseTickTime;
        float noiseLevel;bool noiseCheckStarted;
        static readonly bool NoiseOnly=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-noise-only")>=0;
        internal float MicNoiseLevel=>lanMic?noiseLevel:0;
        // A minimized single-player window may stop receiving Update/key-up events.
        // Release immediately on focus loss, pause or component shutdown; PTT needs a fresh press.
        void SuspendNoiseCapture(){lanVoiceArmed=false;noiseLevel=0;if(lanMic||lanMicDevice!=null)EndLanMic();}
        void OnApplicationPause(bool paused){voicePaused=paused;if(paused)SuspendNoiseCapture();}
        partial void HearMobVoices();
        void OnDisable(){SuspendNoiseCapture();}
        System.Collections.IEnumerator NoiseTestRun(){
            verifying=true;SaveDisk.TestMode=true;Application.runInBackground=true;
            var oldDir=SaveDisk.SlotTestDirectory;SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Noise-"+Guid.NewGuid().ToString("N"));
            Application.logMessageReceived+=CountCheckErrors;
            try{VerifyNoiseRegression();}catch(Exception e){Debug.LogError("Sector 17 noise check exception: "+e);}
            yield return VerifyNoiseWireRegression();
            Application.logMessageReceived-=CountCheckErrors;SaveDisk.SlotTestDirectory=oldDir;
            Debug.Log("Sector 17 noise check complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);
        }
        void NoiseTestTick(){if(NoiseOnly&&!noiseCheckStarted){noiseCheckStarted=true;StartCoroutine(NoiseTestRun());}}
        void NoiseBind(){
            if(ReferenceEquals(noiseSession,lan)&&ReferenceEquals(noiseSave,state))return;
            if(noiseSession!=null)noiseSession.NoiseMeasured-=NoiseFrame;
            noiseSave=state;noiseSession=lan;noiseGearState.Clear();noiseGearLedger.Clear();noiseWorldState.Clear();noiseFrames.Clear();noiseShouts.Clear();
            if(lan!=null){
                lan.NoiseMeasured+=NoiseFrame;
                // Broken scenery is inactive and no longer appears in the visitor. Seed late joiners from the saved ledger too.
                if(lan.Hosting&&state?.noiseSceneryWear!=null)foreach(var row in state.noiseSceneryWear)
                    if(row!=null&&NoiseKeys.Valid(row.key))lan.PublishNoiseDamage(row.key,NoiseSlot.Pack(row.wear));
            }
        }
        void NoiseFrame(int id,byte[] frame){
            if(!noiseFrames.TryGetValue(id,out var f)){if(noiseFrames.Count>=8)return;noiseFrames[id]=f=new NoiseFrames();}
            f.Push(frame,Time.realtimeSinceStartupAsDouble);
        }
        void NoiseLocalPacket(byte[] frame){
            noiseLevel=NoiseAcoustics.Level(frame);
            if(!LanActive)NoiseFrame(0,frame);else if(!LanIsHost)NoiseFrame(LanSelfId,frame); // The host receives its own frame through ServerVoice, exactly once.
        }
        NoiseSlot ReadNoiseGear(bool held)=>NoiseSlot.Of(CurrentNoiseGear(held),NoiseGearIdentity(held),CurrentNoiseWear(held));
        void ReceiveNoiseGear(bool held,NoiseSlot slot){
            if(!slot.Equipped||slot.Kind!=CurrentNoiseGear(held)||slot.Id!=NoiseGearIdentity(held))return;
            var was=NoiseSlot.Pack(CurrentNoiseWear(held));if(slot.Units>was)ApplyGearNoise(held,slot.Kind,slot.Fraction,slot.Units==1000);
        }
        void AdvertiseNoiseGear(LanPeer me,NoiseWitness witness){
            // Authenticated host owns wear; a guest reports only its equipped identities and initial condition.
            me.NoiseFace=NoiseSlot.Merge(me.NoiseFace,ReadNoiseGear(false));
            me.NoiseHand=NoiseSlot.Merge(me.NoiseHand,ReadNoiseGear(true));me.NoiseSight=witness;
        }
        NoiseWitness WitnessNoise(){
            NoiseWitness result=default;var ear=PlayerPosition+Vector3.up*1.45f;
            foreach(var other in LanRoster)if(other.Id!=LanSelfId&&NoiseAcoustics.SameSpace(LanLocalArea,LanLocalSpace,other.Area,other.Space)){
                var from=other.Position+Vector3.up*1.45f;
                if((from-ear).sqrMagnitude<NoiseAcoustics.Radius*NoiseAcoustics.Radius&&!NoiseAcoustics.Obstructed(from,ear))result.Allow(other.Id);
            }return result;
        }
        void CollectShout(int id,int area,string space,Vector3 position,float dt,double now){
            if(!noiseFrames.TryGetValue(id,out var f))return;
            float amount=f.Take(dt,now);if(amount<=0)return;
            noiseShouts.Add(new Shout{Id=id,Area=area,Space=space,Ear=position+Vector3.up*1.45f,Level=amount});
        }
        float AtNoiseTarget(int area,string space,Vector3 at,int owner,bool omitOwn,NoiseWitness sight){
            float max=0;bool loaded=NoiseAcoustics.SameSpace(area,space,LanLocalArea,LanLocalSpace)&&(at-PlayerPosition).sqrMagnitude<110f*110f;
            foreach(var s in noiseShouts){
                if(omitOwn&&s.Id==owner||!NoiseAcoustics.SameSpace(area,space,s.Area,s.Space))continue;
                float dist=Vector3.Distance(at,s.Ear);if(dist>=NoiseAcoustics.Radius)continue;
                // For a far-away guest's equipment query their own local geometry as a conservative fallback.
                bool wall=s.Id!=owner && (loaded||owner<0 ? NoiseAcoustics.Obstructed(s.Ear,at) : !sight.Has(s.Id));
                max=Mathf.Max(max,NoiseAcoustics.At(s.Level,dist,wall));
            }return max;
        }
        void StepNoiseGear(int id,bool held,ref NoiseSlot slot,int area,string space,Vector3 p,NoiseWitness sight,float dt){
            long position=((long)id<<1)|(held?1L:0L);
            if(!slot.Equipped){noiseGearState.Remove(position);return;}
            ulong item=((ulong)(uint)id<<32)|slot.Id;
            if(!noiseGearState.TryGetValue(position,out var hist)||hist.Id!=slot.Id||hist.Kind!=slot.Kind){
                noiseGearLedger.TryGetValue(item,out ushort saved);
                noiseGearState[position]=hist=new GearHistory{Id=slot.Id,Kind=slot.Kind,Wear=new NoiseWear{Damage=Mathf.Max(saved*.001f,slot.Fraction)}};
            }
            hist.Wear.Damage=Mathf.Max(slot.Fraction,hist.Wear.Damage);
            float level=AtNoiseTarget(area,space,p+Vector3.up*(held?1.05f:1.45f),id,!held,sight);
            NoiseAcoustics.Step(ref hist.Wear,slot.Kind,level,dt);slot.Units=NoiseSlot.Pack(hist.Wear.Damage);
            if(slot.Units>0){if(noiseGearLedger.Count>=4096&&!noiseGearLedger.ContainsKey(item))noiseGearLedger.Clear();noiseGearLedger[item]=slot.Units;}
        }
        // Slot pressure belongs only to a currently connected actor. Keep the
        // separately bounded item wear ledger so a reconnect cannot repair gear.
        static void PruneNoiseGearState(Dictionary<long,GearHistory> slots,List<long> retired,IReadOnlyList<LanPeer> roster)
        {
            retired.Clear();
            foreach(var pair in slots){
                int id=(int)(pair.Key>>1);bool live=false;
                for(int i=0;i<roster.Count&&!live;i++)live=roster[i].Id==id;
                if(!live)retired.Add(pair.Key);
            }
            foreach(long key in retired)slots.Remove(key);
            retired.Clear();
        }
        void TickNoiseEffects(){
            NoiseBind();if(!started||state==null)return;
            double now=Time.realtimeSinceStartupAsDouble;if(now-noiseTickTime<.09)return;
            float dt=Mathf.Clamp((float)(now-noiseTickTime),.02f,.2f);noiseTickTime=now;
            if(!LanActive&&Frozen){noiseFrames.Clear();noiseShouts.Clear();return;}
            LanPeer me=LanActive?LanFind(LanSelfId):null;
            if(me!=null){
                if(!LanIsHost){ReceiveNoiseGear(false,me.NoiseFace);ReceiveNoiseGear(true,me.NoiseHand);}
                AdvertiseNoiseGear(me,WitnessNoise());
            }
            if(LanActive&&!LanIsHost){
                // Local creature AI is not network-authoritative. Match its hearing to its own scene
                // without letting guests write the host's equipment or scenery damage ledger.
                noiseShouts.Clear();noiseOldTalkers.Clear();
                foreach(var p in LanRoster)CollectShout(p.Id,p.Area,p.Space,p.Position,dt,now);
                foreach(var kv in noiseFrames)if(LanFind(kv.Key)==null)noiseOldTalkers.Add(kv.Key);
                foreach(var id in noiseOldTalkers)noiseFrames.Remove(id);
                HearMobVoices();
                VisitFragileNoiseTargets((key,position,kind)=>{if(NoiseKeys.Valid(key)&&lan.NoiseWorldDamage.TryGetValue(key,out var wear)&&wear>NoiseSlot.Pack(FragileNoiseWear(key)))
                    ApplyFragileNoise(key,wear*.001f,wear==1000);});return;
            }
            noiseShouts.Clear();noiseOldTalkers.Clear();
            if(LanActive){
                foreach(var p in LanRoster)CollectShout(p.Id,p.Area,p.Space,p.Position,dt,now);
                foreach(var kv in noiseFrames)if(LanFind(kv.Key)==null)noiseOldTalkers.Add(kv.Key);
                foreach(var id in noiseOldTalkers)noiseFrames.Remove(id);
                PruneNoiseGearState(noiseGearState,noiseDepartedGear,LanRoster);
                foreach(var p in LanRoster){
                    StepNoiseGear(p.Id,false,ref p.NoiseFace,p.Area,p.Space,p.Position,p.NoiseSight,dt);
                    StepNoiseGear(p.Id,true,ref p.NoiseHand,p.Area,p.Space,p.Position,p.NoiseSight,dt);
                    if(p.Id==LanSelfId){ReceiveNoiseGear(false,p.NoiseFace);ReceiveNoiseGear(true,p.NoiseHand);}
                }
            }else{
                CollectShout(0,LanLocalArea,LanLocalSpace,PlayerPosition,dt,now);
                var face=ReadNoiseGear(false);var hand=ReadNoiseGear(true);
                StepNoiseGear(0,false,ref face,LanLocalArea,LanLocalSpace,PlayerPosition,default,dt);
                StepNoiseGear(0,true,ref hand,LanLocalArea,LanLocalSpace,PlayerPosition,default,dt);
                ReceiveNoiseGear(false,face);ReceiveNoiseGear(true,hand);
            }
            HearMobVoices();
            if(noiseShouts.Count==0&&noiseWorldState.Count==0)return;
            noiseSeen.Clear();
            VisitFragileNoiseTargets((key,at,kind)=>{
                if(!NoiseKeys.Valid(key)||kind<1||kind>3)return;noiseSeen.Add(key);
                float received=AtNoiseTarget(LanLocalArea,LanLocalSpace,at,-1,false,default);
                float stored=FragileNoiseWear(key);bool known=noiseWorldState.TryGetValue(key,out var wear);
                if(!known&&received==0&&stored<=0)return;
                wear.Damage=Mathf.Max(wear.Damage,stored);NoiseAcoustics.Step(ref wear,kind,received,dt);
                if(wear.Pressure<=0&&received<=0){noiseWorldState.Remove(key);return;}noiseWorldState[key]=wear;
                ushort units=NoiseSlot.Pack(wear.Damage);if(units>0&&LanIsHost)lan.PublishNoiseDamage(key,units);
                if(units>NoiseSlot.Pack(stored))ApplyFragileNoise(key,units*.001f,units==1000);
            });
            noiseGone.Clear();foreach(var kv in noiseWorldState)if(!noiseSeen.Contains(kv.Key))noiseGone.Add(kv.Key);
            foreach(string k in noiseGone)noiseWorldState.Remove(k);
        }
    }
}
