using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string TimeProof="Console time: ";
        IEnumerator VerifyPermanentTwilight()
        {
            if(!SaveDisk.TestMode||started||LegacyDayCycle){Check(false,"Twilight: production path required");yield break;}
            string before=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Twilight-"+Guid.NewGuid().ToString("N"));
            try {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;
                if(!OpenWildFixture(1,781433)){Check(false,"Twilight: world startup");yield break;}
                landscapeRun=true; weatherOverride=1; UpdateAmbience();
                Check(Mathf.Abs(LightingDayFraction()-TwilightFraction)<.00001f&&!Night&&!relayDown&&UrbanLampTime&&TwilightSurfaceThreats,"Twilight: powered world, street lamps, surface threats");
                int shifts=state.shifts;float pinnedTime=clock;Vector3 direction=sun.transform.forward;
                foreach(float request in new[]{0f,115f,390f,559f,float.NaN}){clock=request;AdvanceShiftClock(100000f);UpdateAmbience();}
                Check(clock==pinnedTime&&state.shifts==shifts&&sun.transform.forward==direction&&!relayDown,"Twilight: time remains fixed after seeks and 100000-second updates");
                Check(ClockLabel()=="СУМЕРКИ"&&TimeCommand(new[]{"time","00:00"}).Contains("отключено")&&clock==pinnedTime,"Twilight: HUD and console have no time-of-day control");
                Check(TimeCommand(new[]{"time","noon"}).Contains("отключено")&&TimeCommand(new[]{"time","night"}).Contains("отключено"),"Twilight: legacy console aliases disabled");
                Check(Mathf.Abs(LightingDayFraction()-TwilightFraction)<.00001f&&sun.transform.forward==direction,"Twilight: fixed solar orientation");
                var moon=Array.Find(s17Lighting.GetComponentsInChildren<Light>(true),l=>l.name.IndexOf("moonlight",StringComparison.OrdinalIgnoreCase)>=0);
                Check(moon&&moon.enabled&&Vector3.Dot(moon.transform.forward,RustMorningLight.MoonRotation(RustMorningLight.MoonReferenceTime)*Vector3.forward)>.99999f,"Twilight: ordinary moon remains above horizon next to the fixed shattered moon");
                Check(!lanGuestWorld&&state.shifts==shifts,"Twilight: solo shift counter is frozen");
                weatherOverride=-1;
                Vector3 overlook=world.Base+new Vector3(110f,0f,20f);
                overlook.y=world.Height(overlook.x,overlook.z)+20f;
                world.LoadAround(overlook,true);Physics.SyncTransforms();Teleport(overlook,90f);
                pitch=-12f;eye.transform.localRotation=Quaternion.Euler(pitch,0f,0f);
                UpdateAmbience();for(int i=0;i<120;i++)yield return null;
                string folder=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Twilight");
                Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"Twilight.png"));
                for(int i=0;i<10;i++)yield return null;
                Check(clock==pinnedTime&&!relayDown,"Twilight: rendered session remains powered and fixed");
            } finally{
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=before;
            }
        }
        IEnumerator VerifyTimeConsole()
        {
            if(!SaveDisk.TestMode||started){Check(false,TimeProof+"requires a disposable world");yield break;}
            string before=SaveDisk.SlotTestDirectory;
            bool oldRun=landscapeRun;
            bool oldCreative=creativeMode;
            LanSession remote=null;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Time-"+Guid.NewGuid().ToString("N"));
            const int seed=781433;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;
                if(!OpenWildFixture(1,seed)){Check(false,TimeProof+"failed to open disposable V5 world");yield break;}
                landscapeRun=true;Open(Panel.Console);
                state.shifts=6;
                // Exercise the actual authority/relay entry point without waiting forty minutes.
                // Dawn/dusk fractions remain legacy-authored to preserve the art and event schedule.
                float fixtureClock=clock;bool fixtureNight=lastNight,fixtureRelay=relayDown;
                clock=WorldDayClock.Dawn;lastNight=relayDown=Night;
                AdvanceShiftClock(1199.99f);
                Check(!Night&&!lastNight&&state.shifts==6,TimeProof+"day lasts the full twenty active real minutes");
                AdvanceShiftClock(.02f);
                Check(Night&&lastNight&&relayDown&&state.shifts==6,TimeProof+"night begins at twenty minutes without an early calendar increment");
                AdvanceShiftClock(1199.98f);
                Check(Night&&state.shifts==7,TimeProof+"night lasts twenty minutes, counting exactly one real midnight");
                AdvanceShiftClock(.02f);
                Check(!Night&&!lastNight&&!relayDown&&Mathf.Abs(clock-WorldDayClock.Dawn)<.01f&&state.shifts==7,
                    TimeProof+"a full forty-minute cycle returns to dawn and restores the relay");
                clock=fixtureClock;state.shifts=6;lastNight=fixtureNight;relayDown=fixtureRelay;UpdateAmbience();
                string Enter(string cmd)
                {
                    consoleInput=cmd;SubmitConsoleCommand();
                    return consoleResult;
                }
                bool TimeAt(string label)=>ClockLabel()==label;
                var moon=Array.Find(s17Lighting.GetComponentsInChildren<Light>(true),l=>l.name.IndexOf("moonlight",StringComparison.OrdinalIgnoreCase)>=0);
                Check(moon,TimeProof+"live sun and moon exist in actual world");
                int frame=Time.frameCount+150;float oldClock=clock;string prior=lastCommand;
                bool completion=ConsoleCompleted("ti","time",ref frame);
                Check(completion&&clock==oldClock&&lastCommand==prior,TimeProof+"Tab completes time without changing world until Enter");
                creativeMode=false;
                string query=Enter("time");
                Check(query.Contains(ClockLabel())&&clock==oldClock&&state.shifts==6,
                    TimeProof+"query shows current HH:MM and is read-only");
                string blocked=Enter("time 19:55");
                Check(clock==oldClock&&state.shifts==6&&blocked!=query,TimeProof+"ordinary survival cannot change the clock");
                Enter("creative on");
                bool presetTab=ConsoleCompleted("time 07","time 07:14",ref frame);
                Check(presetTab&&clock==oldClock,TimeProof+"Tab offers morning HH:MM and does not execute it");
                string[] times={"00:00","07:14","12:00","19:55","23:59"};
                bool timesGood=true,shiftGood=true,dayLit=false,nightLit=false;
                foreach(string t in times)
                {
                    string result=Enter("time "+t);
                    bool matched=TimeAt(t)&&result.Contains(t)&&lastCommand=="time "+t&&consoleInput=="";
                    timesGood &= matched;shiftGood &= state.shifts==6&&lastNight==Night;
                    if(t=="12:00")dayLit=sun.enabled&&sun.intensity>10000&&moon&&!moon.enabled;
                    if(t=="19:55")nightLit=sun.intensity<.001f&&SkyOnlyMoon(moon);
                    Debug.Log(TimeProof+"Enter time "+t+" -> HUD "+ClockLabel()+", clock="+clock+", result="+result);
                }
                Check(timesGood,TimeProof+"all five edge/reference times set exact HUD values using the real Enter handler");
                Check(shiftGood,TimeProof+"time jumps, including backward and 23:59, do not advance shifts or queue a night event");
                Check(dayLit&&nightLit,TimeProof+"noon and night lighting switch immediately while console stays open");
                Enter("time 23:59");
                bool correctlyNight=Night&&relayDown&&lastNight;
                AdvanceShiftClock(2.4f);UpdateAmbience();
                Check(correctlyNight&&Night&&lastNight&&relayDown&&state.shifts==7&&TimeAt("00:00"),
                    TimeProof+"natural midnight advances one shift without restoring the relay or replaying dusk");
                Enter("time 03:49");
                clock=ShiftLength*RustMorningLight.SunriseFraction-.01f;
                AdvanceShiftClock(.12f);UpdateAmbience();
                Check(!Night&&!lastNight&&!relayDown&&state.shifts==7,TimeProof+"dawn restores the normal daytime phase and relay without advancing a second shift");
                state.shifts=6;
                Enter("time 23:59");Enter("time 00:00");Enter("time 00:01");
                Check(Night&&lastNight&&relayDown&&TimeAt("00:01")&&state.shifts==6,
                    TimeProof+"creative seeks across midnight remain in the same night phase and do not replay events");
                Enter("time 07:14");
                Check(TimeAt("07:14")&&Mathf.Abs(Mathf.Asin(-sun.transform.forward.y)*Mathf.Rad2Deg-14)<1.1f&&state.shifts==6,
                    TimeProof+"backward change restores the 07:14 solar angle without wrapping the shift");
                string[] bad={"24:00","12:60","-1:00","7:4","midnoon","1234","12:00 extra","12:00:00","12:xx","00:000"};
                oldClock=clock;bool oldNight=lastNight,oldRelay=relayDown;
                bool invalid=true;
                foreach(string t in bad)
                {
                    string result=Enter("time "+t);
                    invalid &= clock==oldClock&&lastNight==oldNight&&relayDown==oldRelay&&state.shifts==6&&result.Length>0;
                }
                Check(invalid,TimeProof+"invalid/out-of-range/trailing forms rejected with no clock or world mutation");
                bool preset=Enter("time morning").Contains("07:14")&&TimeAt("07:14")&&Enter("time noon").Contains("12:00")&&TimeAt("12:00")&&Enter("time night").Contains("00:00")&&TimeAt("00:00");
                Check(preset&&Enter("\u0432\u0440\u0435\u043c\u044f").Contains("00:00")&&state.shifts==6,TimeProof+"morning/noon/night shortcuts and Russian time query work");
                Check(Enter("help").IndexOf("time",StringComparison.OrdinalIgnoreCase)>=0,TimeProof+"help exposes the user-facing command");
                Enter("time 19:55");float checkpointClock=clock;
                bool saved=WriteCurrentCheckpoint();
                bool reopened=saved&&SelectFixtureWorld(1);
                Check(reopened&&state.shifts==6&&state.seed==seed&&world.WorldLayoutVersion==5&&Mathf.Abs(clock-checkpointClock)<.01f,
                      TimeProof+"normal checkpoint/reopen preserves legacy clock coordinates, shift count and seed");
                if(!reopened)yield break;

                // Real loopback peer receives the authoritatively changed host's clock.
                int port=TestFreeLanPort();
                bool hosted=LanHost(port);
                Check(hosted,TimeProof+"host starts isolated LAN");if(!hosted)yield break;
                remote=new LanSession();
                bool joined=remote.Join("127.0.0.1",port);
                IEnumerator Wait(Func<bool> done,float seconds=12f)
                {
                    float until=Time.realtimeSinceStartup+seconds;
                    while(Time.realtimeSinceStartup<until)
                    {
                        remote?.Tick();if(done())yield break;yield return null;
                    }
                }
                yield return Wait(()=>remote.Active&&remote.World!=null&&LanRoster.Count==2);
                Check(joined&&remote.Active&&remote.World!=null&&LanRoster.Count==2,TimeProof+"real loopback client joins actual host");
                if(!remote.Active||remote.World==null)yield break;
                Open(Panel.Console);Enter("creative on");Enter("time 19:55");
                Check(Mathf.Abs(lan.World.Clock-clock)<.002f,TimeProof+"actual host updates authoritative snapshot synchronously");
                yield return Wait(()=>Mathf.Abs(remote.World.Clock-clock)<.002f);
                Check(TimeAt("19:55")&&Mathf.Abs(remote.World.Clock-clock)<.002f&&remote.World.Shifts==6,
                    TimeProof+"host change delivered to real joined client with unchanged shift counter");
                var start=world.Base;
                remote.Dispose();remote=null;LanStop();BackToTitle();

                // Swap directions: actual game joins a test host, so the real guest console
                // code must reject its own time mutation even with creative enabled.
                port=TestFreeLanPort();remote=new LanSession();
                var networkWorld=new LanWorldData{Seed=seed,Map=1,Terrain=4,Shop=1,Bridge=1,Urban=4,Layout=5,
                    Clock=ShiftLength*(12f/24f),Shifts=3,Start=start};
                var server=remote.Host(networkWorld,5,port,true);
                var connecting=server&&LanJoin("127.0.0.1",port);
                yield return Wait(()=>started&&LanActive&&lanGuestWorld,20f);
                Check(connecting&&started&&LanActive&&lanGuestWorld,TimeProof+"actual game is a real guest of loopback host");
                if(!started||!LanActive||!lanGuestWorld)yield break;
                Open(Panel.Console);Enter("creative on");float authoritative=networkWorld.Clock;
                string guestDenied=Enter("time 07:14");
                Check(Mathf.Abs(clock-authoritative)<.002f&&Mathf.Abs(networkWorld.Clock-authoritative)<.002f&&state.shifts==3&&
                    !string.IsNullOrEmpty(guestDenied)&&Enter("time").Contains(ClockLabel()),TimeProof+"guest creative cannot change its own or host authoritative time");
                networkWorld.Clock=ShiftLength*((19*60+55)/1440f);
                yield return Wait(()=>Mathf.Abs(clock-networkWorld.Clock)<.002f);
                UpdateAmbience();
                Check(Mathf.Abs(clock-networkWorld.Clock)<.002f&&state.shifts==3&&lastNight&&relayDown&&sun.intensity<.001f&&moon&&moon.enabled,
                    TimeProof+"guest follows host time, phase and moonlight without replaying a night event");
                networkWorld.Clock=ShiftLength*.5f;
                yield return Wait(()=>Mathf.Abs(clock-networkWorld.Clock)<.002f);UpdateAmbience();
                Check(Mathf.Abs(clock-networkWorld.Clock)<.002f&&state.shifts==3&&!lastNight&&!relayDown&&sun.intensity>10000&&moon&&!moon.enabled,
                    TimeProof+"backward host seek restores guest daylight and normal relay without shift change");
            }
            finally
            {
                remote?.Dispose();if(lan!=null)LanStop();if(started)BackToTitle();
                creativeMode=oldCreative;landscapeRun=oldRun;SaveDisk.SlotTestDirectory=before;
            }
        }
    }
}
