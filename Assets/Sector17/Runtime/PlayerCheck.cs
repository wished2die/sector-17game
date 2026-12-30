using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool verifying;
        bool standaloneCheck;
        int checkErrors;

        // Invoked only by the standalone player's -sector17-check switch.
        IEnumerator VerifyPlayer()
        {
            standaloneCheck = true;
            verifying = true;
            SaveDisk.TestMode = true;
            Application.runInBackground = true;
            AudioListener.volume = 0;
            Application.logMessageReceived += CountCheckErrors;
            yield return null;
            yield return null;
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"-sector17-briar-only")>=0){
                yield return VerifyBriar096();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("BRIAR096_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-twilight-live-only")>=0){
                permanentTwilightCheck=true;
                yield return VerifyTwilightLiveRoute();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("TWILIGHT_LIVE_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-twilight-fps-only")>=0){
                permanentTwilightCheck=true;
                yield return VerifyTwilightFrameRate();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("TWILIGHT_PERF_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-twilight-shadows-only")>=0){
                permanentTwilightCheck=true;
                yield return VerifyTwilightShadows();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("TWILIGHT_SHADOW_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-twilight-only")>=0){
                permanentTwilightCheck=true;
                yield return VerifyPermanentTwilight();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("TWILIGHT_COMPLETE errors="+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-nightmare-only")>=0){
                yield return VerifyNightmareReveal();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Nightmare reveal checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-cover-cpu-only")>=0){
                yield return VerifyCoverCpuOnly();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("COVER_CPU_COMPLETE errors="+checkErrors+" visualChecks=SKIPPED_NULL_DEVICE");
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-fix15-survival")>=0){
                yield return VerifyFix15Survival();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("FIX15_SURVIVAL_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-continuous-extended-only")>=0){
                yield return VerifyContinuousSurvivalExtended();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Continuous survival extended checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-continuous-survival-only")>=0){yield return VerifyContinuousSurvival();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Continuous survival checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-reclamation-only")>=0){yield return VerifyReclamation();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Reclamation checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-expanded-scp-only")>=0){yield return VerifyExpandedScp();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Expanded SCP checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-freight-terminal-only")>=0){yield return VerifyFreightTerminal();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Freight terminal checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-storage-depot-only")>=0){yield return VerifyStorageDepot();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Storage depot checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-authored-rail-only")>=0){yield return VerifyAuthoredRail();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Authored rail checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-ui-release-only")>=0){yield return VerifyRustUIRelease();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Rust UI release checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-fix15-lan-local-only")>=0){
                VerifyNoiseRegression();yield return VerifyNoiseWireRegression();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("FIX15_LAN_LOCAL_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-fix15-worldslots-only")>=0){
                yield return VerifyWorldSlots();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("FIX15_WORLDSLOTS_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-world-map-integration-only")>=0){yield return VerifyRustWorldMapIntegration();Application.logMessageReceived-=CountCheckErrors;Debug.Log("World map integration checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-wilderness-masonry-only")>=0){yield return VerifyWildernessMasonryModules();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Wilderness masonry checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-wilderness-roof-only")>=0){yield return VerifyWildernessRoofModules();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Wilderness roof module checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-recorded-transit-only")>=0){yield return VerifyRecordedTransit();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Recorded transit audio checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-woodland-wind-only")>=0){yield return VerifyWoodlandWindOnly();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Woodland wind checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-compact-hud-only")>=0){yield return VerifyCompactExpeditionHUD();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Compact Expedition HUD checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-scp-interactive-b-only")>=0){
                yield return VerifyScpInteractiveB();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("SCP interactive B checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-scp-interactive-a-only")>=0){
                yield return VerifyScpInteractiveA();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("SCP interactive A checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-legacy-site-modules-only")>=0){yield return VerifyLegacySiteModules();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Legacy Site module checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-architecture-only")>=0){yield return VerifyRustArchitecture();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Rust architecture checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-rust-full-audio-only")>=0){yield return VerifyRustFullAudio();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Rust full audio checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-scp-registry-only")>=0){
                yield return VerifyScpRegistry();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("SCP registry checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-safe-roster-only")>=0){
                yield return VerifySafeRoster();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Safe SCP roster checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-scp-roster-next-only")>=0){
                yield return VerifyScpRosterNext();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("SCP roster next checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-scp-shadow-only")>=0){
                yield return VerifyScpShadowStage();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("SCP shadow checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-scp-stage5-only")>=0){
                yield return VerifyScpStage5();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("SCP stage 5 checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-roster049-only")>=0){
                yield return VerifyScpRoster049();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("SCP roster 0.49 checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-vfx-only")>=0||Array.IndexOf(args,"-sector17-fire-refinement-only")>=0){
                yield return VerifyRustVfx();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Rust VFX checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-recorded-audio-only")>=0){
                yield return VerifyRecordedAudio();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Recorded audio checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-pickup-only")>=0){
                yield return VerifyExpeditionPickup();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Expedition pickup checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-time-only")>=0){
                yield return VerifyTimeConsole();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Console time: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-rust-night-fallback")>=0){
                yield return VerifyNativeNight(false);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Rust night DX11 fallback complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-shattered-moon-only")>=0){yield return VerifyShatteredMoonSky();Application.logMessageReceived-=CountCheckErrors;Debug.Log("Shattered moon checks complete. Errors: "+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;}
            if(Array.IndexOf(args,"-sector17-night-lighting-only")>=0){
                yield return VerifyNightLighting();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Night lighting: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-solar-only")>=0){
                yield return VerifySolarShadowMotion();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Solar shadows: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-vista-only")>=0){
                yield return VerifyElevatedVista();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Elevated vista: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-bounds-only")>=0){
                yield return VerifyBoundedWorld();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Bounded world V5: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-stream-only")>=0){
                yield return VerifyDirectionalStreaming();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 directional streaming check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }

            if(Array.IndexOf(args,"-sector17-fresh-grass-only")>=0){
                yield return VerifyFreshGrass();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 fresh grass check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }

            if(Array.IndexOf(args,"-sector17-prototype-only")>=0){
                yield return VerifyPrototypeMap();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Reference map: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-viewmodels-only")>=0){
                yield return VerifyViewmodels();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("FPS viewmodels complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-fix15-assets-only")>=0){
                yield return VerifyFix15ImportedAssets();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("FIX15_ASSETS_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-fix15-body-only")>=0){
                yield return VerifyFix15SafeBody();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("FIX15_BODY_COMPLETE errors="+checkErrors);Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-hero-only")>=0){
                yield return VerifyHeroDisplay();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Hero display: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-items-only")>=0){
                yield return VerifyItemDisplay();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Item display: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-radtown-only")>=0){
                yield return VerifyRadtownSystem();
                yield return VerifyRadtownWorld();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Radtown: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-graphics-only")>=0){
                yield return VerifyFieldGraphics();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Graphics check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-containment-only")>=0){
                yield return VerifyNewContainment();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Containment + outposts: complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-branch-city-only")>=0){
                yield return VerifyBranchCities();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("V6 cities: targeted checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-district-only")>=0){
                yield return VerifyDistrict();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("District: check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-event-aggro-only")>=0){
                yield return VerifyEventContactsSafely();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 event contact check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-rt-only")>=0){
                yield return VerifyRtStandalone();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 RT teleport check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-faction-npc-only")>=0){
                yield return VerifyFactionNpcSafely();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 NPC imported roles check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-factions-only")>=0){
                yield return VerifyFactionWarSafely();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 factions check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-console-only")>=0){
                yield return VerifyConsoleStandalone();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 console check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-096-reel")>=0){
                try{Render096Reel();}
                catch(Exception e){Check(false,"096 reel: "+e);}
                Application.logMessageReceived-=CountCheckErrors;
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-096-only")>=0){
                yield return VerifyShy096();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 SCP-096 check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-quality-only")>=0){
                yield return VerifyVoiceQuality();Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 voice quality check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-comms-only")>=0){
                yield return VerifyCommsRegression();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 communications check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-looks-only")>=0){
                yield return VerifyLooks088Safely();
                yield return VerifyTrueAdamRegression(); // production intake/save/loopback roster/remote bodies
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 Looks088 check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-face-only")>=0){
                yield return VerifyTrueAdamRegression();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 True Adam check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-lab-only")>=0){
                Begin(371924,AntiMemory,newWorld:true,respawn:true);
                var parcel=world.SiteCenter(1,1);
                world.LoadAround(parcel,true);
                yield return InspectResearchBlock(parcel);
                if(OnResearchFloor){
                    ValidateReach("B1");
                    Open(Panel.Map);yield return CaptureFrame("laboratory-map");Open(null);
                    var lab=interior;
                    var labActions=lab.Structure.GetComponentsInChildren<Interaction>();
                    var labRecording=Array.Find(labActions,i=>i.Kind==ActionKind.Camera);
                    var terminal=Array.Find(labActions,i=>i.Kind==ActionKind.Station);
                    CompleteHold(labRecording);CompleteHold(terminal);Upload();Open(null);
                    var lift=Array.Find(labActions,i=>i.Kind==ActionKind.LowerLevel);
                    if(DungeonProbeAround(lift,out var landing))DungeonUse(lift,landing);
                    Check(location==Location.Wing&&lab.Structure.gameObject.activeInHierarchy&&
                        Mathf.Abs(PlayerPosition.y-parcel.y+12)<1,"atrium: use the archive lift to reach B2 beneath this site");
                    if(location==Location.Wing){
                        ValidateReach("B2");
                        var freight=Array.Find(interior.Structure.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Freight);
                        if(DungeonProbeAround(freight,out var feet))DungeonUse(freight,feet);
                        Check(location==Location.Vault&&Mathf.Abs(PlayerPosition.y-parcel.y+23)<1,"atrium: freight lift reaches B3 below the same building");
                        if(location==Location.Vault){ValidateReach("B3");Leave();}
                        Leave();
                        Check(interior==lab&&Vector3.Distance(PlayerPosition,landing)<.2f,"atrium: lift returns to the same archive landing");
                    }
                    TestLabExit();
                }
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 laboratory check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            bool onlineTestHost=Array.IndexOf(args,"-sector17-online-host-only")>=0;
            if(onlineTestHost||Array.IndexOf(args,"-sector17-online-guest-only")>=0){
                yield return VerifyOnlinePair(onlineTestHost);Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 online check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            bool lanHostTest=Array.IndexOf(args,"-sector17-lan-host-only")>=0;
            if(Array.IndexOf(args,"-sector17-freight-terminal-lan-qa")>=0){
                yield return VerifyFreightTerminalLan(lanHostTest);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Freight terminal LAN checks complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-authored-rail-lan-qa")>=0){
                yield return VerifyAuthoredRailLan(lanHostTest);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 authored rail LAN check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-storage-depot-lan-qa")>=0){
                yield return VerifyStorageDepotLan(lanHostTest);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 storage depot LAN check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-expanded-scp-lan-qa")>=0){
                yield return VerifyExpandedScpLan(lanHostTest);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 expanded SCP LAN check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-reclamation-lan-qa")>=0){
                yield return VerifyReclamationLan(lanHostTest);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 reclamation LAN check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-world-cities-lan-qa")>=0){
                yield return VerifyWorldCitiesLan(lanHostTest);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 world cities LAN check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(args,"-sector17-continuous-lan-qa")>=0){
                yield return VerifyContinuousSurvivalLan(lanHostTest);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 continuous LAN check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(lanHostTest||Array.IndexOf(args,"-sector17-lan-guest-only")>=0||Array.IndexOf(args,"-sector17-lan-only")>=0){
                if(Array.IndexOf(args,"-sector17-lan-only")>=0)yield return VerifyLanTransport();else yield return VerifyLanTwoPlayers(lanHostTest);
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 LAN check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-presence-live-only")>=0)
            {
                float until=Time.realtimeSinceStartup+9;
                while(discordPresence!=null && discordPresence.Acknowledged==0 && Time.realtimeSinceStartup<until)yield return null;
                Check(discordPresence!=null && discordPresence.Acknowledged>0,"presence: actual desktop client acknowledged the game activity");
                discordPresence?.Dispose();discordPresence=null;
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 live Discord presence check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-presence-only")>=0)
            {
                yield return VerifyDiscordPresence();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 Discord presence check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-dxr-only")>=0)
            {
                yield return VerifyDX12Launch();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 DX12 check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-mainland-only")>=0 ||
               Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-island-only")>=0)
            {
                VerifySprintRecovery();
                yield return VerifySeedIslands();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 mainland and island check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-field-only")>=0)
            {
                yield return VerifyFieldUpdate();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 field and camp check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            // Bounded optional smoke for development; the full player check exercises the same fixture.
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-fauna-only")>=0)
            {
                yield return VerifyWildlife();
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("Sector 17 fauna check complete. Errors: "+checkErrors);
                Application.Quit(checkErrors==0?0:1);yield break;
            }
            Check(panel == Panel.Main && eye.isActiveAndEnabled, "title camera");
            Check((eye.depthTextureMode & DepthTextureMode.Depth)!=0 && art.Chest.vertexCount>300 &&
                  art.Calf.vertexCount>300,"depth contour camera and anatomical profiles");
            Check(catalog.entries.Length == 140 && catalog.logs.Length == 11 && catalog.notes.Length == 11 &&
                Array.FindAll(catalog.entries, entry => entry.id == "017").Length == 1 &&
                Array.Exists(catalog.entries, entry => entry.id == "017" &&
                    !string.IsNullOrWhiteSpace(entry.title) && !string.IsNullOrWhiteSpace(entry.body)),
                "archive and notes (exactly one SCP-017 dossier added)");
            Check(Profiles.Length == 69 && Array.TrueForAll(Profiles, p =>
                Array.Exists(catalog.entries, entry => entry.id == p.code)), "specimen profiles and dossier references");
            Check(art.Soil.shader.isSupported && art.Soil.shader.name == "Sector17/Industrial", "surface shader");
            Check(Resources.Load<Shader>("Sector17/Monitor").isSupported, "visor shader");
            Check(s17Lighting != null && s17Lighting.HasPhysicalSky, "HDRP physical sky and exposure initialized");
            yield return CaptureFrame("menu");
            Open(Panel.Settings);
            yield return CaptureFrame("lighting-settings");
            if(monitor.CanTrace)
            {
                monitor.UseRays=false;
                yield return null;
                yield return new WaitForEndOfFrame();
                monitor.UseRays=true;
            }
            Open(Panel.Main);

            if (attributeIcons == null)
            {
                Debug.LogError("Sector 17 check: UI did not render. Run the player with a visible window.");
                Application.Quit(2);
                yield break;
            }
            Check(attributeIcons.Length == BranchNames.Length && Array.TrueForAll(attributeIcons, icon=>icon != null) &&
                attributeIcons[0] != attributeIcons[1] && attributeIcons[1] != attributeIcons[2] &&
                attributeIcons[0] != attributeIcons[2] && visorDial != null && talentCrest != null,
                "three distinct attribute icons, visor dial and crest");
            Check(RoleNames.Length == 5 && RoleDetails.Length == 5 && RoleInstructions.Length == 5 &&
                RoleName(AntiMemory) == "055" && RoleName(Doctor) == "049", "five numeric classes");
            StartIntake();
            int originalDefault=DefaultLook;
            var oldPreview=intakePhoto;
            Check(!started && state==null && panel==Panel.Intake && oldPreview!=null && world==null,"new-game entry opens registration before world generation");
            ChangeIntake(0,1); ChangeIntake(1,2); ChangeIntake(2,3);
            Check(previewLook==LookKey(1,2,3) && oldPreview!=intakePhoto,"changing face, skin and hair replaces the registration preview");
            Open(Panel.Main); StartIntake();
            Check(DefaultLook==originalDefault && previewLook==originalDefault,"cancel discards every unconfirmed appearance option");
            ChangeIntake(0,1); ChangeIntake(1,2); ChangeIntake(2,3);
            yield return CaptureFrame("dclass-intake");
            AcceptIntake();
            Check(DefaultLook==LookKey(1,2,3) && state.dFace==1 && state.dSkin==2 && state.dHair==3 &&
                dWorld!=null && worldLook==photoLook && worldLook==DefaultLook && armSkin==2 &&
                !eye.cullingMask.Equals(eye.cullingMask|(1<<ActorLayer)),
                "confirmed character matches world actor, first-person skin and inventory portrait; actor invisible to own camera");
            Check(panel == Panel.Dossier && ValidRole(state.role) && Time.timeScale == 0,"random class on arrival");
            for (int id = AntiMemory; id <= Doctor; id++)
            {
                state.role = id;
                yield return CaptureFrame("dossier-" + RoleName(id));
            }
            Check(NightmareEyeReady,"nightmare reference eye sprite");
            Begin(state.seed,state.role,respawn:true);
            Check(state.dFace==1 && state.dSkin==2 && state.dHair==3 && photoLook==LookKey(1,2,3),
                "respawn before first checkpoint keeps the registered appearance");
            Begin(371924, AntiMemory, newWorld: true, respawn: true);
            Check(!Frozen && state.role == AntiMemory,"return without reassigning class");
            float landingDeadline = Time.realtimeSinceStartup + 2;
            while (!controller.isGrounded && Time.realtimeSinceStartup < landingDeadline) yield return null;
            yield return new WaitForSecondsRealtime(.32f);
            Check(controller.isGrounded && !Indoor && health > 0, "spawn and terrain collision");
            yield return CaptureFrame("zone");
            yield return VerifyFpsOverlay();
            yield return VerifySprint();
            yield return VerifyConsoleKeys();
            yield return VerifyConsoleCompletion();
            Open(Panel.Console);
            consoleResult = RunCommand("mobs");
            Check(consoleResult.Contains("173") && consoleResult.Contains("049-2"),"console catalog");
            yield return CaptureFrame("console");
            RunCommand("spawn 173 21");
            RunCommand("spawn bad");
            Check(Encounter.Creatures.Count == 0,"console rejects malformed requests");
            RunCommand("spawn SCP-173 3");
            Check(Encounter.Creatures.Count == 3 && Encounter.Creatures.TrueForAll(c => c.TestSpawn && c.Code == "173"),"console surface spawn");
            RunCommand("despawn");
            Check(Encounter.Creatures.Count == 0,"console cleanup");
            Open(null);
            yield return VerifyCreativeMode();
            Check(visorFrame != null && visorFluid != null && visorWing != null && visorRibbon != null &&
                compassRose != null, "visor instruments and meter textures");
            float hpBefore = health, staminaBefore = stamina, energyBefore = energy, chargeBefore = battery;
            health = MaxHealth * .34f;
            stamina = MaxStamina * .69f;
            energy = MaxEnergy * .46f;
            battery = 47;
            infection = 30;
            noticeUntil = 0;
            yield return CaptureFrame("hud-partial");
            health = hpBefore;
            stamina = staminaBefore;
            energy = energyBefore;
            battery = chargeBefore;
            infection = 0;
            Check(heldSocket!=null && heldSocket.IsChildOf(viewArms) && viewArms.Find("Левая рука · фонарь")==null,
                "only right-hand equipment is attached; no left-hand flashlight rig");
            yield return CheckFlashlightItem();
            yield return CheckHandView();
            yield return VerifyHeldActions();
            yield return VerifyRangedWeapons();
            yield return VerifyGathering();
            yield return VerifyTierOneWorkbench();
            CheckThirteenSupplySave();
            CheckLegacyFlashlightSave();
            CheckLegacyPackMigration();
            var initialPack = (int[])state.pack.Clone();
            int previousSlot = state.activeBeltSlot;
            Check(packIcons!=null && packIcons.Length==Supplies.Id.Length && state.packBelt.Length==BeltCount,
                "hotbar available before first inventory open");
            SelectBelt(0); yield return null;
            Check(HeldSupply==0 && shownHeld==0 && heldObjects[0].activeSelf,"slot one equips a real medkit in hand");
            noticeUntil=0; yield return CaptureFrame("hotbar-medkit");
            SelectBelt(1); yield return null;
            Check(HeldSupply==1 && shownHeld==1 && !heldObjects[0].activeSelf && heldObjects[1].activeSelf,"slot two swaps medkit for battery in hand");
            yield return CaptureFrame("hotbar-battery");
            CycleBelt(1); Check(state.activeBeltSlot==2 && HeldSupply==2,"wheel selects the next actual binding");
            int oldBandages=state.pack[2]; state.pack[2]=1; UseHeldSupply();
            Check(shownHeld==-1 && HeldSupply==-1 && state.pack[2]==0 && state.activeBeltSlot==2,"consuming last unit clears held mesh but keeps slot highlight");
            state.pack[2]=oldBandages;
            SelectBelt(0); CycleBelt(-1); Check(state.activeBeltSlot==BeltCount-1,"wheel wraps at belt edge");
            SelectBelt(BeltCount); Check(state.activeBeltSlot==5,"there is no seventh shortcut");
            CycleBelt(1); Check(state.activeBeltSlot==0,"wheel wraps from sixth to first");
            SelectBelt(1);
            state.pack[6] = 2;
            ToggleInventory();
            Check(panel == Panel.Inventory && Frozen && Time.timeScale == 0, "inventory opens and pauses");
            noticeUntil = 0;
            Check(packOperative != null && packIcons != null && packIcons.Length == Supplies.Id.Length &&
                Array.TrueForAll(packIcons, tex=>tex!=null) && monitor.PackFocus, "inventory studio and world blur");
            bool aligned=state.packLayout.Length==24 && state.packBelt.Length==6 && Rows+1==5;
            for(int col=0;col<BeltCount;col++)
            {
                Rect above=PackRect(false,(Rows-1)*PackColumns+col), belt=PackRect(true,col);
                aligned &= above.x==belt.x && above.size==belt.size && Mathf.Approximately(belt.y-above.yMax,2f) && belt.yMax<=720;
            }
            Check(aligned,"four six-slot storage rows and one aligned six-slot hotbar form the entire inventory");
            yield return CaptureFrame("inventory");
            int savedBinding=state.packBelt[0];
            state.packBelt[0]=int.MaxValue; SyncPackSlots();
            Check(state.packBelt[0]==0,"damaged belt slot safely cleared");
            // Repair puts the orphaned kit in the bag, leaving belt[0] empty.
            int from=Array.IndexOf(state.packLayout,savedBinding), destination=Array.IndexOf(state.packLayout,0);
            Check(from>=0 && destination>=0 && state.packBelt[5]==0,"damaged belt never discards the stocked item");
            if(from>=0 && destination>=0)
            {
                MoveInPack(false,from,false,destination);
                Check(state.packLayout[destination]==savedBinding && state.packLayout[from]==0,"move real inventory stack");
                MoveInPack(false,destination,true,5); SelectBelt(5);
                Check(HeldSupply==0 && state.packLayout[destination]==0 && Array.IndexOf(state.packLayout,savedBinding)<0 &&
                    state.pack[0]==initialPack[0],"bag to belt moves one stack with no duplicate");
                int returnCell=from;
                MoveInPack(true,5,false,returnCell);
                Check(HeldSupply==-1 && state.packBelt[5]==0 && state.packLayout[returnCell]==savedBinding &&
                    state.packLayout[destination]==0,"belt to bag moves the stack into the exact chosen cell");
                int batteryBinding=state.packBelt[1],cells=state.pack[1];
                MoveInPack(false,returnCell,true,1);
                Check(state.packBelt[1]==savedBinding && state.packLayout[returnCell]==batteryBinding &&
                    Array.IndexOf(state.packLayout,savedBinding)<0 && Array.IndexOf(state.packBelt,batteryBinding)<0 &&
                    state.pack[0]==initialPack[0] && state.pack[1]==cells,"swapping across occupied grids conserves both unique stacks");
                MoveInPack(true,1,false,returnCell); MoveInPack(false,returnCell,true,0);
            }
            int bandages = state.pack[2];
            Check(QuickCraft(QuickRecipes[0]) && state.pack[6] == 1 && state.pack[2] == bandages + 2,
                "quick craft pays and adds result");
            Check(!QuickCraft(QuickRecipes[1]) && state.pack[6] == 1, "quick craft rejects insufficient stock");
            UseSupply(2);
            Check(state.pack[2] == bandages + 1, "inventory supply use consumes one");
            Array.Clear(state.pack,0,state.pack.Length);
            ToggleInventory();
            ToggleInventory();
            Check(panel == Panel.Inventory && HeldSupply==-1 && state.activeBeltSlot>=0 && state.activeBeltSlot<BeltCount,
                "empty inventory keeps a safe highlighted slot and empty hand");
            Array.Copy(initialPack, state.pack, initialPack.Length);
            health = hpBefore;
            Array.Clear(trauma,0,trauma.Length);
            SelectBelt(previousSlot);
            noticeUntil = 0;
            ToggleInventory();
            Check(panel == null && !Frozen && Time.timeScale == 1,"inventory closes and resumes");
            CheckCare();
            Open(Panel.Vitals);
            yield return CaptureFrame("vitals");
            Open(Panel.Workbench);
            yield return CaptureFrame("bench");
            Open(null);
            Open(Panel.Map);
            Check(surveyUI && surveyUI.IsOpen && surveyTexture && surveyPlaces.Count>0,"field map opens with terrain and survey locations");
            yield return CaptureFrame("survey-map");
            SwitchSurveyAtlas();
            Check(surveyLegacy && mapImage != null && chartMarks.Exists(s=>s.Kind==SiteKind.Laboratory) &&
                chartMarks.Exists(s=>s.Kind==SiteKind.Store) && chartMarks.Exists(s=>s.Kind==SiteKind.Factory), "survey points near spawn");
            yield return CaptureFrame("map");
            Open(null);
            ValidateSurfaces();
            ValidateReach("surface");
            var home = PlayerPosition;
            for (int i = 0; i < 12; i++)
            {
                controller.Move(Vector3.forward * .08f);
                yield return null;
            }
            Check(PlayerPosition.z > home.z + .7f, "character movement");
            var site = world.SiteCenter(1, 1);
            var approach = site + new Vector3(-14, 0, -21);
            approach.y = world.Height(approach.x, approach.z) + .3f;
            world.LoadAround(site, true);
            Physics.SyncTransforms();
            Teleport(approach, 32);
            yield return CaptureFrame("approach");
            Teleport(approach,-55);
            yield return CaptureFrame("forest");
            ToggleInventory();
            noticeUntil=0;
            yield return CaptureFrame("inventory-forest");
            ToggleInventory();
            yield return InspectResearchBlock(site);
            if (location != Location.Laboratory)
            {
                Debug.LogError("Sector 17 check: unable to enter lab.");
                Application.Quit(2);
                yield break;
            }
            yield return CaptureFrame("lab");
            Open(Panel.Map);
            Check(labPlan && Array.TrueForAll(interior.RoomFunctions,f=>!string.IsNullOrEmpty(f)) &&
                Array.Exists(interior.RoomDamage,d=>d),"B1 map reflects all rooms and damage");
            yield return CaptureFrame("laboratory-map");
            Open(null);
            var fitting = IndustrialArt.Group(generated,"Проверка снаряжения",Vector3.zero);
            for(int i=0;i<2;i++)
            {
                string code=i==0 ? "008" : "912";
                Vector3 p=PlayerPosition+new Vector3(i==0 ? -.58f : .58f,0,2.81f);
                p.y=interior.Structure.position.y;
                var testSuit=Creature.Create(art,fitting,p,code,Array.Find(Profiles,s=>s.code==code));
                testSuit.transform.rotation=Quaternion.Euler(0,i==0 ? 153 : 197,0);
            }
            yield return CaptureFrame("suits");
            fitting.gameObject.SetActive(false);
            Destroy(fitting.gameObject);
            ValidateReach("B1");
            CheckObservation();
            int originalCount = Encounter.Creatures.Count;
            RunCommand("спавн 049-2");
            Check(Encounter.Creatures.Count == originalCount+1,"console indoor spawn");
            RunCommand("убрать");
            Check(Encounter.Creatures.Count == originalCount,"console preserves native creatures");
            Open(Panel.Tablet);
            yield return CaptureFrame("tablet");
            Open(Panel.Talents);
            Check(Skills.Length == 39 && !BuyTalent(1) && BuyTalent(0) && !BuyTalent(0) && state.points == 3,
                "free skill root, prerequisites and duplicate purchase");
            Check(BuyTalent(1) && BuyTalent(2) && BuyTalent(3) && Level(Perk.Might)==2 && state.points==0,
                "attribute and both ranks of Might");
            focusSkill=3;
            yield return CaptureFrame("talents");
            noticeUntil=0;
            focusSkill=1;
            skillZoom=.65f;
            yield return CaptureFrame("talents-overview");
            skillZoom=1.65f;
            yield return CaptureFrame("talents-zoom");
            skillZoom=1;
            Open(null);
            Check(interior.Feeds.Count == 4, "camera feeds");
            var actions = interior.Structure.GetComponentsInChildren<Interaction>();
            var fault=Array.Find(actions,i=>i.Kind==ActionKind.Exhibit && i.Variant==1 && (i.Code=="155"||i.Code=="261"));
            Check(fault!=null,"one disabled research device with a readable dossier");
            var crateUse=Array.Find(actions,i=>i.Kind==ActionKind.Supply);
            if(crateUse!=null)
            {
                int slot=Supplies.Slot(crateUse.Item);
                int prior=state.pack[slot];
                Activate(crateUse);
                Check(panel==Panel.Inventory && activeHouseCrate?.slots[0]==slot+1 && state.pack[slot]==prior,
                    "B1 supply box opens without taking contents");
                yield return CaptureFrame("lab-supply");
                Open(null);
            }
            var safe=Array.Find(actions,i=>i.Code=="216");
            if(safe!=null)
            {
                Activate(safe);
                Transfer(1,true);
                Check(state.pack[1]==1 && state.storage[1]==1,"SCP-216 deposit");
                yield return CaptureFrame("safe");
                lockerSlot=1;
                Transfer(1,false);
                Check(state.pack[1]==1 && state.storage[1]==1,"SCP-216 independent compartments");
                lockerSlot=0;
                Transfer(1,false);
                Check(state.pack[1]==2 && state.storage[1]==0,"SCP-216 withdrawal");
                Open(null);
            }
            var sticker = Array.Find(actions, item => item.Kind == ActionKind.Note && item.Variant == 6);
            Check(sticker != null && Array.FindAll(actions, item => item.Kind == ActionKind.Note).Length == 8, "eight B1 notes and code");
            if (sticker != null)
            {
                Activate(sticker);
                Check(panel == Panel.Journal && journalPage == 7 && state.notes.Contains(6), "technician note");
                journalPage = 0;
                yield return CaptureFrame("journal");
                Open(null);
            }
            var recording = Array.Find(actions, item => item.Kind == ActionKind.Camera);
            var station = Array.Find(actions, item => item.Kind == ActionKind.Station);
            Check(recording != null && station != null, "devices");
            if (recording != null && station != null)
            {
                int before = state.points;
                AdvanceInteraction(recording, true, true,.2f);
                AdvanceInteraction(null,false,true,.2f);
                Check(!tapes.Contains(recording.Variant) && holding == null && interactionTime == 0,"cancel interrupted camera capture");
                CompleteHold(recording);
                CompleteHold(station);
                Check(panel==Panel.Terminal && tapes.Contains(recording.Variant) && !state.clearance[recording.Variant],
                    "terminal waits for manual review");
                yield return CaptureFrame("research-terminal");
                Upload();
                Check(state.clearance[recording.Variant] && state.points >= before + 1, "recording and clearance");
                Open(null);
                Activate(station);
                Check(panel==Panel.Terminal,"reopen research archive");
                OpenResearchFeeds();
                yield return null;
                Check(panel == Panel.Security && feedTexture != null && feedTexture.IsCreated(), "CCTV");
                yield return CaptureFrame("cctv");
                Open(null);
            }
            var archiveUse=Array.Find(actions,i=>i.Kind==ActionKind.ArchiveRecord);
            if(archiveUse!=null)
            {
                Activate(archiveUse);
                Check(panel==Panel.Terminal && protocol?.id==archiveUse.Code,"annex opens matching research file");
                Open(null);
            }
            var elevator = Array.Find(actions, item => item.Kind == ActionKind.LowerLevel);
            Check(elevator != null, "lower level access");
            if (elevator != null)
            {
                Activate(elevator);
                yield return null;
                Check(location == Location.Wing && interior.Resident173 && interior.Resident106 && interior.Creatures.Count>=2, "populated containment wing");
                yield return CaptureFrame("wing");
                ValidateReach("B2");
                var freight = Array.Find(generated.GetComponentsInChildren<Interaction>(), i => i.Kind == ActionKind.Freight);
                Check(freight != null, "freight lift");
                if (freight != null)
                {
                    Activate(freight);
                    yield return CaptureFrame("vault");
                    ValidateReach("B3");
                    var vaultActions = generated.GetComponentsInChildren<Interaction>();
                    var keypad = Array.Find(vaultActions, i => i.Kind == ActionKind.Keypad);
                    var tape = Array.Find(vaultActions, i => i.Kind == ActionKind.Note && i.Variant == 10);
                    Check(location == Location.Vault && keypad != null && tape != null, "vault devices");
                    if (keypad != null && tape != null)
                    {
                        Vector3 rayStart = interior.Entrance + new Vector3(0, 1.03f, 10.1f);
                        Check(Physics.Raycast(rayStart,Vector3.forward,4,1<<8), "vault locked");
                        Activate(keypad);
                        yield return CaptureFrame("keypad");
                        CodeKey(0); CodeKey(0); CodeKey(0); CodeKey(0); CodeKey(10);
                        Check(interior.Alarm && !Frozen && interior.DoorSeconds == 0, "wrong code sets alarm");
                        Time.timeScale = 8;
                        yield return new WaitForSeconds(8.15f);
                        Time.timeScale = 1;
                        Activate(keypad);
                        CodeKey(4); CodeKey(8); CodeKey(2); CodeKey(1); CodeKey(10);
                        yield return new WaitForSeconds(.72f);
                        Check(!interior.Alarm && interior.DoorSeconds > 0 && !Physics.Raycast(rayStart,Vector3.forward,4,1<<8),
                            "accepted code and traversable door");
                        Activate(tape);
                        Check(panel == Panel.Journal && state.notes.Contains(10), "D-617 tape collected");
                        Open(null);
                    }
                    Leave();
                    Check(location == Location.Wing, "return to B2");
                }
                foreach (var creature in interior.Creatures)
                {
                    if (creature.Profile == null) continue;
                    Teleport(creature.Home + new Vector3(0,.1f,-3.3f), 0);
                    scanUntil = Time.time + 3;
                    yield return CaptureFrame("specimen");
                    break;
                }
                Leave();
            }
            MoveTo(Location.Maze, "test/maze");
            yield return CaptureFrame("maze");
            yield return CheckMazeRoute("SCP-167");
            Leave();
            Check(location == Location.Laboratory, "return to lab");
            TestLabExit();
            Check(!Indoor && controller.enabled, "return to zone");
            var dispatchWorld=world;var dispatchState=state;var dispatchGenerated=generated;
            Dispatch();
            var saved = SaveDisk.Read(state.seed);
            Check(!Frozen && panel != Panel.Debrief && ReferenceEquals(dispatchWorld,world) && ReferenceEquals(dispatchState,state) && dispatchGenerated==generated &&
                saved != null && saved.submittedTape && saved.notes.Contains(6) &&
                saved.notes.Contains(10) && saved.clearance[recording.Variant], "submitted mission, isolated checkpoint and uninterrupted world");
            yield return CaptureFrame("checkpoint-continued");
            Open(null);
            RunCommand("creative on");
            int creativeStoneCount = state.pack[Supplies.Stone] + 3;
            RunCommand("give stone 3");
            Dispatch();
            Check(!Frozen && SaveDisk.Read(state.seed)?.submittedTape == true, "second delivery and checkpoint update");
            Check(SaveDisk.LatestSeed() == state.seed, "last checkpoint for Continue");
            testDefaultLook=0; intakeFace=intakeSkin=intakeHair=0;
            Begin(state.seed, -1);
            Check(state.dFace==1 && state.dSkin==2 && state.dHair==3 && worldLook==LookKey(1,2,3) && state.role==AntiMemory,
                "Continue reloads the three appearance choices from the checkpoint, not from intake defaults");
            Check(!creativeMode && state.pack[Supplies.Stone] == creativeStoneCount,
                "Continue resets creative without discarding granted items from the checkpoint");
            yield return CaptureFrame("continue-dossier");
            Check(state.role == AntiMemory && panel == Panel.Dossier && Time.timeScale == 0 &&
                state.submittedTape, "Continue shows dossier with saved class and progress");
            Open(null);
            Check(!Frozen && Time.timeScale == 1, "dismissing dossier resumes expedition");
            Check(Harvested("tree/0/0/start/0") && Harvested("forage/0/0/start/0") && state.pack[Supplies.Wood]>=4 &&
                !Array.Exists(generated.GetComponentsInChildren<FellableTree>(),t=>t.Key=="tree/0/0/start/0") &&
                !Array.Exists(generated.GetComponentsInChildren<Interaction>(),i=>i.Key=="forage/0/0/start/0"),
                "Continue restores chopped trees, collected stones, and wood stock without respawn");
            Check(Level(Perk.Might)==2 && state.ranks[0]==1, "skill ranks from checkpoint");
            state.skills = null;
            LoadSkills();
            Check(state.skills[0] && state.skills[1] && state.ranks[0]==1, "playtest rank migration");
            state.points=50;
            for(int index=1;index<Skills.Length;index++) if (!state.skills[index]) BuyTalent(index);
            Check(Array.TrueForAll(state.skills, learnedSkill=>learnedSkill) && Level(Perk.Economy)==2 &&
                Level(Perk.Range)==2 && Level(Perk.Parry)==1 && Array.TrueForAll(state.ranks, val=>val==5),"all nodes reachable");
            Open(Panel.Talents);
            noticeUntil=0;
            yield return CaptureFrame("talents-complete");
            Open(null);
            MoveTo(Location.Store, "test/store");
            for (int i=0;i<18;i++) yield return null;
            yield return CaptureFrame("store");
            ValidateReach("SCP-3008");
            var origin = interior.Entrance;
            var variants = new System.Collections.Generic.HashSet<int>();
            for (int x=0;x<8;x++)
            {
                for (int z=-1;z<=1;z++) variants.Add(interior.StorePlan(new Vector2Int(x,z)));
                Teleport(origin + Vector3.right*(x*WorldLayout.StoreTileSize),90);
                for (int j=0;j<7;j++) yield return null;
            }
            Check(variants.Count >= 6 && PlayerPosition.y > -116 && interior.Creatures.Count > 0, "SCP-3008 streaming across 8 halls");
            Check(Array.Exists(generated.GetComponentsInChildren<Interaction>(), i => i.Kind == ActionKind.Exit
                && Vector3.Distance(i.transform.position,PlayerPosition)<18), "store exit at 112m");
            yield return CaptureFrame("storehall");
            clock = ShiftLength * .8f;
            yield return null;
            Check(Night && relayDown, "night transition");
            yield return CaptureFrame("night");
            Leave();
            clock=ShiftLength*.35f;
            relayDown=false;
            MoveTo(Location.Factory,"test/factory");
            yield return CaptureFrame("factory");
            ValidateReach("factory");
            MoveTo(Location.Pocket,"test/pocket");
            yield return CaptureFrame("pocket");
            yield return CheckMazeRoute("SCP-106");
            Check(Array.Exists(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Exit),"SCP-106 return gate");
            Leave();
            Leave();
            Check(!Indoor && previous.Count==0,"nested return frames");
            var shapes = IndustrialArt.Group(generated, "Проверка моделей", new Vector3(0,-195,0));
            for (int i = 0; i < Profiles.Length; i++)
            {
                var profile = Profiles[i];
                Creature fixture = Creature.Create(art, shapes, Vector3.right * (i * 4), profile.code, profile);
                // The verified visual bank deliberately omits the old primitive shell and
                // uses true imported skinned meshes. Assert drawable geometry, not class name.
                bool drawable = false;
                foreach(var renderer in fixture.GetComponentsInChildren<Renderer>(true))
                {
                    if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                    Mesh mesh=null;
                    if(renderer is SkinnedMeshRenderer skinned)mesh=skinned.sharedMesh;
                    else if(renderer is MeshRenderer&&renderer.TryGetComponent<MeshFilter>(out var filter))mesh=filter.sharedMesh;
                    if(!mesh||mesh.vertexCount==0||mesh.subMeshCount==0)continue;
                    for(int sub=0;sub<mesh.subMeshCount;sub++)
                        if(mesh.GetTopology(sub)==MeshTopology.Triangles&&mesh.GetIndexCount(sub)>=3){drawable=true;break;}
                    if(drawable)break;
                }
                // A missing registered imported prefab must not silently pass by using the
                // procedural compatibility fallback. 096 and unconverted 1048-C remain valid
                // on their existing dedicated/generic visual paths.
                bool requiresImportedVisual=SCPVisualRegistry.Handles(SCPVisualRegistry.VisualCode(profile.code,profile.key));
                Check(drawable&&(!requiresImportedVisual||(fixture.RosterVisual&&fixture.RosterVisual.Valid)),profile.key);
            }
            Destroy(shapes.gameObject);
            BackToTitle();
            yield return null;
            Check(!started && panel == Panel.Main, "menu restored");
            yield return VerifySketchLayout();
            BackToTitle();
            yield return null;
            yield return VerifyDroppedItems();
            yield return VerifyRecoverableArrows();
            yield return VerifyWildCountry();
            yield return VerifyWildlife();
            yield return VerifyFieldUpdate();
            yield return VerifyWorldSlots();
            yield return VerifyBorderlessMode();
            if(monitor.CanTrace){if(started)BackToTitle();yield return VerifyNativeNight(true);}
            Application.logMessageReceived -= CountCheckErrors;
            Debug.Log("Sector 17 standalone check complete. Errors: " + checkErrors);
            Application.Quit(checkErrors == 0 ? 0 : 1);
        }

        IEnumerator CheckMazeRoute(string dimension)
        {
            bool traversable=true;
            int steps=0;
            while(steps<12)
            {
                var exit=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Exit &&
                    (i.transform.position-PlayerPosition).sqrMagnitude<15);
                if(exit!=null) break;
                var step=interior.NextExitStep(PlayerPosition);
                Vector3 start=PlayerPosition+Vector3.up*.99f;
                if(Physics.SphereCast(start,.34f,(step-PlayerPosition).normalized,out var hit,13.8f,
                    1<<8,QueryTriggerInteraction.Ignore))
                {
                    Debug.LogWarning("Path blocked by "+hit.collider.name);
                    traversable=false;
                }
                Teleport(step,0);
                steps++;
                for(int n=0;n<4;n++) yield return null;
                Physics.SyncTransforms();
            }
            Check(steps>=4 && steps<12 && traversable,dimension+" streamed path to exit, rooms "+steps);
        }

        void CheckCare()
        {
            var pack=(int[])state.pack.Clone();
            state.pack[7]=1;
            Check(!Manufacture(0,2,1,7,"serum") && state.pack[7]==1 && state.pack[2]==1,"locked recipe consumes nothing");
            state.clearance[0]=true;
            Check(Manufacture(0,2,1,7,"serum") && !Manufacture(0,2,1,7,"serum") && state.pack[3]==1,
                "crafting atomically spends supplies");
            state.clearance[0]=false;
            state.pack[2]=1;
            trauma[3]=.55f;
            trauma[1]=.19f;
            UseSupply(2);
            Check(trauma[3]==0 && trauma[1]>.18f,"treat worst trauma first");
            Array.Clear(trauma,0,trauma.Length);
            state.pack[4]=3;
            float initial=Stat(0);
            state.doses.Add(DateTime.UtcNow.Ticks-TimeSpan.FromHours(2).Ticks);
            UseSupply(4);
            UseSupply(4);
            Check(cardiacAt<0 && Stat(0)==initial*2 && state.doses.Count==2,"two-hour window and stimulant");
            float fullEnergy=MaxEnergy;
            UseSupply(4);
            infection=115;
            UseSupply(0);
            Check(cardiacAt>=0 && state.pack[0]==1 && MaxEnergy==fullEnergy*.5f,"overdose, no healing");
            UseSupply(3);
            Check(cardiacAt<0 && !Infected && state.doses.Count==0,"serum");
            adrenaline=0;
            state.pack[6]=4;
            Drink(3);
            Drink(2);
            Check(nightVision==60 && state.pack[6]==2,"SCP-294 light and drink cooldown");
            nightVision=drinkReady=0;
            stamina=MaxStamina;
            state.pack=pack;
            noticeUntil=0;
        }

        void CheckObservation()
        {
            var originalEye=eye.transform.position; eye.transform.position+=Vector3.up*32;
            Vector3 p=PlayerPosition+Vector3.up*32+Vector3.forward*(Shy096Rig.StandingHeight+.4f);

            var mannequin=Creature.Create(art,generated,p,"096",Array.Find(Profiles,s=>s.code=="096"));
            Physics.SyncTransforms();
            var previousView=eye.transform.rotation;
            ShyAim(mannequin.Face);
            Check(!mannequin.FaceVisible(this),"SCP-096 back of head");
            mannequin.transform.rotation=Quaternion.Euler(0,180,0);
            Physics.SyncTransforms();ShyAim(mannequin.Face);
            Check(mannequin.FaceVisible(this),"SCP-096 face");
            Check(CanSee(mannequin.Eyes,.8f),"SCP-173 observation");
            Blink();
            Check(!CanSee(mannequin.Eyes,.8f),"blink interrupts vision");
            blinkClock=0;
            var wall=art.Box(generated,"Проверка обзора",Vector3.Lerp(EyePosition,mannequin.Face,.58f),new Vector3(1.3f,2.25f,.2f),art.Concrete,true);
            Physics.SyncTransforms();
            Check(!CanSee(mannequin.Eyes,.8f) && !mannequin.FaceVisible(this),"wall blocks vision");
            Check(!mannequin.Watching(this),"wall blocks enemy gaze");
            wall.SetActive(false);
            mannequin.gameObject.SetActive(false);
            Destroy(wall);
            Destroy(mannequin.gameObject);
            eye.transform.SetPositionAndRotation(originalEye,previousView);
            CheckRoles();
        }

        void CheckRoles()
        {
            int role = state.role;
            float stored = energy, rotation = yaw;
            var saved = PlayerPosition;
            var start = saved + Vector3.up * 50;
            var floor = art.Box(generated,"Test floor",start - Vector3.up * .1f,new Vector3(14,.2f,14),art.Concrete,true);
            Teleport(start + Vector3.up * .03f,0);
            state.role = AntiMemory;
            energy = 199;
            ActivateRole();
            Check(state.roleCooldown == 0 && energy == 199,"055 insufficient energy");
            energy = MaxEnergy;
            ActivateRole();
            Check(Erasing && state.roleCooldown == 300 && energy == MaxEnergy - 200,"055 cost and cooldown");
            var observer = Creature.Create(art,generated,start + Vector3.forward * 3,"049-2");
            Physics.SyncTransforms();
            observer.Stun = 5;
            for (int i=0;i<39;i++) observer.Tick(this,interior,false,.05f);
            Check(!observer.Forgotten,"055 retains pursuit before two seconds");
            observer.Tick(this,interior,false,.06f);
            Check(observer.Forgotten,"055 forgets after two seconds");
            observer.transform.rotation = Quaternion.Euler(0,180,0);
            observer.Tick(this,interior,false,.05f);
            Check(!observer.Forgotten,"055 reacquires on sight");
            observer.gameObject.SetActive(false);
            Destroy(observer.gameObject);
            eraseLeft = state.roleCooldown = 0;
            state.role = Statue;
            var ally = Creature.Create(art,generated,start + Vector3.forward * 1.5f,"131");
            interior.Creatures.Add(ally);
            ally.transform.rotation = Quaternion.Euler(0,180,0);
            Physics.SyncTransforms();
            ActivateRole();
            Check(state.roleCooldown == 0 && ally.Watching(this),"173 ally blocks dash");
            ally.transform.rotation = Quaternion.identity;
            ActivateRole();
            Check(state.roleCooldown == 50 && PlayerPosition.z > start.z + 4,"173 unseen dash");
            Teleport(start + Vector3.up * .03f,0);
            state.roleCooldown = 0;
            state.role = Doctor;
            ally.HitPoints = 0;
            ally.Tick(this,interior,false,.02f);
            ActivateRole();
            Check(ally.HitPoints > 0 && state.roleCooldown == 420,"049 stabilization");
            interior.Creatures.Remove(ally);
            ally.gameObject.SetActive(false);
            Destroy(ally.gameObject);
            state.roleCooldown = 0;
            var corpse = Creature.Create(art,generated,start + Vector3.forward * 1.25f,"243");
            interior.Creatures.Add(corpse);
            corpse.HitPoints = 0;
            corpse.Tick(this,interior,false,.02f);
            ActivateRole();
            var helper = interior.Creatures[interior.Creatures.Count - 1];
            Check(helper.Minion && state.roleCooldown == 420,"049 raises fallen enemy");
            interior.Creatures.Remove(corpse);
            var victim = Creature.Create(art,generated,start + Vector3.forward * 2.4f,"049-2");
            interior.Creatures.Add(victim);
            float hp = victim.HitPoints;
            helper.Tick(this,interior,false,.02f);
            Check(victim.HitPoints == hp - 7,"049 minion attacks enemy");
            helper.Tick(this,interior,false,30);
            Check(!helper.Minion,"049 minion expires");
            interior.Creatures.Remove(helper);
            interior.Creatures.Remove(victim);
            victim.gameObject.SetActive(false);
            Destroy(victim.gameObject);
            state.roleCooldown = 0;
            state.role = Phase;
            var partition = art.Box(generated,"Test wall",start + new Vector3(0,1,1),new Vector3(4,2,.2f),art.Concrete,true);
            Physics.SyncTransforms();
            ActivateRole();
            Check(state.roleCooldown == 600 && PlayerPosition.z > start.z + 1.4f,"106 phase step");
            partition.SetActive(false);
            Destroy(partition);
            state.roleCooldown = 0;
            state.role = Rage;
            var enemy = Creature.Create(art,generated,start + Vector3.forward * 5,"049-2");
            enemy.transform.rotation = Quaternion.Euler(0,180,0);
            enemy.Stun = 5;
            for (int i=0;i<61;i++) enemy.Tick(this,interior,false,.05f);
            Check(rageTarget == enemy && state.roleCooldown == 60,"096 sustained gaze");
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
            rageTarget = null;
            state.roleCooldown = rageLeft = 0;
            state.role = role;
            energy = stored;
            Teleport(saved,rotation);
            Destroy(floor);
        }

        void CompleteHold(Interaction item)
        {
            for(int i=0;i<200;i++)
            {
                AdvanceInteraction(item,i==0,true,.05f);
                if(holding==null) return;
            }
            Check(false,"hold "+item.Label);
        }

        void ValidateSurfaces()
        {
            bool continuous=true;
            for (int i=0;i<9;i++)
            {
                float z=1.77f+i*4.77f;
                if(!Physics.Raycast(new Vector3(47.99f,18,z),Vector3.down,out var left,40) ||
                   !Physics.Raycast(new Vector3(48.01f,18,z),Vector3.down,out var right,40) ||
                    Mathf.Abs(left.point.y-right.point.y)>.16f) continuous=false;
            }
            Check(continuous,"loaded terrain seam");
        }

        void ValidateReach(string region)
        {
            Physics.SyncTransforms();
            int failed=0;
            var candidates=(Indoor?interior.Structure:generated).GetComponentsInChildren<Interaction>();
            foreach(var item in candidates)
            {
                if(Reachable(item)) continue;
                failed++;
                Debug.LogWarning("No interaction ray for "+item.Label+" "+item.Key);
            }
            Check(failed==0 && candidates.Length>0,region+" use rays "+(candidates.Length-failed)+"/"+candidates.Length);
        }

        bool Reachable(Interaction item)
        {
            Vector3 p=item.transform.position;
            for(float radius=1.12f;radius<3.4f;radius+=.71f)
            for(int n=0;n<16;n++)
            {
                Vector3 point=p+Quaternion.Euler(0,n*22.5f,0)*Vector3.forward*radius;
                point.y=Indoor?interior.Structure.position.y:world.Height(point.x,point.z);
                // Cameras hang 2.22 m above the floor, higher than half a storey.
                if(OnResearchFloor)point.y+=Interior.DeckRise*interior.Storey(p-Vector3.up*1.35f);
                if (!Physics.Raycast(point+Vector3.up*.29f,Vector3.down,out var floor,.76f,~(1<<HoldLayer),QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckCapsule(floor.point+Vector3.up*.38f,floor.point+Vector3.up*1.48f,.31f,1<<8,QueryTriggerInteraction.Ignore)) continue;
                Vector3 origin=floor.point + Vector3.up*1.58f;
                if (Physics.Raycast(origin,p-origin,out var hit,3.55f,(1<<HoldLayer)|(1<<8),QueryTriggerInteraction.Collide) &&
                    hit.collider.GetComponent<Interaction>()==item) return true;
            }
            return false;
        }

        IEnumerator CheckFlashlightItem()
        {
            int lamp=Supplies.Flashlight, last=BeltCount-1, prev=state.activeBeltSlot;
            int[] originalBelt=(int[])state.packBelt.Clone();
            int[] originalStorage=state.storage;
            float oldCharge=battery; int oldCells=state.pack[1];
            int pos=Array.IndexOf(state.packLayout,lamp+1);
            Check(state.pack[lamp]==1 && pos>=0 && Array.IndexOf(state.packBelt,lamp+1)<0 &&
                  packIcons[lamp]!=null && flash==null && !flashOn,"starter flashlight is an unbound backpack item with icon; no built-in spotlight");
            ToggleFlashlight(); TickFlashlight(2);
            Check(!flashOn && flash==null && battery==oldCharge,"F cannot illuminate or drain the battery with another item in hand");
            if(pos<0) yield break;
            ToggleInventory(); MoveInPack(false,pos,true,last); ToggleInventory();
            SelectBelt(last); yield return null;
            Check(shownHeld==lamp && heldObjects[lamp].activeInHierarchy && heldObjects[lamp].transform.IsChildOf(heldSocket) &&
                  flash!=null && flash.transform.IsChildOf(heldObjects[lamp].transform) && !flash.enabled,
                  "dragging flashlight to hotbar equips the real right-hand prop and its own unlit lamp");
            ToggleFlashlight(); UpdateAmbience();
            Check(flash.isActiveAndEnabled && flash.type==LightType.Spot,"F enables the selected right-hand flashlight");
            float charged=battery; TickFlashlight(2);
            Check(battery<charged,"only an illuminated equipped flashlight uses battery");
            noticeUntil=0; yield return CaptureFrame("hotbar-flashlight");
            ToggleFlashlight(); Check(!flash.enabled,"F switches the flashlight off");
            ToggleFlashlight(); SelectBelt(0); charged=battery; TickFlashlight(2);
            Check(!flashOn && !flash.enabled && !heldObjects[lamp].activeSelf && battery==charged,
                  "switching item turns off the beam immediately and stops battery drain");
            SelectBelt(last); Check(!flash.enabled,"re-equipping the flashlight leaves the switch off");
            ToggleFlashlight(); battery=.01f; TickFlashlight(2); ToggleFlashlight();
            Check(!flashOn && !flash.enabled && battery==0,"exhausted flashlight stays off");
            UseSupply(1);
            Check(state.pack[1]==oldCells-1 && battery==52 && state.pack[lamp]==1,"battery item refills an owned lamp without consuming the lamp");
            ToggleFlashlight();
            RestoreLocker(); Transfer(lamp,true); charged=battery; TickFlashlight(2);
            Check(state.pack[lamp]==0 && !flash.enabled && battery==charged,"storing the active flashlight removes its light");
            Transfer(lamp,false); SelectBelt(last);
            Check(state.pack[lamp]==1 && shownHeld==lamp && !flash.enabled,"withdrawing the flashlight returns the same usable item");
            ToggleFlashlight(); ToggleInventory(); MoveInPack(true,last,false,pos);
            Check(!flashOn && !flash.enabled,"removing active flashlight binding in the open inventory powers it down");
            MoveInPack(false,pos,true,last);
            Transfer(lamp,true);
            int other=state.packBelt[0];
            MoveInPack(true,0,true,last);
            Transfer(lamp,false);
            int returned=Array.IndexOf(state.packLayout,lamp+1);
            Check(other>0 && state.packBelt[last]==other && returned>=0 && Array.IndexOf(state.packBelt,lamp+1)<0 &&
                state.pack[lamp]==1 && !flash.enabled,"locker never displaces a replacement belt item");
            MoveInPack(true,last,true,0);
            ToggleInventory(); state.packBelt=originalBelt; state.pack[1]=oldCells; state.storage=originalStorage;
            SelectBelt(prev); battery=oldCharge; noticeUntil=0;
        }

        void CheckLegacyFlashlightSave()
        {
            // SaveDisk.TestMode confines this fixture to the standalone test's temporary cache.
            var fixture=new ExpeditionSave{seed=-9142037,pack=new int[12],storage=new int[60]};
            fixture.pack[11]=9;
            for(int i=0;i<60;i++) fixture.storage[i]=i+1;
            var migrated=SaveDisk.Write(fixture) ? SaveDisk.Read(fixture.seed) : null;
            bool valid=migrated!=null && migrated.pack.Length==Supplies.Id.Length && migrated.pack[11]==9 &&
                migrated.pack[Supplies.Flashlight]==1 && migrated.storage.Length==5*Supplies.Id.Length;
            for(int slot=0;slot<5 && valid;slot++)
            {
                for(int id=0;id<12;id++) valid &= migrated.storage[slot*Supplies.Id.Length+id]==fixture.storage[slot*12+id];
                valid &= migrated.storage[slot*Supplies.Id.Length+Supplies.Flashlight]==0;
            }
            Check(valid,"old checkpoint gains exactly one flashlight; all items in five old locker compartments survive");
            if(!valid) return;
            migrated.pack[Supplies.Flashlight]=0;
            migrated.storage[4*Supplies.Id.Length+Supplies.Flashlight]=1;
            var again=SaveDisk.Write(migrated) ? SaveDisk.Read(migrated.seed) : null;
            Check(again!=null && again.pack[Supplies.Flashlight]==0 && again.storage[4*Supplies.Id.Length+Supplies.Flashlight]==1,
                "modern save reload does not duplicate a flashlight already deposited in storage");
        }

        void CheckLegacyPackMigration()
        {
            var oldLayout=state.packLayout; var oldBelt=state.packBelt; var oldStock=state.pack;
            int oldActive=state.activeBeltSlot;
            // Model a checkpoint created before the arsenal, not 66 distinct types in 24 cells.
            const int preArsenalItems=Supplies.Workbench+1;
            state.pack=new int[preArsenalItems];
            for(int i=0;i<preArsenalItems;i++) state.pack[i]=i+1;
            state.packLayout=new int[30]; state.packLayout[2]=2; state.packLayout[17]=1;
            state.packLayout[18]=11; state.packLayout[24]=2; state.packLayout[29]=9;
            var legacyBelt=new int[]{4,0,9,2,1,7,11};
            state.packBelt=legacyBelt; state.activeBeltSlot=6;
            SyncPackSlots();
            var layout=state.packLayout; var belt=state.packBelt;
            bool retained=state.pack.Length==Supplies.Id.Length;
            for(int i=0;i<state.pack.Length;i++)
            {
                bool wasStocked=i<preArsenalItems;
                retained &= state.pack[i]==(wasStocked?i+1:0) &&
                    Array.FindAll(layout,x=>x==i+1).Length+Array.FindAll(belt,x=>x==i+1).Length==(wasStocked?1:0);
            }
            Check(layout.Length==24 && layout[18]==11 && Array.IndexOf(layout,9)<0 && Array.IndexOf(layout,2)<0 && retained,
                "legacy overlapping shortcuts collapse without losing quantities or removed-row items");
            bool same=belt.Length==6;
            for(int i=0;i<belt.Length && same;i++) same=belt[i]==legacyBelt[i];
            Check(same && state.activeBeltSlot==5,"legacy seventh slot clamps to sixth; six original shortcuts including empty bindings survive");
            int axe=Supplies.Hatchet+1;
            Array.Clear(state.pack,0,state.pack.Length); state.pack[axe-1]=1;
            state.packLayout=new int[18]; state.packLayout[4]=axe; state.packLayout[10]=axe;
            state.packBelt=new[]{0,0,0,axe,axe,2};
            SyncPackSlots(); SyncPackSlots();
            Check(state.pack[axe-1]==1 && state.packBelt[3]==axe && state.packBelt[4]==0 && state.packBelt[5]==0 &&
                Array.IndexOf(state.packLayout,axe)<0,"single axe in old slot 4 survives duplicate save references and repeated sync exactly once");
            state.pack[1]=2; SyncPackSlots();
            Check(Array.IndexOf(state.packLayout,2)>=0 && Array.IndexOf(state.packBelt,2)<0,
                "a previously empty shortcut does not capture a later pickup");
            state.packLayout=oldLayout; state.packBelt=oldBelt; state.pack=oldStock; state.activeBeltSlot=oldActive;
        }

        static void Check(bool success, string label)
        {
            if (success) Debug.Log("Sector 17 OK: " + label);
            else Debug.LogError("Sector 17 FAILED: " + label);
        }

        void CountCheckErrors(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) checkErrors++;
        }

        // The DX12 launcher's --verify path runs the same native HDRP proof as the QA menu.
        IEnumerator VerifyDX12Launch()=>VerifyNativeNight(true);

        static IEnumerator CaptureFrame(string name)
        {
            yield return null;
            // Batch players do not dispatch end-of-render frames. Keep the ordinary full UI check unchanged.
            if(Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-field-only")>=0)yield break;
            yield return new WaitForEndOfFrame();
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            frame.Apply();
            string folder = Path.Combine(Application.temporaryCachePath, "PlayerCheck");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, name + ".png");
            File.WriteAllBytes(file, frame.EncodeToPNG());
            Destroy(frame);
            Debug.Log("Sector 17 captured " + file);
        }
    }
}
