using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyDenseCities(int oldSeed)
        {
            int originalMode=verifyUrbanStyleVersion;
            verifyUrbanStyleVersion=0;
            Begin(oldSeed,-1,respawn:true);
            var baseline=world.UrbanPlan.Buildings.ToArray();
            int[] oldCore=CountUrbanCore(baseline,154);
            int oldShops=world.CityShops.Count;
            Check(world.UrbanStyleVersion==0 && state.urbanStyleVersion==0 && baseline.Length>60,
                "dense city: test begins with an actual previously saved V3 city");

            verifyUrbanStyleVersion=1;
            // Deliberately replay the exact same seed under the new generator without saving over the old file.
            Begin(oldSeed,AntiMemory,newWorld:true,respawn:true);
            var plan=world.UrbanPlan;
            Check(world.UrbanStyleVersion==1 && state.urbanStyleVersion==1 && plan!=null,
                "dense city: new expeditions use the denser procedural block plan");
            if(plan==null){verifyUrbanStyleVersion=originalMode;yield break;}

            int[] newCore=CountUrbanCore(plan.Buildings,154);
            int was=oldCore[1]+oldCore[2]+oldCore[3], now=newCore[1]+newCore[2]+newCore[3];
            int more=0;for(int j=1;j<=3;j++)if(newCore[j]>oldCore[j]+2)more++;
            Debug.Log($"Sector 17 dense city telemetry: same-seed old total={baseline.Length}, dense total={plan.Buildings.Count}; old core={oldCore[1]}/{oldCore[2]}/{oldCore[3]}; dense core={newCore[1]}/{newCore[2]}/{newCore[3]}; style={world.UrbanStyleVersion}");
            Check(plan.Buildings.Count>=baseline.Length*1.14f && now>=was*1.20f && more>=2,
                "dense city: same seed has substantially more real lots including inside the city centres, not just at the outskirts");
            var valid=ValidateV3Lots(plan,world.Sketch,out int wet,out int pairs);
            Debug.Log($"Sector 17 dense city layout telemetry: wet lots={wet}; intersecting parcels={pairs}");
            Check(valid,"dense city: dense building footprints remain dry and do not overlap one another");

            var alleys=new int[4];var pavements=new int[4];int crates=0;
            foreach(var s in plan.Streets)
            {
                if(s.City<1||s.City>3)continue;
                if(s.Alley && s.Width>=1.8f && s.Width<=4.2f && s.Sidewalk<=.01f)alleys[s.City]++;
                else if(!s.Alley && s.Sidewalk>=1.0f)pavements[s.City]++;
            }
            foreach(var b in plan.Buildings)if(b.Crate)crates++;
            bool reserved=world.CityShops.Count>=Mathf.Max(4,oldShops-2);int hidden=0;
            foreach(var shop in world.CityShops)
            {
                if(world.IsAnomalousShop(shop.Key))hidden++;
                reserved&=!plan.Footprint(new Vector2(shop.Center.x,shop.Center.z),.25f);
            }
            Debug.Log($"Sector 17 dense streets telemetry: sidewalk routes={pavements[1]}/{pavements[2]}/{pavements[3]}; true alleys={alleys[1]}/{alleys[2]}/{alleys[3]}; crate lots={crates}");
            Check(alleys[1]>=5 && alleys[2]>=5 && alleys[3]>=5 && pavements[1]>=12 && pavements[2]>=12 && pavements[3]>=12,
                "dense city: each city has a pedestrian alley network and many genuine sidewalk routes");
            Check(crates>=8 && reserved && hidden==1,
                "dense city: house crate lots remain and the one hidden shop keeps a reserved non-overlapping doorway");

            yield return VerifyDenseStreetGeometry(plan);

            Begin(oldSeed,-1,respawn:true);
            var restored=world.UrbanPlan.Buildings;
            bool exact=SameV3Lots(baseline,restored,true,out _);
            if(exact)
            {
                var oldById=new Dictionary<int,UrbanLot>();
                foreach(var b in baseline)oldById.Add(b.Id,b);
                foreach(var b in restored)exact &= oldById.TryGetValue(b.Id,out var prior)&&b.Crate==prior.Crate &&
                    b.Floors==prior.Floors && Mathf.Abs(Mathf.DeltaAngle(b.Yaw,prior.Yaw))<.001f&&Mathf.Abs(b.Base-prior.Base)<.001f;
            }
            Check(world.UrbanStyleVersion==0 && state.urbanStyleVersion==0 && exact,
                "dense city: older check-point restores exact houses, foundations, rotation and crate addresses");

            const int newSaveSeed=713902;
            Begin(newSaveSeed,AntiMemory,newWorld:true,respawn:true);
            var persisted=world.UrbanPlan.Buildings.ToArray();
            bool written=SaveDisk.Write(state);
            verifyUrbanStyleVersion=0;
            Begin(newSaveSeed,-1,respawn:true);
            Check(written && world.UrbanStyleVersion==1 && state.urbanStyleVersion==1 &&
                SameV3Lots(persisted,world.UrbanPlan.Buildings,true,out _),
                "dense city: new city style and built addresses persist independently of current defaults");
            verifyUrbanStyleVersion=originalMode;
        }

        static int[] CountUrbanCore(IEnumerable<UrbanLot> set,float radius)
        {
            var n=new int[4];
            foreach(var lot in set)
            {
                if(lot.City<1||lot.City>3)continue;
                var cell=SketchSites.Points[lot.City].Cell;
                var center=new Vector2((cell.x+.5f)*WorldLayout.ChunkSize,(cell.y+.5f)*WorldLayout.ChunkSize);
                if((lot.Center-center).sqrMagnitude<radius*radius)n[lot.City]++;
            }
            return n;
        }

        IEnumerator VerifyDenseStreetGeometry(SketchUrbanPlan plan)
        {
            var avenue=ChooseDenseAvenue(plan,out var look,out var center);
            if(avenue.Width<8){Check(false,"dense city: real dense sidewalk and avenue can be selected");yield break;}
            var side=new Vector2(look.y,-look.x);
            var view=center+side*(avenue.Width*.5f+avenue.Sidewalk*.42f);
            world.LoadAround(new Vector3(view.x,0,view.y),true);Physics.SyncTransforms();
            var roads=Array.Find(generated.GetComponentsInChildren<MeshFilter>(),n=>
                n.name=="Городские улицы V3" && n.sharedMesh!=null && n.sharedMesh.vertexCount>120);
            Check(roads!=null && roads.GetComponent<MeshRenderer>()!=null && CountV3Buildings()>=5,
                "dense city: many close, collidable city buildings flank the actual paved street mesh");

            bool sidewalk=false;float curbDiff=0,actualCurb=0;
            for(int i=-9;i<=9&&!sidewalk;i++)
            {
                var streetCenter=center+look*i;var edge=streetCenter+side*(avenue.Width*.5f+avenue.Sidewalk*.48f);
                if(plan.SidewalkHeight(edge)<.08f || plan.SidewalkHeight(streetCenter)>.035f)continue;
                if(TryUrbanGround(edge,out float walk) && TryUrbanGround(streetCenter,out float road))
                {
                    curbDiff=walk-road;actualCurb=plan.SidewalkHeight(edge);
                    sidewalk=curbDiff>.055f && curbDiff<.38f;
                }
            }
            Debug.Log($"Sector 17 dense city curb telemetry: requested={actualCurb:F3}m, physical height difference={curbDiff:F3}m, sidewalk collision={sidewalk}");
            Check(sidewalk,"dense city: the raised curb and sidewalk are part of the actual collidable terrain, not just paint");

            int lamps=0,zebras=0,benches=0,treeRows=0;
            var markedCrossings=new List<Vector2>();
            foreach(var d in generated.GetComponentsInChildren<SketchStreetDetails>())
            {
                lamps+=d.LampCount;zebras+=d.CrosswalkCount;benches+=d.BenchCount;treeRows+=d.TreeCount;
                if(d.Crossings!=null)foreach(var local in d.Crossings){
                    var p=d.transform.TransformPoint(local);markedCrossings.Add(new Vector2(p.x,p.z));
                }
            }
            Debug.Log($"Sector 17 dense city real furniture: poles={lamps}, zebra crossings={zebras}, benches={benches}, trees={treeRows}");
            Check(lamps>=4 && zebras>=1 && benches>=1,
                "dense city: real street details along the pavement include lamp posts, marked crossings and benches");

            ViewV3Scene(view,center+look*65,.23f,-2);
            yield return new WaitForSecondsRealtime(.55f);
            yield return CaptureFrame("sketch-dense-city-street");
            clock=ShiftLength*.746f;lastNight=Night;UpdateAmbience();
            yield return new WaitForSecondsRealtime(.42f); // Pool refresh is capped at 0.30s, not every frame.
            int lit=0;
            foreach(var lamp in generated.GetComponentsInChildren<Light>())
                if(lamp.name.StartsWith("Свет улицы",StringComparison.Ordinal) && lamp.isActiveAndEnabled && lamp.intensity>.01f)lit++;
            Debug.Log($"Sector 17 dense city active dusk lights={lit}");
            Check(lit>=1&&lit<=5,"dense city: a bounded set of nearby working streetlights casts real evening illumination");
            yield return CaptureFrame("sketch-dense-city-dusk");

            bool crossed=false;
            markedCrossings.Sort((a,b)=>(a-view).sqrMagnitude.CompareTo((b-view).sqrMagnitude));
            foreach(var crossing in markedCrossings)
            {
                UrbanStreet street=default;float best=1.5f;
                foreach(var candidate in plan.Streets)
                {
                    if(candidate.City!=avenue.City||candidate.Alley||candidate.Sidewalk<1)continue;
                    var delta=candidate.B-candidate.A;
                    float t=Mathf.Clamp01(Vector2.Dot(delta,crossing-candidate.A)/Mathf.Max(.001f,delta.sqrMagnitude));
                    float d=Vector2.Distance(candidate.A+delta*t,crossing);
                    if(d>=best)continue;best=d;street=candidate;
                }
                if(street.Width<=0)continue;
                var axis=(street.B-street.A).normalized;
                var verge=new Vector2(axis.y,-axis.x);
                var from=crossing+verge*(street.Width*.5f+street.Sidewalk*.56f);
                var to=crossing-verge*(street.Width*.5f+street.Sidewalk*.56f);
                world.LoadAround(new Vector3(crossing.x,0,crossing.y),true);Physics.SyncTransforms();
                if(!TryUrbanGround(from,out float floor) || !TryUrbanGround(to,out _))continue;
                var pace=new Vector3(-verge.x,0,-verge.y);
                Teleport(new Vector3(from.x,floor+.12f,from.y),Mathf.Atan2(pace.x,pace.z)*Mathf.Rad2Deg);
                float goal=Vector2.Distance(from,to);
                for(int i=0;i<Mathf.CeilToInt(goal/.18f);i++)controller.Move(pace*.18f+Vector3.down*.08f);
                crossed=Vector2.Distance(new Vector2(PlayerPosition.x,PlayerPosition.z),to)<.9f;
                if(crossed)break;
            }
            Check(crossed,"dense city: the real player controller crosses a generated marked zebra from one raised sidewalk to the other");

            bool alleyWalkable=false;
            foreach(var street in plan.Streets)
            {
                if(!street.Alley || street.City!=avenue.City || Vector2.Distance(street.A,street.B)<5)continue;
                var foot=(street.B-street.A).normalized;
                var p=Vector2.Lerp(street.A,street.B,.23f);
                world.LoadAround(new Vector3(p.x,0,p.y),true);Physics.SyncTransforms();
                if(!TryUrbanGround(p,out float floor))continue;
                var direction=new Vector3(foot.x,0,foot.y);
                var start=new Vector3(p.x,floor+.15f,p.y);
                Teleport(start,Mathf.Atan2(foot.x,foot.y)*Mathf.Rad2Deg);
                for(int i=0;i<25;i++)controller.Move(direction*.17f+Vector3.down*.05f);
                if(Vector3.Dot(PlayerPosition-start,direction)>3.45f){alleyWalkable=true;break;}
            }
            Check(alleyWalkable,"dense city: a physically walkable narrow alley connects pedestrian routes between buildings");
        }

        bool TryUrbanGround(Vector2 p,out float level)
        {
            level=float.NegativeInfinity;
            var at=new Vector3(p.x,world.Height(p.x,p.y)+7,p.y);
            foreach(var hit in Physics.RaycastAll(at,Vector3.down,14,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(hit.collider.GetComponent<BenchGround>()!=null)level=Mathf.Max(level,hit.point.y);
            return !float.IsNegativeInfinity(level);
        }

        static UrbanStreet ChooseDenseAvenue(SketchUrbanPlan plan,out Vector2 direction,out Vector2 origin)
        {
            UrbanStreet winner=default;float best=-1;direction=origin=Vector2.zero;
            foreach(var street in plan.Streets)
            {
                if(street.Alley||street.Sidewalk<1.10f||street.Width<8)continue;
                var length=(street.B-street.A).magnitude;
                if(length<28)continue;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var forward=(street.B-street.A).normalized*sign;
                    var p=Vector2.Lerp(street.A,street.B,sign>0?.23f:.77f);
                    float left=0,right=0;var lateral=new Vector2(forward.y,-forward.x);
                    foreach(var b in plan.Buildings)
                    {
                        if(b.City!=street.City)continue;
                        var offset=b.Center-p;float distance=Vector2.Dot(offset,forward),margin=Vector2.Dot(offset,lateral);
                        if(distance<3||distance>128||Mathf.Abs(margin)>49)continue;
                        float weight=Mathf.Max(1,b.Floors)*Mathf.Lerp(1,.38f,distance/128);
                        if(margin<0)left+=weight;else right+=weight;
                    }
                    float value=Mathf.Min(left,right)*1.8f+.20f*(left+right)+(street.Main?1.6f:0);
                    if(value>best){best=value;winner=street;direction=forward;origin=p;}
                }
            }
            return winner;
        }
    }
}