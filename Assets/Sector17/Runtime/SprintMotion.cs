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
            if(!grounded){
                // Keep horizontal momentum when walking off a ledge or releasing input.
                float steer=direction.sqrMagnitude>.01f?3.5f:.85f;
                return footVelocity=Vector3.Lerp(footVelocity,direction*speed,1-Mathf.Exp(-steer*dt));
            }
            if(crouched)return footVelocity=direction*speed;
            float response=direction.sqrMagnitude>.01f?18f:14f;
            return footVelocity=Vector3.Lerp(footVelocity,direction*speed,1-Mathf.Exp(-response*dt));
        }

        // Use the surface below the capsule, not a side contact on a wall or stair riser.
        const float FootGravity=9.81f, JumpSpeed=3.72f;
        Vector3 footNormal=Vector3.up;
        Collider lastIncline;
        bool stairFlight,steepFoot;
        float slideSpeed,climbLoad;
        float lastFootImpact,lastFootLoss;
        readonly Collider[] headRoom=new Collider[16];

        bool CanStandHere()
        {
            float radius=controller.radius-.01f;
            int n=Physics.OverlapCapsuleNonAlloc(pawn.position+Vector3.up*(1.14f-radius),
                pawn.position+Vector3.up*(1.76f-radius),radius,headRoom,DropFloorMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(headRoom[i]!=controller&&!headRoom[i].transform.IsChildOf(pawn))return false;
            return n<headRoom.Length;
        }

        bool SampleFootSupport()
        {
            footNormal=Vector3.up;steepFoot=false;
            bool supported=controller.isGrounded&&vertical<=0;
            if(vertical>0)return false;
            // Ray starts inside the pawn. Use the signed clearance of its bottom sphere
            // from the hit plane, since the centre ray is longer on steep slopes.
            float r=controller.radius;
            if(!Physics.Raycast(pawn.position+Vector3.up*.45f,Vector3.down,out var h,.45f+r+.16f,
                DropFloorMask,QueryTriggerInteraction.Ignore)||h.collider==controller||h.normal.y<.12f)
                return supported;
            float gap=(h.distance-.45f+r)*h.normal.y-r;
            if(gap>controller.skinWidth+.025f||gap<-.18f)return supported;
            footNormal=h.normal;
            if(lastIncline!=h.collider){
                lastIncline=h.collider;
                string id=h.collider.name;
                stairFlight=id=="Несущий марш"||id=="Непрерывный спуск"||
                    id.StartsWith("Лестничный марш",System.StringComparison.Ordinal)||
                    (h.collider is MeshCollider mesh&&mesh.sharedMesh&&
                     mesh.sharedMesh.name.StartsWith("Radtown Level ",System.StringComparison.Ordinal));
            }
            steepFoot=footNormal.y<Mathf.Cos(controller.slopeLimit*Mathf.Deg2Rad);
            return supported&&!steepFoot;
        }

        // Grade along the actual horizontal velocity. A contour traverse costs nothing.
        float ClimbFraction(Vector3 flat)
        {
            if(stairFlight||steepFoot||flat.sqrMagnitude<.00000001f)return 0;
            float rise=-Vector3.Dot(flat.normalized,footNormal)/footNormal.y;
            return Mathf.Clamp01(rise/Mathf.Tan(controller.slopeLimit*Mathf.Deg2Rad));
        }

        float MoveOnFoot(Vector3 velocity,bool grounded,bool takeoff,bool sprinting,float dt,float recovered=0)
        {
            bool stride=grounded&&!takeoff&&rollClock<=0&&dashClock<=0;
            lastFootImpact=lastFootLoss=0;
            float grade=stride?ClimbFraction(velocity):0;
            climbLoad=grade>0?Mathf.Lerp(climbLoad,grade,1-Mathf.Exp(-14*dt)):0;
            if(stride){
                // On an incline horizontal speed alone understates speed along the surface.
                float rise=grade*Mathf.Tan(controller.slopeLimit*Mathf.Deg2Rad);
                velocity*=(1-.46f*climbLoad)/Mathf.Sqrt(1+rise*rise);
            }
            if(takeoff)vertical=JumpSpeed;
            else if(grounded)vertical=0;

            Vector3 start=pawn.position;
            float distance=0;
            // Integrate the ballistic arc analytically. Bound each sweep even on slow frames.
            int steps=Mathf.Max(1,Mathf.CeilToInt(dt*60f));
            float step=dt/steps;
            for(int i=0;i<steps;i++){
                bool onFloor=grounded&&!takeoff;
                if(steepFoot&&controller.isGrounded&&vertical<0)vertical=0;
                float initial=vertical;
                float endSpeed=initial-FootGravity*step;
                float vy=(initial+endSpeed)*.5f;
                if(onFloor){
                    // Follow receding ground, without carrying the adhesion velocity off a ledge.
                    vy=Mathf.Min(-2.3f,-Vector3.Dot(velocity,footNormal)/footNormal.y-1f);
                }
                var before=pawn.position;
                distance+=ApplyFootTranslation(velocity,1,step,vy);
                var flags=controller.collisionFlags;
                bool below=(flags&CollisionFlags.Below)!=0&&vy<=0;
                if(below){
                    // Only the first contact can consume a falling velocity. Use the part of
                    // this sweep actually travelled, not the speed at the end of the frame.
                    vertical=0;
                    if(!onFloor&&initial<0){
                        float dy=Mathf.Clamp(before.y-pawn.position.y,0,-vy*step);
                        float impactSquared=initial*initial+2*FootGravity*dy;
                        // Safe through 3.0m; soften moderate landings while keeping heavy falls dangerous.
                        float damage=SurvivalRulesFix15.FallDamage(impactSquared,FootGravity);
                        lastFootImpact=Mathf.Sqrt(impactSquared);
                        if(damage>0){
                            float beforeHealth=health;
                            Damage(damage,3);
                            lastFootLoss=beforeHealth-health;
                        }
                    }
                }
                else if(vy>0&&(flags&CollisionFlags.Above)!=0)vertical=0;
                else vertical=onFloor?0:endSpeed;
                takeoff=false;
                grounded=below&&!steepFoot;
            }
            if(stride&&distance>.015f*dt){
                Vector3 moved=pawn.position-start;moved.y=0;
                float effort=ClimbFraction(moved);
                if(effort>.001f){
                    float cost=sprinting?SprintDrainPerSecond:8f;
                    if(!sprinting&&!sprintRecovering)stamina-=recovered*Mathf.Clamp01(32*effort);
                    stamina=Mathf.Max(0,stamina-effort*cost*dt);
                    if(stamina<=0)sprintRecovering=true;
                }
            }
            return distance;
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
            steepFoot=stairFlight=false;lastIncline=null;slideSpeed=climbLoad=0;footNormal=Vector3.up;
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
        float ApplyFootTranslation(Vector3 direction,float speed,float dt,float? verticalStep=null)
        {
            Vector3 shift=direction*speed;
            if(rollClock>0)shift=surge*7f;
            if(dashClock>0)shift=surge*(10.1f+Level(Perk.Reach)*.84f);
            shift+=recoil;
            recoil=Vector3.Lerp(recoil,Vector3.zero,dt*8);
            if(steepFoot){
                var downhill=new Vector3(footNormal.x,0,footNormal.z).normalized;
                slideSpeed=Mathf.Min(4.5f,slideSpeed+FootGravity*dt*Vector3.ProjectOnPlane(Vector3.down,footNormal).magnitude);
                shift+=downhill*(slideSpeed-Mathf.Min(0,Vector3.Dot(shift,downhill)));
                footVelocity=Vector3.ProjectOnPlane(footVelocity,downhill);
                sprintJumpVelocity=Vector3.zero;
            }else slideSpeed=0;
            Vector3 before=pawn.position;
            var travel=LimitExteriorMotion(before,(shift+Vector3.up*(verticalStep??vertical))*dt,PlayerBoundaryMargin);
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
