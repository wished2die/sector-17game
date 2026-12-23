using UnityEngine;

namespace Sector17
{
    // One vertex-painted mesh per prop. The pickup, field view and photo booth share the same art.
    // The axe's local origin marks the grip, +Y the head, +Z the cutting edge.
    internal static class GatheringArt
    {
        static Mesh axe, stone, stick, wood;
        static Vector3 P(float x, float y, float z) => new Vector3(x,y,z);
        static Color C(int rgb) => (Color)new Color32((byte)(rgb >> 16),(byte)(rgb >> 8),(byte)rgb,255);

        internal static void Build(IndustrialArt a, Transform parent, int id)
        {
            if(id==Supplies.Hatchet) MakeAxe(a,parent);
            else if(id==Supplies.Stone) MakeStone(a,parent);
            else if(id==Supplies.Stick) MakeStick(a,parent);
            else if(id==Supplies.Wood) MakeWood(a,parent);
        }

        static void Show(IndustrialArt a, Transform parent, Mesh mesh, IndustrialArt.LooseFinish? finish=null)
        {
            var material=finish.HasValue?a.LooseSurface(finish.Value,"#FFFFFF",true):a.ForageStock();
            a.Facet(parent,mesh.name,Vector3.zero,Vector3.one,material,false,mesh);
        }
        internal static void MakeAxe(IndustrialArt a, Transform parent) => Show(a,parent,axe!=null?axe:axe=Axe());
        internal static void MakeStone(IndustrialArt a, Transform parent) => Show(a,parent,stone!=null?stone:stone=Stone(),IndustrialArt.LooseFinish.Stone);
        internal static void MakeStick(IndustrialArt a, Transform parent) => Show(a,parent,stick!=null?stick:stick=Stick(),IndustrialArt.LooseFinish.Wood);
        internal static void MakeWood(IndustrialArt a, Transform parent) => Show(a,parent,wood!=null?wood:wood=Wood(),IndustrialArt.LooseFinish.Wood);

        // Facets are deliberately hard-edged. A known interior point keeps end caps and both faces outward.
        static void Face(DetailMesh m, Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Color tint)
        {
            if(Vector3.Dot(Vector3.Cross(b-a,c-a), (a+b+c)/3f-inside)<0) m.Tri(a,c,b,tint);
            else m.Tri(a,b,c,tint);
        }

        // Elliptical sections in XZ, with an optional slant for the winding straps.
        static Vector3[] Ring(Vector3 center,float rx,float rz,int n,float slope=0,float phase=0)
        {
            var v=new Vector3[n];
            for(int i=0;i<n;++i)
            {
                float t=phase+i*2f*Mathf.PI/n;
                v[i]=center+P(Mathf.Cos(t)*rx,Mathf.Sin(t)*slope,Mathf.Sin(t)*rz);
            }
            return v;
        }
        static Vector3 Center(Vector3[] verts)
        {
            Vector3 p=Vector3.zero;
            for(int i=0;i<verts.Length;++i) p+=verts[i];
            return p/verts.Length;
        }
        static void Sleeve(DetailMesh m,Vector3[] lo,Vector3[] hi,Color col,bool facets=false)
        {
            Vector3 interior=(Center(lo)+Center(hi))*.5f;
            for(int i=0;i<lo.Length;++i)
            {
                int j=(i+1)%lo.Length;
                Color t=col*(facets?(.83f+.065f*((i*7+1)%4)):(.91f+.048f*(i%3)));
                Face(m,lo[i],lo[j],hi[j],interior,t);
                Face(m,lo[i],hi[j],hi[i],interior,t*(facets?(i%2==0?.945f:1.04f):1));
            }
        }
        static void Cap(DetailMesh m,Vector3[] v,Vector3 inside,Color col)
        {
            Vector3 c=Center(v);
            for(int i=0;i<v.Length;++i) Face(m,c,v[i],v[(i+1)%v.Length],inside,col);
        }
        static void Band(DetailMesh m,Vector3 c,float rx,float rz,float h,float slope,Color color)
        {
            var a=Ring(c-Vector3.up*h*.5f,rx,rz,9,slope);
            var b=Ring(c+Vector3.up*h*.5f,rx*1.03f,rz*1.03f,9,slope);
            Sleeve(m,a,b,color);
            var top=Ring(c+Vector3.up*(h*.5f+.0017f),rx*.94f,rz*.94f,9,slope);
            Sleeve(m,b,top,color*1.15f);
        }

        static Mesh Axe()
        {
            var m=new DetailMesh();
            Color tan=C(0x9D754B), cord=C(0xB99258), dark=C(0x564738), iron=C(0x586365);
            var a=Ring(P(.002f,-.132f,-.025f),.021f,.031f,8);
            var b=Ring(P(0,-.116f,-.022f),.028f,.037f,8);
            var c=Ring(P(-.004f,.03f,.006f),.023f,.031f,8);
            var d=Ring(P(.003f,.191f,.023f),.027f,.036f,8);
            var e=Ring(P(.002f,.317f,-.002f),.032f,.037f,8);
            var f=Ring(P(-.001f,.409f,-.015f),.027f,.032f,8);
            Sleeve(m,a,b,tan*.79f); Cap(m,a,Center(b),C(0xC29D70)); Sleeve(m,b,c,tan);
            Sleeve(m,c,d,tan,true); Sleeve(m,d,e,tan*.92f,true); Sleeve(m,e,f,tan*.91f);
            Cap(m,f,Center(e),C(0xD2AF78));

            // Three offset ridgelines carve broad flake planes into an asymmetric wedge.
            float[] z={-.067f,-.049f,.035f,.142f,.181f,.203f,.198f,.171f,.123f,.047f,-.036f,-.067f};
            float[] y={.337f,.391f,.414f,.398f,.376f,.337f,.31f,.276f,.282f,.307f,.309f,.324f};
            float[] edge={.018f,.019f,.014f,.009f,.004f,.002f,.003f,.006f,.009f,.015f,.019f,.02f};
            Vector3 inner=P(0,.35f,.047f);
            var L=new Vector3[z.Length]; var R=new Vector3[z.Length];
            for(int i=0;i<z.Length;++i){L[i]=P(-edge[i],y[i],z[i]); R[i]=P(edge[i],y[i],z[i]);}
            for(int s=-1;s<=1;s+=2)
            {
                var outLine=s<0?L:R;
                var ridge=new Vector3[z.Length];
                for(int i=0;i<z.Length;++i)
                {
                    float reach=i>=4 && i<=8?.27f:.32f;
                    Vector3 q=Vector3.Lerp(outLine[i],inner,reach);
                    q.x=s*(i>=4 && i<=8?.025f+.002f*(i%3):.039f+.002f*(i%3));
                    ridge[i]=q;
                }
                var crown=P(s*.052f,.353f,.026f);
                var brass=C(0xDBAD62);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var vertex=P(s*.049f,.35f+sign*.024f,.070f);
                    m.Stem(P(s*.052f,.35f,.04f),vertex,.0038f,.0038f,brass,4);
                    m.Stem(vertex,P(s*.046f,.35f,.101f),.0038f,.0022f,brass,4);
                }
                m.Stem(P(s*.049f,.329f,.07f),P(s*.049f,.381f,.07f),.0028f,.0014f,C(0xC8D6C1),4);
                for(int i=0;i<z.Length;++i)
                {
                    int j=(i+1)%z.Length;
                    Color rim=i>=3 && i<=8?C(0xADB7AE):C(0x849391);
                    float v=.83f+.07f*((3*i+(s+1))%5);
                    Face(m,outLine[i],outLine[j],ridge[j],inner,rim*v);
                    Face(m,outLine[i],ridge[j],ridge[i],inner,rim*(v*.89f));
                    Face(m,ridge[i],ridge[j],crown,inner,iron*(.79f+.074f*((i*3+1)%5)));
                }
            }
            for(int i=0;i<z.Length;++i)
            {
                int j=(i+1)%z.Length;
                Color n=i>=3 && i<=8?C(0xC0C7BD):C(0x74817D);
                Face(m,L[i],R[i],R[j],inner,n); Face(m,L[i],R[j],L[j],inner,n*.96f);
            }
            Band(m,P(0,.306f,-.002f),.046f,.050f,.021f,.010f,dark);
            Band(m,P(0,.330f,-.002f),.059f,.060f,.026f,.017f,cord);
            Band(m,P(0,.353f,-.002f),.060f,.061f,.023f,-.016f,C(0xA58555));
            Band(m,P(0,.376f,-.005f),.056f,.056f,.019f,.015f,C(0xCFAB72));
            for(int i=0;i<8;i++)
            {
                float t=.127f+i*.014f;
                var point=Vector3.Lerp(Center(c),Center(d),Mathf.InverseLerp(.03f,.191f,t));
                if(t>.191f)point=Vector3.Lerp(Center(d),Center(e),(t-.191f)/.126f);
                Band(m,point,.029f,.038f,.012f,.006f,i%3==0?dark:C(0x754F39));
            }
            for(int s=-1;s<=1;s+=2)
            {
                m.Stem(P(.052f*s,.309f,-.031f),P(.063f*s,.375f,.029f),.006f,.006f,dark);
                m.Stem(P(.055f*s,.38f,-.034f),P(.063f*s,.314f,.023f),.006f,.006f,cord);
            }
            // An ochre inventory stripe makes this particular tool recognizable at hotbar scale.
            Band(m,P(0,-.074f,-.010f),.028f,.038f,.032f,.005f,C(0xAD5B37));
            Band(m,P(0,-.096f,-.016f),.028f,.037f,.010f,.005f,C(0x75543E));
            return m.Finish("Field hatchet - chipped river slate");
        }

        static Mesh Stone()
        {
            var m=new DetailMesh();
            float[] outline={1,.84f,1.08f,.96f,.86f,1.07f,.91f,1.04f,.93f};
            int n=outline.Length;
            var baseRing=Ring(P(0,.002f,0),.128f,.097f,n);
            var shoulder=Ring(P(.004f,.045f,-.004f),.164f,.122f,n,0,.065f);
            var deck=Ring(P(-.029f,.119f,.009f),.091f,.081f,n,0,-.11f);
            for(int i=0;i<n;++i)
            {
                baseRing[i]=Vector3.Scale(baseRing[i],P(outline[i],1,outline[i]));
                shoulder[i]=Vector3.Scale(shoulder[i],P(outline[i],1,outline[i]))+Vector3.up*(.006f*((i*5)%4));
                deck[i]+=P(.006f*(i%2),.004f*((i*7)%4),0);
            }
            Sleeve(m,baseRing,shoulder,C(0x778383),true);
            Sleeve(m,shoulder,deck,C(0x96A3A1),true);
            for(int i=0;i<n;++i) Face(m,deck[i],deck[(i+1)%n],P(-.035f,.152f,.007f),
                P(0,.065f,0),C(i==1 || i==7?0xB8BCAF:0xA6B0A8)*(.92f+.055f*(i%3)));
            var ridge=P(-.035f,.152f,.007f);
            for(int j=0;j<4;j++) m.Stem(Vector3.Lerp(ridge,deck[j],.62f),Vector3.Lerp(ridge,deck[j+1],.62f),.0025f,.0016f,C(0xD6CEB6));
            Cap(m,baseRing,Center(shoulder),C(0x666C69));
            return m.Finish("Loose slate - pale cleaved crown");
        }

        // A crooked open-ground branch with tapered sections and visible light end-grain.
        static Mesh Stick()
        {
            var m=new DetailMesh();
            Color bark=C(0x876C51), fresh=C(0xD3B385);
            Vector3[] path={P(-.043f,.035f,-.286f),P(-.029f,.033f,-.166f),
                P(.017f,.036f,-.007f),P(.018f,.056f,.092f),P(-.014f,.05f,.201f),P(-.019f,.043f,.286f)};
            float[] rad={.030f,.033f,.027f,.025f,.019f,.015f};
            void Branch(Vector3[] p,float[] r,Color color,int n)
            {
                Vector3[] prev=null;
                for(int k=0;k<p.Length;++k)
                {
                    var v=new Vector3[n];
                    Vector3 dir=(p[Mathf.Min(k+1,p.Length-1)]-p[Mathf.Max(k-1,0)]).normalized;
                    Vector3 side=Vector3.Cross(Vector3.up,dir).normalized, up=Vector3.Cross(dir,side).normalized;
                    for(int i=0;i<n;++i)
                    {
                        float t=2f*Mathf.PI*i/n+.19f;
                        v[i]=p[k]+(side*Mathf.Cos(t)+up*Mathf.Sin(t)*.89f)*r[k];
                    }
                    if(k==0) Cap(m,v,p[1],fresh);
                    else Sleeve(m,prev,v,color*(k%2==0?1.07f:1),true);
                    if(k==p.Length-1) Cap(m,v,p[k-1],fresh);
                    prev=v;
                }
            }
            Branch(path,rad,bark,9);
            for(int j=1;j<5;j++)
            {
                var off=Vector3.up*rad[j]*.82f;
                m.Stem(path[j]+off,Vector3.Lerp(path[j],path[j+1],.57f)+off,.004f,.001f,fresh*.78f);
            }
            Branch(new[]{P(.018f,.039f,.013f),P(.073f,.067f,.061f),P(.126f,.077f,.080f)},
                new[]{.018f,.013f,.009f},bark*.93f,6);
            Branch(new[]{P(-.031f,.033f,-.17f),P(-.064f,.061f,-.13f)},
                new[]{.014f,.009f},bark,5);
            return m.Finish("Dry forked alder - snapped ends");
        }

        static Mesh Wood()
        {
            var m=new DetailMesh();
            // The broad exposed split face contrasts with the curved bark in a tiny slot.
            float[] x={-.069f,-.075f,-.067f,-.033f,.019f,.059f,.072f,.062f,.005f};
            float[] y={.031f,.064f,.099f,.124f,.13f,.107f,.071f,.031f,.021f};
            int n=x.Length;
            var lo=new Vector3[n]; var hi=new Vector3[n];
            Vector3 inner=P(0,.077f,0);
            for(int i=0;i<n;++i)
            {
                lo[i]=P(x[i],y[i],-.180f+.0035f*((i*7)%4));
                hi[i]=P(x[i]*.92f+.014f,y[i]*.94f-.003f,.201f+.004f*((i*3)%4));
            }
            for(int i=0;i<n;++i)
            {
                int j=(i+1)%n;
                Color c=i>=7?C(0xD7B181):C(0x765741)*(.84f+.088f*((3*i+1)%5));
                Face(m,lo[i],lo[j],hi[j],inner,c); Face(m,lo[i],hi[j],hi[i],inner,c*.97f);
            }
            // Wedge end rings are vertex-painted geometry, not separate renders or textures.
            void End(Vector3[] edge)
            {
                Vector3 c=Center(edge); var ring=new Vector3[n]; var heart=new Vector3[n];
                for(int i=0;i<n;++i){ring[i]=Vector3.Lerp(c,edge[i],.79f);heart[i]=Vector3.Lerp(c,edge[i],.53f);}
                for(int i=0;i<n;++i)
                {
                    int j=(i+1)%n;
                    void Strip(Vector3[] outer,Vector3[] inset,Color tone)
                    {Face(m,outer[i],outer[j],inset[j],inner,tone);Face(m,outer[i],inset[j],inset[i],inner,tone);}
                    Strip(edge,ring,C(0xCEA878)); Strip(ring,heart,C(0xB69062));
                    Face(m,c,heart[i],heart[j],inner,C(0xC49D6A));
                }
            }
            for(int i=0;i<7;i++)
            {
                var split=Vector3.Lerp(lo[i],hi[i],.22f+(i%3)*.14f);
                m.Stem(lo[i],split,.002f,.004f,C(0x503E31));
                m.Stem(split,hi[i],.004f,.0009f,i%2==0?C(0x503E31):C(0xA17D53));
            }
            End(lo); End(hi);
            return m.Finish("Split alder billet - end grain");
        }
    }

    // Named entry points for the field view / hotbar integration.
    internal static class HatchetArt
    {
        internal static void MakeAxe(IndustrialArt a, Transform t) => GatheringArt.MakeAxe(a,t);
        internal static void MakeStone(IndustrialArt a, Transform t) => GatheringArt.MakeStone(a,t);
        internal static void MakeStick(IndustrialArt a, Transform t) => GatheringArt.MakeStick(a,t);
        internal static void MakeWood(IndustrialArt a, Transform t) => GatheringArt.MakeWood(a,t);
    }
}
