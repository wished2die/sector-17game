using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Sector17
{
    public struct RustPlayerInput
    {
        public Vector2 Move,Look;
        public bool Sprint,Crouch,Jump,Interact,Camera,Light,Dash,Scanner,Heal,ResetVehicle;
    }

    [RequireComponent(typeof(CharacterController),typeof(PlayerSkillsSystem),typeof(VehicleEnterExit))]
    public sealed class RustPlayerController : MonoBehaviour
    {
        public const float StandingHeight=1.8f,CrouchingHeight=1f,EyeHeight=1.65f;
        public const float WalkSpeed=4.2f,SprintSpeed=6.8f;
        [SerializeField] GameObject visual;
        [SerializeField] Animator animator;
        [SerializeField] Renderer head;
        CharacterController cc;
        Camera view;
        Terrain terrain;
        Light campfire,flash;
        HDAdditionalLightData flashData;
        RustHUDController hud;
        RustFootsteps footsteps;
        PlayerSkillsSystem skills;
        VehicleEnterExit vehicle;
        RustRangeInteractable hover;
        readonly Collider[] standHits=new Collider[16];
        readonly RaycastHit[] cameraHits=new RaycastHit[16];
        float yaw,pitch,seatYaw,vertical,eyeHeight=EyeHeight,bob,baseFov=75;
        int headLayer=-1;
        Vector3 dashDirection;
        float statusUntil;
        string status="";
        bool initialized,manual,thirdPerson,crouched,wasGrounded,flashTraced;
        // Presentation-only contact hysteresis: an isolated controller contact miss must not start a jump animation.
        static readonly int LocoState=Animator.StringToHash("Base Layer.Locomotion");
        static readonly int LocoShort=Animator.StringToHash("Locomotion");
        bool animationGrounded=true;
        float animationAirTime,animationActionTime,animationRestTime;
        public CharacterController Controller=>cc;
        public PlayerSkillsSystem Skills=>skills;
        public VehicleEnterExit Vehicle=>vehicle;
        public RustFootsteps Footsteps=>footsteps;
        public Camera View=>view;
        public Renderer Head=>head;
        public GameObject Visual=>visual;
        public Animator Animator=>animator;
        public RustPlayerFootIK FootIK {get;private set;}
        public bool CanPlantIdleFeet=>initialized&&wasGrounded&&animationGrounded&&!crouched&&!vehicle.Driving&&GroundSpeed<.25f;
        public bool ThirdPerson=>thirdPerson;
        public bool Crouched=>crouched;
        public bool FlashlightOn=>flash&&flash.enabled;
        public Light Flashlight=>flash;
        public bool NearFire=>campfire&&campfire.enabled&&Vector3.Distance(campfire.transform.position,transform.position)<6f;
        public float GroundSpeed {get;private set;}
        public string Prompt=>vehicle&&vehicle.Driving?"[E] Выйти   [F/L] Фары   [C] Камера":
            hover?hover.Prompt:statusUntil>Time.unscaledTime?status:"";
        public RustHUDController HUD=>hud;

        public void ConfigurePrefab(GameObject import,Animator rig,Renderer localHead)
        {visual=import;animator=rig;head=localHead;}
        void Awake()
        {
            cc=GetComponent<CharacterController>();skills=GetComponent<PlayerSkillsSystem>();
            vehicle=GetComponent<VehicleEnterExit>();
            footsteps=GetComponent<RustFootsteps>();if(!footsteps)footsteps=gameObject.AddComponent<RustFootsteps>();
            cc.height=StandingHeight;cc.radius=.35f;cc.stepOffset=.35f;cc.slopeLimit=45f;
            cc.center=Vector3.up*(StandingHeight*.5f);cc.skinWidth=.035f;cc.minMoveDistance=0;
        }
        public void Initialize(Camera camera,Terrain land,RustCarController pickup,Light fire,bool testMode=false)
        {
            if(!camera||!land||!pickup||!visual||!animator||!head||!animator.avatar||!animator.avatar.isValid||
                !animator.runtimeAnimatorController)throw new System.InvalidOperationException("Rust player prefab missing the real imported survivor rig/renderer/controller.");
            headLayer=LayerMask.NameToLayer("PlayerHead");
            if(headLayer<0||head.gameObject.layer!=headLayer)throw new System.InvalidOperationException("Rust player head requires the dedicated PlayerHead layer.");
            view=camera;view.nearClipPlane=.03f;terrain=land;campfire=fire;manual=testMode;baseFov=75;
            animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            animator.SetFloat("Speed",0);animator.SetBool("Grounded",true);animator.SetBool("Crouched",false);animator.SetBool("Driving",false);
            animator.Play(LocoState,0,0); // Spawn into the authored Idle blend, not a stale jump/sit pose.
            FootIK=animator.GetComponent<RustPlayerFootIK>();if(!FootIK)FootIK=animator.gameObject.AddComponent<RustPlayerFootIK>();
            FootIK.Initialize(this,animator); // OnAnimatorIK must run on the SAME GameObject as the real Animator.
            // Do not create a second camera or audio listener.
            var lamp=new GameObject("Rust player | volumetric flashlight");
            // The emitter belongs to the player, never the chase camera. Its actual eye/aim pose is set in RotateCamera.
            lamp.transform.SetParent(transform,false);
            flash=lamp.AddComponent<Light>();flash.type=LightType.Spot;flash.color=new Color(.91f,.95f,1);
            flash.lightUnit=LightUnit.Lumen;flash.intensity=650;flash.range=22;flash.spotAngle=53;
            flash.shadows=LightShadows.Soft;flash.enabled=false;
            flashData=lamp.GetComponent<HDAdditionalLightData>();if(!flashData)flashData=lamp.AddComponent<HDAdditionalLightData>();
            flashData.volumetricDimmer=.35f;flashData.includeForRayTracing=true;
            var importedAudio=RustPlayerAudioBank.Current;
            if(!importedAudio)throw new System.InvalidOperationException("Real RustPlayerAudioBank is missing; do not silently substitute audio.");
            footsteps.Initialize(importedAudio);
            vehicle.Initialize(this,pickup);
            if(!manual) VehicleSpawnerManager.Create(terrain.transform.parent).player=transform;
            hud=gameObject.AddComponent<RustHUDController>();hud.Initialize(this);
            yaw=transform.eulerAngles.y;pitch=0;RotateCamera();
            initialized=true;
            if(manual)Application.runInBackground=true; // Visible automated range test only.
            if(!manual){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
        }
        public void Status(string text){status=text??"";statusUntil=Time.unscaledTime+2.6f;}
        public bool InRange(Vector3 p)
        {
            if(!terrain||!terrain.terrainData)return false;
            var t=terrain.transform.position;var s=terrain.terrainData.size;
            return p.x>=t.x+.4f&&p.z>=t.z+.4f&&p.x<=t.x+s.x-.4f&&p.z<=t.z+s.z-.4f;
        }
        public void Warp(Vector3 position,float direction)
        {
            bool enabled=cc.enabled;if(enabled)cc.enabled=false;
            transform.SetPositionAndRotation(position,Quaternion.Euler(0,direction,0));
            yaw=direction;seatYaw=0;vertical=-1;eyeHeight=EyeHeight;
            animationAirTime=0;animationRestTime=0;animationGrounded=true;
            cc.height=StandingHeight;cc.center=Vector3.up*(StandingHeight*.5f);crouched=false;
            if(!vehicle.Driving){cc.enabled=true;Physics.SyncTransforms();}
            RotateCamera();
        }
        public void SetDrivingPose(bool occupied,float heading)
        {
            yaw=heading;seatYaw=0;pitch=0;crouched=false;vertical=0;
            animationRestTime=0;animationAirTime=0;animationGrounded=true;
            animationActionTime=occupied?0:1.10f; // Honor the real stand-up clip before idle recovery after exiting.
            animator.SetBool("Driving",occupied);animator.SetBool("Grounded",true);
            animator.SetFloat("Speed",0);if(occupied&&flash)flash.enabled=false;RotateCamera();
        }
        public void ToggleView(){thirdPerson=!thirdPerson;RotateCamera();}
        public void ToggleFlashlight()
        {
            if(vehicle.Driving){vehicle.Occupied.ToggleHeadlights();return;}
            flash.enabled=!flash.enabled;
        }
        public void UseInteraction()
        {
            if(vehicle.Driving){vehicle.TryExit();return;}
            RotateCamera();
            hover=vehicle.Find(view);
            if(hover){animationActionTime=1.15f;animator.SetTrigger("Interact");hover.Interact(this);}
        }
        bool CanStand()
        {
            int n=Physics.OverlapCapsuleNonAlloc(transform.position+Vector3.up*.40f,
                transform.position+Vector3.up*1.44f,.35f,standHits,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            if(n>=standHits.Length)return false;
            for(int i=0;i<n;i++)if(standHits[i]&&!standHits[i].transform.IsChildOf(transform))return false;
            return true;
        }
        bool ControlCrouch(bool held)
        {
            if(held)crouched=true;else if(crouched&&CanStand())crouched=false;
            float target=crouched?CrouchingHeight:StandingHeight;
            if(Mathf.Abs(cc.height-target)>.01f){cc.height=target;cc.center=Vector3.up*target*.5f;}
            return crouched;
        }
        RustPlayerInput ReadInput()
        {
            RustPlayerInput i=default;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;var m=Mouse.current;
            if(k!=null)
            {
                i.Move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                i.Sprint=k.leftShiftKey.isPressed||k.rightShiftKey.isPressed;
                i.Crouch=k.leftCtrlKey.isPressed||k.rightCtrlKey.isPressed;
                i.Jump=vehicle.Driving?k.spaceKey.isPressed:k.spaceKey.wasPressedThisFrame;
                i.Interact=k.eKey.wasPressedThisFrame;i.Camera=k.cKey.wasPressedThisFrame;
                i.Light=k.lKey.wasPressedThisFrame || (vehicle.Driving && k.fKey.wasPressedThisFrame);i.Dash=k.qKey.wasPressedThisFrame;i.Scanner=k.vKey.wasPressedThisFrame;
                i.Heal=k.xKey.wasPressedThisFrame;i.ResetVehicle=k.rKey.wasPressedThisFrame;
            }
            if(m!=null)i.Look=m.delta.ReadValue()*.085f;
#elif ENABLE_LEGACY_INPUT_MANAGER
            i.Move=new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"));
            i.Look=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*1.8f;
            i.Sprint=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            i.Crouch=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl);
            i.Jump=vehicle.Driving?Input.GetKey(KeyCode.Space):Input.GetKeyDown(KeyCode.Space);
            i.Interact=Input.GetKeyDown(KeyCode.E);i.Camera=Input.GetKeyDown(KeyCode.C);i.Light=Input.GetKeyDown(KeyCode.L)||(vehicle.Driving && Input.GetKeyDown(KeyCode.F));
            i.Dash=Input.GetKeyDown(KeyCode.Q);i.Scanner=Input.GetKeyDown(KeyCode.V);i.Heal=Input.GetKeyDown(KeyCode.X);
            i.ResetVehicle=Input.GetKeyDown(KeyCode.R);
#endif
            return i;
        }
        void Update(){if(initialized&&!manual)Step(ReadInput(),Mathf.Min(.05f,Time.deltaTime));}
        public void Step(RustPlayerInput input,float dt)
        {
            if(!initialized||dt<=0||skills.Health<=0)return;
            dt=Mathf.Min(.10f,dt);
            if(input.Camera)ToggleView();
            if(input.Light)ToggleFlashlight();
            if(input.Interact)UseInteraction();
            pitch=Mathf.Clamp(pitch-input.Look.y,-78,78);
            if(vehicle.Driving)
            {
                seatYaw=Mathf.Clamp(seatYaw+input.Look.x,-105,105);
                vehicle.Drive(input.Move,input.Jump,false,input.ResetVehicle);
                skills.Step(dt,NearFire,false);GroundSpeed=0;
                animator.SetBool("Driving",true);footsteps.Tick(0,false,false,false,skills.Energy,true);
                return;
            }
            yaw+=input.Look.x;transform.rotation=Quaternion.Euler(0,yaw,0);
            ControlCrouch(input.Crouch);
            bool grounded=cc.isGrounded||wasGrounded;
            var movement=Vector2.ClampMagnitude(input.Move,1);
            var desired=transform.right*movement.x+transform.forward*movement.y;
            bool sprint=input.Sprint&&!crouched&&grounded&&movement.sqrMagnitude>.1f&&
                skills.TryConsumeEnergy(6*dt);
            if(input.Dash&&skills.TryDash())
            {dashDirection=desired.sqrMagnitude>.001f?desired.normalized:transform.forward;animationActionTime=1.15f;animator.SetTrigger("Dash");footsteps.Dash();}
            if(input.Scanner&&skills.TryScanner()){footsteps.Scan();Status("Сканер: объекты в радиусе 35 м");}
            if(input.Heal&&skills.TryHeal()){footsteps.Heal();Status("Лечение: +25 HP");}
            if(grounded&&vertical<0)vertical=-1.8f;
            bool jumped=input.Jump&&grounded&&!crouched&&skills.TryConsumeEnergy(8);
            if(jumped)
            {vertical=5.1f;grounded=false;wasGrounded=false;animationActionTime=.85f;animator.SetTrigger("Jump");footsteps.Jump();}
            vertical-=14.8f*dt;
            float speed=crouched?2.1f:sprint?SprintSpeed:WalkSpeed;
            if(skills.Slowed)speed*=.63f;
            Vector3 motion=(skills.DashRemaining>0?dashDirection*12.5f:desired*speed)*dt;
            var before=transform.position;float fallVelocity=vertical;
            if(!InRange(before+motion))motion=Vector3.zero;
            var flags=cc.Move(motion+Vector3.up*vertical*dt);
            wasGrounded=(flags&CollisionFlags.Below)!=0||cc.isGrounded;
            if(wasGrounded&&!grounded)
            {
                footsteps.Landing();if(!animationGrounded)animationActionTime=Mathf.Max(animationActionTime,.75f);
                if(fallVelocity< -10f)skills.Hurt((-fallVelocity-9f)*3.5f,fallVelocity< -14f,fallVelocity< -13f);
                vertical=-1.8f;
            }
            if((flags&CollisionFlags.Above)!=0&&vertical>0)vertical=0;
            float metres=Vector3.ProjectOnPlane(transform.position-before,Vector3.up).magnitude;
            GroundSpeed=metres/dt;bool exert=sprint||skills.DashRemaining>0;
            skills.Step(dt,NearFire,exert);
            UpdateMotionAnimation(movement,dt,jumped);
            bob=wasGrounded&&metres>.001f?bob+metres*(crouched?5.8f:4.1f):Mathf.Lerp(bob,0,dt*7);
            footsteps.Tick(metres,wasGrounded,sprint,crouched,skills.Energy,false);
            hover=vehicle.Find(view);
        }
        void UpdateMotionAnimation(Vector2 move,float dt,bool jumped)
        {
            // Physics is untouched. Ignore transient non-grounded signals only for the visual state machine.
            if(wasGrounded){animationAirTime=0;animationGrounded=true;}
            else if(jumped){animationAirTime=.15f;animationGrounded=false;}
            else if((animationAirTime+=dt)>.12f)animationGrounded=false;
            animationActionTime=Mathf.Max(0,animationActionTime-dt);
            bool still=move.sqrMagnitude<.001f&&skills.DashRemaining<=0&&GroundSpeed<.6f;
            animator.SetFloat("Speed",still?0:GroundSpeed,.09f,dt);
            animator.SetBool("Grounded",animationGrounded);animator.SetBool("Crouched",crouched);animator.SetBool("Driving",false);
            if(wasGrounded&&animationGrounded&&!crouched&&still&&animationActionTime<=0)
            {
                animationRestTime+=dt;
                if(animationRestTime>.28f)
                {
                    var state=animator.GetCurrentAnimatorStateInfo(0);
                    bool transitioning=animator.IsInTransition(0);
                    bool goingToLoco=transitioning&&animator.GetNextAnimatorStateInfo(0).shortNameHash==LocoShort;
                    if(!goingToLoco&&(state.shortNameHash!=LocoShort||transitioning))
                    {
                        // A one-shot exit-time condition may have been missed while the capsule was settling.
                        // Return through a real authored clip transition, once, only once genuinely grounded at rest.
                        animator.ResetTrigger("Jump");animator.ResetTrigger("Dash");animator.ResetTrigger("Interact");
                        animator.CrossFadeInFixedTime(LocoState,.14f,0);
                    }
                    animationRestTime=0;
                }
            }
            else animationRestTime=0;
        }
        void LateUpdate()
        {
            if(!initialized)return;
            RotateCamera();
        }
        void RotateCamera()
        {
            if(!view||!cc)return;
            if(vehicle.Driving)
            {
                var car=vehicle.Occupied.transform;
                float heading=car.eulerAngles.y+seatYaw;
                var rotation=Quaternion.Euler(pitch,heading,0);
                Vector3 seat=car.TransformPoint(vehicle.Occupied is RustVehiclePhysics fleet ? fleet.driverEye : new Vector3(-.3888f,.70f,-.25f));
                transform.SetPositionAndRotation(seat-Vector3.up*1.05f,Quaternion.Euler(0,car.eulerAngles.y,0));
                view.transform.SetPositionAndRotation(thirdPerson?SafeCamera(seat,seat-rotation*Vector3.forward*5.2f+Vector3.up*1.4f,car):seat,rotation);
                if(thirdPerson)view.transform.LookAt(car.position+Vector3.up*.3f);
            }
            else
            {
                eyeHeight=Mathf.MoveTowards(eyeHeight,crouched?.88f:EyeHeight,Time.deltaTime*6f);
                var rotation=Quaternion.Euler(pitch,yaw,0);
                Vector3 eye=transform.position+transform.forward*.32f+Vector3.up*(eyeHeight+Mathf.Sin(bob)*(GroundSpeed>.25f?.028f:0));
                // A gentle first-person eye clearance when looking steeply down keeps the real rig's
                // shoulder/backpack out of the near plane while retaining feet in the lower view.
                // The backpack, head, animations and third-person camera are not modified.
                float downClearance=.16f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(30f,75f,pitch));
                Vector3 firstEye=eye+transform.forward*downClearance;
                view.transform.SetPositionAndRotation(thirdPerson?SafeCamera(eye,eye-rotation*Vector3.forward*3.6f+Vector3.up*.25f,null):firstEye,rotation);
                // The lamp stays beyond the body silhouette, even with steep look-down; it does not illuminate the player from behind.
                if(flash)flash.transform.SetPositionAndRotation(eye+transform.forward*.12f+rotation*new Vector3(.10f,-.08f,.24f),rotation);
            }
            head.forceRenderingOff=false;
            if(headLayer>=0){int bit=1<<headLayer;if(thirdPerson)view.cullingMask|=bit;else view.cullingMask&=~bit;}
            if(visual&&!visual.activeSelf)visual.SetActive(true);
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,baseFov+(skills.DashRemaining>0?10:0),1-Mathf.Exp(-11*Time.unscaledDeltaTime));
            if(flashData&&flashTraced!=HdrpNativeRayTracing.Enabled)
            {flashTraced=HdrpNativeRayTracing.Enabled;HdrpWorldLighting.UpdateTracedShadows(flashData,flashTraced);}
        }
        Vector3 SafeCamera(Vector3 from,Vector3 desired,Transform car)
        {
            var d=desired-from;float len=d.magnitude;if(len<.02f)return desired;
            int n=Physics.SphereCastNonAlloc(from,.16f,d/len,cameraHits,len,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=n>=cameraHits.Length?.20f:len;
            for(int i=0;i<n;i++)
            {
                var h=cameraHits[i];if(!h.collider||h.collider.transform.IsChildOf(transform)||
                    car&&h.collider.transform.IsChildOf(car))continue;
                nearest=Mathf.Min(nearest,Mathf.Max(.08f,h.distance-.12f));
            }
            return from+d/len*nearest;
        }
        void OnDestroy()
        {
            if(view&&headLayer>=0)view.cullingMask|=1<<headLayer;
            if(flash)Destroy(flash.gameObject);
            if(!manual){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        }
    }
}
