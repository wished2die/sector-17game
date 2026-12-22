using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SketchRegion
    {
        internal readonly int WorldLayoutVersion;
        public readonly Vector2 CentralMassif;
        Vector2 coastLo,coastHi;
        float RegionMix(int salt)=>(WorldLayout.Hash(seed,0,0,salt)&0x00ffffffu)/16777216f;
        float Phase(int salt)=>RegionMix(salt)*6.283185f;

        public Vector2 LayoutPoint(float px,float py)=>WarpWorld(FromPixel(px,py));

        public Vector2 WarpWorld(Vector2 p)
        {
            if(WorldLayoutVersion<1)return p;
            // Keep the southern entry and the borders fixed; deformations move inland provinces, not map dimensions.
            Vector2 start=new Vector2(24,12);
            float away=Mathf.SmoothStep(0,1,(Vector2.Distance(p,start)-52)/1200);
            float border=Mathf.Min(Mathf.Min(p.x+8780,3250-p.x),Mathf.Min(p.y+265,9050-p.y));
            float window=Mathf.SmoothStep(0,1,border/1475)*away;
            float a=p.x,b=p.y;
            float dx=612*Mathf.Sin(b*.000462f+Phase(9542)) + 290*Mathf.Sin(a*.000516f+Phase(9543))
                +340*Mathf.Sin((a+b)*.000361f+Phase(9713));
            float dz=598*Mathf.Sin(a*.000488f+Phase(9544)) + 244*Mathf.Sin(b*.000501f+Phase(9545))
                +306*Mathf.Sin((a-b)*.000384f+Phase(9714));
            return p+new Vector2(dx,dz)*window;
        }

        Vector2 WarpRegionalRoute(Vector2 p,Vector2 pix,int group)
        {
            if(WorldLayoutVersion<1)return p;
            Vector2 result=WarpWorld(p);
            float fade=Mathf.SmoothStep(0,1,(Vector2.Distance(p,new Vector2(24,12))-52)/650);
            float edge=Mathf.SmoothStep(0,1,Mathf.Min(Mathf.Min(p.x+8800,3280-p.x),Mathf.Min(p.y+286,9100-p.y))/930);
            float amplitude=group==0?246:group==2?208:149;
            if(group==1)foreach(var anchor in roadAnchors)
                fade=Mathf.Min(fade,Mathf.SmoothStep(0,1,Vector2.Distance(pix,anchor)/27));
            // Separate seeded route profiles have the same phase at common tributary control points.
            // Every point in a given type uses this field, including the last point of a closed ring.
            float ox=.72f*Mathf.Sin(p.y*.00097f+Phase(9531+group*11))+.28f*Mathf.Sin(p.x*.00162f+Phase(9535+group*11));
            float oz=.72f*Mathf.Sin(p.x*.00091f+Phase(9533+group*11))+.28f*Mathf.Sin(p.y*.00176f+Phase(9541+group*11));
            result+=new Vector2(ox,oz)*(fade*edge*amplitude);
            if(group==1||group==2)result=RoundMassif(result,group==2?.82f:1);
            return result;
        }

        Vector2 RoundMassif(Vector2 p,float fraction)
        {
            var d=p-CentralMassif;
            var elliptical=new Vector2(d.x+d.y*.19f,d.y*1.15f);
            float radius=elliptical.magnitude;
            if(radius>1480 || radius<.001f)return p;
            // The main route bends around the core; deliberate spurs can enter the low graded foothill pads.
            float desired=Mathf.Lerp(790,480,Mathf.SmoothStep(0,1,(radius-120)/623));
            float push=Mathf.Max(0,desired+154-radius)*Mathf.SmoothStep(0,1,(1440-radius)/575);
            return p+d.normalized*(push*fraction);
        }

        Vector2[][] ConnectSeededSites(Vector2[][] basis)
        {
            var result=new List<Vector2[]>(basis);
            foreach(int id in new[]{1,2,3,4,5,6,7,8,9,14}){
                if(id>=SketchSites.Points.Length)continue;
                var cell=SketchSitePlan.AnchorCell(this,id);
                var site=new Vector2((cell.x+.5f)*WorldLayout.ChunkSize,(cell.y+.5f)*WorldLayout.ChunkSize);
                float best=float.PositiveInfinity;Vector2 near=site;
                foreach(var line in basis)for(int j=1;j<line.Length;j++){
                    var a=line[j-1];var v=line[j]-a;float t=Mathf.Clamp01(Vector2.Dot(site-a,v)/Mathf.Max(.001f,v.sqrMagnitude));
                    var at=a+v*t;float ds=(at-site).sqrMagnitude;
                    if(ds<best){best=ds;near=at;}
                }
                if(best<16*16 || best>1350*1350)continue;
                var delta=site-near;var axis=delta.normalized;var side=new Vector2(-axis.y,axis.x);
                float length=delta.magnitude,sign=RegionMix(7300+id)>.5f?1:-1;
                // The broad road meets the generated parcel on a short independent access lane, never through the building.
                var end=site-axis*11;
                var points=new Vector2[Mathf.Max(3,Mathf.CeilToInt(length/22))];
                for(int j=0;j<points.Length;j++){
                    float t=(float)j/(points.Length-1);
                    var p=Vector2.Lerp(near,end,t)+side*(Mathf.Sin(t*Mathf.PI)*Mathf.Min(38,length*.10f)*sign);
                    points[j]=p;
                }
                result.Add(points);
            }
            return result.ToArray();
        }
    }
}