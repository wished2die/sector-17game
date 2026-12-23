using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        float flySpeed=40;
        Vector3 flightVelocity;
        const float NoclipMinY=-30, NoclipMaxY=210;
        bool noclipActive;
        float noclipOriginalFar;
        Vector3 noclipEntry;
        // A conservative capsule probe needs real chunk colliders, not just sampled height.
        const int NoclipGroundMask=Physics.DefaultRaycastLayers & ~(1<<HoldLayer) & ~(1<<HazardLayer) & ~(1<<11);
        static readonly Vector2[] NoclipLandingDirections={
            Vector2.right,Vector2.left,Vector2.up,Vector2.down,
            new Vector2(.7071f,.7071f),new Vector2(-.7071f,.7071f),
            new Vector2(.7071f,-.7071f),new Vector2(-.7071f,-.7071f)
        };
        static readonly float[] NoclipLandingRadii={2,5,10,18};

        string NoclipCommand(string[] args)
        {
            if(args.Length>2 || (args.Length==2 && args[1]!="status"))
                return "Используйте noclip для переключения или noclip status.";
            if(args.Length==2 && args[1]=="status")return NoclipStatus();
            return SetNoclip(!noclipActive);
        }

        string FlySpeedCommand(string[] args)
        {
            if(args.Length==2 && float.TryParse(args[1],System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,out float speed) && speed>=1 && speed<=100)
                flySpeed=speed;
            else if(args.Length!=1)
                return "flyspeed <1–100> — скорость полёта в м/с.";
            return "Скорость полёта: "+flySpeed.ToString("0.#")+" м/с.";
        }

        string SetNoclip(bool enable)
        {
            if(enable && passengerRiding)return $"Выход из вагона возможен только на станции [{GameKeys.Label(KeyCode.F)}].";
            if(enable && driving)return $"Сначала остановитесь и выйдите из машины [{GameKeys.Label(KeyCode.F)}].";
            if(enable && (!started || Indoor || world==null || panel==Panel.Lost))
                return "Ноуклип доступен снаружи, в Зоне.";
            if(enable && !noclipActive)
            {
                noclipEntry=PlayerPosition;
                noclipOriginalFar=eye.farClipPlane;
                eye.farClipPlane=world.DrawDistance(true);
                noclipActive=true;
                flightVelocity=Vector3.zero;ResetFootMotion();
                controller.enabled=false;
                vertical=rollClock=dashClock=phaseDelay=0;
                recoil=Vector3.zero;Running=false;crouched=false;
                pendingPocket=false;
                target=holding=null;interactionTime=0;
                ResetStrike();ClearTreeMark();HideWorkbenchPreview();
            }
            else if(!enable && noclipActive)
            {
                Vector3 from=PlayerPosition;
                bool grounded=TryNoclipLanding(from,out var land);
                if(!grounded)grounded=TryNoclipLanding(noclipEntry,out land);
                if(!grounded)
                {
                    land=world.Base;
                    world.LoadAround(land,true);
                    Physics.SyncTransforms();
                }
                bool fall=grounded && from.y-land.y>2.2f && from.y-land.y<8 &&
                    (new Vector2(from.x-land.x,from.z-land.z)).sqrMagnitude<.01f &&
                    !Physics.CheckCapsule(from+Vector3.up*.34f,from+Vector3.up*1.43f,.34f,NoclipGroundMask,QueryTriggerInteraction.Ignore);
                pawn.position=fall?from:land;
                ResetNoclip();
                if(fall)vertical=-2.2f;
                damageGrace=Time.time+.38f;
            }
            return NoclipStatus();
        }

        string NoclipStatus()=>noclipActive
            ? $"Ноуклип включён · {GameKeys.Label(KeyCode.W)}/{GameKeys.Label(KeyCode.A)}/{GameKeys.Label(KeyCode.S)}/{GameKeys.Label(KeyCode.D)} — полёт, {GameKeys.Label(KeyCode.Space)} / {GameKeys.Label(KeyCode.LeftControl)} — высота, {GameKeys.Label(KeyCode.LeftShift)} — ускорение.\nnoclip — приземлиться; flyspeed — скорость."
            : "Ноуклип: OFF · Обычное движение.";

        void ResetNoclip()
        {
            if(!noclipActive)return;
            noclipActive=false;
            flightVelocity=Vector3.zero;ResetFootMotion();
            eye.farClipPlane=noclipOriginalFar;
            controller.height=1.76f;
            controller.center=Vector3.up*.88f;
            controller.enabled=true;
            vertical=rollClock=dashClock=0;
            Running=false;recoil=Vector3.zero;target=holding=null;interactionTime=0;
        }

        void StepNoclip(Vector3 inputLocal,float deltaTime,bool fast)
        {
            if(!noclipActive)return;
            Vector3 nose=verifying?pawn.forward:Vector3.Slerp(pawn.forward,eye.transform.forward,.38f);
            Vector3 direction=pawn.right*inputLocal.x + Vector3.up*inputLocal.y + nose*inputLocal.z;
            var desired=Vector3.ClampMagnitude(direction,1)*(fast?Mathf.Min(140,flySpeed*3.5f):flySpeed);
            flightVelocity=Vector3.Lerp(flightVelocity,desired,1-Mathf.Exp(-8*deltaTime));
            var requested=flightVelocity*deltaTime;
            var travel=LimitExteriorMotion(pawn.position,requested,PlayerBoundaryMargin);
            if(travel.x!=requested.x)flightVelocity.x=0;
            if(travel.z!=requested.z)flightVelocity.z=0;
            Vector3 next=pawn.position+travel;
            next.y=Mathf.Clamp(next.y,NoclipMinY,world.WorldLayoutVersion>=1?805:world.TerrainVersion>=3?540:world.TerrainVersion>=2?430:NoclipMaxY);
            pawn.position=next;
            eye.transform.localPosition=Vector3.Lerp(eye.transform.localPosition,Vector3.up*1.58f,deltaTime*12);
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }

        bool TryNoclipLanding(Vector3 around,out Vector3 result)
        {
            world.LoadAround(around,true);
            Physics.SyncTransforms();
            if(NoclipGroundAt(around,out result))return true;
            foreach(float distance in NoclipLandingRadii)
                foreach(var axis in NoclipLandingDirections)
                    if(NoclipGroundAt(around+new Vector3(axis.x,0,axis.y)*distance,out result))return true;
            return false;
        }

        bool NoclipGroundAt(Vector3 around,out Vector3 result)
        {
            result=default;
            if(!PlayerBoundaryAllows(around))return false;
            bool Probe(Vector3 start,out RaycastHit hit)=>Physics.Raycast(start,Vector3.down,out hit,world.WorldLayoutVersion>=1?1050:world.TerrainVersion>=3?790:world.TerrainVersion>=2?620:400,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            if(!Probe(around+Vector3.up*.3f,out var floor))
            {
                // In noclip it is possible to stop under the terrain. Probe from above it in that case.
                float ceiling=world.Height(around.x,around.z)+24;
                if(!Probe(new Vector3(around.x,Mathf.Max(around.y+.3f,ceiling),around.z),out floor))return false;
            }
            if(floor.normal.y<.72f)return false;
            if(world.Sketch!=null && world.Sketch.Water(new Vector2(around.x,around.z))>0 &&
                floor.point.y<=SketchRegion.WaterLevel+.09f)return false;
            Vector3 p=floor.point+Vector3.up*.075f;
            float radius=controller.radius+.025f;
            if(Physics.CheckCapsule(p+Vector3.up*radius,p+Vector3.up*(1.76f-radius),radius,NoclipGroundMask,QueryTriggerInteraction.Ignore))
                return false;
            result=p;
            return true;
        }
    }
}
