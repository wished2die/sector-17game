using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Production render-only rails: independently reconstruct the real top
        // strips from their actual streamed MeshFilter vertices. No new colliders,
        // fake rails, projected analytic track curve, or modified train transform.
        struct Rail084Strip { internal Vector3 A,B; }
        List<Rail084Strip> Rail084ActualStrips(Vector3 around,bool metro)
        {
            var result=new List<Rail084Strip>();
            string meshName=metro?"Непрерывная обделка и рельсы":"Рельсы и шпалы";
            // Match the intended authored rail-top palette, not the old pre-FIX15 tint.
            // Mesh role/name, top-strip geometry, measured gauge and support are still required.
            var tint=metro?new Color(.53f,.52f,.45f):new Color(.58f,.55f,.49f);
            foreach(var mf in generated.GetComponentsInChildren<MeshFilter>()){
                var mesh=mf.sharedMesh;if(!mesh||!mesh.isReadable||mesh.name!=meshName)continue;
                var mr=mf.GetComponent<MeshRenderer>();if(!mr||!mr.enabled||mr.bounds.SqrDistance(around)>35*35)continue;
                var v=mesh.vertices;var c=mesh.colors;if(v.Length!=c.Length||v.Length%4!=0)continue;
                for(int i=0;i<v.Length;i+=4){
                    var color=c[i];if(Mathf.Abs(color.r-tint.r)>.001f||Mathf.Abs(color.g-tint.g)>.001f||Mathf.Abs(color.b-tint.b)>.001f)continue;
                    var width=v[i+3]-v[i];float w=Vector3.ProjectOnPlane(width,Vector3.up).magnitude;
                    // Ignore vertical painted wall strips and rail web sides.
                    if(w<.07f||w>.22f||Mathf.Abs(width.y)>.025f)continue;
                    var a=mf.transform.TransformPoint((v[i]+v[i+3])*.5f);
                    var b=mf.transform.TransformPoint((v[i+1]+v[i+2])*.5f);
                    if((a-around).sqrMagnitude<35*35||(b-around).sqrMagnitude<35*35)
                        result.Add(new Rail084Strip{A=a,B=b});
                }
            }
            return result;
        }
        bool Rail084ActualPair(List<Rail084Strip> strips,Vector3 at,Vector3 side,float gauge,out Vector3 midpoint,out float spacing)
        {
            midpoint=default;spacing=0;Vector3 neg=default,pos=default;
            float bestNeg=float.PositiveInfinity,bestPos=float.PositiveInfinity;
            foreach(var seg in strips){
                var d=Vector3.ProjectOnPlane(seg.B-seg.A,Vector3.up);
                if(d.sqrMagnitude<.0001f)continue;
                float t=Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(at-seg.A,Vector3.up),d)/d.sqrMagnitude);
                var p=Vector3.Lerp(seg.A,seg.B,t);var delta=Vector3.ProjectOnPlane(p-at,Vector3.up);
                if(Mathf.Abs(p.y-at.y)>.8f)continue; // exclude another vertically layered rail crossing
                float lateral=Vector3.Dot(delta,side);
                if(Mathf.Abs(lateral)<.04f)continue;
                if(lateral<0&&delta.sqrMagnitude<bestNeg){bestNeg=delta.sqrMagnitude;neg=p;}
                if(lateral>0&&delta.sqrMagnitude<bestPos){bestPos=delta.sqrMagnitude;pos=p;}
            }
            if(bestNeg>9||bestPos>9)return false;
            midpoint=(neg+pos)*.5f;spacing=Vector3.ProjectOnPlane(pos-neg,Vector3.up).magnitude;
            return Mathf.Abs(spacing-gauge)<.16f; // actual paired tread gauge, not a single strip.
        }
        static float Rail084PhaseAt(SketchRailTraffic rail,float desired)
        {
            float zero=rail.ChainageAt(0),want=Mathf.Repeat(desired-zero,rail.RouteLength);
            float lo=0,hi=Mathf.Max(0,rail.CycleSeconds-.001f);
            for(int i=0;i<32;i++){
                float mid=(lo+hi)*.5f;
                if(Mathf.Repeat(rail.ChainageAt(mid)-zero,rail.RouteLength)<want)lo=mid;else hi=mid;
            }
            return (lo+hi)*.5f;
        }
        // A rendered QA frame can be very slow during chunk generation. Unity ordinarily
        // catches up many fixed steps in such a frame. Bound only this isolated geometry
        // probe to one fixed step per frame; ordinary timetable/ride tests remain unchanged.
        static float Rail084ArcDelta(SketchRailTraffic rail,float a,float b)=>Mathf.Abs(Mathf.Repeat(a-b+rail.RouteLength*.5f,rail.RouteLength)-rail.RouteLength*.5f);
        int Rail084SafeSampleTrain(SketchRailTraffic rail,float center)
        {
            int train=-1;float best=float.PositiveInfinity;
            for(int i=0;i<SketchRailTraffic.TrainCount;i++){
                float lead=center+rail.CarOffset(i,SketchRailTraffic.PassengerCarIndex);
                if(Rail084Gap(rail,i,lead,true)<rail.HardLeadGap+9f)continue;
                float d=Rail084ArcDelta(rail,rail.Distance(i),lead);
                if(d<best){best=d;train=i;}
            }
            return train;
        }
        bool Rail084SurfaceSupport(Vector3 railMid,out float gap,out int kind)
        {
            gap=0;kind=-1;float top=float.NegativeInfinity;
            foreach(var h in Physics.RaycastAll(railMid+Vector3.up*1.6f,Vector3.down,4f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                bool viaduct=h.collider is BoxCollider&&h.collider.name=="V11 reinforced rail deck";
                bool deck=h.collider is BoxCollider&&(h.collider.name=="Настил моста"||h.collider.name=="Съезд");
                bool ground=h.collider.GetComponent<BenchGround>()&&h.collider is MeshCollider;
                if((viaduct||deck||ground)&&h.normal.y>.65f&&h.point.y>top){top=h.point.y;kind=viaduct?2:deck?1:0;}
            }
            if(float.IsNegativeInfinity(top))return false;
            gap=railMid.y-top;return Mathf.Abs(gap-(kind==0?.24f:.18f))<=.18f;
        }
        bool Rail084ActualViaductPier(Vector3 near)
        {
            // The new supports are real vertical BoxColliders, not a terrain height
            // claim. Independently raycast the actual installed deck and terrain
            // triangle at the pier centre, with the pier itself excluded.
            foreach(var pier in generated.GetComponentsInChildren<BoxCollider>()){
                if(!pier.enabled||pier.isTrigger||pier.name!="V11 grounded rail pier"||
                    Vector3.ProjectOnPlane(pier.bounds.center-near,Vector3.up).sqrMagnitude>12*12)continue;
                var b=pier.bounds;var at=new Vector3(b.center.x,b.max.y+2,b.center.z);
                float deck=float.NegativeInfinity,ground=float.NegativeInfinity;
                foreach(var h in Physics.RaycastAll(at,Vector3.down,b.size.y+4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    if(h.collider==pier||h.normal.y<.65f)continue;
                    if(h.collider is BoxCollider&&h.collider.name=="V11 reinforced rail deck")deck=Mathf.Max(deck,h.point.y);
                    if(h.collider is MeshCollider&&h.collider.GetComponent<BenchGround>())ground=Mathf.Max(ground,h.point.y);
                }
                float burial=ground-b.min.y,cap=deck-b.max.y;
                bool grounded=!float.IsInfinity(ground)&&!float.IsInfinity(deck)&&burial>=-.025f&&burial<=.48f&&
                    Mathf.Abs(cap-.29f)<.15f&&b.size.y<=12.25f;
                Debug.Log($"Rail084 actual V11 pier height={b.size.y:F3} terrain burial={burial:F3} deck-cap overlap reference={cap:F3} valid={grounded}");
                if(grounded)return true;
            }
            return false;
        }
        static float Rail084Grade(Vector3 a,Vector3 b)
        {
            float horizontal=Vector3.ProjectOnPlane(b-a,Vector3.up).magnitude;
            return horizontal>.01f?Mathf.Abs(b.y-a.y)/horizontal:float.PositiveInfinity;
        }
        IEnumerator Rail084SurfacePhysical(Action<bool> result)
        {
            var rail=world.RailTraffic;if(!rail||!rail.AuthoredStock){result(false);yield break;}
            float maxH=-1,maxV=-1,maxGrade=-1,hAt=0,vAt=0,gAt=0,bridgeAt=0;
            float dryDist=float.PositiveInfinity,bridgeDist=float.PositiveInfinity,dryAt=0;
            bool hasBridge=false,hasDry=false,hasViaduct=false;float viaductGap=-1,viaductAt=0;
            var crossing=world.Sketch.Crossings.FirstOrDefault(c=>c.rail&&c.span!=null&&!c.broken);
            bool crossingExists=world.Sketch.Crossings.Any(c=>c.rail&&c.span!=null&&!c.broken);
            for(float s=0;s<rail.RouteLength;s+=4f){
                var a=rail.PositionAt(s-6.25f);var b=rail.PositionAt(s+6.25f);var at=rail.PositionAt(s);
                var mid=(a+b)*.5f;var axis=(b-a).normalized;
                if(axis.sqrMagnitude<.9f){result(false);yield break;}
                for(int sign=-1;sign<=1;sign+=2){
                    var delta=rail.PositionAt(s+10*sign)-(mid+axis*10*sign);
                    float h=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude,v=Mathf.Abs(delta.y);
                    if(h>maxH){maxH=h;hAt=s;}if(v>maxV){maxV=v;vAt=s;}
                }
                float grade=Rail084Grade(rail.PositionAt(s-2),rail.PositionAt(s+2));
                if(grade>maxGrade){maxGrade=grade;gAt=s;}
                var flat=new Vector2(at.x,at.z);
                bool plannedViaduct=world.RailViaductSupportAt(flat);
                if(plannedViaduct){
                    float gap=at.y-world.Height(flat.x,flat.y);
                    if(gap>viaductGap){viaductGap=gap;viaductAt=s;hasViaduct=true;}
                }
                if(world.Sketch.Water(flat)<-10f&&!plannedViaduct){
                    float distance=Vector3.Distance(at,PlayerPosition);
                    if(distance<dryDist){dryDist=distance;dryAt=s;hasDry=true;}
                }
                if(crossingExists){
                    float d=(flat-crossing.p).sqrMagnitude;
                    if(crossing.span.Locate(flat,out var t)&&t>=crossing.span.Low+2&&t<=crossing.span.High-2&&d<bridgeDist){bridgeDist=d;bridgeAt=s;hasBridge=true;}
                }
            }
            Check(maxH<=.90f&&maxV<=.35f&&maxGrade<=.056f,
                $"Rail084 physical surface full route worst H={maxH:F3}@{hAt:F1} V={maxV:F3}@{vAt:F1} grade={maxGrade:F4}@{gAt:F1}");
            Vector3 old=PlayerPosition;float oldYaw=yaw,oldPitch=pitch,oldMaxDelta=Time.maximumDeltaTime;
            int sampledTrain=-1;float sampledPhase=0;
            bool okay=hasDry&&(!crossingExists||hasBridge);int probes=0,wet=0,dry=0,viaduct=0;bool groundedViaduct=!hasViaduct;
            try{
                Time.maximumDeltaTime=Time.fixedDeltaTime;
                yield return null; // publish the bounded fixed-step budget before setting a sampled phase
                var positions=new List<(string Label,float S)>{("worst-H",hAt),("worst-V",vAt),("worst-grade",gAt),("dry",dryAt)};
                if(hasBridge)positions.Add(("rail-bridge",bridgeAt));if(hasViaduct)positions.Add(("highest-viaduct",viaductAt));
                foreach(var test in positions){
                    var at=rail.PositionAt(test.S);world.LoadAround(at,true);Physics.SyncTransforms();
                    // A supported actual player near the train activates the real rolling-stock
                    // dispatcher; no forced active/collider/renderer state.
                    if(!SurvivalLanding(at,7,90,unchecked(state.seed+probes+840),out var feet)){
                        Check(false,"Rail084 surface physical "+test.Label+": no safe loaded footing");okay=false;continue;
                    }
                    Teleport(feet,0);world.LoadAround(at,true);Physics.SyncTransforms();
                    if(sampledTrain>=0){rail.SetTrainPhaseForCheck(sampledTrain,sampledPhase);sampledTrain=-1;}
                    sampledTrain=Rail084SafeSampleTrain(rail,test.S);
                    if(sampledTrain<0){Check(false,"Rail084 surface physical "+test.Label+": no safe actual consist slot");okay=false;continue;}
                    sampledPhase=Rail084PhaseAt(rail,rail.Distance(sampledTrain));
                    float lead=test.S+rail.CarOffset(sampledTrain,SketchRailTraffic.PassengerCarIndex);
                    // The actual car is initialized one fixed step before the target, then
                    // advances normally while rigidbody interpolation publishes the pose.
                    float phase=Rail084PhaseAt(rail,lead);
                    rail.SetTrainPhaseForCheck(sampledTrain,phase-Time.fixedDeltaTime);
                    float fixedBefore=Time.fixedTime;
                    yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();yield return null;Physics.SyncTransforms();
                    var car=rail.PassengerCar(sampledTrain);var rb=car?car.GetComponent<Rigidbody>():null;
                    var art=car?car.GetComponentInChildren<AuthoredRailVisual>(true):null;
                    float actualS=rail.Distance(sampledTrain)-rail.CarOffset(sampledTrain,SketchRailTraffic.PassengerCarIndex);
                    float phaseError=Rail084ArcDelta(rail,actualS,test.S);
                    float nativeDelta=car&&rb?Vector3.Distance(car.position,rb.position):float.PositiveInfinity;
                    float currentGap=Rail084Gap(rail,sampledTrain,rail.Distance(sampledTrain),true);
                    bool carReal=car&&art&&art.Valid&&art.gameObject.activeInHierarchy&&rb&&rb.detectCollisions&&phaseError<1.6f&&nativeDelta<.80f&&currentGap>rail.HardLeadGap;
                    Debug.Log($"Rail084 sample budget train={sampledTrain} target={test.S:F3} actual={actualS:F3} fixedSeconds={Time.fixedTime-fixedBefore:F3} maxDelta={Time.maximumDeltaTime:F3} nativeDelta={nativeDelta:F3} safeGap={currentGap:F3}");
                    var strips=Rail084ActualStrips(at,false);float gapMax=0,hMax=0,vMax=0,gaugeError=0;int pairs=0,support=0;
                    if(carReal){
                        foreach(float z in new[]{-9.78f,-6.25f,0f,6.25f,9.86f}){
                            var p=car.TransformPoint(new Vector3(0,0,z));
                            bool hit=Rail084ActualPair(strips,p,car.right,.73f*world.Sketch.TrackScale*2,out var mid,out float gauge);
                            if(!hit)continue;pairs++;
                            var delta=mid-p;hMax=Mathf.Max(hMax,Vector3.ProjectOnPlane(delta,Vector3.up).magnitude);
                            vMax=Mathf.Max(vMax,Mathf.Abs(delta.y));gaugeError=Mathf.Max(gaugeError,Mathf.Abs(gauge-.73f*world.Sketch.TrackScale*2));
                            if(Rail084SurfaceSupport(mid,out var gap,out var kind)){
                                support++;gapMax=Mathf.Max(gapMax,Mathf.Abs(gap-(kind==0?.24f:.18f)));if(kind==2)viaduct++;else if(kind==1)wet++;else dry++;
                            }
                        }
                    }
                    Vector3 gradeA=default,gradeB=default;bool gradeOk=true;
                    for(int sign=-1;sign<=1;sign+=2){
                        float s=test.S+sign*2;var q=rail.PositionAt(s);
                        var along=(rail.PositionAt(s+1)-rail.PositionAt(s-1)).normalized;
                        var cross=Vector3.Cross(Vector3.up,along).normalized;
                        if(!Rail084ActualPair(strips,q,cross,.73f*world.Sketch.TrackScale*2,out var mid,out _))gradeOk=false;
                        if(sign<0)gradeA=mid;else gradeB=mid;
                    }
                    float physicalGrade=gradeOk?Rail084Grade(gradeA,gradeB):float.PositiveInfinity;
                    bool hitAll=carReal&&pairs==5&&support==5&&hMax<=.90f&&vMax<=.35f&&physicalGrade<=.058f;
                    if(test.Label=="highest-viaduct"){
                        groundedViaduct=Rail084ActualViaductPier(at);
                        Check(groundedViaduct,"Rail084 actual highest planned viaduct has independently grounded pier and connected physical deck");
                    }
                    // Mesh strips interpolate finite 2.5m segments; physical grade's
                    // 0.058 separately bounds numerical/discretization error. Full analytic
                    // shared profile still strictly must meet 0.056 above.
                    Debug.Log($"Rail084 actual surface {test.Label} chain={test.S:F2} phaseError={phaseError:F3} strips={strips.Count} pairs={pairs}/5 support={support}/5 H={hMax:F3} V={vMax:F3} gaugeError={gaugeError:F3} supportError={gapMax:F3} meshGrade={physicalGrade:F4}");
                    Check(hitAll,"Rail084 actual surface "+test.Label+": dispatcher car aligns with streamed rail mesh pair and real terrain/deck support");
                    okay&=hitAll;probes++;
                }
            }finally{
                world.LoadAround(old,true);Teleport(old,oldYaw);pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                if(sampledTrain>=0)rail.SetTrainPhaseForCheck(sampledTrain,sampledPhase);Physics.SyncTransforms();
                Time.maximumDeltaTime=oldMaxDelta;
            }
            Check(dry>0&&(!crossingExists||wet>0)&&(!hasViaduct||(viaduct>0&&groundedViaduct)),"Rail084 actual surface dry terrain, available bridge and planned viaduct real support verified");
            result(okay&&probes>=4&&dry>0&&(!crossingExists||wet>0)&&(!hasViaduct||(viaduct>0&&groundedViaduct))&&maxH<=.90f&&maxV<=.35f&&maxGrade<=.056f);
        }
        bool Rail084WetPierGeometry(Vector3 near,float surveyedRise)
        {
            float highest=-1;bool valid=false;int groups=0;
            foreach(var group in generated.GetComponentsInChildren<Transform>()){
                if(group.name!="V11 reinforced river crossing pier"||
                    Vector3.ProjectOnPlane(group.position-near,Vector3.up).sqrMagnitude>25*25)continue;
                var col=group.GetComponentsInChildren<BoxCollider>();
                var foot=col.FirstOrDefault(x=>x.name=="V11 reinforced wet pier footing");
                var column=col.FirstOrDefault(x=>x.name=="V11 reinforced wet pier column");
                var cap=col.FirstOrDefault(x=>x.name=="V11 reinforced wet pier cap");
                if(col.Length!=3||!foot||!column||!cap||col.Any(c=>!c.enabled||c.isTrigger))continue;
                groups++;
                var at=cap.bounds.center;at.y=cap.bounds.max.y+2;
                float bed=float.NegativeInfinity,deck=float.NegativeInfinity,deckWidth=0;
                foreach(var h in Physics.RaycastAll(at,Vector3.down,23,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    if(h.normal.y<.65f||h.collider.transform.IsChildOf(group))continue;
                    if(h.collider is MeshCollider&&h.collider.GetComponent<BenchGround>())bed=Mathf.Max(bed,h.point.y);
                    if(h.collider is BoxCollider&&(h.collider.name=="Настил моста"||h.collider.name=="Съезд")&&h.point.y>deck){
                        deck=h.point.y;deckWidth=h.collider.transform.lossyScale.x*((BoxCollider)h.collider).size.x;
                    }
                }
                if(float.IsInfinity(bed)||float.IsInfinity(deck))continue;
                float rise=deck-bed,buried=bed-foot.bounds.min.y,above=foot.bounds.max.y-bed;
                float footJoint=foot.bounds.max.y-column.bounds.min.y,capJoint=column.bounds.max.y-cap.bounds.min.y;
                float topGap=deck-cap.bounds.max.y;
                float width=column.transform.lossyScale.x*column.size.x,depth=column.transform.lossyScale.z*column.size.z;
                float footWidth=foot.transform.lossyScale.x*foot.size.x,capWidth=cap.transform.lossyScale.x*cap.size.x;
                bool grounded=rise>12&&rise<=18.20f&&buried>=.30f&&buried<=.80f&&above>=.10f&&above<=.60f&&
                    footJoint>=.035f&&capJoint>=.035f&&Mathf.Abs(topGap-.23f)<.16f&&
                    width>=rise/5-.08f&&depth>=rise/5-.08f&&footWidth>width&&capWidth>width&&footWidth<=deckWidth+.04f&&capWidth<=deckWidth+.04f;
                Debug.Log($"Rail084 actual reinforced wet group pos={group.position} rise={rise:F3} buried={buried:F3} above={above:F3} footOverlap={footJoint:F3} capOverlap={capJoint:F3} deckCap={topGap:F3} column={width:F3}x{depth:F3} footer={footWidth:F3} cap={capWidth:F3} deckWidth={deckWidth:F3} valid={grounded}");
                if(rise>highest){highest=rise;valid=grounded;}
            }
            Debug.Log($"Rail084 actual wet groups near survey extremum={groups} maximumActualRise={highest:F3} maximumSurveyRise={surveyedRise:F3}");
            // The profile extremum and discrete structural span/pier centres differ.
            // Still require a real reinforced (>12m) pier near that extremum, not
            // an unrelated short ordinary bridge pier or analytical-only depth.
            return groups>0&&valid&&highest>=surveyedRise-2.0f;
        }
        IEnumerator Rail084WetCrossingPhysical(int seed,Action<bool> done)
        {
            var rail=world.RailTraffic;
            if(!rail||!rail.AuthoredStock){done(false);yield break;}
            float worst=-1,chain=0;
            for(float s=0;s<rail.RouteLength;s+=2f){
                var p=rail.PositionAt(s);var flat=new Vector2(p.x,p.z);float ground=world.Height(p.x,p.z);
                if(world.Sketch.Water(flat)<0||ground>SketchRegion.WaterLevel+.02f||
                    !world.Sketch.Crossings.Any(c=>c.rail&&c.span!=null&&!c.broken&&c.span.Locate(flat,out var t)&&t>=c.span.Low&&t<=c.span.High))continue;
                float rise=p.y-.18f-ground;
                if(rise>worst){worst=rise;chain=s;}
            }
            if(worst<=12||worst>18.2f){Check(false,$"Rail084 reinforced wet physical seed {seed}: no required surveyed >12m crossing (rise={worst:F3})");done(false);yield break;}
            var at=rail.PositionAt(chain);var old=PlayerPosition;float oldYaw=yaw,oldPitch=pitch,oldMaxDelta=Time.maximumDeltaTime;
            int train=-1;float best=float.PositiveInfinity,lead=chain+rail.CarOffset(0,SketchRailTraffic.PassengerCarIndex);
            for(int i=0;i<SketchRailTraffic.TrainCount;i++){
                if(Rail084Gap(rail,i,lead,true)<rail.HardLeadGap+9)continue;
                float d=Mathf.Abs(Mathf.Repeat(rail.Distance(i)-lead+rail.RouteLength*.5f,rail.RouteLength)-rail.RouteLength*.5f);
                if(d<best){best=d;train=i;}
            }
            if(train<0){Check(false,$"Rail084 reinforced wet physical seed {seed}: no safe consist position");done(false);yield break;}
            float previous=Rail084PhaseAt(rail,rail.Distance(train));bool proof=false;
            try{
                Time.maximumDeltaTime=Time.fixedDeltaTime;yield return null;
                world.LoadAround(at,true);Physics.SyncTransforms();
                bool standing=SurvivalLanding(at,7,90,unchecked(seed+846),out var feet);
                if(!standing){
                    // If the high bridge is in the middle of water, a real supported
                    // footing behind the coach on the same physical deck is valid.
                    foreach(float back in new[]{-32f,-44f,-56f,-68f}){
                        var railAt=rail.PositionAt(chain+back);
                        var cross=Vector3.Cross(Vector3.up,rail.PositionAt(chain+back+1)-rail.PositionAt(chain+back-1)).normalized;
                        foreach(int side in new[]{-1,1}){
                            var p=railAt+cross*2.35f*side;
                            foreach(var h in Physics.RaycastAll(p+Vector3.up*1.1f,Vector3.down,3,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                                if(!(h.collider is BoxCollider)||h.collider.name!="Настил моста"||h.normal.y<.8f)continue;
                                var f=h.point+Vector3.up*.075f;
                                if(!ExteriorAllows(f,PlayerBoundaryMargin)||Physics.CheckCapsule(f+Vector3.up*.34f,f+Vector3.up*1.42f,.31f,1<<8,QueryTriggerInteraction.Ignore))continue;
                                feet=f;standing=true;break;
                            }
                            if(standing)break;
                        }
                        if(standing)break;
                    }
                }
                if(!standing){Check(false,$"Rail084 reinforced wet physical seed {seed}: no genuine nearby deck/terrain footing");done(false);yield break;}
                Teleport(feet,0);world.LoadAround(at,true);Physics.SyncTransforms();
                // Recheck the real live gap after terrain streaming and supported placement.
                if(Rail084Gap(rail,train,lead,true)<rail.HardLeadGap+9f){Check(false,$"Rail084 reinforced wet physical seed {seed}: live consist envelope occupied");done(false);yield break;}
                rail.SetTrainPhaseForCheck(train,Rail084PhaseAt(rail,lead)-Time.fixedDeltaTime);
                float fixedBefore=Time.fixedTime;
                yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();yield return null;Physics.SyncTransforms();
                var car=rail.PassengerCar(train);var body=car?car.GetComponent<Rigidbody>():null;
                var art=car?car.GetComponentInChildren<AuthoredRailVisual>(true):null;
                var strips=Rail084ActualStrips(at,false);int pairs=0,decks=0;float maxH=0,maxV=0;
                float deltaS=Mathf.Abs(Mathf.Repeat(rail.Distance(train)-rail.CarOffset(train,SketchRailTraffic.PassengerCarIndex)-chain+rail.RouteLength*.5f,rail.RouteLength)-rail.RouteLength*.5f);
                if(car&&body&&body.detectCollisions&&art&&art.Valid&&art.gameObject.activeInHierarchy){
                    foreach(float z in new[]{-9.78f,-6.25f,0f,6.25f,9.86f}){
                        var p=car.TransformPoint(new Vector3(0,0,z));
                        if(!Rail084ActualPair(strips,p,car.right,.73f*world.Sketch.TrackScale*2,out var mid,out _))continue;
                        pairs++;var delta=mid-p;maxH=Mathf.Max(maxH,Vector3.ProjectOnPlane(delta,Vector3.up).magnitude);maxV=Mathf.Max(maxV,Mathf.Abs(delta.y));
                        if(Rail084SurfaceSupport(mid,out _,out var kind)&&kind==1)decks++;
                    }
                }
                bool pier=Rail084WetPierGeometry(at,worst);
                float nativeDelta=car&&body?Vector3.Distance(car.position,body.position):float.PositiveInfinity;
                float currentGap=Rail084Gap(rail,train,rail.Distance(train),true);
                proof=deltaS<1.6f&&pairs==5&&decks==5&&maxH<=.90f&&maxV<=.35f&&pier&&nativeDelta<.80f&&currentGap>rail.HardLeadGap;
                Debug.Log($"Rail084 wet sample budget train={train} fixedSeconds={Time.fixedTime-fixedBefore:F3} maxDelta={Time.maximumDeltaTime:F3} nativeDelta={nativeDelta:F3} safeGap={currentGap:F3}");
                Debug.Log($"Rail084 reinforced wet physical seed={seed} chain={chain:F2} surveyedRise={worst:F3} train={train} phaseError={deltaS:F3} railPairs={pairs}/5 realDecks={decks}/5 H={maxH:F3} V={maxV:F3} reinforcedPier={pier} actual={proof}");
            }finally{
                world.LoadAround(old,true);Teleport(old,oldYaw);pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                rail.SetTrainPhaseForCheck(train,previous);Physics.SyncTransforms();Time.maximumDeltaTime=oldMaxDelta;
            }
            done(proof);
        }
        bool Rail084MetroPlatformSupported(int stop,Vector3 feet)
        {
            string owner=StructureNames.ForGroup("МЕТРО • "+world.MetroStopName(stop));
            var expected=world.MetroPlatformSpawn(stop);
            if(!controller.enabled||Vector3.Distance(feet,expected)>9f){Debug.Log($"Rail084 metro platform invalid stance id={stop} controller={controller.enabled} feet={feet} expected={expected}");return false;}
            foreach(var h in Physics.RaycastAll(feet+Vector3.up*.45f,Vector3.down,1.15f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                var c=h.collider;
                Debug.Log($"Rail084 metro platform support ray id={stop} collider={c.name} owner={(c.transform.parent?c.transform.parent.name:"none")} y={h.point.y:F3} normal={h.normal.y:F3}");
                if(!(c is BoxCollider)||!c.enabled||c.isTrigger||c.name!="Платформа"||
                    !c.transform.parent||c.transform.parent.name!=owner||h.normal.y<.8f||
                    Mathf.Abs(h.point.y-feet.y)>.4f)continue;
                var floor=h.point+Vector3.up*.075f;
                bool clear=!Physics.CheckCapsule(floor+Vector3.up*.34f,floor+Vector3.up*1.42f,.31f,1<<8,QueryTriggerInteraction.Ignore);
                Debug.Log($"Rail084 actual metro platform id={stop} floor={c.name} owner={owner} feet={feet} clear={clear}");
                return clear;
            }
            return false;
        }
        bool Rail084TubeRay(Vector3 origin,Vector3 direction,float reach,out RaycastHit hit)
        {
            hit=default;float best=float.PositiveInfinity;var ray=new Ray(origin,direction);
            foreach(var holder in generated.GetComponentsInChildren<MetroCollisionMesh>()){
                var col=holder.GetComponent<MeshCollider>();
                if(!col||!col.enabled||col.isTrigger||col.sharedMesh!=holder.Shape||col.bounds.SqrDistance(origin)>reach*reach)continue;
                if(col.Raycast(ray,out var h,reach)&&h.distance<best){best=h.distance;hit=h;}
            }
            return !float.IsPositiveInfinity(best);
        }
        bool Rail084MetroPhysical(int from)
        {
            var net=world.Metro;var art=activeMetroArt;
            if(!metroRiding||!metroCoach||!art||!art.Valid||net.Nodes.Length<2)return false;
            var arcs=new float[net.Nodes.Length];
            for(int i=1;i<arcs.Length;i++)arcs[i]=arcs[i-1]+Vector3.Distance(net.Nodes[i-1],net.Nodes[i]);
            float length=arcs[arcs.Length-1];if(length<1||from!=net.Stops[0])return false;
            bool TubeAt(float s){
                s=Mathf.Repeat(s,length);int i=Array.BinarySearch(arcs,s);
                if(i<0)i=~i;else i=Mathf.Min(i+1,arcs.Length-1);return i>0&&i<arcs.Length&&!net.OpenHall[i];
            }
            bool FullTube(float s){for(int z=-11;z<=11;z++)if(!TubeAt(s+z))return false;return true;}
            float maxH=-1,maxV=-1,maxGrade=-1,allH=-1,allV=-1,allGrade=-1,hAt=0,vAt=0,gAt=0,allHAt=0,allVAt=0,allGradeAt=0;
            for(float s=0;s<length;s+=3f){
                var a=net.Point3(from,s-6.25f,1);var b=net.Point3(from,s+6.25f,1);
                var mid=(a+b)*.5f;var axis=(b-a).normalized;if(axis.sqrMagnitude<.9f)return false;
                bool tunnel=FullTube(s);
                for(int e=-1;e<=1;e++){
                    float z=e*9.86f;var delta=net.Point3(from,s+z,1)-(mid+axis*z);
                    float h=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude,v=Mathf.Abs(delta.y);
                    if(h>allH){allH=h;allHAt=s;}if(v>allV){allV=v;allVAt=s;}
                    if(tunnel&&h>maxH){maxH=h;hAt=s;}if(tunnel&&v>maxV){maxV=v;vAt=s;}
                }
                float grade=Rail084Grade(net.Point3(from,s-1.5f,1),net.Point3(from,s+1.5f,1));if(grade>allGrade){allGrade=grade;allGradeAt=s;}
                if(tunnel&&grade>maxGrade){maxGrade=grade;gAt=s;}
            }
            // Entire most demanding ring still has the original eligibility limits.
            // Physical tube positions separately use worst true enclosed samples,
            // not station hall apertures; station boarding is tested normally.
            bool globalCovered=allH-maxH<=.005f&&allV-maxV<=.005f&&allGrade-maxGrade<=.001f;
            Check(allH<=.67f&&allV<=.13f&&allGrade<=.10f&&maxH>=0&&maxV>=0&&maxGrade>=0&&globalCovered,
                $"Rail084 metro full survey H={allH:F3}@{allHAt:F1} V={allV:F3}@{allVAt:F1} grade={allGrade:F4}@{allGradeAt:F1}; enclosed H={maxH:F3}@{hAt:F1} V={maxV:F3}@{vAt:F1} grade={maxGrade:F4}@{gAt:F1} worstCovered={globalCovered}");
            bool okay=maxH>=0&&maxV>=0&&maxGrade>=0;Vector3 old=metroCoach.position;Quaternion rot=metroCoach.rotation;
            float actualTravel=metroTrackTravel;int probes=0;
            try{
                foreach(var test in new[]{(Label:"worst-tube-H",S:hAt),(Label:"worst-tube-V",S:vAt),(Label:"worst-tube-grade",S:gAt)}){
                    if(maxH<0||maxV<0||maxGrade<0)break;
                    // QA samples actual production transform/real imported coach at
                    // ring chainage; this is not counting a fake full journey.
                    PositionMetroCoach(from,test.S,1);
                    world.RefreshMetroTube(metroCoach.position);Physics.SyncTransforms();
                    var strips=Rail084ActualStrips(metroCoach.position,true);
                    int pairs=0,clearRays=0,expected=0;float hMax=0,vMax=0,minGap=float.PositiveInfinity;
                    var box=art.BodyBounds;var side=metroCoach.right;
                    foreach(float z in new[]{-9.78f,-6.25f,0f,6.25f,9.86f}){
                        var p=metroCoach.TransformPoint(new Vector3(0,0,z));
                        if(Rail084ActualPair(strips,p,side,1.64f,out var mid,out _)){
                            pairs++;var delta=mid-p;hMax=Mathf.Max(hMax,Vector3.ProjectOnPlane(delta,Vector3.up).magnitude);vMax=Mathf.Max(vMax,Mathf.Abs(delta.y));
                        }
                    }
                    foreach(float z in new[]{box.min.z+.15f,-6.25f,0f,6.25f,box.max.z-.15f}){
                        foreach(float y in new[]{1.5f,Mathf.Min(box.max.y-.15f,3.35f)})for(int sign=-1;sign<=1;sign+=2){
                            var center=art.transform.TransformPoint(new Vector3(0,y,z));
                            var edge=art.transform.TransformPoint(new Vector3(sign<0?box.min.x:box.max.x,y,z));
                            expected++;if(Rail084TubeRay(center,art.transform.right*sign,7,out var hit)){
                                clearRays++;minGap=Mathf.Min(minGap,hit.distance-Vector3.Distance(center,edge));
                            }
                        }
                        foreach(float x in new[]{box.min.x,0f,box.max.x}){
                            var center=art.transform.TransformPoint(new Vector3(x,.45f,z));var top=art.transform.TransformPoint(new Vector3(x,box.max.y,z));
                            expected++;if(Rail084TubeRay(center,metroCoach.up,7,out var hit)){
                                clearRays++;minGap=Mathf.Min(minGap,hit.distance-Vector3.Distance(center,top));
                            }
                        }
                    }
                    // Lowest body extent is at wheel/bogie positions, not at car-end
                    // box corners. At each actual bogie check the real tunnel walking floor.
                    foreach(float z in new[]{-6.25f,6.25f}){
                        var center=art.transform.TransformPoint(new Vector3(0,.5f,z));var bottom=art.transform.TransformPoint(new Vector3(0,box.min.y,z));
                        expected++;if(Rail084TubeRay(center,-metroCoach.up,3,out var hit)){
                            clearRays++;minGap=Mathf.Min(minGap,hit.distance-Vector3.Distance(center,bottom));
                        }
                    }
                    Vector3 gradeA=default,gradeB=default;bool gradeOk=true;
                    for(int sign=-1;sign<=1;sign+=2){
                        float s=test.S+sign*1.5f;var q=net.Point3(from,s,1)+Vector3.up*.145f;
                        var cross=Vector3.Cross(Vector3.up,net.Heading(from,s,1)).normalized;
                        if(!Rail084ActualPair(strips,q,cross,1.64f,out var mid,out _))gradeOk=false;
                        if(sign<0)gradeA=mid;else gradeB=mid;
                    }
                    float meshGrade=gradeOk?Rail084Grade(gradeA,gradeB):float.PositiveInfinity;
                    bool real=art&&art.gameObject.activeInHierarchy&&pairs==5&&clearRays==expected&&expected==37&&minGap>=0&&hMax<=.67f&&vMax<=.13f&&gradeOk&&meshGrade<=.10f;
                    Debug.Log($"Rail084 actual metro {test.Label} chain={test.S:F2} strips={strips.Count} pairs={pairs}/5 actual tunnel rays={clearRays}/{expected} minimum body clearance={minGap:F3} H={hMax:F3} V={vMax:F3} meshGrade={meshGrade:F4}");
                    Check(real,"Rail084 actual metro "+test.Label+": real authored coach fits streamed rail mesh and physical tunnel walls/roof/floor");
                    okay&=real;probes++;
                }
            }finally{
                // Restore ordinary active ride via the same production method,
                // never leave the verification-only sampled transform as gameplay.
                PositionMetroCoach(metroAt,actualTravel,metroDirection);world.RefreshMetroTube(metroCoach.position);SeatInMetro(0);Physics.SyncTransforms();
                Check(Vector3.Distance(metroCoach.position,old)<.12f&&Quaternion.Angle(metroCoach.rotation,rot)<1,
                    "Rail084 actual metro restored active journey after physical sample");
            }
            return okay&&probes==3&&allH<=.67f&&allV<=.13f&&allGrade<=.10f&&globalCovered;
        }
    }
}