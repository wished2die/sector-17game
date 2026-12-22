using UnityEngine;

namespace Sector17
{
    internal sealed partial class Shy096Rig
    {
        sealed partial class Sculpt
        {
            static float Bell(float t,float radius)=>Mathf.Exp(-t*t/(radius*radius));

            // Subdivide only once at construction. Cubic tangents keep the curve
            // of the rib cage smooth across the original profile rings.
            static Vector4[] Interpolate(Vector4[] rows,int n){
                var result=new Vector4[(rows.Length-1)*n+1];
                for(int i=0;i<rows.Length-1;i++){
                    var a=rows[Mathf.Max(0,i-1)];var b=rows[i];var c=rows[i+1];var d=rows[Mathf.Min(i+2,rows.Length-1)];
                    for(int j=0;j<n;j++){
                        float t=j/(float)n;
                        result[i*n+j]=b+.5f*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*b-a-3*c+d)));
                    }
                }
                result[result.Length-1]=rows[rows.Length-1];return result;
            }

            // Continuous palate, recessed throat, gum line, lip and outer skin.
            // Weight along the circumference stretches the commissures with the jaw.
            internal void Mouth(int skull,int lower){
                const int n=88;
                float[] width={0,.018f,.029f,.034f,.037f,.041f,.043f,.045f,.048f};
                float[] height={0,.001f,.002f,.003f,.005f,.006f,.007f,.009f,.012f};
                float[] depth={.071f,.080f,.092f,.101f,.108f,.113f,.116f,.119f,.118f};
                Color[] paint={Tone(12,6,10),Tone(23,11,16),Tone(46,19,24),Tone(76,29,30),Tone(111,51,48),
                    Tone(75,35,39),Tone(85,39,42),Tone(118,65,66),Tone(142,95,90)};
                for(int k=0;k<width.Length;k++){
                    int first=pos.Count;
                    for(int j=0;j<n;j++){
                        float a=j*(Mathf.PI*2/n),u=Mathf.Sin(a),v=Mathf.Cos(a);
                        float droop=(.010f*u*u+.002f*u)*Mathf.Clamp01(k*.43f);
                        float x=width[k]*u*(1+.055f*v+.034f*Mathf.Sin(3*a));
                        float y=.080f+height[k]*v-droop;
                        float z=depth[k]-(k==0?0:.006f+.024f*k/8)*u*u;
                        float w=.5f-.5f*v*Mathf.Clamp01(k*.53f);
                        float shade=.99f-.21f*u*u+.05f*Mathf.Sin(21*a+k*.34f);
                        Point(skull,V(x,y,z),paint[k]*shade,lower,w);
                    }
                    if(k>0)Stitch(first,n);
                }
                // One closed surface from the vermilion border to the occiput. A
                // vertex on the cheek follows the skull near the orbit and the
                // mandible near the chin, so there is no separate jaw shell to split.
                const int faceLoops=68;
                for(int i=1;i<=faceLoops;i++){
                    int first=pos.Count;
                    float h=Mathf.Sin(i*Mathf.PI/(2*faceLoops)),edge=1-Ease(.78f,1,h);
                    for(int j=0;j<n;j++){
                        float a=j*(Mathf.PI*2/n),u=Mathf.Sin(a),v=Mathf.Cos(a);
                        float x0=.048f*u*(1+.055f*v+.034f*Mathf.Sin(3*a));
                        float y0=.080f+.012f*v-.010f*u*u-.002f*u;
                        float x=Mathf.Lerp(x0,.108f*u,h);
                        float y=Mathf.Lerp(y0,.160f+.150f*v,h);
                        float side=Mathf.Abs(x),ny=(y-.16f)/.15f;
                        float dome=Mathf.Sqrt(Mathf.Max(0,1-x*x/(.108f*.108f)-ny*ny));
                        float z=.133f*dome-.014f;
                        float orbit=Bell(side-.044f,.030f)*Bell(y-.176f,.019f);
                        float brow=Bell(y-.202f+.08f*side,.010f)*Bell(side-.046f,.044f);
                        float cheek=Bell(y-.123f-.33f*side,.013f)*Bell(side-.068f,.026f);
                        float hollow=Bell(y-.095f,.035f)*Bell(side-.070f,.021f);
                        float bag=Bell(y-.155f-.13f*side,.0048f)*Bell(side-.048f,.029f);
                        float snarl=Bell(side-.028f-(.128f-y)*.57f,.005f)*Bell(y-.106f,.027f);
                        float arch=Bell(y-.124f,.033f)*Bell(side,.027f);
                        float tip=Bell(y-.141f,.012f)*Bell(side,.012f);
                        float wing=Bell(y-.137f,.009f)*Bell(side-.013f,.007f);
                        float nostril=Bell(y-.131f-.10f*side,.0042f)*Bell(side-.010f,.0047f);
                        float root=Bell(y-.165f,.039f)*Bell(side,.012f);
                        float furrow=Bell(y-.222f-.05f*Mathf.Sin(11*x)*x,.0026f)*Bell(x,.056f);
                        float chin=Bell(y-.032f,.037f)*Bell(x,.045f);
                        z+=edge*(.010f*brow+.008f*cheek-.023f*orbit-.017f*hollow-.004f*snarl+
                                 .004f*bag+.008f*arch+.013f*root-.0014f*furrow+.048f*chin+
                                 .020f*tip+.011f*wing-.008f*nostril);
                        z=Mathf.Lerp(.118f-.030f*u*u,z,Ease(0,.35f,h));
                        float w=(.5f-.5f*v)*(1-Ease(.56f,1,h));
                        w*=1-Ease(.103f,.162f,y);
                        float shade=1-edge*(.56f*orbit+.34f*hollow+.20f*snarl+.16f*bag+.10f*furrow-.069f*brow+.80f*nostril);
                        x*=(1-.085f*hollow*edge)*(1-.18f*(1-Ease(.04f,.16f,y)));
                        var tone=Color.Lerp(Tone(131,89,87),boneTone,Ease(0,.19f,h));
                        Point(skull,V(x,y,z),tone*shade,lower,w);
                    }
                    Stitch(first,n);
                }
                for(int i=1;i<=26;i++){
                    int first=pos.Count;
                    float r=Mathf.Cos(i*Mathf.PI/52f),d=Mathf.Sin(i*Mathf.PI/52f);
                    for(int j=0;j<n;j++){
                        float a=j*Mathf.PI*2/n;
                        float y=.160f+.150f*r*Mathf.Cos(a);
                        float taper=1-.18f*(1-Ease(.04f,.16f,y));
                        Point(skull,V(.108f*r*Mathf.Sin(a)*taper,y,-.014f-.132f*d*taper),boneTone);
                    }
                    Stitch(first,n);
                }
                // Root each tooth in the gum ring, so even the back teeth travel with
                // its skin weights rather than poking through a stretched cheek.
                for(int row=-1;row<=1;row+=2)for(int j=-4;j<=4;j++){
                    float u=j*.175f,v=row*Mathf.Sqrt(1-u*u);
                    float w=.5f-.5f*v;
                    float len=.006f+.0017f*Mathf.Cos(j*5.7f)+(Mathf.Abs(j)==3?.003f:0);
                    var enamel=Color.Lerp(Tone(169,158,132),Tone(107,83,70),.94f*u*u);
                    for(int i=0;i<=6;i++){
                        float h=i/6f,dist=h-.5f;
                        float r=.00372f*Mathf.Sqrt(Mathf.Clamp01(1-4*dist*dist));
                        int first=pos.Count;
                        for(int k=0;k<9;k++){
                            float a=k*Mathf.PI*2/9;
                            float x=.038f*u*(1+.055f*v)+r*Mathf.Sin(a);
                            float y=.080f+.0056f*v-.010f*u*u-.002f*u+len*dist;
                            float z=.109f-.019f*u*u+r*Mathf.Cos(a);
                            Point(skull,V(x,y,z),enamel*(.95f-.34f*row*dist),lower,w);
                        }
                        if(i>0)Stitch(first,9);
                    }
                }
            }

            // Digits are swept in the palm's bind space with a weighted bend at
            // the knuckle and another at the first interphalangeal joint.
            internal void Digit(int palm,int first,int second,Vector3[] path,float[] widths){
                const int n=10;
                for(int i=0;i<path.Length;i++){
                    var t=(path[Mathf.Min(path.Length-1,i+1)]-path[Mathf.Max(0,i-1)]).normalized;
                    var x=Vector3.Cross(t,Vector3.forward).normalized;var z=Vector3.Cross(x,t);
                    int start=pos.Count;
                    for(int j=0;j<n;j++){
                        float a=j*2*Mathf.PI/n;
                        // Keep the long knuckles, but pinch the shafts between them rather than shortening the digits.
                        float thickness=(i==1||i==3||i==6)?.86f:.65f;
                        Vector3 p=path[i]+(widths[i]*thickness)*(Mathf.Sin(a)*x+.86f*Mathf.Cos(a)*z);
                        int b=i<2?palm:first,other=i<2?first:second;
                        var local=rest[b].inverse.MultiplyPoint3x4(rest[palm].MultiplyPoint3x4(p));
                        float w=i==0?.04f:i==1?.7f:i==2?.02f:i==3?.48f:1;
                        Point(b,local,i==3||i==6?jointTone:i>6?cold:hide,other,w);
                    }
                    if(i>0)Stitch(start,n);
                }
            }
        }

        static Vector3 FingerRoot(int s,int f)=>f==4?V(-s*.035f,-.062f,0):V(s*Mathf.Lerp(-.035f,.039f,f/3f),-.137f+f*.008f/3,.010f);
        static Vector3 FingerHinge(int s,int f)=>FingerRoot(s,f)+(f==4?V(-s*.037f,-.040f,.016f):
            V(s*(f/3f-.43f)*.018f,-FingerLength(f)*.44f,.010f));
        void Fingers(Sculpt g,int i,int s,int p){
            for(int f=0;f<5;f++){
                int a=knuckle[i,f],b=curlJoint[i,f];float q=f/3f;
                Vector3 p0=FingerRoot(s,f),p1=FingerHinge(s,f);
                Vector3 p2=p1+(f==4?V(-s*.024f,-.039f,.022f):V(s*(q-.44f)*.017f,-FingerLength(f)*.33f,.017f));
                Vector3 p3=p2+(f==4?V(s*.003f,-.034f,.020f):V(s*(q-.42f)*.010f,-FingerLength(f)*.24f,.024f));
                float a0=f==4?1.26f:1;
                g.Digit(p,a,b,new[]{p0-(p1-p0)*.26f,p0,Vector3.Lerp(p0,p1,.67f),p1,
                    Vector3.Lerp(p1,p2,.28f),Vector3.Lerp(p1,p2,.77f),p2,p3,p3+(p3-p2).normalized*.006f},
                    new[]{.009f,.0128f*a0,.0096f*a0,.0114f*a0,.0098f,.008f,.0094f,.0066f,.001f});
                g.Oval(b,p3-p1+V(0,.006f,-.006f),V(.0055f,.013f,.0029f),nail,10,6,Quaternion.Euler(-28,0,s*(q-.5f)*9));
                g.Oval(a,V(0,.004f,-.016f),V(.009f,.013f,.006f),jointTone,10,7);
                if(f<4)g.Tube(p,new[]{V(p0.x*.38f,-.018f,-.019f),V(p0.x*.79f,-.075f,-.021f),p0-V(0,0,.022f)},
                    new[]{.001f,.003f,.002f},ridge,7);
            }
        }

        void FaceSculpt(Sculpt g){
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;
                var angle=Quaternion.Euler(0,s*21,-s*5);
                g.Oval(head,V(s*.044f,.176f,.088f),V(.029f,.015f,.007f),Tone(58,46,53),24,12,angle);
                int eyeBone=eyelid[i];
                g.Oval(eyeBone,V(0,0,-.001f),V(.016f,.0072f,.007f),Tone(186,197,194),24,10,angle);
                g.Oval(eyeBone,V(0,0,.006f),V(.005f,.005f,.0021f),Tone(168,176,168),18,8,angle);
                g.Oval(eyeBone,V(-.002f,.002f,.0083f),V(.0019f,.0016f,.001f),Color.white,9,6);
                for(int k=-1;k<=1;k+=2){
                    Vector3[] path=new Vector3[11];float[] radii=new float[11];
                    for(int j=0;j<=10;j++){
                        float u=j*.2f-1,span=Mathf.Sqrt(Mathf.Max(0,1-u*u));
                        path[j]=angle*V(.020f*u*s,.0074f*k*span,.005f*span);
                        radii[j]=.0014f+.0017f*span;
                    }
                    g.Tube(eyeBone,path,radii,k==1?Tone(119,103,100):Tone(135,104,101),8);
                }
                g.Oval(head,V(s*.101f,.151f,-.019f),V(.014f,.032f,.018f),jointTone,16,10,Quaternion.Euler(-17,0,s*5));
                g.Oval(head,V(s*.111f,.153f,-.014f),V(.005f,.017f,.011f),sunken,12,8);
                g.Tube(head,new[]{V(s*.109f,.131f,-.017f),V(s*.115f,.158f,-.026f),V(s*.109f,.174f,-.017f),V(s*.106f,.167f,-.007f)},
                    new[]{.002f,.004f,.005f,.001f},ridge);
            }
            g.Mouth(head,jaw);
        }
    }
}
