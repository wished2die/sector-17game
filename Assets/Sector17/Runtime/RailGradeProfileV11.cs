using System;
using System.Collections.Generic;
using UnityEngine;
namespace Sector17
{
    /// <summary>
    /// V11 only: periodic surveyed rail elevation on the exact historical XZ
    /// chainage. The grade is prepared once before terrain or rail meshes, and
    /// the identical metre-space profile drives consists, bridges, track strips,
    /// station approaches and dry terrain support. Not a cosmetic train offset.
    /// </summary>
    internal sealed class RailGradeProfileV11
    {
        const float Bin=48f,Outer=18f,Inner=4.2f,MaxGrade=.055f,MaximumDryFill=6f,MaximumRoadRamp=3.5f;
        const int FilterRadius=5;
        const float OrdinaryFill=4.5f,MaximumViaductHeight=12f;
        // Longer wet crossings can require a genuinely engineered tall column
        // above the actual channel floor. Dry embankments/viaducts remain 12m.
        internal const float MaximumReinforcedWetHeight=18f;
        const int SupportFringe=3; // actual 12m transition, fully supported by deck
        readonly Vector2[] path;
        readonly float[] arcs;
        readonly Dictionary<Vector2Int,List<int>> index=new Dictionary<Vector2Int,List<int>>();
        readonly List<SketchSpan> spans=new List<SketchSpan>();
        readonly float[] heights,supportBlend;
        readonly Dictionary<Vector2Int,List<int>> viaductByChunk=new Dictionary<Vector2Int,List<int>>();
        readonly float spacing;
        internal float Length {get;}
        internal bool Valid {get;}
        internal float MaximumFill {get;}
        internal float MaximumSlope {get;}
        internal float MaximumRoadFill {get;}
        static Vector2Int Key(Vector2 p)=>new Vector2Int(Mathf.FloorToInt(p.x/Bin),Mathf.FloorToInt(p.y/Bin));
        internal RailGradeProfileV11(SketchRegion sketch,Func<Vector2,float> legacy,Func<Vector2,float> terrain,int seed)
        {
            path=sketch.Boundary[0];arcs=new float[path.Length];
            if(path.Length<3||(path[0]-path[path.Length-1]).sqrMagnitude>.0001f)return;
            for(int i=1;i<path.Length;i++){
                arcs[i]=arcs[i-1]+Vector2.Distance(path[i-1],path[i]);
                if(arcs[i]-arcs[i-1]<.001f)continue;
                var lo=Key(Vector2.Min(path[i-1],path[i])-Vector2.one*Outer);
                var hi=Key(Vector2.Max(path[i-1],path[i])+Vector2.one*Outer);
                for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
                    var k=new Vector2Int(x,z);
                    if(!index.TryGetValue(k,out var list))index[k]=list=new List<int>();
                    list.Add(i);
                }
            }
            foreach(var c in sketch.Crossings)if(c.rail&&c.span!=null&&!c.broken)spans.Add(c.span);
            Length=arcs[arcs.Length-1];if(Length<100)return;
            int n=Mathf.CeilToInt(Length/4f);
            if(n<100||n>25000)return;spacing=Length/n;
            var raw=new float[n];var ground=new float[n];var major=new float[n];var minor=new float[n];var floor=new float[n];
            heights=new float[n];supportBlend=new float[n];
            var dry=new bool[n];var atRoad=new bool[n];var onDeck=new bool[n];var roadDistance=new float[n];var waterDepth=new float[n];
            int unsupportedWet=0,invalid=0;
            float rise=MaxGrade*spacing;
            // Exact worst loss of symmetric averaging of a Lipschitz signal.
            float smoothingMargin=rise*FilterRadius*(FilterRadius+1f)/(2*FilterRadius+1f);
            for(int i=0;i<n;i++){
                float s=i*spacing;var p=At(s);float old=legacy(p),g=terrain(p);
                if(float.IsNaN(old)||float.IsInfinity(old)||float.IsNaN(g)||float.IsInfinity(g)){invalid++;continue;}
                ground[i]=g;raw[i]=major[i]=minor[i]=old;
                float water=waterDepth[i]=sketch.Water(p);onDeck[i]=InSpan(s,false);
                dry[i]=water<-.8f&&g>SketchRegion.WaterLevel+.02f&&!onDeck[i];
                roadDistance[i]=sketch.Road(p);atRoad[i]=roadDistance[i]>-.5f&&!onDeck[i];
                if(water>=0&&g<SketchRegion.WaterLevel+.02f&&!InSpan(s,true))unsupportedWet++;
                // Keep dry excavation within a genuine six-metre cut, and never
                // drop an existing wet bridge deck below its true original head.
                // A margin compensates the exact possible smoothing loss.
                float required=onDeck[i]?old:g+.24f-(MaximumDryFill-.35f);
                if(water>=0&&InSpan(s,true))required=Mathf.Max(required,SketchRegion.WaterLevel+1.65f);
                floor[i]=required+smoothingMargin;
            }
            if(invalid>0||unsupportedWet>0){Debug.LogError($"Rail V11 grade seed={seed}: invalid={invalid} unsupportedWet={unsupportedWet}; refusing unsupported profile");return;}
            // Balanced upper/lower .055-Lipschitz envelopes avoid lifting
            // an entire valley to a high local crest. The lower-bound envelope
            // is separately propagated to preserve actual wet decks and bounded
            // dry cuts. All three are periodic, not a discontinuous ring reset.
            for(int pass=0;pass<2;pass++){
                for(int i=0;i<n;i++){
                    int j=(i+n-1)%n;
                    major[i]=Mathf.Max(major[i],major[j]-rise);
                    minor[i]=Mathf.Min(minor[i],minor[j]+rise);
                    floor[i]=Mathf.Max(floor[i],floor[j]-rise);
                }
                for(int i=n-1;i>=0;i--){
                    int j=(i+1)%n;
                    major[i]=Mathf.Max(major[i],major[j]-rise);
                    minor[i]=Mathf.Min(minor[i],minor[j]+rise);
                    floor[i]=Mathf.Max(floor[i],floor[j]-rise);
                }
            }
            // Max of two Lipschitz sequences remains Lipschitz. A symmetric
            // 44m average removes the grade cusp with the same strict curvature
            // bound; the earlier floor margin retains original wet deck height.
            for(int i=0;i<n;i++)major[i]=Mathf.Max(.5f*(major[i]+minor[i]),floor[i]);
            for(int i=0;i<n;i++){
                float sum=0;for(int j=-FilterRadius;j<=FilterRadius;j++)sum+=major[(i+j+n)%n];
                heights[i]=sum/(2*FilterRadius+1f);
            }
            float fill=0,maxSlope=0,road=0,raise=0,cut=0,wetMargin=float.PositiveInfinity,maxCurve=0,viaductHeight=0,wetPier=0,dryBridgePier=0;
            int fillAt=0,raiseAt=0,cutAt=0,pierAt=0,wetAt=0,dryBridgeAt=0,core=0,roadConflict=0,segments=0,tallWetSamples=0;
            for(int i=0;i<n;i++){
                float next=heights[(i+1)%n],prev=heights[(i+n-1)%n],s=i*spacing;
                float delta=heights[i]-raw[i];
                if(delta>raise){raise=delta;raiseAt=i;}
                if(onDeck[i])wetMargin=Mathf.Min(wetMargin,delta);
                if(InSpan(s,true)){
                    float structural=heights[i]-.18f-ground[i];
                    bool actuallyWet=waterDepth[i]>=0&&ground[i]<=SketchRegion.WaterLevel+.02f;
                    if(actuallyWet){
                        if(structural>wetPier){wetPier=structural;wetAt=i;}
                        if(structural>MaximumViaductHeight)tallWetSamples++;
                    }else if(structural>dryBridgePier){dryBridgePier=structural;dryBridgeAt=i;}
                }
                maxSlope=Mathf.Max(maxSlope,Mathf.Abs(next-heights[i])/spacing);
                maxCurve=Mathf.Max(maxCurve,Mathf.Abs(next-2*heights[i]+prev)/(spacing*spacing));
                float above=heights[i]-.24f-ground[i];
                if(!dry[i])continue;
                if(-above>cut){cut=-above;cutAt=i;}
                if(atRoad[i])road=Mathf.Max(road,Mathf.Abs(above));
                // No blanket earthfill: once the proposed bed would rise above
                // 4.5m of natural soil, transition to a real supported deck.
                // Existing rail bridge ramps use their same physical deck with
                // new grounded piers. Unbridged dry portions get new piers/deck.
                if(above>OrdinaryFill){
                    core++;
                    if(above>viaductHeight){viaductHeight=above;pierAt=i;}
                    for(int j=-SupportFringe;j<=SupportFringe;j++){
                        int k=(i+j+n)%n;
                        supportBlend[k]=Mathf.Max(supportBlend[k],1f-Mathf.SmoothStep(0f,1f,Mathf.Abs(j)/(SupportFringe+1f)));
                    }
                }
            }
            for(int i=0;i<n;i++){
                float s=i*spacing,above=heights[i]-.24f-ground[i];
                if(dry[i]){
                    float earth=Mathf.Abs(above)*(1-supportBlend[i]);
                    if(earth>fill){fill=earth;fillAt=i;}
                }
                if(supportBlend[i]>.0001f&&!InSpan(s,true)&&roadDistance[i]>-4.5f)roadConflict++;
                int j=(i+1)%n;
                if(supportBlend[i]<=0&&supportBlend[j]<=0)continue;
                if(InSpan(s,true)&&InSpan(s+spacing,true))continue;
                // Build every supported dry span in its actual streamed chunk.
                // A small end overlap preserves the continuous old/new deck seam.
                Vector2 p=(At(s)+At(s+spacing))*.5f;
                var cell=new Vector2Int(Mathf.FloorToInt(p.x/WorldLayout.ChunkSize),Mathf.FloorToInt(p.y/WorldLayout.ChunkSize));
                if(!viaductByChunk.TryGetValue(cell,out var list))viaductByChunk[cell]=list=new List<int>();
                list.Add(i);segments++;
            }
            MaximumFill=fill;MaximumSlope=maxSlope;MaximumRoadFill=road;
            // These are actual engineered bounds: ordinary earthwork remains
            // <=6m, high support is a grounded structural deck <=12m, roads are
            // not cut by a new viaduct and their local ramp remains <=3.5m.
            Valid=wetMargin>=-.005f&&maxSlope<=MaxGrade+.001f&&maxCurve<=.004f&&
                fill<=MaximumDryFill&&cut<=MaximumDryFill&&road<=MaximumRoadRamp&&
                viaductHeight<=MaximumViaductHeight&&dryBridgePier<=MaximumViaductHeight&&
                wetPier<=MaximumReinforcedWetHeight&&roadConflict==0;
            string Info(int i)=>$"arc={i*spacing:F1} p={At(i*spacing)} ground={ground[i]:F3} legacy={raw[i]:F3} new={heights[i]:F3} road={roadDistance[i]:F2} water={waterDepth[i]:F2} oldSpan={InSpan(i*spacing,true)}";
            Debug.Log($"Rail V11 balanced grade seed={seed} ready={Valid} length={Length:F2} samples={n} step={spacing:F3} maxGrade={maxSlope:F4} maxCurve={maxCurve:F5} railRaise={raise:F3} dryEarthwork={fill:F3} cut={cut:F3} roadFill={road:F3} wetDeckMargin={wetMargin:F3} wetUnsupported={unsupportedWet} viaductCore={core} newSpans={segments} maxPier={viaductHeight:F3} maxWetPier={wetPier:F3} maxDryBridgePier={dryBridgePier:F3} reinforcedWetSamples={tallWetSamples} roadConflicts={roadConflict}");
            Debug.Log($"Rail V11 balanced extremes seed={seed}: raise [{Info(raiseAt)}] soil [{Info(fillAt)}] cut [{Info(cutAt)}] pier [{Info(pierAt)}] wetPier [{Info(wetAt)}] dryBridgePier [{Info(dryBridgeAt)}]");
        }
        internal float SupportAt(float arc)
        {
            float q=Mathf.Repeat(arc,Length)/spacing;int i=Mathf.Min(supportBlend.Length-1,Mathf.FloorToInt(q));
            return Mathf.Lerp(supportBlend[i],supportBlend[(i+1)%supportBlend.Length],q-i);
        }
        internal bool NewSupportAt(float arc)=>SupportAt(arc)>.0001f&&!InSpan(arc,true);
        internal bool TryViaductSegments(Vector2Int cell,out List<int> list)=>viaductByChunk.TryGetValue(cell,out list);
        internal void ViaductSegment(int i,out Vector3 a,out Vector3 b)
        {
            float s=i*spacing;Vector2 p=At(s),q=At(s+spacing);
            a=new Vector3(p.x,Head(s)-.18f,p.y);b=new Vector3(q.x,Head(s+spacing)-.18f,q.y);
        }
        Vector2 At(float distance)
        {
            float s=Mathf.Repeat(distance,Length);int a=0,b=arcs.Length-1;
            while(b-a>1){int m=(a+b)/2;if(arcs[m]<=s)a=m;else b=m;}
            return Vector2.Lerp(path[a],path[b],(s-arcs[a])/Mathf.Max(.001f,arcs[b]-arcs[a]));
        }
        internal float Head(float distance)
        {
            float q=Mathf.Repeat(distance,Length)/spacing;int i=Mathf.Min(heights.Length-1,Mathf.FloorToInt(q));
            return Mathf.Lerp(heights[i],heights[(i+1)%heights.Length],q-i);
        }
        internal bool TryAt(Vector2 p,out float arc,out float head,out float distance)
        {
            arc=head=0;distance=float.PositiveInfinity;
            if(!Valid||!index.TryGetValue(Key(p),out var list))return false;
            float best=Outer*Outer;
            foreach(int i in list){
                var a=path[i-1];var v=path[i]-a;
                float t=Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.000001f,v.sqrMagnitude));
                float d=(p-(a+v*t)).sqrMagnitude;
                if(d>=best)continue;best=d;arc=Mathf.Lerp(arcs[i-1],arcs[i],t);distance=Mathf.Sqrt(d);
            }
            if(float.IsPositiveInfinity(distance))return false;head=Head(arc);return true;
        }
        internal bool InSpan(float arc,bool ramps)
        {
            foreach(var span in spans){
                float extent=ramps?span.Ramp:0;float low=span.Low-extent,high=span.High+extent;
                if((arc>=low&&arc<=high)||(arc+Length>=low&&arc+Length<=high)||(arc-Length>=low&&arc-Length<=high))return true;
            }
            return false;
        }
        internal float TerrainWeight(float distance)=>1-Mathf.SmoothStep(0f,1f,(distance-Inner)/(Outer-Inner));
    }
    internal sealed partial class ZoneWorld
    {
        RailGradeProfileV11 railGrade;
        internal bool RailGradeReady=>railGrade!=null&&railGrade.Valid;
        // The exact profile must be prepared from unaltered triangle terrain
        // after detailed-pad creation, before first dispatcher/site/load query.
        void PrepareRailGradeV11()
        {
            if(WorldLayoutVersion<RailConsistGeometry.Layout||!IsSketch||TerrainVersion<3)return;
            var p=new RailGradeProfileV11(Sketch,LegacyRailHead,q=>Ground(q.x,q.y),seed);
            if(p.Valid)railGrade=p;
        }
        float RailGradeTerrain(float x,float z,float original)
        {
            if(railGrade==null)return original;
            var p=new Vector2(x,z);
            if(!railGrade.TryAt(p,out float arc,out float head,out float dist))return original;
            // Keep the natural channel and actual bridge footprint untouched.
            // The existing solid bridge deck/ramp is separately graded by
            // WideDeckHeight, with the original supporting piers and mesh.
            if(Sketch.Water(p)>-.8f||original<=SketchRegion.WaterLevel+.02f)return original;
            // Dry high soil must still be cut clear of the actual structural
            // deck in a support transition. Only positive earthfill is replaced
            // by visible pier construction or the old bridge deck.
            float target=head-.24f;
            if(original>target)return Mathf.Lerp(original,target,railGrade.TerrainWeight(dist));
            if(railGrade.InSpan(arc,false))return original;
            return Mathf.Lerp(original,target,railGrade.TerrainWeight(dist)*(1-railGrade.SupportAt(arc)));
        }
        internal bool RailViaductSupportAt(Vector2 p)=>railGrade!=null&&railGrade.TryAt(p,out var arc,out _,out _)&&railGrade.NewSupportAt(arc);
        // Existing bridge ramps and new dry viaducts use grounded, vertical
        // physical piers. The deck is the same profile that draws the rails.
        void BuildRailPierV11(Transform parent,Vector3 origin,Vector3 top,float width,float depth,Vector3 heading)
        {
            float ground=Ground(top.x,top.z),bottom=ground-.23f;
            float cap=top.y-.29f,height=cap-bottom;
            if(height<.20f)return;
            var direction=Vector3.ProjectOnPlane(heading,Vector3.up);
            var rotation=direction.sqrMagnitude>.0001f?Quaternion.LookRotation(direction,Vector3.up):Quaternion.identity;
            float deckRise=top.y-ground;
            bool wet=Sketch.Water(new Vector2(top.x,top.z))>=0&&ground<=SketchRegion.WaterLevel+.02f;
            if(wet&&deckRise>12f){
                // Old rail bridge has its actual span/rail/deck at this point.
                // A slender ordinary pier is not adequate in this higher wet
                // crossing. Use a wide embedded footing, continuous reinforced
                // column and cap/crossbeam physically tied into the actual deck.
                // No change to water, track, span or neighbouring road geometry.
                float max=RailGradeProfileV11.MaximumReinforcedWetHeight;
                if(deckRise>max+.08f)Debug.LogError($"Rail V11 reinforced pier exceeds surveyed structural limit: {top} rise={deckRise:F3} max={max:F3}");
                float longitudinal=Mathf.Max(depth,deckRise/5f);
                float transverse=Mathf.Max(width*.74f,deckRise/5f);
                if(transverse>width*.83f)Debug.LogError($"Rail V11 reinforced pier would exceed bridge footprint at {top}");
                var node=IndustrialArt.Group(parent,"V11 reinforced river crossing pier",new Vector3(top.x,ground,top.z)-origin);
                node.localRotation=rotation;
                const float foundationBottom=-.55f,foundationTop=.35f,capThickness=.58f;
                float capTop=deckRise-.23f,capBottom=capTop-capThickness;
                float colBottom=foundationTop-.08f,colTop=capBottom+.08f;
                // The footing and cap are broader than the main column but
                // remain inside the old 5.85m bridge width. The pile lands on
                // actual triangle riverbed ground, not a nominal water level.
                float footWidth=Mathf.Min(width*.94f,transverse+.95f),capWidth=Mathf.Min(width*.91f,transverse+.75f);
                art.Box(node,"V11 reinforced wet pier footing",new Vector3(0,(foundationBottom+foundationTop)*.5f,0),
                    new Vector3(footWidth,foundationTop-foundationBottom,longitudinal+.90f),art.Concrete,true);
                art.Box(node,"V11 reinforced wet pier column",new Vector3(0,(colBottom+colTop)*.5f,0),
                    new Vector3(transverse,colTop-colBottom,longitudinal),art.Concrete,true);
                art.Box(node,"V11 reinforced wet pier cap",new Vector3(0,(capBottom+capTop)*.5f,0),
                    new Vector3(capWidth,capThickness,longitudinal+.65f),art.Concrete,true);
                Debug.Log($"Rail V11 actual reinforced wet pier at={top} bed={ground:F3} rise={deckRise:F3} column={transverse:F3}x{longitudinal:F3}x{colTop-colBottom:F3} footing={footWidth:F3}x{longitudinal+.90f:F3} cap={capWidth:F3}x{longitudinal+.65f:F3}");
                return;
            }
            if(deckRise>12.08f)Debug.LogError($"Rail V11 ordinary dry pier exceeds surveyed structural limit: {top} rise={deckRise:F3}");
            var at=new Vector3(top.x,(cap+bottom)*.5f,top.z)-origin;
            var pier=art.Box(parent,"V11 grounded rail pier",at,new Vector3(width*.62f,height,depth),art.Concrete,true);
            pier.transform.localRotation=rotation;
        }
        void BuildRailViaductV11(Vector2Int cell,Vector3 origin,Transform holder)
        {
            if(railGrade==null||!railGrade.TryViaductSegments(cell,out var list))return;
            var group=IndustrialArt.Group(holder,"V11 supported railway viaduct",Vector3.zero);
            float width=3.9f*Sketch.TrackScale;
            foreach(int i in list){
                railGrade.ViaductSegment(i,out var a,out var b);
                var run=b-a;if(run.sqrMagnitude<.01f)continue;
                var top=(a+b)*.5f;var seg=IndustrialArt.Group(group,"V11 reinforced rail span",top-origin);
                seg.localRotation=Quaternion.LookRotation(run,Vector3.up);
                // One real solid deck spanning each contiguous four-metre strip.
                art.Box(seg,"V11 reinforced rail deck",new Vector3(0,-.18f,0),new Vector3(width,.36f,run.magnitude+.15f),art.Concrete,true);
                for(int sign=-1;sign<=1;sign+=2){
                    art.Box(seg,"V11 rail support beam",new Vector3(sign*width*.31f,-.41f,0),new Vector3(.26f,.33f,run.magnitude+.15f),art.Beam);
                    art.Box(seg,"V11 deck edge",new Vector3(sign*(width*.5f-.12f),.055f,0),new Vector3(.23f,.16f,run.magnitude+.12f),art.Concrete,true);
                }
                BuildRailPierV11(group,origin,top,width,1.12f,run);
            }
        }
    }
}
