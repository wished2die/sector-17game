using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        /// <summary>Standalone proof driven by the existing playable lift, capsule, kiosk, and train.</summary>
        IEnumerator VerifyRecordedTransit()
        {
            const string tag="recorded transit: ";
            var bank=RustFullAudioBank.Current;
            Check(bank,tag+"production audio bank resolves");
            if(!bank)yield break;
            var clips=new HashSet<AudioClip>();
            for(int i=(int)RustAudioCue.LiftDoorOpen;i<=(int)RustAudioCue.MetroTrainRunning;i++){
                var cue=(RustAudioCue)i;
                var clip=bank.Clip(cue);
                Check(clip&&clip.frequency==44100&&clip.channels==1&&clip.length>1&&clips.Add(clip),tag+"distinct real recorded "+cue);
            }
            if(clips.Count!=4)yield break;
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(718949,AntiMemory,newWorld:true,respawn:true);
            yield return null;
            EnsureRustAudio();var runtime=rustFullAudio;
            Check(runtime&&runtime.Sources==27,tag+"same bounded 27 source world audio pool");
            if(!runtime)yield break;
            int site=SketchMetro.SiteIndices[0],target=SketchMetro.SiteIndices[1];
            if(!MetroStreetFixture(site)){
                Check(false,tag+"real streamed station elevator exists");yield break;
            }
            var lift=world.GetDeepMetroLift(site);
            var route=world.MetroStairRoute(site);
            int upperJoin=0;
            for(int j=1;j<route.Length;j++)
                if(Vector3.Distance(route[j],world.MetroStairLanding(site,true))<Vector3.Distance(route[upperJoin],world.MetroStairLanding(site,true)))upperJoin=j;
            bool upper=true;
            for(int j=0;j<=upperJoin&&upper;j++)upper=MetroWalkGoal(route[j]);
            upper=upper&&MetroWalkGoal(lift.HallPoint(true))&&lift.IsOpen(true)&&MetroWalkGoal(lift.UpperStop);
            Check(upper&&lift.DriveAudio&&!lift.ActualTravelAudioRequested,tag+"real capsule walks into parked, silent cabin");
            if(!upper||!lift.DriveAudio)yield break;
            int closing=runtime.Count(RustAudioCue.LiftDoorClose),opening=runtime.Count(RustAudioCue.LiftDoorOpen);
            bool doorway=MetroPressHere(lift.CarControl)&&MetroWalkGoal(lift.DoorwayPoint(true));
            var parked=lift.Floor;
            if(doorway)for(int i=0;i<55;i++)StepDeepMetroLifts(.04f);
            bool held=doorway&&Vector3.Distance(parked,lift.Floor)<.035f&&!MetroDoorBlocks(lift,true)&&!lift.ActualTravelAudioRequested;
            Check(held&&runtime.Count(RustAudioCue.LiftDoorClose)==closing&&runtime.Count(RustAudioCue.LiftDoorOpen)==opening,
                tag+"obstructed leaves stay open, with neither a false closing nor motor sound");
            if(!held||!MetroWalkGoal(lift.UpperStop))yield break;
            bool motor=false,advanced=false,following=false;int priorSamples=-1,frames=0;
            for(int i=0;i<380&&!lift.IsOpen(false);i++){
                float prior=lift.Floor.y;
                StepDeepMetroLifts(.04f);
                if(Mathf.Abs(lift.Floor.y-prior)>.001f)frames++;
                yield return null;
                if(lift.ActualTravelAudioRequested){
                    var source=runtime.PropLoop(lift.DriveAudio);
                    if(source&&source.isPlaying&&source.clip==bank.Clip(RustAudioCue.LiftDriveLoop)&&source.volume>.005f){
                        motor=true;
                        following|=source.spatialBlend>.99f&&Vector3.Distance(source.transform.position,lift.Floor)<.75f;
                        if(priorSamples>=0&&source.timeSamples!=priorSamples)advanced=true;
                        priorSamples=source.timeSamples;
                    }
                }
            }
            Debug.Log($"{tag}lift proof frames={frames} displacement={Vector3.Distance(parked,lift.Floor):F2} closed={runtime.Count(RustAudioCue.LiftDoorClose)-closing} opened={runtime.Count(RustAudioCue.LiftDoorOpen)-opening} motor={motor}/{advanced}/{following}");
            Check(frames>=25&&Vector3.Distance(parked,lift.Floor)>24&&lift.IsOpen(false)&&controller.enabled&&Mathf.Abs(PlayerPosition.y-lift.Floor.y)<.48f,
                tag+"same cabin physically carries the player down to real lower landing");
            Check(runtime.Count(RustAudioCue.LiftDoorClose)==closing+1&&runtime.Count(RustAudioCue.LiftDoorOpen)==opening+1,
                tag+"one close cue and one open cue occur only when their physical leaves move");
            Check(motor&&advanced&&following,tag+"actual recorded spatial motor plays, advances, and follows the traveling cabin");
            yield return new WaitForSecondsRealtime(1.25f);
            var stopped=runtime.PropLoop(lift.DriveAudio);
            Check(!lift.ActualTravelAudioRequested&&(!stopped||!stopped.isPlaying)&&runtime.ActivePropLoops<=8,
                tag+"arrival releases motor playback within existing loop budget");
            if(!lift.IsOpen(false))yield break;
            // Re-enter via the proven physical stairs; no synthetic interaction or invented train fixture.
            if(!MetroEnterFromStreet(site,world.MetroEntry(site))){
                Check(false,tag+"walk real station stairs to platform");yield break;
            }
            var trainClip=bank.Clip(RustAudioCue.MetroTrainRunning);
            bool kiosk=MetroRealPress(ActionKind.MetroSchedule,site)&&panel==Panel.Metro&&SelectMetroDestination(target);
            Check(kiosk&&!metroRiding,tag+"real kiosk selects a served destination without premature playback");
            if(!kiosk)yield break;
            yield return new WaitForSeconds(3.45f);
            var coach=metroCoach;
            bool aboard=MetroRealPress(ActionKind.MetroBoard,site)&&metroRiding&&!controller.enabled&&metroCoach==coach;
            Check(aboard&&metroSound&&metroSound.clip==trainClip&&metroSound.loop&&metroSound.isPlaying,
                tag+"actually boarding the real coach starts imported subway running recording");
            if(!aboard||!metroSound)yield break;
            float elapsed=metroElapsed;int sample=metroSound.timeSamples;
            yield return new WaitForSecondsRealtime(.45f);
            Check(metroElapsed>elapsed&&metroSound.isPlaying&&metroSound.timeSamples!=sample&&metroCoach==coach,
                tag+"real route and audible sample advance with the existing coach");
            Open(Panel.Settings);
            yield return null;yield return null;
            Check(metroAudioPaused&&!metroSound.isPlaying,tag+"solo pause actually pauses the existing cabin audio");
            Open(null);
            yield return new WaitForSecondsRealtime(.25f);
            Check(!metroAudioPaused&&metroSound.isPlaying,tag+"resume returns to same imported cabin recording");
            for(int i=0;i<1000&&!metroStopped;i++)StepMetroRide(.18f,false);
            Check(metroStopped&&!metroSound.isPlaying,tag+"actual arrival stops the train recording before player disembarks");
            var cabinSource=metroSound;var platform=world.MetroPlatformSpawn(target);
            bool left=LeaveMetroCoach();
            yield return null;
            bool onPlatform=left&&!metroRiding&&controller.enabled&&Vector3.Distance(PlayerPosition,platform)<3.2f;
            bool cleaned=!metroSound&&!cabinSource&&trainClip&&bank.Clip(RustAudioCue.MetroTrainRunning)==trainClip;
            bool waitingToDepart=coach&&metroCoach==coach&&metroPulloutAt>Time.time;
            Debug.Log($"{tag}disembark left={left} controller={controller.enabled} platform={Vector3.Distance(PlayerPosition,platform):F2} cleaned={cleaned} coachWaiting={waitingToDepart}");
            Check(onPlatform&&cleaned&&waitingToDepart,
                tag+"disembark restores capsule on the platform, releases only the cabin source, and leaves the coach for departure");
        }
    }
}
