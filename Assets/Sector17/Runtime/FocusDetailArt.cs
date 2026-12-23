using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    /// <summary>Six small shared meshes for directional microdetail. Geometry, colouring and
    /// wind weights are generated once per world, never per anchor or frame.</summary>
    internal static class FocusDetailArt
    {
        internal static Mesh[] Create()=>new[]{Fan(true),Fan(false),Pebble(),Twig(),Litter(),SeedHead()};

        sealed class Shape
        {
            readonly List<Vector3> pos=new List<Vector3>(144);
            readonly List<Color32> color=new List<Color32>(144);
            readonly List<int> indices=new List<int>(144);
            internal void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 ac,Color32 bc,Color32 cc)
            {
                int i=pos.Count;pos.Add(a);pos.Add(b);pos.Add(c);
                color.Add(ac);color.Add(bc);color.Add(cc);indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            }
            internal Mesh Finish(string name)
            {
                var m=new Mesh{name="Sector17 focus | "+name};
                m.SetVertices(pos);m.SetColors(color);m.SetTriangles(indices,0);m.RecalculateNormals();
                m.RecalculateBounds();m.UploadMeshData(true);return m;
            }
        }
        static readonly Vector3 U=Vector3.up;
        static Vector3 Axis(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        static Color32 C(int r,int g,int b,int a=0)=>new Color32((byte)r,(byte)g,(byte)b,(byte)a);
        static Mesh Fan(bool green)
        {
            var s=new Shape();
            for(int i=0;i<7;i++)
            {
                float a=i*2.39996f,b=.026f+.009f*(i%3);
                var dir=Axis(a);var side=new Vector3(-dir.z,0,dir.x);
                var root=dir*(.036f+.013f*(i%4));var h=.23f+.037f*(i%5);
                var mid=root+U*(h*.62f)+dir*.035f;var tip=mid+U*(h*.38f)+dir*(.031f+.014f*(i%4));
                Color32 low=green?C(45,76,39):C(84,78,42),k=green?C(92+i*3,135+i*3,61,52):C(135+i*3,137+i,64,52),
                    high=green?C(128+i*3,159+i*2,76,126):C(173+i*3,154+i*2,88,126);
                s.Tri(root-side*b,root+side*b,mid+side*b*.54f,low,low,k);
                s.Tri(root-side*b,mid+side*b*.54f,mid-side*b*.54f,low,k,k);
                s.Tri(mid-side*b*.54f,mid+side*b*.54f,tip,k,k,high);
            }
            return s.Finish(green?"fern-grass fans":"dry grass fans");
        }
        static Mesh Pebble()
        {
            var s=new Shape();var top=new Vector3(.012f,.070f,-.008f);
            for(int i=0;i<7;i++){
                var a=Axis(i*Mathf.PI*2/7);var b=Axis((i+1)*Mathf.PI*2/7);
                Vector3 p=new Vector3(a.x*.136f,.007f+(i%2)*.012f,a.z*.081f),q=new Vector3(b.x*.136f,.007f+((i+1)%2)*.012f,b.z*.081f);
                s.Tri(p,q,top,C(87+i*2,88+i*2,76+i),C(91+i,92+i,83+i),C(134,135,118));
            }
            return s.Finish("pebble");
        }
        static void Stem(Shape s,Vector3 a,Vector3 b,float ra,float rb,Color32 low,Color32 tip)
        {
            var v=(b-a).normalized;var x=Vector3.Cross(v,Vector3.forward).normalized;
            if(x.sqrMagnitude<.1f)x=Vector3.right;var z=Vector3.Cross(v,x);
            for(int i=0;i<4;i++){float u=i*Mathf.PI*.5f,w=(i+1)*Mathf.PI*.5f;
                var d=x*Mathf.Cos(u)+z*Mathf.Sin(u);var e=x*Mathf.Cos(w)+z*Mathf.Sin(w);
                s.Tri(a+d*ra,a+e*ra,b+d*rb,low,low,tip);
                s.Tri(a+e*ra,b+e*rb,b+d*rb,low,tip,tip);}
        }
        static Mesh Twig()
        {
            var s=new Shape();var low=C(70,56,39);var hi=C(124,101,68);
            Vector3 p=new Vector3(-.14f,.014f,-.026f),q=new Vector3(.012f,.025f,.010f);
            Stem(s,p,q,.014f,.012f,low,hi);Stem(s,q,new Vector3(.16f,.027f,-.016f),.012f,.006f,low,hi);
            Stem(s,q,new Vector3(.10f,.054f,.09f),.009f,.003f,low,C(140,113,80));return s.Finish("forked twig");
        }
        static Mesh Litter()
        {
            var s=new Shape();
            for(int i=0;i<3;i++){var dir=Axis(i*2.4f);var side=new Vector3(-dir.z,0,dir.x);
                var heel=dir*.04f+U*.012f;var tip=heel+dir*.145f+U*.015f;
                var mid=heel+dir*.077f+U*.026f;Vector3 l=mid-side*.034f-U*.014f,r=mid+side*.031f-U*.018f;
                Color32 lo=C(92+i*7,72+i*3,39),hi=C(142+i*6,110+i*3,57);var rib=C(161,134,78);
                s.Tri(heel,l,mid,lo,hi,rib);s.Tri(mid,l,tip,rib,hi,lo);s.Tri(heel,mid,r,lo,rib,hi);s.Tri(mid,tip,r,rib,lo,hi);}
            return s.Finish("curled leaves");
        }
        static Mesh SeedHead()
        {
            var s=new Shape();var top=new Vector3(.04f,.33f,.012f);
            Stem(s,Vector3.zero,top,.009f,.004f,C(70,90,44),C(130,131,69,105));
            for(int i=0;i<6;i++){var d=Axis(i*2.399f);var heel=top-U*(.08f-.015f*i);var mid=heel+d*.048f+U*.028f;
                var side=Vector3.Cross(d,U)*.012f;var tip=mid+d*.019f+U*.026f;
                s.Tri(heel,mid+side,tip,C(100,106,55,80),C(169,147,84,108),C(190,166,103,135));
                s.Tri(heel,tip,mid-side,C(100,106,55,80),C(190,166,103,135),C(157,133,78,108));}
            return s.Finish("seed stalk");
        }
    }
}
