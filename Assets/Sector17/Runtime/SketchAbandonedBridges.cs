using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SketchRegion
    {
        void StyleExistingBridges()
        {
            for(int i=0;i<Crossings.Count;i++){
                var c=Crossings[i];if(c.span==null)continue;
                Style(ref c);
                Crossings[i]=c;
            }
        }

        void Style(ref Crossing c)
        {
            if(c.broken)
            {
                float half=Mathf.Clamp(c.length*.25f,8,18);
                float low=Mathf.Min(c.span.Low,c.midArc-half-12);
                float high=Mathf.Max(c.span.High,c.midArc+half+12);
                c.span=c.span.Respan(low,high);
                c.length=high-low;c.gapHalf=half;
            }
            c.span.DeckHeight=WaterLevel+(c.rail?3.55f:4.10f);
            c.span.Ramp=Mathf.Clamp(41+c.length*.11f,45,68);
        }

        Vector2[][] PlantAbandonedBridges()
        {
            var extras=new List<Vector2[]>(Roads);
            var active=new List<Crossing>(Crossings);
            int made=0;
            // Keep the entire old through-route and rail network intact. These are parallel abandoned crossings on disconnected spurs.
            foreach(var next in active){
                if(next.rail||next.broken||next.length<33||made>=2)continue;
                Vector2[] chosen=null;int at=0;float best=100*100;
                foreach(var river in Rivers)for(int j=1;j<river.Length-1;j++){
                    float d=(river[j]-next.p).sqrMagnitude;
                    if(d<best){best=d;chosen=river;at=j;}
                }
                if(chosen==null)continue;
                bool reverse=(WorldLayout.Hash(seed,Mathf.FloorToInt(next.p.x/30),Mathf.FloorToInt(next.p.y/30),7191)&1u)!=0;
                for(int i=0;i<16;i++){
                    int sign=((i&1)==0)==reverse?-1:1;
                    int j=at+sign*(6+i/2*2);
                    if(j<2||j>=chosen.Length-2)continue;
                    if(Make(chosen,j,extras)){made++;break;}
                }
            }
            // If an unusual seed has no suitably dry parallel crossing, try another portion of the channel.
            if(made<1)foreach(var river in Rivers){for(int j=5;j<river.Length-5;j+=9){if(Make(river,j,extras)){made++;break;}}if(made>0)break;}
            return extras.ToArray();
        }

        bool Make(Vector2[] river,int i,List<Vector2[]> roads)
        {
            var p=river[i];
            if(Water(p)<9||Road(p)>-21||Rail(p)>-36)return false;
            foreach(var bridge in Crossings)if((bridge.p-p).sqrMagnitude<104*104)return false;
            for(int index=0;index<SketchSites.Points.Length;index++){
                var site=SketchSitePlan.AnchorCell(this,index);
                var center=new Vector2((site.x+.5f)*WorldLayout.ChunkSize,(site.y+.5f)*WorldLayout.ChunkSize);
                if(Island!=null && Island.Districts && index>=1 && index<=3 && (p-center).sqrMagnitude<520*520)return false;
                if((p-center).sqrMagnitude<110*110)return false;
            }
            Vector2 tangent=(river[i+1]-river[i-1]).normalized;
            if(tangent.sqrMagnitude<.5f)return false;
            Vector2 axis=new Vector2(-tangent.y,tangent.x);
            bool Dry(Vector2 pt)=>Water(pt)<-6 && Rail(pt)<-8;
            float left=9,right=9;
            while(left<103 && !Dry(p-axis*left))left+=3;
            while(right<103 && !Dry(p+axis*right))right+=3;
            if(left>=103||right>=103||left+right<30)return false;
            for(int j=0;j<=4;j++){
                float ext=j*13;
                if(!Dry(p-axis*(left+ext)) || !Dry(p+axis*(right+ext)))return false;
            }
            var a=p-axis*(left+58);var b=p+axis*(right+58);
            if(WorldBounds.Enabled(WorldLayoutVersion) && (!WorldBounds.Contains(a,24)||!WorldBounds.Contains(b,24)))return false;
            Vector2[] route={a,p,b};float[] distances={0,left+58,left+right+116};
            float peak=distances[1];
            var span=new SketchSpan(route,distances,peak-left,peak+right);
            var crossing=new Crossing{p=p,dir=axis,span=span,width=RoadHalfWidth(roads.Count)*2+.22f,length=left+right,
                midArc=peak,rail=false,broken=true};
            Style(ref crossing);
            Crossings.Add(crossing);Index(route,1,RoadHalfWidth(roads.Count));roads.Add(route);
            return true;
        }
    }
}
