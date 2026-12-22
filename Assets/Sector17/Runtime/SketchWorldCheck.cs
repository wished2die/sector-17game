using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool verifySketchWorld;

        IEnumerator VerifySketchLayout()
        {
            const int aSeed=917331, bSeed=917332;
            Check(world==null || world.Sketch==null,"legacy diagnostic expeditions keep original layout");
            Check(StructureNames.ForGroup("Laboratory")=="rt_Laboratory" && StructureNames.ForGroup("rt_Laboratory")=="rt_Laboratory" &&
                  StructureNames.ForGroup("Дом V3 · School · 33")=="rt_Дом V3 · School · 33" &&
                  StructureNames.ForGroup("Настил моста")=="Настил моста" && StructureNames.ForGroup("Дом V3 · Rubble · 33")=="Дом V3 · Rubble · 33",
                  "RT names distinguish major structure roots from their collision children and debris");
            CheckRegionalSeeds();
            verifySketchWorld=true;
            Begin(aSeed, AntiMemory, newWorld:true, respawn:true);
            var first=world.Sketch;
            Check(state.mapVersion==1 && first!=null,"new expedition uses sketch world");
            if(first==null) yield break;

            var deadline=Time.realtimeSinceStartup+2.5f;
            while(!controller.isGrounded && Time.realtimeSinceStartup<deadline) yield return null;
            var spawn=world.Base;
            Check(controller.isGrounded && !Indoor && Vector2.Distance(new Vector2(spawn.x,spawn.z),SketchRegion.FromPixel(735,750))<4,
                "sketch southern spawn is at the authored entry on collidable ground");
            var lab=SketchSites.CellFor(SiteKind.Laboratory);
            var labPosition=world.SiteCenter(lab.x,lab.y);
            var sketchLab=SketchRegion.FromPixel(340,549);
            Check(Vector2.Distance(new Vector2(labPosition.x,labPosition.z),sketchLab)<75,
                "story laboratory stays in the drawn southwest foothills");
            var lake=first.Lake;
            Check(Vector2.Distance(lake,SketchRegion.FromPixel(552,352))<150 && first.Water(lake)>0,
                "the central lake is inside the generated water footprint");
            var extents=SketchRegion.FromPixel(1010,0)-SketchRegion.FromPixel(0,768);
            Check(extents.x>=12000 && extents.y>=9000,"map sketch spans at least twelve by nine kilometres");
            Check(first.Crossings.Exists(c=>c.rail&&!c.broken) && first.Crossings.Exists(c=>!c.rail&&!c.broken),
                "seeded river crossings include functioning road and railway bridges");
            var deck=first.Crossings.Find(c=>c.rail&&!c.broken);
            if(deck.dir.sqrMagnitude>.5f)
            {
                var bridgeProbe=new Vector3(deck.p.x,SketchRegion.WaterLevel+8,deck.p.y);
                world.LoadAround(bridgeProbe,true); Physics.SyncTransforms();
                Check(world.Sketch.Water(deck.p)>0 && Physics.Raycast(bridgeProbe,Vector3.down,out var deckHit,8,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    deckHit.collider.name=="Настил моста" && deckHit.point.y>SketchRegion.WaterLevel,
                    "actual railway bridge collider is above its seeded river");
                world.LoadAround(spawn,true); Physics.SyncTransforms();
            }
            var aHeight=world.Height(spawn.x+68,spawn.z+107);
            yield return CaptureFrame("sketch-spawn");
            Open(Panel.Map);
            yield return CaptureFrame("sketch-map-917331");
            Open(null);
            yield return VerifySketchTrains();
            world.LoadAround(labPosition,true); Physics.SyncTransforms();
            Check(Array.Exists(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Enter &&
                Vector3.Distance(i.transform.position,labPosition)<55),"the new laboratory streams a real story entrance");
            var approach=labPosition-Vector3.forward*18;
            approach.y=world.Height(approach.x,approach.z)+.24f;
            Teleport(approach,0);
            clock=ShiftLength*.36f;UpdateAmbience();
            yield return CaptureFrame("sketch-laboratory");

            foreach(int index in new[]{1,2,3,4})
            {
                var anchor=SketchSites.Points[index];
                var city=world.SiteCenter(anchor.Cell.x,anchor.Cell.y);
                world.LoadAround(city,true); Physics.SyncTransforms();
                var district=Array.Find(generated.GetComponentsInChildren<Transform>(),n=>n.name==StructureNames.Prefix+"Район · "+anchor.Name &&
                    n.GetComponentInChildren<MeshRenderer>()!=null && n.GetComponentInChildren<Collider>()!=null);
                Check(district!=null,"real streamed settlement: "+anchor.Name);
                if(index==3)
                {
                    Teleport(city+new Vector3(0,.35f,-6),0);
                    pitch=4;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                    yield return CaptureFrame("sketch-city");
                }
            }

            Check(SaveDisk.Write(state),"the sketch expedition can be saved");
            Begin(aSeed,-1,respawn:true);
            Check(world.Sketch!=null && state.mapVersion==1 && MaxRiverDelta(first,world.Sketch)<.001f &&
                Mathf.Abs(world.Height(spawn.x+68,spawn.z+107)-aHeight)<.001f,"continuing an expedition reproduces seed routes and elevations");
            Begin(bSeed,AntiMemory,newWorld:true,respawn:true);
            var next=world.Sketch;
            Check(next!=null && MaxRiverDelta(first,next)>25,"two different seeds move river courses by more than twenty-five metres");
            Check(next!=null && Vector2.Distance(first.Lake,next.Lake)<230 &&
                Vector2.Distance(new Vector2(world.Base.x,world.Base.z),new Vector2(spawn.x,spawn.z))<4,
                "new seed preserves general lake and spawn locations");
            Open(Panel.Map);
            yield return CaptureFrame("sketch-map-917332");
            Open(null);
            yield return VerifyNoclip();
            yield return VerifyCars();
            yield return VerifyBiomeWorld();
            verifySketchWorld=false;
        }

        IEnumerator VerifySketchTrains()
        {
            var traffic=world.RailTraffic;
            Check(traffic!=null && traffic.Engine(1)!=null && traffic.StationCount>=3,
                "new map has multiple real freight trains with station calls");
            if(traffic==null)yield break;
            var engine=traffic.Engine(0);
            Check(engine!=null && engine.GetComponentInChildren<MeshRenderer>()!=null,"locomotive is rendered in the game world");
            if(engine==null)yield break;
            var p=engine.position;
            var flat=new Vector2(p.x,p.z);
            Check(Mathf.Abs(p.y-world.RailHead(flat))<.08f && world.Sketch.Rail(flat)>0,
                "locomotive runs at the actual rail elevation");
            if(traffic.StationCount>0)
                Check(traffic.SpeedAt(traffic.StationPhase(0)+4)<.1f,"freight timetable dwells at a platform");
            var view=p+engine.right*10+engine.forward*5;
            view.y=world.Height(view.x,view.z)+.24f;
            world.LoadAround(view,true);Physics.SyncTransforms();
            var direction=p+Vector3.up*1.6f-engine.forward*2-view;
            Teleport(view,Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg);
            clock=ShiftLength*.36f;UpdateAmbience();
            yield return CaptureFrame("sketch-train");
            yield return new WaitForSecondsRealtime(1.7f);
            Check(Vector3.Distance(p,engine.position)>.35f &&
                world.Sketch.Rail(new Vector2(engine.position.x,engine.position.z))>0,"freight locomotive physically advances along seeded rails");
        }

        static float MaxRiverDelta(SketchRegion a,SketchRegion b)
        {
            if(a==null || b==null || a.Rivers.Length!=b.Rivers.Length) return -1;
            float maximum=0;
            for(int i=0;i<a.Rivers.Length;i++)
            {
                var old=a.Rivers[i];var current=b.Rivers[i];
                if(old.Length<2||current.Length<2)return -1;
                // Nearest distance to the other true route rather than only testing different arrays.
                foreach(var pos in old)
                {
                    float d=float.PositiveInfinity;
                    for(int j=1;j<current.Length;j++)
                    {
                        var tail=current[j-1];var v=current[j]-tail;
                        var u=Mathf.Clamp01(Vector2.Dot(pos-tail,v)/Mathf.Max(.0001f,v.sqrMagnitude));
                        d=Mathf.Min(d,Vector2.Distance(pos,tail+v*u));
                    }
                    maximum=Mathf.Max(maximum,d);
                }
            }
            return maximum;
        }
    }
}