using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        void VerifySprintRecovery()
        {
            bool restart=true,steady=true,charged=true;
            foreach(float dt in new[]{.05f,.025f,1f/120})
            {
                float value=.1f,walkTime=0;
                bool recovering=false;
                charged &= StepSprintStamina(true,dt,80,9,ref value,ref recovering) && value==0 && recovering;
                int sprintTicks=0;
                for(int i=0;i<130;i++)
                {
                    float before=value;
                    if(StepSprintStamina(true,dt,80,9,ref value,ref recovering))
                    {
                        restart &= before>=SprintResumeReserve && walkTime<=SprintResumeReserve/9+dt+.001f;
                        sprintTicks=1;
                        break;
                    }
                    walkTime+=dt;
                }
                restart &= sprintTicks>0;
                while(sprintTicks>0 && sprintTicks<130 && StepSprintStamina(true,dt,80,9,ref value,ref recovering))
                    sprintTicks++;
                steady &= sprintTicks*dt>=.29f && value>0 && value<=dt*9+.001f;
            }
            Check(charged,"sprint recovery: running spends the last points and stops at zero");
            Check(restart,"sprint recovery: held Shift restarts at four restored points without a fixed delay at 20, 40 and 120 fps");
            Check(steady,"sprint recovery: recharge produces a sustained run, not alternating one-frame bursts");
            bool tired=true;float refilled=10;
            bool instant=StepSprintStamina(true,.025f,80,9,ref refilled,ref tired);
            refilled=79.95f;
            bool walking=!StepSprintStamina(false,.025f,80,9,ref refilled,ref tired);
            Check(instant && !tired && walking && refilled==80,"sprint recovery: item refill clears exhaustion immediately; walking still caps stamina");
        }

        IEnumerator VerifySprint()
        {
            VerifySprintRecovery();
            const float dt=.025f, baselineRun=1.54f, standing=1.58f;
            const float publishedRunBoost=2f, slowdown=1.5f, expectedFactor=publishedRunBoost/slowdown;
            Vector3 savedPosition=pawn.position;
            float savedYaw=yaw,savedPitch=pitch,savedStamina=stamina,savedStep=stepClock,savedGrace=damageGrace;
            float savedBoost=boost,savedLegTrauma=trauma[3];
            Vector3 padOrigin=savedPosition+new Vector3(23,26,17);
            Vector3 start=padOrigin+new Vector3(0,.35f,-12);
            var pad=art.Box(generated,"Проверка спринта · ровный пол",padOrigin,new Vector3(33,.50f,46),art.Concrete,true);
            var stand=Vector3.up*standing;
            Transform testCar=null;
            var oldVehicles=state.vehicles;
            int vehicleCount=oldVehicles?.Count??0;

            float PlanarDistance(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
            void OnPad(){
                Teleport(start,0);
                eye.transform.localPosition=stand;
                controller.height=1.76f;controller.center=Vector3.up*.88f;
                crouched=Running=false;
                vertical=-2.35f;rollClock=dashClock=0;recoil=Vector3.zero;
                stamina=MaxStamina;
                Physics.SyncTransforms();
                controller.Move(Vector3.down*.24f);
            }

            try {
                OnPad();
                Check(controller.isGrounded,"sprint: fixture uses a grounded character controller on a level surface");
                float speedBefore=(2.9f+Stat(1)*.17f)*(1-trauma[3]*.38f);
                if(rageLeft>0&&rageTarget!=null)speedBefore*=1.5f;
                if(boost>0)speedBefore*=1.23f;
                float walk=FootMoveSpeed(false),run=FootMoveSpeed(true);
                crouched=true;float crouch=FootMoveSpeed(false);crouched=false;
                Check(Mathf.Abs(walk-speedBefore)<.001f&&Mathf.Abs(crouch-speedBefore*.53f)<.001f&&
                    Mathf.Abs(run/(speedBefore*baselineRun)-expectedFactor)<.001f,
                    "sprint: prior published sprint divided by 1.5, with walking and crouching unchanged");

                boost=0;trauma[3]=0;
                float normalStride=FootMoveSpeed(false);
                boost=2;trauma[3]=.5f;
                float affected=normalStride*1.23f*(1-.5f*.38f);
                Check(Mathf.Abs(FootMoveSpeed(false)-affected)<.001f &&
                    Mathf.Abs(FootMoveSpeed(true)-affected*baselineRun*expectedFactor)<.001f,
                    "sprint: active speed boost and leg trauma keep their existing independent modifiers");
                boost=savedBoost;trauma[3]=savedLegTrauma;

                const int ticks=40;
                Vector3 p=pawn.position;
                for(int i=0;i<ticks;i++){
                    var travel=ApplyFootTranslation(Vector3.forward,walk,dt);
                    UpdateFootCamera(dt,standing,0,false,travel);
                }
                float groundWalk=PlanarDistance(p,pawn.position);
                Check(sprintCameraOffset.sqrMagnitude<.000001f,"sprint: walking leaves the sprint camera offset at zero");

                OnPad();p=pawn.position;
                float peak=0,minX=0,maxX=0,peakRoll=0;
                for(int i=0;i<ticks;i++){
                    var travel=ApplyFootTranslation(Vector3.forward,run,dt);
                    UpdateFootCamera(dt,standing,0,true,travel);
                    var cameraDelta=eye.transform.localPosition-stand;
                    peak=Mathf.Max(peak,cameraDelta.magnitude);
                    minX=Mathf.Min(minX,cameraDelta.x);maxX=Mathf.Max(maxX,cameraDelta.x);
                    peakRoll=Mathf.Max(peakRoll,Quaternion.Angle(Quaternion.identity,eye.transform.localRotation));
                }
                float groundRun=PlanarDistance(p,pawn.position);
                Debug.Log($"Sector 17 sprint telemetry: walk={groundWalk:F3}m; run={groundRun:F3}m; pre-boost baseline ×{groundRun/(groundWalk*baselineRun):F3}; last published sprint ×{groundRun/(groundWalk*baselineRun*publishedRunBoost):F3}; camera range {minX:F3}..{maxX:F3}m; peak {peak:F3}m, {peakRoll:F2}°");
                Check(groundWalk>1&&Mathf.Abs(groundRun/(groundWalk*baselineRun)-expectedFactor)<.015f,
                    "sprint: the real player covers two thirds of the previous published sprint distance");
                Check(peak>.010f&&peak<.13f&&maxX-minX>.012f&&peakRoll<3.2f,
                    "sprint: the running camera oscillates subtly and stays within a small physical range");

                float active=sprintCameraOffset.magnitude;
                for(int i=0;i<28 && active<.011f;i++){
                    UpdateFootCamera(dt,standing,0,true,run*dt);
                    active=sprintCameraOffset.magnitude;
                }
                UpdateFootCamera(dt,standing,0,false,0);
                float easing=sprintCameraOffset.magnitude;
                for(int i=0;i<40;i++)UpdateFootCamera(dt,standing,0,false,0);
                Check(active>.010f&&easing>.001f&&easing<active&&sprintCameraOffset.magnitude<.001f&&
                    (eye.transform.localPosition-stand).magnitude<.003f&&Quaternion.Angle(Quaternion.identity,eye.transform.localRotation)<.15f,
                    "sprint: releasing movement eases the camera back to its neutral pose");

                OnPad();
                for(int i=0;i<18;i++)UpdateFootCamera(dt,standing,0,true,run*dt);
                bool cameraWasMoving=sprintCameraOffset.magnitude>.002f;
                OnPad();
                Check(cameraWasMoving&&sprintCameraOffset.sqrMagnitude<.000001f&&
                    (eye.transform.localPosition-stand).magnitude<.005f,
                    "sprint: teleport immediately clears both the stored and rendered camera offset");

                // Jumping / dashing use speed of their own, not the running oscillator.
                Teleport(start+Vector3.up*3,0);
                Physics.SyncTransforms();
                controller.Move(Vector3.forward*.12f);
                bool airborne=!controller.isGrounded;
                for(int i=0;i<16;i++)UpdateFootCamera(dt,standing,0,false,run*dt);
                bool airNoBob=airborne&&sprintCameraOffset.sqrMagnitude<.000001f;
                OnPad();dashClock=.25f;surge=Vector3.forward;
                var dashOrigin=pawn.position;
                for(int i=0;i<7;i++){
                    Movement(dt);
                }
                Check(airNoBob&&PlanarDistance(dashOrigin,pawn.position)>1.35f&&sprintCameraOffset.sqrMagnitude<.000001f,
                    "sprint: air movement and actual dash translations do not run the camera oscillator");

                OnPad();
                for(int i=0;i<15;i++)UpdateFootCamera(dt,standing,0,true,run*dt);
                Open(Panel.Console);SetNoclip(true);Open(null);
                for(int i=0;i<12;i++)StepNoclip(Vector3.forward,dt,true);
                Check(noclipActive&&sprintCameraOffset.sqrMagnitude<.000001f&&
                    (eye.transform.localPosition-stand).magnitude<.006f,
                    "sprint: entering and boosting noclip leaves its own camera neutral");

                OnPad();
                for(int i=0;i<15;i++)UpdateFootCamera(dt,standing,0,true,run*dt);
                testCar=IndustrialArt.Group(generated,"Проверка спринта · сиденье",pawn.position+Vector3.forward*2);
                var vehicle=testCar.gameObject.AddComponent<SketchDriveCar>();
                vehicle.Id="playercheck-sprint-seat";
                vehicle.Seat=IndustrialArt.Group(testCar,"Сиденье",stand);
                var entrance=Attach(testCar,Vector3.zero,"Тестовое сиденье",ActionKind.Vehicle,vehicle.Id);
                AdvanceInteraction(entrance,true,true,.02f);
                for(int i=0;i<14;i++)StepCar(Vector2.zero,dt,true);
                Check(driving&&drivenCar==vehicle&&sprintCameraOffset.sqrMagnitude<.000001f&&
                    (eye.transform.localPosition-stand).magnitude<.006f,
                    "sprint: actual car seating preserves its own camera and clears the running offset");
            }
            finally {
                ResetDriving();ResetNoclip();ResetSprintCamera();
                if(state.vehicles!=null && state.vehicles.Count>vehicleCount)
                    state.vehicles.RemoveRange(vehicleCount,state.vehicles.Count-vehicleCount);
                state.vehicles=oldVehicles;
                if(testCar!=null){testCar.gameObject.SetActive(false);Destroy(testCar.gameObject);}
                pad.SetActive(false);Destroy(pad);
                Teleport(savedPosition,savedYaw);
                pitch=savedPitch;eye.transform.localPosition=stand;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                stamina=savedStamina;stepClock=savedStep;damageGrace=savedGrace;
                boost=savedBoost;trauma[3]=savedLegTrauma;
                Physics.SyncTransforms();
            }
            yield return null;
        }
    }
}
