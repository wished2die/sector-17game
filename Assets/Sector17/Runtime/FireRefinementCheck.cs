using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // This is an opt-in extension of RustVfxCheck. Never synthesizes or manually
        // emits particles/audio, never replaces the live FieldStove with a test mesh.
        bool AimRefinedFire(FieldStove stove)
        {
            var action=stove?stove.GetComponent<Interaction>():null;
            if(!action)return false;
            foreach(float distance in new[]{1.35f,1.65f,1.9f,2.2f})
            for(int i=0;i<12;i++){
                var at=action.transform.position+Quaternion.Euler(0,30*i,0)*Vector3.forward*distance;
                if(NoclipGroundAt(at,out var feet)&&TransportAim(action,feet))return true;
            }
            return false;
        }

        // F is cooking, not the ignition key. Exercise the genuine physical F ray
        // on cold and lit states; ignition itself uses the actual held-stone
        // contact path, with an explicit deterministic success roll as in Camp QA.
        IEnumerator VerifyRefinedFireInputs(FieldDevice dev,FieldStove stove)
        {
            const string tag="Refined campfire: ";
            var action=stove?stove.GetComponent<Interaction>():null;
            if(!action||!AimRefinedFire(stove)){Check(false,tag+"actual supported F ray reaches real hearth");yield break;}
            var pack=(int[])state.pack.Clone();
            var belt=(int[])state.packBelt.Clone();
            var layout=(int[])state.packLayout.Clone();
            int selected=state.activeBeltSlot;
            long cook=dev.cookReadyAt;
            try{
                state.pack[Supplies.RawMeat]=Mathf.Max(1,state.pack[Supplies.RawMeat]);
                state.pack[Supplies.Stone]=Mathf.Max(1,state.pack[Supplies.Stone]);
                dev.cookReadyAt=0;SyncPackSlots();
                int meat=state.pack[Supplies.RawMeat],stone=state.pack[Supplies.Stone];
                var focused=FindInteraction();
                if(focused==action)AdvanceInteraction(focused,true,true,.02f);
                Check(focused==action&&!dev.lit&&dev.cookReadyAt==0&&state.pack[Supplies.RawMeat]==meat,
                    tag+"actual F on cold fire refuses cooking and does not consume meat");
                ResetStrike();meleeAt=0;
                int slot=Array.IndexOf(state.packBelt,Supplies.Stone+1);
                if(slot<0){slot=0;state.packBelt[slot]=Supplies.Stone+1;}
                SelectBelt(slot);RefreshHeldItem();PoseHeldHand(0);
                bool contact=FindInteraction()==action&&TryKindle()&&pendingFire==stove&&lightingStroke;
                if(contact)StrikeFlint(true,.10f);
                Check(contact&&dev.lit&&HeldSupply==Supplies.Stone&&state.pack[Supplies.Stone]==stone,
                    tag+"actual equipped-stone ignition contact relights fire without consuming stone (deterministic test roll)");
                ResetStrike();
                yield return null;yield return null;
                if(!dev.lit)yield break;
                focused=FindInteraction();
                if(focused==action)AdvanceInteraction(focused,true,true,.02f);
                double seconds=TimeSpan.FromTicks(dev.cookReadyAt-DateTime.UtcNow.Ticks).TotalSeconds;
                Check(focused==action&&state.pack[Supplies.RawMeat]==meat-1&&seconds>7&&seconds<=9,
                    tag+"actual F on lit fire consumes raw meat and starts normal 9-second cooking");
            }finally{
                Array.Copy(pack,state.pack,pack.Length);Array.Copy(belt,state.packBelt,belt.Length);
                Array.Copy(layout,state.packLayout,layout.Length);state.activeBeltSlot=selected;
                dev.cookReadyAt=cook;ResetStrike();SyncPackSlots();RefreshHeldItem();PoseHeldHand(0);
            }
        }

        // One source is reused per persistent rig (not a new global emitter
        // pool); old actual source must leave both scene and registry on unload.
        IEnumerator VerifyRefinedFireStreamCleanup(FieldDevice dev,RustCampfire fire)
        {
            const string tag="Refined campfire: ";
            var oldPos=PlayerPosition;float oldYaw=yaw,oldPitch=pitch;
            bool oldLit=dev.lit;
            var oldSource=fire.Crackle;var clip=oldSource.clip;
            var distant=GetRtDestinations().Where(t=>!t.Indoor&&!t.Subsurface&&WorldBounds.Contains(t.Approach,3)&&
                (t.Approach-dev.position).sqrMagnitude>900*900).OrderBy(t=>t.Id,StringComparer.Ordinal).FirstOrDefault();
            Check(distant!=null,tag+"actual distant RT destination for stream cleanup");
            if(distant==null)yield break;
            try{
                dev.lit=true;yield return null;yield return null;
                Check(fire.IsLit&&oldSource.isPlaying&&RealEnvironmentAudio.FireSourceRegistered(oldSource),
                    tag+"actual playing registered source before chunk retirement");
                world.LoadAround(distant.Approach,true);Physics.SyncTransforms();
                Teleport(distant.Approach,0);
                yield return null;yield return null;
                Check(!fire&&!oldSource&&!RealEnvironmentAudio.FireSourceRegistered(oldSource),
                    tag+"ordinary stream-out destroys old fire and unregisters its exact recorded source");
                world.LoadAround(oldPos,true);Physics.SyncTransforms();
                Teleport(oldPos,oldYaw);
                pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                yield return null;yield return null;
                var restored=Array.Find(generated.GetComponentsInChildren<FieldStove>(),s=>s.Device==dev);
                var rig=restored&&restored.Fire?restored.Fire.GetComponentInParent<RustCampfire>(true):null;
                Check(rig&&rig.IsLit&&rig.Crackle!=oldSource&&rig.Crackle&&rig.Crackle.clip==clip&&
                    rig.Crackle.isPlaying&&RealEnvironmentAudio.FireSourceRegistered(rig.Crackle)&&
                    rig.GetComponentsInChildren<AudioSource>(true).Length==1&&rig.GetComponentsInChildren<ParticleSystem>(true).Length==4,
                    tag+"stream-in restores persisted lit flag with one real new registered source, four bounded layers");
            }finally{
                dev.lit=oldLit;
                world.LoadAround(oldPos,true);Physics.SyncTransforms();Teleport(oldPos,oldYaw);
                pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            }
        }

        IEnumerator VerifyFireRefinement(FieldDevice dev,RustCampfire fire)
        {
            const string tag="Refined campfire: ";
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {Check(false,tag+"real graphics required for the camera proof");yield break;}
            if(!fire||!fire.Crackle||!fire.Crackle.clip||!fire.GlowData)
            {Check(false,tag+"actual spawned rig references");yield break;}
            var systems=new[]{fire.Flame,fire.SecondaryFlame,fire.Embers,fire.Smoke};
            var expected=new[]{40,24,38,72};
            var rates=new[]{22f,13f,10f,10f};
            string[] textures={"campfire_flame_rgba","campfire_flame_rgba","ember","smoke"};
            bool authored=true;
            for(int i=0;i<systems.Length;i++){
                var p=systems[i];var r=p.GetComponent<ParticleSystemRenderer>();var mat=r?r.sharedMaterial:null;
                var tex=mat?mat.GetTexture("_MainTex"):null;
                authored&=p.main.maxParticles==expected[i]&&p.main.simulationSpace==ParticleSystemSimulationSpace.World&&
                    p.main.cullingMode==ParticleSystemCullingMode.Pause&&Mathf.Abs(p.emission.rateOverTime.constant-rates[i])<.01f&&
                    p.noise.enabled&&p.colorOverLifetime.enabled&&p.sizeOverLifetime.enabled&&tex&&tex.name==textures[i]&&
                    mat.shader&&mat.shader.isSupported&&mat.shader.name=="Sector17/HDRP/SoftRecordedParticles";
            }
            Check(authored,tag+"actual imported refined four world-space textured layers, bounded capacity/rate, alpha/size/noise curves");
            var logRoots=fire.GetComponentsInChildren<Transform>(true).Where(x=>x.name.StartsWith("Scanned charred crossed log ",StringComparison.Ordinal)).ToArray();
            var coalRoots=fire.GetComponentsInChildren<Transform>(true).Where(x=>x.name.StartsWith("Scanned charcoal chunk ",StringComparison.Ordinal)).ToArray();
            bool Pbr(Transform t)=>t.GetComponentInChildren<MeshFilter>(true)&&t.GetComponentsInChildren<MeshRenderer>(true)
                .All(r=>r.sharedMaterial&&r.sharedMaterial.GetTexture("_BaseColorMap")&&r.sharedMaterial.GetTexture("_NormalMap"));
            Check(logRoots.Length==3&&coalRoots.Length==7&&logRoots.All(Pbr)&&coalRoots.All(Pbr)&&
                logRoots.Select(t=>t.localRotation).Distinct().Count()==3,
                tag+"actual textured timber/charcoal meshes, distinct physical fuel orientations");
            var solids=fire.GetComponentsInChildren<Collider>(true).Where(c=>c.enabled&&!c.isTrigger).ToArray();
            Check(solids.Length==1&&solids[0] is BoxCollider&&solids[0].gameObject==fire.gameObject&&
                Mathf.Abs(((BoxCollider)solids[0]).size.x-.87f)<.005f,
                tag+"original solid stone-ring collision envelope retained, decorative logs non-solid");
            AudioSource previewSource=null;
            var previewHost=IndustrialArt.Group(generated,"QA cold placement preview",fire.transform.position+Vector3.right*8);
            try{
                var preview=RustCampfire.Spawn(previewHost,false);
                previewSource=preview?preview.Crackle:null;
                Check(preview&&!preview.enabled&&!preview.IsLit&&preview.Crackle&&!preview.Crackle.isPlaying&&
                    preview.GetComponentsInChildren<Collider>(true).All(c=>!c.enabled)&&RealEnvironmentAudio.FireSourceRegistered(previewSource),
                    tag+"actual production placement preview remains cold, silent, non-solid");
            }finally{previewHost.gameObject.SetActive(false);Destroy(previewHost.gameObject);}
            yield return null;yield return null;
            Check(!previewSource&&!RealEnvironmentAudio.FireSourceRegistered(previewSource),
                tag+"destroyed placement preview is removed from actual recorded source registry");

            var oldPos=PlayerPosition;float oldYaw=yaw,oldPitch=pitch,oldClock=clock;
            int oldWeather=weatherOverride,oldMask=eye.cullingMask;
            Texture2D coldFrame=null,hotFrame=null,dayCold=null,dayHot=null;
            bool oldLit=dev.lit;
            var center=fire.transform.position;var look=center+Vector3.up*.80f;
            Vector3 viewFeet=default;bool stood=false;
            for(int i=0;i<12;i++){
                var at=center+Quaternion.Euler(0,30*i,0)*Vector3.forward*3.1f;
                if(!NoclipGroundAt(at,out var pos))continue;
                if(Physics.Linecast(pos+Vector3.up*1.52f,look,1<<8,QueryTriggerInteraction.Ignore))continue;
                viewFeet=pos;stood=true;break;
            }
            Check(stood,tag+"physically clear ground viewpoint with unobstructed actual fire");
            if(!stood)yield break;
            try{
                var heading=look-viewFeet;
                Teleport(viewFeet,Mathf.Atan2(heading.x,heading.z)*Mathf.Rad2Deg);
                heading=look-eye.transform.position;
                pitch=-Mathf.Atan2(heading.y,new Vector2(heading.x,heading.z).magnitude)*Mathf.Rad2Deg;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                noticeUntil=0;clock=ShiftLength*.96f;weatherOverride=0;UpdateAmbience();
                eye.cullingMask=oldMask&~(1<<11); // architecture/VFX proof only
                var source=fire.Crackle;var clip=source.clip;int transitions=fire.ToggleCount;
                dev.lit=false;for(int f=0;f<4;f++)yield return null;
                Check(!fire.IsLit&&!fire.Glow.enabled&&!source.isPlaying&&systems.All(p=>p.particleCount==0),
                    tag+"real FieldStove persisted cold flag clears all layers, light and audio");
                clock=ShiftLength*.36f;UpdateAmbience();
                yield return SaveSettledCleanView("fire-refined-day-cold");
                dayCold=CleanFrame(eye,512,288);
                clock=ShiftLength*.96f;UpdateAmbience();
                yield return SaveSettledCleanView("fire-refined-night-cold");
                coldFrame=CleanFrame(eye,512,288);
                // The cold fire is a production-world receiver, not an isolated art stage.
                // Keep the original warm-lit check and reject a sunlit fog cache independently
                // of the campfire's local light. Include the same ROI as the unchanged lit proof.
                var coldPixels=coldFrame.GetPixels32();int coldWhite=0,coldSamples=0;
                for(int y=40;y<248;y+=2)for(int x=100;x<412;x+=2){
                    var c=coldPixels[y*512+x];coldSamples++;if(c.r>=250&&c.g>=250&&c.b>=250)coldWhite++;
                }
                Check(coldWhite<=coldSamples*.05f,tag+"actual unlit night material region not broadly clipped; white="+coldWhite+"/"+coldSamples);
                const float wantedProbe=0f; // actual fully overcast fallback, both APIs
                Check(s17Lighting.HasVolumetricFog&&s17Lighting.CurrentFogMeanFreePath>=79.9f&&s17Lighting.CurrentFogMeanFreePath<=120.1f&&
                    Mathf.Abs(s17Lighting.CurrentFogAmbientProbeDimmer-wantedProbe)<.01f,
                    tag+$"actual night fog remains volumetric (path {s17Lighting.CurrentFogMeanFreePath:F2} m), ambient probe gain {s17Lighting.CurrentFogAmbientProbeDimmer:F3}, EV {s17Lighting.CurrentExposureEV:F2}");
                Check(s17Lighting.DarkNightFallbackActive&&s17Lighting.HasNativeNightTraceVolumes==HdrpNativeRayTracing.Enabled,
                    tag+"actual fully overcast night uses dark HDR sky on both APIs and preserves native RTGI/RTR profile when active");

                var stove=Array.Find(generated.GetComponentsInChildren<FieldStove>(),s=>s.Device==dev);
                yield return VerifyRefinedFireInputs(dev,stove);
                if(!dev.lit)yield break;
                // Restore exact physical capture position and rotation after real F/input proof.
                Teleport(viewFeet,Mathf.Atan2(heading.x,heading.z)*Mathf.Rad2Deg);
                heading=look-eye.transform.position;
                pitch=-Mathf.Atan2(heading.y,new Vector2(heading.x,heading.z).magnitude)*Mathf.Rad2Deg;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                clock=ShiftLength*.96f;UpdateAmbience();
                // Wait for actual elapsed simulation time, with an ordinary active
                // camera. No ParticleSystem.Simulate/Emit and no manually started audio.
                var buffers=systems.Select(p=>new ParticleSystem.Particle[p.main.maxParticles]).ToArray();
                var peaks=new int[systems.Length];var highest=new float[systems.Length];
                float lightMin=float.PositiveInfinity,lightMax=0;
                int sampleStart=source.timeSamples;
                float realtime=Time.realtimeSinceStartup;
                do{
                    yield return null;
                    lightMin=Mathf.Min(lightMin,fire.Glow.intensity);lightMax=Mathf.Max(lightMax,fire.Glow.intensity);
                    for(int i=0;i<systems.Length;i++){
                        int count=systems[i].GetParticles(buffers[i]);peaks[i]=Mathf.Max(peaks[i],count);
                        for(int k=0;k<count;k++)highest[i]=Mathf.Max(highest[i],buffers[i][k].position.y-center.y);
                    }
                }while(Time.realtimeSinceStartup-realtime<3f);
                int sampleDelta=source.timeSamples-sampleStart;if(sampleDelta<0)sampleDelta+=clip.samples;
                Debug.Log(tag+"measured counts="+string.Join(",",peaks)+" peak y="+string.Join(",",highest.Select(x=>x.ToString("F2")))+
                    $" flicker {lightMin:F1}–{lightMax:F1} lm; recorded cursor advanced {sampleDelta} samples");
                Check(fire.IsLit&&Night&&peaks.Select((n,i)=>n>0&&n<=expected[i]).All(x=>x)&&highest[0]>.35f&&highest[1]>.48f&&highest[2]>.45f&&highest[3]>.85f,
                    tag+"actual night particle populations and world-space rising smoke/flame/ember positions");
                Check(fire.ToggleCount>=transitions+2&&fire.Crackle==source&&fire.Crackle.clip==clip&&source.isPlaying&&
                    clip==RustRecordedAudioBank.Current.CampfireCrackle&&clip.channels==1&&clip.frequency==44100&&clip.length>30f&&sampleDelta>0&&
                    Mathf.Abs(source.minDistance-2f)<.01f&&Mathf.Abs(source.maxDistance-15f)<.01f&&
                    fire.GetComponentsInChildren<AudioSource>(true).Length==1,
                    tag+"same literal CC0 mono recording resumed, real playback cursor advances, sole 3D source with 2–15m falloff");
                Check(fire.GetComponentsInChildren<Light>(true).Length==1&&fire.Glow.enabled&&lightMin>=850&&lightMax<=1000&&
                    Mathf.Abs(fire.GlowData.lightDimmer-.28f)<.01f&&fire.GlowData.useRayTracedShadows==HdrpNativeRayTracing.Enabled,
                    tag+"same actual bounded orange point light, correct traced-shadow mode for active API");
                var block=new MaterialPropertyBlock();int glowingCoal=0,glowingLogs=0;
                foreach(var t in coalRoots)foreach(var r in t.GetComponentsInChildren<Renderer>(true)){
                    block.Clear();r.GetPropertyBlock(block);if(block.GetColor("_EmissiveColor").maxColorComponent>.02f)glowingCoal++;}
                foreach(var t in logRoots)foreach(var r in t.GetComponentsInChildren<Renderer>(true)){
                    block.Clear();r.GetPropertyBlock(block);if(block.GetColor("_EmissiveColor").maxColorComponent>.02f)glowingLogs++;}
                Check(glowingCoal>0&&glowingLogs==0,tag+"actual live emissive property applied to charcoal, not whole timber logs");
                yield return SaveSettledCleanView("fire-refined-night-lit");
                hotFrame=CleanFrame(eye,512,288);
                var a=coldFrame.GetPixels32();var b=hotFrame.GetPixels32();int warm=0;
                for(int y=40;y<248;y++)for(int x=100;x<412;x++){
                    int k=y*512+x;
                    if(b[k].r>a[k].r+18&&b[k].r>b[k].b+14)warm++;
                }
                Check(warm>40,tag+"actual same-view night render has measurable newly warm pixels; count="+warm);
                int nightWhite=0,samples=0;
                for(int y=40;y<248;y+=2)for(int x=100;x<412;x+=2){
                    var c=b[y*512+x];samples++;if(c.r>=250&&c.g>=250&&c.b>=250)nightWhite++;
                }
                Check(nightWhite<=samples*.05f,tag+"actual night material region not broadly clipped; white="+nightWhite+"/"+samples);
                clock=ShiftLength*.36f;UpdateAmbience();
                yield return SaveSettledCleanView("fire-refined-day-lit");
                dayHot=CleanFrame(eye,512,288);
                Check(!s17Lighting.DarkNightFallbackActive&&s17Lighting.PhysicalNightSkyActive,tag+"actual daylight restores original physical sky after overcast night");
                var dc=dayCold.GetPixels32();var dh=dayHot.GetPixels32();int dayChanged=0,dayWarm=0;
                for(int y=40;y<248;y++)for(int x=100;x<412;x++){
                    int k=y*512+x;var p=dc[k];var q=dh[k];
                    if(Mathf.Max(Mathf.Abs(q.r-p.r),Mathf.Max(Mathf.Abs(q.g-p.g),Mathf.Abs(q.b-p.b)))>18)dayChanged++;
                    if(q.r>p.r+12&&q.r>q.b+12)dayWarm++;
                }
                Check(dayChanged>100&&dayWarm>20,tag+"actual same-view daylight flame/smoke changes material image; changed="+dayChanged+" warm="+dayWarm);
            }finally{
                if(coldFrame)Destroy(coldFrame);if(hotFrame)Destroy(hotFrame);
                if(dayCold)Destroy(dayCold);if(dayHot)Destroy(dayHot);
                dev.lit=oldLit;
                eye.cullingMask=oldMask;clock=oldClock;weatherOverride=oldWeather;
                Teleport(oldPos,oldYaw);pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                UpdateAmbience();
            }
        }
    }
}
