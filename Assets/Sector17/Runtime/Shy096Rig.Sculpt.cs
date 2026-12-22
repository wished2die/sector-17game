using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class Shy096Rig
    {
        // Surface of revolution profiles, asymmetrical oval lobes and swept anatomical ridges.
        // Geometry is built once in the bind pose, then GPU deformed by bones (including mouth web).
        sealed class Sculpt
        {
            readonly Shy096Rig rig;
            readonly List<Vector3> pos=new List<Vector3>(17000);
            readonly List<Color32> colors=new List<Color32>(17000);
            readonly List<BoneWeight> weights=new List<BoneWeight>(17000);
            readonly List<int> indices=new List<int>(70000);
            readonly Matrix4x4[] rest;
            internal Sculpt(Shy096Rig rig){
                this.rig=rig;rest=new Matrix4x4[rig.joints.Count];
                for(int i=0;i<rest.Length;i++)rest[i]=rig.transform.worldToLocalMatrix*rig.joints[i].localToWorldMatrix;
            }
            int Point(int b,Vector3 p,Color col,int b2=-1,float w=0f){
                if(b==rig.shoulder[0] || b==rig.shoulder[1])p.y*=UpperArm/.522f;
                else if(b==rig.elbow[0] || b==rig.elbow[1])p.y*=Forearm/.538f;
                Color c=col*(.98f+.035f*Mathf.PerlinNoise(p.x*24+p.z*31+b,p.y*32+b*.89f));c.a=1;
                pos.Add(rest[b].MultiplyPoint3x4(p));colors.Add(c);
                weights.Add(new BoneWeight{boneIndex0=b,weight0=1f-w,boneIndex1=b2<0?b:b2,weight1=w});
                return pos.Count-1;
            }
            void Quad(int a,int b,int c,int d){indices.Add(a);indices.Add(b);indices.Add(c);indices.Add(b);indices.Add(d);indices.Add(c);}
            void Stitch(int ring,int count){
                for(int i=0;i<count;i++){int j=(i+1)%count;Quad(ring-count+i,ring-count+j,ring+i,ring+j);}
            }
            // rows=(height, halfwidth, depth, forward offset), ordered bottom to top.
            internal void Profile(int b,Vector4[] rows,Color color,int n=24,int style=0){
                for(int i=0;i<rows.Length;i++){
                    var row=rows[i];int first=pos.Count;
                    for(int j=0;j<n;j++){
                        float a=j*(Mathf.PI*2/n),si=Mathf.Sin(a),co=Mathf.Cos(a),x=row.y*si,z=row.z*co;
                        float shade=1;
                        if(style==1){
                            // Corrugation flows around the ribs; shallow sunken channel along the sternum.
                            float across=Mathf.Abs(si),front=Mathf.Max(0,co);
                            float band=Mathf.Clamp01((row.x-.15f)*9)*Mathf.Clamp01((.69f-row.x)*13);
                            float wave=Mathf.Sin((row.x-.05f*across)*105f);
                            z+=front*band*(.006f*wave-.011f*Mathf.Exp(-48*x*x));
                            x+=si*band*.003f*wave;shade+=.10f*band*wave;
                        }else if(style==2){
                            // Hollow temples and cheeks below the brow, subtly flatter frontal plane.
                            float side=Mathf.Abs(si),front=Mathf.Max(0,co);
                            float hollow=Mathf.Exp(-Mathf.Pow((row.x-.135f)/.041f,2));
                            x*=1-.09f*hollow*side;z-=.016f*hollow*front*side;shade-=.14f*hollow*side;
                            float socket=Mathf.Exp(-Mathf.Pow((Mathf.Abs(x)-.046f)/.033f,2)-Mathf.Pow((row.x-.172f)/.027f,2));
                            shade-=front*(.35f*socket+.08f*hollow);
                        }
                        Point(b,V(x,row.x,z+row.w),color*shade);
                    }
                    if(i>0)Stitch(first,n);
                }
            }
            internal void Oval(int b,Vector3 center,Vector3 r,Color color,int n=14,int m=8,Quaternion rot=default(Quaternion)){
                if(rot.w==0 && rot.x==0 && rot.y==0 && rot.z==0)rot=Quaternion.identity;
                for(int i=0;i<=m;i++){
                    float a=Mathf.PI*(i/(float)m-.5f),y=Mathf.Sin(a),k=Mathf.Max(.003f,Mathf.Cos(a));int first=pos.Count;
                    for(int j=0;j<n;j++){float th=j*(2*Mathf.PI/n);Point(b,center+rot*V(r.x*Mathf.Sin(th)*k,r.y*y,r.z*Mathf.Cos(th)*k),color);}
                    if(i>0)Stitch(first,n);
                }
            }
            internal void Tube(int b,Vector3[] points,float[] widths,Color color,int n=8){
                Vector3 reference=Vector3.forward;
                if(Mathf.Abs(Vector3.Dot((points[points.Length-1]-points[0]).normalized,reference))>.86f)reference=Vector3.right;
                Vector3 last=Vector3.zero;
                for(int i=0;i<points.Length;i++){
                    Vector3 tangent=(points[Mathf.Min(i+1,points.Length-1)]-points[Mathf.Max(0,i-1)]).normalized;
                    Vector3 x=i==0?Vector3.Cross(tangent,reference):Vector3.ProjectOnPlane(last,tangent);
                    if(x.sqrMagnitude<.000001f)x=Vector3.Cross(tangent,Vector3.up);
                    if(x.sqrMagnitude<.000001f)x=Vector3.right;
                    x.Normalize();last=x;Vector3 z=Vector3.Cross(x,tangent);int first=pos.Count;
                    for(int j=0;j<n;j++){float a=j*(2*Mathf.PI/n);Point(b,points[i]+widths[i]*(Mathf.Sin(a)*x+Mathf.Cos(a)*z),color);}
                    if(i>0)Stitch(first,n);
                }
            }
            // The dark inner lip turns into a continuous open mouth, not a floating black sphere.
            internal void Mouth(int skull,int lower,Color color){
                const int N=20,M=8;
                int start=pos.Count;
                for(int iy=0;iy<=M;iy++)for(int ix=0;ix<=N;ix++){
                    float u=ix/(float)N*2-1,h=iy/(float)M,half=Mathf.Sqrt(Mathf.Max(0,1-u*u));
                    float y=.079f+(h-.5f)*.018f*half;
                    float z=.117f-.043f*u*u-.008f*(1-u*u)*Mathf.Sin(h*Mathf.PI);
                    Point(skull,V(.063f*u,y,z),color*Mathf.Lerp(.70f,1f,Mathf.Abs(u)),lower,1-h);
                    if(ix>0 && iy>0){int k=start+iy*(N+1)+ix;Quad(k-N-2,k-N-1,k-1,k);}
                }
            }
            internal Mesh Finish(){
                var x=new Mesh{name="096 / original anatomical surface"};
                if(pos.Count>=65535)x.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                x.SetVertices(pos);x.SetUVs(1,pos);x.SetColors(colors);x.SetTriangles(indices,0);x.boneWeights=weights.ToArray();
                var binds=new Matrix4x4[rest.Length];for(int i=0;i<binds.Length;i++)binds[i]=rest[i].inverse;
                x.bindposes=binds;x.RecalculateNormals();x.RecalculateBounds();return x;
            }
        }
        static Vector4 R(float y,float rx,float rz,float z=0f)=>new Vector4(y,rx,rz,z);
        static Color Tone(byte r,byte g,byte b)=>new Color32(r,g,b,255);
        static readonly Color hide=Tone(177,181,176),light=Tone(191,191,181),ridge=Tone(163,165,155),
            cold=Tone(144,149,149),jointTone=Tone(158,157,150),sunken=Tone(110,111,111),
            orbit=Tone(102,99,102),eye=Tone(203,210,207),lip=Tone(115,109,111),
            gum=Tone(89,80,81),cavity=Tone(29,29,33),tooth=Tone(164,159,139),nail=Tone(159,153,131);
        void Shape(Sculpt g){
            g.Profile(pelvis,new[]{R(-.12f,.018f,.019f),R(-.09f,.080f,.08f),R(-.044f,.137f,.101f),R(.014f,.159f,.117f,-.006f),
                R(.071f,.151f,.11f),R(.12f,.128f,.105f),R(.17f,.108f,.082f)},hide);
            g.Profile(chest,new[]{R(-.086f,.110f,.093f),R(-.01f,.128f,.102f),R(.05f,.118f,.09f,-.008f),
                R(.10f,.109f,.078f,-.016f),R(.16f,.115f,.080f,-.014f),R(.21f,.134f,.099f,-.007f),
                R(.245f,.147f,.112f),R(.28f,.159f,.121f),R(.32f,.177f,.139f),R(.35f,.182f,.141f),
                R(.39f,.194f,.151f),R(.42f,.201f,.152f),R(.46f,.211f,.157f,-.002f),R(.50f,.216f,.158f,-.006f),
                R(.54f,.218f,.151f,-.009f),R(.59f,.214f,.139f,-.012f),R(.62f,.194f,.12f,-.012f),
                R(.653f,.142f,.092f,-.016f),R(.68f,.072f,.071f,-.015f)},hide,36,1);
            // Nine paired rib arcs, clavicles, shoulder blades, iliac crests, spinal processes.
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;
                for(int j=0;j<9;j++){
                    float q=j/8f,y=.244f+.033f*j,wide=Mathf.Lerp(.148f,.214f,q),d=Mathf.Lerp(.114f,.15f,q);
                    g.Tube(chest,new[]{V(s*.016f,y+.020f,d-.006f),V(s*wide*.40f,y+.004f,d*.942f),
                        V(s*wide*.73f,y-.011f,d*.738f),V(s*wide*.944f,y+.004f,d*.43f),
                        V(s*wide,y+.028f,.006f),V(s*wide*.94f,y+.042f,-d*.37f)},
                        new[]{.002f,.007f,.0095f,.008f,.006f,.002f},light,8);
                }
                g.Tube(chest,new[]{V(s*.012f,.581f,.121f),V(s*.080f,.581f,.117f),V(s*.152f,.615f,.088f),V(s*.210f,.631f,.026f)},
                    new[]{.006f,.014f,.014f,.008f},light,10);
                g.Oval(chest,V(s*.125f,.493f,-.117f),V(.059f,.091f,.021f),ridge,14,9,Quaternion.Euler(6,s*17,s*-17));
                g.Tube(pelvis,new[]{V(s*.139f,.075f,.036f),V(s*.128f,.053f,.085f),V(s*.087f,.004f,.103f),V(s*.043f,-.054f,.074f)},
                    new[]{.006f,.012f,.009f,.002f},light);
                g.Tube(chest,new[]{V(s*.149f,.26f,.054f),V(s*.104f,.17f,.054f),V(s*.092f,.077f,.050f)},
                    new[]{.004f,.011f,.003f},ridge);
            }
            for(int j=0;j<15;j++){
                float h=.015f+j*.042f,depth=.104f+.052f*Mathf.Sin(Mathf.Clamp01(h/.67f)*Mathf.PI*.85f);
                g.Oval(chest,V(0,h,-depth+.006f),V(.016f,.020f,.017f),ridge,9,6);
            }
            g.Tube(chest,new[]{V(0,.27f,.119f),V(0,.38f,.143f),V(0,.50f,.148f),V(0,.573f,.121f)},
                new[]{.004f,.009f,.011f,.005f},light,9);
            g.Oval(chest,V(0,.066f,.065f),V(.007f,.012f,.004f),sunken,10,6);
            g.Profile(neck,new[]{R(-.040f,.073f,.067f),R(.012f,.067f,.065f),R(.078f,.051f,.059f),
                R(.13f,.051f,.054f,.005f),R(.171f,.064f,.059f,.012f)},hide,20);
            for(int s=-1;s<=1;s+=2)g.Tube(neck,new[]{V(s*.046f,.149f,.031f),V(s*.040f,.080f,.047f),V(s*.019f,.007f,.062f)},
                new[]{.005f,.009f,.005f},light);
            FaceSculpt(g);for(int i=0;i<2;i++)Limbs(g,i,i==0?-1:1);
        }
        void FaceSculpt(Sculpt g){
            g.Profile(head,new[]{R(.056f,.050f,.050f,-.020f),R(.081f,.073f,.073f,-.016f),
                R(.108f,.082f,.094f,-.006f),R(.135f,.093f,.104f,-.006f),R(.162f,.101f,.108f,-.006f),
                R(.185f,.103f,.120f,-.007f),R(.211f,.106f,.129f,-.013f),R(.242f,.102f,.126f,-.019f),
                R(.269f,.092f,.116f,-.019f),R(.291f,.070f,.086f,-.018f),R(.305f,.045f,.055f,-.012f),R(.31f,.001f,.002f,-.011f)},light,36,2);
            for(int s=-1;s<=1;s+=2){
                g.Oval(head,V(s*.046f,.178f,.098f),V(.032f,.015f,.0095f),orbit,20,10,Quaternion.Euler(0,s*16,-s*6));
                g.Oval(head,V(s*.046f,.177f,.106f),V(.020f,.0077f,.0078f),eye,20,10,Quaternion.Euler(0,s*14,-s*5));
                g.Tube(head,new[]{V(s*.010f,.191f,.106f),V(s*.029f,.201f,.110f),V(s*.061f,.204f,.097f),V(s*.087f,.192f,.073f)},
                    new[]{.004f,.008f,.009f,.003f},ridge,10);
                g.Tube(head,new[]{V(s*.017f,.170f,.103f),V(s*.045f,.160f,.105f),V(s*.071f,.164f,.088f)},
                    new[]{.002f,.004f,.002f},sunken);
                g.Tube(head,new[]{V(s*.088f,.162f,.068f),V(s*.079f,.151f,.081f),V(s*.058f,.136f,.099f),V(s*.041f,.130f,.094f)},
                    new[]{.003f,.010f,.008f,.002f},ridge,10);
                g.Oval(head,V(s*.103f,.150f,-.015f),V(.014f,.034f,.019f),ridge,14,9,Quaternion.Euler(-14,0,s*4));
                g.Oval(head,V(s*.114f,.151f,-.010f),V(.005f,.016f,.010f),sunken,12,8);
                g.Oval(head,V(s*.012f,.137f,.119f),V(.012f,.008f,.009f),ridge,12,7);
                g.Oval(head,V(s*.011f,.1335f,.126f),V(.004f,.0025f,.002f),orbit,10,6);
                g.Tube(head,new[]{V(s*.017f,.129f,.115f),V(s*.030f,.116f,.105f),V(s*.056f,.091f,.081f)},
                    new[]{.003f,.004f,.0015f},cold,7);
                g.Tube(jaw,new[]{V(s*.082f,.018f,.012f),V(s*.073f,-.039f,.030f),V(s*.048f,-.065f,.083f),V(s*.014f,-.073f,.106f)},
                    new[]{.011f,.022f,.019f,.009f},hide,12);
            }
            g.Tube(head,new[]{V(0,.188f,.105f),V(0,.162f,.117f),V(0,.140f,.129f),V(0,.134f,.123f)},
                new[]{.008f,.0095f,.013f,.003f},light,12);
            g.Profile(jaw,new[]{R(-.082f,.025f,.023f,.081f),R(-.070f,.047f,.036f,.077f),R(-.049f,.059f,.045f,.069f),R(-.030f,.063f,.050f,.058f),R(-.022f,.052f,.041f,.049f)},hide,24);
            g.Oval(jaw,V(0,-.061f,.099f),V(.046f,.021f,.017f),ridge,20,10);
            g.Oval(jaw,V(0,-.045f,.100f),V(.056f,.018f,.027f),gum,20,9);
            g.Mouth(head,jaw,cavity);
            for(int i=-5;i<=5;i++){
                float u=i/5f,x=u*.051f,z=.116f-u*u*.027f,y=.083f-.002f*u*u;
                g.Oval(head,V(x,y,z),V(.0044f,.0046f+.002f*Mathf.Abs(u),.004f),tooth,9,6);
                g.Oval(jaw,V(x,-.034f,z+.013f),V(.0041f,.0043f,.0035f),tooth,8,6);
            }
            g.Tube(head,new[]{V(-.061f,.078f,.080f),V(-.041f,.087f,.100f),V(-.015f,.088f,.116f),
                V(0,.085f,.119f),V(.018f,.088f,.116f),V(.040f,.086f,.101f),V(.061f,.078f,.080f)},
                new[]{.001f,.0023f,.0026f,.0021f,.0028f,.0023f,.001f},lip,9);
            g.Tube(jaw,new[]{V(-.060f,-.032f,.093f),V(-.035f,-.035f,.124f),V(0,-.035f,.132f),
                V(.033f,-.034f,.124f),V(.060f,-.032f,.093f)},new[]{.001f,.0024f,.003f,.0025f,.001f},lip,9);
        }

        static float FingerLength(int f)=>f==0?.168f:f==1?.196f:f==2?.177f:.144f;
        static Vector3 FingerEnd(int s,int f){
            float q=f/3f;
            return V(s*(Mathf.Lerp(-.035f,.039f,q)+(q-.43f)*.018f+(q-.44f)*.017f+(q-.42f)*.010f),
                -.137f+q*.008f-FingerLength(f)*1.01f-.004f,.065f);
        }
        void Limbs(Sculpt g,int i,int s){
            int a=shoulder[i],b=elbow[i],p=hand[i];
            g.Profile(a,new[]{R(-.541f,.040f,.037f,-.005f),R(-.497f,.040f,.042f),R(-.450f,.034f,.035f),
                R(-.348f,.041f,.043f),R(-.248f,.051f,.054f),R(-.171f,.055f,.059f),R(-.10f,.060f,.066f),
                R(-.037f,.068f,.070f),R(.017f,.067f,.065f),R(.048f,.047f,.047f),R(.066f,.004f,.005f)},hide,20);
            g.Oval(a,V(s*.018f,-.033f,-.007f),V(.058f,.088f,.061f),ridge,16,10);
            g.Tube(a,new[]{V(s*.015f,-.12f,.048f),V(s*.019f,-.264f,.053f),V(s*.011f,-.411f,.032f)},
                new[]{.005f,.009f,.003f},light,8);
            g.Profile(b,new[]{R(-.556f,.027f,.024f),R(-.514f,.034f,.030f),R(-.457f,.032f,.030f),
                R(-.350f,.035f,.034f),R(-.200f,.050f,.046f),R(-.111f,.055f,.055f),R(-.048f,.049f,.052f),
                R(.009f,.042f,.040f),R(.026f,.022f,.024f)},hide,20);
            g.Oval(b,V(0,-.004f,-.028f),V(.029f,.038f,.024f),jointTone);
            g.Tube(b,new[]{V(s*.021f,-.075f,.037f),V(s*.023f,-.27f,.034f),V(s*.017f,-.489f,.024f)},
                new[]{.003f,.008f,.004f},light);
            g.Profile(p,new[]{R(-.159f,.042f,.020f,.010f),R(-.128f,.055f,.023f,.006f),R(-.079f,.045f,.023f),
                R(-.035f,.035f,.024f),R(.010f,.034f,.027f),R(.024f,.025f,.023f)},hide,18);
            for(int f=0;f<4;f++){
                float q=f/3f,x=s*Mathf.Lerp(-.035f,.039f,q),len=FingerLength(f);
                Vector3 p0=V(x,-.137f+q*.008f,.010f);
                Vector3 p1=p0+V(s*(q-.43f)*.018f,-len*.44f,.010f);
                Vector3 p2=p1+V(s*(q-.44f)*.017f,-len*.33f,.017f);
                Vector3 p3=p2+V(s*(q-.42f)*.010f,-len*.24f,.024f);
                g.Tube(p,new[]{p0,p1,p2,p3,FingerEnd(s,f)},new[]{.012f,.010f,.008f,.0056f,.001f},hide,10);
                g.Oval(p,p1,V(.011f,.012f,.010f),jointTone,10,6);
                g.Oval(p,p3+V(0,.004f,-.004f),V(.005f,.012f,.003f),nail,9,6,Quaternion.Euler(-30,0,0));
                g.Tube(p,new[]{V(x*.4f,-.024f,-.019f),V(x*.8f,-.076f,-.020f),p0+V(0,0,-.021f)},new[]{.001f,.0035f,.002f},ridge,6);
            }
            var thumb=V(-s*.041f,-.063f,0);var kn=thumb+V(-s*.032f,-.039f,.02f);
            g.Tube(p,new[]{thumb,kn,kn+V(-s*.025f,-.044f,.017f),kn+V(-s*.019f,-.079f,.038f)},
                new[]{.017f,.014f,.011f,.005f},hide,10);
            a=hip[i];b=knee[i];p=ankle[i];
            g.Profile(a,new[]{R(-.584f,.053f,.052f),R(-.542f,.060f,.057f),R(-.476f,.053f,.050f),R(-.352f,.060f,.058f),
                R(-.239f,.081f,.076f),R(-.124f,.094f,.088f),R(-.038f,.083f,.085f),R(.039f,.057f,.060f)},hide,24);
            g.Tube(a,new[]{V(s*.049f,-.08f,.057f),V(s*.043f,-.265f,.055f),V(s*.019f,-.475f,.041f)},
                new[]{.004f,.013f,.0035f},ridge);
            g.Profile(b,new[]{R(-.542f,.032f,.036f),R(-.50f,.037f,.043f),R(-.446f,.034f,.038f),R(-.344f,.039f,.044f,-.005f),
                R(-.242f,.051f,.063f,-.014f),R(-.151f,.068f,.072f,-.019f),R(-.084f,.062f,.063f,-.010f),
                R(-.026f,.054f,.055f),R(.029f,.051f,.054f),R(.048f,.032f,.034f)},hide,22);
            g.Oval(b,V(0,-.011f,.048f),V(.040f,.053f,.018f),light,16,9);
            g.Tube(b,new[]{V(s*.008f,-.057f,.052f),V(s*.013f,-.194f,.042f),V(s*.010f,-.345f,.032f),V(s*.014f,-.460f,.028f)},
                new[]{.008f,.009f,.006f,.002f},light);
            g.Oval(p,V(0,-.015f,-.006f),V(.043f,.054f,.066f),hide,18,10);
            g.Oval(p,V(0,-.031f,.073f),V(.051f,.037f,.109f),hide,20,10,Quaternion.Euler(6,0,0));
            for(int toe=0;toe<5;toe++){
                float q=toe/4f,x=s*Mathf.Lerp(-.043f,.043f,q),z=.148f-.015f*q*q;
                g.Oval(p,V(x,-.048f,z),V(.012f+(1-q)*.004f,.016f,.034f+(1-q)*.015f),jointTone,12,7);
                g.Oval(p,V(x,-.035f,z+.017f),V(.007f,.003f,.010f),nail,9,6);
            }
        }
    }
}
