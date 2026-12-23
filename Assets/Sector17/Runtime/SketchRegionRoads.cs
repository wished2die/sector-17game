using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        Mesh BuildRegionalPavement(Transform holder,Vector2Int cell,Vector3 origin)
        {
            var v=new List<Vector3>();var c=new List<Color>();var t=new List<int>();
            Color asphalt=new Color(.32f,.326f,.316f), edge=new Color(.47f,.456f,.41f), chalk=new Color(.62f,.60f,.47f),track=new Color(.483f,.403f,.311f);
            void Strip(Vector2 a,Vector2 b,Vector2 d,Vector2 e,Color tint,float rise)
            {
                int k=v.Count;
                Vector3 At(Vector2 p)=>new Vector3(p.x-origin.x,Ground(p.x,p.y)+rise,p.y-origin.z);
                v.Add(At(a));v.Add(At(b));v.Add(At(d));v.Add(At(e));
                for(int i=0;i<4;i++)c.Add(tint);
                t.Add(k);t.Add(k+1);t.Add(k+2);t.Add(k);t.Add(k+2);t.Add(k+3);
            }
            bool OnBridge(Vector2 midpoint)
            {
                foreach(var bridge in Sketch.Crossings)
                    if(!bridge.rail && bridge.span!=null && bridge.span.Locate(midpoint,out _))return true;
                return false;
            }
            for(int r=0;r<Sketch.Roads.Length;r++){
                var route=Sketch.Roads[r];bool paved=r<5 || Sketch.IsPrototypeRoad(r);
                float width=Sketch.RoadHalfWidth(r),run=0;
                for(int i=1;i<route.Length;i++)
                {
                    var a=route[i-1];var b=route[i];var delta=b-a;float len=delta.magnitude;
                    if(len<.001f)continue;
                    if(Mathf.Max(a.x,b.x)<origin.x-width||Mathf.Min(a.x,b.x)>origin.x+Size+width||
                       Mathf.Max(a.y,b.y)<origin.z-width||Mathf.Min(a.y,b.y)>origin.z+Size+width){run+=len;continue;}
                    var direction=delta/len;
                    var d0=(i>1?(a-route[i-2]).normalized+direction:direction).normalized;
                    var d1=(i+1<route.Length?(route[i+1]-b).normalized+direction:direction).normalized;
                    var s0=new Vector2(d0.y,-d0.x);var s1=new Vector2(d1.y,-d1.x);
                    int n=Mathf.Max(1,Mathf.CeilToInt(len/2.5f));
                    for(int j=0;j<n;j++)
                    {
                        float f=(float)j/n, g=(float)(j+1)/n;
                        var p=Vector2.Lerp(a,b,f);var q=Vector2.Lerp(a,b,g);var mid=(p+q)*.5f;
                        if(Coordinate(new Vector3(mid.x,0,mid.y))!=cell || OnBridge(mid) || Sketch.Water(mid)>-.4f)continue;
                        var sx=Vector2.Lerp(s0,s1,f).normalized;var sz=Vector2.Lerp(s0,s1,g).normalized;
                        float raised=.065f+r*.0014f;
                        float fringe=width*.18f;
                        void Slice(float left,float right,Color tint,float lift)
                        {Strip(p+sx*left,q+sz*left,q+sz*right,p+sx*right,tint,lift);}
                        Slice(-width,-width+fringe,paved?edge:track*.89f,raised);
                        Slice(width-fringe,width,paved?edge:track*.87f,raised);
                        for(int lane=0;lane<5;lane++){
                            float left=Mathf.Lerp(-width+fringe,width-fringe,lane/5f);
                            float right=Mathf.Lerp(-width+fringe,width-fringe,(lane+1)/5f);
                            float noise=(WorldLayout.Hash(seed,Mathf.FloorToInt(mid.x/3),Mathf.FloorToInt(mid.y/3),3912+lane)&7)*.006f;
                            Slice(left,right,(paved?asphalt:track)*(.96f+noise),raised);
                        }
                        if(paved && Mathf.Repeat(run+len*(f+g)*.5f,17)<6.8f)Slice(-.062f,.062f,chalk,raised+.015f);
                    }
                    run+=len;
                }
            }
            if(v.Count==0)return null;
            var mesh=new Mesh{name="Дороги региона"};mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(t,0);mesh.RecalculateNormals();
            var node=IndustrialArt.Group(holder,"Проезжая часть",Vector3.zero).gameObject;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.AddComponent<MeshRenderer>();renderer.sharedMaterial=art.Asphalt;renderer.shadowCastingMode=ShadowCastingMode.Off;
            return mesh;
        }
    }
}
