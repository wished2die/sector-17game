using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // One shared mesh per uniform; a real skeleton per pawn and one renderer for every moving part.
    // The simulation owns root motion, contacts and visibility; changing pose never allocates.
    internal sealed partial class FactionNpcRig : MonoBehaviour
    {
        internal Transform Root => transform;
        internal Transform Head => importedVisual?importedVisual.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head):joints[2];
        internal FactionNpcRole VisualRole {get; private set;}
        internal bool HasImportedVisual=>importedVisual;
        FactionNpcPresentation importedVisual;
        internal void AttachImportedVisual(FactionNpcRole role)
        {
            VisualRole=role;importedVisual=FactionNpcPresentation.Create(transform,role);
            if(!importedVisual)return;
            var old=GetComponent<SkinnedMeshRenderer>();if(old)old.enabled=false;
            var left=IndustrialArt.Group(joints[4],"Imported hand pose L",new Vector3(0,-.279f,.033f));
            var right=IndustrialArt.Group(joints[6],"Imported hand pose R",new Vector3(0,-.279f,.033f));
            importedVisual.BindPoseGoals(left,right);
            ConfigureImportedHeldDisplay();
        }
        Transform[] joints;
        internal static readonly int[] Parent = { -1,0,1,1,3,1,5,0,7,0,9 };
        internal static readonly Vector3[] Bind = {
            new Vector3(0,.92f,0), new Vector3(0,1.08f,0), new Vector3(0,1.535f,.012f),
            new Vector3(-.25f,1.435f,0),new Vector3(-.27f,1.151f,.012f),
            new Vector3(.25f,1.435f,0),new Vector3(.27f,1.151f,.012f),
            new Vector3(-.118f,.912f,0),new Vector3(-.123f,.485f,.014f),
            new Vector3(.118f,.912f,0),new Vector3(.123f,.485f,.014f)
        };
        static readonly string[] Names={"Pelvis","Thorax","Head","Arm.L","Elbow.L","Arm.R","Elbow.R","Hip.L","Knee.L","Hip.R","Knee.R"};
        internal void Init(Mesh mesh,Material dye,int variant)
        {
            joints=new Transform[Parent.Length];
            for(int i=0;i<joints.Length;i++){
                int p=Parent[i]; joints[i]=IndustrialArt.Group(p<0?transform:joints[p],Names[i],Bind[i]-(p<0?Vector3.zero:Bind[p]));
            }
            float size=1+(((uint)variant%5u)-2f)*.012f;
            transform.localScale=new Vector3(size,size,size);
            var r=gameObject.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh=mesh;
            r.sharedMaterial=dye; r.bones=joints; r.rootBone=joints[0]; r.quality=SkinQuality.Bone1;
            r.localBounds=new Bounds(Vector3.zero,new Vector3(1.6f,2.4f,1.6f));
            SetPose(0,false);
        }
        internal void SetPose(float phaseRadians,bool moving)
        {
            float s=Mathf.Sin(phaseRadians),c=Mathf.Cos(phaseRadians),m=moving?1f:0f;
            joints[0].localPosition=Bind[0]+Vector3.up*(moving?.022f*Mathf.Cos(2*phaseRadians):.004f*s);
            joints[0].localRotation=Quaternion.Euler(0,3.8f*s*m,2*c*m);
            joints[1].localRotation=Quaternion.Euler(moving?3.5f:0,-7f*s*m,-2f*c*m);
            joints[2].localRotation=Quaternion.Euler(-2f+1.5f*c,(moving?3:6)*s,0);
            for(int k=0;k<2;k++){
                float sign=k==0?-1:1, wave=sign*s;int a=3+k*2,l=7+k*2;
                joints[a].localRotation=Quaternion.Euler(-5-23*wave*m,0,sign*8);
                joints[a+1].localRotation=Quaternion.Euler(-15-9*Mathf.Max(0,-wave)*m,0,0);
                joints[l].localRotation=Quaternion.Euler(29*wave*m,0,sign*1.5f);
                joints[l+1].localRotation=Quaternion.Euler(3+34*Mathf.Max(0,-wave)*m,0,0);
            }
            PoseHeld(phaseRadians,moving);if(importedVisual)importedVisual.Pose(moving);
        }
        void OnDestroy(){FactionVisuals.Release();}
    }

    internal static partial class FactionVisuals
    {
        static readonly Dictionary<int,Mesh> cache=new Dictionary<int,Mesh>();
        static int users;
        internal static void Retain(){users++;}
        internal static void Release(){
            if(users<=0 || --users!=0)return;
            foreach(var m in cache.Values)if(m!=null)Object.Destroy(m);
            cache.Clear();
        }
        internal static Material Dye(IndustrialArt a){
            var m=a.Paint("#FFFEFD",.38f,0,Stock.Canvas);
            if(m.HasProperty("_TintByVertex"))m.SetFloat("_TintByVertex",1); return m;
        }
        internal static FactionNpcRig BuildNpc(IndustrialArt art,Transform parent,FactionId faction,int variant,FactionNpcRole role=FactionNpcRole.Legacy)
        {
            int id=(int)faction; Mesh mesh;
            if(!cache.TryGetValue(id,out mesh)){mesh=BakeNpc(faction);cache.Add(id,mesh);}
            var root=IndustrialArt.Group(parent,"Field actor / "+faction,Vector3.zero);
            var rig=root.gameObject.AddComponent<FactionNpcRig>(); Retain(); rig.Init(mesh,Dye(art),variant); rig.Equip(art,Issue(faction,variant));rig.AttachImportedVisual(role);return rig;
        }
        static readonly uint[] Cloth={0x28384E,0x596572,0x697052,0x374D42};
        static readonly uint[] Trouser={0x2B3C52,0x48515B,0xA79776,0x423F37};
        static readonly uint[] Gear={0x252A2D,0x323A42,0xB1AA8B,0x574431};
        static readonly uint[] Trim={0xC6A042,0x8FAFC2,0x8B7655,0x94A87A};
        const uint black=0x202426,rubber=0x343737,steel=0x737B7A,hide=0x584B3C,eye=0xA8CF8E;
        static Vector3 V(float x,float y,float z){return new Vector3(x,y,z);}

        // Geometry is authored in metres, positive Z forward and y=0 at the soles.
        static Mesh BakeNpc(FactionId faction){
            int id=(int)faction; bool f=faction==FactionId.Foundation,g=faction==FactionId.Goc,
                h=faction==FactionId.Chaos,hand=faction==FactionId.SerpentsHand;
            uint cloth=Cloth[id],leg=Trouser[id],gear=Gear[id],trim=Trim[id],boot=h?0x8F8166u:hand?hide:black;
            var b=new Baker(true); b.Joint=0;
            b.Body(V(0,.998f,-.004f),.255f,.208f,.143f,leg);
            b.Body(V(0,1.017f,0),.074f,.221f,.148f,black);
            b.Box(V(0,1.02f,.15f),V(.059f,.045f,.021f),steel);
            if(h||hand){
                // Split tails: the cloth can clear the knees while striding, coat vs asymmetric layered cape.
                for(int s=-1;s<=1;s+=2){
                    float hem=hand?(s<0?.69f:.81f):.69f;
                    b.Section(V(s*.095f,0,-.045f),cloth,12,
                        new Row(hem,.139f,.136f),new Row(.85f,.132f,.156f),new Row(1.09f,.111f,.142f));
                }
            }
            b.Joint=1;
            b.Section(Vector3.zero,cloth,16,new Row(1.015f,.186f,.138f),new Row(1.18f,.205f,.154f),
                new Row(1.397f,.259f,.159f),new Row(1.465f,.224f,.122f),new Row(1.508f,.098f,.088f));
            b.Body(V(0,1.521f,0),.12f,.09f,.084f,hand?0xA07960u:rubber);
            if(!hand){
                b.Section(V(0,0,.032f),gear,g?8:12,new Row(1.075f,.195f,.143f),
                    new Row(1.145f,.218f,.155f),new Row(1.356f,.226f,.157f),new Row(1.423f,.165f,.125f));
                for(int s=-1;s<=1;s+=2){
                    b.Beam(V(s*.169f,1.432f,-.063f),V(s*.147f,1.317f,.164f),.049f,gear);
                    for(int i=0;i<2;i++){
                        float x=s*(.054f+i*.096f);uint pack=f?trim:h?0x9A947Bu:0x505B64u;
                        b.Box(V(x,1.127f,.174f),V(.084f,.126f,.071f),pack);
                        b.Box(V(x,1.169f,.205f),V(.087f,.035f,.023f),f?0xA78B45u:gear);
                        b.Box(V(x,1.142f,.22f),V(.014f,.021f,.009f),black);
                    }
                }
                if(f){
                    b.Section(V(0,0,.146f),0x2E3538,8,new Row(1.216f,.103f,.04f),new Row(1.26f,.173f,.052f),new Row(1.382f,.14f,.041f));
                    b.Box(V(-.103f,1.342f,.194f),V(.059f,.028f,.008f),0xB6B7A9);
                }else if(g){
                    // Broad ceramic shoulder yoke, central signal slab and compact two-rail computer pack.
                    b.Box(V(0,1.32f,.183f),V(.238f,.108f,.041f),0x373F47);
                    for(int k=-1;k<=1;k++)b.Box(V(k*.057f,1.32f,.208f),V(.035f,.013f,.009f),trim);
                    b.Box(V(0,1.255f,-.181f),V(.272f,.286f,.113f),0x38414A);
                    for(int s=-1;s<=1;s+=2)b.Box(V(s*.1f,1.27f,-.247f),V(.027f,.251f,.019f),steel);
                }else{
                    b.Body(V(0,1.259f,-.202f),.374f,.184f,.115f,0x63664C);
                    b.Body(V(0,1.411f,-.214f),.089f,.196f,.128f,0x7B7B5B);
                    for(int s=-1;s<=1;s+=2){
                        b.Box(V(s*.106f,1.255f,-.32f),V(.032f,.255f,.016f),hide);
                        b.Box(V(s*.106f,1.245f,-.332f),V(.044f,.032f,.013f),steel);
                    }
                    b.Beam(V(-.14f,1.395f,.158f),V(-.125f,1.351f,.184f),.017f,0xD4C7A4);
                }
            }else{
                // Short shoulder mantle over the long woven coat, hood seam and diagonal leather book satchel.
                b.Section(V(0,0,-.023f),0x34493E,15,new Row(1.166f,.302f,.19f),new Row(1.355f,.31f,.17f),
                    new Row(1.456f,.235f,.132f),new Row(1.511f,.12f,.115f));
                b.Beam(V(.18f,1.421f,.11f),V(-.17f,1.06f,.164f),.040f,0x836748);
                b.Box(V(-.196f,1.054f,.075f),V(.154f,.145f,.12f),hide);
                b.Box(V(-.19f,1.09f,.141f),V(.153f,.052f,.015f),0x8A734E);
                b.Section(V(-.155f,0,-.03f),0x50664B,11,new Row(.845f,.125f,.123f),new Row(1.20f,.128f,.143f),new Row(1.379f,.133f,.117f));
                b.Beam(V(-.085f,1.322f,.15f),V(-.05f,1.287f,.17f),.018f,trim);
                b.Beam(V(-.05f,1.287f,.17f),V(-.088f,1.255f,.176f),.018f,trim);
            }
            b.Joint=2;
            if(hand){
                b.Section(V(0,0,-.018f),0x34463D,14,new Row(1.497f,.145f,.152f),new Row(1.604f,.156f,.147f),
                    new Row(1.75f,.146f,.136f),new Row(1.822f,.1f,.092f),new Row(1.85f,.039f,.034f));
                b.Body(V(0,1.665f,.083f),.232f,.099f,.097f,0xAE846B);
                b.Body(V(0,1.604f,.117f),.109f,.106f,.079f,0x575A49);
                for(int s=-1;s<=1;s+=2){
                    b.Beam(V(s*.028f,1.7f,.176f),V(s*.077f,1.708f,.154f),.014f,hide);
                    b.Beam(V(s*.098f,1.725f,.128f),V(s*.101f,1.564f,.125f),.031f,cloth);
                }
                b.Body(V(0,1.667f,.171f),.036f,.021f,.028f,0xBD9279);
            }else{
                b.Body(V(0,1.651f,0),.264f,.118f,.121f,rubber);
                b.Section(V(0,0,-.018f),f?black:g?0x4C5862u:0x687053u,g?10:16,
                    new Row(1.68f,.139f,.131f),new Row(1.721f,.147f,.157f),new Row(1.785f,.129f,.141f),
                    new Row(1.817f,.093f,.107f),new Row(1.832f,.052f,.061f));
                if(g){
                    b.Box(V(0,1.677f,.117f),V(.232f,.099f,.069f),0x252D35);
                    b.Box(V(0,1.684f,.155f),V(.201f,.050f,.015f),0x7994A1);
                    for(int s=-1;s<=1;s+=2)b.Box(V(s*.114f,1.629f,.037f),V(.043f,.109f,.088f),gear);
                    b.Box(V(0,1.598f,.123f),V(.118f,.061f,.042f),0x44525B);
                }else{
                    b.Body(V(0,1.631f,.088f),.199f,.112f,.101f,h?0x676E66u:0x393F40u);
                    for(int s=-1;s<=1;s+=2){
                        var e=V(s*.054f,1.674f,.161f);
                        b.Disc(e,V(s*.18f,.06f,1),.048f,.031f,black);
                        b.Disc(e+V(s*.004f,.003f,.019f),V(s*.18f,.06f,1),.035f,.013f,h?0x718082u:eye);
                        b.Beam(e+V(-.017f,.016f,.026f),e+V(-.005f,.023f,.027f),.006f,h?0xADB5ACu:0xE2EDBAu);
                        if(h){
                            var axis=V(s*.8f,-.09f,.6f); var p=V(s*.107f,1.598f,.106f);
                            b.Disc(p,axis,.056f,.083f,0x596057);
                            for(int n=0;n<3;n++)b.Disc(p+axis*(.018f+n*.015f),axis,.059f,.008f,rubber);
                        }
                    }
                    b.Disc(V(0,1.591f,.172f),Vector3.forward,h?.031f:.048f,.037f,black);
                    b.Disc(V(0,1.591f,.195f),Vector3.forward,h?.022f:.034f,.009f,0x646C67);
                }
            }
            for(int k=0;k<2;k++){
                int s=k==0?-1:1;float x=s*.27f;
                b.Joint=3+k*2; b.Body(V(x,1.309f,0),.306f,.073f,.091f,cloth);
                if(f||g)b.Body(V(s*.283f,1.406f,0),.147f,g?.102f:.09f,.117f,gear);
                else b.Body(V(x,1.393f,-.002f),.146f,.086f,.107f,hand?0x455A49u:cloth);
                if(g)b.Box(V(s*.354f,1.387f,.009f),V(.019f,.04f,.072f),trim);
                b.Joint=4+k*2;b.Body(V(x,1.051f,.023f),.257f,.066f,.077f,cloth);
                if(f||g)b.Body(V(x,.996f,.029f),.116f,.069f,.079f,gear);
                b.Body(V(x,.921f,.032f),.078f,.062f,.063f,hand?hide:rubber);
                b.Body(V(x,.872f,.045f),.117f,.048f,.068f,hand?0xA78062u:rubber);
                b.Joint=7+k*2;float lx=s*.123f;
                b.Body(V(lx,.715f,0),.442f,.104f,.124f,leg);
                if(h||g)b.Box(V(lx+s*.093f,.73f,0),V(.044f,.115f,.124f),h?0x938C71u:0x424B52u);
                b.Joint=8+k*2;
                b.Body(V(lx,.33f,.008f),.351f,.079f,.092f,leg);
                if(f||g)b.Body(V(lx,.475f,.073f),.122f,.078f,.052f,gear);
                b.Body(V(lx,.165f,0),.229f,.08f,.099f,boot);
                b.Body(V(lx,.077f,.052f),.129f,.085f,.147f,boot);
                b.Box(V(lx,.026f,.044f),V(.167f,.045f,.277f),h?0x6E6854u:black);
                for(int n=0;n<3;n++)b.Box(V(lx,.109f+n*.029f,.103f-n*.008f),V(.081f,.009f,.019f),h?0xB3A58Bu:rubber);
            }
            return b.Finish("Field uniform / "+faction);
        }

        struct Row {
            internal float y,w,d;
            internal Row(float y,float w,float d){this.y=y;this.w=w;this.d=d;}
        }
        sealed class Baker {
            readonly List<Vector3> pos=new List<Vector3>(5400); readonly List<int> tri=new List<int>(18500);
            readonly List<Color32> col=new List<Color32>(5400); readonly List<BoneWeight> bw;
            internal int Joint;
            internal Baker(bool skin){if(skin)bw=new List<BoneWeight>(5400);}
            int Vertex(Vector3 p,uint c){int i=pos.Count; pos.Add(p);col.Add(new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255));
                if(bw!=null)bw.Add(new BoneWeight{boneIndex0=Joint,weight0=1});return i;}
            void T(int a,int b,int c){tri.Add(a);tri.Add(b);tri.Add(c);}
            internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,uint dye){
                int i=Vertex(a,dye);Vertex(b,dye);Vertex(c,dye);Vertex(d,dye);T(i,i+1,i+2);T(i,i+2,i+3);}
            internal void Box(Vector3 p,Vector3 size,uint c){
                var r=size*.5f;float x=r.x,y=r.y,z=r.z;
                var a=p+V(-x,-y,-z);var b=p+V(x,-y,-z); var d=p+V(-x,y,-z);var e=p+V(x,y,-z);
                var h=p+V(-x,-y,z);var i=p+V(x,-y,z); var j=p+V(-x,y,z);var k=p+V(x,y,z);
                Quad(h,i,k,j,c);Quad(b,a,d,e,c);Quad(i,b,e,k,c);Quad(a,h,j,d,c);Quad(j,k,e,d,c);Quad(a,b,i,h,c);
            }
            internal void Body(Vector3 p,float height,float w,float d,uint c){
                Section(p,c,12,new Row(-height*.5f,w*.69f,d*.68f),new Row(-height*.33f,w*.91f,d*.91f),
                    new Row(height*.17f,w,d),new Row(height*.38f,w*.87f,d*.9f),new Row(height*.5f,w*.58f,d*.61f));
            }
            internal void Section(Vector3 p,uint c,int n,params Row[] rows){
                int start=pos.Count;
                for(int j=0;j<rows.Length;j++)for(int i=0;i<n;i++){
                    var r=rows[j];float a=2*Mathf.PI*i/n;
                    Vertex(p+V(r.w*Mathf.Sin(a),r.y,r.d*Mathf.Cos(a)),c);
                    if(j==0)continue;int lo=start+(j-1)*n+i,ln=start+(j-1)*n+(i+1)%n;T(lo,ln,lo+n);T(ln,ln+n,lo+n);
                }
                int bot=Vertex(p+Vector3.up*rows[0].y,c),top=Vertex(p+Vector3.up*rows[rows.Length-1].y,c);
                int last=start+(rows.Length-1)*n;
                for(int i=0;i<n;i++){int j=(i+1)%n;T(bot,start+j,start+i);T(top,last+i,last+j);}
            }
            internal void Beam(Vector3 a,Vector3 b,float w,uint c){Disc((a+b)*.5f,b-a,w*.5f,(b-a).magnitude,c,7);}
            internal void Disc(Vector3 p,Vector3 axis,float r,float h,uint c,int n=14){
                var rot=Quaternion.FromToRotation(Vector3.up,axis.normalized);int k=pos.Count;
                for(int j=0;j<2;j++)for(int i=0;i<n;i++){
                    float a=2*Mathf.PI*i/n; Vertex(p+rot*V(r*Mathf.Sin(a),(j-.5f)*h,r*Mathf.Cos(a)),c);}
                int bot=Vertex(p-rot*Vector3.up*h*.5f,c),top=Vertex(p+rot*Vector3.up*h*.5f,c);
                for(int i=0;i<n;i++){int j=(i+1)%n;T(k+i,k+j,k+n+i);T(k+j,k+n+j,k+n+i);T(bot,k+j,k+i);T(top,k+n+i,k+n+j);}
            }
            internal Mesh Finish(string name){
                var m=new Mesh{name=name};m.SetVertices(pos);m.SetColors(col);m.SetTriangles(tri,0);
                if(bw!=null){m.boneWeights=bw.ToArray();var bind=new Matrix4x4[FactionNpcRig.Bind.Length];
                    for(int i=0;i<bind.Length;i++)bind[i]=Matrix4x4.Translate(-FactionNpcRig.Bind[i]);m.bindposes=bind;}
                m.RecalculateNormals();m.RecalculateBounds();return m;
            }
        }
    }
}
