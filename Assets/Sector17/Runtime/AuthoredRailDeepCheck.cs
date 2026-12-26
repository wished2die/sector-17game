using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Independent physical rays to each real flight and turn. The visible
        // 13 stone steps per flight are separate from the smooth controller slab;
        // verify their real combined mesh corner positions, rather than count a
        // predicted recipe or imply that each decorative tread has its own collider.
        bool Rail084DeepStructure(int site,int flights,out DeepMetroLift lift)
        {
            lift=world.GetDeepMetroLift(site);if(!lift)return false;
            var owner=lift.transform.parent;var route=world.MetroStairRoute(site);
            if(!owner||owner.name!=StructureNames.ForGroup("МЕТРО • "+world.MetroStopName(site))||route.Length!=8+3*flights)return false;
            var colliders=owner.GetComponentsInChildren<BoxCollider>();
            var slabs=colliders.Where(c=>c.enabled&&!c.isTrigger&&c.name.StartsWith("Лестничный марш ",StringComparison.Ordinal)).ToArray();
            var landings=colliders.Where(c=>c.enabled&&!c.isTrigger&&c.name.StartsWith("Межмаршевая площадка ",StringComparison.Ordinal)).ToArray();
            var verts=new List<Vector3>();
            foreach(var mf in owner.GetComponentsInChildren<MeshFilter>()){
                var mesh=mf.sharedMesh;var renderer=mf.GetComponent<MeshRenderer>();
                if(!mesh||!mesh.isReadable||mesh.name!="Детали станции"||!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                foreach(var v in mesh.vertices)verts.Add(mf.transform.TransformPoint(v));
            }
            int slopeRays=0,turnRays=0,steps=0;float maxGrade=0,maxHeightError=0,maxTreadError=0;
            for(int i=0;i<flights;i++){
                var slab=slabs.FirstOrDefault(c=>c.name=="Лестничный марш "+(i+1));if(!slab)continue;
                var a=route[4+i*3]-Vector3.up*.07f;var b=route[5+i*3]-Vector3.up*.07f;
                var flat=Vector3.ProjectOnPlane(b-a,Vector3.up);var along=flat.normalized;var side=Vector3.Cross(Vector3.up,along);
                float run=flat.magnitude/13f,drop=(a.y-b.y)/13f;
                maxGrade=Mathf.Max(maxGrade,(a.y-b.y)/flat.magnitude);
                for(int j=0;j<13;j++){
                    var mid=Vector3.Lerp(a,b,(j+.5f)/13f);
                    if(slab.Raycast(new Ray(mid+Vector3.up*.8f,Vector3.down),out var hit,1.8f)&&hit.normal.y>.65f){
                        float error=Mathf.Abs(hit.point.y-mid.y);maxHeightError=Mathf.Max(maxHeightError,error);if(error<.08f)slopeRays++;
                    }
                    bool corners=true;
                    for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){
                        var expected=mid+side*(x*1.075f)+along*(z*(run+.009f)*.5f)+Vector3.up*(drop*.5f+.001f);
                        float distance=float.PositiveInfinity;
                        foreach(var p in verts){float d=(p-expected).sqrMagnitude;if(d<distance)distance=d;if(distance<.000004f)break;}
                        distance=Mathf.Sqrt(distance);maxTreadError=Mathf.Max(maxTreadError,distance);if(distance>.035f)corners=false;
                    }
                    if(corners)steps++;
                }
            }
            for(int i=0;i<=flights;i++){
                var slab=landings.FirstOrDefault(c=>c.name=="Межмаршевая площадка "+i);if(!slab)continue;
                var at=route[3+i*3]-Vector3.up*.07f;
                if(slab.Raycast(new Ray(at+Vector3.up*.7f,Vector3.down),out var hit,1.6f)&&hit.normal.y>.9f&&Mathf.Abs(hit.point.y-at.y)<.045f)turnRays++;
            }
            float cabDrop=lift.UpperStop.y-lift.LowerStop.y;
            Debug.Log($"Rail084 physical deep station site={site} layout={world.WorldLayoutVersion} flights={slabs.Length}/{flights} turningSlabs={landings.Length}/{flights+1} slopeRays={slopeRays}/{13*flights} landingRays={turnRays}/{flights+1} actualRenderedTreads={steps}/{13*flights} meshVertices={verts.Count} maxRayError={maxHeightError:F4} maxTreadCornerError={maxTreadError:F4} maxStairGrade={maxGrade:F3} cabDrop={cabDrop:F3} street={world.MetroStreetApproach(site)} platform={world.MetroPlatformSpawn(site)}");
            return slabs.Length==flights&&landings.Length==flights+1&&slopeRays==13*flights&&turnRays==flights+1&&steps==13*flights&&maxGrade<.60f&&cabDrop>24f;
        }
        bool Rail084DeepOptics(string label,bool covered,Vector2? exteriorBaseline=null)
        {
            UpdateAmbience();var w=s17Lighting.CurrentCoveredMetroWeight;var sun=s17Lighting.CurrentSunRenderDimmer;var moon=s17Lighting.CurrentMoonRenderDimmer;
            float ridge=s17Lighting.CurrentRidgeVisibility;
            Debug.Log($"Rail084 deep optics {label} feet={PlayerPosition} eye={eye.transform.position} covered={w:F3} sunDimmer={sun:F3} moonDimmer={moon:F3} ridge={ridge:F3} clock={clock:F3} weather={weatherOverride:F3}");
            if(covered)return Mathf.Abs(w-1f)<.001f&&Mathf.Abs(sun)<.001f&&Mathf.Abs(moon)<.001f;
            // Exterior sun is spatially shadowed at each receiver, never globally dimmed by the ridge; lunar
            // disc provides no world light. Verify exact pre-entry restoration as well.
            bool physical=Mathf.Abs(w)<.001f&&ridge>=0f&&ridge<=1f&&Mathf.Abs(sun-1f)<.001f&&Mathf.Abs(moon)<.001f;
            return physical&&(!exteriorBaseline.HasValue||(new Vector2(sun,moon)-exteriorBaseline.Value).sqrMagnitude<.000001f);
        }
        bool Rail084NoonOpticsControl(string label,bool covered)
        {
            float prior=clock;
            try{clock=ShiftLength*.5f;return Rail084DeepOptics(label,covered,covered?(Vector2?)null:new Vector2(1f,0f));}
            finally{clock=prior;UpdateAmbience();}
        }
        IEnumerator Rail084DeepStationProof(int site,Vector3 oldUpper,Vector3 oldLower,Vector3 oldStreet)
        {
            var originalWorld=world;var originalPawn=pawn;int oldScene=pawn.gameObject.scene.handle;var oldWeather=weatherOverride;
            bool Same()=>world==originalWorld&&pawn==originalPawn&&pawn.gameObject.scene.handle==oldScene&&controller.enabled&&!Indoor&&!noclipActive&&previous.Count==0&&health>0&&weatherOverride==oldWeather;
            bool startedAtStreet=MetroStreetFixture(site);
            DeepMetroLift lift=null;
            bool structure=startedAtStreet&&Rail084DeepStructure(site,27,out lift);
            bool datum=lift&&world.DeepFlights==27&&world.MetroDrop==55.5f&&Vector3.Distance(lift.UpperStop,oldUpper)<.003f&&
                Vector3.Distance(lift.LowerStop,oldLower-Vector3.up*24f)<.003f&&world.MetroStreetApproach(site)==oldStreet;
            Check(structure&&datum,"Rail084 V11 actual 27 stair flights, 28 turn slabs, 351 rendered treads and physical support; unchanged street plus 24m deeper cab");
            if(!structure||!datum)yield break;
            bool originalExterior=Rail084DeepOptics("street-before",false);
            Vector2 exteriorBaseline=new Vector2(s17Lighting.CurrentSunRenderDimmer,s17Lighting.CurrentMoonRenderDimmer);
            Check(originalExterior,"Rail084 physical street receiver follows real solar world dimmer is restored and no lunar world light before descent");
            Check(Rail084NoonOpticsControl("noon-street-before",false),"Rail084 high-noon actual street receives both unsealed celestial dimmers");
            var route=world.MetroStairRoute(site);var platform=world.MetroPlatformSpawn(site);var street=world.MetroStreetApproach(site);
            float beforeWalk=PlayerPosition.y;
            bool down=MetroWalkStairs(site,true)&&Same()&&Rail084MetroPlatformSupported(site,PlayerPosition)&&PlayerPosition.y<-40&&world.InMetroBore(PlayerPosition);
            float stairsDrop=beforeWalk-PlayerPosition.y;
            Debug.Log($"Rail084 genuine stair descent site={site} pathWaypoints={route.Length} actualDrop={stairsDrop:F3} feet={PlayerPosition} bore={world.InMetroBore(PlayerPosition)}");
            Check(down&&Mathf.Abs(stairsDrop-(street.y-platform.y))<1.0f,"Rail084 real controller walks entire 27-flight route to below -40m, on named platform in actual bore");
            if(!down)yield break;
            var low=PlayerPosition;float oldHealth=health;
            // Run ordinary gameplay Movement, including the exterior <-40m rescue
            // gate. It must not teleport this legitimately supported deep station.
            for(int i=0;i<12;i++)Movement(.02f);
            bool survival=Same()&&PlayerPosition.y<-40&&world.InMetroBore(PlayerPosition)&&Vector3.Distance(low,PlayerPosition)<.7f&&Rail084MetroPlatformSupported(site,PlayerPosition);
            Debug.Log($"Rail084 real below -40 guard before={low} after={PlayerPosition} health={oldHealth:F2}->{health:F2} sameWorld={Same()}");
            Check(survival,"Rail084 ordinary player movement below -40m retains same live world and controller, no exterior rescue warp");
            Check(Rail084DeepOptics("deep-platform",true),"Rail084 actual supported underground receiver suppresses rendered sun and moon without changing clock/weather");
            Check(Rail084NoonOpticsControl("noon-deep-platform",true),"Rail084 high-noon actual deep platform still seals both celestial dimmers");
            bool up=MetroWalkStairs(site,false)&&Same()&&Vector3.Distance(PlayerPosition,street)<.8f;
            Debug.Log($"Rail084 genuine stair ascent site={site} feet={PlayerPosition} street={street} actualRise={PlayerPosition.y-low.y:F3}");
            Check(up,"Rail084 real controller climbs all 27 flights back to identical surface entrance");
            if(!up)yield break;
            Check(Rail084DeepOptics("street-after-stairs",false,exteriorBaseline),"Rail084 restored same pre-entry exterior celestial dimmers and real ridge after stair ascent");
            // Existing real shaft geometry, F button and production automatic
            // collision/door/continuous cabin movement; never parent or warp pawn.
            int upperJoin=0;
            for(int j=1;j<route.Length;j++)if(Vector3.Distance(route[j],world.MetroStairLanding(site,true))<Vector3.Distance(route[upperJoin],world.MetroStairLanding(site,true)))upperJoin=j;
            bool walk=true;for(int j=0;j<=upperJoin&&walk;j++)walk=MetroWalkGoal(route[j]);
            bool enter=walk&&MetroWalkGoal(lift.HallPoint(true))&&lift.IsOpen(true)&&MetroDoorBlocks(lift,false)&&MetroWalkGoal(lift.UpperStop)&&Same();
            Check(enter,"Rail084 actual upper hall and lift car accessible on foot; closed lower shaft guard");if(!enter)yield break;
            bool pressed=MetroPressHere(lift.CarControl),doorway=pressed&&MetroWalkGoal(lift.DoorwayPoint(true));
            var before=lift.Floor;if(doorway)for(int i=0;i<55;i++)StepDeepMetroLifts(.04f);
            bool interlock=doorway&&Vector3.Distance(before,lift.Floor)<.035f&&!MetroDoorBlocks(lift,true)&&Same()&&MetroWalkGoal(lift.UpperStop);
            Check(interlock,"Rail084 actual deep lift doorway occupancy prevents closing and departure");if(!interlock)yield break;
            float from=PlayerPosition.y;
            bool lower=MetroCycleLift(lift,false,true)&&Same()&&PlayerPosition.y<-40&&world.InMetroBore(PlayerPosition)&&MetroDoorBlocks(lift,true)&&MetroWalkGoal(lift.HallPoint(false));
            float actualDrop=from-PlayerPosition.y,expectedDrop=lift.UpperStop.y-lift.LowerStop.y;
            Check(lower&&Mathf.Abs(actualDrop-expectedDrop)<.6f,"Rail084 real F lift descends full deep shaft, carries actual controller and opens only lower door");
            if(!lower)yield break;
            bool aboard=MetroWalkGoal(lift.LowerStop)&&MetroPressHere(lift.CarControl);float lowCab=PlayerPosition.y;
            bool returnRide=aboard&&MetroCycleLift(lift,true,true)&&Same()&&MetroDoorBlocks(lift,false)&&MetroWalkGoal(lift.HallPoint(true));
            float actualRise=PlayerPosition.y-lowCab;
            Debug.Log($"Rail084 actual lift depth site={site} expectedDrop={expectedDrop:F3} actualDown={actualDrop:F3} actualUp={actualRise:F3} sameWorld={Same()} lowerDoorClosed={MetroDoorBlocks(lift,false)}");
            Check(returnRide&&Mathf.Abs(actualRise-expectedDrop)<.6f,"Rail084 real F lift returns same continuously carried player to original upper hall");
            bool streetAgain=returnRide&&MetroWalkGoal(world.MetroStairLanding(site,true));
            for(int j=upperJoin;j>=0&&streetAgain;j--)streetAgain=MetroWalkGoal(route[j]);
            Check(streetAgain&&Same()&&Vector3.Distance(PlayerPosition,street)<.8f&&Rail084DeepOptics("street-after-lift",false,exteriorBaseline),"Rail084 real lift exit returns to identical entrance with restored exterior optical state");
            if(streetAgain)Check(Rail084NoonOpticsControl("noon-street-after",false),"Rail084 high-noon exterior unseal restored after actual lift exit");
        }
    }
}
