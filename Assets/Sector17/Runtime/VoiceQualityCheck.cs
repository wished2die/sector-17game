using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string QualityTag="Voice quality: ";
        static float[] QualityTone(int rate,double hz,double peak,double second=0){
            int n=rate/50;var pcm=new float[n*2];
            for(int i=0;i<n;i++){double t=(i+.5)/rate;float v=(float)(peak*Math.Sin(2*Math.PI*hz*t)+.06*Math.Sin(2*Math.PI*second*t));pcm[2*i]=pcm[2*i+1]=v;}
            return pcm;
        }
        // Fit sine/cosine, not just RMS. Energy mirrored to a wrong pitch or masked by noise will fail.
        static double QualityToneSnr(float[] decoded,double hz,out double amplitude){
            double re=0,im=0,energy=0;int n=decoded.Length;
            for(int i=0;i<n;i++){double a=2*Math.PI*hz*i/LanSpeech.Rate,v=decoded[i];re+=v*Math.Cos(a);im+=v*Math.Sin(a);energy+=v*v;}
            re*=2.0/n;im*=2.0/n;amplitude=Math.Sqrt(re*re+im*im);
            double harmonic=n*.5*amplitude*amplitude;
            return 10*Math.Log10(Math.Max(harmonic,1e-14)/Math.Max(energy-harmonic,1e-14));
        }

        void VerifyWidebandAudio(){
            int n=LanSpeech.Samples,rate=LanSpeech.Rate;const int input=48000;
            var dest=new float[n];var mono=new float[n];var rs=new VoiceResampler();var log=new System.Text.StringBuilder();
            bool all=true;
            foreach(int hz in new[]{400,4000,6000,8000,9600,10000}){
                var src=QualityTone(input,hz,.35);rs.Reset();
                for(int j=0;j<3;j++)rs.Convert(src,src.Length/2,2,input,mono,rate);
                var frame=LanSpeech.Packet(17,mono,n,1);
                bool ok=LanSpeech.Unpack(frame,dest);
                var snr=QualityToneSnr(dest,hz,out var amp);
                all&=ok&&snr>=26&&amp>=.19&&amp<=.42;
                log.AppendFormat(System.Globalization.CultureInfo.InvariantCulture," {0}Hz:{1:F1}dB/{2:F3}",hz,snr,amp);
            }
            Debug.Log(QualityTag+"decoded in-band SNR/peak:"+log);
            Check(all,QualityTag+"actual 48 kHz stereo input survives conversion, wire packing and decoding up to 10 kHz at the correct pitch");
            Check(VoiceResampler.Check(),QualityTag+"production anti-alias filter handles 44.1/48/96 kHz, rejects folded frequencies and retains level across frame boundaries");
            double signal=0,error=0;var model=new float[n];bool valid=true;
            foreach(double scale in new[]{.009,.12,.66}){
                for(int i=0;i<n;i++){
                    double t=i/(double)rate;
                    model[i]=(float)(scale*(.54*Math.Sin(2*Math.PI*250*t)+.21*Math.Sin(2*Math.PI*1250*t)+.13*Math.Sin(2*Math.PI*3600*t)+
                        .07*Math.Sin(2*Math.PI*6150*t)+.05*Math.Sin(2*Math.PI*9300*t)));
                }
                valid&=LanSpeech.Unpack(LanSpeech.Packet(19,model,n,1),dest);signal=error=0;
                for(int i=0;i<n;i++){signal+=model[i]*model[i];double e=dest[i]-model[i];error+=e*e;}
                double db=10*Math.Log10(signal/Math.Max(1e-14,error));
                Debug.Log(QualityTag+"mixed speech-band SNR at peak "+scale+": "+db.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+" dB");
                valid&=db>=28;
            }
            Check(valid,QualityTag+"mixed fundamental, harmonics and high consonant bands retain 28 dB or better signal-to-noise margin at three levels");
            var w=new LanSpeech.Window();var good=LanSyntheticVoiceFrame(20,true);var after=LanSyntheticVoiceFrame(23,true);
            bool primed=w.Offer(good)&&w.Read(dest,0)&&w.Offer(after);bool lost=!w.Read(dest,0);
            float first=WindowPower(dest,0,n/4),tail=WindowPower(dest,n*3/4,n/4);bool again=!w.Read(dest,0)&&WindowPower(dest,0,n)<1e-8f;
            bool resumes=w.Read(dest,0)&&WindowPower(dest,n/2,n/2)>.08f;
            Check(primed&&lost&&first>.001f&&tail<first*.18f&&again&&resumes&&!w.Offer(good),
                QualityTag+"one missing frame fades, a second stays silent; late duplicates drop and fresh speech resumes");
            int perSecond=rate/n,fanout=16,bytes=LanSpeech.Bytes;
            // Captured game packet body: opcode + sender ID + voice frame. Existing WSS also adds 5B header and 2B length.
            long peak=(5+2+1+4+bytes)*fanout*perSecond;
            Check(rate>=24000&&perSecond==50&&bytes==392&&bytes+5<=16384&&peak<=340000&&
                fanout*perSecond<1100&&(5+2+1+bytes)*perSecond<100000,
                QualityTag+"unchanged relay envelope: "+peak+" B/s worst host voice fanout, leaves headroom in existing 400000 B/s budget");
            Check(LanSpeech.Window.Capacity*n/(float)rate<=.165f&&SpeechPlayer.Blocks*n/(float)rate<=.041f&&
                SpeechPlayer.PrimeSeconds<=.061&&SpeechPlayer.AheadSeconds<=.09,
                QualityTag+"bounded local scheduling: 20 ms frames, short clips, at most 60 ms initial prime (not an internet latency claim)");
        }

        IEnumerator VerifyVehicleSpatialAudio(){
            string oldDir=SaveDisk.SlotTestDirectory;string testDir=Path.Combine(Path.GetTempPath(),"Sector17-CarSound-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=testDir;
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
                if(!OpenWildFixture(1,781433)){Check(false,QualityTag+"create temporary vehicle world");yield break;}
                var car=world.VehicleNear(world.Base,18);
                var door=car?Array.Find(car.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Vehicle):null;
                if(!door){Check(false,QualityTag+"starter vehicle and door exist");yield break;}
                var feet=door.transform.position+Vector3.ProjectOnPlane(door.transform.position-car.transform.position,Vector3.up).normalized*1.1f;
                feet.y=world.DriveGround(feet.x,feet.z)+.2f;Teleport(feet,0);EnterVehicle(door);
                var emit=car.GetComponentInChildren<VehicleSoundEmitter>(true);
                bool Spatial(AudioSource a,float radius)=>a&&a.transform.IsChildOf(car.transform)&&a.spatialBlend>.99f&&
                    Mathf.Abs(a.minDistance-(radius==VehicleSoundEmitter.RadioRadius?VehicleSoundEmitter.RadioNearRadius:VehicleSoundEmitter.NearRadius))<.01f&&Mathf.Abs(a.maxDistance-radius)<.01f&&
                    a.rolloffMode==AudioRolloffMode.Linear&&a.loop;
                Check(driving&&emit&&emit.EngineRunning&&Spatial(emit.Engine,VehicleSoundEmitter.EngineRadius)&&
                    car.GetComponentsInChildren<VehicleSoundEmitter>(true).Length==1,QualityTag+"actual starter car owns one recorded spatial engine rig with near/far attenuation");
                if(!driving||!emit)yield break;
                // The caller muted the listener. Only the shipped recording is addressed; no personal music directory is opened.
                ToggleCabinRadio();var music=emit.Music;
                if(!music){Check(false,QualityTag+"car owns an actual radio");yield break;}
                float until=Time.realtimeSinceStartup+21;
                while(music.Status==CarLocalRadio.Mode.Loading&&Time.realtimeSinceStartup<until)yield return null;
                var speaker=music.Speaker;
                Check(music.IsBundled&&music.Status==CarLocalRadio.Mode.Playing&&Spatial(speaker,VehicleSoundEmitter.RadioRadius)&&
                    speaker.clip&&speaker.clip.length>30,QualityTag+"the actual packaged recording decodes to a car-mounted, spatial looping source");
                Vector3 parked=car.transform.position;
                bool exit=ExitVehicle(true);
                if(exit){controller.enabled=false;pawn.position=parked+Vector3.forward*(VehicleSoundEmitter.EngineRadius+12);controller.enabled=true;Physics.SyncTransforms();}
                Check(exit&&!driving&&emit.EngineRunning&&emit.Engine.transform.IsChildOf(car.transform)&&speaker&&
                    speaker.transform.IsChildOf(car.transform)&&music.Status==CarLocalRadio.Mode.Playing&&
                    Vector3.Distance(speaker.transform.position,PlayerPosition)>speaker.maxDistance&&
                    Vector3.Distance(emit.Engine.transform.position,PlayerPosition)>emit.Engine.maxDistance,
                    QualityTag+"after driver exits, music and idle engine stay at the parked car, outside the far listener's audible radius");
            }finally{if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;}
        }


        IEnumerator VerifyCarSoundNetwork(){
            var host=new LanSession();var driver=new LanSession();var listener=new LanSession();int port=TestFreeLanPort();
            var spawn=new Vector3(15,9,16);var offset=new Vector3(3,0,1);
            try{
                if(!host.Host(new LanWorldData{Map=1,Seed=106,Start=spawn},5,port,true)||
                    !driver.Join("127.0.0.1",port)||!listener.Join("127.0.0.1",port)){Check(false,QualityTag+"car sound opens loopback");yield break;}
                void Pump(){host.SetPose(spawn,0,0,"0");host.Tick();driver.SetPose(spawn,0,0,"0");driver.Tick();listener.SetPose(spawn,0,0,"0");listener.Tick();}
                IEnumerator Wait(Func<bool> done){var until=Time.realtimeSinceStartup+6;do{Pump();if(done())yield break;yield return null;}while(Time.realtimeSinceStartup<until);}
                yield return Wait(()=>listener.Active&&driver.Active&&listener.Roster.Count==3);
                if(!listener.Active||!driver.Active){Check(false,QualityTag+"car sound host and two guests connect");yield break;}
                bool Has(LanSession endpoint,bool playing){foreach(var p in endpoint.Roster)if(p.Id==driver.Self){
                    var a=p.CarAudio;if(!playing)return !a.Motor&&!a.Radio;
                    return a.Motor&&a.Radio&&Mathf.Abs(a.Seconds-24f)<.55f&&(a.Offset-offset).sqrMagnitude<.1f;
                }return false;}
                driver.LocalCarAudio=LanCarAudio.Pack(true,true,offset,12f,.5f,24f);
                yield return Wait(()=>Has(host,true)&&Has(listener,true));
                Check(Has(host,true)&&Has(listener,true),QualityTag+"driver's bounded engine and bundled-song timestamp/offset cross real pose and roster to a third player");
                lan=listener;UpdateRemoteCarSounds();
                Check(remoteCarSpeakers.TryGetValue(driver.Self,out var rig)&&rig&&rig.EngineRunning&&rig.WantsMusic&&
                    rig.Engine.spatialBlend>.99f&&(rig.transform.position-(spawn+offset)).sqrMagnitude<.1f,
                    QualityTag+"the listening client creates the motor and radio at the remote vehicle, not at its own camera");
                lan=null;driver.LocalCarAudio=default;yield return Wait(()=>Has(host,false)&&Has(listener,false));
                Check(Has(host,false)&&Has(listener,false),QualityTag+"stopping the engine and radio clears both flags on host and listening peer");
                lan=listener;UpdateRemoteCarSounds();
                Check(!remoteCarSpeakers.ContainsKey(driver.Self),QualityTag+"remote stop removes the real 3D speaker");
            }finally{lan=null;ClearRemoteCarSounds();host.Dispose();driver.Dispose();listener.Dispose();}
        }

        IEnumerator VerifyVoiceQuality(){
            if(!verifying||!Application.isBatchMode||!SaveDisk.TestMode||AudioListener.volume>0){Check(false,QualityTag+"muted isolated batch mode required");yield break;}
            VerifyWidebandAudio();
            Check(LanVoiceCodecChecks(out string problem),QualityTag+"current codec and jitter compatibility: "+(problem??"sequence, bounds, distance, cleanup"));
            yield return VerifyVehicleSpatialAudio();
            yield return VerifyCarSoundNetwork();
        }
    }
}
