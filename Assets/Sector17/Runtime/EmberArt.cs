using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // One small set of shared meshes. The chips and starbursts use the same
    // faceted silhouette at every resolution of the visor.
    internal sealed class EmberArt
    {
        readonly List<Vector3> v=new List<Vector3>();
        readonly List<Color> c=new List<Color>();
        void Face(Vector3 a,Vector3 b,Vector3 d,Color ca,Color cb,Color cd)
        {
            v.Add(a);v.Add(b);v.Add(d);c.Add(ca);c.Add(cb);c.Add(cd);
        }
        void Flat(Vector3 a,Vector3 b,Vector3 d,Color tone)=>Face(a,b,d,tone,tone,tone);
        static Vector3 Radial(float r,float angle,float z=0)=>new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,z);
        Mesh Seal(string name)
        {
            var mesh=new Mesh{name=name};var triangles=new int[v.Count];
            for(int i=0;i<triangles.Length;i++)triangles[i]=i;
            mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);
            v.Clear();c.Clear();return mesh;
        }
        internal Mesh Flare()
        {
            Color white=new Color(1,.995f,.83f,1),hot=new Color(1,.76f,.24f,.97f);
            Color fire=new Color(1,.33f,.05f,.79f),fade=new Color(1,.20f,.02f,0);
            const int count=22;
            float Arc(int n)=>2*Mathf.PI*n/count;
            Vector3 Tip(int n)=>Radial((n%2==0?.69f:.37f)+.14f*Mathf.Sin(3.43f*(n%count)),Arc(n),.24f);
            for(int i=0;i<count;i++){
                Vector3 a=Radial(.32f,Arc(i)),b=Radial(.32f,Arc(i+1));
                Vector3 p=Tip(i),q=Tip(i+1);
                Face(Vector3.zero,Radial(1.47f,Arc(i)),Radial(1.47f,Arc(i+1)),new Color(1,.51f,.12f,.33f),fade,fade);
                Face(a,p,b,hot,fire,hot);Face(b,p,q,hot,fire,fire);
                Face(Vector3.zero,a,b,white,hot,hot);
                Face(a,b,Vector3.forward*1.86f,white,white,fade);
                if(i%4==0)Face(a,b,Radial(1.23f,Arc(i)+.08f,.75f),white,hot,fade);
                if(i%3==0)Face(Radial(.83f,Arc(i)),Radial(.82f,Arc(i)+.063f),Radial(1.34f,Arc(i),.84f),hot,hot,fade);
            }
            return Seal("Сколотое пламя");
        }
        internal Mesh Scar(int kind)
        {
            var dark=new Color(.038f,.032f,.028f,.98f);
            var chip=kind==1?new Color(.72f,.73f,.70f,.88f):kind==2?
                new Color(.73f,.46f,.23f,.84f):new Color(.62f,.56f,.47f,.74f);
            const int n=13;
            for(int j=0;j<n;j++)
            {
                float a=j*Mathf.PI*2/n,b=(j+1)*Mathf.PI*2/n;
                var h=Radial(.39f+.045f*Mathf.Cos(5*a),a);
                var k=Radial(.39f+.045f*Mathf.Cos(5*b),b);
                var p=Radial(.68f+.15f*Mathf.Sin(a*4),a);
                var q=Radial(.68f+.15f*Mathf.Sin(b*4),b);
                Flat(Vector3.zero,h,k,dark);
                var rim=Color.Lerp(chip,dark,.31f+.3f*Mathf.Sin(3*a));
                Face(h,p,q,dark,rim,rim);Face(q,k,h,rim,dark,dark);
                Face(p,Radial(1.19f,a+.16f),q,rim,Color.clear,rim);
                if(j%3==1){
                    var tip=Radial(1.23f+.45f*Mathf.Sin(a*5),a-.22f);
                    Face(p,Radial(.61f,a+.17f),tip,dark,rim,dark);
                }
            }
            return Seal("Выбоина");
        }
        internal Mesh Casing(bool hull)
        {
            // Profile along local Z. Hollow mouth, rolled rim, blackened primer.
            float r=hull?.203f:.162f;
            var gold=new Color(.94f,.66f,.28f);
            var side=hull?new Color(.71f,.15f,.082f):new Color(.83f,.51f,.16f);
            var soot=new Color(.18f,.12f,.07f);
            float[] z={-.50f,-.5f,-.41f,-.39f,-.29f,.42f,.5f,.5f,.36f,.36f};
            float[] radius={0,1.08f,1.08f,.96f,1,.97f,.92f,.73f,.73f,0};
            Color[] coat={gold,gold,soot,gold,side,side,gold,soot,soot};
            for(int j=0;j<10;j++){
                Vector3 Ring(int k,int i)=>Radial(radius[k]*r,i*.62831853f,z[k]);
                for(int k=0;k<coat.Length;k++){
                    var a=Ring(k,j);var b=Ring(k,j+1);var d=Ring(k+1,j+1);var e=Ring(k+1,j);
                    if(k>0)Flat(a,b,d,coat[k]);if(k<coat.Length-1)Flat(a,d,e,coat[k]);
                }
            }
            return Seal(hull?"Стреляная гильза · картечь":"Патина на латуни");
        }
    }
}
