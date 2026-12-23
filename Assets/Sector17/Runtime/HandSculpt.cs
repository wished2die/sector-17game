using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // One bind-pose mesh, articulated on fifteen phalanges. Section widths are in metres.
    // Bones, pads and nail beds use the same coordinates for an empty hand and every tool.
    internal sealed class HandSculpt : MonoBehaviour
    {
        readonly List<Vector3> v=new List<Vector3>(), origins=new List<Vector3>();
        readonly List<Color> tones=new List<Color>();
        readonly List<int> skin=new List<int>(), nails=new List<int>();
        readonly List<BoneWeight> weights=new List<BoneWeight>();
        readonly List<Transform> bones=new List<Transform>();
        Mesh owned;
        internal SkinnedMeshRenderer surface;
        internal readonly Transform[] middle=new Transform[5];
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        static BoneWeight W(int a,int b=0,float blend=0)=>new BoneWeight{boneIndex0=a,weight0=1-blend,boneIndex1=b,weight1=blend};
        int Bone(Transform t,Vector3 where){bones.Add(t);origins.Add(where);return bones.Count-1;}
        int V(Vector3 p,BoneWeight w){int i=v.Count;v.Add(p);weights.Add(w);tones.Add(Color.white);return i;}
        void Face(List<int> t,int a,int b,int c){t.Add(a);t.Add(b);t.Add(c);}
        void Link(int[] a,int[] b)
        {
            for(int i=0;i<a.Length;i++){int j=(i+1)%a.Length;Face(skin,a[i],a[j],b[j]);Face(skin,a[i],b[j],b[i]);}
        }
        // Rounded rectangular (rather than spherical) phalanges have a shallow, broad dorsal side.
        static float Sh(float v,float power)=>Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),power);
        int[] Section(Vector3 c,float rx,float ry,int n,float curve,BoneWeight w,float ridge=0)
        {
            var loop=new int[n];
            for(int i=0;i<n;i++)
            {
                float a=i*2*Mathf.PI/n, dx=Sh(Mathf.Cos(a),curve),dy=Sh(Mathf.Sin(a),curve);
                float y=dy*ry;
                if(dy>0)y+=ridge*(.35f+.65f*Mathf.Cos((dx+.04f)*3*Mathf.PI))*dy;
                int k=loop[i]=V(c+P(dx*rx,y,0),w);
                // Mild baked variation at the edge of a finger, its pad and the metacarpal ridges.
                // This is local to the skin, never a world-space texture or a drawn outline.
                float lit=.78f+.22f*Mathf.Max(0,dy);
                if(n==32)lit+=.026f*Mathf.Cos((dx+.04f)*3*Mathf.PI)*Mathf.Max(0,dy)*Mathf.InverseLerp(.038f,.075f,c.z);
                if(n==14)lit*=.78f+.22f*(1-Mathf.Pow(Mathf.Abs(dx),4));
                tones[k]=new Color(lit*(dy<0?1.035f:1),lit*(dy<0?.952f:.985f),lit*(dy<0?.933f:.977f));
            }
            return loop;
        }
        void Cap(int[] loop,Vector3 center,BoneWeight w,bool start)
        {
            int m=V(center,w);
            for(int i=0;i<loop.Length;i++){int j=(i+1)%loop.Length;if(start)Face(skin,m,loop[j],loop[i]);else Face(skin,m,loop[i],loop[j]);}
        }
        void Palm()
        {
            float[] z={-.009f,-.005f,0,.022f,.041f,.062f,.077f,.087f,.093f};
            float[] x={.000f,.001f,.002f,.003f,.002f,.000f,-.001f,-.002f,-.003f};
            float[] y={0,0,0,-.0005f,-.001f,0,.001f,.0015f,.001f};
            float[] rx={.026f,.030f,.031f,.036f,.042f,.044f,.043f,.041f,.036f};
            float[] ry={.020f,.022f,.0235f,.024f,.024f,.021f,.018f,.0165f,.0125f};
            int[] prev=null;
            for(int i=0;i<z.Length;i++)
            {
                var c=P(x[i],y[i],z[i]);var ring=Section(c,rx[i],ry[i],32,.76f,W(0),i>=5?.0017f:0);
                // Thenar pad rises into the base of the thumb. Taper into the wrist and
                // shade the fold under the fingers where the palm cups around an object.
                for(int j=0;j<ring.Length;j++)
                {
                    int k=ring[j];var q=v[k];
                    float pad=Mathf.Exp(-Mathf.Pow((q.x+.019f)/.023f,2)-Mathf.Pow((q.z-.032f)/.029f,2));
                    q.y-=.013f*pad*Mathf.Clamp01(-q.y/.015f);
                    if(q.y<0 && i>=5)tones[k]*=.81f;
                    if(q.y>0)
                    {
                        float fan=Mathf.Lerp(.013f,.021f,Mathf.Clamp01(q.z/.078f));
                        float cord=Mathf.Pow(Mathf.Abs(Mathf.Sin((q.x+.002f)*Mathf.PI/fan)),5);
                        float rise=Mathf.Clamp01(q.y/.018f)*Mathf.InverseLerp(.003f,.05f,q.z);
                        q.y+=.0019f*rise*cord;
                        tones[k]*=1-.055f*rise*(1-cord);
                    }
                    if(i==2 || i==3)tones[k]*=.93f;
                    v[k]=q;
                }
                if(i>4)for(int j=0;j<ring.Length;j++)
                {
                    int k=ring[j];Vector3 q=v[k];float u=(q.x+.003f)/.041f;
                    q.z-=Mathf.Lerp(0,.011f,Mathf.Pow(Mathf.Abs(u),1.7f))*Mathf.InverseLerp(.054f,.09f,z[i]);
                    if(u>0)q.z-=.004f*u;v[k]=q;
                }
                if(prev!=null)Link(prev,ring);else Cap(ring,c,W(0),true);
                if(i==z.Length-1)Cap(ring,c,W(0),false);
                prev=ring;
            }
        }
        void Digit(int i,Vector3 root,float width,float height,float a,float b,float c,Transform[] baseT,Transform[] distal,Transform[] tip)
        {
            string label=new[]{"Index","Middle","Ring","Little","Thumb"}[i];
            var mcp=baseT[i]=IndustrialArt.Group(transform,label+" MCP",root);
            var pip=middle[i]=IndustrialArt.Group(mcp,label+" PIP",P(0,0,a));
            var dip=distal[i]=IndustrialArt.Group(pip,label+" DIP",P(0,0,b));
            tip[i]=IndustrialArt.Group(dip,label+" tip",P(0,0,c));
            int m=Bone(mcp,root),p=Bone(pip,root+P(0,0,a)),d=Bone(dip,root+P(0,0,a+b));
            // Narrow at the shafts, fuller at the joints and fingertip pad; blend across both hinges.
            float[] dist={-.010f,-.004f,.003f,a*.52f,a-.004f,a,a+.004f,a+b*.52f,a+b-.002f,a+b+.003f,a+b+c*.48f,a+b+c*.77f,a+b+c*.95f,a+b+c};
            float[] rad={.70f,.97f,1.02f,.91f,.93f,.97f,.92f,.77f,.81f,.81f,.79f,.76f,.51f,.20f};
            int[] prev=null;var end=Vector3.zero;
            for(int k=0;k<dist.Length;k++)
            {
                float t=dist[k];BoneWeight w;
                if(t<-.003f)w=W(0,m,.27f);
                else if(t<.003f)w=W(0,m,.73f);
                else if(t<a-.005f)w=W(m);
                else if(t<=a+.0045f) w=W(m,p,Mathf.InverseLerp(a-.006f,a+.006f,t));
                else if(t<a+b-.004f)w=W(p);
                else if(t<a+b+.006f) w=W(p,d,Mathf.InverseLerp(a+b-.005f,a+b+.005f,t));
                else w=W(d);
                end=root+P(0,-.0012f*Mathf.InverseLerp(a+b,a+b+c,t),t);
                float girth=i==4 && k<5 ? 1.14f : 1f;
                var ring=Section(end,width*rad[k]*girth,height*rad[k]*girth,14,.76f,w);
                if(k==4 || k==8 || k==1)
                    foreach(var vertex in ring)
                    {
                        float fold=Mathf.Clamp01((end.y-v[vertex].y)/height+.56f);
                        tones[vertex]*=Color.Lerp(new Color(.98f,.90f,.87f),new Color(.78f,.69f,.65f),fold);
                    }
                if(k==5 || k==10) foreach(var vertex in ring) tones[vertex]*=new Color(1,.933f,.895f);
                if(prev==null)Cap(ring,end,w,true);else Link(prev,ring);
                prev=ring;
            }
            Cap(prev,end,W(d),false);
            // A rounded nail plate follows the dorsal facet and bends with the distal phalanx.
            float zc=a+b+c*.54f,ry=height*.77f, hw=width*.54f,hl=c*.31f;
            int center=V(root+P(0,ry+.0003f,zc),W(d));
            int[] rim=new int[12];
            for(int j=0;j<rim.Length;j++)
            {
                float ang=2*Mathf.PI*j/rim.Length;
                float px=Sh(Mathf.Cos(ang),.68f),pz=Sh(Mathf.Sin(ang),.68f);
                rim[j]=V(root+P(px*hw,ry-.0004f-.0013f*px*px-.00065f*pz,pz*hl+zc),W(d));
                tones[rim[j]]=pz>.5f?new Color(1.13f,1.14f,1.11f):new Color(.94f,.845f,.8f);
            }
            for(int j=0;j<rim.Length;j++)Face(nails,center,rim[(j+1)%rim.Length],rim[j]);
        }
        internal void Make(Transform[] baseT,Transform[] distal,Transform[] tips)
        {
            Bone(transform,Vector3.zero);Palm();
            Digit(0,P(-.0319f,.002f,.083f),.0104f,.0093f,.035f,.023f,.019f,baseT,distal,tips);
            Digit(1,P(-.0107f,.002f,.087f),.0108f,.0100f,.039f,.026f,.021f,baseT,distal,tips);
            Digit(2,P(.0107f,.001f,.085f),.0101f,.0094f,.036f,.024f,.019f,baseT,distal,tips);
            Digit(3,P(.0303f,-.0007f,.078f),.0088f,.0080f,.029f,.019f,.017f,baseT,distal,tips);
            Digit(4,P(-.025f,-.005f,.024f),.0157f,.0142f,.032f,.028f,.025f,baseT,distal,tips);
            owned=new Mesh{name="Articulated palm, five digits and nail beds"};
            owned.SetVertices(v);owned.subMeshCount=2;owned.SetTriangles(skin,0);owned.SetTriangles(nails,1);
            var bp=new Matrix4x4[bones.Count];
            for(int j=0;j<bp.Length;j++)bp[j]=Matrix4x4.Translate(-origins[j]);
            owned.bindposes=bp;owned.boneWeights=weights.ToArray();
            var localUV=new Vector2[v.Count];for(int j=0;j<localUV.Length;j++)localUV[j]=Vector2.right;
            owned.uv3=localUV;owned.SetUVs(1,v);
            owned.SetColors(tones);owned.RecalculateNormals();owned.RecalculateBounds();
            surface=gameObject.AddComponent<SkinnedMeshRenderer>();surface.bones=bones.ToArray();surface.rootBone=transform;
            surface.sharedMesh=owned;surface.quality=SkinQuality.Bone2;
            surface.localBounds=new Bounds(P(0,0,.06f),P(.26f,.26f,.36f));surface.updateWhenOffscreen=true;
            v.Clear();tones.Clear();origins.Clear();skin.Clear();nails.Clear();weights.Clear();bones.Clear();
        }
        readonly Dictionary<int,Material[]> pigments=new Dictionary<int,Material[]>();
        internal Material[] Pigment(int tone)
        {
            if(pigments.TryGetValue(tone,out var pair))return pair;
            ColorUtility.TryParseHtmlString(DClassArt.SkinHex(tone),out var color);
            var shader=Resources.Load<Shader>("Sector17/HandSkin");
            var template=Resources.Load<Material>("Sector17/DClassHandSurface");
            var flesh=new Material(shader){name="Skin "+tone};
            if(template)flesh.SetFloat("_Smoothness",template.GetFloat("_Smoothness"));
            flesh.SetColor("_Color",color);
            var nail=new Material(flesh){name="Nail "+tone};nail.SetColor("_Color",Color.Lerp(color,new Color(.96f,.75f,.69f),.42f));
            nail.SetFloat("_Mode",1f); // slightly wetter, smoother keratin in HDRP.
            return pigments[tone]=new[]{flesh,nail};
        }
        void OnDestroy()
        {
            if(owned!=null)Destroy(owned);
            foreach(var pair in pigments.Values)foreach(var m in pair)if(m!=null)Destroy(m);
        }
    }
}
