using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Bipedal, feathered ground birds. One skinned renderer, no primitive objects or flock physics.
    // Forward +Z; leg and toe joints in metres. Field flock variant 0 is the rooster.
    internal sealed class ChickenFieldRig
    {
        const int Core=0,Neck=1,Head=2,Tail=3,WL=4,WR=5,LL=6,FL=7,LR=8,FR=9,Count=10;
        static readonly string[] Names={"Breast","Hackles","Head and comb","Tail fan","Left wing","Right wing","Left hock","Left toes","Right hock","Right toes"};
        static readonly int[] Parents={-1,Core,Neck,Core,Core,Core,Core,LL,Core,LR};
        sealed class Pattern
        {
            internal Mesh Mesh;internal readonly Vector3[] Pivot=new Vector3[Count];
        }
        static readonly Pattern[] forms=new Pattern[4];
        readonly Transform[] bones=new Transform[Count];
        Pattern p;
        bool cock;
        float offset,last=-1,phase,peck,move,startle;
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Color C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static void Oval(DetailMesh m,Vector3 c,Vector3 r,Color top,Color low,int rings=6,int sides=12)
        {
            Vector3 P(int j,int k) {
                float lat=(float)j/rings*Mathf.PI-.5f*Mathf.PI, angle=k*(Mathf.PI*2/sides);
                return c+Vector3.Scale(r,V(Mathf.Cos(lat)*Mathf.Cos(angle),Mathf.Sin(lat),Mathf.Cos(lat)*Mathf.Sin(angle)));
            }
            for(int j=0;j<rings;j++)for(int k=0;k<sides;k++) {
                var a=P(j,k);var b=P(j,k+1);var h=P(j+1,k);var d=P(j+1,k+1);
                var tone=Color.Lerp(low,top,(j+.5f)/rings);
                if(j>0)m.Tri(a,h,b,tone);
                if(j<rings-1)m.Tri(b,h,d,tone);
            }
        }
        // Three connected double-sided panels per side. The changing spine describes sickle tail feathers.
        static void Feather(DetailMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 end,Vector3 half,Color vane,Color edge)
        {
            var axis=(end-a).normalized;var ridge=Vector3.Cross(axis,half.normalized).normalized*half.magnitude*.19f;
            Vector3 v0=a, l=b+half,r=b-half, q=c+half*.7f,s=c-half*.7f;
            m.Leaf(v0,l,b+ridge,vane);m.Leaf(v0,b+ridge,r,edge);
            m.Leaf(l,q,b+ridge,vane);m.Leaf(q,c+ridge*.7f,b+ridge,vane);
            m.Leaf(b+ridge,c+ridge*.7f,r,edge);m.Leaf(r,c+ridge*.7f,s,edge);
            m.Leaf(q,end,c+ridge*.7f,vane);m.Leaf(c+ridge*.7f,end,s,edge);
        }

        static Pattern Make(int coat)
        {
            bool cock=coat==0;
            var p=new Pattern();
            var d=new DetailMesh[Count];for(int i=0;i<Count;i++)d[i]=new DetailMesh();
            Color back=C(cock?0x97471f:coat==1?0x9a5933:coat==2?0xc0bcb1:0xcf9863);
            Color breast=C(cock?0x253d3b:coat==1?0xc3905e:coat==2?0xd4cabc:0xd9b786);
            Color hackles=C(cock?0xe4a041:coat==1?0xca8554:coat==2?0xdbcdb0:0xf2cc87);
            Color red=C(0xb83a32), bright=C(0xda4c40),horn=C(0xd7b66a), eye=C(0x30271e);
            Color flight=C(cock?0x2d544d:coat==2?0x514f48:0x684331);
            p.Pivot[Core]=V(0,.255f,0);p.Pivot[Neck]=V(0,.299f,.102f);p.Pivot[Head]=V(0,.444f,.139f);
            p.Pivot[Tail]=V(0,.278f,-.155f);
            Oval(d[Core],V(0,.27f,-.022f),V(.143f,.147f,.224f),back,breast);
            Oval(d[Core],V(0,.27f,.087f),V(.127f,.145f,.12f),back,breast);
            Oval(d[Neck],V(0,.369f,.115f),V(.086f,.121f,.085f),hackles,back);
            // Saddle and collar hackles overlap in three asymmetric rows.
            for(int n=0;n<11;n++){
                float a=n*6.28318f/11f;
                Vector3 side=V(Mathf.Sin(a),0,Mathf.Cos(a)),across=V(Mathf.Cos(a),0,-Mathf.Sin(a));
                var begin=V(0,.427f,.115f)+side*.054f;
                Feather(d[Neck],begin,begin+side*.033f+Vector3.down*.038f,begin+side*.039f+Vector3.down*.079f,
                    begin+side*.042f+Vector3.down*(cock?.135f:.106f),across*.018f,hackles,(n%3==0?back:hackles*.76f));
            }

            Oval(d[Head],V(0,.466f,.166f),V(.064f,.067f,.077f),hackles,hackles*.84f);
            // Serrated single comb, larger and more arched on males. Attached to the head bone for pecking.
            for(int n=0;n<5;n++){
                float j=n/4f,h=(cock?.060f:.027f)*(.66f+.34f*Mathf.Sin(j*2.7f));
                float z=.111f+j*.106f;
                var baseP=V(0,.519f+.006f*Mathf.Sin(j*Mathf.PI),z);
                Oval(d[Head],baseP,V(.012f,.018f,.024f),bright,red,4,7);
                d[Head].Stem(baseP,baseP+V(.002f,h,.009f),.013f,.0015f,bright,6);
            }
            for(int s=-1;s<=1;s+=2){
                var cheek=V(.053f*s,.464f,.19f);
                Oval(d[Head],cheek,V(.011f,.027f,.037f),red,red,5,8);
                Oval(d[Head],V(.060f*s,.481f,.183f),V(.008f,.013f,.013f),C(0xe4a759),horn,5,8);
                Oval(d[Head],V(.066f*s,.483f,.186f),V(.006f,.0095f,.0095f),eye,eye,5,8);
                Oval(d[Head],V(.071f*s,.487f,.188f),Vector3.one*.0026f,C(0xf0e3c9),C(0xf0e3c9),4,6);
                Oval(d[Head],V(.019f*s,cock?.419f:.436f,.218f),V(.012f,cock?.041f:.023f,.019f),bright,red,5,8);
            }
            d[Head].Stem(V(0,.466f,.217f),V(0,.452f,.28f),.026f,.003f,horn,7);
            d[Head].Stem(V(0,.447f,.221f),V(0,.452f,.274f),.013f,.002f,C(0xb38a4a),6);

            // Raised staggered rectrices; a rooster adds glossy, longer feathers curving over the tail.
            for(int n=-3;n<=3;n++){
                float u=n/3f;
                var root=V(.016f*n,.291f,-.153f);
                float rise=cock?.19f:.107f;
                var b=root+V(.018f*u,rise*.46f,-.057f);
                var c=root+V(.035f*u,rise*.84f,-.119f);
                var tip=root+V(.051f*u,rise*(1-.18f*Mathf.Abs(u)),-(cock?.205f:.155f)+.024f*Mathf.Abs(u));
                Feather(d[Tail],root,b,c,tip,V(.029f,0,.013f*u),flight,Color.Lerp(flight,back,.22f));
            }
            if(cock)for(int s=-1;s<=1;s+=2)for(int j=0;j<3;j++){
                float o=j*.018f;
                Feather(d[Tail],V(.021f*s,.326f,-.17f),V((.042f+o)*s,.503f-o,-.23f),V((.05f+o)*s,.51f-o,-.32f),
                    V((.073f+o)*s,.31f-o,-.431f+o),V(.021f,0,.006f*s),C(0x27483f),C(0x376354));
            }

            for(int s=-1;s<=1;s+=2){
                int w=s<0?WL:WR, leg=s<0?LL:LR, foot=s<0?FL:FR;
                p.Pivot[w]=V(.105f*s,.322f,.039f);
                Oval(d[w],V(.119f*s,.275f,-.045f),V(.044f,.091f,.138f),back,flight);
                for(int n=0;n<6;n++){
                    float a=n/5f;
                    var root=V((.125f+.011f*a)*s,.32f-.045f*a,.041f-.025f*a);
                    Feather(d[w],root,root+V(.031f*s,-.013f,-.038f),root+V(.030f*s,-.047f,-.103f),
                        root+V(.004f*s,-.060f-.013f*a,-.189f-.027f*a),V(0,.016f,.007f),n%3==0?back:flight,n%2==0?back*.73f:flight*.86f);
                }
                // Bare, scaled tarsus and three forward toes plus a short hallux behind.
                var hip=V(.067f*s,.211f,.016f);var heel=V(.074f*s,.106f,-.014f);var toes=V(.077f*s,.018f,.001f);
                p.Pivot[leg]=hip;p.Pivot[foot]=heel;
                Oval(d[leg],hip+V(0,-.013f,0),V(.040f,.071f,.043f),breast,breast*.85f);
                d[leg].Stem(hip,heel,.023f,.011f,horn,7);
                d[foot].Stem(heel,toes,.0125f,.010f,horn,7);
                for(int n=-1;n<=1;n++){
                    var knuckle=toes+V(n*.018f,0,.034f);
                    var tip=toes+V(n*.038f,-.011f,.072f-Mathf.Abs(n)*.014f);
                    d[foot].Stem(toes,knuckle,.007f,.0047f,horn,6);
                    d[foot].Stem(knuckle,tip,.0047f,.0015f,C(0xa38852),5);
                }
                d[foot].Stem(toes,toes+V(0,-.008f,-.031f),.006f,.0015f,horn,6);
            }

            var parts=new CombineInstance[Count];var weights=new List<BoneWeight>();var bind=new Matrix4x4[Count];
            for(int i=0;i<Count;i++){
                var m=d[i].Finish("Plumage section");parts[i]=new CombineInstance{mesh=m,transform=Matrix4x4.identity};
                var weight=new BoneWeight{boneIndex0=i,weight0=1};for(int j=0;j<m.vertexCount;j++)weights.Add(weight);
                bind[i]=Matrix4x4.Translate(-p.Pivot[i]);
            }
            var mesh=new Mesh{name=cock?"Field rooster / complete":"Field hen / coat "+coat};mesh.CombineMeshes(parts,true,false);
            mesh.bindposes=bind;mesh.boneWeights=weights.ToArray();mesh.RecalculateBounds();
            var bounds=mesh.bounds;bounds.Expand(V(.65f,.50f,.65f));mesh.bounds=bounds;
            for(int i=0;i<Count;i++)Object.Destroy(parts[i].mesh);
            p.Mesh=mesh;return p;
        }

        internal static ChickenFieldRig Build(Transform parent,IndustrialArt art,int variant)
        {
            int coat=variant&3;if(forms[coat]==null||!forms[coat].Mesh)forms[coat]=Make(coat);
            var r=new ChickenFieldRig{p=forms[coat],cock=coat==0};
            r.offset=((uint)variant%967u)/967f*6.28318f;r.phase=r.offset;
            var root=IndustrialArt.Group(parent,r.cock?"Rooster / sickle tail":"Hen / folded feathers",Vector3.zero);
            root.localScale=Vector3.one*(r.cock?1.13f:1)*(.98f+.045f*Mathf.Repeat(r.offset,1f));
            for(int i=0;i<Count;i++) {
                int a=Parents[i];r.bones[i]=IndustrialArt.Group(a<0?root:r.bones[a],Names[i],r.p.Pivot[i]-(a<0?Vector3.zero:r.p.Pivot[a]));
            }
            var ren=root.gameObject.AddComponent<SkinnedMeshRenderer>();
            var tint=art.Paint("#FFFEFC",.413f,0,Stock.Hide);if(tint.HasProperty("_TintByVertex"))tint.SetFloat("_TintByVertex",1);
            ren.sharedMaterial=tint;ren.sharedMesh=r.p.Mesh;ren.bones=r.bones;ren.rootBone=r.bones[Core];ren.localBounds=r.p.Mesh.bounds;
            ren.quality=SkinQuality.Bone1;ren.updateWhenOffscreen=false;ren.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            return r;
        }

        internal void Pose(WildlifeMood mood,float phaseSeconds,float speed)
        {
            float dt=last<0?.12f:Mathf.Clamp(phaseSeconds-last,0,.25f);last=phaseSeconds;
            float t=phaseSeconds+offset,e=1-Mathf.Exp(-7*dt);
            move=Mathf.Lerp(move,Mathf.Clamp01(speed/.62f),e);
            peck=Mathf.Lerp(peck,mood==WildlifeMood.Forage?1:0,e);
            startle=Mathf.Lerp(startle,mood==WildlifeMood.Flee?1:0,e);
            phase=Mathf.Repeat(phase+dt*(6.1f+Mathf.Min(17,speed*5.7f)),6.283185f);
            float step=Mathf.Sin(phase), doubleStep=Mathf.Cos(2*phase);
            float dip=peck*Mathf.Pow(.5f+.5f*Mathf.Sin(4.2f*t+.28f*Mathf.Sin(1.3f*t)),2.3f);
            float scratch=peck*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*1.41f)),5);
            bones[Core].localPosition=p.Pivot[Core]+V(0,move*.020f*(1-doubleStep)-dip*.034f+.0035f*Mathf.Sin(t*2.3f),0);
            bones[Core].localRotation=Quaternion.Euler(13*dip+4*move,0,2.4f*move*step);
            bones[Neck].localRotation=Quaternion.Euler(86*dip+4*move*step-7*startle,12*(1-dip)*Mathf.Sin(t*.91f),0);
            bones[Head].localRotation=Quaternion.Euler(20*dip-5f*move*step,-5*step*move,3*Mathf.Sin(t*1.4f)*(1-dip));
            bones[Tail].localRotation=Quaternion.Euler(-8*dip-3*move*doubleStep,5f*Mathf.Sin(t*1.6f),0);
            for(int s=-1;s<=1;s+=2){
                int leg=s<0?LL:LR,foot=s<0?FL:FR;
                float limb=s*step, flick=s>0?scratch*Mathf.Sin(12*t):0;
                bones[leg].localRotation=Quaternion.Euler(-32*move*limb+flick*25,0,0);
                bones[foot].localRotation=Quaternion.Euler(26*move*Mathf.Max(0,s*Mathf.Cos(phase))-flick*16,0,0);
                float beat=.5f+.5f*Mathf.Sin(29*t+s*.08f);
                bones[s<0?WL:WR].localRotation=Quaternion.Euler(5*startle,-s*startle*(34+25*beat),s*startle*(4+37*beat));
            }
        }
    }
}