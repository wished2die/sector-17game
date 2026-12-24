using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyRustFullAudio()
        {
            const string tag="rust full audio: ";
            var bank=RustFullAudioBank.Current;
            Check(bank,tag+"production bank loads");
            if(!bank)yield break;
            var clips=new HashSet<AudioClip>();
            for(int i=0;i<(int)RustAudioCue.Count;i++){
                var c=bank.Clip((RustAudioCue)i);
                Check(c&&c.samples>0&&c.length>.12f&&c.frequency==44100&&clips.Add(c),tag+"real unique cue "+(RustAudioCue)i);
            }
            foreach(RustSurface surface in Enum.GetValues(typeof(RustSurface)))for(int variant=0;variant<3;variant++){
                var c=bank.Step(surface,variant);Check(c&&c.samples>0&&c.channels==1&&c.frequency==44100&&clips.Add(c),tag+"distinct real step "+surface+" "+variant);
            }
            Check(clips.Count==(int)RustAudioCue.Count+18,tag+"44 imported unique recordings including two reused clips");
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(874321,AntiMemory,newWorld:true,respawn:true);
            yield return new WaitForSeconds(.30f);
            EnsureRustAudio();var runtime=rustFullAudio;
            Check(runtime&&runtime.Sources==27,tag+"fixed 16 event, 8 local-loop, 3 global AudioSource budget");
            if(!runtime)yield break;
            // Each material's clip derives from a separate recorded sample; the actual step uses a physical grounded ray.
            // Force a real short downward settle after Teleport/Begin; CharacterController has no ground
            // until Move performs an actual PhysX contact. No fake tags or synthetic state.
            for(int i=0;i<24&&!controller.isGrounded;i++){controller.Move(Vector3.down*.12f);yield return null;}
            Physics.SyncTransforms();
            controller.Move(Vector3.down*.25f);
            int stepBefore=runtime.TotalSteps;
            bool stepPlayed=RustStep(.45f);
            Debug.Log($"{tag}grounded step proof grounded={controller.isGrounded} active={RustAudioActive} pos={PlayerPosition} callback={rustGroundContact&&rustGroundContact.TryCurrent(out _,out _)} played={stepPlayed} count={stepBefore}->{runtime.TotalSteps}");
            Check(controller.isGrounded&&stepPlayed&&runtime.TotalSteps==stepBefore+1,tag+"grounded character contact emits a real surface step");
            var zone=new GameObject("QA only | interior shape");zone.transform.position=PlayerPosition+Vector3.right*50;
            var cells=new int[,]{{2,2,2},{2,0,2},{2,2,2}};
            BuildingInteriorAudio.Cells(zone.transform,cells,0,0,4,4,3,false,true);
            var az=zone.GetComponent<BuildingInteriorAudio>();
            Check(az.Coverage(zone.transform.TransformPoint(new Vector3(2,1.3f,2)))>.9f &&
                az.Coverage(zone.transform.TransformPoint(new Vector3(6,1.3f,6)))==0 &&
                az.Coverage(zone.transform.TransformPoint(new Vector3(2,6.1f,2)))==0,
                tag+"enclosed cell, open courtyard and roof have different acoustic coverage");
            Destroy(zone);
            // Real game crate and actual existing inventory interaction.
            var crate=PlaceHouseCrate(generated,generated.InverseTransformPoint(PlayerPosition+Vector3.right*1.6f),"qa-rust-full-audio/box",3317);
            int openedBefore=runtime.Count(RustAudioCue.CrateOpen);
            Activate(crate);
            Check(activeHouseCrate!=null&&panel==Panel.Inventory&&runtime.Count(RustAudioCue.CrateOpen)==openedBefore+1,tag+"accepted crate interaction loads actual inventory and emits one crate recording");
            Check(runtime.IsCuePlaying(RustAudioCue.CrateOpen),tag+"recorded crate clip actually playing while inventory is open");
            Open(null);
            if(crate.transform.parent)Destroy(crate.transform.parent.gameObject);
            MoveTo(Location.Vault,"qa-rust-full-audio/vault");
            yield return null;yield return null;
            var keypad=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Keypad);
            Check(keypad,tag+"actual vault keypad located");
            if(!keypad)yield break;
            string code=catalog.logs[6].Split('\n')[0].Trim();
            if(code.Length!=4||!char.IsDigit(code[0])){Check(false,tag+"actual four-digit code is valid");yield break;}
            int beep=runtime.Count(RustAudioCue.CodeBeep),denied=runtime.Count(RustAudioCue.CodeDenied),ok=runtime.Count(RustAudioCue.CodeSuccess);
            int doorOpen=runtime.Count(RustAudioCue.DoorMetalOpen),doorClose=runtime.Count(RustAudioCue.DoorMetalClose);
            Activate(keypad);
            Check(panel==Panel.Keypad&&runtime.Count(RustAudioCue.CodeBeep)==beep&&runtime.Count(RustAudioCue.CodeSuccess)==ok,
                tag+"opening keypad UI is not a fabricated key or success sound");
            CodeKey(10);
            Check(runtime.Count(RustAudioCue.CodeDenied)==denied&&panel==Panel.Keypad,tag+"incomplete submission does not report a real denial");
            CodeKey((code[0]-'0'+1)%10);for(int i=1;i<4;i++)CodeKey(code[i]-'0');CodeKey(10);
            Check(interior.Alarm&&runtime.Count(RustAudioCue.CodeBeep)==beep+4&&runtime.Count(RustAudioCue.CodeDenied)==denied+1&&runtime.Count(RustAudioCue.CodeSuccess)==ok,
                tag+"wrong actual code creates four input beeps and one recorded denial");
            Time.timeScale=8f;yield return new WaitForSeconds(8.15f);Time.timeScale=1;
            Activate(keypad);for(int i=0;i<4;i++)CodeKey(code[i]-'0');CodeKey(10);
            Check(!interior.Alarm&&interior.DoorSeconds>0&&runtime.Count(RustAudioCue.CodeSuccess)==ok+1,tag+"correct actual code opens vault with one recorded success");
            yield return new WaitForSeconds(.30f);
            Check(runtime.Count(RustAudioCue.DoorMetalOpen)==doorOpen+1,tag+"actual metal shutter animation started one open sound");
            Time.timeScale=8f;yield return new WaitForSeconds(12.2f);Time.timeScale=1;yield return new WaitForSeconds(.20f);
            Check(interior.DoorSeconds==0&&runtime.Count(RustAudioCue.DoorMetalClose)==doorClose+1,tag+"timed actual shutter closure started one close sound");
            var fixture=new GameObject("QA only | powered local audio fixture");fixture.transform.position=PlayerPosition+Vector3.up*1.9f;
            var light=fixture.AddComponent<Light>();light.enabled=false;
            var binder=PropAudioBinder.Bind(fixture.transform,RustPropAudioKind.Fluorescent,false,light);
            Check(!binder.TryLoop(out _,out _,out _),tag+"unpowered light has no motor/hum request");
            light.enabled=true;yield return new WaitForSeconds(.8f);
            var actualHum=runtime.PropLoop(binder);
            Check(binder.TryLoop(out var cue,out _,out _)&&cue==RustAudioCue.FluorescentHum&&actualHum&&actualHum.clip==bank.Clip(cue)&&actualHum.isPlaying&&actualHum.volume>.03f&&runtime.ActivePropLoops<=8,
                tag+"actual Light.enabled drives only the bounded local hum pool");
            light.enabled=false;yield return new WaitForSeconds(.7f);
            actualHum=runtime.PropLoop(binder);
            Check(!binder.TryLoop(out _,out _,out _)&&(!actualHum||!actualHum.isPlaying)&&runtime.ActivePropLoops<=8,tag+"power loss stops the actual recorded local loop");
            Destroy(fixture);
            Leave();
        }
    }

    public sealed partial class RustEnvironmentRange
    {
        IEnumerator VerifyRangeAudio(RustPlayerController player,Action<bool,string> check)
        {
            const string tag="range sound: ";
            var acoustic=camp.GetComponentsInChildren<RustRangeAudioProp>();
            check(acoustic.Length==6,tag+"six exact scanned barrel and crate colliders are interactable");
            var runtime=GetComponent<RustFullAudioRuntime>();
            check(runtime&&runtime.Sources==27,tag+"same bounded actual audio runtime in separate range");
            if(!runtime||acoustic.Length!=6)yield break;
            RustRangeAudioProp barrel=Array.Find(acoustic,a=>a.name=="barrel_03"),crate=Array.Find(acoustic,a=>a.name=="old_military_crate");
            if(!barrel||!crate){check(false,tag+"semantic scanned prefab roots");yield break;}
            // Match the already validated stage6/VFX interaction test: walk a safe approach, set
            // real player yaw/pitch, let LateUpdate position the real camera, then use E raycast.
            IEnumerator Aim(RustRangeAudioProp target,Action<bool> ready)
            {
                var colliders=target.GetComponentsInChildren<MeshCollider>();if(colliders.Length==0){ready(false);yield break;}
                Bounds bounds=colliders[0].bounds;foreach(var c in colliders)bounds.Encapsulate(c.bounds);
                Vector3 center=bounds.center;
                for(int i=0;i<12;i++){
                    var q=center+Quaternion.Euler(0,i*30,0)*Vector3.forward*2.15f;
                    q.y=terrain.SampleHeight(q)+terrain.transform.position.y+.09f;
                    if(Physics.CheckCapsule(q+Vector3.up*.39f,q+Vector3.up*1.45f,.34f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    Vector3 flat=center-q;flat.y=0;float yaw=Mathf.Atan2(flat.x,flat.z)*Mathf.Rad2Deg;
                    player.Warp(q,yaw);if(player.ThirdPerson)player.ToggleView();
                    Vector3 eye=q+flat.normalized*.32f+Vector3.up*RustPlayerController.EyeHeight;
                    float wanted=Mathf.DeltaAngle(0,Quaternion.LookRotation(center-eye,Vector3.up).eulerAngles.x);
                    float current=Mathf.DeltaAngle(0,player.View.transform.eulerAngles.x);
                    player.Step(new RustPlayerInput{Look=new Vector2(0,current-wanted)},.025f);
                    yield return null;
                    if(player.Vehicle.Find(player.View)==target.GetComponent<RustRangeInteractable>())
                        {ready(true);yield break;}
                }
                ready(false);
            }
            bool hit=false;yield return Aim(barrel,v=>hit=v);
            int taps=barrel.TapCount,sounds=runtime.Count(RustAudioCue.BarrelHitMetal);
            if(hit)player.Step(new RustPlayerInput{Interact=true},.025f);
            check(hit&&barrel.TapCount==taps+1&&runtime.Count(RustAudioCue.BarrelHitMetal)==sounds+1&&runtime.IsCuePlaying(RustAudioCue.BarrelHitMetal),
                tag+"actual E raycast taps real metal barrel once, plays recorded physical hit");
            bool found=false;yield return Aim(crate,v=>found=v);
            int opens=crate.OpenCount,played=runtime.Count(RustAudioCue.CrateOpen);
            if(found)player.Step(new RustPlayerInput{Interact=true},.025f);
            check(found&&crate.IsOpen&&crate.OpenCount==opens+1&&runtime.Count(RustAudioCue.CrateOpen)==played+1&&runtime.IsCuePlaying(RustAudioCue.CrateOpen),
                tag+"accepted E interaction opens actual scanned crate state with one recorded opening");
            if(found)player.Step(new RustPlayerInput{Interact=true},.025f);
            check(found&&!crate.IsOpen&&crate.OpenCount==opens+1&&runtime.Count(RustAudioCue.CrateOpen)==played+1,
                tag+"closing crate state does not replay opening recording");
        }
    }
}
