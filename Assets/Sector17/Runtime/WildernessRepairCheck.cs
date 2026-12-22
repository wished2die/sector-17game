using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyWildRepair()
        {
            var sites=world.RoadWreckSites;
            int bits=Supplies.Slot("scrap"),cells=Supplies.Slot("cell");
            if(bits<0||cells<0||sites.Count==0){Check(false,WildProof+"valid repair materials and regional wreck addresses");yield break;}
            bool dry=true;var ids=new HashSet<string>();
            RoadWreckSite nearest=null;float best=float.PositiveInfinity;
            foreach(var s in sites)
            {
                float d=(FlatPoint(s.Position)-FlatPoint(world.Base)).sqrMagnitude;
                if(d<best){best=d;nearest=s;}
                var p=FlatPoint(s.Position);
                world.Sketch.Sample(p,out var w,out var r,out var j);
                dry &= ids.Add(s.Id) && w<0 && j<0 && r<0 && r>=-14;
            }
            Debug.Log($"Sector 17 wilderness wreck sample: seed={state.seed} sites={sites.Count} nearest={nearest.Id} x={nearest.Position.x:F0} z={nearest.Position.z:F0}, metres={Mathf.Sqrt(best):F0}");
            Check(sites.Count>=3 && dry && best>0,WildProof+"multiple unique roadside wrecks are on dry shoulders outside lanes and rails");
            TransportAt(world.Base);
            RunCommand("ruins car");
            Check(pinned && (FlatPoint(landmark)-FlatPoint(nearest.Position)).sqrMagnitude<.02f &&
                !state.vehicles.Exists(v=>v.id==nearest.Id),WildProof+"ruins car marks the nearest unrepaired shell without giving a vehicle or spending parts");
            Vector3 p0=nearest.Position;
            TransportAt(p0+Vector3.up*.25f);Physics.SyncTransforms();
            var marker=nearest.Marker;
            var repair=marker?Array.Find(marker.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Vehicle && i.Label.Contains("Починить")):null;
            bool looks=marker && marker.GetComponentInChildren<MeshRenderer>() && marker.GetComponentInChildren<Collider>();
            Check(looks && repair && repair.Hold>0 && nearest.Car==null && nearest.Record==null,WildProof+"broken body has collision and a repair prompt, no usable duplicate");
            if(!repair)yield break;
            WildFrameSubject(marker.transform,p0+Vector3.up*.75f,5.9f,1.65f);
            yield return CaptureFrame("wilderness-wreck");
            if(!DungeonProbeAround(repair,out var stand)){Check(false,WildProof+"player can target the physical bonnet from solid ground");yield break;}
            state.pack[bits]=4;state.pack[cells]=0;SyncPackSlots();
            bool tried=DungeonUse(repair,stand);
            Check(tried && nearest.Marker==marker && nearest.Car==null && state.pack[bits]==4 && !state.vehicles.Exists(v=>v.id==nearest.Id),
                WildProof+"holding E with one ingredient missing consumes nothing and leaves the original wreck");
            state.pack[cells]=1;state.pack[bits]=5;SyncPackSlots();
            DungeonAim(repair,stand);
            AdvanceInteraction(FindInteraction(),true,true,.05f);AdvanceInteraction(null,false,false,.1f);
            Check(nearest.Car==null && nearest.Marker==marker && state.pack[bits]==5 && state.pack[cells]==1,
                WildProof+"releasing E early cancels the repair without payment");
            bool used=DungeonUse(repair,stand);Physics.SyncTransforms();
            var ready=nearest.Car;
            Check(used && ready && ready.Seat && ready.Collider && nearest.Marker==null && nearest.Record!=null && nearest.Record.repaired &&
                !driving && state.pack[bits]==1 && state.pack[cells]==0 && state.vehicles.FindAll(v=>v.id==nearest.Id).Count==1,
                WildProof+"holding E spends four parts and one battery exactly once and swaps in a working car");
            if(!ready)yield break;
            // An input event already holding the previous hit must not pay or produce a second car.
            Activate(repair);
            Check(nearest.Car==ready && state.vehicles.FindAll(v=>v.id==nearest.Id).Count==1 && state.pack[bits]==1 && state.pack[cells]==0,
                WildProof+"a second input event referencing the inactive shell cannot duplicate the car or the charge");
            var door=Array.Find(ready.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Vehicle);
            bool seated=DungeonProbeAround(door,out stand) && DungeonUse(door,stand) && driving && drivenCar==ready;
            Check(seated,WildProof+"repaired car's driver-door E action really seats the player");
            if(!seated)yield break;
            var before=ready.transform.position;
            for(int i=0;i<36;i++)StepCar(new Vector2(0,1),.025f,false);
            var after=ready.transform.position;
            Check(ready.Speed>.5f && (after-before).sqrMagnitude>.04f,WildProof+"the restored vehicle moves under throttle");
            for(int i=0;i<75;i++)StepCar(Vector2.zero,.025f,true);
            bool exited=ExitVehicle();var park=ready.transform.position;
            var id=nearest.Id;
            Check(exited && !driving && state.pack[bits]==1 && state.pack[cells]==0,
                WildProof+"parking and operating the repaired car does not spend the materials again");
            bool saved=WriteCurrentCheckpoint() && SelectFixtureWorld(1);Open(null);
            if(!saved){Check(false,WildProof+"open exact slot after repair");yield break;}
            TransportAt(park+Vector3.up*.28f);Physics.SyncTransforms();
            RoadWreckSite found=null;
            foreach(var candidate in world.RoadWreckSites)if(candidate.Id==id){found=candidate;break;}
            bool only=Array.FindAll(generated.GetComponentsInChildren<SketchDriveCar>(),c=>c.Id==id).Length==1 &&
                !Array.Exists(generated.GetComponentsInChildren<RoadWreckMarker>(),m=>m.Site.Id==id);
            Check(found!=null && found.Car && found.Marker==null && found.Record!=null && found.Record.repaired &&
                Vector3.Distance(found.Car.transform.position,park)<1 && only && state.pack[bits]==1 && state.pack[cells]==0,
                WildProof+"checkpoint reopens with one repaired vehicle at its parked position and no replacement shell");
        }
    }
}