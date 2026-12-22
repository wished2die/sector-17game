using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyWorldV3()
        {
            int beforeSeed=state.seed, beforeTerrain=state.terrainVersion, beforeShopMode=verifyShopVersion;
            var oldRiverWidths=(float[])world.Sketch.RiverWidths.Clone();
            float oldRoadWidth=world.Sketch.RoadHalfWidth(0);
            var legacyProbe=SketchRegion.FromPixel(334,519);
            float oldHeight=world.Height(legacyProbe.x,legacyProbe.y);
            const int v3Seed=932167, nextSeed=932171;
            verifyTerrainVersion=3;
            verifyShopVersion=1;
            Begin(v3Seed,AntiMemory,newWorld:true,respawn:true);
            var sketch=world.Sketch;
            var plan=world.UrbanPlan;
            Check(state.mapVersion==1 && state.terrainVersion==3 && world.TerrainVersion==3 && plan!=null,
                "world V3: new expedition activates live procedural town and world generation");
            if(sketch==null || plan==null){verifyTerrainVersion=2;verifyShopVersion=beforeShopMode;yield break;}

            bool four=true;
            for(int i=0;i<oldRiverWidths.Length;i++)four &= Mathf.Abs(sketch.RiverWidths[i]-4*oldRiverWidths[i])<.001f;
            Check(four,"world V3: every seeded river branch is exactly four times as wide as V2");
            Check(sketch.RoadHalfWidth(0)>oldRoadWidth*1.48f && sketch.TrackScale>=1.49f,
                "world V3: main roads and rail gauge are wider than in the previous layout");
            int anomalyCount=0;bool anomalyDoor=false;
            foreach(var shop in world.CityShops)
            {
                if(!world.IsAnomalousShop(shop.Key))continue;
                anomalyCount++;
                world.LoadAround(shop.Front,true);Physics.SyncTransforms();
                anomalyDoor|=Array.Exists(generated.GetComponentsInChildren<Interaction>(),i=>
                    i.Kind==ActionKind.Enter && i.Code=="retail" && i.Key==shop.Key && i.Label=="Открыть дверь");
            }
            Check(world.HasHiddenShops && world.CityShops.Count>3 && anomalyCount==1 && anomalyDoor,
                "world V3: several indistinguishable shops retain exactly one live hidden entrance without revealing it");
            yield return VerifyWideRiversV3(sketch);

            var kinds=new HashSet<UrbanBuildingKind>();var byCity=new int[4];var streets=new int[4];
            foreach(var lot in plan.Buildings){if(lot.City>0&&lot.City<=3)byCity[lot.City]++;kinds.Add(lot.Kind);}
            foreach(var street in plan.Streets)if(street.City>0&&street.City<=3)streets[street.City]++;
            Debug.Log($"Sector 17 V3 towns telemetry: buildings={byCity[1]}/{byCity[2]}/{byCity[3]}; streets={streets[1]}/{streets[2]}/{streets[3]}; distinct kinds={kinds.Count}");
            Check(byCity[1]>=20 && byCity[2]>=20 && byCity[3]>=20 && streets[1]>=4 && streets[2]>=4 && streets[3]>=4 && kinds.Count>=4,
                "world V3: all three ruin cities contain street networks, varied actual building lots and identifiable districts");
            var valid=ValidateV3Lots(plan,sketch,out int wetLots,out int overlapping);
            Debug.Log($"Sector 17 V3 lot telemetry: wet lots={wetLots}, intersecting pairs={overlapping}");
            Check(valid,"world V3: building pads avoid water and overlapping oriented footprints");
            yield return VerifyV3Streets(plan);

            var peak=SketchRegion.FromPixel(333,518);
            var ridge=peak+new Vector2(585,-220);
            world.LoadAround(new Vector3(ridge.x,0,ridge.y),true);Physics.SyncTransforms();
            ViewV3Scene(ridge,peak,.28f,-5);
            Check(eye.farClipPlane==57500 && world.DrawDistance(false)==57500,"landscape: 57.5 km ground view distance");
            RunCommand("weather sun");
            float fair=sun.intensity;
            RunCommand("weather cloudy");
            Check(fair>sun.intensity && sky.GetFloat("_Clear")==0,"landscape: sun and cloud controls affect directional light and cloud cover");
            RunCommand("weather auto");
            Check(weatherOverride<0 && sky.GetFloat("_Clear")>.8f,"landscape: natural bright mornings resume");
            RunCommand("noclip on");
            for(int i=0;i<29;i++)StepNoclip(Vector3.up,.025f,true);
            pitch=-2;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            yield return new WaitForSecondsRealtime(1.05f);
            var far=Array.Find(generated.GetComponentsInChildren<MeshFilter>(),m=>m.name=="Дальний рельеф");
            var skyline=Array.Find(generated.GetComponentsInChildren<MeshFilter>(),m=>m.name=="Горизонт Зоны");
            bool distantGeometry=far!=null && far.sharedMesh!=null && far.sharedMesh.vertexCount>1000 &&
                skyline!=null && skyline.sharedMesh!=null && skyline.GetComponent<Collider>()==null &&
                skyline.sharedMesh.bounds.size.x>=160000 && skyline.sharedMesh.bounds.size.z>=160000 &&
                eye.farClipPlane==75000 && far.GetComponent<Collider>()==null &&
                far.GetComponent<MeshRenderer>()!=null && far.GetComponent<MeshRenderer>().enabled;
            Check(distantGeometry,"world V3: playable camera streams a real distant mountain polygon mesh without invisible collision");
            yield return CaptureFrame("sketch-v3-mountains");
            RunCommand("noclip off");

            var savedLots=plan.Buildings.ToArray();
            float checkpointHeight=world.Height(legacyProbe.x,legacyProbe.y);
            Check(SaveDisk.Write(state),"world V3: terrain and town version can be written to a real checkpoint");
            Begin(v3Seed,-1,respawn:true);
            Check(world.TerrainVersion==3 && SameV3Lots(savedLots,world.UrbanPlan.Buildings,true,out _) &&
                Mathf.Abs(world.Height(legacyProbe.x,legacyProbe.y)-checkpointHeight)<.001f,
                "world V3: save/load preserves the exact same seeded city footprints and terrain");
            yield return VerifyHouseLoot();
            Begin(nextSeed,AntiMemory,newWorld:true,respawn:true);
            SameV3Lots(savedLots,world.UrbanPlan.Buildings,false,out int changed);
            Check(changed>Mathf.Max(15,savedLots.Length/15),"world V3: another seed changes street-adjacent footprints and building kinds in actual city plans");

            yield return VerifyBrokenBridgesV3(v3Seed);
            yield return VerifyDenseCities(v3Seed);
            yield return VerifyProceduralLayout();
            Begin(beforeSeed,-1,respawn:true);
            Check(state.terrainVersion==beforeTerrain && world.TerrainVersion==2 && world.UrbanPlan==null &&
                Mathf.Abs(world.Height(legacyProbe.x,legacyProbe.y)-oldHeight)<.001f,
                "world V3: continuing a V2 checkpoint keeps prior city and terrain without relocation");
            verifyTerrainVersion=2;
            verifyShopVersion=beforeShopMode;
        }

        IEnumerator VerifyWideRiversV3(SketchRegion sketch)
        {
            var branch=sketch.Rivers[0];
            int i=branch.Length*3/5;
            var channel=branch[i];
            Vector2 tangent=(branch[i+1]-branch[i-1]).normalized;
            Vector2 across=new Vector2(-tangent.y,tangent.x);
            var riverBed=new Vector3(channel.x,SketchRegion.WaterLevel+.4f,channel.y);
            world.LoadAround(riverBed,true);Physics.SyncTransforms();
            bool waterGeometry=Array.Exists(generated.GetComponentsInChildren<MeshFilter>(),m=>
                m.sharedMesh!=null && m.sharedMesh.vertexCount>9 && m.GetComponent<Renderer>()!=null &&
                m.GetComponent<Renderer>().sharedMaterial!=null && m.GetComponent<Renderer>().sharedMaterial.shader!=null &&
                m.GetComponent<Renderer>().sharedMaterial.shader.name.IndexOf("SketchWater",StringComparison.OrdinalIgnoreCase)>=0);
            float measuredWater=sketch.Water(channel);
            bool bottom=Array.Exists(Physics.RaycastAll(riverBed,Vector3.down,8,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),hit=>
                hit.collider.GetComponent<BenchGround>()!=null && hit.point.y<SketchRegion.WaterLevel-.12f);
            Debug.Log($"Sector 17 V3 river telemetry: main half-width {sketch.RiverWidths[0]:F1}m; wet center distance {measuredWater:F1}m; water mesh={waterGeometry}; bed={bottom}");
            Check(bottom && waterGeometry && measuredWater>13 && sketch.Water(channel+across*11)>0 && sketch.Water(channel-across*11)>0,
                "world V3: widened river renders across the widened actual carved, collidable bed");
            var riverView=channel+across*47;
            world.LoadAround(new Vector3(riverView.x,0,riverView.y),true);Physics.SyncTransforms();
            ViewV3Scene(riverView,channel+tangent*24,.45f,-8);
            yield return CaptureFrame("sketch-v3-wide-river");

            var road=sketch.Crossings.Find(c=>c.span!=null && !c.broken && !c.rail && c.length>=35);
            var rail=sketch.Crossings.Find(c=>c.span!=null && !c.broken && c.rail && c.length>=35);
            bool roadWet=CheckV3Deck(road,out float roadGrade);
            bool railWet=CheckV3Deck(rail,out float railGrade);
            float installed=rail.span!=null?world.RailHead(rail.p):0;
            Debug.Log($"Sector 17 V3 bridge telemetry: road span={road.length:F1}m grade={roadGrade:F2}; rail span={rail.length:F1}m grade={railGrade:F2} railhead={installed:F2}");
            Check(roadWet && railWet && roadGrade<.78f && railGrade<.78f && installed>SketchRegion.WaterLevel+1,
                "world V3: roads and railway have solid route-following bridges and continuous physical approaches");
            var locomotive=world.RailTraffic.Engine(0);
            var collider=locomotive==null?null:locomotive.GetComponent<BoxCollider>();
            float physicalWidth=collider==null?0:collider.size.x*locomotive.lossyScale.x;
            Check(locomotive!=null && physicalWidth>3.1f && locomotive.lossyScale.y>1.3f &&
                locomotive.lossyScale.z>1.3f && world.RailTraffic.CarSpacing>12.7f && rail.width>physicalWidth+1.5f,
                "world V3: enlarged train bodies and physical collider fit wider tracks and bridge with safe consist spacing");
            if(road.span!=null)VerifyBridgeDriveV3(road);
            if(locomotive!=null)
            {
                var point=locomotive.position+locomotive.right*14.5f+locomotive.forward*5;
                world.LoadAround(point,true);Physics.SyncTransforms();
                ViewV3Scene(new Vector2(point.x,point.z),new Vector2(locomotive.position.x,locomotive.position.z)-new Vector2(locomotive.forward.x,locomotive.forward.z)*3.2f,.25f,-2);
                yield return CaptureFrame("sketch-v3-train");
            }
        }

        void VerifyBridgeDriveV3(SketchRegion.Crossing road)
        {
            var car=world.VehicleNear(world.Base,18);
            if(car==null){Check(false,"world V3: vehicle available for wide bridge test");return;}
            float start=Mathf.Clamp(road.midArc-12,road.span.Low+4,road.span.High-8);
            Vector2 p=road.span.At(start), dir=road.span.Direction(start);
            world.LoadAround(new Vector3(p.x,0,p.y),true);Physics.SyncTransforms();
            var supports=Physics.RaycastAll(new Vector3(p.x,SketchRegion.WaterLevel+10,p.y),
                Vector3.down,16,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            int deck=Array.FindIndex(supports,h=>V3MatchesDeck(h,road));
            if(deck<0){Check(false,"world V3: actual vehicle test approach has a solid bridge deck");return;}
            car.Yaw=Mathf.Atan2(dir.x,dir.y)*Mathf.Rad2Deg;
            var rotation=Quaternion.Euler(0,car.Yaw,0);
            var position=supports[deck].point;
            float total=0;int grounded=0;
            foreach(int end in new[]{-1,1})foreach(int side in new[]{-1,1})
            {
                var wheel=position+rotation*(Vector3.forward*(end*SketchCarArt.HalfWheelbase)+
                    Vector3.right*(side*SketchCarArt.HalfTrack*.88f));
                if(CarFoot(wheel,out float h)){total+=h;grounded++;}
            }
            if(grounded==4)position.y=total*.25f;
            car.transform.SetPositionAndRotation(position+Vector3.up*.035f,rotation);
            world.LoadAround(car.transform.position,true);Physics.SyncTransforms();
            var door=Array.Find(car.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Vehicle);
            if(door==null){Check(false,"world V3: relocated car on bridge has an active driver door");return;}
            var at=car.transform.position;
            Teleport(at-car.transform.right*2.15f+.15f*car.transform.forward,car.Yaw);
            AdvanceInteraction(door,true,true,.02f);
            for(int i=0;i<78;i++)
            {
                var near=road.span.At(start+i*.18f+5);
                var offset=near-new Vector2(car.transform.position.x,car.transform.position.z);
                float yawAim=Mathf.Atan2(offset.x,offset.y)*Mathf.Rad2Deg;
                StepCar(new Vector2(Mathf.Clamp(Mathf.DeltaAngle(car.Yaw,yawAim)/19,-.75f,.75f),1),.025f,false);
            }
            float driven=Vector3.Distance(at,car.transform.position);
            for(int i=0;i<62;i++)StepCar(Vector2.zero,.025f,true);
            Debug.Log($"Sector 17 V3 bridge car telemetry: seated={driving}; travelled={driven:F1}m; car elevation={car.transform.position.y:F2}");
            if(driven<=8)
            {
                var from=car.transform.position;
                var forward=car.transform.forward;var right=car.transform.right;
                float r=SketchCarArt.HalfTrack*.88f, z=SketchCarArt.HalfWheelbase;
                var wheels=new List<string>();
                foreach(int pair in new[]{-1,1})foreach(int side in new[]{-1,1})
                {
                    bool ok=CarFoot(from+forward*(z*pair+.005f)+right*(r*side),out float h);
                    wheels.Add(ok?h.ToString("F2"):"none");
                }
                var ext=new Vector3(.86f,.52f,1.92f);
                var center=from+Vector3.up;
                var solids=new List<string>();
                void AddSolid(Collider c)
                {
                    if(c==null || c==car.Collider || CarSurface(c))return;
                    string path=c.name+" / "+(c.transform.parent!=null?c.transform.parent.name:"root");
                    if(!solids.Contains(path))solids.Add(path);
                }
                foreach(var c in Physics.OverlapBox(center+forward*.005f,ext,car.transform.rotation,NoclipGroundMask,QueryTriggerInteraction.Ignore))AddSolid(c);
                foreach(var h in Physics.BoxCastAll(center,ext,forward,car.transform.rotation,.085f,NoclipGroundMask,QueryTriggerInteraction.Ignore))AddSolid(h.collider);
                float platformDistance=float.PositiveInfinity;
                foreach(var stop in world.Sites.Stops)platformDistance=Mathf.Min(platformDistance,Vector2.Distance(p,stop.Platform));
                Debug.Log($"Sector 17 bridge blocker: seed={state.seed}; start=({p.x:F0},{p.y:F0}); rail distance={world.Sketch.Rail(p):F2}; station distance={platformDistance:F2}; deck={road.span.DeckHeight:F2}; wheels={string.Join("|",wheels)}; obstacle={string.Join("|",solids)}");
            }
            Check(driven>8 && car.transform.position.y>SketchRegion.WaterLevel+1,
                "world V3: a real vehicle drives over the wide water on the streamed bridge deck");
            ResetDriving();
        }

        static bool V3MatchesDeck(RaycastHit hit,SketchRegion.Crossing crossing)
        {
            if(hit.collider.name!="Настил моста" || Mathf.Abs(hit.point.y-crossing.span.DeckHeight)>.25f)return false;
            string owner=crossing.rail?"Железнодорожный мост":"Мост";
            for(var p=hit.collider.transform.parent;p!=null;p=p.parent)
                if(p.name==owner)return true;
            return false;
        }

        bool V3BothDeckEnds(SketchRegion.Crossing road)
        {
            if(road.span==null)return false;
            foreach(float arc in new[]{road.span.Low+2.25f,road.span.High-2.25f})
            {
                var p=road.span.At(arc);
                var from=new Vector3(p.x,road.span.DeckHeight+6,p.y);
                world.LoadAround(from,true);Physics.SyncTransforms();
                var hits=Physics.RaycastAll(from,Vector3.down,8,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(!Array.Exists(hits,h=>V3MatchesDeck(h,road)))return false;
            }
            return true;
        }

        bool CheckV3Deck(SketchRegion.Crossing c,out float grade)
        {
            grade=float.PositiveInfinity;
            if(c.span==null || world.Sketch.Water(c.p)<=2)return false;
            world.LoadAround(new Vector3(c.p.x,0,c.p.y),true);Physics.SyncTransforms();
            var hits=Physics.RaycastAll(new Vector3(c.p.x,SketchRegion.WaterLevel+11,c.p.y),Vector3.down,16,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(!Array.Exists(hits,h=>V3MatchesDeck(h,c)))return false;
            grade=0;int samples=0;var span=c.span;
            for(int side=-1;side<=1;side+=2)
            {
                float edge=side<0?span.Low:span.High;
                for(int s=2;s<11;s+=2)
                {
                    var p=span.At(edge+side*s);
                    var q=span.At(edge+side*(s+2));
                    var at=new Vector3(p.x,SketchRegion.WaterLevel+30,p.y);
                    var to=new Vector3(q.x,SketchRegion.WaterLevel+30,q.y);
                    if(!Physics.Raycast(at,Vector3.down,out var a,45,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        !Physics.Raycast(to,Vector3.down,out var b,45,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    grade=Mathf.Max(grade,Mathf.Abs(a.point.y-b.point.y)*.5f);samples++;
                }
            }
            return samples>=4;
        }

        IEnumerator VerifyV3Streets(SketchUrbanPlan plan)
        {
            for(int city=1;city<=3;city++)
            {
                int found=0;
                foreach(var lot in plan.Buildings)
                {
                    if(lot.City!=city)continue;
                    var address=new Vector3(lot.Center.x,world.Height(lot.Center.x,lot.Center.y),lot.Center.y);
                    world.LoadAround(address,true);Physics.SyncTransforms();
                    found=CountV3Buildings();
                    if(found>=3)break;
                }
                Check(found>=3,"world V3: city "+city+" streams real rendered houses with solid collision");
            }

            var avenue=ChooseV3Avenue(plan);
            if(avenue.Width>0)
            {
                var axis=(avenue.B-avenue.A).normalized;
                var start=Vector2.Lerp(avenue.A,avenue.B,.19f);
                var fromOtherEnd=Vector2.Lerp(avenue.A,avenue.B,.81f);
                float Ahead(Vector2 p,Vector2 d)
                {
                    float score=0;
                    foreach(var lot in plan.Buildings)
                    {
                        if(lot.City!=avenue.City)continue;
                        var offset=lot.Center-p;float distance=Vector2.Dot(offset,d);
                        if(distance<18||distance>300||Mathf.Abs(offset.x*d.y-offset.y*d.x)>83)continue;
                        score+=Mathf.Max(1,lot.Floors)*Mathf.Lerp(1,.38f,distance/300);
                    }
                    return score;
                }
                if(Ahead(fromOtherEnd,-axis)>Ahead(start,axis)){start=fromOtherEnd;axis=-axis;}
                world.LoadAround(new Vector3(start.x,0,start.y),true);Physics.SyncTransforms();
                Check(plan.Paved(start,.01f) && CountV3Buildings()>2,"world V3: a procedural road crosses a streamed district instead of a static card");
                var urbanFar=Array.Find(generated.GetComponentsInChildren<MeshFilter>(),m=>m.name=="Дальние корпуса кварталов");
                Check(world.UrbanFarCount>0 && world.UrbanFarCount<=146 && urbanFar!=null && urbanFar.sharedMesh!=null &&
                    urbanFar.sharedMesh.vertexCount>200 && urbanFar.GetComponent<Collider>()==null,
                    "world V3: the actual neighborhoods beyond active chunks have a bounded distant skyline with no proxy collision");
                ViewV3Scene(start,start+axis*55,.23f,-2);
                yield return CaptureFrame("sketch-v3-city-street");
                RunCommand("noclip on");
                for(int i=0;i<18;i++)StepNoclip(Vector3.up,.025f,false);
                pitch=9;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                yield return CaptureFrame("sketch-v3-city-skyline");
                RunCommand("noclip off");
            }
            else Check(false,"world V3: procedural town streets are represented in the generated playing field");

            var entry=FindV3AccessibleHouse();
            if(entry==null)
            {
                foreach(var lot in plan.Buildings)
                {
                    if(lot.City!=3)continue;
                    world.LoadAround(new Vector3(lot.Center.x,0,lot.Center.y),true);Physics.SyncTransforms();
                    entry=FindV3AccessibleHouse();
                    if(entry!=null)break;
                }
            }
            bool enteredInterior=false;
            if(entry!=null)
            {
                var outside=MarkerV3(entry,"Открытый вход");var inside=MarkerV3(entry,"Доступный пол");
                if(outside!=null && inside!=null)
                {
                    Vector3 entryAxis=Vector3.ProjectOnPlane(inside.position-outside.position,Vector3.up).normalized;
                    var p=outside.position-entryAxis*.86f+Vector3.up*.15f;
                    Teleport(p,Mathf.Atan2(entryAxis.x,entryAxis.z)*Mathf.Rad2Deg);
                    var there=new Vector3(inside.position.x,p.y,inside.position.z);
                    var length=Vector3.Distance(p,there);
                    bool clear=!Physics.Raycast(p+Vector3.up*.9f,entryAxis,length-.1f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    if(clear)
                    {
                        for(int i=0;i<Mathf.CeilToInt(length/.24f);i++)
                            controller.Move(entryAxis*.24f+Vector3.down*.028f);
                        enteredInterior=Vector3.Distance(new Vector3(PlayerPosition.x,0,PlayerPosition.z),
                            new Vector3(inside.position.x,0,inside.position.z))<1.10f &&
                            Physics.Raycast(inside.position+Vector3.up*1.35f,Vector3.down,out var hit,2.4f,
                                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(entry);
                    }
                }
            }
            Check(enteredInterior,"world V3: a real walking controller enters a ruin through an unobstructed door onto its solid floor");
            Check(plan.Buildings.Exists(x=>x.Crate),"world V3: loot crates are assigned to actual generated home lots");
        }

        void ViewV3Scene(Vector2 view,Vector2 target,float height,float lean)
        {
            var p=new Vector3(view.x,world.Height(view.x,view.y)+height,view.y);
            var aim=target-view;
            Teleport(p,Mathf.Atan2(aim.x,aim.y)*Mathf.Rad2Deg);
            pitch=lean;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            SelectBelt(BeltCount-1);noticeUntil=0;clock=ShiftLength*.36f;UpdateAmbience();
        }

        int CountV3Buildings()
        {
            int count=0;
            foreach(var node in generated.GetComponentsInChildren<Transform>())
                if(node.name.StartsWith("Дом V3 · ",StringComparison.Ordinal) && node.GetComponentInChildren<MeshRenderer>()!=null &&
                   Array.Exists(node.GetComponentsInChildren<Collider>(),c=>c.enabled&&!c.isTrigger))count++;
            return count;
        }

        static Transform MarkerV3(Transform home,string label)=>
            Array.Find(home.GetComponentsInChildren<Transform>(),n=>n.name==label);

        Transform FindV3AccessibleHouse()=>Array.Find(generated.GetComponentsInChildren<Transform>(),n=>
            n.name.StartsWith("Дом V3 · ",StringComparison.Ordinal)&&MarkerV3(n,"Открытый вход")!=null&&MarkerV3(n,"Доступный пол")!=null);

        static UrbanStreet ChooseV3Avenue(SketchUrbanPlan plan)
        {
            UrbanStreet winner=default;float score=-1;
            foreach(var street in plan.Streets)
            {
                float length=Vector2.Distance(street.A,street.B);
                if(street.City!=3 || length<26)continue;
                int left=0,right=0;var aim=(street.B-street.A).normalized;
                Vector2 side=new Vector2(-aim.y,aim.x),center=(street.A+street.B)*.5f;
                foreach(var home in plan.Buildings)
                {
                    if(home.City!=3||Vector2.Distance(home.Center,center)>61)continue;
                    if(Vector2.Dot(home.Center-center,side)>0) right+=Mathf.Max(home.Floors,1);
                    else left+=Mathf.Max(home.Floors,1);
                }
                float want=Mathf.Min(left,right)+.04f*Mathf.Min(length,160)+(street.Main?1.5f:0);
                if(want>score){winner=street;score=want;}
            }
            return winner;
        }

        static bool ValidateV3Lots(SketchUrbanPlan plan,SketchRegion sketch,out int wet,out int pairs)
        {
            wet=0;pairs=0;
            Vector2 AlongX(UrbanLot b){float a=b.Yaw*Mathf.Deg2Rad;return new Vector2(Mathf.Cos(a),-Mathf.Sin(a));}
            Vector2 AlongZ(Vector2 x)=>new Vector2(-x.y,x.x);
            var houses=plan.Buildings;
            for(int i=0;i<houses.Count;i++)
            {
                var a=houses[i];var ax=AlongX(a);var az=AlongZ(ax);
                bool inWater=sketch.Water(a.Center)>.08f;
                for(int j=-1;j<=1;j++)
                for(int k=-1;k<=1;k++)
                {
                    var p=a.Center+ax*(j*a.Size.x*.5f)+az*(k*a.Size.y*.5f);
                    inWater|=sketch.Water(p)>.08f;
                }
                if(inWater)wet++;
                for(int j=0;j<i;j++)
                {
                    var b=houses[j];if(a.City!=b.City)continue;
                    var d=b.Center-a.Center;
                    float bound=(a.Size.magnitude+b.Size.magnitude)*.5f;
                    if(d.sqrMagnitude>bound*bound)continue;
                    var bx=AlongX(b);var bz=AlongZ(bx);
                    bool OverlapsOn(Vector2 axis)
                    {
                        float radius=.5f*(Mathf.Abs(Vector2.Dot(axis,ax))*a.Size.x+Mathf.Abs(Vector2.Dot(axis,az))*a.Size.y+
                            Mathf.Abs(Vector2.Dot(axis,bx))*b.Size.x+Mathf.Abs(Vector2.Dot(axis,bz))*b.Size.y);
                        return Mathf.Abs(Vector2.Dot(d,axis))<radius-.09f;
                    }
                    if(OverlapsOn(ax)&&OverlapsOn(az)&&OverlapsOn(bx)&&OverlapsOn(bz))pairs++;
                }
            }
            return wet==0&&pairs==0;
        }

        static bool SameV3Lots(UrbanLot[] a,List<UrbanLot> b,bool compareExact,out int changed)
        {
            changed=Mathf.Abs(a.Length-b.Count);
            var lookup=new Dictionary<int,UrbanLot>();
            foreach(var lot in b)lookup[lot.Id]=lot;
            foreach(var baseline in a)
            {
                if(!lookup.TryGetValue(baseline.Id,out var now) || now.Kind!=baseline.Kind ||
                    (now.Center-baseline.Center).sqrMagnitude>(compareExact ? .00001f : .30f) ||
                    (now.Size-baseline.Size).sqrMagnitude>(compareExact ? .00001f : .15f))
                    changed++;
            }
            return changed==0;
        }
    }
}
