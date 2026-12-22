using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // One original, vertex-painted portrait mesh: no imported characters, atlas or gameplay colliders.
    // The preview and inventory can destroy/rebuild it without leaking native mesh allocations.
    internal sealed partial class DClassArt : MonoBehaviour
    {
        internal const int TrueAdamFace=3, FaceCount=TrueAdamFace+1, SkinCount=5, HairCount=4;
        static readonly string[] Tones={"#EDBA95","#D4A17A","#B78361","#935F45","#694634"};
        internal static string SkinHex(int skin) => Tones[Mathf.Clamp(skin,0,SkinCount-1)];
        Mesh owned;
        void OnDestroy() { if(owned!=null) Destroy(owned); }

        internal static GameObject Build(IndustrialArt a,Transform parent,int face,int skin,int hair)
        {
            face=Mathf.Clamp(face,0,FaceCount-1); skin=Mathf.Clamp(skin,0,SkinCount-1); hair=Mathf.Clamp(hair,0,HairCount-1);
            var go=IndustrialArt.Group(parent,"Sector 17 | Class D",Vector3.zero).gameObject;
            var model=go.AddComponent<DClassArt>(); var b=new Sculpt();
            var pigment=Hex(SkinHex(skin)); Body(b,pigment); Head(b,pigment,face,hair);
            model.owned=b.Make(); if(face==TrueAdamFace) model.owned.name="D-17 | True Adam";
            go.AddComponent<MeshFilter>().sharedMesh=model.owned;
            var dye=a.Paint("#FFFFFE",.10f,0,Stock.Canvas); dye.SetFloat("_TintByVertex",1);
            go.AddComponent<MeshRenderer>().sharedMaterial=dye;
            return go;
        }

        static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex,out var c); return c; }
        static Color Shade(Color c,float k) => new Color(c.r*k,c.g*k,c.b*k,1);
        static Vector3 P(float x,float y,float z) => new Vector3(x,y,z);
        struct Section
        {
            internal Vector3 c; internal float w,d;
            internal Section(float x,float y,float z,float w,float d) { c=P(x,y,z);this.w=w;this.d=d; }
        }
        static Section R(float x,float y,float z,float w,float d) => new Section(x,y,z,w,d);

        sealed partial class Sculpt
        {
            readonly List<Vector3> v=new List<Vector3>(4200);
            readonly List<Color32> colors=new List<Color32>(4200);
            readonly List<int> ix=new List<int>(12500);
            int V(Vector3 p,Color c){ v.Add(p);colors.Add(c);return v.Count-1; }
            void T(int a,int b,int c){ix.Add(a);ix.Add(b);ix.Add(c);}
            internal void Shell(Color col,int sides,params Section[] rows)
            {
                int k=v.Count;
                for(int j=0;j<rows.Length;j++)
                {
                    var r=rows[j];
                    for(int i=0;i<sides;i++)
                    {
                        float t=2*Mathf.PI*i/sides;
                        V(r.c+P(Mathf.Sin(t)*r.w,0,Mathf.Cos(t)*r.d),col);
                        if(j==0) continue;
                        int lo=k+(j-1)*sides+i, ln=k+(j-1)*sides+(i+1)%sides;
                        T(lo,ln,lo+sides);T(ln,ln+sides,lo+sides);
                    }
                }
                int top=k+(rows.Length-1)*sides, bottomCenter=V(rows[0].c,col),cap=V(rows[rows.Length-1].c,col);
                for(int i=0;i<sides;i++){int n=(i+1)%sides;T(bottomCenter,k+n,k+i);T(cap,top+i,top+n);}
            }
            internal void Ball(Vector3 ctr,Vector3 radii,Color col,int sides=12,Quaternion tilt=default(Quaternion))
            {
                if(tilt.w==0 && tilt.x==0 && tilt.y==0 && tilt.z==0) tilt=Quaternion.identity;
                int start=v.Count; var pole=V(ctr+tilt*P(0,-radii.y,0),col);
                const int rings=7;
                for(int j=1;j<rings;j++)
                {
                    float p=-Mathf.PI*.5f+Mathf.PI*j/rings, lat=Mathf.Cos(p);
                    for(int i=0;i<sides;i++)
                    {
                        float t=i*2*Mathf.PI/sides;
                        V(ctr+tilt*P(lat*Mathf.Sin(t)*radii.x,Mathf.Sin(p)*radii.y,lat*Mathf.Cos(t)*radii.z),col);
                    }
                }
                int cap=V(ctr+tilt*P(0,radii.y,0),col);
                for(int i=0;i<sides;i++)
                {
                    int n=(i+1)%sides,lo=start+1+i,ln=start+1+n;
                    T(pole,ln,lo);
                    for(int j=0;j<rings-2;j++,lo+=sides,ln+=sides){T(lo,ln,lo+sides);T(ln,ln+sides,lo+sides);}
                    T(cap,lo,ln);
                }
            }

            // Front- or back-facing applique. Explicit winding also handles mirrored garment details.
            internal void Panel(Color col,bool front,params Vector3[] p)
            {
                int s=v.Count;for(int i=0;i<p.Length;i++)V(p[i],col);
                for(int i=1;i<p.Length-1;i++)
                {
                    bool toward=Vector3.Cross(p[i]-p[0],p[i+1]-p[0]).z>=0;
                    if(toward==front) T(s,s+i,s+i+1); else T(s,s+i+1,s+i);
                }
            }
            internal void Line(Color col,float w,Vector3 a,Vector3 b,bool front=true)
            {
                Vector3 n=new Vector3(a.y-b.y,b.x-a.x,0).normalized*(w*.5f);
                Panel(col,front,a-n,b-n,b+n,a+n);
            }
            internal void Scalp(int style,float width,Color pigment,bool adam=false)
            {
                const int sides=32, rings=7;int start=v.Count;
                for(int ring=0;ring<rings;ring++)
                {
                    float f=ring/(float)rings;
                    for(int i=0;i<sides;i++)
                    {
                        float a=i*2*Mathf.PI/sides,s=Mathf.Sin(a),c=Mathf.Cos(a);
                        float hairline=1.651f+.065f*c;
                        // Recede above the ears, leave temples and nape distinctly shorter.
                        hairline+=.025f*Mathf.Pow(Mathf.Abs(s),5);
                        if(style==2)hairline+=.016f*s*Mathf.Max(0,c);
                        if(style==3)hairline-=.012f*Mathf.Max(0,c);
                        float top=style==3?1.813f:style==2?1.809f:1.792f;
                        float ang=Mathf.Lerp(Mathf.Asin(Mathf.Clamp((hairline-1.652f)/(top-1.652f),-.93f,.96f)),Mathf.PI*.5f,f);
                        float rad=Mathf.Cos(ang);float frill=style==3?1+.030f*Mathf.Sin(7*a+.5f)*rad:1;
                        float drift=style==2?-.021f*f:0;
                        Vector3 point=P(drift+s*(width+.0045f)*rad*frill,1.652f+(top-1.652f)*Mathf.Sin(ang),.001f+c*.107f*rad*frill);
                        V(adam?FitAdamHair(point):point,(ring==0 && style==1)?Shade(pigment,1.31f):pigment);
                        if(ring>0){int lo=start+(ring-1)*sides+i,ln=start+(ring-1)*sides+(i+1)%sides;T(lo,ln,lo+sides);T(ln,ln+sides,lo+sides);}
                    }
                }
                int topI=V(P(style==2?-.021f:0,style==3?1.813f:style==2?1.809f:1.792f,.001f),pigment);
                int last=start+(rings-1)*sides;for(int i=0;i<sides;i++)T(topI,last+i,last+(i+1)%sides);
            }
            internal Mesh Make()
            {
                var m=new Mesh {name="D-17 | original intake uniform"};m.SetVertices(v);m.SetColors(colors);
                m.SetTriangles(ix,0);m.RecalculateNormals();m.RecalculateBounds(); return m;
            }
        }

        static void Body(Sculpt b,Color skin)
        {
            var orange=Hex("#B84E25");var cuffs=Hex("#A84B25");var stitch=Hex("#E88E54");
            var stitching=Hex("#7C3A26");var canvas=Hex("#D76834");var shirt=Hex("#4E5551");var patch=Hex("#E5D4A8");
            var rubber=Hex("#252B2B");var brass=Hex("#AC9875");var leather=Hex("#404140");
            b.Shell(orange,18,R(0,.795f,-.015f,.132f,.090f),R(0,.863f,-.013f,.156f,.117f),
                R(0,.947f,-.010f,.157f,.118f),R(0,1.027f,-.003f,.145f,.111f),
                R(0,1.145f,.002f,.151f,.108f),R(0,1.258f,.002f,.173f,.116f),
                R(0,1.349f,-.002f,.188f,.120f),R(0,1.410f,-.013f,.193f,.100f),
                R(0,1.447f,-.013f,.155f,.083f),R(0,1.470f,-.008f,.070f,.060f));
            b.Shell(cuffs,18,R(0,.984f,-.004f,.148f,.115f),R(0,.995f,-.004f,.151f,.117f),
                R(0,1.020f,-.003f,.148f,.114f),R(0,1.028f,-.003f,.146f,.112f));
            b.Shell(rubber,20,R(0,.975f,-.004f,.154f,.121f),R(0,1.015f,-.004f,.155f,.118f));
            b.Panel(brass,true,P(-.034f,.976f,.12f),P(.034f,.976f,.12f),P(.034f,1.015f,.12f),P(-.034f,1.015f,.12f));
            b.Line(leather,.019f,P(-.024f,.996f,.121f),P(.024f,.996f,.121f));
            b.Shell(skin,14,R(0,1.408f,-.012f,.070f,.065f),R(0,1.467f,-.008f,.062f,.059f),
                R(0,1.533f,-.003f,.048f,.050f),R(0,1.555f,0,.053f,.050f));
            b.Panel(shirt,true,P(-.090f,1.438f,.062f),P(0,1.296f,.122f),P(.091f,1.438f,.062f),
                P(.044f,1.459f,.053f),P(0,1.453f,.058f),P(-.045f,1.459f,.053f));
            for(int s=-1;s<=1;s+=2)
            {
                float lean=s<0?.009f:-.005f, stride=s<0?.012f:-.017f;
                Section L(float y,float x,float z,float rx,float rz)=>R(s*x,y,z+stride,rx,rz);
                // The pant has a seat, inseam, articulated knee and a gathered break over the boot.
                b.Shell(orange,14,L(.142f,.123f,-.003f,.053f,.056f),L(.191f,.122f,-.011f,.069f,.073f),
                    L(.215f,.122f,-.010f,.064f,.067f),L(.245f,.120f,-.015f,.068f,.070f),
                    L(.332f,.115f,-.019f,.072f,.071f),L(.426f,.112f,-.002f,.066f,.071f),
                    L(.471f,.112f,.003f,.072f,.076f),L(.508f,.107f,.010f,.074f,.082f),
                    L(.611f,.101f,-.008f,.081f,.093f),L(.746f,.087f,-.018f,.089f,.104f),
                    L(.846f,.079f,-.020f,.089f,.109f),L(.917f,.077f,-.021f,.078f,.096f));
                b.Shell(rubber,16,L(.009f,.124f,.033f,.066f,.125f),L(.021f,.124f,.034f,.071f,.131f),L(.048f,.124f,.033f,.071f,.130f));
                b.Shell(leather,16,L(.043f,.124f,.033f,.069f,.126f),L(.066f,.124f,.030f,.069f,.125f),
                    L(.082f,.124f,.024f,.065f,.116f),L(.100f,.123f,.003f,.063f,.090f),
                    L(.132f,.123f,-.012f,.061f,.080f),L(.187f,.122f,-.013f,.058f,.070f));
                for(int k=0;k<3;k++){
                    float y=.105f+k*.017f,z=.087f-k*.011f+stride;
                    b.Line(brass,.0042f,P(s*.123f-.030f,y,z),P(s*.123f+.027f,y+.005f,z));
                }
                b.Shell(stitching,16,L(.403f,.113f,-.008f,.075f,.083f),L(.466f,.112f,.003f,.076f,.082f),L(.533f,.106f,.009f,.077f,.086f));
                b.Ball(P(s*.11f,.475f,.07f+stride),P(.056f,.083f,.028f),leather,12);
                b.Ball(P(s*.11f,.477f,.082f+stride),P(.045f,.061f,.023f),rubber,12);
                b.Line(canvas,.022f,P(s*.088f,.967f,.1f),P(s*.089f,1.022f,.1f));
                b.Ball(P(s*.089f,1.01f,.103f),Vector3.one*.005f,brass,8);
                float px=s*.119f;
                b.Panel(cuffs,true,P(px-.050f,.742f,.071f+stride),P(px+.043f,.739f,.071f+stride),
                    P(px+.040f,.627f,.073f+stride),P(px+.009f,.611f,.086f+stride),P(px-.043f,.625f,.078f+stride));
                b.Panel(canvas,true,P(px-.052f,.741f,.075f+stride),P(px+.045f,.742f,.075f+stride),
                    P(px+.040f,.712f,.084f+stride),P(px,.699f,.089f+stride),P(px-.048f,.713f,.083f+stride));
                b.Line(stitch,.0028f,P(px-.043f,.712f,.086f+stride),P(px,.701f,.090f+stride));
                b.Line(stitching,.0030f,P(s*.074f,.490f,.088f+stride),P(s*.143f,.475f,.075f+stride));
                b.Line(stitch,.0030f,P(s*.083f,.223f,.060f+stride),P(s*.146f,.215f,.058f+stride));
                b.Line(stitching,.0045f,P(s*.117f,.959f,.076f),P(s*.087f,.897f,.090f));
                b.Line(stitch,.0033f,P(s*.123f,.961f,.075f),P(s*.091f,.897f,.089f));

                Section A(float y,float x,float z,float rx,float rz)=>R(s*(x+lean),y,z,rx,rz);
                b.Shell(canvas,14,A(.997f,.255f,.020f,.041f,.047f),A(1.035f,.255f,.017f,.050f,.052f),
                    A(1.097f,.253f,.007f,.056f,.062f),A(1.151f,.246f,-.006f,.049f,.059f),
                    A(1.180f,.239f,-.022f,.055f,.065f),A(1.221f,.231f,-.019f,.060f,.071f),
                    A(1.306f,.211f,-.014f,.067f,.075f),A(1.373f,.186f,-.017f,.070f,.081f),
                    A(1.415f,.178f,-.019f,.055f,.065f),A(1.430f,.165f,-.017f,.032f,.048f));
                b.Shell(stitching,14,A(1.259f,.223f,-.017f,.068f,.078f),A(1.294f,.215f,-.014f,.071f,.08f));
                b.Shell(brass,14,A(1.27f,.221f,-.016f,.071f,.080f),A(1.283f,.217f,-.015f,.072f,.081f));
                b.Shell(cuffs,14,A(.983f,.255f,.024f,.044f,.047f),A(.992f,.255f,.023f,.047f,.051f),
                    A(1.024f,.255f,.018f,.051f,.054f),A(1.029f,.255f,.018f,.048f,.051f));
                b.Shell(skin,12,A(.845f,.252f,.063f,.025f,.021f),A(.869f,.259f,.054f,.033f,.026f),
                    A(.913f,.260f,.048f,.034f,.034f),A(.950f,.255f,.037f,.024f,.029f),A(1.007f,.255f,.020f,.031f,.033f));
                for(int k=0;k<4;k++){
                    float x=s*(.242f+lean+k*.012f),y=.848f+Mathf.Abs(1.2f-k)*.004f;
                    b.Ball(P(x,y,.067f-.003f*k),P(.0085f,.033f-.003f*k,.013f),skin,8,Quaternion.Euler(13,0,s*-7));
                }
                b.Ball(P(s*(.231f+lean),.891f,.074f),P(.013f,.038f,.015f),skin,9,Quaternion.Euler(-13,0,-s*18));

                b.Panel(cuffs,true,P(s*.059f,1.458f,.043f),P(s*.118f,1.426f,.061f),
                    P(s*.074f,1.372f,.104f),P(s*.022f,1.329f,.123f));
                b.Line(stitch,.0033f,P(s*.111f,1.424f,.064f),P(s*.076f,1.377f,.105f));
            }
            // Zipper follows the chest curvature rather than floating in a single plane.
            Vector3[] zip={P(0,.849f,.109f),P(0,.950f,.111f),P(0,1.022f,.115f),
                P(0,1.145f,.113f),P(0,1.258f,.121f),P(0,1.303f,.124f)};
            for(int i=1;i<zip.Length;i++)b.Line(stitching,.007f,zip[i-1],zip[i]);
            b.Line(brass,.0043f,P(.003f,1.280f,.126f),P(.007f,1.301f,.126f));
            // Intake label on chest; mesh-drawn letters remain legible without font atlases.
            b.Panel(shirt,true,P(-.144f,1.315f,.084f),P(-.050f,1.317f,.119f),
                P(-.050f,1.352f,.119f),P(-.143f,1.350f,.084f));
            Mark(b,"D-17",P(-.054f,1.321f,.122f),.021f,patch,true);
            b.Panel(cuffs,true,P(.044f,1.327f,.12f),P(.133f,1.327f,.089f),P(.13f,1.233f,.091f),P(.081f,1.22f,.111f),P(.044f,1.233f,.12f));
            b.Line(canvas,.029f,P(.045f,1.316f,.123f),P(.135f,1.316f,.092f));
            b.Ball(P(.088f,1.308f,.11f),Vector3.one*.007f,brass,8);
            b.Line(stitching,.005f,P(.050f,1.345f,.117f),P(.137f,1.342f,.085f));
            b.Line(stitch,.003f,P(.051f,1.338f,.117f),P(.137f,1.335f,.086f));
            b.Panel(shirt,false,P(-.108f,1.271f,-.108f),P(.108f,1.271f,-.108f),P(.108f,1.345f,-.124f),P(-.108f,1.345f,-.124f));
            Mark(b,"D-17",P(-.075f,1.284f,-.128f),.042f,patch,false);
        }

        static void Mark(Sculpt b,string text,Vector3 p,float h,Color c,bool front)
        {
            float dir=front?-1:1;
            foreach(char ch in text)
            {
                int[,] rows = ch=='D'?new int[,]{{0,0,0,6},{0,6,3,6},{3,6,4,5},{4,5,4,1},{4,1,3,0},{3,0,0,0}}:
                    ch=='-'?new int[,]{{0,3,3,3}}:ch=='1'?new int[,]{{0,5,2,6},{2,6,2,0},{0,0,4,0}}:
                    new int[,]{{0,6,4,6},{4,6,1,0}};
                Vector3 Q(int x,int y) {float dx=dir*x*h/6;return p+P(dx,y*h/6,front?dx*.36f:0);}
                for(int i=0;i<rows.GetLength(0);i++)b.Line(c,h*.115f,Q(rows[i,0],rows[i,1]),Q(rows[i,2],rows[i,3]),front);
                p+=P(dir*h*.91f,0,front?dir*h*.91f*.36f:0);
            }
        }

        static void Head(Sculpt b,Color skin,int face,int hair)
        {
            if(face==TrueAdamFace){TrueAdamHead(b,skin,hair);return;}
            float jaw=face==0?.066f:face==1?.079f:.058f;
            float w=face==0?.087f:face==1?.095f:.084f;
            float chin=face==2?1.531f:1.541f;
            float eyeY=face==1?1.664f:1.670f;
            Color lip=Color.Lerp(skin,Hex("#904C46"),.42f), crease=Shade(skin,.67f);
            Color hairCol=HairPigment(hair);
            Color brow=Color.Lerp(hairCol,skin,.18f);
            b.Shell(skin,24,R(0,chin,.037f,.031f,.037f),R(0,chin+.008f,.026f,.046f,.054f),
                R(0,1.566f,.008f,jaw*.87f,.075f),R(0,1.592f,.002f,jaw*1.04f,.084f),
                R(0,1.621f,-.001f,w*.96f,.089f),R(0,1.640f,.002f,w*1.01f,.095f),
                R(0,1.657f,-.001f,w,.091f),R(0,1.672f,-.001f,w*.99f,.090f),
                R(0,1.691f,.001f,w*1.01f,.098f),R(0,1.717f,-.001f,w,.095f),
                R(0,1.743f,-.002f,w*.91f,.085f),R(0,1.765f,-.002f,w*.71f,.069f),
                R(0,1.783f,-.002f,w*.40f,.035f),R(0,1.788f,-.002f,.011f,.010f));
            var sclera=Color.Lerp(Hex("#E6D8C3"),skin,.19f);var iris=face==0?Hex("#584631"):face==1?Hex("#4E6057"):Hex("#625745");
            for(int s=-1;s<=1;s+=2)
            {
                var ear=P(s*(w+.001f),1.645f,-.006f);
                b.Ball(ear,P(.015f,.031f,.017f),skin,12,Quaternion.Euler(7,0,-s*11));
                b.Ball(ear+P(s*.007f,0,.011f),P(.006f,.018f,.007f),Shade(skin,.76f),10);
                // Face surface angles away at the temples; draw eye shapes along this tangent.
                float eye=face==1?.034f:.035f;float ex=s*eye;
                Vector3 E(float x,float y,float off=0)=>P(ex+s*x,eyeY+y,.087f-.465f*x+off);
                b.Panel(crease,true,E(-.018f,0),E(-.004f,.0075f),E(.009f,.0064f),E(.020f,.002f),
                    E(.007f,-.0048f),E(-.003f,-.0052f));
                b.Panel(sclera,true,E(-.017f,-.0002f,.0009f),E(-.005f,.0047f,.0012f),E(.006f,.0046f,.0011f),
                    E(.016f,.0011f,.0011f),E(.004f,-.0041f,.001f),E(-.005f,-.0041f,.001f));
                b.Ball(E(0,.0001f,.0017f),P(.0047f,.0047f,.0021f),iris,12,Quaternion.Euler(0,s*21,0));
                b.Ball(E(-.0001f,.0001f,.0033f),P(.0022f,.0030f,.0014f),Hex("#272725"),9);
                b.Ball(E(-s*.0009f,.0016f,.0045f),P(.0009f,.0009f,.0005f),sclera,8);
                b.Panel(brow,true,E(-.020f,.0145f,.0079f),E(-.014f,.0199f,.0081f),E(.004f,.0215f,.0070f),
                    E(.020f,.0166f,.0057f),E(.021f,.0142f,.0052f),E(.007f,.0161f,.0068f),E(-.014f,.0147f,.0081f));
                b.Line(Shade(skin,.88f),.0014f,E(-.008f,-.008f,.0041f),E(.013f,-.007f,.0008f));
            }
            float noseW=face==1?.023f:face==2?.017f:.019f,tip=face==2?.122f:face==1?.119f:.116f;
            b.Shell(skin,12,R(0,1.622f,.098f,.007f,.006f),R(0,1.627f,.100f,noseW,.013f),
                R(0,1.634f,tip-.010f,noseW*.78f,.012f),R(0,1.642f,.102f,.011f,.013f),
                R(0,1.660f,.096f,.008f,.012f),R(0,1.677f,.094f,.0085f,.008f),R(0,1.685f,.093f,.006f,.003f));
            for(int s=-1;s<=1;s+=2)
            {
                b.Ball(P(s*noseW*.69f,1.629f,.102f),P(.007f,.0054f,.0085f),skin,10);
                b.Line(crease,.0018f,P(s*.009f,1.627f,.112f),P(s*.016f,1.6275f,.109f));
            }
            float m=face==1?.031f:face==2?.025f:.028f, y=face==2?1.591f:1.599f;
            b.Panel(lip,true,P(-m,y,.084f),P(-m*.36f,y+.0052f,.0905f),P(0,y+.0040f,.092f),
                P(m*.36f,y+.0052f,.0905f),P(m,y,.084f),P(0,y-.0014f,.092f));
            b.Panel(Color.Lerp(lip,skin,.30f),true,P(-m*.95f,y-.0004f,.0846f),P(0,y-.0008f,.093f),
                P(m*.95f,y-.0004f,.0846f),P(m*.41f,y-.0053f,.0913f),P(0,y-.0061f,.092f),P(-m*.41f,y-.0053f,.0913f));
            b.Line(crease,.0015f,P(-m*.96f,y,.085f),P(0,y-.0004f,.094f));
            b.Line(crease,.0015f,P(0,y-.0004f,.094f),P(m*.96f,y,.085f));
            Hair(b,hair,w,hairCol);
        }
        static Color HairPigment(int hair)=>hair==1?Hex("#3D352E"):hair==2?Hex("#523A31"):hair==3?Hex("#302B29"):Hex("#544335");
        static void Hair(Sculpt b,int hair,float w,Color hairCol,bool adam=false)
        {
            if(hair==0) return; // Genuinely shaved, leaving an uninterrupted skull silhouette.
            b.Scalp(hair,w,hairCol,adam);
            if(hair==1) return; // Short, even crop with a contoured hairline.
            if(hair==2)
            {
                // Three overlapping, directional locks over the forehead; a visible off-centre part.
                for(int i=0;i<3;i++)
                    b.Ball(P(-.032f+i*.023f,1.746f+i*.008f,.061f-i*.002f),
                        P(.042f,.020f,.025f),Shade(hairCol,1.03f+i*.06f),12,Quaternion.Euler(10,8,-23));
                b.Line(Shade(hairCol,1.6f),.0025f,P(.037f,1.743f,.075f),P(.044f,1.765f,.061f));
            }
            else
            {
                // Close curls grow on the cranial dome, not around the face like a helmet.
                for(int r=0;r<3;r++) {
                    int count=14-4*r;
                    for(int j=0;j<count;j++){
                        float a=(j+.37f*r)*2*Mathf.PI/count,c=Mathf.Cos(a),s=Mathf.Sin(a);
                        float lat=.54f+.36f*r+.11f*c,rad=Mathf.Cos(lat);
                        b.Ball(P(s*w*rad,1.665f+.130f*Mathf.Sin(lat),.001f+c*.105f*rad),
                            P(.022f-.002f*r,.017f,.020f),Shade(hairCol,1+.075f*((j+r)%3)),9);
                    }
                }
            }
        }
    }
}
