using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal static class MetroApproachRouting
    {
        internal const float ProtectedRadius=47f;
        // Rounded orthogonal corridor: tunnel, train and map are sampled from this same curve.
        internal static List<Vector3> SketchLeg(Vector3 a,Vector3 b,Vector3 forward,Vector3 arrive,List<Vector3> fallback)
        {
            float dz=Mathf.Abs(b.z-a.z),dx=Mathf.Abs(b.x-a.x);
            if(Mathf.Min(dz,dx)<135f)return fallback;
            var corner=new Vector3(a.x,Mathf.Lerp(a.y,b.y,dz/(dz+dx)),b.z);
            var toward=(corner-a).normalized;var away=(b-corner).normalized;
            float radius=Mathf.Min(115f,Mathf.Min(dx,dz)*.27f);
            var enter=corner-toward*radius;var leave=corner+away*radius;
            var path=new List<Vector3>{a};
            void Cubic(Vector3 p,Vector3 p1,Vector3 p2,Vector3 q){
                float budget=Vector3.Distance(p,p1)+Vector3.Distance(p1,p2)+Vector3.Distance(p2,q);
                int n=Mathf.Max(4,Mathf.CeilToInt(budget/16f));
                for(int i=1;i<=n;i++){float t=i/(float)n,u=1-t;path.Add(u*u*u*p+3*u*u*t*p1+3*u*t*t*p2+t*t*t*q);}
            }
            float approach=Mathf.Min(95f,Vector3.Distance(a,enter)*.28f);
            Cubic(a,a+forward*approach,enter-toward*approach,enter);
            Cubic(enter,enter+toward*(radius*.5523f),leave-away*(radius*.5523f),leave);
            approach=Mathf.Min(95f,Vector3.Distance(leave,b)*.28f);
            Cubic(leave,leave+away*approach,b-arrive*approach,b);
            return path;
        }
        // Station halls and the stairs sit to the side of the tracks. A cubic that doubles
        // back towards a nearby destination must not punch a second tunnel through the hall.
        // Cut the actual track polyline against each reserved disc and route the clipped
        // section around its perimeter. The collision mesh, atlas and train use this same line.
        internal static List<Vector3> Around(List<Vector3> path,Vector3 center)
        {
            if(path.Count<2)return path;
            const float r=ProtectedRadius;
            Vector2 XZ(Vector3 q)=>new Vector2(q.x-center.x,q.z-center.z);
            if(XZ(path[0]).sqrMagnitude<r*r-.2f || XZ(path[path.Count-1]).sqrMagnitude<r*r-.2f)return path;
            var cuts=new List<Vector3>(path.Count+4){path[0]};bool crossed=false;
            for(int i=1;i<path.Count;i++){
                var a=path[i-1];var b=path[i];var u=XZ(a);var d=XZ(b)-u;
                float aa=Vector2.Dot(d,d),bb=2f*Vector2.Dot(u,d),cc=Vector2.Dot(u,u)-r*r;
                float disc=bb*bb-4f*aa*cc;
                if(disc>0 && aa>.00001f){
                    float root=Mathf.Sqrt(disc),t0=(-bb-root)/(2f*aa),t1=(-bb+root)/(2f*aa);
                    if(t0>.0001f && t0<.9999f){cuts.Add(Vector3.Lerp(a,b,t0));crossed=true;}
                    if(t1>.0001f && t1<.9999f){cuts.Add(Vector3.Lerp(a,b,t1));crossed=true;}
                }
                cuts.Add(b);
            }
            if(!crossed)return path;
            var free=new List<Vector3>(cuts.Count+20){cuts[0]};bool inBend=false;Vector3 entry=default;
            void Arc(Vector3 a,Vector3 b){
                Vector2 av=XZ(a),bv=XZ(b);
                float from=Mathf.Atan2(av.y,av.x)*Mathf.Rad2Deg,to=Mathf.Atan2(bv.y,bv.x)*Mathf.Rad2Deg;
                float sweep=Mathf.DeltaAngle(from,to);
                int n=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(sweep)*Mathf.Deg2Rad*r/5f));
                for(int j=1;j<n;j++){
                    float t=(float)j/n,ang=(from+sweep*t)*Mathf.Deg2Rad;
                    free.Add(new Vector3(center.x+Mathf.Cos(ang)*r,Mathf.Lerp(a.y,b.y,t),center.z+Mathf.Sin(ang)*r));
                }
                if((free[free.Count-1]-b).sqrMagnitude>.00001f)free.Add(b);
            }
            for(int i=1;i<cuts.Count;i++){
                bool inside=XZ((cuts[i-1]+cuts[i])*.5f).sqrMagnitude<r*r-.015f;
                if(inside){if(!inBend){entry=cuts[i-1];inBend=true;}continue;}
                if(inBend){Arc(entry,cuts[i-1]);inBend=false;}free.Add(cuts[i]);
            }
            if(inBend)Arc(entry,cuts[cuts.Count-1]);
            return free;
        }
    }
}
