using System;
using UnityEngine;

namespace Sector17
{
    // One immutable, bounded planning pass per world. No stream state, global RNG or scene objects.
    // V2 keeps its historical coast. V3 shares the same terrain seed and parcel envelope,
    // but water ends at inland basins, and terrain stretches across the old shore.
    internal sealed partial class IslandPlan
    {
        const int Samples=512;
        const float Tau=Mathf.PI*2;
        readonly int seed;
        readonly float[] radius=new float[Samples+1];
        readonly Vector2 axes,wind;
        internal readonly bool Mainland,BoundedLayout;
        // Floodplain lakes at the three trunk ends, aligned to the final channel.
        internal readonly Basin[] Outlets;
        internal readonly struct Basin
        {
            internal readonly Vector2 Center,Axis;
            internal readonly float Width;
            readonly float length,bound;
            internal Basin(Vector2 at,Vector2 axis,float length,float width){
                Axis=axis;this.length=length;Width=width;
                Center=at+axis*(length*.42f);bound=length+260;
            }
            // True only when the exact original Shore predicate returns -999 everywhere.
            // One metre of extra separation makes the broad phase conservative at float seams.
            internal bool ExcludesCoverRect(Vector2 lo,Vector2 hi)=>
                hi.x<Center.x-bound-1f || lo.x>Center.x+bound+1f ||
                hi.y<Center.y-bound-1f || lo.y>Center.y+bound+1f;
            internal float Shore(Vector2 p){
                var d=p-Center;
                if(Mathf.Abs(d.x)>bound || Mathf.Abs(d.y)>bound)return -999;
                float u=Vector2.Dot(d,Axis)/length,v=(d.y*Axis.x-d.x*Axis.y)/Width;
                // Gentle asymmetry without per-query noise or another sampled polygon.
                v+=.16f*Mathf.Clamp(1-u*u,-1,1);
                return (1-Mathf.Sqrt(u*u+v*v))*Width;
            }
        }
        internal readonly Vector2 Center,Massif,Lake,LakeRadii,Western,Northern,Eastern,WestForest,EastForest;
        internal readonly Vector2[] Coast,Rail;
        internal readonly Vector2[][] Rivers,Roads;
        internal readonly Vector2Int[] Cells;
        float Roll(int i)=>(WorldLayout.Hash(seed,0,0,i+18100)&0xffffff)/16777216f;
        float Phase(int i)=>Tau*Roll(i);
        Vector2 At(float a,float r)=>Center+new Vector2(axes.x*Mathf.Cos(a),axes.y*Mathf.Sin(a))*r;
        static Vector2 CellCenter(Vector2Int c)=>new Vector2((c.x+.5f)*WorldLayout.ChunkSize,(c.y+.5f)*WorldLayout.ChunkSize);
        static Vector2Int Cell(Vector2 v)=>new Vector2Int(Mathf.FloorToInt(v.x/48),Mathf.FloorToInt(v.y/48));
        internal IslandPlan(int seed,bool mainland=false,bool referenceLayout=false,bool boundedLayout=false)
        {
            this.seed=seed;Mainland=mainland;ReferenceLayout=referenceLayout;BoundedLayout=boundedLayout;
            Center=new Vector2(-1750+420*Roll(0),2180+380*Roll(1));
            axes=new Vector2(4640+430*Roll(2),4210+340*Roll(3));
            float p=Phase(5),q=Phase(6),s=Phase(7),h=Phase(8);
            for(int i=0;i<Samples;i++){
                float a=i*Tau/Samples;
                radius[i]=1+.088f*Mathf.Cos(3*a+p)+.055f*Mathf.Sin(5*a+q)+.030f*Mathf.Cos(9*a+s)
                    +.016f*Mathf.Cos(15*a+h)+.009f*Mathf.Sin(21*a+p+s);
            }
            radius[Samples]=radius[0];
            Coast=Mainland?Array.Empty<Vector2>():Loop(Samples,a=>At(a,Rim(a)));
            Massif=At(Phase(10),.12f+.10f*Roll(11));
            Western=At(p+.6f,.37f);Northern=At(p+2.7f,.44f);Eastern=At(p+4.8f,.42f);
            WestForest=At(q,.51f);EastForest=At(q+3.1f,.45f);
            wind=new Vector2(Mathf.Cos(s),Mathf.Sin(s));
            // Keep the entry point between drainage basins; the near bank is traversable on foot.
            var camp=CellCenter(new Vector2Int(0,0));var dc=camp-Center;
            float entry=Mathf.Atan2(dc.y/axes.y,dc.x/axes.x);
            Rivers=new Vector2[5][];
            for(int i=0;i<3;i++){
                float angle=entry+Tau*(i+.48f)/3+.12f*(Roll(20+i)-.5f);
                float bend=Phase(25+i),wave=Phase(30+i);
                Rivers[i]=Curve(170,t=>{
                    float r=Mathf.Lerp(.20f,1.25f,t);
                    float a=angle+.13f*Mathf.Sin(5.1f*t+bend)+.051f*Mathf.Sin(11*t+wave)+.016f*Mathf.Sin(21*t+bend);
                    return At(a,r);
                });
            }
            Outlets=Mainland?new Basin[3]:Array.Empty<Basin>();
            for(int i=0;i<Outlets.Length;i++){
                var trunk=Rivers[i];int end=trunk.Length-1;
                Outlets[i]=new Basin(trunk[end],(trunk[end]-trunk[end-3]).normalized,
                    172+96*Roll(2300+i),78+46*Roll(2310+i));
            }
            Lake=Rivers[0][0];LakeRadii=new Vector2(150+85*Roll(33),108+66*Roll(34));
            for(int i=0;i<2;i++){
                var mouth=Rivers[i][67];float a=entry+Tau*(i+.48f)/3;
                var source=At(a+.64f,.30f);var tangent=(mouth-source).normalized;
                var side=new Vector2(-tangent.y,tangent.x);
                Rivers[i+3]=Curve(73,t=>Vector2.Lerp(source,mouth,t)+side*Mathf.Sin(t*Mathf.PI)*(87+40*Mathf.Cos(6*t+s)));
            }
            // Keep rail and arterial ring separated; both fit inside even the narrowest inlet.
            var ring=Loop(640,a=>At(a,.553f+.060f*Mathf.Sin(3*a+p)+.027f*Mathf.Cos(5*a+s)));
            Rail=Loop(700,a=>At(a,.714f+.039f*Mathf.Sin(3*a+q)+.015f*Mathf.Sin(7*a+p)));
            Cells=new Vector2Int[SketchSites.Points.Length];
            Cells[0]=new Vector2Int(0,0);
            for(int i=1;i<Cells.Length;i++){
                bool platform=RailSite(i);
                // Spread important destinations among sectors; within each pick dry ground
                // with room for its whole footprint, rather than snapping an entrance into a river.
                float sector=Phase(41)+Tau*i*.381966011f;
                if(ReferenceLayout){if(i==1)sector=2.30f;else if(i==7)sector=4.02f;}
                float best=float.NegativeInfinity;Vector2Int chosen=default;
                for(int k=0;k<32;k++){
                    float a=sector+(Roll(210+i*75+2*k)-.5f)*1.12f;
                    float r=Mathf.Lerp(.31f,.68f,Roll(211+i*75+2*k));
                    var track=Rail[Mathf.Min(Rail.Length-2,(int)(Mathf.Repeat(a/Tau,1)*(Rail.Length-1)))];
                    var cell=Cell(platform?Vector2.MoveTowards(track,Center,42):At(a,r));var at=CellCenter(cell);
                    float clear=WaterClearance(at);
                    if(platform)clear=Mathf.Min(clear,WaterClearance(track)-25);
                    float spacing=float.PositiveInfinity;
                    for(int j=0;j<i;j++)spacing=Mathf.Min(spacing,Vector2.Distance(at,CellCenter(Cells[j])));
                    float score=Mathf.Min(clear,i<=3?550:180)+Mathf.Min(spacing,920)*.40f
                        -Mathf.Max(0,520-spacing)*3-Mathf.Max(0,(i<=3?330:80)-clear)*6;
                    if(platform)score-=Mathf.Abs(Vector2.Distance(track,at)-40)*1.5f;
                    if(score>best){best=score;chosen=cell;}
                }
                Cells[i]=chosen;
            }
            Roads=new Vector2[Cells.Length+1][];
            Roads[0]=ring;
            for(int i=0;i<Cells.Length;i++){
                var target=CellCenter(Cells[i]);
                if(RailSite(i)){
                    // Stop just inland from the boarding platform. Putting a road on the
                    // platform itself makes the legacy boarding planner deliberately move it.
                    var onRail=Closest(target,Rail);
                    target=Vector2.MoveTowards(onRail,Center,21);
                }
                var junction=Closest(target,ring);
                var axis=(target-junction).normalized;var side=new Vector2(-axis.y,axis.x);
                float d=Vector2.Distance(target,junction);
                // Stop beside the parcel rather than drawing a road through a functional door.
                var end=i==0?new Vector2(13.1f,12):RailSite(i)?target:target-axis*Mathf.Min(17,d*.25f);
                float bow=(Roll(1900+i)-.5f)*Mathf.Min(75,d*.13f);
                Roads[i+1]=Curve(Mathf.Max(2,Mathf.CeilToInt(d/26)),t=>Vector2.Lerp(junction,end,t)+side*(bow*Mathf.Sin(t*Mathf.PI)));
            }
        }
        internal static bool RailSite(int index){
            var kind=SketchSites.Points[index].Place;
            return kind==SketchPlace.Station || kind==SketchPlace.Halt;
        }
        static Vector2[] Curve(int n,Func<float,Vector2> f){
            var v=new Vector2[n+1];for(int i=0;i<=n;i++)v[i]=f(i/(float)n);return v;
        }
        static Vector2[] Loop(int n,Func<float,Vector2> f){
            var v=new Vector2[n+1];for(int i=0;i<n;i++)v[i]=f(i*Tau/n);v[n]=v[0];return v;
        }
        internal static Vector2 Closest(Vector2 p,Vector2[] line){
            float best=float.PositiveInfinity;var found=line[0];
            for(int i=1;i<line.Length;i++){
                var a=line[i-1];var v=line[i]-a;
                var t=Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.0001f,v.sqrMagnitude));
                var c=a+t*v;float d=(c-p).sqrMagnitude;if(d<best){best=d;found=c;}
            }
            return found;
        }
        float Rim(float a){
            float idx=Mathf.Repeat(a/Tau,1)*Samples;int i=Mathf.Min(Samples-1,(int)idx);
            return Mathf.Lerp(radius[i],radius[i+1],idx-i);
        }
        // Positive = ocean. The near-coast band uses the exact sampled outline. Splitting the
        // inner/outer broadphase avoids trig in nearly all of the high-frequency terrain queries.
        internal float Sea(Vector2 p){
            var d=p-Center;float x=d.x/axes.x,y=d.y/axes.y,r2=x*x+y*y;
            if(r2<.77f*.77f)return -150;
            if(r2>1.24f*1.24f)return 160;
            return (Mathf.Sqrt(r2)-Rim(Mathf.Atan2(y,x)))*Mathf.Min(axes.x,axes.y);
        }
        internal float StandingWater(Vector2 p){
            if(!Mainland)return Sea(p);
            float wet=-999;
            for(int i=0;i<Outlets.Length;i++)wet=Mathf.Max(wet,Outlets[i].Shore(p));
            return wet;
        }
        float WaterClearance(Vector2 p){
            // Preserve the v2 candidate envelope and the same landmarks and road grades
            // in the interior. This limit only scores parcels; it never creates v3 water.
            var delta=p-Center;float x=delta.x/axes.x,y=delta.y/axes.y;
            float shore=(Rim(Mathf.Atan2(y,x))-Mathf.Sqrt(x*x+y*y))*Mathf.Min(axes.x,axes.y);
            float d=Mathf.Min(shore,Vector2.Distance(p,Lake)-Mathf.Max(LakeRadii.x,LakeRadii.y));
            foreach(var river in Rivers)d=Mathf.Min(d,Vector2.Distance(p,Closest(p,river))-20);
            return d;
        }
        // The mainland has no ocean at the old island envelope; this predicate surveys actual water.
        bool MainlandDry(Vector2 p,float margin){
            if(StandingWater(p)>-margin || Vector2.Distance(p,Lake)<margin+Mathf.Max(LakeRadii.x,LakeRadii.y))return false;
            float radius=margin+24;
            foreach(var river in Rivers)if((p-Closest(p,river)).sqrMagnitude<radius*radius)return false;
            return true;
        }
        internal float Exposure(Vector2 p)=>Mathf.Clamp(Vector2.Dot((p-Center),wind)/3900,-1,1);
    }
}
