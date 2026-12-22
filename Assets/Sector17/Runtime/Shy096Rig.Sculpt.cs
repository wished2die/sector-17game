using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class Shy096Rig
    {
        // Surface of revolution profiles, asymmetrical oval lobes and swept anatomical ridges.
        // Geometry is built once in the bind pose, then GPU deformed by bones (including mouth web).
        sealed partial class Sculpt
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
            // Sculpt tissue around the original bone axis. Do this before bind-space conversion so
            // joint origins/limb lengths stay fixed and the surface, tendons and bone ridges agree.
            Vector3 LeanCrossSection(int b,Vector3 p){
                float x=1,z=1;
                if(b==rig.chest){
                    float waist=Bell(p.y-.105f,.122f);
                    x=.81f-.225f*waist;
                    z=.85f-.292f*waist;
                    p.z-=.015f*waist; // abdominal wall draws back below the wider costal arch
                }else if(b==rig.pelvis){x=.76f;z=.74f;}
                else if(b==rig.neck){x=.79f;z=.83f;}
                else if(b==rig.shoulder[0]||b==rig.shoulder[1]){
                    float joint=Bell(p.y+.025f,.077f)+Bell(p.y+.512f,.044f);
                    x=.61f+.17f*joint;z=.62f+.16f*joint;
                }else if(b==rig.elbow[0]||b==rig.elbow[1]){
                    float joint=Bell(p.y+.011f,.040f)+.60f*Bell(p.y+.512f,.033f);
                    x=.62f+.23f*joint;z=.64f+.20f*joint;
                }else if(b==rig.hip[0]||b==rig.hip[1]){
                    float joint=Bell(p.y+.55f,.060f);
                    x=.65f+.17f*joint;z=.64f+.19f*joint;
                }else if(b==rig.knee[0]||b==rig.knee[1]){
                    float joint=Bell(p.y+.01f,.050f)+.62f*Bell(p.y+.50f,.046f);
                    x=.61f+.21f*joint;z=.67f+.16f*joint;
                }else if(b==rig.ankle[0]||b==rig.ankle[1]){x=.81f;z=.94f;}
                return V(p.x*x,p.y,p.z*z);
            }
            int Point(int b,Vector3 p,Color col,int b2=-1,float w=0f){
                p=LeanCrossSection(b,p);
                if(b==rig.shoulder[0] || b==rig.shoulder[1])p.y*=UpperArm/.522f;
                else if(b==rig.elbow[0] || b==rig.elbow[1])p.y*=Forearm/.538f;
                Color c=col*(.98f+.035f*Mathf.PerlinNoise(p.x*24+p.z*31+b,p.y*32+b*.89f));
                c.a=b==rig.eyelid[0]||b==rig.eyelid[1]?0f:1f;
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
                if(style==1)rows=Interpolate(rows,5);
                for(int i=0;i<rows.Length;i++){
                    var row=rows[i];int first=pos.Count;
                    for(int j=0;j<n;j++){
                        float a=j*(Mathf.PI*2/n),si=Mathf.Sin(a),co=Mathf.Cos(a),x=row.y*si,z=row.z*co;
                        float shade=1;
                        if(style==1){
                            // Corrugation flows around the ribs; shallow sunken channel along the sternum.
                            float across=Mathf.Abs(si),front=Mathf.Max(0,co);
                            float h=row.x,back=Mathf.Max(0,-co);
                            float band=Mathf.Clamp01((h-.195f)*15)*Mathf.Clamp01((.55f-h)*18);
                            float arc=h-.043f*across+.025f*Mathf.Sin(3.5f*across)+.004f*si;
                            float wave=Mathf.Cos(158f*arc+6*arc*arc);
                            float bone=.0094f*band*(wave+.28f*wave*wave);
                            float gap=Mathf.Exp(-x*x*810);
                            float hollow=Bell(h-.225f+.09f*across,.077f)*Bell(across-.52f,.37f);
                            float blade=Bell(h-.493f-.101f*across,.16f)*Bell(across-.61f,.31f);
                            z+=front*(bone*(1-gap)-.019f*hollow-.011f*gap+.008f*Bell(h-.555f,.1f));
                            z-=back*(.018f*blade+.004f*wave*band-.009f*gap);
                            float clavicle=Bell(h-.582f-.052f*across,.012f)*Bell(across-.51f,.46f);
                            z+=front*.012f*clavicle;
                            x+=si*bone*.85f;shade+=.115f*band*wave-.26f*hollow-.10f*gap+front*.15f*clavicle;
                            shade-=.18f*Bell(h-.22f-.13f*across,.021f)*front;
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
        static readonly Color hide=Tone(185,183,173),boneTone=Tone(195,193,184),ridge=Tone(163,165,155),
            cold=Tone(144,149,149),jointTone=Tone(158,157,150),sunken=Tone(110,111,111),nail=Tone(159,153,131);
        void Shape(Sculpt g){
            g.Profile(pelvis,new[]{R(-.12f,.018f,.019f),R(-.09f,.080f,.08f),R(-.044f,.137f,.101f),R(.014f,.159f,.117f,-.006f),
                R(.071f,.151f,.11f),R(.12f,.128f,.105f),R(.17f,.108f,.082f)},hide);
            g.Profile(chest,new[]{R(-.086f,.110f,.093f),R(-.01f,.128f,.102f),R(.05f,.118f,.09f,-.008f),
                R(.10f,.109f,.078f,-.016f),R(.16f,.115f,.080f,-.014f),R(.21f,.134f,.099f,-.007f),
                R(.245f,.147f,.112f),R(.28f,.159f,.121f),R(.32f,.177f,.139f),R(.35f,.182f,.141f),
                R(.39f,.194f,.151f),R(.42f,.201f,.152f),R(.46f,.211f,.157f,-.002f),R(.50f,.216f,.158f,-.006f),
                R(.54f,.218f,.151f,-.009f),R(.59f,.214f,.139f,-.012f),R(.62f,.194f,.12f,-.012f),
                R(.653f,.142f,.092f,-.016f),R(.68f,.072f,.071f,-.015f)},hide,56,1);
            // Shoulders carry skin across to the trapezius, even when both elbows are raised.
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;
                g.Oval(chest,V(s*.126f,.630f,-.027f),V(.122f,.049f,.073f),hide,22,10,Quaternion.Euler(0,0,-s*16));
            }
            for(int j=0;j<15;j++){
                float h=.015f+j*.042f,depth=.090f+.079f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.41f,h))-.022f*Mathf.InverseLerp(.50f,.63f,h);
                if(h<.24f)depth=.09f+.012f*Mathf.Abs(Mathf.Cos(h*16));
                g.Oval(chest,V(.002f*Mathf.Sin(11*h),h,-depth+.006f),V(.014f,.019f,.016f),ridge,10,6);
            }
            g.Oval(chest,V(0,.066f,.065f),V(.007f,.012f,.004f),sunken,10,6);
            g.Profile(neck,new[]{R(-.040f,.073f,.067f),R(.012f,.067f,.065f),R(.078f,.051f,.059f),
                R(.13f,.051f,.054f,.005f),R(.19f,.065f,.066f,.005f),R(.239f,.060f,.061f,.004f)},hide,20);
            for(int s=-1;s<=1;s+=2)g.Tube(neck,new[]{V(s*.046f,.149f,.031f),V(s*.040f,.080f,.047f),V(s*.019f,.007f,.062f)},
                new[]{.005f,.009f,.005f},boneTone);
            FaceSculpt(g);for(int i=0;i<2;i++)Limbs(g,i,i==0?-1:1);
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
            g.Oval(a,V(s*.018f,-.033f,-.007f),V(.050f,.079f,.055f),ridge,16,10);
            g.Tube(a,new[]{V(s*.015f,-.12f,.048f),V(s*.019f,-.264f,.053f),V(s*.011f,-.411f,.032f)},
                new[]{.005f,.009f,.003f},boneTone,8);
            g.Profile(b,new[]{R(-.556f,.027f,.024f),R(-.514f,.034f,.030f),R(-.457f,.032f,.030f),
                R(-.350f,.035f,.034f),R(-.200f,.050f,.046f),R(-.111f,.055f,.055f),R(-.048f,.049f,.052f),
                R(.009f,.042f,.040f),R(.026f,.022f,.024f)},hide,20);
            g.Oval(b,V(0,-.004f,-.028f),V(.029f,.038f,.024f),jointTone);
            g.Tube(b,new[]{V(s*.021f,-.075f,.037f),V(s*.023f,-.27f,.034f),V(s*.017f,-.489f,.024f)},
                new[]{.003f,.008f,.004f},boneTone);
            g.Profile(p,new[]{R(-.159f,.042f,.020f,.010f),R(-.128f,.055f,.023f,.006f),R(-.079f,.045f,.023f),
                R(-.035f,.035f,.024f),R(.010f,.034f,.027f),R(.024f,.025f,.023f)},hide,18);
            Fingers(g,i,s,p);
            g.Oval(b,V(0,0,0),V(.046f,.042f,.044f),jointTone);
            g.Oval(p,V(0,0,0),V(.032f,.037f,.031f),jointTone);
            for(int n=-1;n<=1;n+=2)
                g.Tube(b,new[]{V(n*.017f,-.46f,-.023f),V(n*.026f,-.322f,-.027f),V(n*.031f,-.21f,-.031f),V(n*.040f,-.116f,-.028f)},
                    new[]{.001f,.004f,.005f,.001f},ridge,7);
            a=hip[i];b=knee[i];p=ankle[i];
            g.Profile(a,new[]{R(-.584f,.053f,.052f),R(-.542f,.060f,.057f),R(-.476f,.053f,.050f),R(-.352f,.060f,.058f),
                R(-.239f,.081f,.076f),R(-.124f,.094f,.088f),R(-.038f,.083f,.085f),R(.039f,.057f,.060f)},hide,24);
            g.Tube(a,new[]{V(s*.049f,-.08f,.057f),V(s*.043f,-.265f,.055f),V(s*.019f,-.475f,.041f)},
                new[]{.004f,.013f,.0035f},ridge);
            g.Profile(b,new[]{R(-.542f,.032f,.036f),R(-.50f,.037f,.043f),R(-.446f,.034f,.038f),R(-.344f,.039f,.044f,-.005f),
                R(-.242f,.051f,.063f,-.014f),R(-.151f,.068f,.072f,-.019f),R(-.084f,.062f,.063f,-.010f),
                R(-.026f,.054f,.055f),R(.029f,.051f,.054f),R(.048f,.032f,.034f)},hide,22);
            g.Oval(b,V(0,-.011f,.048f),V(.040f,.053f,.018f),boneTone,16,9);
            g.Tube(b,new[]{V(s*.008f,-.057f,.052f),V(s*.013f,-.194f,.042f),V(s*.010f,-.345f,.032f),V(s*.014f,-.460f,.028f)},
                new[]{.008f,.009f,.006f,.002f},boneTone);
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
