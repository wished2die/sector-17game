using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyBiomeWorld()
        {
            // Previous suite deliberately ran on V1 and saved a real checkpoint there.
            int legacySeed=state.seed;
            var mountains=SketchRegion.FromPixel(335,520);
            var low=SketchRegion.FromPixel(681,718);
            float legacyMountain=world.Height(mountains.x,mountains.y);
            float legacyLow=world.Height(low.x,low.y);
            Check(state.mapVersion==1 && world.TerrainVersion==1,"terrain V2: old checkpoint retains its original terrain generation");

            const int v2Seed=910172;
            verifyTerrainVersion=2;
            Begin(v2Seed,AntiMemory,newWorld:true,respawn:true);
            var sketch=world.Sketch;
            Check(state.mapVersion==1 && state.terrainVersion==2 && world.TerrainVersion==2 && sketch!=null,
                "terrain V2: new expedition activates the detailed biome generation");
            if(sketch==null){verifyTerrainVersion=1;yield break;}

            float summit=float.NegativeInfinity, floor=float.PositiveInfinity, lowHigh=float.NegativeInfinity;
            for(int j=-7;j<=7;j++)for(int i=-7;i<=7;i++)
            {
                var point=mountains+new Vector2(i*123,j*106);
                if(sketch.Water(point)<-20)summit=Mathf.Max(summit,world.Height(point.x,point.y));
                var flat=low+new Vector2(i*40,j*27);
                if(sketch.Water(flat)<-10 && sketch.Road(flat)<-7){
                    float y=world.Height(flat.x,flat.y);floor=Mathf.Min(floor,y);lowHigh=Mathf.Max(lowHigh,y);
                }
            }
            Debug.Log($"Sector 17 relief telemetry: summit={summit:F1} m; dry lowland={floor:F1}–{lowHigh:F1} m; old range sample={legacyMountain:F1} m");
            Check(summit>215 && summit-floor>190 && lowHigh-floor>7 &&
                summit>legacyMountain+35,"terrain V2: pronounced ranges and varied rolling lowlands have measurable relief");

            var core=SketchRegion.FromPixel(630,481);
            Vector4 last=default;float blendJump=0;
            bool normalized=true, blended=false;
            for(int i=0;i<620;i++)
            {
                var p=core+new Vector2(-1.6f*i,-1.2f*i);
                var b=sketch.BiomeWeights(p);
                normalized &= Mathf.Abs(b.x+b.y+b.z+b.w-1)<.01f && b.x>=0 && b.y>=0 && b.z>=0 && b.w>=0;
                // This flag requires a genuinely mixed woodland transition, not just mixed open ground.
                blended |= b.x>.20f && b.x<.72f && Mathf.Max(b.y,Mathf.Max(b.z,b.w))>.15f;
                if(i>0)blendJump=Mathf.Max(blendJump,(b-last).magnitude);
                last=b;
            }
            Debug.Log($"Sector 17 biome telemetry: normalized={normalized}; mixed woodland={blended}; maximum adjacent 2m weight jump={blendJump:F3}");
            Check(normalized && blended && blendJump<.24f,"terrain V2: grassland-to-forest transitions blend normalized continuous biome weights");

            var forest=core; float best=-1;
            for(int j=-4;j<=4;j++)for(int i=-4;i<=4;i++)
            {
                var p=core+new Vector2(i*44,j*44);var b=sketch.BiomeWeights(p);
                if(sketch.Water(p)>-21 || sketch.Road(p)>-13 || sketch.Rail(p)>-15 || sketch.Mountain(p)>.3f)continue;
                float fitness=b.x-new Vector2(i,j).sqrMagnitude*.005f;
                if(fitness>best){best=fitness;forest=p;}
            }
            var treeView=new Vector3(forest.x,world.Height(forest.x,forest.y)+.22f,forest.y);
            world.LoadAround(treeView,true);Physics.SyncTransforms();
            int CountCanopy(Vector3 area)
            {
                int n=0;
                foreach(var tree in generated.GetComponentsInChildren<FellableTree>())
                {
                    var d=tree.transform.position-area;
                    if(d.x*d.x+d.z*d.z<39*39 && tree.Bark!=null && tree.Bark.enabled &&
                        tree.Key!=null && tree.Key.Contains("/canopy-v2/"))n++;
                }
                return n;
            }
            int canopy=CountCanopy(treeView);
            bool undergrowth=Array.Exists(generated.GetComponentsInChildren<MeshFilter>(),m=>
                m.sharedMesh!=null && m.sharedMesh.name.StartsWith("Подлесок") && m.sharedMesh.vertexCount>300);
            var quiet=low;float least=2;
            for(int j=-4;j<=4;j++)for(int i=-4;i<=4;i++)
            {
                var p=low+new Vector2(i*45,j*45);var b=sketch.BiomeWeights(p);
                if(sketch.Forest(p)>.10f || sketch.Water(p)>-21 || sketch.Road(p)>-13 || sketch.Rail(p)>-15 || b.x>=least)continue;
                least=b.x;quiet=p;
            }
            var plainView=new Vector3(quiet.x,world.Height(quiet.x,quiet.y),quiet.y);
            world.LoadAround(plainView,true);Physics.SyncTransforms();
            int openGround=CountCanopy(plainView);
            world.LoadAround(treeView,true);Physics.SyncTransforms();
            Debug.Log($"Sector 17 canopy telemetry: blend={sketch.BiomeWeights(forest).x:F2}; solid trees in 39m radius={canopy}; open lowland={openGround}; understory={undergrowth}");
            Check(canopy>=24 && canopy>=openGround+7 && undergrowth,
                "terrain V2: dense forest has more real fellable trunks than open country plus layered understory geometry");
            var crowns=new HashSet<Mesh>();
            bool anchored=true,animated=true;
            foreach(var tree in generated.GetComponentsInChildren<FellableTree>())
            {
                if(tree.GetComponent<LODGroup>()==null) continue;
                foreach(var filter in tree.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.sharedMesh;
                    if(!crowns.Add(mesh))continue;
                    var points=mesh.vertices;
                    var weights=mesh.colors32;
                    bool bends=false;
                    for(int i=0;i<points.Length;i++)
                    {
                        if(points[i].y<=3.35f && weights[i].a!=0)anchored=false;
                        if(points[i].y>3.35f && weights[i].a>80)bends=true;
                    }
                    var mat=filter.GetComponent<Renderer>().sharedMaterial;
                    animated &= bends && mat.IsKeywordEnabled("ZONE_WIND") && mat.shader.isSupported;
                }
            }
            Check(crowns.Count>=10 && anchored && animated,
                "woodland: diverse full and distant crowns sway above stationary bark");

            SelectBelt(BeltCount-1);
            Teleport(treeView,32);
            pitch=-4;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            noticeUntil=0;clock=ShiftLength*.36f;UpdateAmbience();
            yield return CaptureFrame("sketch-biome-forest");

            // Compare actual triangles at one biome border, not two samples of the same function.
            float edge=Mathf.Round(forest.x/48)*48;
            float cellZ=Mathf.Floor(forest.y/48)*48;
            var seam=new Vector3(edge,treeView.y,cellZ+24);
            world.LoadAround(seam,true);Physics.SyncTransforms();
            var meshColliders=generated.GetComponentsInChildren<MeshCollider>();
            Mesh TerrainAt(float x)=>Array.Find(meshColliders,m=>m.GetComponent<BenchGround>()!=null &&
                Mathf.Abs(m.transform.position.x-x)<.05f && Mathf.Abs(m.transform.position.z-cellZ)<.05f)?.sharedMesh;
            var left=TerrainAt(edge-48);var right=TerrainAt(edge);
            bool sameBoundary=SeamMatches(left,right,out float seamTint,out float seamHeight);
            Debug.Log($"Sector 17 seam telemetry: colour delta={seamTint:F4}; height delta={seamHeight:F4} m");
            Check(sameBoundary,"terrain V2: independent chunk meshes share matching edge heights and blended vertex colours");

            float worstRoad=0,worstRail=0;int samples=0;
            foreach(int route in new[]{5,7})
            {
                var road=sketch.Roads[route];
                for(int j=1;j<road.Length;j++)
                {
                    var direction=(road[j]-road[j-1]).normalized;
                    for(float meters=1;meters<Vector2.Distance(road[j-1],road[j]);meters+=13)
                    {
                        var p=road[j-1]+direction*meters;
                        if(sketch.Water(p)>-38 || sketch.Rail(p)>-8)continue;
                        var q=p+direction*2;
                        worstRoad=Mathf.Max(worstRoad,Mathf.Abs(world.DriveGround(p.x,p.y)-world.DriveGround(q.x,q.y)));
                        samples++;
                    }
                }
            }
            foreach(var c in sketch.Crossings)
            {
                if(!c.rail||c.broken)continue;
                for(int side=-1;side<=1;side+=2)
                for(float s=0;s<19;s+=2)
                {
                    var p=c.p+c.dir*side*(c.length*.5f+s);
                    var q=p+c.dir*side*2;
                    worstRail=Mathf.Max(worstRail,Mathf.Abs(world.RailHead(p)-world.RailHead(q)));
                }
            }
            Debug.Log($"Sector 17 corridor telemetry: road 2m peak grade delta={worstRoad:F2}; rail bridge approach 2m peak delta={worstRail:F2}; sampled road points={samples}");
            Check(samples>65 && worstRoad<1.10f && worstRail<2.1f,"terrain V2: road grades and actual railway bridge approaches remain traversable");
            Teleport(world.Base,0);
            world.LoadAround(world.Base,true);Physics.SyncTransforms();
            yield return null; // Runtime refresh activates a starter that was culled during the forest survey.
            var starter=world.VehicleNear(world.Base,18);
            var entrance=starter==null?null:Array.Find(starter.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Vehicle);
            if(entrance!=null)
            {
                var outward=Vector3.ProjectOnPlane(entrance.transform.position-starter.transform.position,Vector3.up).normalized;
                var p=entrance.transform.position+outward*1.35f;
                p.y=world.Height(p.x,p.z)+.24f;
                Physics.SyncTransforms();Teleport(p,0);
                AdvanceInteraction(entrance,true,true,.02f);
                bool entered=driving;
                var parked=starter.transform.position;
                for(int i=0;i<73;i++)StepCar(new Vector2(0,1),.025f,false);
                float travelled=Vector3.Distance(parked,starter.transform.position);
                float speed=starter.Speed;
                for(int i=0;i<65;i++)StepCar(Vector2.zero,.025f,true);
                bool exited=ExitVehicle();
                Debug.Log($"Sector 17 V2 car telemetry: entered={entered}; travelled={travelled:F2} m; speed={speed:F2} m/s; exited={exited}");
                Check(entered && travelled>7 && speed>4 && exited,
                    "terrain V2: starter vehicle drives down the actual yard lane and exits safely");
            }
            else
            {
                Debug.Log($"Sector 17 V2 car telemetry: exists={starter!=null}; active={starter!=null&&starter.gameObject.activeInHierarchy}; no door");
                Check(false,"terrain V2: starter vehicle drives down the actual yard lane and exits safely");
            }

            // Fly over an elevated shoulder and look DOWN the valley towards a second ridge.
            // A view directly into the steepest flank merely fills the entire camera with one rock face.
            Vector2 hillView=mountains, hillAim=mountains+Vector2.right*94;float scene=float.NegativeInfinity;
            for(int j=-13;j<=13;j++)for(int i=-13;i<=13;i++)
            {
                var p=mountains+new Vector2(i*43,j*43);
                if(sketch.Water(p)>-21 || sketch.Road(p)>-8)continue;
                float high=world.Height(p.x,p.y);
                if(high<156 || high>270)continue;
                for(int angle=0;angle<12;angle++)
                {
                    float rad=angle*Mathf.PI/6;
                    var axis=new Vector2(Mathf.Sin(rad),Mathf.Cos(rad));
                    var side=new Vector2(axis.y,-axis.x);
                    var near=p+axis*24f;var valley=p+axis*55f;var q=p+axis*105f;
                    float a=world.Height(near.x,near.y),b=world.Height(valley.x,valley.y),c=world.Height(q.x,q.y);
                    if(a>high-3 || b>high-13 || c<b+9 || c>high+9)continue;
                    float wings=0;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var f=near+side*sign*18;
                        wings=Mathf.Max(wings,world.Height(f.x,f.y)-high);
                    }
                    if(wings>7)continue;
                    float merit=.65f*(c-b)+Mathf.Min(high-b,50)*.5f+(high>199?7:0)-wings;
                    if(merit>scene){scene=merit;hillView=p;hillAim=q;}
                }
            }
            var slopeView=new Vector3(hillView.x,world.Height(hillView.x,hillView.y)+.22f,hillView.y);
            world.LoadAround(slopeView,true);Physics.SyncTransforms();
            var look=hillAim-hillView;
            Teleport(slopeView,Mathf.Atan2(look.x,look.y)*Mathf.Rad2Deg);
            RunCommand("noclip on");
            for(int i=0;i<34;i++)StepNoclip(Vector3.up,.025f,false);
            Debug.Log($"Sector 17 ridge shot telemetry: terrain={slopeView.y:F1} m; camera={eye.transform.position.y:F1} m; backdrop sample={world.Height(hillAim.x,hillAim.y):F1} m; score={scene:F1}");
            var aim=new Vector3(hillAim.x,world.Height(hillAim.x,hillAim.y)+.8f,hillAim.y)-eye.transform.position;
            pitch=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            noticeUntil=0;clock=ShiftLength*.36f;UpdateAmbience();
            yield return new WaitForSecondsRealtime(1.05f);
            yield return CaptureFrame("sketch-biome-mountains");
            RunCommand("noclip off");

            var remembered=world.Height(mountains.x,mountains.y);
            Check(SaveDisk.Write(state),"terrain V2: detailed layout can be checkpointed");
            Begin(v2Seed,-1,respawn:true);
            Check(state.mapVersion==1 && state.terrainVersion==2 && world.TerrainVersion==2 &&
                Mathf.Abs(world.Height(mountains.x,mountains.y)-remembered)<.001f,
                "terrain V2: detailed elevation and layout version survive a real save and reload");
            yield return VerifyHiddenStore();
            yield return VerifyWorldV3();
            Begin(legacySeed,-1,respawn:true);
            Check(state.mapVersion==1 && world.TerrainVersion==1 &&
                Mathf.Abs(world.Height(mountains.x,mountains.y)-legacyMountain)<.001f &&
                Mathf.Abs(world.Height(low.x,low.y)-legacyLow)<.001f,
                "terrain V2: a V1 checkpoint loaded by the current build has exactly its previous heights");
            verifyTerrainVersion=1;
        }

        static bool SeamMatches(Mesh left,Mesh right,out float tint,out float height)
        {
            tint=height=0;
            if(left==null || right==null)return false;
            Dictionary<int,(float,Color)> Samples(Mesh mesh,float x)
            {
                var vertices=mesh.vertices;var colors=mesh.colors;
                var edge=new Dictionary<int,(float,Color)>();
                if(colors.Length!=vertices.Length)return edge;
                for(int i=0;i<vertices.Length;i++)
                {
                    if(Mathf.Abs(vertices[i].x-x)>.01f)continue;
                    edge[Mathf.RoundToInt(vertices[i].z*100)]=(vertices[i].y,colors[i]);
                }
                return edge;
            }
            var a=Samples(left,48);var b=Samples(right,0);
            if(a.Count<20 || b.Count!=a.Count)return false;
            foreach(var item in a)
            {
                if(!b.TryGetValue(item.Key,out var value))return false;
                height=Mathf.Max(height,Mathf.Abs(item.Value.Item1-value.Item1));
                var c=item.Value.Item2-value.Item2;
                tint=Mathf.Max(tint,Mathf.Abs(c.r)+Mathf.Abs(c.g)+Mathf.Abs(c.b));
            }
            return tint<.09f && height<.004f;
        }
    }
}
