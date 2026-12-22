using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string CommsCheck="Comms: ";

        // Deterministic two-channel 48 kHz source, entered immediately after the device read.
        // No recording device, personal profile, external server or live chat is used.
        static float[] CommsPcm(float peak,float dc=0,bool opposite=false){
            var pcm=new float[960*2];
            for(int i=0;i<960;i++){float y=(i%48<24?peak:-peak);pcm[2*i]=dc+y;pcm[2*i+1]=dc+(opposite?-y:y);}
            return pcm;
        }
        void CommsBurst(float peak,int count=6){
            var pcm=CommsPcm(peak);for(int i=0;i<count;i++)ConsumeVoiceSamples(pcm,960,2);
        }
        void CommsTickSound(){noiseTickTime=Time.realtimeSinceStartupAsDouble-.125;TickNoiseEffects();}

        void VerifyCommsGate(){
            float loud=VoiceGate.Db(CommsPcm(.1f,.45f),960,2),soft=VoiceGate.Db(CommsPcm(.001f),960,2);
            Check(Mathf.Abs(loud+20)<.1f&&Mathf.Abs(soft+60)<.1f&&VoiceGate.Db(CommsPcm(0,.5f),960,2)<=-99&&
                VoiceGate.Db(CommsPcm(.6f,0,true),960,2)<=-99,CommsCheck+"48 kHz stereo RMS detects speech, rejects DC, silence and cancelling channels");
            var gate=new VoiceGate();bool idle=!gate.Pass(-42,-40);bool onset=gate.Pass(-38,-40);
            bool tail=true;for(int i=0;i<8;i++)tail&=gate.Pass(-43,-40);
            bool stops=!gate.Pass(-43,-40);gate.Pass(-20,-40);bool silent=!gate.Pass(-100,-40);gate.Reset();
            Check(idle&&onset&&tail&&stops&&silent&&!gate.Pass(-44,-40),CommsCheck+"threshold opens on speech; soft syllables survive 160 ms, silence and reset close it");
            bool sensitive=gate.Pass(-43,-50);gate.Reset();
            Check(sensitive&&!gate.Pass(-43,-30)&&!gate.Pass(float.NaN,-40),CommsCheck+"sensitivity changes what is admitted; invalid input is never speech");
            bool privacy=true;
            for(int mask=0;mask<64;mask++){
                bool session=(mask&1)!=0,focus=(mask&2)!=0,mute=(mask&4)!=0,pause=(mask&8)!=0,test=(mask&16)!=0,bind=(mask&32)!=0;
                privacy&=VoiceGate.CanCapture(session,focus,mute,pause,test,bind)==(mask==3);
            }
            Check(privacy,CommsCheck+"64 privacy combinations: no device at title, unfocused, muted, suspended, rebinding or in tests");
            bool armed=false,wanted=!VoiceGate.WantsCapture(true,false,true,false,ref armed);
            wanted&=VoiceGate.WantsCapture(true,false,true,true,ref armed)&&VoiceGate.WantsCapture(true,false,true,false,ref armed);
            wanted&=!VoiceGate.WantsCapture(false,false,true,false,ref armed)&&!VoiceGate.WantsCapture(true,false,true,false,ref armed);
            wanted&=VoiceGate.WantsCapture(true,true,false,false,ref armed)&&!VoiceGate.WantsCapture(false,true,false,false,ref armed);
            Check(wanted&&!armed,CommsCheck+"push-to-talk needs a fresh edge after focus loss; only permitted opted-in auto can listen without a key");
        }

        void VerifyCommsLocalHearing(){
            var original=PlayerPosition;var stage=original+Vector3.up*80;GameObject wall=null;
            var animal=world.SummonTestAnimal(WildlifeSpecies.RoeDeer,-1,original,Vector3.forward);
            var subjects=new System.Collections.Generic.List<Creature>();
            Creature Mob(string code,Vector3 at){var c=Encounter.SpawnAt(at,code);c.TestSpawn=true;subjects.Add(c);return c;}
            try{
                // Isolate only geometry. Subjects, voice callbacks, ears, walls and wildlife are production objects.
                Teleport(stage,0);var open=Mob("049-2",stage+Vector3.right*8);
                var blocked=Mob("049-2",stage+Vector3.left*8);var far=Mob("049-2",stage+Vector3.right*39);
                var shy=Mob("096",stage+Vector3.forward*3);var statue=Mob("173",stage+Vector3.back*3);
                if(animal!=null){animal.Root.position=stage+Vector3.forward*7;animal.Mood=WildlifeMood.Idle;}
                wall=new GameObject("Comms fixture wall");wall.AddComponent<BoxCollider>().size=new Vector3(.4f,6,6);
                wall.transform.position=stage+new Vector3(-4,1,0);Physics.SyncTransforms();
                NoiseBind();voiceAuto=true;voiceThreshold=-40;voiceGate.Reset();ushort before=lanVoiceSeq;
                CommsBurst(0);CommsBurst(.001f);CommsTickSound();
                Check(before==lanVoiceSeq&&!LanVoiceTransmitting&&!open.InvestigatingVoice&&!blocked.InvestigatingVoice,
                    CommsCheck+"silence and low room tone emit no packet and cannot alert a creature");
                CommsBurst(.05f);CommsTickSound();
                Check(lanVoiceSeq==(ushort)(before+6)&&open.InvestigatingVoice&&(open.LastHeardVoice-stage).sqrMagnitude<.1f&&
                    !blocked.InvestigatingVoice&&!far.InvestigatingVoice,
                    CommsCheck+"ordinary synthetic voice passes the real gate: nearby mob investigates; solid wall and distance prevent this cue");
                Check(animal!=null&&animal.Mood==WildlifeMood.Alert&&(animal.Threat-stage).sqrMagnitude<.1f,
                    CommsCheck+"a real summoned deer becomes alert at the sound location, without seeing the speaker");
                CommsBurst(.85f);CommsTickSound();
                Check(blocked.InvestigatingVoice&&blocked.LastHeardVoice.x<wall.transform.position.x&&blocked.LastHeardVoice.x>blocked.Position.x&&
                    !far.InvestigatingVoice&&!shy.InvestigatingVoice&&!statue.InvestigatingVoice,
                    CommsCheck+"a shout gives only a clue on this side of the wall; out-of-range mobs and gaze-only 096/173 are unchanged");
                Check(animal!=null&&animal.Mood==WildlifeMood.Flee&&(animal.Threat-stage).sqrMagnitude<.1f,CommsCheck+"the same deer flees from louder speech");
                var other=Mob("049-2",stage+Vector3.forward*5);noiseShouts.Clear();
                for(ushort i=1;i<=6;i++)NoiseFrame(44,NoiseCheckFrame(.9f,i));
                CollectShout(44,1,"1:1234abcd",stage,.12f,Time.realtimeSinceStartupAsDouble);HearMobVoices();
                Check(!other.InvestigatingVoice,CommsCheck+"a loud talker in another room is not audible even at identical coordinates");
            }finally{
                if(wall){wall.SetActive(false);Destroy(wall);}
                foreach(var c in subjects)if(c){Encounter.Creatures.Remove(c);c.gameObject.SetActive(false);Destroy(c.gameObject);}
                world.ClearSummonedLand();noiseFrames.Clear();noiseShouts.Clear();Teleport(original,0);
            }
        }

        IEnumerator VerifyCommsSession(){
            const string solo="solo line",publicLine="room line",privateDraft="private unfinished note";
            Open(Panel.Inventory);yield return null;
            bool opened=TryOpenSessionChat();lanDraft=" solo\r\nline ";TrySendLanDraft();
            Check(opened&&panel==Panel.Inventory&&!lanChatOpen&&lanLines.FindAll(x=>x.Local&&x.Label=="Вы · локально"&&x.Body==solo).Count==1,
                CommsCheck+"chat from solo inventory saves exactly one marked, sanitized local note and keeps the inventory open");
            yield return null;
            bool overlay=TryOpenSessionChat();lanDraft="discard";bool closed=RouteMenuEscape(true);
            Check(overlay&&closed&&!lanChatOpen&&panel==Panel.Inventory&&!lanLines.Exists(x=>x.Body=="discard"),CommsCheck+"Escape cancels the draft without closing the underlying panel");
            Open(Panel.Console);yield return null;
            bool typed=!TryOpenSessionChat();bool clicked=TryOpenSessionChat(true);CloseLanEditor();
            Check(typed&&clicked&&panel==Panel.Console,CommsCheck+"typing the chat key in the console does not steal focus; explicit chat button still works");
            Open(null);
            var host=new LanSession();var guest=new LanSession();int port=TestFreeLanPort();Creature listener=null;
            int sent=0,echo=0,wrong=0,frames=0,sender=0;string hostBody="",guestBody="";
            var spawn=PlayerPosition+Vector3.up*62;
            try{
                if(!host.Host(new LanWorldData{Map=1,Seed=31062,Start=spawn},5,port,true)||!guest.Join("127.0.0.1",port)){
                    Check(false,CommsCheck+"loopback host/guest open");yield break;
                }
                float limit=Time.realtimeSinceStartup+8;
                while((!guest.Active||guest.Roster.Count!=2)&&Time.realtimeSinceStartup<limit){host.Tick();guest.Tick();yield return null;}
                if(!guest.Active||guest.Roster.Count!=2){Check(false,CommsCheck+"loopback handshake");yield break;}
                host.Chat=(id,label,msg)=>{sent++;hostBody=msg;if(id!=guest.Self||msg==privateDraft)wrong++;};
                guest.Chat=(id,label,msg)=>{echo++;guestBody=msg;OnLanChat(id,label,msg);};
                TryOpenSessionChat(true);lanDraft=privateDraft;lan=guest;TrySendLanDraft();
                bool cancelled=!lanChatOpen&&!lanLines.Exists(x=>x.Body==privateDraft);
                TryOpenSessionChat(true);lanDraft=publicLine;TrySendLanDraft();
                Check(cancelled&&echo==0&&!lanLines.Exists(x=>x.Body==publicLine),CommsCheck+"a private draft cannot cross into a room and guest send does not fabricate a local echo");
                NoiseBind();CommsBurst(0);ushort before=lanVoiceSeq;CommsBurst(.9f,10);
                lan=host;NoiseBind();host.NoiseMeasured+=(id,b)=>{frames++;sender=id;};
                listener=Encounter.SpawnAt(spawn+Vector3.right*6,"049-2");listener.TestSpawn=true;Physics.SyncTransforms();
                limit=Time.realtimeSinceStartup+7;
                while((echo==0||frames<10||!listener.InvestigatingVoice)&&Time.realtimeSinceStartup<limit){
                    guest.SetPose(spawn,0,0,"0");guest.Tick();host.Tick();yield return null;
                }
                Check(wrong==0&&sent==1&&hostBody==publicLine&&echo==1&&guestBody==publicLine&&
                    lanLines.FindAll(x=>!x.Local&&x.Sender==guest.Self&&x.Body==publicLine).Count==1,
                    CommsCheck+"one actual chat message crosses loopback, is attributed by host and echoed once without the local note");
                Check(frames==10&&sender==guest.Self&&lanVoiceSeq==(ushort)(before+10)&&listener.InvestigatingVoice&&
                    (listener.LastHeardVoice-spawn).sqrMagnitude<1&&(listener.LastHeardVoice-PlayerPosition).sqrMagnitude>35*35,
                    CommsCheck+"host AI investigates the real remote speaker's position, not the host, after ten authenticated synthetic voice frames");
            }finally{
                lan=null;NoiseBind();host.Dispose();guest.Dispose();
                if(listener){Encounter.Creatures.Remove(listener);listener.gameObject.SetActive(false);Destroy(listener.gameObject);}
                foreach(var b in lanBodies.Values)if(b){b.SetActive(false);Destroy(b);}
                lanBodies.Clear();lanBodyLooks.Clear();ClearLanChat();
            }
        }

        IEnumerator VerifyCommsRegression(){
            if(!verifying||!Application.isBatchMode||!SaveDisk.TestMode||started||lan!=null){Check(false,CommsCheck+"isolated batch start required");yield break;}
            VerifyCommsGate();var old=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-Comms-"+Guid.NewGuid().ToString("N"));
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
                if(!OpenWildFixture(1,781433)){Check(false,CommsCheck+"create disposable expedition");yield break;}
                voiceAuto=true;TickLanVoice();
                Check(!VoicePrefSafe&&!lanMic&&lanMicDevice==null,CommsCheck+"opt-in in the test world still cannot open a hardware microphone or persist preferences");
                VerifyCommsLocalHearing();
                yield return VerifyCommsSession();
            }finally{if(started)BackToTitle();voiceAuto=false;SaveDisk.SlotTestDirectory=old;}
        }
    }
}
