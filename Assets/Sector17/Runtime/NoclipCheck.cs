using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyNoclip()
        {
            // Runs only in the graphical PlayerCheck fixture, with an isolated save folder.
            Check(SaveDisk.TestMode && !creativeMode && controller.enabled && !noclipActive,
                "noclip starts disabled and independent of creative");
            string statusOff=RunCommand("noclip status");
            RunCommand("noclip invalid");
            Check(!noclipActive && controller.enabled && RunCommand("noclip status")==statusOff &&
                RunCommand("help").IndexOf("noclip",StringComparison.OrdinalIgnoreCase)>=0,
                "noclip status, usage help and invalid command are side-effect-free");

            Teleport(world.Base,0);
            Open(Panel.Console);
            consoleInput="  NoCLiP\tOn  ";
            SubmitConsoleCommand(); // Same submit called by the actual IMGUI Enter handler.
            string statusOn=RunCommand("noclip status");
            RunCommand("noclip on extra");
            Check(noclipActive && !controller.enabled && !creativeMode && statusOn!=statusOff &&
                RunCommand("noclip status")==statusOn,"console enables noclip case-insensitively without creative and rejects trailing arguments");
            if(!noclipActive){Open(null);yield break;}
            var paused=PlayerPosition;
            yield return null;
            Check((PlayerPosition-paused).sqrMagnitude<.0001f,"opening the console pauses noclip movement");
            Open(null);

            void Flight(Vector3 input,int steps,bool fast=false)
            {for(int i=0;i<steps;i++) StepNoclip(input,.025f,fast);}

            var flightOrigin=PlayerPosition;
            Flight(Vector3.up,20);
            var airborne=PlayerPosition;
            Check(airborne.y-flightOrigin.y>14 &&
                Vector2.Distance(new Vector2(airborne.x,airborne.z),new Vector2(flightOrigin.x,flightOrigin.z))<.1f,
                "noclip ascends without gravity or horizontal drift");
            var wall=art.Box(generated,"Проверка полёта · стена",airborne+new Vector3(0,1.2f,5),
                new Vector3(8,5,.65f),art.Concrete,true);
            Physics.SyncTransforms();
            var sight=airborne+Vector3.up;
            bool realWall=Physics.Raycast(sight,Vector3.forward,out var blocker,8,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && blocker.collider.gameObject==wall;
            Flight(Vector3.forward,15);
            Check(realWall && !controller.enabled && PlayerPosition.z>airborne.z+10,
                "noclip actually flies through a blocking collider");
            wall.SetActive(false);Destroy(wall);
            var directionOrigin=PlayerPosition;
            Flight(Vector3.right,5);
            var sidestep=PlayerPosition-directionOrigin;
            Flight(Vector3.down,5);
            Check(sidestep.x>3.9f && Mathf.Abs(sidestep.z)<.1f && PlayerPosition.y<directionOrigin.y-3.9f,
                "noclip accepts sideways flight and descent on the movement axes");

            var walkSpeedOrigin=PlayerPosition;
            Flight(Vector3.forward,8);
            float ordinary=Vector3.Distance(PlayerPosition,walkSpeedOrigin);
            var fastOrigin=PlayerPosition;
            Flight(Vector3.forward,8,true);
            Check(Vector3.Distance(PlayerPosition,fastOrigin)>ordinary*2 && ordinary>4,
                "noclip shift boost exceeds ordinary flight speed");
            Flight(Vector3.forward,100,true);
            var destination=PlayerPosition;
            bool reached=destination.z-flightOrigin.z>300;
            float deadline=Time.realtimeSinceStartup+4;
            bool chunksReady=false;
            do
            {
                yield return null;
                Physics.SyncTransforms();
                var surfaces=Physics.RaycastAll(destination+Vector3.up*160,Vector3.down,245,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                chunksReady=Array.Exists(surfaces,hit=>hit.collider.GetComponent<BenchGround>()!=null);
            }
            while(!chunksReady && Time.realtimeSinceStartup<deadline);
            Check(reached && chunksReady,"high-speed noclip streams real terrain colliders across multiple chunks");

            Open(Panel.Console);
            RunCommand("noclip off");
            var landing=PlayerPosition;
            yield return null;
            Check(!noclipActive && controller.enabled && landing.y<destination.y-2 &&
                Mathf.Abs(PlayerPosition.y-landing.y)<.1f && RunCommand("noclip status")==statusOff,
                "noclip off in paused console snaps to safety and immediately re-enables collision");
            Open(null);
            deadline=Time.realtimeSinceStartup+1.5f;
            while(!controller.isGrounded && Time.realtimeSinceStartup<deadline) yield return null;
            Check(controller.isGrounded,"normal grounded movement resumes after a midair noclip exit");

            var city=SketchSites.Points[3];
            var citySpot=world.SiteCenter(city.Cell.x,city.Cell.y);
            var view=citySpot+new Vector3(35,0,-29);
            view.y=world.Height(view.x,view.z)+.24f;
            world.LoadAround(view,true);Physics.SyncTransforms();
            var aim=citySpot-view;
            Teleport(view,Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg);
            RunCommand("noclip");
            Check(noclipActive && !controller.enabled,"bare noclip toggles flight on");
            Flight(Vector3.up,25);
            pitch=28;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            SelectBelt(BeltCount-1);
            noticeUntil=0;clock=ShiftLength*.36f;UpdateAmbience();
            yield return CaptureFrame("sketch-noclip");
            RunCommand("noclip");
            Check(!noclipActive && controller.enabled,"bare noclip toggles flight off");

            RunCommand("noclip on");
            Teleport(world.Base,0);
            Check(!noclipActive && controller.enabled,"changing location through an explicit teleport clears noclip");
            RunCommand("noclip on");
            Check(noclipActive && SaveDisk.Write(state),"an active noclip session can still save expedition data");
            int persistedSeed=state.seed;
            Begin(persistedSeed,-1,respawn:true);
            Check(!noclipActive && controller.enabled && state.mapVersion==1 &&
                RunCommand("noclip status")==statusOff,"continuing from disk never persists noclip");
        }
    }
}