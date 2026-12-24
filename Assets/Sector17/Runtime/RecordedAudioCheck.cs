using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string RecordedAudioProof = "recorded audio: ";

        bool CheckImportedSource(AudioSource source, string expectedName, float minSeconds,
            bool expectedLoop, float expectedSpatial, HashSet<AudioClip> uniqueClips)
        {
            AudioClip clip=source ? source.clip : null;
            bool valid=clip && clip.name==expectedName && clip.length>=minSeconds &&
                clip.frequency>=16000 && clip.frequency<=96000 &&
                (clip.channels==1 || clip.channels==2) && clip.samples>0 &&
                source.loop==expectedLoop && Mathf.Abs(source.spatialBlend-expectedSpatial)<.01f &&
                !source.mute && source.pitch>0f;
            if(clip)
            {
                Debug.Log($"{RecordedAudioProof}{clip.name}: {clip.length:F3}s, {clip.channels}ch, {clip.frequency}Hz, {clip.samples} samples, load={clip.loadState}, mode={clip.loadType}; loop={source.loop}, 3D={source.spatialBlend:F2}, distance={source.minDistance:F1}/{source.maxDistance:F1}, gain={source.volume:F3}");
                valid &= uniqueClips.Add(clip);
            }
            Check(valid,RecordedAudioProof+"real imported "+expectedName+" with distinct clip and configured loop/spatial state");
            return valid;
        }

        IEnumerator VerifyRecordedAudio()
        {
            var uniqueClips=new HashSet<AudioClip>();
            var bank=RustRecordedAudioBank.Current;
            Check(bank,RecordedAudioProof+"real recordings bank resolves from production Resources");
            const int seed=874321;
            verifySketchWorld=true;
            verifyTerrainVersion=4;
            verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;
            verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);
            SubmitSummonCheck("creative on");
            SubmitSummonCheck("time 12:00");
            SubmitSummonCheck("creative off");
            yield return null;
            var car=Array.Find(generated.GetComponentsInChildren<SketchDriveCar>(true),v=>v.Id==ZoneWorld.PickupId);
            Check(car && car.Pickup,RecordedAudioProof+"live expedition pickup exists");
            if(!car || !car.Pickup)yield break;
            bool aimed=false;
            foreach(var door in car.GetComponentsInChildren<Interaction>())
            {
                if(door.Kind!=ActionKind.Vehicle)continue;
                var outward=Vector3.ProjectOnPlane(door.transform.position-car.transform.position,Vector3.up).normalized;
                if(NoclipGroundAt(door.transform.position+outward*1.35f,out var feet) && TransportAim(door,feet))
                {aimed=true;break;}
            }
            if(aimed)AdvanceInteraction(FindInteraction(),true,true,.02f);
            Check(drivenCar==car,RecordedAudioProof+"driver enters through real interaction");
            if(drivenCar!=car)yield break;
            var rig=CarSpeaker(car).Motor;
            Check(rig && rig.EngineRunning && (rig.transform==car.transform || rig.transform.IsChildOf(car.transform)),RecordedAudioProof+"world-space recorded motor on driven pickup");
            if(!rig)yield break;
            CheckImportedSource(rig.EngineIdle,"engine_idle",.25f,true,1,uniqueClips);
            CheckImportedSource(rig.EngineHigh,"engine_high",.25f,true,1,uniqueClips);
            CheckImportedSource(rig.TireSkid,"tire_skid",.12f,true,1,uniqueClips);
            CheckImportedSource(rig.Impact,"crash_impact",.035f,false,1,uniqueClips);
            CheckImportedSource(rig.HeadlightClick,"headlight_switch",.02f,false,1,uniqueClips);
            if(!rig.EngineIdle || !rig.EngineHigh || !rig.TireSkid || !rig.Impact || !rig.HeadlightClick)
                yield break;
            Check(rig.EngineIdle.minDistance>0 && rig.EngineIdle.maxDistance>=32 &&
                rig.EngineHigh.minDistance>0 && rig.EngineHigh.maxDistance>=32 &&
                rig.EngineIdle.rolloffMode!=AudioRolloffMode.Custom && rig.EngineHigh.rolloffMode!=AudioRolloffMode.Custom,
                RecordedAudioProof+"engine sources attenuate in 3D outside the cabin");
            var idlePosition=car.transform.position;
            var idleRotation=car.transform.rotation;
            float deadline=Time.realtimeSinceStartup+.85f;
            while(Time.realtimeSinceStartup<deadline)
            {
                DrivePickup(Vector2.zero,true,false,false);
                yield return null;
            }
            var idleGain=rig.EngineIdle.volume;
            var highIdleGain=rig.EngineHigh.volume;
            var highIdlePitch=rig.EngineHigh.pitch;
            var initialRpm=rig.EngineRpm;
            int firstSample=rig.EngineIdle.timeSamples;
            bool idlePlaying=rig.EngineIdle.isPlaying;
            deadline=Time.realtimeSinceStartup+.22f;
            while(Time.realtimeSinceStartup<deadline)
            {
                DrivePickup(Vector2.zero,true,false,false);
                yield return null;
            }
            Debug.Log($"{RecordedAudioProof}idle: rpm={initialRpm:F0}, idle gain={idleGain:F3}, high gain={highIdleGain:F3}, sample={firstSample}->{rig.EngineIdle.timeSamples}");
            Check(idlePlaying && idleGain>highIdleGain && idleGain>.015f &&
                rig.EngineIdle.isPlaying && rig.EngineIdle.timeSamples!=firstSample,
                RecordedAudioProof+"idle recording is advancing, not only an assigned clip");

            int clicks=rig.HeadlightPlayCount;
            DrivePickup(Vector2.zero,true,true,false);
            Check(car.Pickup.HeadlightsOn && rig.HeadlightPlayCount==clicks+1 &&
                rig.HeadlightClick.isPlaying,RecordedAudioProof+"headlight input triggers one real 3D switch recording");
            DrivePickup(Vector2.zero,true,false,false);
            yield return null;
            Check(rig.HeadlightPlayCount==clicks+1,RecordedAudioProof+"switch sound does not repeat without an input edge");

            // Drive the real WheelCollider powertrain; record measured RPM/crossfade over its
            // changing gears, rather than faking values or only checking serialized settings.
            float highPeak=highIdleGain,rpmPeak=initialRpm,pitchPeak=highIdlePitch,idleMin=idleGain;
            bool highPlayed=false;
            float start=Time.time;
            while(Time.time-start<1.6f)
            {
                DrivePickup(Vector2.up,false,false,false);
                highPeak=Mathf.Max(highPeak,rig.EngineHigh.volume);
                rpmPeak=Mathf.Max(rpmPeak,rig.EngineRpm);
                pitchPeak=Mathf.Max(pitchPeak,rig.EngineHigh.pitch);
                idleMin=Mathf.Min(idleMin,rig.EngineIdle.volume);
                highPlayed |= rig.EngineHigh.isPlaying && rig.EngineHigh.volume>.02f;
                yield return null;
            }
            Debug.Log($"{RecordedAudioProof}real drive: rpmPeak={rpmPeak:F0}, high gain={highIdleGain:F3}->{highPeak:F3}, pitch={highIdlePitch:F3}->{pitchPeak:F3}, idle min={idleMin:F3}, speed={car.Pickup.SpeedKmh:F1}km/h");
            Check(car.Pickup.SpeedKmh>6 && rpmPeak>initialRpm+350f && highPlayed &&
                highPeak>highIdleGain+.025f && idleMin<idleGain-.015f,
                RecordedAudioProof+"physical acceleration increases recorded high-RPM layer and fades idle layer");
            Check(pitchPeak>highIdlePitch+.025f,RecordedAudioProof+"recorded layer pitch tracks actual RPM");

            // Physics-only skid fixture: impart sideways speed, brake the actual wheels and
            // measure WheelHit slip and source output. No synthetic AudioClip or fake slip.
            var body=car.GetComponent<Rigidbody>();
            body.linearVelocity=car.transform.right*9f+car.transform.forward*3f;
            float slipPeak=0,skidGain=0;
            bool wheelContact=false,skidPlayed=false;
            start=Time.time;
            while(Time.time-start<.8f)
            {
                DrivePickup(Vector2.zero,true,false,false);
                if(car.Pickup.TryGetTireSlip(out float slip)){wheelContact=true;slipPeak=Mathf.Max(slipPeak,slip);}
                skidGain=Mathf.Max(skidGain,rig.TireSkid.volume);
                skidPlayed |= rig.TireSkid.isPlaying && rig.TireSkid.volume>.01f;
                yield return null;
            }
            Debug.Log($"{RecordedAudioProof}actual skid: WheelHit={wheelContact}, max slip={slipPeak:F3}, source gain={skidGain:F3}, played={skidPlayed}");
            Check(wheelContact && slipPeak>.20f && skidPlayed && skidGain>.01f,
                RecordedAudioProof+"measured physical tyre slip triggers recorded skid");

            // Return to the clear real starting lane and strike a disposable solid barrier.
            // Collision comes from PhysX, not from calling the sound emitter's impact method.
            body.position=idlePosition;
            body.rotation=idleRotation;
            body.linearVelocity=body.angularVelocity=Vector3.zero;
            Physics.SyncTransforms();
            var barrier=GameObject.CreatePrimitive(PrimitiveType.Cube);
            barrier.name="QA only | recorded crash barrier";
            barrier.transform.rotation=idleRotation;
            var front=idlePosition+idleRotation*Vector3.forward*4.8f;
            barrier.transform.position=new Vector3(front.x,world.DriveGround(front.x,front.z)+1.4f,front.z);
            barrier.transform.localScale=new Vector3(6f,2.8f,.5f);
            Physics.SyncTransforms();
            int impacts=rig.ImpactPlayCount;
            body.linearVelocity=idleRotation*Vector3.forward*8;
            bool impactPlaying=false;
            start=Time.time;
            while(Time.time-start<1.3f && rig.ImpactPlayCount==impacts)
            {
                DrivePickup(Vector2.up,false,false,false);
                yield return null;
                impactPlaying|=rig.Impact.isPlaying;
            }
            impactPlaying|=rig.Impact.isPlaying;
            Debug.Log($"{RecordedAudioProof}actual collision: plays={impacts}->{rig.ImpactPlayCount}, playing={impactPlaying}, speed={car.Pickup.SpeedKmh:F1}");
            Check(rig.ImpactPlayCount>impacts && impactPlaying,
                RecordedAudioProof+"solid barrier collision plays the genuine impact recording");
            Destroy(barrier);
            body.linearVelocity=body.angularVelocity=Vector3.zero;
            if(driving)ExitVehicle(true);
            CarSpeaker(car).PowerOff();
            yield return new WaitForSecondsRealtime(.8f);
            Check(!rig.EngineRunning && !rig.EngineIdle.isPlaying && !rig.EngineHigh.isPlaying,
                RecordedAudioProof+"power-off stops both engine layers");

            // Actual time command and the game ambience update, never an editor-only source.
            SubmitSummonCheck("creative on");
            SubmitSummonCheck("time 00:00");
            SubmitSummonCheck("creative off");
            deadline=Time.realtimeSinceStartup+2.6f;
            do{UpdateAmbience();yield return null;}while(Time.realtimeSinceStartup<deadline);
            var night=NightWind;
            CheckImportedSource(night,"night_wind_ambience",1f,true,0,uniqueClips);
            float nightGain=night ? night.volume : 0;
            Check(night && night.isPlaying && nightGain>.015f,
                RecordedAudioProof+"outdoor midnight activates the recorded ambient loop");
            SubmitSummonCheck("creative on");
            SubmitSummonCheck("time 12:00");
            SubmitSummonCheck("creative off");
            deadline=Time.realtimeSinceStartup+2.6f;
            do{UpdateAmbience();yield return null;}while(Time.realtimeSinceStartup<deadline);
            Check(night && (!night.isPlaying || night.volume<Mathf.Max(.015f,nightGain*.25f)),
                RecordedAudioProof+"daytime fades or stops the night-only loop");

            // Register a real game campfire. Its normal lit flag and FieldStove.Update
            // activate the actual flame GameObject and attached spatial recording.
            TransportAt(world.Base);
            var dev=new FieldDevice{campfire=true,position=PlayerPosition+Vector3.right*1.9f};
            state.devices.Add(dev);world.Register(dev);
            var stove=Array.Find(generated.GetComponentsInChildren<FieldStove>(),s=>s.Device==dev);
            var fire=stove && stove.Fire ? stove.Fire.GetComponentInChildren<AudioSource>(true) : null;
            CheckImportedSource(fire,"campfire_crackle",.5f,true,1,uniqueClips);
            Check(stove && fire && !stove.Fire.activeInHierarchy && !fire.isPlaying,
                RecordedAudioProof+"unlit campfire does not play");
            dev.lit=true;
            yield return null;yield return null;
            Check(stove && fire && stove.Fire.activeInHierarchy && fire.isPlaying && fire.volume>.01f &&
                fire.maxDistance>=9f && fire.maxDistance<=25f,
                RecordedAudioProof+"lighting the real campfire starts local attenuated crackling audio");
            dev.lit=false;
            yield return null;yield return null;
            Check(stove && fire && !stove.Fire.activeInHierarchy && !fire.isPlaying,
                RecordedAudioProof+"extinguishing the campfire stops its loop");
            Check(uniqueClips.Count==7,RecordedAudioProof+"seven distinct imported recordings used by live sources");
            Check(bank && rig.EngineIdle.clip==bank.EngineIdle && rig.EngineHigh.clip==bank.EngineHigh &&
                rig.TireSkid.clip==bank.TireSkid && rig.Impact.clip==bank.CrashImpact &&
                rig.HeadlightClick.clip==bank.HeadlightSwitch && night && night.clip==bank.NightWindAmbience &&
                fire && fire.clip==bank.CampfireCrackle,RecordedAudioProof+"all seven live clips are exact references to the imported asset bank");
        }
    }
}
