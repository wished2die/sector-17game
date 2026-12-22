using UnityEngine;

namespace Sector17
{
    internal sealed partial class DClassArt
    {
        // Original intake portrait. The sixteen landmarks in each horizontal slice keep
        // the chin, mandibular angles, cheek shelf and eye sockets in the silhouette.
        // Coordinates are shared with the uniform neck and the four existing haircuts.
        struct AdamSlice
        {
            readonly float y, width, front, cheek, back, jawLift;
            internal AdamSlice(float y,float width,float front,float cheek,float back,float jawLift=0)
            { this.y=y;this.width=width;this.front=front;this.cheek=cheek;this.back=back;this.jawLift=jawLift; }
            internal Vector3 At(int i)
            {
                i%=16; int side=i<=8?1:-1; if(i>8)i=16-i;
                float x,z,lift;
                switch(i)
                {
                    case 0:x=0;z=front;lift=0;break;
                    case 1:x=.39f;z=Mathf.Lerp(front,cheek,.22f);lift=0;break;
                    case 2:x=.72f;z=cheek;lift=.16f;break;
                    case 3:x=.94f;z=cheek*.48f;lift=.68f;break;
                    case 4:x=1;z=-.006f;lift=1;break;
                    case 5:x=.91f;z=back*.51f;lift=1;break;
                    case 6:x=.67f;z=back*.79f;lift=.65f;break;
                    case 7:x=.36f;z=back*.955f;lift=.18f;break;
                    default:x=0;z=back;lift=0;break;
                }
                return P(side*x*width,y+lift*jawLift,z);
            }
        }

        static readonly AdamSlice[] AdamCranium={
            new AdamSlice(1.529f,.038f,.082f,.058f,-.020f,.010f),
            new AdamSlice(1.540f,.055f,.104f,.072f,-.041f,.011f),
            new AdamSlice(1.552f,.075f,.109f,.074f,-.057f,.014f),
            new AdamSlice(1.574f,.090f,.099f,.074f,-.070f,.010f),
            new AdamSlice(1.588f,.093f,.092f,.075f,-.077f,.004f),
            new AdamSlice(1.608f,.087f,.097f,.064f,-.086f),
            new AdamSlice(1.626f,.091f,.098f,.076f,-.093f),
            new AdamSlice(1.645f,.098f,.097f,.090f,-.098f),
            new AdamSlice(1.660f,.092f,.091f,.073f,-.101f),
            new AdamSlice(1.673f,.091f,.093f,.073f,-.102f),
            new AdamSlice(1.689f,.094f,.103f,.085f,-.101f),
            new AdamSlice(1.713f,.092f,.094f,.072f,-.096f),
            new AdamSlice(1.735f,.081f,.082f,.063f,-.083f),
            new AdamSlice(1.757f,.065f,.064f,.048f,-.066f),
            new AdamSlice(1.776f,.040f,.041f,.031f,-.043f),
            new AdamSlice(1.786f,.013f,.013f,.010f,-.015f)
        };

        // Fit the existing hairstyles to the broader temporal ridge. The cap remains
        // a separate surface in the same mesh; avoid skin poking through a close crop.
        static Vector3 AdamAtHeight(int column,float y)
        {
            var a=AdamCranium[0].At(column);
            for(int j=1;j<AdamCranium.Length;j++)
            {
                var b=AdamCranium[j].At(column);
                if(y<=b.y)return a+(b-a)*Mathf.Clamp((y-a.y)/(b.y-a.y),0,1);
                a=b;
            }
            return a;
        }
        static Vector3 FitAdamHair(Vector3 p)
        {
            if(p.y>=1.786f)return p;
            float radius=Mathf.Sqrt(p.x*p.x+p.z*p.z);
            if(radius<.00001f)return p;
            float x=p.x/radius,z=p.z/radius;
            var a=AdamAtHeight(0,p.y);
            for(int i=1;i<=16;i++)
            {
                var b=AdamAtHeight(i,p.y);float dx=b.x-a.x,dz=b.z-a.z,det=x*dz-z*dx;
                if(Mathf.Abs(det)>.00001f)
                {
                    float t=(a.x*z-a.z*x)/det, r=(a.x*dz-a.z*dx)/det;
                    if(t>=-.00001f && t<=1.00001f && r>0)
                    {
                        float clearance=.005f*Mathf.Clamp((1.789f-p.y)/.024f,0,1);
                        r=Mathf.Max(radius,r+clearance);return P(x*r,p.y,z*r);
                    }
                }
                a=b;
            }
            return p;
        }

        // One independent normal per facet, without outlining or detached jaw/cheek props.
        sealed partial class Sculpt
        {
            internal void AdamQuad(Color col,Vector3 p,Vector3 q,Vector3 r,Vector3 s)
            { int a=V(p,col),b=V(q,col),c=V(r,col),d=V(s,col);T(a,b,c);T(a,c,d); }
            internal void AdamTri(Color col,Vector3 p,Vector3 q,Vector3 r)
            { T(V(p,col),V(q,col),V(r,col)); }
        }

        static void TrueAdamHead(Sculpt b,Color skin,int hair)
        {
            Color beard=Shade(skin,.84f),crease=Shade(skin,.63f),skinLit=Shade(skin,1.025f);
            Color hairCol=HairPigment(hair),brow=Color.Lerp(hairCol,skin,.14f);
            for(int j=0;j<AdamCranium.Length-1;j++)
            for(int i=0;i<16;i++)
            {
                int lateral=Mathf.Min(i,15-i);
                Color tint=j<=3?Color.Lerp(skin,beard,lateral<=2?.36f:.55f):skin;
                if(j==5 && lateral==2)tint=Shade(skin,.96f);
                if(j==7 && lateral==1)tint=skinLit;
                b.AdamQuad(tint,AdamCranium[j].At(i),AdamCranium[j].At(i+1),
                    AdamCranium[j+1].At(i+1),AdamCranium[j+1].At(i));
            }
            var crown=AdamCranium[AdamCranium.Length-1];
            for(int i=0;i<16;i++)
            {
                b.AdamTri(skin,P(0,1.533f,.024f),AdamCranium[0].At(i+1),AdamCranium[0].At(i));
                b.AdamTri(skin,P(0,1.789f,-.001f),crown.At(i),crown.At(i+1));
            }
            var ivory=Color.Lerp(Hex("#E6DECE"),skin,.20f);var iris=Hex("#647168");var pupil=Hex("#292C29");
            for(int s=-1;s<=1;s+=2)
            {
                var ear=P(s*.093f,1.642f,-.009f);
                b.Ball(ear,P(.014f,.029f,.017f),skin,10,Quaternion.Euler(8,0,-s*12));
                b.Ball(ear+P(s*.007f,0,.011f),P(.006f,.015f,.005f),Shade(skin,.78f),8);

                // Narrow, hooded eyes; the orbit recedes behind a projecting brow shelf.
                Vector3 E(float x,float y,float off=0)=>P(s*(.037f+x),1.668f+y,.091f-.42f*x+off);
                b.Panel(crease,true,E(-.021f,0),E(-.010f,.0062f),E(.007f,.0072f),E(.021f,.003f),E(.008f,-.0048f),E(-.009f,-.004f));
                b.Panel(ivory,true,E(-.018f,.0002f,.0008f),E(-.008f,.0038f,.001f),E(.007f,.0047f,.001f),
                    E(.018f,.0028f,.001f),E(.005f,-.0031f,.001f),E(-.007f,-.0028f,.001f));
                b.Ball(E(0,.0007f,.002f),P(.0042f,.0038f,.0014f),iris,10,Quaternion.Euler(0,s*21,0));
                b.Ball(E(0,.0007f,.0032f),P(.0022f,.0028f,.0011f),pupil,8);
                b.Panel(Shade(skin,.86f),true,E(-.023f,.0095f,.007f),E(-.014f,.015f,.010f),
                    E(.015f,.0198f,.008f),E(.028f,.0132f,.003f),E(.005f,.0128f,.004f));
                b.Panel(brow,true,E(-.022f,.0125f,.011f),E(-.016f,.0205f,.013f),E(.006f,.025f,.012f),
                    E(.018f,.024f,.010f),E(.029f,.017f,.006f),E(.015f,.0192f,.010f),E(-.009f,.0143f,.013f));
                b.Line(Shade(skin,.92f),.0014f,E(-.005f,-.0077f,.0045f),E(.012f,-.0072f,.001f));

            }

            b.Shell(skin,10,R(0,1.621f,.100f,.007f,.006f),R(0,1.626f,.106f,.021f,.012f),
                R(0,1.634f,.112f,.017f,.016f),R(0,1.643f,.108f,.012f,.014f),
                R(0,1.663f,.102f,.009f,.012f),R(0,1.678f,.101f,.010f,.009f),R(0,1.689f,.100f,.009f,.004f));
            for(int s=-1;s<=1;s+=2)
            {
                b.Ball(P(s*.016f,1.627f,.108f),P(.008f,.005f,.009f),skin,9);
                b.Line(crease,.0017f,P(s*.009f,1.625f,.118f),P(s*.018f,1.626f,.116f));
            }

            Color lip=Color.Lerp(skin,Hex("#925B50"),.39f);
            b.Panel(lip,true,P(-.034f,1.598f,.0937f),P(-.014f,1.602f,.0988f),P(-.005f,1.604f,.0998f),
                P(0,1.6025f,.1005f),P(.006f,1.604f,.0998f),P(.016f,1.602f,.0988f),P(.034f,1.599f,.0937f),P(0,1.597f,.101f));
            b.Panel(Color.Lerp(lip,skin,.33f),true,P(-.034f,1.598f,.094f),P(0,1.597f,.1016f),P(.034f,1.599f,.094f),
                P(.017f,1.593f,.0987f),P(0,1.591f,.1004f),P(-.016f,1.5925f,.0987f));
            b.Line(crease,.0016f,P(-.033f,1.598f,.0945f),P(0,1.5972f,.102f));
            b.Line(crease,.0016f,P(0,1.5972f,.102f),P(.033f,1.599f,.0945f));
            b.Line(Shade(skin,.90f),.0017f,P(-.012f,1.580f,.0985f),P(.011f,1.5797f,.099f));
            Hair(b,hair,.096f,hairCol,true);
        }
    }
}
