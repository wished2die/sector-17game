using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    /// <summary>
    /// V11 only: a closed oriented metro with analytic tangent joins and a
    /// station-fixed, low-curvature vertical profile. One polyline owns the actual
    /// track, tube meshes/colliders, atlas, train chainage and stop positions.
    /// </summary>
    internal static class MetroRailGeometryV11
    {
        const float Step=3.5f, Hall=14f, Lead=68f, Protect=52f;
        const float Grade=.095f, Curvature=.0018f, TubeGap=7.6f, HeightGap=6.3f;
        const float CellSize=20f;
        const int CandidateBudget=180;
        const float Tau=Mathf.PI*2f;
        struct Pose
        {
            internal Vector2 P,D;
            internal Pose(Vector2 p,Vector2 d){P=p;D=d.normalized;}
        }
        struct Candidate
        {
            internal List<Vector2> Points;
            internal float Length;
        }
        struct Approach
        {
            internal List<Vector2> Points;
            internal Pose End;
            internal float Score;
        }
        struct Span
        {
            internal Vector3 A,B;
            internal float Arc;
        }
        sealed class SurveyStats
        {
            internal int Attempts,Bounds,Protected,Tangent,Grade,NodeCover,MidCover,Prior,Self,Budget,ReachStart,ReachEnd,LocalApproaches,VariableProfiles;
            internal float BestReachDeficit=float.PositiveInfinity,ReachArc,ReachLength;
            internal Vector3 ReachPoint;
            internal float StartDistance=180f,EndDistance=180f;
            internal void Reach(Vector3 p,float deficit,float s,float length)
            {
                bool start=s<length*.5f;
                if(start){ReachStart++;StartDistance=Mathf.Max(StartDistance,Mathf.Min(900f,s+100f));}
                else{ReachEnd++;EndDistance=Mathf.Max(EndDistance,Mathf.Min(900f,length-s+100f));}
                if(deficit<BestReachDeficit){BestReachDeficit=deficit;ReachPoint=p;ReachArc=s;ReachLength=length;}
            }
            internal float GradeShortfall=float.PositiveInfinity,CoverDeficit=float.PositiveInfinity;
            internal Vector3 CoverPoint;
            internal float CoverArc,CoverLength;
            internal Vector2 CrossPoint;
            internal bool HasCross;
            internal void Cover(bool midpoint,Vector3 p,float deficit,float s,float length)
            {
                if(midpoint)MidCover++;else NodeCover++;
                if(deficit<CoverDeficit){CoverDeficit=deficit;CoverPoint=p;CoverArc=s;CoverLength=length;}
            }
            internal void Intersection(bool prior,Vector2 point)
            {
                if(prior)Prior++;else Self++;
                if(!HasCross){HasCross=true;CrossPoint=point;}
            }
            internal string Report()=>$"attempts={Attempts} bounds={Bounds} protected={Protected} tangent={Tangent} grade={Grade}" +
                $" node-cover={NodeCover} midpoint-cover={MidCover} prior={Prior} self={Self} budget={Budget}" +
                $" minGradeShortfall={GradeShortfall:F2} minCoverDeficit={CoverDeficit:F2} at ({CoverPoint.x:F0},{CoverPoint.y:F2},{CoverPoint.z:F0}) arc={CoverArc:F1}/{CoverLength:F1}" +
                $" reach-start/end={ReachStart}/{ReachEnd} local-approaches={LocalApproaches} variable={VariableProfiles} bestMaxReachDeficit={BestReachDeficit:F3}" +
                $" reachPoint=({ReachPoint.x:F1},{ReachPoint.y:F3},{ReachPoint.z:F1}) reachArc={ReachArc:F1}/{ReachLength:F1}, firstCross=({CrossPoint.x:F0},{CrossPoint.y:F0})";
        }
        static Vector2 Flat(Vector3 p)=>new Vector2(p.x,p.z);
        static Vector2 Left(Vector2 v)=>new Vector2(-v.y,v.x);
        static Vector2 Dir(float a)=>new Vector2(Mathf.Cos(a),Mathf.Sin(a));
        static float Heading(Vector2 d)=>Mathf.Atan2(d.y,d.x);
        static float Turn(float from,float to,int sign)
        {
            if(Mathf.Abs(Mathf.DeltaAngle(from*Mathf.Rad2Deg,to*Mathf.Rad2Deg))<.002f)return 0f;
            return Mathf.Repeat(sign*(to-from),Tau);
        }
        static Vector2Int Cell(Vector2 p)=>new Vector2Int(Mathf.FloorToInt(p.x/CellSize),Mathf.FloorToInt(p.y/CellSize));
        static Vector2 Mid(Span s)=>(Flat(s.A)+Flat(s.B))*.5f;
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;

        static void Append(List<Vector2> p,Vector2 q)
        {
            if(p.Count==0||(p[p.Count-1]-q).sqrMagnitude>.000025f)p.Add(q);
        }
        static void Line(List<Vector2> p,Vector2 a,Vector2 b)
        {
            int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/Step));
            for(int i=1;i<=n;i++)Append(p,Vector2.Lerp(a,b,i/(float)n));
        }
        static float DistanceSquared(Vector2 q,Vector2 a,Vector2 b)
        {
            var v=b-a;float t=Mathf.Clamp01(Vector2.Dot(q-a,v)/Mathf.Max(.000001f,v.sqrMagnitude));
            return (q-a-v*t).sqrMagnitude;
        }

        // Common forward tangent of oriented start/end turn circles, for all four
        // CSC words. No angle/clipping splice at a protected station disc.
        static List<Candidate> Connections(Pose a,Pose b,float radius,Vector3[] stations,SurveyStats stats)
        {
            var candidates=new List<Candidate>(4);
            for(int u=-1;u<=1;u+=2)for(int v=-1;v<=1;v+=2)
            {
                Vector2 c=a.P+Left(a.D)*radius*u,d=b.P+Left(b.D)*radius*v;
                Vector2 delta=d-c;float length=delta.magnitude,offset=radius*(v-u);
                if(length<.0005f)
                {
                    if(u!=v){stats.Tangent++;continue;}
                    float ha=Heading(a.D),hb=Heading(b.D),angle=Turn(ha,hb,u);
                    var arc=new List<Vector2>{a.P};
                    Arc(arc,c,radius,u,ha,angle);
                    Append(arc,b.P);
                    if(Clear(arc,stations,stats))candidates.Add(new Candidate{Points=arc,Length=angle*radius});
                    continue;
                }
                if(Mathf.Abs(offset)>length+.0001f){stats.Tangent++;continue;}
                float h=Heading(delta)-Mathf.Asin(Mathf.Clamp(offset/length,-1f,1f));
                var tangent=Dir(h);
                Vector2 p=c-Left(tangent)*radius*u,q=d-Left(tangent)*radius*v;
                if(Vector2.Dot(q-p,tangent)<-.01f){stats.Tangent++;continue;}
                float first=Turn(Heading(a.D),h,u),last=Turn(h,Heading(b.D),v);
                float cost=radius*(first+last)+Vector2.Distance(p,q);
                var path=new List<Vector2>(Mathf.CeilToInt(cost/Step)+5){a.P};
                Arc(path,c,radius,u,Heading(a.D),first);
                Append(path,p);
                Line(path,p,q);
                Arc(path,d,radius,v,h,last);
                // Float roundoff must not create artificial one-centimetre kinks.
                if((path[path.Count-1]-b.P).sqrMagnitude<.015f*.015f)path[path.Count-1]=b.P;
                else{stats.Tangent++;continue;}
                if(Clear(path,stations,stats))candidates.Add(new Candidate{Points=path,Length=cost});
            }
            candidates.Sort((a0,b0)=>a0.Length.CompareTo(b0.Length));
            return candidates;
        }
        static void Arc(List<Vector2> path,Vector2 center,float r,int sign,float heading,float sweep)
        {
            // Angles indistinguishable from 2pi represent a true long turn only
            // when the tangent solution demands it; discard sub-millimetre arcs.
            if(sweep*r<.005f)return;
            int n=Mathf.Max(1,Mathf.CeilToInt(sweep*r/Step));
            for(int i=1;i<=n;i++)Append(path,center-Left(Dir(heading+sign*sweep*i/n))*r*sign);
        }
        static bool Clear(List<Vector2> path,Vector3[] stations,SurveyStats stats)
        {
            if(path.Count<2){stats.Tangent++;return false;}
            for(int i=0;i<path.Count;i++)
            {
                if(!WorldBounds.Contains(path[i],4.5f)){stats.Bounds++;return false;}
                if(i==0)continue;
                foreach(var s in stations)if(DistanceSquared(Flat(s),path[i-1],path[i])<Protect*Protect){stats.Protected++;return false;}
            }
            return true;
        }

        // Tracks can cross in plan, but never let two physical tube bores overlap.
        // Store only segments outside station halls and their protected approaches.
        sealed class TrackIndex
        {
            readonly Dictionary<Vector2Int,List<Span>> cells=new Dictionary<Vector2Int,List<Span>>();
            internal void Add(Span span)
            {
                var cell=Cell(Mid(span));
                if(!cells.TryGetValue(cell,out var list)){list=new List<Span>();cells.Add(cell,list);}
                list.Add(span);
            }
            internal bool Unavoidable(Span span,float reach)
            {
                var center=Cell(Mid(span));
                for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
                    if(cells.TryGetValue(center+new Vector2Int(x,y),out var candidates))
                        foreach(var p in candidates)
                        {
                            // Even the largest allowed vertical excursion cannot
                            // separate these two segments at the shared XZ.
                            float delta=Mathf.Max(Mathf.Abs(span.A.y-p.A.y),Mathf.Abs(span.A.y-p.B.y));
                            if(delta+reach<HeightGap && Overlap(span,p))return true;
                        }
                return false;
            }
            internal bool Blocked(Span span,bool sameLeg)
            {
                var center=Cell(Mid(span));
                for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
                    if(cells.TryGetValue(center+new Vector2Int(x,y),out var candidates))
                        foreach(var p in candidates)
                        {
                            if(sameLeg&&Mathf.Abs(span.Arc-p.Arc)<15f)continue;
                            if(Overlap(span,p))return true;
                        }
                return false;
            }
        }
        static bool Overlap(Span a,Span b)
        {
            var p=Flat(a.A);var q=Flat(b.A);var u=Flat(a.B)-p;var v=Flat(b.B)-q;
            float best=float.PositiveInfinity,ta=0,tb=0;bool collision=false;
            void Try(float s,float t)
            {
                s=Mathf.Clamp01(s);t=Mathf.Clamp01(t);
                float ds=(p+u*s-q-v*t).sqrMagnitude;
                if(ds<best){best=ds;ta=s;tb=t;}
                if(ds<TubeGap*TubeGap&&Mathf.Abs(Mathf.Lerp(a.A.y,a.B.y,s)-Mathf.Lerp(b.A.y,b.B.y,t))<HeightGap)collision=true;
            }
            float den=Cross(u,v);
            if(Mathf.Abs(den)>.00001f)
            {
                float sa=Cross(q-p,v)/den,sb=Cross(q-p,u)/den;
                if(sa>=0&&sa<=1&&sb>=0&&sb<=1)Try(sa,sb);
            }
            float uu=Mathf.Max(.000001f,u.sqrMagnitude),vv=Mathf.Max(.000001f,v.sqrMagnitude);
            Try(0,Vector2.Dot(p-q,v)/vv);Try(1,Vector2.Dot(p+u-q,v)/vv);
            Try(Vector2.Dot(q-p,u)/uu,0);Try(Vector2.Dot(q+v-p,u)/uu,1);
            if(collision)return true;
            if(best>=TubeGap*TubeGap)return false;
            float y1=Mathf.Lerp(a.A.y,a.B.y,ta),y2=Mathf.Lerp(b.A.y,b.B.y,tb);
            // Project the whole nearby pair conservatively: sample endpoints also
            // so a shallow crossing cannot drop through the opposing bore wall.
            if(Mathf.Abs(y1-y2)<HeightGap+.65f)return true;
            return false;
        }
        static bool OutsideStation(Span span,Vector3[] stations)
        {
            var m=Mid(span);
            foreach(var p in stations)if((m-Flat(p)).sqrMagnitude<(Protect+1f)*(Protect+1f))return false;
            return true;
        }
        static bool CheckIntersections(Vector3[] nodes,float[] arcs,Vector3[] stations,TrackIndex prior,SurveyStats stats)
        {
            var own=new TrackIndex();
            for(int i=1;i<nodes.Length;i++)
            {
                var p=new Span{A=nodes[i-1],B=nodes[i],Arc=(arcs[i-1]+arcs[i])*.5f};
                if(!OutsideStation(p,stations))continue;
                if(prior.Blocked(p,false)){stats.Intersection(true,Mid(p));return false;}
                if(own.Blocked(p,true)){stats.Intersection(false,Mid(p));return false;}
                own.Add(p);
            }
            return true;
        }
        // Rounded trapezoid in grade. Both station and flat-floor endpoints have
        // zero slope; grade changes at bounded curvature before a constant-grade
        // stretch. Unlike the prior quintic stretched over kilometres, a steep
        // station approach can turn downward/upward immediately yet smoothly.
        static float Ramp(float delta)
        {
            if(delta<=.0001f)return 0f;
            float peak=Mathf.Min(Grade,Mathf.Sqrt(delta*Curvature));
            float turn=peak/Curvature;
            return 2f*turn+Mathf.Max(0f,(delta-peak*turn)/peak);
        }
        static float Fall(float delta,float s)
        {
            if(delta<=.0001f||s<=0f)return 0f;
            float peak=Mathf.Min(Grade,Mathf.Sqrt(delta*Curvature));
            float turn=peak/Curvature,hold=Mathf.Max(0f,(delta-peak*turn)/peak),length=2f*turn+hold;
            if(s>=length)return delta;
            if(s<=turn)return .5f*Curvature*s*s;
            if(s<turn+hold)return .5f*peak*turn+peak*(s-turn);
            float remain=length-s;
            return delta-.5f*Curvature*remain*remain;
        }

        // Exact extremal downward reach at a fixed zero-slope station hall.
        // An upper terrain cap below this floor is impossible for ANY profile
        // satisfying the same grade and curvature, not a reason to retry depth.
        static float ReachFall(float s)
        {
            s=Mathf.Max(0,s);float turn=Grade/Curvature;
            return s<=turn?.5f*Curvature*s*s:Grade*s-.5f*Grade*turn;
        }
        static float CoverDepth(float distance)=>Mathf.Lerp(7f,13f,Mathf.SmoothStep(0,1,Mathf.Max(0,distance-Hall)/(Lead-Hall)));
        static float CenterCap(ZoneWorld w,Vector2 p,float distance,float margin)=>w.DriveGround(p.x,p.y)-CoverDepth(distance)-margin;
        static float RoofCap(ZoneWorld w,Vector2 p,Vector2 direction,float distance,float margin)
        {
            // Actual triangulated terrain and actual roof cross-section used by
            // ContinuousMetroTrack. Retain the same center cover and a solid
            // soil thickness over both real shoulders; no art-only cover plane.
            float cover=CoverDepth(distance),soil=cover-4.46f;
            float cap=w.DriveGround(p.x,p.y)-cover-margin;
            var side=Left(direction.normalized);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var q=p+side*(sign*1.52f);
                cap=Mathf.Min(cap,w.DriveGround(q.x,q.y)-4.27f-soil-margin);
                q=p+side*(sign*2.85f);
                cap=Mathf.Min(cap,w.DriveGround(q.x,q.y)-3.48f-soil-margin);
                q=p+side*(sign*3.4f);
                cap=Mathf.Min(cap,w.DriveGround(q.x,q.y)-2.10f-soil-margin);
            }
            return cap;
        }
        static Vector2 LocalTangent(List<Vector2> path,int i)
        {
            int L=Mathf.Max(0,i-1),R=Mathf.Min(path.Count-1,i+1);
            return ((path[i]-path[L]).normalized+(path[R]-path[i]).normalized).normalized;
        }
        static bool ReachPossible(List<Vector2> path,float[] arc,float[] upper,float[] midUpper,Vector3 a,Vector3 b,SurveyStats stats)
        {
            float length=arc[arc.Length-1],run=length-2*Hall,worst=0f,where=0f;
            Vector3 at=default;
            for(int i=0;i<arc.Length;i++)
            {
                float x=Mathf.Clamp(arc[i]-Hall,0,run);
                float y=Mathf.Max(a.y-ReachFall(x),b.y-ReachFall(run-x));
                if(y-upper[i]>worst){worst=y-upper[i];where=arc[i];at=new Vector3(path[i].x,y,path[i].y);}
                if(i==0)continue;
                float s=(arc[i]+arc[i-1])*.5f;
                x=Mathf.Clamp(s-Hall,0,run);
                y=Mathf.Max(a.y-ReachFall(x),b.y-ReachFall(run-x));
                if(y-midUpper[i]>worst)
                {
                    worst=y-midUpper[i];where=s;var p=(path[i]+path[i-1])*.5f;at=new Vector3(p.x,y,p.y);
                }
            }
            // Numerical round-off below a millimetre is not a geometry concession:
            // all accepted final nodes still have the original strict cap test.
            if(worst>.001f){stats.Reach(at,worst,where,length);return false;}
            return true;
        }

        // Build an extremal station-fixed continuous grade profile. Grade is a
        // clamped affine ramp from negative to positive, with zero at both hall
        // ends. Choose its switch coordinate by monotonic integral bisection.
        static bool MinimumProfile(float[] arcs,Vector3 a,Vector3 b,out double[] ys)
        {
            int n=arcs.Length;ys=new double[n];
            double run=arcs[n-1]-2*Hall;
            var x=new double[n];for(int i=0;i<n;i++)x[i]=Math.Max(0,Math.Min(run,arcs[i]-Hall));
            double GradeAt(double s,double c)
            {
                double bound=Math.Min(Grade,Curvature*Math.Min(s,run-s));
                return Math.Max(-bound,Math.Min(bound,Curvature*(s-c)));
            }
            double Integral(double c)
            {
                double sum=0;for(int i=1;i<n;i++)sum+=(GradeAt(x[i-1],c)+GradeAt(x[i],c))*.5*(x[i]-x[i-1]);
                return sum;
            }
            double lo=-Grade/Curvature,hi=run+Grade/Curvature,target=b.y-a.y;
            if(Integral(lo)<target-.0001||Integral(hi)>target+.0001)return false;
            for(int k=0;k<46;k++){double m=(lo+hi)*.5;if(Integral(m)>target)lo=m;else hi=m;}
            double switchAt=(lo+hi)*.5;ys[0]=a.y;
            for(int i=1;i<n;i++)ys[i]=ys[i-1]+(GradeAt(x[i-1],switchAt)+GradeAt(x[i],switchAt))*.5*(x[i]-x[i-1]);
            if(Math.Abs(ys[n-1]-b.y)>.0005)return false;
            for(int i=0;i<n;i++){if(x[i]<=0)ys[i]=a.y;else if(x[i]>=run)ys[i]=b.y;}
            return true;
        }
        static bool ProfileOkay(double[] y,float[] arc,float[] upper,float[] midUpper)
        {
            for(int i=0;i<y.Length;i++)
            {
                if(y[i]>upper[i]+.0001)return false;
                if(i==0)continue;
                double ds=arc[i]-arc[i-1];if(ds<=0.00001)return false;
                double m=(y[i]-y[i-1])/ds;
                if(Math.Abs(m)>Grade+.00005||(y[i]+y[i-1])*.5>midUpper[i]+.0001)return false;
                if(i<2)continue;
                double prev=arc[i-1]-arc[i-2];
                double k=(m-(y[i-1]-y[i-2])/prev)/((prev+ds)*.5);
                if(Math.Abs(k)>Curvature+.00005)return false;
            }
            return true;
        }

        // Raise the minimum profile locally, not an arbitrary global sag.
        // Compact sin² supports have zero endpoint slope; for each support,
        // solve the actual linear upper-bound, grade and curvature inequalities
        // for its largest nonnegative amplitude. All changes remain continuous
        // and terrain/grade constrained; strict independent checks follow.
        static void Lift(double[] y,float[] arc,float[] upper,float[] midUpper,double[] target,double left,double right)
        {
            if(right-left<130)return;
            int n=y.Length;
            var w=new double[n];double limit=10000;
            for(int i=0;i<n;i++)
            {
                if(arc[i]<=left||arc[i]>=right)continue;
                double t=(arc[i]-left)/(right-left),s=Math.Sin(Math.PI*t);w[i]=s*s;
                if(w[i]>1e-9)limit=Math.Min(limit,(target[i]-y[i])/w[i]);
                if(w[i]>1e-9)limit=Math.Min(limit,(upper[i]-y[i])/w[i]);
            }
            void Bound(double current,double gain,double cap)
            {
                if(gain>1e-10)limit=Math.Min(limit,(cap-current)/gain);
                else if(gain< -1e-10)limit=Math.Min(limit,(-cap-current)/gain);
            }
            for(int i=1;i<n&&limit>0.001;i++)
            {
                double dw=(w[i]+w[i-1])*.5;
                if(dw>1e-9)limit=Math.Min(limit,(midUpper[i]-(y[i]+y[i-1])*.5)/dw);
                double ds=arc[i]-arc[i-1],g=(y[i]-y[i-1])/ds,wg=(w[i]-w[i-1])/ds;
                Bound(g,wg,Grade);
                if(i<2)continue;
                double ds0=arc[i-1]-arc[i-2],dist=(ds0+ds)*.5;
                double k=(g-(y[i-1]-y[i-2])/ds0)/dist;
                double wk=(wg-(w[i-1]-w[i-2])/ds0)/dist;
                Bound(k,wk,Curvature);
            }
            double amplitude=Math.Min(500,limit*.97);
            if(double.IsNaN(amplitude)||amplitude<=.001)return;
            for(int i=0;i<n;i++)y[i]+=amplitude*w[i];
        }
        static bool Variable(ZoneWorld w,List<Vector2> path,float[] arc,float[] upper,float[] midUpper,Vector3 a,Vector3 b,
            Vector3[] stations,TrackIndex prior,SurveyStats stats,out Vector3[] result)
        {
            result=null;if(!MinimumProfile(arc,a,b,out var min))return false;
            if(!ProfileOkay(min,arc,upper,midUpper))return false;
            var y=(double[])min.Clone();var target=new double[y.Length];
            float length=arc[arc.Length-1],run=length-2*Hall;
            for(int i=0;i<target.Length;i++)
            {
                float t=Mathf.Clamp01((arc[i]-Hall)/run);
                target[i]=Math.Max(min[i],Math.Min(upper[i],Mathf.Lerp(a.y,b.y,t)));
            }
            // Multi-scale, overlapping local support intervals lift the deepest
            // feasible profile wherever actual terrain allows. Short local
            // valleys do not pull down kilometres of otherwise dry tunnel.
            for(int scale=1;scale<=16;scale*=2)
            {
                double span=run/scale;if(span<130)break;
                for(int i=0;i<2*scale-1;i++)
                {
                    double left=Hall+i*span*.5,right=left+span;
                    Lift(y,arc,upper,midUpper,target,left,right);
                }
            }
            if(!ProfileOkay(y,arc,upper,midUpper))y=min;
            // Keep physical grade-separated crossing validation. If raising
            // brushes a previous bore, progressively keep more of the exact
            // lower profile; no movement or collision is faked.
            foreach(double amount in new[]{1.0,.6,.3,0.0})
            {
                var points=new Vector3[y.Length];
                bool valid=true;
                for(int i=0;i<y.Length;i++)
                {
                    float alt=(float)(min[i]+(y[i]-min[i])*amount);
                    if(alt>upper[i]+.001f){valid=false;break;}
                    points[i]=new Vector3(path[i].x,alt,path[i].y);
                    if(i>0&&(points[i].y+points[i-1].y)*.5f>midUpper[i]+.001f){valid=false;break;}
                }
                if(!valid||!CheckIntersections(points,arc,stations,prior,stats))continue;
                stats.VariableProfiles++;
                result=points;
                Debug.Log($"V11 metro variable vertical support accepted: y range {MinY(points):F1}..{MaxY(points):F1}m, lift={amount:F2}");
                return true;
            }
            return false;
        }
        static float MinY(Vector3[] p){float y=float.PositiveInfinity;foreach(var a in p)y=Mathf.Min(y,a.y);return y;}
        static float MaxY(Vector3[] p){float y=float.NegativeInfinity;foreach(var a in p)y=Mathf.Max(y,a.y);return y;}

        static bool Vertical(ZoneWorld w,List<Vector2> path,Vector3 a,Vector3 b,Vector3[] stations,TrackIndex prior,SurveyStats stats,out Vector3[] result)
        {
            int n=path.Count;result=null;if(n<4){stats.Tangent++;return false;}
            var arcs=new float[n];var upper=new float[n];var midUpper=new float[n];
            float low=Mathf.Min(a.y,b.y);
            for(int i=1;i<n;i++)arcs[i]=arcs[i-1]+Vector2.Distance(path[i-1],path[i]);
            float length=arcs[n-1],run=length-2*Hall;
            if(run<1f){stats.Grade++;return false;}
            // A steep cut or a conflicting approach at either fixed end can
            // invalidate every long detour. Reject those before sampling the
            // full terrain. Successful candidates still pass all checks below.
            for(int end=0;end<2;end++)
            {
                float level=end==0?a.y:b.y;
                for(int j=1;j<n;j++)
                {
                    int i=end==0?j:n-1-j,prev=end==0?i-1:i+1;
                    float distance=end==0?arcs[i]:length-arcs[i];
                    if(distance>92f)break;
                    if(distance<=Hall+.005f)continue;
                    var pt=path[i];
                    float floor=level-ReachFall(distance-Hall);
                    float deficit=floor-CenterCap(w,pt,distance,.6f);
                    if(deficit>.002f)
                    {
                        stats.Reach(new Vector3(pt.x,floor,pt.y),deficit,arcs[i],length);
                        return false;
                    }
                    var q=path[prev];
                    var span=new Span{A=new Vector3(q.x,level,q.y),B=new Vector3(pt.x,level,pt.y)};
                    // Bound every possible Y along the span from the fixed
                    // hall and maximum grade, including numerical tolerance.
                    float runFromHall=distance-Hall;
                    float reach=Mathf.Min(runFromHall*(Grade+.0001f),
                        .5f*(Curvature+.0001f)*runFromHall*(runFromHall+Step))+.03f;
                    if(reach<HeightGap && OutsideStation(span,stations) && prior.Unavoidable(span,reach))
                    {
                        stats.Intersection(true,Mid(span));
                        return false;
                    }
                }
            }
            // Fast necessary center-envelope survey. Physically impossible
            // candidates are rejected before expensive cross-section queries.
            for(int i=0;i<n;i++)
            {
                float distance=Mathf.Min(arcs[i],length-arcs[i]);
                upper[i]=distance<=Hall+.005f?float.PositiveInfinity:CenterCap(w,path[i],distance,.6f);
                midUpper[i]=float.PositiveInfinity;
                if(i==0)continue;
                distance=Mathf.Min((arcs[i]+arcs[i-1])*.5f,length-(arcs[i]+arcs[i-1])*.5f);
                if(distance>Hall+.005f)midUpper[i]=CenterCap(w,(path[i]+path[i-1])*.5f,distance,0f);
            }
            if(!ReachPossible(path,arcs,upper,midUpper,a,b,stats))return false;
            // Actual triangle terrain/roof at both shoulders, side walls and
            // every midpoint, not only the analytic terrain height at center.
            for(int i=0;i<n;i++)
            {
                float distance=Mathf.Min(arcs[i],length-arcs[i]);
                if(distance>Hall+.005f)
                {
                    upper[i]=Mathf.Min(upper[i],RoofCap(w,path[i],LocalTangent(path,i),distance,.6f));
                    low=Mathf.Min(low,upper[i]);
                }
                if(i==0)continue;
                distance=Mathf.Min((arcs[i]+arcs[i-1])*.5f,length-(arcs[i]+arcs[i-1])*.5f);
                if(distance<=Hall+.005f)continue;
                var m=(path[i]+path[i-1])*.5f;
                midUpper[i]=Mathf.Min(midUpper[i],RoofCap(w,m,path[i]-path[i-1],distance,0f));
                low=Mathf.Min(low,midUpper[i]-.6f);
            }
            if(!ReachPossible(path,arcs,upper,midUpper,a,b,stats))return false;
            // Retain already feasible moderate single-floor profiles as a fast
            // first choice. Where terrain needs variable local support, the
            // extremal+lift solver below satisfies true continuous envelopes.
            for(int deepen=0;deepen<=2;deepen++)
            {
                float floor=low-deepen*8f;
                float left=Ramp(a.y-floor),right=Ramp(b.y-floor);
                if(left+right>run-.025f)
                {
                    stats.Grade++;stats.GradeShortfall=Mathf.Min(stats.GradeShortfall,left+right-run);break;
                }
                var points=new Vector3[n];bool valid=true;
                for(int i=0;i<n;i++)
                {
                    float d=arcs[i]-Hall;
                    float y=d<=0?a.y:d>=run?b.y:d<left?a.y-Fall(a.y-floor,d):
                        run-d<right?b.y-Fall(b.y-floor,run-d):floor;
                    points[i]=new Vector3(path[i].x,y,path[i].y);
                    if(y>upper[i]+.001f){stats.Cover(false,points[i],y-upper[i],arcs[i],length);valid=false;break;}
                    if(i==0)continue;
                    var m=(points[i]+points[i-1])*.5f;
                    if(m.y>midUpper[i]+.001f){stats.Cover(true,m,m.y-midUpper[i],(arcs[i]+arcs[i-1])*.5f,length);valid=false;break;}
                }
                if(!valid)continue;
                if(!CheckIntersections(points,arcs,stations,prior,stats))continue;
                result=points;
                return true;
            }
            return Variable(w,path,arcs,upper,midUpper,a,b,stations,prior,stats,out result);
        }

        // Terrain-aware terminal approaches are solved from the exact station
        // axis outward. The endpoint remains oriented for a tangent central
        // connection. This searches local high-ground contours instead of
        // making hundreds of repeats of the same impossible station XY.
        static bool ApproachReach(ZoneWorld w,List<Vector2> path,Vector3 station,float lead,out float margin,out float arc)
        {
            margin=float.PositiveInfinity;arc=lead;
            for(int i=1;i<path.Count;i++)
            {
                float step=Vector2.Distance(path[i-1],path[i]);arc+=step;
                float floor=station.y-ReachFall(arc-Hall);
                float cap=CenterCap(w,path[i],arc,.6f);
                margin=Mathf.Min(margin,cap-floor);
                if(margin<-.001f)return false;
            }
            return true;
        }
        static List<Approach> LocalApproaches(ZoneWorld w,Vector3 station,Pose start,Vector2 other,float lead,float needed,Vector3[] stations,SurveyStats stats)
        {
            var valid=new List<Approach>();
            var ap=Flat(station);var prefix=new List<Vector2>{ap+start.D*Hall};
            Line(prefix,prefix[0],start.P);
            if(!ApproachReach(w,prefix,station,Hall,out _,out _))return valid;
            float heading=Heading(start.D);
            // Earlier turns (outside the unchanged 52m disc) and long enough
            // terminal supports are deliberately considered before macro routes.
            foreach(float before in new[]{0f,26f,60f})
                foreach(int deg in new[]{0,-22,22,-45,45,-70,70,-100,100,-130,130})
                {
                    int sign=deg<0?-1:1;
                    float radius=70f,sweep=Mathf.Abs(deg)*Mathf.Deg2Rad;
                    var corner=start.P+start.D*before;
                    var path=new List<Vector2>{start.P};
                    Line(path,start.P,corner);
                    var center=corner+Left(start.D)*radius*sign;
                    Arc(path,center,radius,sign,heading,sweep);
                    float endHeading=heading+sign*sweep;var forward=Dir(endHeading);
                    var turnEnd=path[path.Count-1];
                    if(!ApproachReach(w,path,station,lead,out _,out float arc0))continue;
                    foreach(float stretch in new[]{80f,150f,240f,360f,520f,700f})
                    {
                        if(arc0+stretch<needed)continue;
                        var trial=new List<Vector2>(path);var p=turnEnd+forward*stretch;
                        Line(trial,turnEnd,p);
                        if(!Clear(trial,stations,stats))break;
                        if(!ApproachReach(w,trial,station,lead,out float margin,out float arc))break;
                        float score=arc+.24f*Vector2.Distance(p,other)-Mathf.Min(20f,Mathf.Max(0f,margin))*.7f;
                        // Keep the strongest distinct tangent direction/turn shape.
                        int slot=-1;
                        for(int i=0;i<valid.Count;i++)
                            if(Vector2.Dot(valid[i].End.D,forward)>.985f&&
                               (valid[i].End.P-p).sqrMagnitude<100f*100f){slot=i;break;}
                        var option=new Approach{Points=trial,End=new Pose(p,forward),Score=score};
                        if(slot>=0){if(score<valid[slot].Score)valid[slot]=option;}
                        else valid.Add(option);
                    }
                }
            valid.Sort((a,b)=>a.Score.CompareTo(b.Score));
            if(valid.Count>9)valid.RemoveRange(9,valid.Count-9);
            stats.LocalApproaches+=valid.Count;
            return valid;
        }

        static bool TryLeg(ZoneWorld w,Vector3 a,Vector3 b,Vector2 f,Vector2 g,bool spine,Vector3[] stations,TrackIndex prior,out Vector3[] result)
        {
            result=null;
            var ap=Flat(a);var bp=Flat(b);
            var first=new Pose(ap+f*Lead,f);var last=new Pose(bp-g*Lead,g);
            Vector3[] solved=null;
            var stats=new SurveyStats();
            bool TryRoute(List<Vector2> middle)
            {
                if(middle==null||middle.Count<2){stats.Tangent++;return false;}
                if(stats.Attempts>=CandidateBudget){stats.Budget++;return false;}
                stats.Attempts++;
                var path=new List<Vector2>(middle.Count+40){ap};
                Append(path,ap+f*Hall);
                Line(path,ap+f*Hall,first.P);
                for(int i=1;i<middle.Count;i++)Append(path,middle[i]);
                Line(path,last.P,bp-g*Hall);
                Append(path,bp);
                for(int i=1;i<path.Count;i++)
                {
                    if(!WorldBounds.Contains(path[i],4.5f)){stats.Bounds++;return false;}
                    foreach(var s in stations)
                    {
                        var center=Flat(s);
                        if((center-ap).sqrMagnitude<.01f||(center-bp).sqrMagnitude<.01f)continue;
                        if(DistanceSquared(center,path[i-1],path[i])<Protect*Protect){stats.Protected++;return false;}
                    }
                }
                return Vertical(w,path,a,b,stations,prior,stats,out solved);
            }
            bool Join(Pose[] poses,float radius)
            {
                if(stats.Attempts>=CandidateBudget){stats.Budget++;return false;}
                var alternatives=new List<Candidate>[poses.Length-1];
                for(int i=0;i<alternatives.Length;i++)
                {
                    alternatives[i]=Connections(poses[i],poses[i+1],radius,stations,stats);
                    if(alternatives[i].Count==0)return false;
                }
                int count=1<<alternatives.Length;
                for(int k=0;k<count;k++)
                {
                    var path=new List<Vector2>();
                    for(int i=0;i<alternatives.Length;i++)
                    {
                        int n=Mathf.Min((k>>i)&1,alternatives[i].Count-1);
                        foreach(var p in alternatives[i][n].Points)Append(path,p);
                    }
                    if(TryRoute(path))return true;
                }
                return false;
            }
            bool Success(out Vector3[] answer)
            {
                answer=solved;
                if(stats.Attempts>1)Debug.Log("V11 metro alternative accepted: "+stats.Report());
                return true;
            }
            // Established orthogonal spine stays the first choice, retaining both
            // actual station headings and the macro turn where physically feasible.
            if(spine)
            {
                var corner=new Vector2(first.P.x,last.P.y);
                var u=corner-first.P;var v=last.P-corner;
                if(Mathf.Min(u.magnitude,v.magnitude)>250f)
                {
                    float r=Mathf.Min(115f,Mathf.Min(u.magnitude,v.magnitude)*.27f);
                    if(r>=70f&&Join(new[]{first,new Pose(corner-u.normalized*r,u),new Pose(corner+v.normalized*r,v),last},r))
                        return Success(out result);
                }
            }
            // Direct candidates first, to retain normal successful layouts and
            // learn which station has a genuine endpoint-reach/terrain deficit.
            foreach(var c in Connections(first,last,92f,stations,stats))
                if(TryRoute(c.Points))return Success(out result);
            // Solve the local terminal contour, in the necessary direction(s),
            // while keeping the actual station hall and the protected disc.
            foreach(float lead in new[]{56f,54.5f,68f,84f})
            {
                first=new Pose(ap+f*lead,f);last=new Pose(bp-g*lead,g);
                foreach(var c in Connections(first,last,92f,stations,stats))
                    if(TryRoute(c.Points))return Success(out result);
                bool wantStart=stats.ReachStart>0||stats.ReachEnd==0,wantEnd=stats.ReachEnd>0||stats.ReachStart==0;
                var starts=wantStart?LocalApproaches(w,a,first,bp,lead,stats.StartDistance,stations,stats):new List<Approach>();
                var ends=wantEnd?LocalApproaches(w,b,new Pose(last.P,-g),ap,lead,stats.EndDistance,stations,stats):new List<Approach>();
                bool ConnectApproach(Approach? start,Approach? end)
                {
                    var p=start.HasValue?start.Value.End:first;
                    var q=end.HasValue?new Pose(end.Value.End.P,-end.Value.End.D):last;
                    var central=Connections(p,q,92f,stations,stats);
                    for(int i=0;i<Mathf.Min(2,central.Count);i++)
                    {
                        var middle=new List<Vector2>();
                        if(start.HasValue)foreach(var x in start.Value.Points)Append(middle,x);
                        foreach(var x in central[i].Points)Append(middle,x);
                        if(end.HasValue)
                        {
                            var reversed=end.Value.Points;
                            for(int j=reversed.Count-1;j>=0;j--)Append(middle,reversed[j]);
                        }
                        if(TryRoute(middle))return true;
                    }
                    return false;
                }
                // First repair only the diagnosed station, then pair the
                // strongest real contour approaches if both ends require it.
                if(wantEnd)foreach(var e in ends)if(ConnectApproach(null,e))return Success(out result);
                if(wantStart)foreach(var s0 in starts)if(ConnectApproach(s0,null))return Success(out result);
                for(int i=0;i<Mathf.Min(4,starts.Count);i++)
                    for(int j=0;j<Mathf.Min(4,ends.Count);j++)
                        if(ConnectApproach(starts[i],ends[j]))return Success(out result);
            }
            foreach(float lead in new[]{56f,68f,84f})
            {
                // All alternatives begin/end OUTSIDE the unchanged protected disc.
                // Hall ±14m and actual station axis are always fixed; only the
                // exterior tangent extension length may vary in V11.
                first=new Pose(ap+f*lead,f);last=new Pose(bp-g*lead,g);
                foreach(float radius in new[]{92f,70f})
                {
                    foreach(var c in Connections(first,last,radius,stations,stats))
                        if(TryRoute(c.Points))return Success(out result);
                    Vector2 along=(last.P-first.P).normalized;
                    if(along.sqrMagnitude<.5f)along=f;
                    Vector2 side=Left(along),mid=(first.P+last.P)*.5f;
                    // Moderate detours before longer alternatives; extra tangent
                    // distance provides actual grade length, not a clearance waiver.
                    var offsets=lead==68f?new[]{180f,360f,720f,1200f,1800f,2400f,3200f}:new[]{360f,800f,1600f};
                    foreach(float d in offsets)
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            var p=mid+side*d*sign;
                            if(!WorldBounds.Contains(p,Protect+radius)){stats.Bounds++;continue;}
                            if(Join(new[]{first,new Pose(p,along),last},radius))return Success(out result);
                        }
                    if(lead!=68f)continue;
                    // Two oriented tangent waypoints make a proper long dog-leg
                    // when a short, steep station pair needs more grade length.
                    float gap=(last.P-first.P).magnitude;
                    foreach(float d in new[]{350f,700f,1200f,1900f,2600f})
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            var p=first.P+along*(gap*.22f)+side*d*sign;
                            var q=last.P-along*(gap*.22f)+side*d*sign;
                            if(!WorldBounds.Contains(p,Protect+radius)||!WorldBounds.Contains(q,Protect+radius)){stats.Bounds++;continue;}
                            if(Join(new[]{first,new Pose(p,along),new Pose(q,along),last},radius))return Success(out result);
                        }
                    foreach(var center3 in stations)
                    {
                        var center=Flat(center3);
                        if((center-ap).sqrMagnitude<.01f||(center-bp).sqrMagnitude<.01f)continue;
                        if(DistanceSquared(center,first.P,last.P)>360f*360f)continue;
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            var p=center+side*(Protect+radius+35f)*sign;
                            if(!WorldBounds.Contains(p,Protect+radius)){stats.Bounds++;continue;}
                            if(Join(new[]{first,new Pose(p,along),last},radius))return Success(out result);
                        }
                    }
                    if(stats.HasCross)
                    {
                        // A previously surveyed crossing may be better avoided than
                        // deepened near a fixed station; construct real tangent routes.
                        var cross=stats.CrossPoint;
                        foreach(float d in new[]{180f,350f,720f})
                            for(int sign=-1;sign<=1;sign+=2)
                            {
                                var p=cross+side*d*sign;
                                if(!WorldBounds.Contains(p,Protect+radius)){stats.Bounds++;continue;}
                                if(Join(new[]{first,new Pose(p,along),last},radius))return Success(out result);
                            }
                    }
                }
            }
            Debug.LogWarning($"V11 metro leg survey rejected; stations ({a.x:F0},{a.y:F1},{a.z:F0}) -> ({b.x:F0},{b.y:F1},{b.z:F0}); "+stats.Report());
            return false;
        }

        internal static bool TryBuild(ZoneWorld w,int[] stops,List<Vector3> node,List<bool> hall,int[] indices)
        {
            if(stops.Length<2||stops.Length>=31)return false;
            int count=stops.Length;
            var stations=new Vector3[count];var direction=new Vector2[count];
            for(int i=0;i<count;i++)stations[i]=w.MetroRailCentre(stops[i]);
            for(int i=0;i<count;i++)
            {
                var t=-Flat(w.MetroEntryForward(stops[i])).normalized;
                var aim=Flat(stations[(i+1)%count]-stations[(i+count-1)%count]);
                direction[i]=Vector2.Dot(t,aim)>=0?t:-t;
                if(direction[i].sqrMagnitude<.9f)return false;
            }
            // A leg depends only on the already selected track and its two
            // station directions. Retry masks often share the entire prefix.
            var legs=new Dictionary<(int index,int prefix),Vector3[]>();
            bool TryRing(int mask,out int failed,out List<Vector3> built,out List<bool> open,out int[] stopIndices)
            {
                var accepted=new TrackIndex();
                built=new List<Vector3>();open=new List<bool>();stopIndices=new int[count];
                failed=-1;
                for(int i=0;i<count;i++)
                {
                    int next=(i+1)%count,ix=SketchMetro.SpineIndex(stops[i]);
                    bool spine=ix>=0&&ix<3&&SketchMetro.SpineIndex(stops[next])==ix+1;
                    Vector2 f=direction[i]*((mask&(1<<i))==0?1f:-1f);
                    Vector2 g=direction[next]*((mask&(1<<next))==0?1f:-1f);
                    int prefix=mask&((1<<Math.Min(count,i+2))-1);
                    if(!legs.TryGetValue((i,prefix),out var leg))
                    {
                        if(!TryLeg(w,stations[i],stations[next],f,g,spine,stations,accepted,out leg))leg=null;
                        legs.Add((i,prefix),leg);
                    }
                    if(leg==null)
                    {
                        failed=i;
                        Debug.LogWarning($"V11 metro no tangent/covered/separated route {stops[i]}->{stops[next]} axisMask={mask}");
                        return false;
                    }
                    if(i==0){built.Add(leg[0]);open.Add(true);}
                    stopIndices[i]=built.Count-1;
                    float arc=0f;
                    for(int j=1;j<leg.Length;j++)
                    {
                        float run=Vector2.Distance(Flat(leg[j-1]),Flat(leg[j]));
                        var span=new Span{A=leg[j-1],B=leg[j],Arc=arc+run*.5f};arc+=run;
                        if(OutsideStation(span,stations))accepted.Add(span);
                        built.Add(leg[j]);open.Add(j==1||j==leg.Length-1);
                    }
                    Debug.Log($"V11 metro leg {stops[i]}->{stops[next]}: tangent route {arc:F1}m, nodes={leg.Length}, stations fixed, cover/grade-separated, axisMask={mask}");
                }
                return (built[0]-built[built.Count-1]).sqrMagnitude<=.0001f;
            }
            // A station has two directions along the SAME physically unchanged
            // track axis. A failed leg may be retried by reversing the ring's
            // approach direction there, consistently for both adjacent legs;
            // this is not a station or portal relocation. Bound search and never
            // report a legacy fallback or partially constructed ring as success.
            var queue=new Queue<int>();var visited=new HashSet<int>();queue.Enqueue(0);visited.Add(0);
            for(int attempt=0;attempt<8&&queue.Count>0;attempt++)
            {
                int mask=queue.Dequeue();
                if(TryRing(mask,out int failed,out var built,out var open,out var stopIndices))
                {
                    node.AddRange(built);hall.AddRange(open);Array.Copy(stopIndices,indices,count);
                    Debug.Log($"V11 metro whole real ring accepted axisMask={mask}, orientation attempts={attempt+1}");
                    return true;
                }
                if(failed<0)continue;
                int next=(failed+1)%count;
                foreach(int flip in new[]{1<<failed,1<<next,(1<<failed)|(1<<next)})
                {
                    int alternative=mask^flip;
                    if(visited.Add(alternative))queue.Enqueue(alternative);
                }
            }
            Debug.LogWarning("V11 metro bounded tangent/grade/cover/separation survey exhausted; authored rail ineligible");
            return false;
        }
    }
}
