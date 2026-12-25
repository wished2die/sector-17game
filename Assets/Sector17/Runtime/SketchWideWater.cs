using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed class SketchSpan
    {
        readonly Vector2[] path;
        readonly float[] arcs;
        internal readonly float Low,High;
        internal float Ramp;
        internal bool Rail;
        internal float DeckHeight=SketchRegion.WaterLevel+1.55f;
        internal readonly Vector2 Mid;
        internal float Limit=>(High-Low)*.5f+Ramp+9;
        internal SketchSpan(Vector2[] path,float[] arcs,float low,float high)
        {
            this.path=path;this.arcs=arcs;Low=low;High=high;
            Ramp=Mathf.Clamp(26+(high-low)*.12f,31,53);
            Mid=At((low+high)*.5f);
        }
        internal SketchSpan Respan(float a,float b)=>new SketchSpan(path,arcs,a,b){Rail=Rail};
        internal Vector2 At(float distance)=>At(path,arcs,distance);
        internal Vector2 Direction(float distance)=>(At(distance+.7f)-At(distance-.7f)).normalized;
        internal static Vector2 At(Vector2[] route,float[] arc,float distance)
        {
            int n=arc.Length-1;
            if(distance<0)return route[0]+(route[1]-route[0]).normalized*distance;
            if(distance>arc[n])return route[n]+(route[n]-route[n-1]).normalized*(distance-arc[n]);
            int a=0,b=n;
            while(b-a>1){int m=(a+b)/2;if(arc[m]<=distance)a=m;else b=m;}
            return Vector2.Lerp(route[a],route[b],(distance-arc[a])/Mathf.Max(.001f,arc[b]-arc[a]));
        }
        internal bool Locate(Vector2 p,out float distance)
        {
            distance=0;if((p-Mid).sqrMagnitude>Limit*Limit)return false;
            float best=5.75f*5.75f;
            bool found=false;float begin=Low-Ramp,end=High+Ramp;
            int n=Mathf.Max(1,Mathf.CeilToInt((end-begin)/7));
            var a=At(begin);
            for(int i=1;i<=n;i++){
                float bArc=Mathf.Lerp(begin,end,(float)i/n);var b=At(bArc);var v=b-a;
                float t=Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.0001f,v.sqrMagnitude));
                float d=(p-(a+t*v)).sqrMagnitude;
                if(d<best){best=d;found=true;distance=bArc-(1-t)*(end-begin)/n;}
                a=b;
            }
            return found;
        }
    }

    internal sealed partial class SketchRegion
    {
        // Find every contiguous flooded portion of the actual transport route, even when it follows
        // a bank briefly or crosses near a confluence without a clean perpendicular intersection.
        void WideCrossings(Vector2[] route,bool rail,int roadIndex)
        {
            if(route.Length<2)return;
            var arc=new float[route.Length];for(int i=1;i<route.Length;i++)arc[i]=arc[i-1]+Vector2.Distance(route[i-1],route[i]);
            float first=-1,last=-1,deep=-1,depth=-2f;bool inWet=false;
            for(float s=0;s<=arc[arc.Length-1]+14;s+=3)
            {
                float d=Water(SketchSpan.At(route,arc,s));
                if(d> -2.4f && s<=arc[arc.Length-1]+2){
                    if(!inWet){inWet=true;first=s;}
                    last=s;if(d>depth){depth=d;deep=s;}
                }
                if(!inWet || s-last<10)continue;
                if(last-first>=3 && depth>.35f)Add(first,last,deep);
                inWet=false;first=last=deep=-1;depth=-2;
            }
            void Add(float a,float b,float peak)
            {
                // Add a small dry abutment at each end. The deck follows the real centerline arc.
                var span=new SketchSpan(route,arc,a-4,b+4){Rail=rail};
                Vector2 center=span.At(peak);
                foreach(var c in Crossings)if(c.rail==rail && (c.p-center).sqrMagnitude<225 && c.span!=null && c.span.Locate(center,out _))return;
                Crossings.Add(new Crossing{p=center,dir=span.Direction(peak),length=span.High-span.Low,
                    width=rail?3.9f*TrackScale:RoadHalfWidth(roadIndex)*2+.22f, rail=rail,span=span,midArc=peak});
            }
        }
        void AddBrokenWide(Vector2 p,Vector2 perpendicular)
        {
            var path=new[]{p+perpendicular*59,p,p-perpendicular*59};var arcs=new[]{0f,59f,118f};
            float a=59,b=59;
            while(a>4 && Water(SketchSpan.At(path,arcs,a))> -4)a-=3;
            while(b<114 && Water(SketchSpan.At(path,arcs,b))> -4)b+=3;
            var span=new SketchSpan(path,arcs,a,b);
            Crossings.Add(new Crossing{p=p,dir=-perpendicular,length=b-a,width=RoadHalfWidth(Roads.Length-1)*2+.22f,broken=true,span=span,midArc=59});
        }
    }

    internal sealed partial class ZoneWorld
    {
        float WideDeckHeight(SketchSpan span,float chainage,Vector2 at)
        {
            // Actual V11 rail bridge and ramp meshes, RT landings and faction
            // bridge floor all share the same engineered head as rolling stock.
            if(span.Rail&&railGrade!=null&&railGrade.TryAt(at,out _,out float head,out _))return head-.18f;
            float outside=Mathf.Max(span.Low-chainage,chainage-span.High);
            if(outside<=0)return span.DeckHeight;
            float natural=Ground(at.x,at.y);
            // During a wide crossing, a gradual approach hugs the ground after its grade eases in.
            float t=Mathf.SmoothStep(0,1,outside/span.Ramp);
            return Mathf.Lerp(span.DeckHeight,natural,t);
        }
        float MaybeWideRail(Vector2 p,float natural)
        {
            foreach(var c in Sketch.Crossings)
                if(c.rail && c.span!=null && c.span.Locate(p,out float t))
                    return Mathf.Max(natural,WideDeckHeight(c.span,t,p)+.18f);
            return natural;
        }

        void BuildWideBridges(Vector2Int cell,Vector3 origin,Transform holder)
        {
            var cellCenter=new Vector2(origin.x+Size*.5f,origin.z+Size*.5f);
            foreach(var c in Sketch.Crossings)
            {
                var span=c.span;if(span==null || (span.Mid-cellCenter).sqrMagnitude>(span.Limit+35)*(span.Limit+35))continue;
                Transform part=null;float open=c.broken?(BridgeStyleVersion>0?c.gapHalf:3.0f):0;
                if(c.broken){BuildRun(span.Low,c.midArc-open,true);BuildRun(c.midArc+open,span.High,true);}
                else BuildRun(span.Low,span.High,true);
                BuildRun(span.Low-span.Ramp,span.Low,false);
                BuildRun(span.High,span.High+span.Ramp,false);
                void BuildRun(float begin,float finish,bool deck)
                {
                    if(finish-begin<.1f)return;
                    int count=Mathf.Max(1,Mathf.CeilToInt((finish-begin)/(deck?9f:6f)));
                    var a=span.At(begin);
                    for(int i=1;i<=count;i++)
                    {
                        float lo=Mathf.Lerp(begin,finish,(float)(i-1)/count),hi=Mathf.Lerp(begin,finish,(float)i/count);
                        var b=span.At(hi);var center=(a+b)*.5f;float d=hi-lo;
                        if(Coordinate(new Vector3(center.x,0,center.y))!=cell){a=b;continue;}
                        if(part==null)part=IndustrialArt.Group(holder,c.broken?"Разрушенный мост":c.rail?"Железнодорожный мост":"Мост",Vector3.zero);
                        var v0=new Vector3(a.x-origin.x,WideDeckHeight(span,lo,a),a.y-origin.z);
                        var v1=new Vector3(b.x-origin.x,WideDeckHeight(span,hi,b),b.y-origin.z);
                        a=b;if((v1-v0).sqrMagnitude<.01f)continue;
                        var q=Quaternion.LookRotation(v1-v0,Vector3.up);
                        var p=(v0+v1)*.5f;
                        var seg=IndustrialArt.Group(part,deck?"Пролёт":"Подъезд",p);
                        seg.localRotation=q;
                        float overlap=c.broken && deck ? .14f:.42f;
                        var solid=art.Box(seg,deck?"Настил моста":"Съезд",new Vector3(0,-.19f,0),new Vector3(c.width,.38f,(v1-v0).magnitude+overlap),
                            c.rail?art.Timber:art.Concrete,true);
                        if(!deck){
                            // The shared profile can create a high former ramp.
                            // The original solid ramp now has real ground piers.
                            if(c.rail&&RailGradeReady)BuildRailPierV11(part,origin,p+origin,c.width,1.12f,v1-v0);
                            continue;
                        }
                        if(c.rail&&RailGradeReady){
                            // Ground the old visual bridge's actual pier positions
                            // to the surveyed riverbed, not an arbitrary depth.
                            bool first=Mathf.Abs(lo-span.Low)<.06f,last=Mathf.Abs(hi-span.High)<.06f;
                            if(first||(i-1)%2==0)BuildRailPierV11(part,origin,v0+origin,c.width,first?1.50f:1.12f,v1-v0);
                            if(last)BuildRailPierV11(part,origin,v1+origin,c.width,1.50f,v1-v0);
                        }
                        if(BridgeStyleVersion>0){
                            bool brokenEnd=c.broken && (Mathf.Abs(hi-(c.midArc-open))<.035f||Mathf.Abs(lo-(c.midArc+open))<.035f);
                            if(brokenEnd)solid.GetComponent<MeshRenderer>().enabled=false;
                            DecorateBridgeV3(seg,c,lo,hi,open,i-1);
                            continue;
                        }
                        for(int s=-1;s<=1;s+=2){
                            art.Box(seg,"Металлический леер",new Vector3(s*(c.width*.5f-.08f),.88f,0),new Vector3(.10f,.11f,d+.42f),art.Metal);
                            for(int j=-1;j<=1;j++)art.Box(seg,"Стойка",new Vector3(s*(c.width*.5f-.08f),.45f,j*d*.40f),new Vector3(.10f,.87f,.1f),art.Beam);
                            art.Box(seg,"Балка пролёта",new Vector3(s*c.width*.33f,-.53f,0),new Vector3(.25f,.42f,d+.25f),art.Beam);
                        }
                        if(i%2==1)art.Box(seg,"Опора моста",new Vector3(0,-3.0f,0),new Vector3(c.width*.67f,5.55f,1.05f),art.Concrete);
                        if(!c.rail)art.Box(seg,"Разметка",new Vector3(0,.01f,0),new Vector3(.09f,.018f,d*.46f),art.Paint("#ADAA83"));
                    }
                }
            }
        }
    }
}