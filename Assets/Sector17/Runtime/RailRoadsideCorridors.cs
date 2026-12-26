using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Secondary industrial sidings are separate from the historical passenger ring.
    // They never share track or change the ring's chainage, stops or old save coordinates.
    internal sealed class RailRoadsidePath
    {
        internal readonly Vector2[] Line;
        internal readonly float[] Heights;
        internal readonly float Length;
        readonly Vector2 a,axis;
        internal RailRoadsidePath(Vector2 start,Vector2 end,float[] heights)
        {
            a=start;Length=Vector2.Distance(start,end);axis=(end-start)/Length;
            Line=new[]{start,end};Heights=heights;
        }
        internal float DistanceTo(Vector2 p)
        {
            float s=Mathf.Clamp(Vector2.Dot(p-a,axis),0,Length);
            return Vector2.Distance(p,a+axis*s);
        }
        internal float Head(Vector2 p)
        {
            float i=Mathf.Clamp01(Vector2.Dot(p-a,axis)/Length)*(Heights.Length-1);
            int k=Mathf.Min(Heights.Length-2,Mathf.FloorToInt(i));
            return Mathf.Lerp(Heights[k],Heights[k+1],i-k);
        }
        internal Vector3 Point(float distance)
        {
            Vector2 p=a+axis*Mathf.Clamp(distance,0,Length);
            return new Vector3(p.x,Head(p),p.y);
        }
    }

    internal sealed partial class ZoneWorld
    {
        // V12 is a NEW-WORLD gate. The existing V11 stock/grade compatibility
        // marker remains exactly 11. Activation waits for integration's version gate.
        const int RoadsideRailLayout=12;
        readonly List<RailRoadsidePath> roadsideRailPaths=new List<RailRoadsidePath>(3);
        internal IReadOnlyList<RailRoadsidePath> RoadsideRailPaths=>roadsideRailPaths;

        internal bool RailRoadsideReserved(Vector2 p,float margin=0)
        {
            foreach(var route in roadsideRailPaths)
                if(route.DistanceTo(p)<2.7f+Mathf.Max(0,margin))return true;
            return false;
        }
        // Every point lies outside all roads, water, active ring, world boundary,
        // and reserved districts. Margin includes the distance between survey samples.
        bool RoadsideRailPointOkay(Vector2 p)
        {
            Sketch.Sample(p,out float water,out float road,out float rail);
            if(!WorldBounds.Contains(p,18)||water>-10||road>-5.5f||road<-15||rail>-10||
                RailRoadsideReserved(p,10))return false;
            return !SketchOccupied(p)&&!SketchUrbanObstacle(p,5)&&!ReclamationReserved(p,6)&&
                !FreightReserved(p,6)&&!StorageDepotReserved(p,6)&&!RadtownReserved(p,6)&&
                !FactionGroundReserved(p.x,p.y,6)&&!ReservedByLargeOutpost(p,15)&&!MetroEntranceReserved(p,6);
        }
        bool SurveyRoadsideRail(Vector2 from,Vector2 to,out RailRoadsidePath route)
        {
            route=null;float length=Vector2.Distance(from,to);
            if(length<95||length>210)return false;
            var axis=(to-from)/length;var right=new Vector2(axis.y,-axis.x);
            int count=Mathf.CeilToInt(length/2.5f);float step=length/count;
            var samples=new float[count+1];
            for(int i=0;i<=count;i++){
                var p=Vector2.Lerp(from,to,i/(float)count);
                if(!RoadsideRailPointOkay(p))return false;
                float y=Ground(p.x,p.y);
                if(y<SketchRegion.WaterLevel+.7f)return false;
                // Rail bed must remain supported across its whole width, not
                // have a floating uphill/downhill edge or sudden grade steps.
                for(int s=-1;s<=1;s+=2){
                    var edge=p+right*(s*2.5f);
                    if(Mathf.Abs(Ground(edge.x,edge.y)-y)>.12f)return false;
                }
                samples[i]=y+.24f;
                if(i>0&&Mathf.Abs(samples[i]-samples[i-1])>step*.045f)return false;
                if(i>1&&Mathf.Abs(samples[i]-2*samples[i-1]+samples[i-2])>.06f)return false;
            }
            route=new RailRoadsidePath(from,to,samples);
            return true;
        }

        void InitializeRoadsideRails()
        {
            if(WorldLayoutVersion<RoadsideRailLayout||!RailGradeReady||roadsideRailPaths.Count!=0)return;
            var workcart=AuthoredRailVisual.Load("Workcart");
            if(!workcart||!workcart.Valid)return;
            int attempts=0;
            // Road shoulders only, never overlay rails on a travel lane or force
            // an unsafe junction. Prefer several different roads. Survey is once
            // at world creation, bounded, and independent of streaming order.
            for(int r=0;r<Sketch.Roads.Length&&roadsideRailPaths.Count<3&&attempts<360;r++){
                var road=Sketch.Roads[r]; bool built=false;
                for(int i=0;i+1<road.Length&&!built&&attempts<360;i+=2){
                    int j=i+1;
                    while(j+1<road.Length&&Vector2.Distance(road[i],road[j])<145)j++;
                    var a=road[i]; var delta=road[j]-a; float span=delta.magnitude;
                    if(span<110)continue;
                    var tangent=delta/span;var side=new Vector2(tangent.y,-tangent.x);
                    float max=Mathf.Min(195,span-8);
                    for(int sign=-1;sign<=1&&!built;sign+=2){
                        // Symmetric shoulder offset from this road's actual half width.
                        Vector2 start=a+tangent*4+side*(sign*(Sketch.RoadHalfWidth(r)+8.5f));
                        var finish=start+tangent*max;
                        attempts++;
                        if(!SurveyRoadsideRail(start,finish,out var route))continue;
                        roadsideRailPaths.Add(route);built=true;
                        var holder=IndustrialArt.Group(root,"Roadside railway workcart "+roadsideRailPaths.Count,Vector3.zero);
                        var shuttle=holder.gameObject.AddComponent<RailRoadsideShuttle>();
                        shuttle.Init(game,route,workcart,Sketch.TrackScale);
                    }
                }
            }
            Debug.Log($"FIX15 roadside rail surveyed={attempts} accepted={roadsideRailPaths.Count} (unsafe candidates omitted)");
        }
    }

    // One bidirectional inspection trolley per independent, surveyed siding.
    // Only the already-delivered Blender Workcart prefab is placed here.
    internal sealed class RailRoadsideShuttle:MonoBehaviour
    {
        RailRoadsidePath path;
        SectorGame game;
        Rigidbody rb;
        AuthoredRailVisual visual;
        float elapsed,period;
        bool active;
        internal void Init(SectorGame owner,RailRoadsidePath route,AuthoredRailVisual asset,float gauge)
        {
            game=owner;path=route;
            gameObject.layer=8;
            visual=AuthoredRailVisual.Mount(asset,transform,gauge);
            var b=visual.BodyBounds;
            var box=gameObject.AddComponent<BoxCollider>();
            box.center=new Vector3(b.center.x*gauge,b.center.y,b.center.z);
            box.size=new Vector3(b.size.x*gauge,b.size.y,b.size.z);
            rb=gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            period=Mathf.Max(14f,(route.Length-12f)*Mathf.PI/9f);
            Place(false);
        }
        void FixedUpdate(){if(rb){elapsed=Mathf.Repeat(elapsed+Time.fixedDeltaTime,period);Place(true);}}
        void Place(bool advance)
        {
            float t=(1f-Mathf.Cos(elapsed/period*2f*Mathf.PI))*.5f;
            float arc=Mathf.Lerp(6,path.Length-6,t);
            var front=path.Point(arc+2.1f);var back=path.Point(arc-2.1f);
            var position=(front+back)*.5f;var rotation=Quaternion.LookRotation(front-back,Vector3.up);
            bool near=(game.PlayerPosition-position).sqrMagnitude<195*195;
            if(advance&&near&&active){
                game.ResolveMovingRailContact(rb,position,rotation,Time.fixedDeltaTime);
                rb.MovePosition(position);rb.MoveRotation(rotation);
            }else{rb.position=position;rb.rotation=rotation;}
            if(!advance||near!=active){active=near;rb.detectCollisions=near;visual.Show(near);}
        }
    }
}
