using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyBrokenBridgesV3(int olderSeed)
        {
            const int newSeed=514783;
            int olderBridgeOverride=verifyBridgeStyleVersion;
            verifyBridgeStyleVersion=1;
            Begin(newSeed,AntiMemory,newWorld:true,respawn:true);
            var sketch=world.Sketch;
            Check(world.TerrainVersion==3 && world.BridgeStyleVersion==1 && state.bridgeStyleVersion==1,
                "bridge style: newest expedition uses the actual collapsed-span version");
            if(sketch==null){verifyBridgeStyleVersion=olderBridgeOverride;yield break;}

            var broken=sketch.Crossings.FindAll(c=>c.broken && !c.rail && c.span!=null);
            var roads=sketch.Crossings.FindAll(c=>!c.broken && !c.rail && c.span!=null);
            var rails=sketch.Crossings.FindAll(c=>!c.broken && c.rail && c.span!=null);
            Check(broken.Count>=2 && roads.Count>=1 && rails.Count>=1 && !sketch.Crossings.Exists(c=>c.rail&&c.broken),
                "bridge style: multiple wrecked road bridges still leave intact road crossings and a complete railway");
            bool physical=true;
            var carCase=default(SketchRegion.Crossing);
            foreach(var c in broken)
            {
                var span=c.span;
                float at=c.midArc, gap=c.gapHalf;
                Vector2 missing=span.At(at);
                float low=at-gap, high=at+gap;
                Vector2 a=span.At((span.Low+low)*.5f),b=span.At((high+span.High)*.5f);
                world.LoadAround(new Vector3(missing.x,0,missing.y),true);Physics.SyncTransforms();
                bool empty=GapHasNoSupport(missing) && GapHasNoSupport(span.At(at-.55f*gap)) &&
                    GapHasNoSupport(span.At(at+.55f*gap));
                bool actualWet=sketch.Water(missing)>0;
                world.LoadAround(new Vector3(a.x,0,a.y),true);Physics.SyncTransforms();
                bool leftStays=BridgeHasDeck(a);
                world.LoadAround(new Vector3(b.x,0,b.y),true);Physics.SyncTransforms();
                bool abutments=leftStays&&BridgeHasDeck(b);
                physical &= gap>=7.4f && actualWet && empty && abutments;
                if(low-span.Low>9f)carCase=c; // Prefer the later straight abandoned spur over the irregular northeast landmark.
                Debug.Log($"Sector 17 bridge gap telemetry: {2*gap:F1} m; wet={actualWet}; no support={empty}; two retained deck stubs={abutments}");
            }
            Check(physical && broken.Count>0,"bridge style: demolished spans have a genuine wide gap, wet bed and physical decks only on both surviving ends");

            if(roads.Count>0&&rails.Count>0)
            {
                bool NDrive(SketchRegion.Crossing c)
                {
                    var p=c.span.At(c.midArc);
                    world.LoadAround(new Vector3(p.x,0,p.y),true);Physics.SyncTransforms();
                    return BridgeHasDeck(p);
                }
                Check(NDrive(roads[0])&&NDrive(rails[0])&&world.RailHead(rails[0].p)>SketchRegion.WaterLevel+1 &&
                    world.RailTraffic.StationCount>=3 && world.RailTraffic.RouteLength>20000,
                    "bridge style: intact crossings hold a walking/vehicle deck and the enlarged trains still keep their full circuit");
            }

            if(carCase.span!=null)VerifyBridgeStopAtGap(carCase);
            else Check(false,"bridge style: at least one wrecked bridge has a long enough solid approach to test a real car stopping");
            if(broken.Count>0)
            {
                ViewBrokenBridge(broken[0],26,10);
                yield return CaptureFrame("sketch-v3-bridge-broken");
                SetNoclip(false);
            }
            if(roads.Count>0)
            {
                ViewBrokenBridge(roads[0],26,10);
                yield return CaptureFrame("sketch-v3-bridge-intact");
                // The original Built-in shader counter no longer exists in HDRP. Validate the
                // real bridge camera stack here; the DX12 launcher checks offscreen reflected pixels.
                var reflections=UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(eye).volumeStack
                    .GetComponent<UnityEngine.Rendering.HighDefinition.ScreenSpaceReflection>();
                Check(reflections.enabled.value,"bridge: HDRP reflections enabled on the actual river-view camera");
                SetNoclip(false);
            }

            var original=broken;
            Check(SaveDisk.Write(state),"bridge style: the new destruction layout can be checkpointed");
            Begin(newSeed,-1,respawn:true);
            var reloaded=world.Sketch.Crossings.FindAll(c=>c.broken && !c.rail && c.span!=null);
            bool same=world.BridgeStyleVersion==1 && reloaded.Count==original.Count;
            for(int j=0;j<reloaded.Count&&j<original.Count;j++)
                same &= Vector2.Distance(original[j].p,reloaded[j].p)<.001f&&Mathf.Abs(original[j].gapHalf-reloaded[j].gapHalf)<.001f;
            Check(same,"bridge style: reload recreates identical broken spans instead of re-rolling road and river geometry");
            Begin(olderSeed,-1,respawn:true);
            Check(world.TerrainVersion==3 && world.BridgeStyleVersion==0 && state.bridgeStyleVersion==0,
                "bridge style: an older V3 checkpoint retains its original bridge geometry version");
            verifyBridgeStyleVersion=olderBridgeOverride;
        }

        bool GapHasNoSupport(Vector2 p)
        {
            var start=new Vector3(p.x,SketchRegion.WaterLevel+10,p.y);
            var hits=Physics.RaycastAll(start,Vector3.down,24,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            return !Array.Exists(hits,h=>h.collider.name=="Настил моста" || h.collider.name=="Съезд" ||
                (h.collider.GetComponent<BenchGround>()!=null&&h.point.y>SketchRegion.WaterLevel+.09f));
        }

        bool BridgeHasDeck(Vector2 p)
        {
            var start=new Vector3(p.x,SketchRegion.WaterLevel+10,p.y);
            return Array.Exists(Physics.RaycastAll(start,Vector3.down,24,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),
                h=>h.collider.name=="Настил моста"&&h.point.y>SketchRegion.WaterLevel+1);
        }

        void ViewBrokenBridge(SketchRegion.Crossing c,float side,float back)
        {
            var aim=c.span.At(c.midArc);
            var dir=c.span.Direction(c.midArc);
            var normal=new Vector2(-dir.y,dir.x);
            var pos=aim+normal*side-dir*back;
            world.LoadAround(new Vector3(pos.x,0,pos.y),true);Physics.SyncTransforms();
            ViewV3Scene(pos,aim,.28f,9);
            SetNoclip(true);
            for(int i=0;i<13;i++)StepNoclip(Vector3.up,.025f,false);
            var look=new Vector3(aim.x,SketchRegion.WaterLevel+1.2f,aim.y)-eye.transform.position;
            pitch=-Mathf.Atan2(look.y,new Vector2(look.x,look.z).magnitude)*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }

        void VerifyBridgeStopAtGap(SketchRegion.Crossing c)
        {
            var car=world.VehicleNear(world.Base,18);
            float edge=c.midArc-c.gapHalf;
            float start=edge-Mathf.Min(8.7f,(edge-c.span.Low)*.57f);
            var p=c.span.At(start);var dir=c.span.Direction(start);
            world.LoadAround(new Vector3(p.x,0,p.y),true);Physics.SyncTransforms();
            if(car==null || !BridgeHasDeck(p))
            {
                Check(false,"bridge style: a real car can approach but cannot pass the fractured gap");return;
            }
            car.Yaw=Mathf.Atan2(dir.x,dir.y)*Mathf.Rad2Deg;
            var rotation=Quaternion.Euler(0,car.Yaw,0);
            var pad=new Vector3(p.x,c.span.DeckHeight+.035f,p.y);
            int supported=0;float supportSum=0;
            for(int z=-1;z<=1;z+=2)for(int x=-1;x<=1;x+=2)
            {
                var wheel=pad+rotation*new Vector3(x*SketchCarArt.HalfTrack*.88f,0,z*SketchCarArt.HalfWheelbase);
                if(CarFoot(wheel,out float height)){supported++;supportSum+=height;}
            }
            if(supported==4)pad.y=supportSum*.25f+.035f;
            car.transform.SetPositionAndRotation(pad,rotation);
            world.LoadAround(car.transform.position,true);Physics.SyncTransforms();
            var door=Array.Find(car.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Vehicle);
            if(door==null){Check(false,"bridge style: active car door at test approach");return;}
            Teleport(car.transform.position-car.transform.right*2.15f,car.Yaw);
            AdvanceInteraction(door,true,true,.02f);
            bool seated=driving;
            for(int j=0;j<132;j++)
            {
                var pos=car.transform.position;
                var target=c.span.At(edge+2)-new Vector2(pos.x,pos.z);
                float heading=Mathf.Atan2(target.x,target.y)*Mathf.Rad2Deg;
                StepCar(new Vector2(Mathf.Clamp(Mathf.DeltaAngle(car.Yaw,heading)/19,-.75f,.75f),1),.025f,false);
            }
            var stop=new Vector2(car.transform.position.x,car.transform.position.z);
            bool found=c.span.Locate(stop,out float along);
            Debug.Log($"Sector 17 bridge car gap telemetry: seated={seated}; wheel supports={supported}/4; start y={pad.y:F2}; deck={c.span.DeckHeight:F2}; travelled={Vector2.Distance(p,stop):F1}m; speed={car.Speed:F2} m/s; available edge reached without crossing={found && along<edge+1}");
            Check(seated && supported==4 && driving && Vector2.Distance(p,stop)>1.5f && car.Speed<2f && found && along<edge+1,
                "bridge style: a real car approaches but cannot pass the fractured gap");
            ResetDriving();
        }
    }
}
