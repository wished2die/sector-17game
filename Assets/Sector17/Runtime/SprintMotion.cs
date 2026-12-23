using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal const float SprintSpeedMultiplier=2f/1.5f;
        const float SprintResumeReserve=4f, SprintDrainPerSecond=13f;
        bool sprintRecovering;

        // Hysteresis only at exhaustion: a held Shift must not spend each new fraction
        // of a point immediately. Replenishment from any source re-enables running.
        static bool StepSprintStamina(bool requested,float dt,float cap,float regen,ref float value,ref bool recovering)
        {
            if(value<=0)recovering=true;
            else if(value>=System.Math.Min(cap,SprintResumeReserve))recovering=false;
            bool sprinting=requested && !recovering;
            if(sprinting)
            {
                value=System.Math.Max(0,value-dt*SprintDrainPerSecond);
                if(value<=0)recovering=true;
            }
            else value=System.Math.Min(cap,value+dt*regen);
            return sprinting;
        }
        Vector3 sprintCameraOffset;
        float sprintCameraPhase, sprintCameraBlend;
        Vector3 footVelocity, sprintJumpVelocity;
        float handStepBlend, handStepPhase, handAirBlend;

        Vector3 FootVelocity(Vector3 direction,float speed,bool grounded,bool takeoff,bool sprinting,float dt)
        {
            if(takeoff && sprinting)
                sprintJumpVelocity=direction*(Mathf.Max(speed,footVelocity.magnitude)*1.12f);
            else if(grounded)
                sprintJumpVelocity=Vector3.zero;

            if(sprintJumpVelocity.sqrMagnitude>.01f)
            {
                var steering=direction*speed;
                sprintJumpVelocity=Vector3.Lerp(sprintJumpVelocity,steering,1-Mathf.Exp(-.8f*dt));
                return footVelocity=sprintJumpVelocity;
            }
            if(!grounded || crouched) return footVelocity=direction*speed;
            float response=direction.sqrMagnitude>.01f?18f:14f;
            return footVelocity=Vector3.Lerp(footVelocity,direction*speed,1-Mathf.Exp(-response*dt));
        }

        float HandMotion(float dt,bool grounded,float speed)
        {
            float travel=Mathf.Clamp01(speed/6.5f);
            handStepBlend=Mathf.Lerp(handStepBlend,grounded?travel:0,1-Mathf.Exp(-9*dt));
            handAirBlend=Mathf.Lerp(handAirBlend,grounded?0:Mathf.Clamp(vertical/6f,-.7f,.8f),1-Mathf.Exp(-10*dt));
            handStepPhase=Mathf.Repeat(handStepPhase+dt*Mathf.Lerp(4,13,travel),Mathf.PI*2);
            return Mathf.Sin(handStepPhase)*handStepBlend*.027f-handAirBlend*.024f;
        }

        void ResetFootMotion()
        {
            footVelocity=sprintJumpVelocity=Vector3.zero;
            handStepBlend=handAirBlend=0;
        }

        float FootMoveSpeed(bool sprinting)
        {
            float speed=(2.9f+Stat(1)*.17f)*(1-trauma[3]*.38f);
            if(sprinting)speed*=1.54f;
            if(crouched)speed*=.53f;
            if(rageLeft>0 && rageTarget!=null)speed*=1.5f;
            if(boost>0)speed*=1.23f;
            return sprinting?speed*SprintSpeedMultiplier:speed;
        }

        // Movement override magnitudes and damage recoil remain independent of the sprint boost.
        float ApplyFootTranslation(Vector3 direction,float speed,float dt)
        {
            Vector3 shift=direction*speed;
            if(rollClock>0)shift=surge*7f;
            if(dashClock>0)shift=surge*(10.1f+Level(Perk.Reach)*.84f);
            shift+=recoil;
            recoil=Vector3.Lerp(recoil,Vector3.zero,dt*8);
            Vector3 before=pawn.position;
            var travel=LimitExteriorMotion(before,(shift+Vector3.up*vertical)*dt,PlayerBoundaryMargin);
            controller.Move(travel);
            Vector3 moved=pawn.position-before;
            return Mathf.Sqrt(moved.x*moved.x+moved.z*moved.z);
        }

        void UpdateFootCamera(float dt,float eyeHeight,float walkSway,bool sprinting,float flatDistance)
        {
            // Recover the base view from the previous sample so sprint never accumulates a camera drift.
            Vector3 previousBase=eye.transform.localPosition-sprintCameraOffset;
            Vector3 nextBase=Vector3.Lerp(previousBase,new Vector3(walkSway*.35f,eyeHeight+walkSway,0),12*dt);
            bool feetMoving=sprinting&&flatDistance>.09f*dt;
            float approach=1-Mathf.Exp(-(feetMoving?11f:15f)*dt);
            sprintCameraBlend=Mathf.Lerp(sprintCameraBlend,feetMoving?1:0,approach);
            if(feetMoving)sprintCameraPhase=Mathf.Repeat(sprintCameraPhase+Mathf.Min(flatDistance,dt*18)*1.48f,Mathf.PI*4);
            if(sprintCameraBlend<.001f&&!feetMoving){sprintCameraBlend=0;sprintCameraPhase=0;}
            sprintCameraOffset=new Vector3(Mathf.Sin(.5f*sprintCameraPhase)*.014f,
                Mathf.Sin(sprintCameraPhase)*.029f,0)*sprintCameraBlend;
            eye.transform.localPosition=nextBase+sprintCameraOffset;
        }

        void ResetSprintCamera()
        {
            if(eye!=null)eye.transform.localPosition-=sprintCameraOffset;
            sprintCameraOffset=Vector3.zero;
            sprintCameraBlend=sprintCameraPhase=0;
        }
    }
}
