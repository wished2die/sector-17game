using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    public sealed partial class RustEnvironmentRange
    {
        RustPlayerController rangePlayer;
        bool WantRustPlayer=>RustEnvironmentLaunch.HasFlag("-sector17-rust-player")||
            RustEnvironmentLaunch.HasFlag("-sector17-rust-player-check");

        void RegisterPlayerInteractives()
        {
            var car=pickup.GetComponent<RustRangeInteractable>();if(!car)car=pickup.gameObject.AddComponent<RustRangeInteractable>();
            car.Type=RustRangeInteractable.Kind.Vehicle;car.Title="Пикап";car.Car=pickup;
            var metal=pickup.GetComponent<SurfaceMaterialTag>();if(!metal)metal=pickup.gameObject.AddComponent<SurfaceMaterialTag>();
            metal.Material=RustSurface.Metal;
            var hearth=camp.GetComponent<RustRangeInteractable>();if(!hearth)hearth=camp.gameObject.AddComponent<RustRangeInteractable>();
            hearth.Type=RustRangeInteractable.Kind.Fire;hearth.Title="Костёр";hearth.Fire=campfire;hearth.Flame=flameSprite;hearth.FireSound=fireAudio;hearth.FireRig=fireRig;
            int inspect=0;
            foreach(var collider in props.GetComponentsInChildren<MeshCollider>())
            {
                if(inspect>=24||collider.GetComponentInParent<RustRangeInteractable>())continue;
                var node=collider.gameObject;
                var surface=node.GetComponent<SurfaceMaterialTag>();if(!surface)surface=node.AddComponent<SurfaceMaterialTag>();
                surface.Material=SurfaceMaterialTag.FromName(node.name+" "+node.transform.parent.name);
                var interact=node.AddComponent<RustRangeInteractable>();interact.Type=RustRangeInteractable.Kind.Inspect;
                interact.Title=surface.Material==RustSurface.Wood?"Бревно":surface.Material==RustSurface.Stone?"Камень":"Объект";
                inspect++;
            }
        }
        Vector3 PlayerSpawn()
        {
            // Prefer a free lane by the actual parked truck, rather than a guessed global coordinate.
            var p=pickup.transform.position;var heading=Quaternion.Euler(0,pickup.transform.eulerAngles.y,0);
            foreach(var local in new[]{new Vector3(-3.6f,0,1.3f),new Vector3(3.6f,0,1.3f),new Vector3(0,0,-5),new Vector3(0,0,5)})
            {
                var at=p+heading*local;at.y=terrain.SampleHeight(at)+terrain.transform.position.y+.09f;
                if(!Physics.CheckCapsule(at+Vector3.up*.39f,at+Vector3.up*1.45f,.34f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return at;
            }
            throw new InvalidOperationException("No safe real spawn beside the pickup");
        }
        void InitializeRangePlayer()
        {
            var prefab=Resources.Load<GameObject>("Sector17/RustPlayer");
            if(!prefab)throw new InvalidOperationException("Real RustPlayer Resources prefab missing");
            RegisterPlayerInteractives();
            var pos=PlayerSpawn();var d=pickup.transform.position-pos;d.y=0;
            var yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            var go=Instantiate(prefab,pos,Quaternion.Euler(0,yaw,0));go.name="Rust | playable survivor";
            rangePlayer=go.GetComponent<RustPlayerController>();
            if(!rangePlayer)throw new InvalidOperationException("Rust player controller missing in prefab");
            rangePlayer.Initialize(gameCamera,terrain,pickup,campfire,RustEnvironmentLaunch.HasFlag("-sector17-rust-player-check"));
            Debug.Log("RUST_PLAYER: actual survivor, same range camera, isolated save-free controls initialized.");
            if(RustEnvironmentLaunch.HasFlag("-sector17-rust-player-check"))StartCoroutine(VerifyRangePlayer());
        }
        IEnumerator VerifyRangePlayer()
        {
            AudioListener.volume=0; // Test-local master only, no user/system volume setting.
            int errors=0;
            void Check(bool ok,string label)
            {if(ok)Debug.Log("RUST_PLAYER OK: "+label);else{errors++;Debug.LogError("RUST_PLAYER FAILED: "+label);}}
            var p=rangePlayer;var s=p.Skills;var c=p.Controller;
            IEnumerator Advance(float seconds,RustPlayerInput input)
            {
                int n=Mathf.CeilToInt(seconds/.025f);
                for(int i=0;i<n;i++){p.Step(input,.025f);yield return null;}
            }
            IEnumerator SettlePose(float seconds)
            {
                // The Animator advances on rendered gameplay time, not the fixture's accumulated skill dt.
                float until=Time.realtimeSinceStartup+seconds;
                do{p.Step(default,Mathf.Clamp(Time.deltaTime,.005f,.05f));yield return null;}
                while(Time.realtimeSinceStartup<until);
            }
            void CheckStandingPose(string label)
            {
                // Verify the live humanoid pose, not just Avatar validity or an Animator bool.
                var a=p.Animator;var state=a.GetCurrentAnimatorStateInfo(0);var clips=a.GetCurrentAnimatorClipInfo(0);
                float idleWeight=0;string names="";
                foreach(var clip in clips){if(clip.clip){names+=clip.clip.name+":"+clip.weight.ToString("F2")+" ";if(clip.clip.name=="Idle_relaxed")idleWeight+=clip.weight;}}
                Vector3 Bone(HumanBodyBones bone){var t=a.GetBoneTransform(bone);return t?p.transform.InverseTransformPoint(t.position):new Vector3(999,999,999);}
                var head=Bone(HumanBodyBones.Head);var hips=Bone(HumanBodyBones.Hips);var left=Bone(HumanBodyBones.LeftFoot);var right=Bone(HumanBodyBones.RightFoot);
                bool stateIdle=state.shortNameHash==Animator.StringToHash("Locomotion")&&!a.IsInTransition(0)&&idleWeight>.80f;
                bool bodyUpright=head.y>1.28f&&head.y<1.92f&&hips.y>.61f&&hips.y<1.23f&&head.y-hips.y>.36f&&
                    left.y>=-.18f&&left.y<.34f&&right.y>=-.18f&&right.y<.34f&&head.y-Mathf.Max(left.y,right.y)>1.10f;
                Debug.Log($"RUST_PLAYER pose {label} stateHash={state.shortNameHash}/{state.fullPathHash} norm={state.normalizedTime:F2} clips={names} idleWeight={idleWeight:F2} trans={a.IsInTransition(0)} grounded={c.isGrounded} animGround={a.GetBool("Grounded")} animSpeed={a.GetFloat("Speed"):F3} head={head} hips={hips} leftFoot={left} rightFoot={right}");
                Check(c.isGrounded&&stateIdle&&bodyUpright&&a.GetFloat("Speed")<.20f,"actual grounded upright Idle_relaxed humanoid pose "+label);
                var feet=p.FootIK;
                float leftError=feet?Vector3.Distance(p.transform.TransformPoint(left),feet.LeftTarget):999;
                float rightError=feet?Vector3.Distance(p.transform.TransformPoint(right),feet.RightTarget):999;
                Debug.Log($"RUST_PLAYER planted {label} callbacks={(feet?feet.Callbacks:0)} solved={(feet?feet.PlantedFrames:0)} weight={(feet?feet.Weight:0):F3} leftAnkleError={leftError:F3} rightAnkleError={rightError:F3} leftGround={(feet?feet.LeftGround:Vector3.zero)} rightGround={(feet?feet.RightGround:Vector3.zero)} pelvisDrop={(feet?feet.PelvisDrop:0):F3}");
                Check(feet&&feet.Callbacks>0&&feet.PlantedFrames>0&&feet.Weight>.85f&&feet.BothGrounded&&
                    leftError<.16f&&rightError<.16f,"actual humanoid foot IK callback solves both ankles onto genuine terrain while idle "+label);
            }
            void Replenish()
            {
                for(int i=0;i<130;i++)s.Step(.1f,false,false);
            }
            IEnumerator Snap(string name)
            {
                if(Application.isBatchMode){Check(false,"visible player screenshot required");yield break;}
                yield return new WaitForEndOfFrame();
                var capture=ScreenCapture.CaptureScreenshotAsTexture();
                if(!capture){Check(false,"actual Game screenshot "+name);yield break;}
                string folder=Path.Combine(Application.temporaryCachePath,"RustPlayerStage6");
                Directory.CreateDirectory(folder);string path=Path.Combine(folder,name+".png");
                File.WriteAllBytes(path,capture.EncodeToPNG());Destroy(capture);Debug.Log("RUST_PLAYER evidence="+path);
            }
            yield return SettlePose(1.45f);yield return new WaitForEndOfFrame();
            CheckStandingPose("initial");
            if(RustEnvironmentLaunch.HasFlag("-sector17-survivor077"))AuditSurvivor077(p,Check);
            Check(c.enabled&&Mathf.Abs(c.height-1.8f)<.01f&&Mathf.Abs(c.radius-.35f)<.01f&&
                Mathf.Abs(c.stepOffset-.35f)<.01f&&Mathf.Abs(c.slopeLimit-45)<.01f,"CharacterController full calibrated dimensions");
            Check(p.Animator&&p.Animator.avatar&&p.Animator.avatar.isValid&&p.Animator.avatar.isHuman&&
                p.Animator.runtimeAnimatorController&&p.Visual.GetComponentsInChildren<SkinnedMeshRenderer>().Length>=2,
                "real imported humanoid avatar, animation controller and distinct head/body meshes");
            Check(p.View==gameCamera&&FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length==1,
                "same scene camera and exactly one audio listener");
            Check(p.Head&&!p.Head.forceRenderingOff&&(p.View.cullingMask&(1<<p.Head.gameObject.layer))==0,"first person camera hides only the dedicated real head layer");
            Check(p.HUD.Scaler.referenceResolution==new Vector2(1920,1080),"real reference-resolution CanvasScaler HUD");
            var bank=p.Footsteps.Bank;bool sound=bank;
            if(sound)
            {
                foreach(RustSurface kind in Enum.GetValues(typeof(RustSurface)))
                {
                    var clips=bank.Surface(kind);sound &= clips!=null&&clips.Length>=2;
                    if(clips!=null)foreach(var clip in clips)sound &= clip&&clip.length>.06f&&clip.frequency>=22050&&clip.channels==1;
                }
                sound &= bank.jump&&bank.landDirt&&bank.landGrass&&bank.sit&&bank.stand&&bank.breathing&&bank.breathingHeavy&&bank.scanner&&bank.heal;
            }
            Check(sound,"six real imported surface banks and nine player recordings");
            p.ToggleFlashlight();Check(p.FlashlightOn,"L toggles actual volumetric flashlight");
            var lamp=p.Flashlight;var priorView=p.View;int priorMask=priorView.cullingMask;
            var firstLight=lamp.transform.position;var firstAim=lamp.transform.forward;
            p.ToggleView();yield return null;
            Check(p.ThirdPerson&&!p.Head.forceRenderingOff&&(p.View.cullingMask&(1<<p.Head.gameObject.layer))!=0,"C restores head layer in third-person actual avatar");
            Check(lamp.enabled&&lamp.transform.IsChildOf(p.transform)&&!lamp.transform.IsChildOf(p.View.transform)&&
                Vector3.Dot(lamp.transform.position-p.transform.position,p.transform.forward)>.35f&&
                Vector3.Distance(lamp.transform.position,firstLight)<.09f&&Vector3.Dot(lamp.transform.forward,firstAim)>.99f&&
                p.View==priorView&&p.View.cullingMask==(priorMask|(1<<p.Head.gameObject.layer)),
                "real flashlight remains forward of player with unchanged aim, scene camera and culling when C changes view");
            var lampData=lamp.GetComponent<HDAdditionalLightData>();
            Check(lamp.lightUnit==LightUnit.Lumen&&Mathf.Abs(lamp.intensity-650f)<1f&&lampData&&
                lampData.volumetricDimmer>=.30f&&lampData.volumetricDimmer<=.40f,"actual flashlight uses calibrated 650 lumen beam and restrained volumetrics");
            yield return Snap("ThirdPerson");
            p.ToggleView();

            // Probe a genuine open corridor on the existing terrain for deterministic
            // locomotion checks. Do not remove trees, obstacles or change range layout.
            var start=p.transform.position;
            Vector3 away=Vector3.ProjectOnPlane(start-pickup.transform.position,Vector3.up).normalized;
            bool lane=false;
            Quaternion flat=Quaternion.Euler(0,pickup.transform.eulerAngles.y,0);
            foreach(float side in new[]{-1f,1f})
            foreach(float offset in new[]{4.5f,7f,10f})
            foreach(float sign in new[]{1f,-1f})
            {
                if(lane)continue;
                var origin=pickup.transform.position+flat*new Vector3(side*offset,0,sign*8);
                var dir=flat*Vector3.forward*sign;
                bool clear=true;
                for(int n=0;n<=13;n++)
                {
                    var q=origin+dir*n*1.35f;
                    q.y=terrain.SampleHeight(q)+terrain.transform.position.y+.10f;
                    if(!p.InRange(q)||Physics.CheckCapsule(q+Vector3.up*.39f,q+Vector3.up*1.46f,.34f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){clear=false;break;}
                    if(n==0)origin=q;
                }
                if(clear){start=origin;away=dir;lane=true;}
            }
            Check(lane,"found physically clear real terrain lane for movement test");
            p.Warp(start,Mathf.Atan2(away.x,away.z)*Mathf.Rad2Deg);
            yield return Advance(.16f,default);
            var before=p.transform.position;
            yield return Advance(.85f,new RustPlayerInput{Move=Vector2.up});
            float traveled=Vector3.ProjectOnPlane(p.transform.position-before,Vector3.up).magnitude;
            Check(traveled>2.2f&&traveled<4.2f,"real walking speed near 4.2 m/s");
            float e=s.Energy;before=p.transform.position;
            yield return Advance(.80f,new RustPlayerInput{Move=Vector2.up,Sprint=true});
            float sprint=Vector3.ProjectOnPlane(p.transform.position-before,Vector3.up).magnitude;
            Check(sprint>3.1f&&sprint<6.2f&&e-s.Energy>3.5f&&e-s.Energy<5.7f,
                "real 6.8 m/s sprint drains 6 energy/s");
            Check(p.Footsteps.StepCount>0&&p.Footsteps.LastFootstep,"actual travel emitted a licensed surface recording");
            yield return Advance(.1f,new RustPlayerInput{Crouch=true});
            Check(p.Crouched&&Mathf.Abs(c.height-1)<.01f,"Ctrl crouches actual capsule to one metre");
            yield return Advance(.1f,default);
            Check(!p.Crouched&&Mathf.Abs(c.height-1.8f)<.01f,"standing restores calibrated capsule");
            Replenish();e=s.Energy;float y=p.transform.position.y;p.Step(new RustPlayerInput{Jump=true},.025f);
            yield return Advance(.20f,default);
            Check(p.transform.position.y>y+.22f&&e-s.Energy>=7.9f,"Space spends eight energy and performs physical jump");
            yield return Advance(1.0f,default);
            Replenish();e=s.Energy;before=p.transform.position;
            p.Step(new RustPlayerInput{Dash=true,Move=Vector2.up},.025f);
            yield return Advance(.14f,new RustPlayerInput{Move=Vector2.up});
            Check(e-s.Energy>=24.9f&&s.DashCooldown>3f&&Vector3.Distance(before,p.transform.position)>1.1f,
                "Q dash physically moves and costs 25 with four-second cooldown");
            yield return Advance(.32f,default);

            // The real parked car and its colliders anchor the scan and entry test.
            bool doorAim=false;
            var carFlat=Quaternion.Euler(0,pickup.transform.eulerAngles.y,0);
            foreach(var offset in new[]{new Vector3(-2.7f,0,.3f),new Vector3(2.7f,0,.3f),new Vector3(-2.1f,0,-.8f),new Vector3(2.1f,0,-.8f)})
            {
                var at=pickup.transform.position+carFlat*offset;
                at.y=terrain.SampleHeight(at)+terrain.transform.position.y+.07f;
                if(Physics.CheckCapsule(at+Vector3.up*.39f,at+Vector3.up*1.43f,.34f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                var look=pickup.transform.position-at;look.y=0;
                p.Warp(at,Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg);Physics.SyncTransforms();
                var hit=p.Vehicle.Find(p.View);
                if(hit&&hit.Car==pickup){doorAim=true;break;}
            }
            Check(doorAim,"actual player view can target the physical pickup from a safe nearby position");
            yield return Advance(.18f,default);
            Replenish();e=s.Energy;p.Step(new RustPlayerInput{Scanner=true},.025f);
            yield return Advance(.16f,default);
            Check(s.ScannerRemaining>4.5f&&s.ScannerCooldown>7f&&e-s.Energy>=29.9f&&p.HUD.ScannerNearby>=1,
                "V scans actual registered objects within 35 m for 5 s; 30 cost/8 s cooldown");
            yield return Snap("Scanner");
            Replenish();s.Hurt(38,true,true);e=s.Energy;float hp=s.Health;
            p.Step(new RustPlayerInput{Heal=true},.025f);
            Check(s.Health>=hp+24.9f&&!s.Bleeding&&!s.Slowed&&e-s.Energy>=44.9f&&s.HealCooldown>11,
                "X heals 25 and clears slow/bleed; 45 cost/12 s cooldown");
            // Use E through the same range ray, not direct SetDriver in the fixture.
            p.Step(new RustPlayerInput{Interact=true},.025f);
            yield return Advance(.25f,default);
            Check(p.Vehicle.Occupied==pickup&&!c.enabled&&p.HUD.CarPanelVisible,"E enters via actual car interaction and HUD shows driving");
            Check(!p.FlashlightOn,"entering car disables physical handheld flashlight");
            if(p.Vehicle.Driving)
            {
                if(RustEnvironmentLaunch.HasFlag("-sector17-survivor077"))yield return CaptureSurvivor077(p,true,Check);
                yield return Advance(1.1f,new RustPlayerInput{Move=Vector2.up});
                Check(pickup.SpeedKmh>5,"occupied real WheelCollider truck moves under WASD");
                if(RustEnvironmentLaunch.HasFlag("-sector17-rust-audio-range-check"))
                {
                    bool heard=false;RustRoadRollingAudio rolling=null;
                    // Sample the real ongoing physical drive for up to another .65 sec if its first contact survey
                    // has not yet qualified. Never invent grounded/contact values or bypass the audio component.
                    for(int i=0;i<7;i++)
                    {
                        rolling=pickup.GetComponent<RustRoadRollingAudio>();
                        heard=rolling&&rolling.GroundedWheelCount>0&&rolling.LooseWheelCount>0&&rolling.ContactFraction>0&&
                            rolling.RollingSource&&rolling.RollingSource.isPlaying&&rolling.RollingSource.volume>.001f;
                        if(heard)break;
                        if(i<6)yield return Advance(.10f,new RustPlayerInput{Move=Vector2.up});
                    }
                    var playerSource=rolling?rolling.RollingSource:null;
                    Debug.Log($"RUST_PLAYER wheel rolling proof exists={rolling!=null} enabled={(rolling&&rolling.enabled)} configured={(rolling&&rolling.Configured)} authoredWheels={(rolling?rolling.WheelCount:0)} clip={(playerSource&&playerSource.clip?playerSource.clip.name:"none")} speed={pickup.SpeedKmh:F2} sampled={(rolling?rolling.SurveySpeed:0):F2} grounded={(rolling?rolling.GroundedWheelCount:0)} loose={(rolling?rolling.LooseWheelCount:0)} fraction={(rolling?rolling.ContactFraction:0):F3} target={(rolling?rolling.TargetGain:0):F4} volume={(playerSource?playerSource.volume:0):F4} source={playerSource} playing={(playerSource&&playerSource.isPlaying)}");
                    Check(heard,"real moving WheelHit loose terrain activates actual recorded gravel layer");
                    var motor=pickup.GetComponent<RustCarAudio>();
                    Check(motor&&motor.EngineRunning&&motor.EngineIdle&&motor.EngineHigh&&motor.EngineIdle.clip&&motor.EngineHigh.clip&&
                        motor.EngineIdle.isPlaying&&motor.EngineHigh.isPlaying,
                        "range occupied physical pickup drives the original recorded engine layers alongside rolling");
                }
                yield return Snap("Driver");
                for(int i=0;i<180&&pickup.SpeedKmh>2;i++){p.Step(new RustPlayerInput{Jump=true},.025f);yield return null;}
                p.Step(new RustPlayerInput{Interact=true},.025f);yield return Advance(.18f,default);
                Check(!p.Vehicle.Driving&&c.enabled&&p.InRange(p.transform.position),"safe E exit restores grounded capsule");
                if(RustEnvironmentLaunch.HasFlag("-sector17-rust-audio-range-check")){
                    var motor=pickup.GetComponent<RustCarAudio>();
                    Check(motor&&!motor.EngineRunning&&motor.EngineIdle&&!motor.EngineIdle.isPlaying&&motor.EngineHigh&&!motor.EngineHigh.isPlaying,
                        "safe E exit stops both actual existing recorded engine layers");
                }
            }

            Replenish();s.TryConsumeEnergy(20);s.Step(1.48f,false,false);
            var waitEnergy=s.Energy;s.Step(.50f,false,false);
            Check(waitEnergy<81&&s.Energy>84&&s.Energy<87,"energy waits 1.5 s then regenerates about 12/s");
            var firePoint=campfire.transform.position+Vector3.right*2.7f;
            firePoint.y=terrain.SampleHeight(firePoint)+terrain.transform.position.y+.07f;
            if(fireRig&&!fireRig.IsLit)fireRig.SetLit(true);
            p.Warp(firePoint,0);yield return Advance(.16f,default);
            Check(p.NearFire,"actual lit campfire provides nearby warmth condition");
            Replenish();s.TryConsumeEnergy(30);s.Step(1.5f,false,false);e=s.Energy;s.Step(.5f,p.NearFire,false);
            Check(s.Energy-e>8.6f,"lit campfire increases regeneration to 18/s");
            // Aim through the real player's normal raycast at the actual low scanned fire bed.
            // Find an unobstructed, grounded side; E must toggle the whole rig, not just its Light.
            float savedFirePitch=Mathf.DeltaAngle(0,p.View.transform.eulerAngles.x);
            RustRangeInteractable targetFire=null;
            Vector3 targetPoint=fireRig.transform.position+Vector3.up*.14f;
            for(int i=0;i<12&&!targetFire;i++)
            {
                Vector3 side=Quaternion.Euler(0,i*30f,0)*Vector3.forward;
                var feet=fireRig.transform.position+side*2.2f;
                feet.y=terrain.SampleHeight(feet)+terrain.transform.position.y+.07f;
                if(Physics.CheckCapsule(feet+Vector3.up*.39f,feet+Vector3.up*1.45f,.34f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                Vector3 towards=Vector3.ProjectOnPlane(targetPoint-feet,Vector3.up).normalized;
                p.Warp(feet,Mathf.Atan2(towards.x,towards.z)*Mathf.Rad2Deg);
                Vector3 eyePoint=feet+towards*.32f+Vector3.up*RustPlayerController.EyeHeight;
                float wantedPitch=Mathf.DeltaAngle(0,Quaternion.LookRotation(targetPoint-eyePoint,Vector3.up).eulerAngles.x);
                float currentPitch=Mathf.DeltaAngle(0,p.View.transform.eulerAngles.x);
                p.Step(new RustPlayerInput{Look=new Vector2(0,currentPitch-wantedPitch)},.025f);
                yield return null;
                var interact=p.Vehicle.Find(p.View);
                if(interact&&interact.FireRig==fireRig)targetFire=interact;
            }
            Check(targetFire&&targetFire.FireRig==fireRig,"E ray targets exact scanned RustCampfire");
            if(targetFire)
            {
                p.Step(new RustPlayerInput{Interact=true},.025f);yield return Advance(.10f,default);
                Check(!fireRig.IsLit&&!fireRig.Crackle.isPlaying&&!fireRig.Glow.enabled&&!p.NearFire,"E extinguishes exactly one flame/audio/light rig and warmth");
                p.Step(new RustPlayerInput{Interact=true},.025f);yield return Advance(.15f,default);
                Check(fireRig.IsLit&&fireRig.Crackle.isPlaying&&fireRig.Glow.enabled&&p.NearFire,"E relights the whole real rig, without a second source");
                if(RustEnvironmentLaunch.HasFlag("-sector17-survivor077"))yield return CaptureSurvivor077(p,false,Check);
            }
            // Restore the exact previous camera pitch/position before the .50 grounded pose assertions.
            float nowPitch=Mathf.DeltaAngle(0,p.View.transform.eulerAngles.x);
            p.Step(new RustPlayerInput{Look=new Vector2(0,nowPitch-savedFirePitch)},.025f);
            p.Warp(firePoint,0);yield return Advance(.16f,default);
            yield return Snap("FirstPerson");
            // Return to a physically clear part of the actual range, away from the campfire's hot highlights.
            // Do not disable authored lights, change exposure, or manipulate the avatar for the screenshot.
            Vector3 calm=start;bool calmFound=false;
            foreach(float radius in new[]{24f,33f,42f})
            for(int i=0;i<8;i++)
            {
                if(calmFound)continue;
                var dir=Quaternion.Euler(0,i*45,0)*Vector3.forward;
                var at=campfire.transform.position+dir*radius;
                at.y=terrain.SampleHeight(at)+terrain.transform.position.y+.10f;
                if(!p.InRange(at)||Vector3.Distance(at,pickup.transform.position)<12f||
                    Physics.CheckCapsule(at+Vector3.up*.39f,at+Vector3.up*1.46f,.34f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                Vector3 t=at-terrain.transform.position;var td=terrain.terrainData;
                if(td.GetSteepness(t.x/td.size.x,t.z/td.size.z)>19f)continue;
                calm=at;calmFound=true;
            }
            Check(calmFound&&Vector3.Distance(calm,campfire.transform.position)>20f,"real clear body-view location outside direct campfire spill");
            p.Warp(calm,Mathf.Atan2(away.x,away.z)*Mathf.Rad2Deg);
            yield return SettlePose(2.05f);yield return new WaitForEndOfFrame();
            CheckStandingPose("after car, warp and campfire");
            // Real normal look input, then wait for LateUpdate to place the live camera and pose.
            float priorBodyPitch=Mathf.DeltaAngle(0,p.View.transform.eulerAngles.x); // Apply a normal look delta to the same absolute target after previous interaction.
            p.Step(new RustPlayerInput{Look=new Vector2(0,priorBodyPitch-76f)},.025f);yield return new WaitForEndOfFrame();
            bool bodyVisible=false;
            foreach(var renderer in p.Visual.GetComponentsInChildren<SkinnedMeshRenderer>())
                if(renderer!=p.Head&&renderer.enabled&&!renderer.forceRenderingOff&&(p.View.cullingMask&(1<<renderer.gameObject.layer))!=0)bodyVisible=true;
            float downDot=Vector3.Dot(p.View.transform.forward,Vector3.down);
            bool headCulled=(p.View.cullingMask&(1<<p.Head.gameObject.layer))==0;
            var left=p.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);var right=p.Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            var lv=left?p.View.WorldToViewportPoint(left.position):new Vector3(-1,-1,-1);
            var rv=right?p.View.WorldToViewportPoint(right.position):new Vector3(-1,-1,-1);
            bool InView(Vector3 v)=>v.z>p.View.nearClipPlane&&v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1;
            bool footFrustum=InView(lv)&&lv.y<.65f||InView(rv)&&rv.y<.65f;
            Debug.Log($"RUST_PLAYER body view third={p.ThirdPerson} downDot={downDot:F3} body={bodyVisible} headCulled={headCulled} mask={p.View.cullingMask} headLayer={p.Head.gameObject.layer} grounded={c.isGrounded} idle={p.Animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion")} leftFoot={lv} rightFoot={rv} camera={p.View.transform.position}");
            Check(!p.ThirdPerson&&downDot>.95f&&bodyVisible&&headCulled&&footFrustum,
                "ordinary first-person downward look keeps real body renderable, feet in camera frustum and hides only local head");
            yield return Snap("BodyLookDown");
            if(RustEnvironmentLaunch.HasFlag("-sector17-rust-audio-range-check"))yield return VerifyRangeAudio(p,Check);
            Debug.Log("RUST_PLAYER CHECK Errors: "+errors);
            Application.Quit(errors==0?0:1);
        }
    }
}