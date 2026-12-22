using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // One shared, rigid-weighted skinned mesh and one hide material per visible animal.
    // Bones and vertices are authored in metres, +Z forward; no hitboxes or physics here.
    internal sealed class WildlifeRig
    {
        const int Body=0, Neck=1, Head=2, Tail=3, EarL=4, EarR=5, Leg0=6, Count=14;
        static readonly string[] Names={"Spine","Neck","Poll","Tail","Left ear","Right ear",
            "Left shoulder","Left wrist","Right shoulder","Right wrist","Left hip","Left hock","Right hip","Right hock"};
        static readonly int[] Parents={-1,Body,Neck,Body,Head,Head,Body,6,Body,8,Body,10,Body,12};
        sealed class Pattern
        {
            internal Mesh mesh;
            internal readonly Vector3[] piv=new Vector3[Count];
            internal float shoulder,halfLength,girth,depth;
            internal float scale=1;
        }
        static readonly Dictionary<int,Pattern> library=new Dictionary<int,Pattern>();
        readonly Transform[] bones=new Transform[Count];
        Pattern pattern;
        internal void FitBody(WildlifeHitbox hit)
        {
            float scale=bones[Body].parent.lossyScale.x;
            hit.Fit(scale*pattern.shoulder,scale*pattern.halfLength,scale*pattern.girth,scale*pattern.depth,bones[Head]);
        }
        WildlifeSpecies species;
        float offset,gaitPhase,lastClock=-1,blendForage,blendAlert,blendMove;
        static Vector3 V(float x,float y,float z){return new Vector3(x,y,z);}
        static Color C(int rgb){return (Color)new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);}
        static Quaternion Rot(float x,float y=0,float z=0){return Quaternion.Euler(x,y,z);}

        internal static WildlifeRig Build(Transform parent,IndustrialArt art,WildlifeSpecies species,int variant)
        {
            int seed=variant & int.MaxValue;
            int coat=seed%3, key=3*(int)species+coat;
            Pattern p;
            if(!library.TryGetValue(key,out p)||p.mesh==null){p=Design(species,coat);library[key]=p;}
            var r=new WildlifeRig(); r.pattern=p; r.species=species;
            r.offset=((uint)variant%991u)/991f*6.28318f; r.gaitPhase=r.offset;
            var root=IndustrialArt.Group(parent,species.ToString()+" • pelage",Vector3.zero);
            root.localScale=Vector3.one*p.scale*(.97f+.06f*((seed%71)/70f));
            for(int i=0;i<Count;i++){
                int k=Parents[i]; r.bones[i]=IndustrialArt.Group(k<0?root:r.bones[k],Names[i],
                    p.piv[i]-(k<0?Vector3.zero:p.piv[k]));
            }
            var rend=root.gameObject.AddComponent<SkinnedMeshRenderer>();
            Material pelage=art.Paint("#FFFEFC",.413f,0,Stock.Hide);
            if(pelage.HasProperty("_TintByVertex"))pelage.SetFloat("_TintByVertex",1);
            rend.sharedMaterial=pelage;rend.bones=r.bones;rend.rootBone=r.bones[Body];
            rend.sharedMesh=p.mesh;rend.localBounds=p.mesh.bounds;rend.quality=SkinQuality.Bone1;
            rend.updateWhenOffscreen=false;rend.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            return r;
        }

        // All linked pieces are emitted directly into one mesh; one matrix per rigid bone.
        struct Ring
        {
            internal float z,y,rx,ry;
            internal Ring(float z,float y,float rx,float ry){this.z=z;this.y=y;this.rx=rx;this.ry=ry;}
        }
        sealed class Hide
        {
            internal readonly List<Vector3> pos=new List<Vector3>(1500);
            readonly List<Color32> col=new List<Color32>(1500);
            readonly List<int> tris=new List<int>(5000);
            readonly List<BoneWeight> weights=new List<BoneWeight>(1500);
            void Vertex(Vector3 p,Color c,int bone){
                pos.Add(p);col.Add((Color32)c);weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});
            }
            void Tri(int a,int b,int c){tris.Add(a);tris.Add(b);tris.Add(c);}
            void Stitch(int start,int rings,int n)
            {
                for(int r=0;r<rings-1;r++)for(int j=0;j<n;j++){
                    int a=start+r*n+j,b=start+r*n+(j+1)%n;Tri(a,a+n,b);Tri(b,a+n,b+n);
                }
                for(int j=1;j<n-1;j++){
                    Tri(start,start+j,start+j+1);int end=start+(rings-1)*n;Tri(end,end+j+1,end+j);
                }
            }
            // Cross-sections fitted to a hand-drawn sagittal contour rather than stacked primitive spheres.
            internal void Profile(int b,Vector3 origin,Ring[] rings,Color back,Color belly,int n=12,bool paleRump=false)
            {
                int start=pos.Count;
                for(int i=0;i<rings.Length;i++){
                    var r=rings[i];
                    for(int j=0;j<n;j++){
                        float a=6.283185f*j/n, up=Mathf.Cos(a),side=Mathf.Sin(a);
                        float ventral=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.86f,-.1f,up));
                        Color c=Color.Lerp(back,belly,.09f+ventral*.89f);
                        if(paleRump && i<2 && up<.65f && up>-.92f)
                            c=Color.Lerp(c,C(0xebe4c8),i==0?.98f:.80f);
                        Vertex(origin+V(side*r.rx,r.y+up*r.ry,r.z),c,b);
                    }
                }
                Stitch(start,rings.Length,n);
            }
            // Coats are baked in model space so the patches do not slide across the animal as it moves.
            internal void FlockBody(Vector3 origin,Ring[] curve,WildlifeSpecies s,int variant,Color color,Color under)
            {
                const int n=28, sub=3;int start=pos.Count,rings=(curve.Length-1)*sub+1;
                for(int k=0;k<rings;k++){
                    int i=Mathf.Min(k/sub,curve.Length-2);float t=(k-i*sub)/(float)sub;
                    float z=Mathf.Lerp(curve[i].z,curve[i+1].z,t), y=Mathf.Lerp(curve[i].y,curve[i+1].y,t);
                    float rx=Mathf.Lerp(curve[i].rx,curve[i+1].rx,t),ry=Mathf.Lerp(curve[i].ry,curve[i+1].ry,t);
                    float u=(float)k/(rings-1);
                    for(int j=0;j<n;j++){
                        float a=j*6.283185f/n,up=Mathf.Cos(a),side=Mathf.Sin(a);
                        float ventral=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.25f,-1,up));
                        Color c=Color.Lerp(color,under,ventral*.86f);float amp=1;
                        if(s==WildlifeSpecies.Cow && variant!=2){
                            // Large asymmetric piebald islands; width/length vary along the two flanks.
                            float island=Mathf.Sin(10.4f*u+1.24f*Mathf.Cos(2*a+.71f)+variant*1.77f)
                                +.64f*Mathf.Sin(2.67f*a+2.35f*u+.52f*variant)+.23f*Mathf.Cos(21*u-3*a);
                            Color spot=variant==0?C(0x342f2b):C(0x895841);
                            c=Color.Lerp(c,spot,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.11f,.17f,island)));
                        }else if(s==WildlifeSpecies.Sheep){
                            float curl=Mathf.Sin(51*u+.77f*Mathf.Cos(3*a))*Mathf.Cos(9*a+2*u)
                                +.38f*Mathf.Sin(5*a-31*u);
                            amp=1+.040f*curl;c=Color.Lerp(c,C(0x988a72),.10f*(1-curl*.66f));
                        }else if(s==WildlifeSpecies.Goat){
                            float dark=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.998f,up));
                            c=Color.Lerp(c,C(0x4c433b),dark*.80f);
                        }else if(s==WildlifeSpecies.Pig && variant==1){
                            float dot=Mathf.Sin(16*u+1.4f*Mathf.Sin(3*a))+.8f*Mathf.Cos(3.2f*a-5*u);
                            c=Color.Lerp(c,C(0x645b55),Mathf.Clamp01((dot-1.10f)*5));
                        }
                        Vertex(origin+V(side*rx*amp,y+up*ry*amp,z),c,Body);
                    }
                }
                Stitch(start,rings,n);
            }
            // Tapered cross sections follow the spine of a limb, ear, antler or tail.
            internal void Sweep(int b,Vector3[] points,Vector2[] size,Color[] tones,int n=8)
            {
                int start=pos.Count;
                Vector3 reference=Vector3.right;
                Vector3 main=(points[points.Length-1]-points[0]).normalized;
                if(Mathf.Abs(Vector3.Dot(main,reference))>.88f)reference=Vector3.forward;
                for(int i=0;i<points.Length;i++){
                    Vector3 axis=(points[Mathf.Min(i+1,points.Length-1)]-points[Mathf.Max(0,i-1)]).normalized;
                    Vector3 top=Vector3.Cross(axis,reference).normalized;
                    Vector3 right=Vector3.Cross(top,axis).normalized;
                    for(int j=0;j<n;j++){
                        float a=j*6.283185f/n;float cosine=Mathf.Cos(a);
                        Vertex(points[i]+right*(size[i].x*Mathf.Sin(a))+top*(size[i].y*cosine),
                            tones[i]*Mathf.Lerp(.88f,1f,.5f+.5f*cosine),b);
                    }
                }
                Stitch(start,points.Length,n);
            }
            internal void Segment(int b,Vector3 a,Vector3 z,float ra,float rz,Color coat,int n=7){
                Sweep(b,new[]{a,z},new[]{new Vector2(ra,ra),new Vector2(rz,rz)},new[]{coat,coat},n);
            }
            internal void Egg(int b,Vector3 center,Vector3 radius,Color coat,int n=8)
            {
                var rr=new Ring[5];
                for(int i=0;i<5;i++){
                    float a=Mathf.PI*i/4f,am=Mathf.Max(.035f,Mathf.Sin(a));
                    rr[i]=new Ring(-Mathf.Cos(a)*radius.z,0,am*radius.x,am*radius.y);
                }
                Profile(b,center,rr,coat,coat,n);
            }
            internal Mesh Finish(Pattern p,string label)
            {
                var m=new Mesh{name="Sector17 wildlife / "+label};
                m.SetVertices(pos);m.SetColors(col);m.SetTriangles(tris,0);
                var bp=new Matrix4x4[Count];for(int i=0;i<Count;i++)bp[i]=Matrix4x4.Translate(-p.piv[i]);
                m.bindposes=bp;m.boneWeights=weights.ToArray();m.RecalculateNormals();m.RecalculateBounds();
                var bounds=m.bounds;bounds.Expand(V(.48f,1.05f,1.20f));m.bounds=bounds;
                m.UploadMeshData(false);return m;
            }
        }
        static Ring R(float z,float y,float rx,float ry){return new Ring(z,y,rx,ry);}
        static Vector2 S(float w,float h){return new Vector2(w,h);}
        static bool Deer(WildlifeSpecies s){return s==WildlifeSpecies.RoeDeer||s==WildlifeSpecies.RedDeer;}
        static bool Farm(WildlifeSpecies s)
        {
            return s==WildlifeSpecies.Cow||s==WildlifeSpecies.Sheep||s==WildlifeSpecies.Pig||s==WildlifeSpecies.Goat;
        }
        static Pattern FarmDesign(WildlifeSpecies s,int variant)
        {
            bool cow=s==WildlifeSpecies.Cow, sheep=s==WildlifeSpecies.Sheep, pig=s==WildlifeSpecies.Pig, goat=s==WildlifeSpecies.Goat;
            float shoulder=cow?1.39f:sheep?.79f:pig?.74f:.76f;
            float len=cow?1.10f:sheep?.57f:pig?.67f:.55f;   // body half-length
            float girth=cow?.36f:sheep?.253f:pig?.267f:.169f,depth=cow?.408f:sheep?.278f:pig?.273f:.215f;
            Color dark=C(0x413b36), horn=C(0xc3ac83), hoof=C(0x53483f);
            Color fur=C(cow?(variant==2?0xa36946:0xe8e3d3):sheep?(variant==2?0xc0ad8e:0xe1d7bc):pig?(variant==2?0xc98873:0xd9a394):variant==1?0x9a7954:0xd5c4a4);
            Color under=C(cow?0xd4cab4:sheep?0xc1b298:pig?0xe5bdae:0xd9cbb4);
            Color face=sheep?C(variant==2?0x584d42:0xae9578):goat?C(0xa58c69):cow&&variant==0?C(0x48433d):fur;
            Color feet=sheep?face:pig?fur:goat?C(0x6a5845):Color.Lerp(fur,C(0x725947),.32f);
            var p=new Pattern();p.shoulder=shoulder;
            if(variant==2)p.scale=pig?.83f:goat?.90f:.96f;
            p.halfLength=len;p.girth=girth;p.depth=depth;
            var m=new Hide();float cy=shoulder-.79f*depth;
            m.FlockBody(V(0,cy,0),new[]{
                R(-1.03f*len,.18f*depth,.26f*girth,.45f*depth),
                R(-.91f*len,.07f*depth,.82f*girth,.87f*depth),R(-.68f*len,.04f*depth,girth,1.03f*depth),
                R(-.30f*len,0,1.03f*girth,depth),R(.06f*len,-.04f*depth,1.04f*girth,.96f*depth),
                R(.44f*len,.05f*depth,girth,1.01f*depth),R(.71f*len,.10f*depth,.88f*girth,1.01f*depth),
                R(.90f*len,.16f*depth,.58f*girth,.72f*depth)},s,variant,fur,under);
            Vector3 n=V(0,cy+depth*(pig?.34f:.26f),len*(pig?.62f:.42f));
            Vector3 h=n+V(0,shoulder*(cow?.17f:sheep?.245f:goat?.37f:.025f),len*(cow?.69f:sheep?.61f:goat?.61f:.45f));
            p.piv[Neck]=n;p.piv[Head]=h;
            m.Sweep(Neck,new[]{n-V(0,.01f,len*.12f),Vector3.Lerp(n,h,.45f),h},
                new[]{S(girth*.83f,depth*.79f),S(girth*.66f,depth*(cow?.83f:.64f)),S(girth*.48f,depth*.43f)},
                new[]{fur,fur,Color.Lerp(fur,face,.3f)},12);
            if(cow){
                Vector3 dew=n+V(0,-depth*.51f,len*.25f);
                m.Sweep(Neck,new[]{dew,dew+V(0,-.112f,.063f),dew+V(0,.016f,.31f)},
                    new[]{S(.054f,.082f),S(.035f,.055f),S(.014f,.025f)},new[]{under,under,under},8);
                // A low-slung pale udder tucked between the rear legs, not a second belly.
                if(variant!=2){
                    Vector3 ud=V(0,cy-depth*.78f,-.53f*len);Color hide=C(0xc69b89);
                    m.Egg(Body,ud,V(.145f,.135f,.207f),hide,12);
                    for(int i=0;i<4;i++){Vector3 pt=ud+V((i%2==0?-.067f:.067f),-.094f,(i<2?-.065f:.069f));
                        m.Segment(Body,pt,pt+V((i%2==0?-.010f:.010f),-.067f,.007f),.021f,.012f,hide);}
                }
            }
            float hl=cow?.459f:sheep?.273f:pig?.304f:.247f, hw=cow?.153f:sheep?.094f:pig?.132f:.089f;
            float hd=hw*(pig?.88f:1.04f);
            m.Profile(Head,h,new[]{R(-.38f*hl,.07f*hd,.53f*hw,.67f*hd),R(-.17f*hl,.13f*hd,.98f*hw,1.07f*hd),
                R(.12f*hl,.04f*hd,hw,1.02f*hd),R(.42f*hl,-.17f*hd,.78f*hw,.72f*hd),
                R(.72f*hl,-.46f*hd,(pig?.64f:.59f)*hw,.54f*hd),R(.91f*hl,-.49f*hd,(cow?.63f:pig?.53f:.39f)*hw,.33f*hd)},
                face,Color.Lerp(under,face,.50f),12);
            var nose=h+V(0,-hd*.48f,hl*.90f);
            Color snout=pig?C(0xc68382):cow?C(0xbc9588):C(0x594e47);
            float nw=hw*(cow?.70f:pig?.72f:.40f),nh=hd*(cow?.41f:pig?.49f:.27f);
            m.Egg(Head,nose,V(nw,nh,hl*.102f),snout,10);
            for(int side=-1;side<=1;side+=2){
                m.Egg(Head,nose+V(side*nw*.40f,nh*.14f,hl*.085f),V(nw*.147f,nh*.177f,hl*.016f),dark);
                var eye=h+V(side*.917f*hw,.255f*hd,.15f*hl);
                float eyeR=hw*(pig?.117f:.142f);
                m.Egg(Head,eye,V(eyeR*.83f,eyeR,eyeR*1.35f),C(0x272326),8);
                m.Egg(Head,eye+V(side*eyeR*.67f,eyeR*.28f,.22f*eyeR),V(eyeR*.17f,eyeR*.18f,eyeR*.21f),C(0xe4ddbb),6);
                int b=side<0?EarL:EarR;
                var e=h+V(side*.73f*hw,.57f*hd,-.11f*hl);p.piv[b]=e;
                float el=cow?.192f:sheep?.107f:pig?.13f:.122f;
                Vector3 mid=e+V(side*el*.58f,el*(pig?.54f:.23f),-el*.09f);
                Vector3 end=e+V(side*el*(pig?.78f:1.06f),el*(pig?-.12f:sheep?-.27f:cow?.13f:.28f),el*(pig?.76f:-.18f));
                m.Sweep(b,new[]{e,mid,end},new[]{S(el*.19f,el*.14f),S(el*(pig?.37f:.27f),el*.18f),S(.004f,.004f)},
                    new[]{face,Color.Lerp(face,fur,.34f),face},9);
                Vector3 f=V(0,0,el*.103f);
                m.Sweep(b,new[]{Vector3.Lerp(e,mid,.22f)+f,mid+f,Vector3.Lerp(mid,end,.75f)+f*.69f},
                    new[]{S(.010f,.008f),S(el*.17f,el*.085f),S(.002f,.002f)},
                    new[]{snout,C(pig?0xc68883:0xa98b76),snout},7);
                Vector3 start=h+V(side*hw*.70f,hd*.86f,-hl*.11f);
                if(sheep&&variant==0){
                    // An open, laterally expanding spiral, clear of the cheek and ending at muzzle height.
                    const int rings=17;var pts=new Vector3[rings];var widths=new Vector2[rings];var tint=new Color[rings];
                    for(int i=0;i<rings;i++){float u=i/(rings-1f),a=u*4.86f;
                        pts[i]=start+V(side*(.042f+.126f*u),.134f*(Mathf.Cos(a)-1)+.037f*Mathf.Sin(a),
                            -.136f*Mathf.Sin(a)+.045f*u);
                        float thick=Mathf.Lerp(.053f,.004f,u)*(i%2==0?.96f:1.06f);
                        widths[i]=S(thick*.94f,thick);tint[i]=Color.Lerp(i%2==0?C(0x927c5d):C(0xac9470),horn,.5f*u);
                    }m.Sweep(Head,pts,widths,tint,10);
                }else if(goat){
                    float size=variant==2?.70f:1;
                    m.Sweep(Head,new[]{start,start+V(side*.028f,.094f,-.028f)*size,start+V(side*.061f,.186f,-.115f)*size,
                        start+V(side*.092f,.233f,-.239f)*size},new[]{S(.032f,.037f),S(.027f,.032f),S(.018f,.019f),S(.003f,.003f)},
                        new[]{dark,C(0x766c56),horn,C(0x97876a)},9);
                }else if(cow&&variant==2){
                    m.Sweep(Head,new[]{start,start+V(side*.084f,.033f,-.012f),start+V(side*.164f,.088f,.024f),
                        start+V(side*.199f,.169f,.065f)},new[]{S(.043f,.041f),S(.033f,.035f),S(.020f,.021f),S(.003f,.003f)},
                        new[]{horn,horn,C(0xae9f83),dark},8);
                }
            }
            if(goat){
                var chin=h+V(0,-hd*.91f,.38f*hl);
                m.Sweep(Head,new[]{chin,chin+V(0,-.074f,-.008f),chin+V(0,-.156f,-.033f)},
                    new[]{S(.034f,.038f),S(.029f,.030f),S(.003f,.003f)},new[]{dark,C(0x756348),dark},8);
            }
            for(int i=0;i<4;i++){
                bool rear=i>=2;float side=i%2==0?-1:1;
                Vector3 hip=V(side*girth*(pig?.69f:.72f),cy+depth*.23f,len*(rear?-.66f:.59f));
                float sx=hip.x;
                Vector3 k=V(sx,hip.y*.53f,hip.z+(rear?.15f:-.063f)*len),
                    heel=V(sx,hip.y*(rear?.29f:.18f),hip.z+(rear?-.135f:.019f)*len),
                    ankle=V(sx,(cow?.083f:.055f),hip.z+(rear?-.054f:.015f)*len);
                int up=Leg0+i*2,low=up+1;p.piv[up]=hip;p.piv[low]=k;
                float r=girth*(rear?.55f:.46f),shin=r*(pig?.50f:.39f);
                m.Sweep(up,new[]{hip+V(0,.09f*shoulder,0),Vector3.Lerp(hip,k,.46f),k},
                    new[]{S(r,r*1.15f),S(.76f*r,.94f*r),S(shin,shin*1.12f)},new[]{fur,fur,feet},9);
                m.Sweep(low,new[]{k,heel,ankle},new[]{S(shin,shin*1.12f),S(.85f*shin,.90f*shin),S(.70f*shin,.78f*shin)},
                    new[]{feet,feet,Color.Lerp(feet,hoof,.19f)},8);
                float fr=girth*(cow?.217f:pig?.22f:.229f),height=ankle.y;
                for(int toe=-1;toe<=1;toe+=2)
                    m.Profile(low,V(sx+toe*fr*.31f,.70f*height,ankle.z),
                        new[]{R(-fr*.48f,.05f*height,fr*.32f,height*.50f),R(fr*.12f,0,fr*.40f,height*.65f),R(fr*1.31f,-height*.20f,fr*.34f,height*.48f)},
                        hoof,dark,8);
            }
            Vector3 rump=V(0,cy+depth*.56f,-len*.89f);p.piv[Tail]=rump;
            if(pig){
                int nCoil=17;var pts=new Vector3[nCoil];var sizes=new Vector2[nCoil];var colors=new Color[nCoil];
                for(int i=0;i<nCoil;i++){float u=i/(nCoil-1f),a=u*7.75f;pts[i]=rump+V(.049f*Mathf.Sin(a),.045f*(1-Mathf.Cos(a)),-.165f*u);
                    float r=Mathf.Lerp(.020f,.005f,u);sizes[i]=S(r,r);colors[i]=Color.Lerp(fur,snout,.4f*u);}
                m.Sweep(Tail,pts,sizes,colors,8);
            }else if(cow){
                var tip=rump+V(0,-.79f,-.125f);
                m.Sweep(Tail,new[]{rump,rump+V(0,-.22f,-.12f),rump+V(.017f,-.48f,-.15f),tip+V(0,.12f,0),tip,tip-V(0,.11f,.016f)},
                    new[]{S(.039f,.041f),S(.027f,.029f),S(.019f,.021f),S(.023f,.024f),S(.049f,.047f),S(.006f,.006f)},
                    new[]{fur,fur,fur,dark,dark,dark},8);
            }else{
                float tl=goat?.165f:.205f;
                m.Sweep(Tail,new[]{rump,rump+V(0,tl*(goat?.15f:-.36f),-tl*.48f),rump+V(0,tl*(goat?.86f:-.90f),-tl*.68f)},
                    new[]{S(tl*.29f,tl*.33f),S(tl*.26f,tl*.28f),S(.010f,.012f)},new[]{fur,fur,goat?dark:under},8);
            }
            p.mesh=m.Finish(p,s+" "+variant);return p;
        }

        static Pattern Design(WildlifeSpecies s,int variant)
        {
            if(Farm(s))return FarmDesign(s,variant);
            bool deer=Deer(s),red=s==WildlifeSpecies.RedDeer, pig=s==WildlifeSpecies.Boar;
            bool fox=s==WildlifeSpecies.Fox,wolf=s==WildlifeSpecies.Wolf,hare=s==WildlifeSpecies.Hare;
            var p=new Pattern();var mesh=new Hide();
            float shoulder=deer?(red?1.26f:.83f):pig?.91f:wolf?.78f:fox?.43f:.31f;
            float bodyZ=deer?(red?.83f:.57f):pig?.73f:wolf?.61f:fox?.42f:.28f;
            float girth=deer?(red?.25f:.165f):pig?.288f:wolf?.185f:fox?.115f:.112f;
            float depth=deer?(red?.325f:.203f):pig?.319f:wolf?.216f:fox?.122f:.105f;
            p.shoulder=shoulder;
            if(variant==2)p.scale=pig?.67f:deer?.89f:wolf?.92f:1;
            Color dark=C(0x302a27), ivory=C(0xdacfb3),black=C(0x211d20);
            Color fur=C(deer?(red?0x926147:0xa56c42):pig?(variant==2?0xa0764a:0x665b4e):wolf?0x878376:fox?0xbb6536:0x9b8162);
            if(variant==1)fur=Color.Lerp(fur,C(0x594f4b),.22f);
            Color light=C(deer?0xd4bea1:pig?0x897968:wolf?0xc2b9a2:fox?0xe3caa5:0xc9bd9d);
            p.halfLength=bodyZ;p.girth=girth;p.depth=depth;
            float torso=shoulder-.71f*depth;
            mesh.Profile(Body,V(0,torso,0),new[]{
                R(-1.06f*bodyZ,.05f*depth,.12f*girth,.28f*depth),
                R(-.88f*bodyZ,.10f*depth,.71f*girth,.78f*depth),
                R(-.59f*bodyZ,.11f*depth,girth,depth),
                R(-.09f*bodyZ,-.02f*depth,.92f*girth,(pig?.99f:.83f)*depth),
                R(.35f*bodyZ,.00f*depth,1.04f*girth,1.06f*depth),
                R(.68f*bodyZ,.04f*depth,.94f*girth,1.05f*depth),
                R(.92f*bodyZ,.37f*depth,.56f*girth,.66f*depth)},fur,light,14,deer);

            if(pig){
                for(int i=0;i<10;i++){
                    float f=i/9f,z=Mathf.Lerp(-.57f,.73f,f)*bodyZ;
                    float y=torso+depth*(.98f+(f-.5f)*.1f);
                    mesh.Sweep(Body,new[]{V(0,y-.045f,z),V(0,y+.045f+Mathf.Sin(f*3.14f)*.035f,z-.055f)},
                        new[]{S(.054f,.062f),S(.002f,.004f)},new[]{fur,dark},5);
                }
                if(variant==2)for(int side=-1;side<=1;side+=2)
                    for(int row=0;row<3;row++){
                        float bandHeight=.13f+.21f*row;
                        var a=V(side*girth*(1.015f-.19f*row),torso+depth*bandHeight,-.59f*bodyZ);
                        var b=V(side*girth*(.985f-.15f*row),torso+depth*(bandHeight+.085f),-.22f*bodyZ);
                        var c=V(side*girth*(1.025f-.15f*row),torso+depth*(bandHeight-.035f),.35f*bodyZ);
                        mesh.Sweep(Body,new[]{a,b,c},new[]{S(.009f,.009f),S(.018f,.016f),S(.005f,.007f)},new[]{light,ivory,light},6);
                    }
            }

            // Neck and independent poll allow both a grazing end position and an upright alarm silhouette.
            Vector3 n=V(0,torso+depth*.39f,bodyZ*.52f);
            Vector3 h=n+V(0,shoulder*(deer?.43f:pig?.086f:hare?.34f:.245f),bodyZ*(deer?.57f:pig?.58f:hare?.50f:.62f));
            p.piv[Neck]=n;p.piv[Head]=h;
            mesh.Sweep(Neck,new[]{n-V(0,.01f,bodyZ*.14f),Vector3.Lerp(n,h,.45f),h},
                new[]{S(girth*.88f,depth*.77f),S(girth*(deer?.66f:.82f),depth*(deer?.61f:.70f)),S(girth*.49f,depth*.41f)},
                new[]{fur,fur,Color.Lerp(fur,light,.12f)},12);
            float hl=deer?(red?.36f:.25f):pig?.38f:wolf?.28f:fox?.21f:.135f;
            float hw=deer?hl*.335f:pig?hl*.392f:hare?hl*.42f:hl*.37f;
            float hd=hw*(pig?.96f:hare?1.06f:1.04f);
            mesh.Profile(Head,h,new[]{R(-hl*.35f,0,hw*.43f,hd*.64f),R(-hl*.17f,.035f*hd,hw*.92f,hd*.99f),
                R(hl*.10f,.04f*hd,hw,hd),R(hl*.40f,-hd*.15f,hw*(hare?.81f:.72f),hd*.71f),
                R(hl*.65f,-hd*.34f,hw*(pig?.76f:.54f),hd*.50f),R(hl*(hare?.80f:.92f),-hd*.45f,hw*(pig?.62f:.32f),hd*(pig?.44f:.30f))},
                fur,light,12);
            var nose=h+V(0,-hd*.43f,hl*(hare?.82f:.915f));
            mesh.Egg(Head,nose,V(hw*(pig?.65f:.33f),hd*(pig?.46f:.28f),hl*(pig?.105f:.064f)),pig?C(0x71605b):black,10);
            if(pig)for(int sign=-1;sign<=1;sign+=2){
                mesh.Egg(Head,nose+V(sign*hw*.27f,0,.088f*hl),V(hw*.112f,hd*.13f,hl*.022f),black);
                if(variant!=2){
                    Vector3 baseT=h+V(sign*hw*.54f,-hd*.63f,hl*.58f);
                    mesh.Sweep(Head,new[]{baseT,baseT+V(sign*.048f,.018f,.029f),baseT+V(sign*.068f,.085f,.019f)},
                        new[]{S(.018f,.020f),S(.016f,.016f),S(.002f,.002f)},new[]{ivory,C(0xd4c4a0),ivory},7);
                }
            }
            for(int side=-1;side<=1;side+=2){
                var eye=h+V(side*hw*.913f,.24f*hd,.182f*hl);
                float er=hw*(hare?.219f:pig?.116f:.150f);
                mesh.Egg(Head,eye,V(er*.75f,er,er*1.22f),black,8);
                mesh.Egg(Head,eye+V(side*er*.61f,er*.32f,er*.30f),V(er*.23f,er*.20f,er*.23f),ivory,6);
                if(wolf||fox){
                    var cheek=h+V(side*hw*.66f,-.15f*hd,.07f*hl);
                    mesh.Sweep(Head,new[]{cheek,cheek+V(side*.48f*hw,-.16f*hd,-.08f*hl),cheek+V(side*.53f*hw,-.55f*hd,-.23f*hl)},
                        new[]{S(hw*.28f,hd*.38f),S(hw*.20f,hd*.25f),S(.003f,.003f)},new[]{light,light,ivory},7);
                }
                int bone=side<0?EarL:EarR;
                var baseE=h+V(side*hw*.58f,.68f*hd,-hl*.11f);p.piv[bone]=baseE;
                float el=hare?.196f:deer?hl*.67f:pig?.124f:hl*.50f;
                var tip=baseE+V(side*el*(deer?.69f:pig?.72f:.29f),el*(pig?.57f:1f),-el*(hare?.32f:deer?.25f:.11f));
                var mid=Vector3.Lerp(baseE,tip,.45f);
                mesh.Sweep(bone,new[]{baseE,mid,tip},new[]{S(el*.20f,el*.125f),S(el*(deer?.245f:hare?.19f:.23f),el*.12f),S(.003f,.002f)},
                    new[]{fur,hare?fur:Color.Lerp(fur,dark,.24f),hare||fox?black:dark},8);
                Vector3 front=V(0,0,el*.092f);
                mesh.Sweep(bone,new[]{Vector3.Lerp(baseE,mid,.28f)+front,mid+front*1.12f,Vector3.Lerp(mid,tip,.68f)+front*.45f},
                    new[]{S(el*.07f,el*.037f),S(el*.13f,el*.04f),S(.002f,.001f)},new[]{dark,C(0x986f66),dark},6);
                if(deer && variant==0)Antler(mesh,h+V(side*.55f*hw,hd*.81f,-.03f*hl),side,red);
            }
            // The heel of a digitigrade hind leg is visibly behind the toes; hooved forelegs are straight.
            for(int leg=0;leg<4;leg++){
                bool rear=leg>=2;float side=(leg%2==0)?-1:1;
                Vector3 hip=V(side*girth*(pig?.65f:.68f),torso+depth*(rear?.31f:.20f),bodyZ*(rear?-.63f:.57f));
                float sx=hip.x;float legReach=hare&&rear?.13f:0;
                Vector3 knee=V(sx,hip.y*(rear?.52f:.55f),hip.z+(rear?.18f:-.06f)*bodyZ+legReach*.55f);
                Vector3 hock=V(sx,hip.y*(rear?.28f:.19f),hip.z+(rear?-.14f:.014f)*bodyZ-legReach*.24f);
                float pawHt=(deer||pig?.064f:wolf?.061f:fox?.034f:.024f)*(red?1.18f:1f);
                Vector3 ankle=V(sx,pawHt,hip.z+(rear?-.06f:.025f)*bodyZ);
                int upper=Leg0+leg*2,lower=upper+1;p.piv[upper]=hip;p.piv[lower]=knee;
                float r=girth*(rear?(hare?.69f:.58f):pig?.49f:.41f);
                float shin=r*(deer?.35f:.47f);
                mesh.Sweep(upper,new[]{hip+V(0,.08f*shoulder,0),Vector3.Lerp(hip,knee,.48f),knee},
                    new[]{S(r,.99f*r),S(r*.78f,r*.93f),S(shin,shin*1.14f)},new[]{fur,fur,Color.Lerp(fur,dark,.24f)},9);
                Color boot=fox?C(0x362e2b):Color.Lerp(fur,dark,deer?.56f:.38f);
                mesh.Sweep(lower,new[]{knee,hock,ankle},new[]{S(shin,shin*1.14f),S(shin*.80f,shin*.98f),S(shin*.69f,shin*.72f)},
                    new[]{Color.Lerp(fur,dark,.24f),boot,boot},8);
                float footR=girth*(deer?.23f:pig?.23f:hare&&rear?.32f:.27f);
                float footL=footR*(hare&&rear?3.5f:hare?1.65f:deer||pig?1.14f:1.55f);
                // Broad forepaws and long hind paddles on hares; individual dark toes on cloven hooves.
                if(deer||pig)for(int toe=-1;toe<=1;toe+=2)
                    mesh.Profile(lower,V(sx+toe*footR*.29f,.80f*pawHt,ankle.z),new[]{R(-footL*.55f,.01f,footR*.28f,pawHt*.53f),
                        R(.1f*footL,-.12f*pawHt,footR*.39f,pawHt*.68f),R(1.05f*footL,-.30f*pawHt,footR*.33f,pawHt*.49f)},
                        dark,black,8);
                else mesh.Profile(lower,V(sx,.84f*pawHt,ankle.z),new[]{R(-footL*.4f,0,footR*.59f,pawHt*.50f),
                        R(footL*.15f,0,footR*.94f,pawHt*.78f),R(footL*.85f,-pawHt*.19f,footR*.91f,pawHt*.55f),
                        R(footL*1.2f,-pawHt*.34f,footR*.50f,pawHt*.33f)},hare?light:boot,boot,8);
            }
            Vector3 rump=V(0,torso+depth*.45f,-bodyZ*.84f);p.piv[Tail]=rump;
            if(fox||wolf){
                float len=fox?.49f:.57f,thick=fox?.102f:.117f;
                mesh.Sweep(Tail,new[]{rump,rump+V(0,-len*.13f,-len*.24f),rump+V(0,-len*.39f,-len*.55f),
                    rump+V(0,-len*.49f,-len*.79f),rump+V(0,-len*.46f,-len*.93f),rump+V(0,-len*.40f,-len)},
                    new[]{S(thick*.52f,thick*.48f),S(thick*.86f,thick*.89f),S(thick,thick*1.08f),
                    S(thick*.82f,thick*.87f),S(thick*.51f,thick*.55f),S(.008f,.009f)},
                    new[]{fur,fur,fur,fox?Color.Lerp(light,ivory,.40f):fur,fox?ivory:dark,fox?ivory:dark},10);
            }else if(pig){
                mesh.Sweep(Tail,new[]{rump,rump+V(0,-.091f,-.076f),rump+V(.018f,-.17f,-.086f),
                    rump+V(.019f,-.25f,-.062f)},new[]{S(.025f,.023f),S(.016f,.016f),S(.018f,.018f),S(.008f,.007f)},new[]{fur,fur,dark,dark},7);
            }else{
                float len=hare?.071f:red?.19f:.082f;
                mesh.Sweep(Tail,new[]{rump,rump+V(0,len*(hare?.44f:-.28f),-len*.43f),
                    rump+V(0,len*(hare?1f:-.92f),-len*.69f)},new[]{S(len*.30f,len*.31f),S(len*.47f,len*.45f),S(.007f,.007f)},
                    new[]{fur,hare?ivory:fur,ivory},8);
            }
            p.mesh=mesh.Finish(p,s+" "+variant);return p;
        }

        static void Antler(Hide h,Vector3 start,int side,bool stag)
        {
            float k=stag?1f:.47f;
            Vector3 a=start, b=a+V(side*.079f,.16f,-.051f)*k,c=b+V(side*.106f,.19f,-.115f)*k,
                d=c+V(side*.039f,.12f,-.082f)*k,e=d+V(-side*.053f,.111f,.023f)*k;
            Color baseC=C(0x705945),mid=C(0xa58f70),tip=C(0xd0bea1);
            h.Sweep(Head,new[]{a,b,c,d,e},new[]{S(.028f*k,.033f*k),S(.024f*k,.026f*k),S(.017f*k,.019f*k),
                S(.012f*k,.012f*k),S(.002f,.002f)},new[]{baseC,baseC,mid,mid,tip});
            h.Segment(Head,b,b+V(side*.038f,.099f,.102f)*k,.016f*k,.0024f,mid);
            h.Segment(Head,c,c+V(side*.044f,.137f,.079f)*k,.016f*k,.0024f,mid);
            if(stag){
                h.Segment(Head,Vector3.Lerp(c,d,.63f),d+V(side*.109f,.102f,-.009f),.011f,.002f,mid);
                h.Segment(Head,d,d+V(side*.016f,.132f,-.083f),.011f,.002f,mid);
            }
        }

        internal void Pose(WildlifeMood mood,float phase,float speed)
        {
            // Ecology may update distant actors less often. Use its continuous clock, not frame count.
            float dt=lastClock<0?.12f:Mathf.Clamp(phase-lastClock,0,.25f);lastClock=phase;
            float t=phase+offset;bool deer=Deer(species),pig=species==WildlifeSpecies.Boar;
            bool hare=species==WildlifeSpecies.Hare,fox=species==WildlifeSpecies.Fox; bool stock=Farm(species),cow=species==WildlifeSpecies.Cow; pig |= species==WildlifeSpecies.Pig;
            float relax=1-Mathf.Exp(-dt*5.2f), stride=pattern.shoulder;
            float speed01=Mathf.Clamp01(speed/(hare?2.45f:Mathf.Max(1f,3.8f*stride)));
            blendMove=Mathf.Lerp(blendMove,Mathf.Clamp01(speed/Mathf.Max(.20f,stride*.55f)),relax);
            blendForage=Mathf.Lerp(blendForage,mood==WildlifeMood.Forage?1:0,relax);
            blendAlert=Mathf.Lerp(blendAlert,mood==WildlifeMood.Alert?1:0,relax);
            float flying=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.37f,.89f,speed01));
            float hz=Mathf.Lerp(hare?1.64f:pig?1.19f:1.03f,hare?3.25f:pig?2.95f:2.43f,speed01);
            if(cow)hz*=.82f;
            gaitPhase=Mathf.Repeat(gaitPhase+dt*6.283185f*hz,6.283185f);
            float g=gaitPhase, movement=blendMove, hop= hare?Mathf.Max(0,Mathf.Sin(g)):0;
            float bob=movement*stride*(hare?.18f*hop*hop:(.015f+.022f*flying)*(1-Mathf.Cos(2*g))*.5f);
            bones[Body].localPosition=V(0,bob+(.006f*stride*Mathf.Sin(2.1f*t))*(1-movement),0);
            bones[Body].localRotation=Rot(movement*(hare?Mathf.Cos(g)*9f:Mathf.Sin(2*g)*1.5f),0,
                movement*(hare?0:Mathf.Sin(g)*1.45f));
            float idleLook=(1-movement)*(1-blendForage);
            float chew=blendForage*Mathf.Sin(t*(pig?5.7f:3.3f));
            float feed=deer?87f:pig?34f:stock?(cow?77f:81f):hare?38f:49f;
            bones[Neck].localRotation=Rot(blendForage*feed-blendAlert*(deer?12f:9f)
                +chew*(pig?3.2f:1.2f)+movement*(hare?4f:2.4f)*Mathf.Sin(g),
                (4f*Mathf.Sin(t*.64f)+8f*blendAlert*Mathf.Sin(t*1.18f))*idleLook);
            bones[Head].localRotation=Rot((deer?5f:9f)*blendForage+chew*(pig?1.7f:3.7f)
                +1.4f*Mathf.Sin(t*1.28f)-movement*2f*Mathf.Sin(g),
                idleLook*(3f+blendAlert*10f)*Mathf.Sin(t*.87f+.7f));
            for(int i=0;i<2;i++){
                float sign=i==0?-1:1, twitch=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*(i==0?1.06f:.81f)+2*i)),15);
                bones[EarL+i].localRotation=Rot((hare?24f:6f)*movement-7f*blendAlert+4f*chew,
                    sign*(11f*twitch+6f*blendAlert),sign*(-6f*twitch));
            }
            bones[Tail].localRotation=Rot(fox?-12f*movement:hare?9f*Mathf.Sin(g)*movement:3f*Mathf.Sin(t*2.7f),
                Mathf.Sin(g)*movement*(fox?11f:8f)+(cow?19f:5f)*Mathf.Sin(t*1.4f),0);
            for(int i=0;i<4;i++){
                bool rear=i>=2;
                // Diagonals oppose at a trot; at a bound the two fronts reach while the hind pair gathers.
                float angle=g+((i==0||i==3)?0:Mathf.PI);
                float wave=Mathf.Sin(angle);
                float bound=Mathf.Sin(g+(rear?Mathf.PI:0)+(i%2)*.24f);
                float v=Mathf.Lerp(wave,bound,hare?1f:.75f*flying);
                float amp=hare?(rear?38:29):pig?22:32;
                bones[Leg0+i*2].localRotation=Rot(-v*amp*movement*(.66f+.56f*speed01));
                float lift=hare?Mathf.Max(0,Mathf.Cos(g+(rear?Mathf.PI:0))):Mathf.Max(0,-Mathf.Cos(angle));
                float fold=rear?-1:1;
                bones[Leg0+i*2+1].localRotation=Rot(fold*lift*movement*(hare?34f:22f+12f*flying));
            }
        }
    }
}
