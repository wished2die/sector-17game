using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // One mesh, one material and one draw per instance. A preview or an inventory
    // photograph shares the geometry without creating an invisible collider.
    internal static class WorkbenchArt
    {
        static Mesh mesh;
        static Material surface;
        internal static GameObject Build(Transform parent)
        {
            if (!mesh) mesh = new Builder().Make();
            if (!surface)
            {
                surface=new Material(IndustrialArt.PortTemplate("Wood")) { name="S17 - salvaged bench finishes" };
                surface.SetFloat("_PortBench",1);surface.SetFloat("_TintByVertex",1);
                surface.enableInstancing=true;
            }
            var go=new GameObject("Верстак I / Сектор 17");
            go.transform.SetParent(parent,false); if(parent) go.layer=parent.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var rr=go.AddComponent<MeshRenderer>(); rr.sharedMaterial=surface;
            rr.shadowCastingMode=ShadowCastingMode.On; rr.receiveShadows=true;
            return go;
        }

        static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        static Color32 C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        sealed class Builder
        {
            readonly List<Vector3> pos=new List<Vector3>(),norm=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>(), finish=new List<Vector2>();
            readonly List<Color32> col=new List<Color32>();
            readonly List<int> tris=new List<int>();
            readonly int[] pine={0x705038,0x806044,0x906949,0x74523A,0x83684D,0x68513C,0x967652,0x776451};
            const int Iron=0x424746, Edge=0x969586, Oxide=0x985032, Olive=0x62694A, Cloth=0x918371, Dark=0x322F2B;
            int seq=0, woodIdx=0;
            int Pine()=>pine[(woodIdx++*3)%pine.Length];
            void Vert(Vector3 v,Vector3 n,Vector2 u,int pigment,int kind) {
                pos.Add(v); norm.Add(n); uv.Add(u); col.Add(C(pigment)); finish.Add(new Vector2(kind,seq));
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 inside,int pigment,int kind,float l,float w) {
                var n=Vector3.Cross(b-a,d-a).normalized; int first=pos.Count;
                bool flip=Vector3.Dot(n,(a+b+c+d)*.25f-inside)<0;
                if(flip)n=-n;
                Vert(a,n,Vector2.zero,pigment,kind); Vert(b,n,new Vector2(l,0),pigment,kind);
                Vert(c,n,new Vector2(l,w),pigment,kind); Vert(d,n,new Vector2(0,w),pigment,kind);
                tris.Add(first);tris.Add(first+(flip?2:1));tris.Add(first+(flip?1:2));
                tris.Add(first);tris.Add(first+(flip?3:2));tris.Add(first+(flip?2:3));
            }
            void Cap(Vector3[] rim,Vector3 center,Vector3 axis,Vector3 b,Vector3 c,int pigment,int kind) {
                int k=pos.Count;Vert(center,axis,Vector2.zero,pigment,kind);
                foreach(var p in rim) Vert(p,axis,new Vector2(Vector3.Dot(p-center,b),Vector3.Dot(p-center,c)),pigment,kind);
                bool flip=Vector3.Dot(Vector3.Cross(rim[0]-center,rim[1]-center),axis)<0;
                for(int i=0;i<rim.Length;i++){int j=(i+1)%rim.Length;tris.Add(k);tris.Add(k+1+(flip?j:i));tris.Add(k+1+(flip?i:j));}
            }
            // Boards have irregular tone, bevelled longitudinal edges, and their own grain direction.
            void Box(Vector3 o, Vector3 s, int pigment,int kind=0,Quaternion? rot=null) {
                Vector3 a=Vector3.right,b=Vector3.up,c=Vector3.forward; float l=s.x,w=s.y,h=s.z;
                if(s.y>=s.x && s.y>s.z){a=Vector3.up;b=Vector3.left;l=s.y;w=s.x;}
                else if(s.z>s.x && s.z>=s.y){a=Vector3.forward;c=Vector3.left;l=s.z;h=s.x;}
                var r=rot??Quaternion.identity; a=r*a;b=r*b;c=r*c; ++seq;
                float W=.5f*w,H=.5f*h,t=Mathf.Min(kind==0?.006f:.004f,Mathf.Min(W,H)*.24f);
                var p=new[]{new Vector2(-W+t,-H),new Vector2(W-t,-H),new Vector2(W,-H+t),new Vector2(W,H-t),new Vector2(W-t,H),new Vector2(-W+t,H),new Vector2(-W,H-t),new Vector2(-W,-H+t)};
                var lo=new Vector3[8];var hi=new Vector3[8];
                for(int i=0;i<8;i++){var cross=b*p[i].x+c*p[i].y;lo[i]=o+cross-a*l*.5f;hi[i]=o+cross+a*l*.5f;}
                for(int i=0;i<8;i++){int j=(i+1)%8;Quad(lo[i],hi[i],hi[j],lo[j],o,pigment,kind,l,(p[j]-p[i]).magnitude);}
                Cap(lo,o-a*l*.5f,-a,b,c,pigment,kind==0?1:kind); Cap(hi,o+a*l*.5f,a,b,c,pigment,kind==0?1:kind);
            }
            void Box(float x,float y,float z,float w,float h,float d,int tint,int kind=0){Box(V(x,y,z),V(w,h,d),tint,kind);}
            void Plank(float x,float y,float z,float w,float h,float d){Box(x,y,z,w,h,d,Pine());}
            void Strut(Vector3 a,Vector3 b,float w,float d,int tint,int kind=0) {
                Box((a+b)*.5f,V(w,(a-b).magnitude,d),tint,kind,Quaternion.FromToRotation(Vector3.up,(b-a).normalized));
            }
            void Rod(Vector3 from,Vector3 to,float radius,int tint,int kind=2,int sides=8,float tip=1) {
                ++seq; var a=(to-from).normalized; var b=Vector3.Cross(a,Mathf.Abs(a.y)>.9f?Vector3.right:Vector3.up).normalized;
                var c=Vector3.Cross(a,b).normalized; var lo=new Vector3[sides];var hi=new Vector3[sides];
                for(int i=0;i<sides;i++){float ang=2*Mathf.PI*i/sides;var v=(b*Mathf.Cos(ang)+c*Mathf.Sin(ang))*radius;lo[i]=from+v;hi[i]=to+v*tip;}
                var o=(from+to)*.5f;for(int i=0;i<sides;i++){int j=(i+1)%sides;Quad(lo[i],hi[i],hi[j],lo[j],o,tint,kind,(to-from).magnitude,radius);}
                Cap(lo,from,-a,b,c,tint,kind);Cap(hi,to,a,b,c,tint,kind);
            }
            void Nail(float x,float y,float z,float s=.009f) {
                Rod(V(x,y,z+.004f),V(x,y,z-.002f),s,Iron,2,6);
            }
            void Frame() {
                foreach(float x in new[]{-.486f,.486f}) {
                    Plank(x,.810f,.225f,.09f,1.62f,.082f);
                    Plank(x,.402f,-.235f,.088f,.804f,.083f);
                    Plank(x,.827f,-.018f,.066f,1.60f,.074f);
                    foreach(float y in new[]{.161f,.752f,1.524f}) Plank(x,y,.019f,.068f,.083f,y>1?.48f:.535f);
                    // Steel shoes at the exposed floor ends and offset dome-head fasteners.
                    foreach(float z in new[]{-.235f,.225f}) Box(x,.039f,z,.093f,.072f,.088f,Iron,2);
                    foreach(float y in new[]{.174f,.709f,.752f}) Nail(x,y,-.28f);
                    // Slatted side-cheeks frame the open cupboard.
                    for(int i=0;i<2;++i)Plank(x,1.189f,.089f+.12f*i,.047f,.735f,.110f);
                    Strut(V(x,.88f,.198f),V(x,1.062f,-.074f),.048f,.047f,Pine());
                }
                Plank(0,.162f,-.238f,1.044f,.087f,.055f);
                Plank(0,.730f,-.235f,1.060f,.125f,.074f);
                Plank(0,.742f,.224f,1.06f,.116f,.055f);
                Plank(0,1.503f,.231f,1.055f,.086f,.056f);
                Strut(V(-.431f,.228f,.237f),V(.424f,.689f,.237f),.064f,.032f,Pine());
                // Slight daylight between decking boards and irregular ends.
                for(int i=0;i<5;i++){
                    Plank(0,.209f,-.224f+.104f*i,1.037f,.043f,.099f);
                    Plank((i%3-1)*.005f,.811f,-.241f+.115f*i,1.094f+(i%2)*.008f,.061f,.109f);
                }
                for(int i=0;i<3;i++)Plank(.004f*(i%2),1.182f,.018f+.085f*i,1.028f,.039f,.081f);
                Plank(0,1.153f,.184f,1.03f,.061f,.059f);
                for(int i=0;i<8;i++) {
                    var q=Quaternion.Euler(0,0,(i%3-1)*.38f);
                    Box(V((i-3.5f)*.139f,1.599f+(i%2)*.004f,-.005f+(i%3-1)*.006f),V(.132f,.052f,.624f-(i%3)*.008f),Pine(),0,q);
                }
                Plank(0,1.551f,-.193f,1.086f,.047f,.065f);
                // Folded iron corner straps, with backs wrapping around the posts.
                foreach(float x in new[]{-.487f,.487f}){
                    foreach(float y in new[]{.727f,1.523f}){
                        float z=y>1?-.056f:-.276f;
                        Box(x,y,z,.082f,.103f,.009f,0x514D43,2);
                        Nail(x-.018f,y+.028f,z-.006f); Nail(x+.018f,y-.028f,z-.006f);
                    }
                }
            }
            void Vise() {
                // A compact rectangular screw-vise casting on the near left corner.
                float x=-.291f;
                Rod(V(x,.842f,-.127f),V(x,.871f,-.127f),.088f,Oxide,3,12);
                Box(x,.887f,-.133f,.117f,.062f,.172f,0x985039,3);
                Box(x,.909f,-.090f,.125f,.087f,.067f,0x8C5139,3);
                Box(x,.948f,-.090f,.156f,.030f,.065f,Edge,2);
                Box(x,.907f,-.191f,.100f,.066f,.040f,0xA25637,3);
                Box(x,.938f,-.193f,.153f,.031f,.039f,0x7F8077,2);
                Rod(V(x,.893f,-.164f),V(x,.893f,-.239f),.020f,Edge);
                Rod(V(x,.893f,-.235f),V(x,.893f,-.271f),.025f,Iron);
                var a=V(x-.047f,.834f,-.259f);var b=V(x+.042f,.945f,-.259f);
                Rod(a,b,.006f,Edge); var u=(b-a).normalized;
                Rod(a-u*.004f,a+u*.008f,.0095f,Iron); Rod(b-u*.008f,b+u*.004f,.0095f,Iron);
                foreach(float dx in new[]{-.065f,.065f}) Rod(V(x+dx,.844f,-.139f),V(x+dx,.855f,-.139f),.009f,Edge,2,6);
            }
            void SuppliesAndTools() {
                // Olive field toolbox. Its raised central handle reads through the open frame.
                float x=.145f,z=.116f;
                Box(x,1.259f,z,.355f,.116f,.150f,0x596546,3);
                Box(x,1.328f,z,.362f,.041f,.160f,0x74805A,3);
                Box(x,1.302f,.034f,.352f,.010f,.008f,Dark,2);
                foreach(float dx in new[]{-.108f,.108f}){
                    Box(x+dx,1.307f,.029f,.024f,.046f,.008f,0xB0A781,2);
                    Box(x+dx,1.339f,z,.024f,.019f,.153f,Olive,3);
                }
                foreach(float dx in new[]{-.051f,.051f})Box(x+dx,1.365f,z,.014f,.043f,.018f,Iron,2);
                Box(x,1.386f,z,.113f,.018f,.022f,0x373D32,5);
                // Tape tin and two faded manuals to the other side.
                Box(V(-.244f,1.219f,.117f),V(.224f,.032f,.133f),0x6E5547,4,Quaternion.Euler(0,5,0));
                Box(V(-.233f,1.243f,.121f),V(.203f,.017f,.124f),0xA69870,4,Quaternion.Euler(0,-5,0));
                Rod(V(-.271f,1.251f,.132f),V(-.271f,1.325f,.132f),.034f,0x918E75,2,12);
                Rod(V(-.271f,1.32f,.132f),V(-.271f,1.328f,.132f),.036f,Iron,2,12);
                // Steel-faced wood mallet, file with turned grip, and stubby ochre pencil.
                var a=V(.096f,.856f,-.182f); var b=V(.246f,.855f,-.052f);
                Rod(a,b,.011f,0x97683E,0,8,.78f);
                Box(b+V(.006f,.009f,0),V(.104f,.040f,.037f),Iron,2,Quaternion.Euler(0,39,0));
                Rod(V(.294f,.854f,-.166f),V(.355f,.854f,-.092f),.011f,0xA87342,0,8,.87f);
                Strut(V(.355f,.855f,-.092f),V(.433f,.855f,.002f),.014f,.007f,Edge,2);
                Rod(V(.023f,.850f,-.217f),V(.094f,.850f,-.19f),.0035f,0xBD8E40,3,6,.86f);
                // Shallow back tray and loose washers.
                Box(.325f,.851f,.156f,.218f,.014f,.125f,0x565B54,2);
                foreach(float dz in new[]{.099f,.213f}) Box(.325f,.869f,dz,.218f,.031f,.010f,Iron,2);
                foreach(float dx in new[]{.221f,.429f}) Box(dx,.869f,.156f,.010f,.031f,.116f,Iron,2);
                for(int i=0;i<3;i++)Rod(V(.270f+i*.049f,.857f,.150f+(i%2)*.015f),V(.270f+i*.049f,.866f,.150f+(i%2)*.015f),.011f,Edge,2,6);
            }
            void Storage() {
                // Lower open repair crate, separated slats and battens.
                float x=-.205f;
                Box(x,.252f,.011f,.428f,.039f,.315f,0x5D4836);
                foreach(float xx in new[]{x-.197f,x+.197f})Box(xx,.341f,.011f,.041f,.197f,.314f,Pine());
                for(int i=0;i<3;i++){
                    Box(x,.268f+i*.056f,-.150f,.421f,.048f,.028f,Pine());
                    Box(x,.268f+i*.056f,.172f,.421f,.048f,.026f,Pine());
                }
                foreach(float xx in new[]{x-.159f,x+.159f}) {
                    Box(xx,.338f,-.171f,.032f,.190f,.017f,0x705D45);
                    Nail(xx,.278f,-.184f,.004f); Nail(xx,.393f,-.184f,.004f);
                }
                // A canvas utility bag with a turned-over flap, webbing and brass buckle.
                Box(.235f,.315f,-.023f,.285f,.161f,.225f,0x83775F,4);
                Box(.235f,.392f,-.018f,.277f,.040f,.211f,Cloth,4);
                Box(V(.235f,.356f,-.141f),V(.243f,.066f,.015f),0x9E9278,4,Quaternion.Euler(-8,0,2));
                foreach(float dx in new[]{-.084f,.084f}){
                    Box(.235f+dx,.325f,-.149f,.022f,.114f,.009f,0x65563F,4);
                    Box(.235f+dx,.340f,-.156f,.031f,.015f,.005f,0xB0A076,2);
                }
                // Canvas patch folded off one side of the crate: a hand-cut original detail.
                var r0=new[]{V(-.334f,.434f,-.184f),V(-.288f,.430f,-.190f),V(-.240f,.426f,-.184f),V(-.191f,.431f,-.189f)};
                var r1=new[]{V(-.333f,.349f,-.199f),V(-.285f,.340f,-.205f),V(-.248f,.350f,-.197f),V(-.194f,.344f,-.200f)};
                var r2=new[]{V(-.327f,.290f,-.202f),V(-.292f,.302f,-.207f),V(-.241f,.293f,-.194f),V(-.197f,.308f,-.200f)};
                for(int i=0;i<3;i++){
                    ++seq;var inwards=V(-.26f,.36f,-.14f);
                    Quad(r0[i],r0[i+1],r1[i+1],r1[i],inwards,i%2==0?0x948977:0x877A66,4,.050f,.090f);
                    Quad(r1[i],r1[i+1],r2[i+1],r2[i],inwards,i%2==0?0x968B77:0x897C68,4,.050f,.05f);
                    Quad(r0[i],r0[i]+V(0,-.004f,.061f),r0[i+1]+V(0,-.004f,.061f),r0[i+1],V(-.26f,.399f,-.16f),0xA4967C,4,.07f,.05f);
                }
                // Numbered plate is readable with no font texture, canvas or extra renderer.
                Box(.344f,.735f,-.276f,.166f,.074f,.009f,0xB2A786,3);
                Nail(.274f,.734f,-.282f,.004f);Nail(.415f,.734f,-.282f,.004f);
                Box(.310f,.749f,-.282f,.036f,.009f,.003f,Dark,5); // Roman tier I
                Box(.310f,.733f,-.282f,.009f,.033f,.003f,Dark,5);
                Box(.310f,.716f,-.282f,.035f,.008f,.003f,Dark,5);
                Box(.352f,.741f,-.282f,.024f,.004f,.003f,Dark,5);
                Box(.367f,.727f,-.282f,.055f,.004f,.003f,Dark,5);
            }
            internal Mesh Make() {
                Frame();Vise();SuppliesAndTools();Storage();
                var m=new Mesh {name="Sector 17 • верстак I"}; if(pos.Count>65535)m.indexFormat=IndexFormat.UInt32;
                m.SetVertices(pos);m.SetNormals(norm);m.SetColors(col);m.SetUVs(0,uv);m.SetUVs(1,finish);m.SetTriangles(tris,0);
                m.RecalculateBounds();m.UploadMeshData(false);return m;
            }
        }
    }
}
