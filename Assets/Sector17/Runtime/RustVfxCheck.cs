using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyRustVfx()
        {
            const string tag="Rust VFX: ";
            bool fireOnly=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-fire-refinement-only")>=0;
            bool fireCapture=fireOnly||Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-fire-refinement-visual")>=0;
            var bank=RustVfxBank.Current;
            Check(bank&&bank.Ready&&bank.campfire,tag+"one real referenced materials/prefab bank, no generated image or sound fallback");
            if(!bank||!bank.Ready)yield break;
            Material[] materials={bank.dust,bank.dustVariant,bank.exhaust,bank.impact,bank.smoke,bank.ember,bank.flame};
            string[] names={"dust","dust_variant","exhaust","impact_spark","smoke","ember","campfire_flame_rgba"};
            bool real=true;
            for(int i=0;i<materials.Length;i++)
            {
                var m=materials[i];var tex=m.GetTexture("_MainTex") as Texture2D;
                real&=tex&&tex.name==names[i]&&tex.width>=32&&m.shader.name=="Sector17/HDRP/SoftRecordedParticles"&&m.shader.isSupported&&m.GetFloat("_SoftDistance")>.05f;
            }
            Check(real,tag+"seven actual imported RGBA sources, HDRP ForwardOnly shader and real scene-depth fade");
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            if(fireOnly)verifyNoStarterBase=true;
            Begin(874321,AntiMemory,newWorld:true,respawn:true);
            SubmitSummonCheck("creative on");SubmitSummonCheck("time 12:00");SubmitSummonCheck("creative off");
            yield return null;
            if(!fireOnly){
            var car=Array.Find(generated.GetComponentsInChildren<SketchDriveCar>(true),v=>v.Id==ZoneWorld.PickupId);
            Check(car&&car.Pickup,tag+"real Expedition physical pickup exists");
            if(!car||!car.Pickup)yield break;
            var rig=car.Pickup.GetComponent<RustCarVFX>();
            Check(rig&&car.Pickup.GetComponentsInChildren<RustCarVFX>(true).Length==1,tag+"one inherited VFX rig on actual master pickup");
            if(!rig)yield break;
            bool configured=rig.WheelDust!=null&&rig.WheelDust.Length==4&&rig.Exhaust&&rig.Impact;
            if(configured)foreach(var dust in rig.WheelDust)
                configured&=dust&&dust.main.maxParticles<=128&&dust.main.simulationSpace==ParticleSystemSimulationSpace.World&&dust.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Check(configured,tag+"four actual bounded world-space wheel particle systems and separate exhaust/spark systems");
            bool aimed=false;
            foreach(var door in car.GetComponentsInChildren<Interaction>())
            {
                if(door.Kind!=ActionKind.Vehicle)continue;
                var outward=Vector3.ProjectOnPlane(door.transform.position-car.transform.position,Vector3.up).normalized;
                if(NoclipGroundAt(door.transform.position+outward*1.35f,out var feet)&&TransportAim(door,feet)){aimed=true;break;}
            }
            if(aimed)AdvanceInteraction(FindInteraction(),true,true,.02f);
            Check(drivenCar==car,tag+"player enters through actual vehicle interaction");
            if(drivenCar!=car)yield break;
            var body=car.GetComponent<Rigidbody>();var initial=body.position;var heading=body.rotation;
            float start=Time.time;while(Time.time-start<.5f){DrivePickup(Vector2.zero,true,false,false);yield return null;}
            int d0=rig.DustEmitCount,e0=rig.ExhaustEmitCount;float peakSpeed=0;int maxDust=0;
            start=Time.time;while(Time.time-start<1.8f)
            {
                DrivePickup(Vector2.up,false,false,false);peakSpeed=Mathf.Max(peakSpeed,car.Pickup.SpeedKmh);
                int active=0;foreach(var p in rig.WheelDust)active+=p.particleCount;
                maxDust=Mathf.Max(maxDust,active);yield return null;
            }
            Debug.Log(tag+"measured actual speed="+peakSpeed+"kmh, dust="+(rig.DustEmitCount-d0)+", particles="+maxDust+", grounded="+rig.GroundedWheels+", ground="+rig.LastGroundType+", tread="+rig.TrackCount+", exhaust="+(rig.ExhaustEmitCount-e0));
            Check(peakSpeed>6f&&rig.DustEmitCount>d0&&maxDust>0,tag+"real acceleration and actual WheelHit contact emit visible dust");
            Check(rig.TrackCount>0&&rig.TrackCount<=RustCarVFX.TreadCapacity,tag+"actual world-space tread marks in bounded 384-slot mesh");
            Check(rig.ExhaustEmitCount>e0&&rig.Exhaust.particleCount>0,tag+"physical throttle produces exhaust particles");

            // Real WheelCollider slip under side load; no invocation of any internal VFX emit method.
            body.linearVelocity=car.transform.right*8f+car.transform.forward*3f;
            int sideDust=rig.DustEmitCount;float slipPeak=0;start=Time.time;
            while(Time.time-start<.6f)
            {
                DrivePickup(Vector2.zero,true,false,false);
                if(car.Pickup.TryGetTireSlip(out var slip))slipPeak=Mathf.Max(slip,slipPeak);
                yield return null;
            }
            Check(slipPeak>.2f&&rig.DustEmitCount>sideDust,tag+"measured WheelHit slip creates additional dust");
            bool gravity=body.useGravity;body.useGravity=false;body.position=initial+Vector3.up*12f;body.rotation=heading;
            body.linearVelocity=body.angularVelocity=Vector3.zero;Physics.SyncTransforms();
            for(int i=0;i<4;i++){DrivePickup(Vector2.zero,true,false,false);yield return new WaitForFixedUpdate();}
            int airborneDust=rig.DustEmitCount,airborneTread=rig.TrackCount;
            for(int i=0;i<6;i++){DrivePickup(Vector2.zero,true,false,false);yield return new WaitForFixedUpdate();}
            Check(rig.GroundedWheels==0&&rig.DustEmitCount==airborneDust&&rig.TrackCount<=airborneTread,tag+"airborne wheels emit no new ground dust or tread marks");
            body.useGravity=gravity;body.position=initial;body.rotation=heading;body.linearVelocity=body.angularVelocity=Vector3.zero;Physics.SyncTransforms();

            // Physical barrier in the disposable test only. No primitive renderers or scene assets.
            var barrier=new GameObject("QA only actual colliding wall");var collision=barrier.AddComponent<BoxCollider>();collision.size=new Vector3(6,2.8f,.5f);
            var front=initial+heading*Vector3.forward*4.8f;
            barrier.transform.SetPositionAndRotation(new Vector3(front.x,world.DriveGround(front.x,front.z)+1.4f,front.z),heading);Physics.SyncTransforms();
            int hits=rig.ImpactBursts;int sparkPeak=0;body.linearVelocity=heading*Vector3.forward*8;
            start=Time.time;while(Time.time-start<1.35f)
            {
                DrivePickup(Vector2.up,false,false,false);sparkPeak=Mathf.Max(sparkPeak,rig.Impact.particleCount);
                if(rig.ImpactBursts>hits&&sparkPeak>0)break;
                yield return null;
            }
            Debug.Log(tag+"real collision="+hits+"->"+rig.ImpactBursts+", relative speed="+rig.LastImpactSpeed+", actual sparks="+sparkPeak);
            Check(rig.ImpactBursts>hits&&rig.LastImpactSpeed>3.1f&&sparkPeak>0,tag+"actual PhysX Collision.relativeVelocity produces photo spark particles with a cooldown");
            Destroy(barrier);body.linearVelocity=body.angularVelocity=Vector3.zero;
            if(driving)ExitVehicle(true);
            TransportAt(world.Base);
            }
            Vector3 fireAt=PlayerPosition+Vector3.right*1.9f;
            if(fireOnly){
                Check(state.noStarterBase&&!world.HasStarterBase,tag+"real no-starter-base world for revised fire");
                bool found=false;
                for(int i=0;i<12;i++){
                    var at=PlayerPosition+Quaternion.Euler(0,30*i,0)*Vector3.forward*2.35f;
                    if(!NoclipGroundAt(at,out var clear))continue;
                    fireAt=clear-Vector3.up*.075f;found=true;break;
                }
                Check(found,tag+"actual supporting terrain for field campfire");
                if(!found)yield break;
            }
            var dev=new FieldDevice{campfire=true,position=fireAt};
            state.devices.Add(dev);world.Register(dev);yield return null;
            var stove=Array.Find(generated.GetComponentsInChildren<FieldStove>(),s=>s.Device==dev);
            var fire=stove&&stove.Fire?stove.Fire.GetComponentInParent<RustCampfire>(true):null;
            Check(fire&&fire.HotRoot==stove.Fire&&!fire.IsLit&&fire.Crackle&&!fire.Crackle.isPlaying,tag+"persisted FieldStove.Fire points to the exact cold rig hot child");
            if(!fire)yield break;
            dev.lit=true;yield return null;
            float deadline=Time.realtimeSinceStartup+1.1f;while(Time.realtimeSinceStartup<deadline)yield return null;
            var audio=fire.GetComponentsInChildren<AudioSource>(true);
            var lighting=fire.GetComponentsInChildren<Light>(true);
            bool liveParticles=fire.Flame.particleCount>0&&fire.SecondaryFlame.particleCount>0&&fire.Embers.particleCount>0&&fire.Smoke.particleCount>0;
            Check(fire.IsLit&&liveParticles,tag+"real game lit-state starts four actual flame/ember/smoke particle layers");
            Check(audio.Length==1&&fire.Crackle.isPlaying&&fire.Crackle.clip==RustRecordedAudioBank.Current.CampfireCrackle&&
                audio[0].spatialBlend>.99f&&Mathf.Abs(audio[0].maxDistance-15)<.01f,tag+"one unchanged recorded 3D crackle source, real audio loop");
            Check(lighting.Length==1&&fire.Glow.enabled&&fire.Glow.range>=11.9f&&fire.Glow.intensity>=850&&fire.Glow.intensity<=1000&&fire.GlowData&&Mathf.Abs(fire.GlowData.lightDimmer-.28f)<.01f,
                tag+"one physical 930-lumen orange source with explicit shielded 28% light dimmer and 12m range");
            if(fireCapture)yield return VerifyFireRefinement(dev,fire);
            dev.lit=false;yield return null;yield return null;
            Check(!fire.IsLit&&!fire.HotRoot.activeInHierarchy&&!fire.Crackle.isPlaying&&!fire.Glow.enabled,tag+"real extinguishing stops every effect and light/source");
            if(fireOnly)yield return VerifyRefinedFireStreamCleanup(dev,fire);
        }
    }
}
