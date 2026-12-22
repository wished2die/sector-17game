using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal const float SprintSpeedMultiplier=2f/1.5f;
        Vector3 sprintCameraOffset;
        float sprintCameraPhase, sprintCameraBlend;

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
            controller.Move((shift+Vector3.up*vertical)*dt);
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