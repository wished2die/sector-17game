using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed class FactionBaseRig : MonoBehaviour
    {
        internal Transform Root => transform;
        internal Transform Entry {get; private set;}
        internal Transform[] Spawn {get; private set;}
        internal Transform[] Guard {get; private set;}
        Transform pennant; MeshFilter cloth; FactionId owner; bool hasOwner;
        float change;
        internal void Init(Transform mast, MeshFilter filter, FactionId creator){
            Entry=Pin("Entry",0,6.7f);
            Spawn=new[]{Pin("Spawn A",-2.8f,.8f),Pin("Spawn B",2.8f,.8f),Pin("Spawn C",0,-1.7f),Pin("Spawn D",0,2.25f)};
            Guard=new[]{Pin("Post L",-4.6f,4.35f),Pin("Post R",4.6f,4.35f)};
            pennant=mast;cloth=filter;SetOwner(creator);enabled=false;
        }
        Transform Pin(string label,float x,float z){return IndustrialArt.Group(Root,label,new Vector3(x,.015f,z));}
        internal void SetOwner(FactionId next){
            if(hasOwner&&owner==next)return;
            cloth.sharedMesh=FactionVisuals.Banner(next);
            if(hasOwner){change=0;enabled=true;Animate();}
            owner=next;hasOwner=true;
        }
        void Update(){
            change=Mathf.Min(1,change+Time.deltaTime*1.35f);Animate();if(change>=1)enabled=false;
        }
        void Animate(){
            float d=1-Mathf.SmoothStep(0,1,change);
            pennant.localPosition=new Vector3(2.84f,4.26f-.83f*d,6.37f);
            pennant.localScale=new Vector3(1-.55f*d,1-.16f*d,1);
        }
        internal Mesh StreetMesh;
        void OnDestroy(){if(StreetMesh)Destroy(StreetMesh);FactionVisuals.Release();}
    }

    internal static partial class FactionVisuals
    {
        // Original 17 x 15 m command court stays inside the larger streamed campus.
        // Mark only whole structures rt_: pins, signs, prop meshes and collision shapes are not structures.
        internal static FactionBaseRig BuildBase(IndustrialArt art,Transform parent,FactionId creator,int variant)
        {
            var root=IndustrialArt.Group(parent,"rt_Field base / "+creator,Vector3.zero);
            var rig=root.gameObject.AddComponent<FactionBaseRig>();Retain();
            MakePiece(root,art,creator,0,"rt_Courtyard and entrance");
            MakePiece(root,art,creator,1,"rt_"+new[]{"Intake bunker","Survey module","Salvage workshop","Wayfarer archive"}[(int)creator]);
            MakePiece(root,art,creator,2,"Yard fixtures");
            var pivot=IndustrialArt.Group(root,"Colours hoist",V(2.84f,4.26f,6.37f));
            var mf=pivot.gameObject.AddComponent<MeshFilter>(); pivot.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Dye(art);
            rig.Init(pivot,mf,creator);
            BuildCampus(art,root,creator,rig);
            // Stable world variant rotates the installed wall dial, never changes anchor or collision geometry.
            var dial=IndustrialArt.Group(root,"Survey dial",V(-1.85f,1.77f,6.83f));
            dial.localRotation=Quaternion.Euler(0,0,(variant&7)*45);
            art.Box(dial,"Needle",V(0,.043f,0),V(.019f,.098f,.016f),art.Amber);
            return rig;
        }

        struct Solid{
            internal Vector3 c,d; internal Quaternion q;
            internal Solid(Vector3 center,Vector3 size,Quaternion rotation){c=center;d=size;q=rotation;}
        }
        static readonly Dictionary<int,Solid[]> shapeCollisions=new Dictionary<int,Solid[]>();
        static void MakePiece(Transform parent,IndustrialArt art,FactionId faction,int piece,string label){
            int id=100+(int)faction*4+piece;Mesh mesh;
            if(!cache.TryGetValue(id,out mesh)){
                var c=new WorkshopMesh();
                if(piece==0)Court(c,faction);else if(piece==1)Hall(c,faction);else Yard(c,faction);
                mesh=c.b.Finish(label);cache[id]=mesh;shapeCollisions[id]=c.boxes.ToArray();
            }
            var root=IndustrialArt.Group(parent,label,Vector3.zero);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            Stock stock=faction==FactionId.Foundation?Stock.Masonry:faction==FactionId.SerpentsHand?Stock.Timber:Stock.Steel;
            var mat=art.Paint("#FFFFFC",.48f,0,stock);if(mat.HasProperty("_TintByVertex"))mat.SetFloat("_TintByVertex",1);
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
            // Grouping the compound under the streamed root makes unload remove physics and visuals together.
            foreach(var s in shapeCollisions[id]){
                var o=IndustrialArt.Group(root,"Solid",s.c);o.localRotation=s.q;o.gameObject.layer=8;
                o.gameObject.AddComponent<BoxCollider>().size=s.d;
            }
        }
        sealed class WorkshopMesh{
            internal readonly Baker b=new Baker(false);internal readonly List<Solid> boxes=new List<Solid>();
            internal void Slab(float x,float y,float z,float w,float h,float d,uint tint,bool solid=false){
                var p=V(x,y,z);var size=V(w,h,d);b.Box(p,size,tint);
                if(solid)boxes.Add(new Solid(p,size,Quaternion.identity));
            }
            internal void Slope(Vector3 a,Vector3 z,float w,float thick,uint color,bool solid=false){
                // Box follows its local Z axis along the eave/timber.
                var mid=(a+z)*.5f;var len=(z-a).magnitude;var q=Quaternion.LookRotation(z-a);
                var sz=V(w,thick,len);var r=sz*.5f;
                var p0=mid+q*V(-r.x,-r.y,-r.z);var p1=mid+q*V(r.x,-r.y,-r.z);
                var p2=mid+q*V(r.x,r.y,-r.z);var p3=mid+q*V(-r.x,r.y,-r.z);
                var p4=mid+q*V(-r.x,-r.y,r.z);var p5=mid+q*V(r.x,-r.y,r.z);
                var p6=mid+q*V(r.x,r.y,r.z);var p7=mid+q*V(-r.x,r.y,r.z);
                b.Quad(p4,p5,p6,p7,color);b.Quad(p1,p0,p3,p2,color);b.Quad(p5,p1,p2,p6,color);
                b.Quad(p0,p4,p7,p3,color);b.Quad(p7,p6,p2,p3,color);b.Quad(p0,p1,p5,p4,color);
                if(solid)boxes.Add(new Solid(mid,sz,q));
            }
        }

        static readonly uint[] Wall={0x787C77,0x59666E,0x69674F,0x5D5743};
        static readonly uint[] Frame={0x454947,0x323C46,0x574F43,0x514735};
        static readonly uint[] Roof={0x636C6B,0x404E58,0x686D56,0x4C6052};
        static void Court(WorkshopMesh c,FactionId f){
            int i=(int)f;uint wa=Wall[i],fr=Frame[i],tr=Trim[i];
            c.Slab(0,-.235f,0,17,.47f,15,f==FactionId.SerpentsHand?0x655E48u:0x666762u,true);
            float wallH=f==FactionId.Foundation?1.64f:f==FactionId.Goc?1.36f:f==FactionId.Chaos?1.13f:1.04f;
            for(int s=-1;s<=1;s+=2){
                c.Slab(s*8.15f,wallH*.5f,0,.34f,wallH,14.4f,wa,true);
                c.Slab(s*5.08f,wallH*.5f,6.8f,6.42f,wallH,.33f,wa,true);
                c.Slab(s*5.08f,wallH+.035f,6.8f,6.45f,.085f,.41f,fr);
                for(int n=-1;n<=1;n++)c.Slab(s*8.15f,wallH*.5f,n*5.6f,.46f,wallH+.18f,.42f,fr);
                c.Slab(s*1.99f,1.18f,6.61f,.38f,2.36f,.42f,fr,true);
                c.Slab(s*1.99f,1.83f,6.845f,.253f,.239f,.045f,tr);
                for(int n=0;n<3;n++)c.Slab(s*(2.92f+n*1.74f),wallH*.51f,6.987f,.062f,wallH*.84f,.03f,fr);
            }
            c.Slab(0,wallH*.5f,-7.12f,16.58f,wallH,.34f,wa,true);
            c.Slab(2.75f,2.19f,6.37f,.12f,4.38f,.12f,steel,true);
            c.b.Disc(V(2.75f,4.4f,6.37f),Vector3.up,.088f,.10f,tr);
            if(f==FactionId.Foundation){
                c.Slab(0,2.99f,6.61f,4.38f,.39f,.66f,wa,true);
                for(int s=-1;s<=1;s+=2)c.Slab(s*1.99f,2.54f,6.61f,.40f,.48f,.45f,fr,true);
                for(int k=-3;k<=3;k++)c.Slab(k*.24f,2.96f,6.955f,.13f,.073f,.04f,tr);
            }else if(f==FactionId.Goc){
                for(int s=-1;s<=1;s+=2){
                    c.b.Beam(V(s*1.99f,2.33f,6.61f),V(s*1.27f,3.04f,6.61f),.15f,fr);
                    c.b.Disc(V(s*1.99f,2.37f,6.61f),Vector3.up,.15f,.12f,tr);
                }
                c.b.Beam(V(-1.32f,3.02f,6.61f),V(1.32f,3.02f,6.61f),.16f,steel);
            }else if(f==FactionId.Chaos){
                for(int s=-1;s<=1;s+=2)c.b.Beam(V(s*1.98f,2.23f,6.61f),V(s*3.18f,1.1f,6.61f),.13f,0x776747);
                c.Slab(-2.01f,2.55f,6.64f,.7f,.42f,.07f,0x7B7355);
                c.b.Beam(V(-2.24f,2.44f,6.69f),V(-1.79f,2.65f,6.69f),.05f,tr);
            }else{
                for(int s=-1;s<=1;s+=2){
                    c.b.Beam(V(s*1.99f,2.28f,6.61f),V(s*1.35f,3.08f,6.63f),.16f,fr);
                    c.b.Beam(V(s*1.38f,3.05f,6.63f),V(0,3.55f,6.6f),.12f,fr);
                    c.b.Beam(V(s*1.68f,2.67f,6.62f),V(s*1.97f,3.12f,6.57f),.071f,0x766B4C);
                }
                c.b.Disc(V(0,3.34f,6.61f),Vector3.forward,.21f,.1f,0x79916B,12);
            }
        }

        static void Hall(WorkshopMesh c,FactionId f){
            int i=(int)f;uint wa=Wall[i],fr=Frame[i],ro=Roof[i],tr=Trim[i];
            // Front door centred on x=0 at z=-2.6. Sill is flush with the common floor.
            const float back=-6.66f,front=-2.65f,center=-4.655f;float h=f==FactionId.Foundation?2.54f:f==FactionId.Goc?2.84f:2.41f;
            c.Slab(0,h*.5f,back,11.38f,h,.21f,wa,true);
            for(int s=-1;s<=1;s+=2){
                c.Slab(s*5.58f,h*.5f,center,.22f,h,4.22f,wa,true);
                // Open observation slit: sill and lintel have actual separate colliders.
                c.Slab(s*3.38f,.544f,front,4.48f,1.09f,.24f,wa,true);
                c.Slab(s*3.38f,(h+1.79f)*.5f,front,4.48f,h-1.79f,.24f,wa,true);
                for(int k=0;k<3;k++)c.Slab(s*(1.22f+k*2.15f),1.443f,front,.18f,.72f,.24f,fr,true);
                c.Slab(s*1.18f,1.16f,front+.16f,.12f,2.31f,.12f,fr);
                c.Slab(s*3.38f,1.089f,front,4.52f,.09f,.37f,fr);
            }
            c.Slab(0,(h+2.19f)*.5f,front,2.36f,h-2.19f,.24f,fr,true);
            if(f==FactionId.Foundation){
                c.Slab(0,h+.16f,center,11.69f,.32f,4.64f,ro,true);
                for(int s=-1;s<=1;s+=2){
                    c.Slab(s*4.75f,1.3f,front+.17f,.43f,2.6f,.5f,wa,true);
                    c.Slab(s*4.74f,2.29f,front+.43f,.31f,.12f,.032f,tr);
                    c.Slab(s*3.94f,3.03f,center,1.7f,.42f,1.13f,fr,true);
                    for(int n=0;n<6;n++)c.Slab(s*3.94f+(n-2.5f)*.24f,3.25f,center,.11f,.06f,1.02f,0x87908B);
                }
                c.Slab(0,2.41f,-2.36f,1.46f,.28f,.09f,black);
                c.Slab(0,2.42f,-2.30f,.94f,.065f,.035f,0xCDC8AA);
            }else if(f==FactionId.Goc){
                c.Slab(0,h+.095f,center,11.64f,.19f,4.58f,ro,true);
                for(int s=-1;s<=1;s+=2)for(int n=0;n<4;n++){
                    float x=s*(1.51f+n*1.15f);
                    c.Slab(x,h+.23f,center,.09f,.19f,4.43f,0x82919A);
                    c.Slab(x,.57f,front+.14f,.065f,1.01f,.075f,fr);
                }
                c.Slab(-3.64f,h+.46f,center,.37f,.64f,.33f,fr,true);
                var p=V(-3.64f,h+1.11f,center);var axis=V(.25f,.53f,.8f).normalized;
                c.b.Disc(p,axis,.83f,.18f,0x5E717D,18);
                c.b.Disc(p+axis*.106f,axis,.73f,.055f,0x95A5AA,18);
                c.b.Beam(p+V(-.5f,0,0),p+axis*.71f,.045f,fr);
                c.b.Beam(p+V(.5f,0,0),p+axis*.71f,.045f,fr);
                c.b.Disc(p+axis*.72f,axis,.078f,.16f,tr);
            }else if(f==FactionId.Chaos){
                float a=h+.03f,z=h+.65f;
                c.Slope(V(0,a,-2.12f),V(0,z,-6.99f),11.72f,.14f,ro,true);
                for(int n=0;n<24;n++){
                    float x=-5.59f+n*.485f;
                    c.Slope(V(x,a+.084f,-2.12f),V(x,z+.084f,-6.99f),.08f,.055f,(n%4==0)?0x8B816Cu:0x777960u);
                }
                for(int s=-1;s<=1;s+=2)c.Slab(s*5.57f,h+.23f,-6.58f,.18f,.51f,.18f,fr);
                c.b.Disc(V(4.41f,3.17f,-5.7f),Vector3.up,.187f,1.14f,0x6B5C4E);
                c.b.Disc(V(4.41f,3.75f,-5.7f),Vector3.up,.233f,.084f,0x514D43);
                for(int n=0;n<9;n++)c.Slab(-5.2f+n*.47f,.58f,front+.14f,.33f,1.02f,.056f,n%2==0?0x746B55u:0x69674Fu);
            }else{
                float e=h-.04f,r=h+1.21f;
                c.Slope(V(0,e,-2.04f),V(0,r,center),11.72f,.145f,ro,true);
                c.Slope(V(0,r,center),V(0,e,-7.01f),11.72f,.145f,ro,true);
                for(int n=-4;n<=4;n++){
                    float x=n*1.35f;c.b.Beam(V(x,e+.08f,-2.04f),V(x,r+.08f,center),.081f,0x656F54);
                }
                c.b.Beam(V(-5.87f,r+.08f,center),V(5.87f,r+.08f,center),.139f,fr);
                for(int s=-1;s<=1;s+=2){
                    c.b.Beam(V(s*5.6f,h,front),V(s*5.6f,r,center),.13f,fr);
                    c.b.Beam(V(s*5.6f,r,center),V(s*5.6f,h,back),.13f,fr);
                    c.Slab(s*3.63f,1.43f,front+.04f,.05f,.64f,.08f,tr);
                    c.b.Beam(V(s*3.63f,1.13f,front+.05f),V(s*4.41f,1.77f,front+.05f),.048f,tr);
                }
            }
            // Furnished interior with standing clearance both at the doorway and down the centre.
            for(int s=-1;s<=1;s+=2){
                float x=s*3.54f;
                if(f==FactionId.SerpentsHand){
                    c.Slab(x,1.04f,-6.25f,2.67f,2.08f,.47f,fr,true);
                    for(int n=0;n<3;n++){
                        c.Slab(x,.39f+n*.58f,-5.98f,2.69f,.075f,.29f,0x927951);
                        for(int k=0;k<11;k++){
                            uint[] covers={0x726652,0x72795D,0x8E765C,0x514F52};
                            float bh=.27f+.038f*((k+n)%4);
                            c.Slab(x-1.17f+.221f*k,.44f+n*.58f+bh*.5f,-5.953f,.141f,bh,.19f,covers[(n+k)%4]);
                        }
                    }
                }else{
                    c.Slab(x,.42f,-5.86f,2.21f,.84f,.79f,fr,true);
                    c.Slab(x,.87f,-5.86f,2.28f,.085f,.86f,wa);
                    if(f==FactionId.Chaos){
                        c.Slab(x,.99f,-5.98f,.7f,.17f,.34f,0x80775F);
                        c.b.Disc(V(x+.7f,1.08f,-5.95f),Vector3.up,.12f,.3f,steel);
                    }else{
                        c.Slab(x,1.21f,-6.11f,1.17f,.55f,.13f,black);
                        c.Slab(x,1.23f,-6.033f,1.02f,.34f,.021f,f==FactionId.Foundation?0x718D79u:0x7B9CAFu);
                        for(int n=0;n<3;n++)c.Slab(x-.3f,1.12f+n*.083f,-6.016f,.27f+n*.08f,.022f,.013f,0xB6C2AB);
                    }
                }
            }
        }

        static void Yard(WorkshopMesh c,FactionId f){
            int i=(int)f; uint wa=Wall[i],fr=Frame[i],tr=Trim[i];
            if(f==FactionId.Foundation){
                // Interlocking black-and-yellow transit cases, separate from the open navigation lane.
                for(int s=-1;s<=1;s+=2){
                    c.Slab(s*6.66f,.49f,.75f,1.65f,.98f,1.14f,fr,true);
                    c.Slab(s*6.66f,1.02f,.75f,1.69f,.09f,1.17f,wa);
                    for(int n=-1;n<=1;n+=2)c.Slab(s*6.66f+n*.52f,.51f,1.33f,.081f,.81f,.029f,tr);
                }
            }else if(f==FactionId.Goc){
                c.Slab(6.75f,.63f,.79f,1.53f,1.26f,1.34f,fr,true);
                for(int n=0;n<5;n++)c.Slab(6.75f,.33f+.155f*n,1.47f,1.12f,.057f,.044f,wa);
                c.Slab(-6.66f,1.61f,.65f,.22f,3.22f,.22f,fr,true);
                for(int n=0;n<4;n++)c.b.Beam(V(-6.66f-(.53f-.086f*n),2.52f+.26f*n,.65f),V(-6.66f+(.53f-.086f*n),2.52f+.26f*n,.65f),.071f,steel);
            }else if(f==FactionId.Chaos){
                for(int s=-1;s<=1;s+=2)for(int n=0;n<2;n++){
                    float x=s*(6.09f+.89f*n);var p=V(x,.57f,.76f);c.b.Disc(p,Vector3.up,.397f,1.14f,n==0?wa:0x6F5C47);
                    for(int k=0;k<3;k++)c.b.Disc(p+Vector3.up*((k-1)*.39f),Vector3.up,.41f,.054f,fr);
                    c.boxes.Add(new Solid(p,V(.74f,1.14f,.74f),Quaternion.identity));
                }
            }else{
                for(int s=-1;s<=1;s+=2){
                    float x=s*6.44f;c.Slab(x,.62f,.72f,1.61f,1.24f,.83f,fr,true);
                    c.Slab(x,1.29f,.72f,1.72f,.09f,.93f,0x877557);
                    for(int n=0;n<3;n++)c.Slab(x-.29f,1.36f+n*.078f,.7f,.49f,.069f,.34f,(n%2==0)?0x768469u:0x9E8769u);
                    c.b.Disc(V(x+.47f,1.51f,.74f),Vector3.up,.104f,.32f,0xAD986A);
                }
            }
        }

        static readonly uint[] Bunting={0x263344,0x435463,0x616547,0x314C3C};
        static readonly uint[] Badge={0xE2DDC9,0xADC9DB,0xDFD4AD,0xC2C59B};
        static float Ripple(float x){return .069f*Mathf.Sin(4.6f*x)+.028f*Mathf.Sin(8*x);}
        internal static Mesh Banner(FactionId f){
            int key=200+(int)f;Mesh m;if(cache.TryGetValue(key,out m))return m;
            var b=new Baker(false);uint cloth=Bunting[(int)f],ink=Badge[(int)f];
            const int strips=16; const float W=1.81f;
            for(int i=0;i<strips;i++){
                float a=W*i/strips,z=W*(i+1)/strips;
                float ga=-.053f*Mathf.Sin(a*1.74f),gz=-.053f*Mathf.Sin(z*1.74f);
                var q=V(a,ga-1.07f,Ripple(a));var r=V(z,gz-1.07f,Ripple(z));var s=V(z,gz,Ripple(z));var t=V(a,ga,Ripple(a));
                b.Quad(q,r,s,t,cloth);b.Quad(r,q,t,s,cloth);
            }
            // Sewn insignia on both faces. Segment all strokes along the same waved plane.
            for(int face=-1;face<=1;face+=2){
                var o=V(.89f,-.58f,0);
                if(f==FactionId.Foundation){
                    for(int n=0;n<18;n++){
                        float a=n*Mathf.PI/9,z=(n+1)*Mathf.PI/9;
                        Stroke(b,o,.242f*Mathf.Sin(a),.242f*Mathf.Cos(a),.242f*Mathf.Sin(z),.242f*Mathf.Cos(z),.046f,ink,face);}
                    for(int n=0;n<3;n++){
                        float a=n*2*Mathf.PI/3,dx=Mathf.Sin(a),dy=Mathf.Cos(a);
                        Stroke(b,o,dx*.376f,dy*.376f,dx*.15f,dy*.15f,.043f,ink,face);
                        Stroke(b,o,dx*.15f,dy*.15f,dx*.216f+dy*.071f,dy*.216f-dx*.071f,.04f,ink,face);
                        Stroke(b,o,dx*.15f,dy*.15f,dx*.216f-dy*.071f,dy*.216f+dx*.071f,.04f,ink,face);
                    }
                }else if(f==FactionId.Goc){
                    for(int n=0;n<8;n++){
                        float a=n*Mathf.PI/4,z=(n+1)*Mathf.PI/4;
                        float r=n%2==0?.373f:.106f,l=n%2==0?.106f:.373f;
                        Stroke(b,o,Mathf.Sin(a)*r,Mathf.Cos(a)*r,Mathf.Sin(z)*l,Mathf.Cos(z)*l,.048f,ink,face);
                    }
                    Stroke(b,o,-.46f,0,.46f,0,.024f,ink,face);
                }else if(f==FactionId.Chaos){
                    Stroke(b,o,-.37f,-.26f,-.055f,.30f,.067f,ink,face);Stroke(b,o,-.055f,.30f,.32f,-.26f,.067f,ink,face);
                    Stroke(b,o,-.13f,-.065f,.12f,.139f,.064f,ink,face);Stroke(b,o,.12f,.139f,.035f,-.056f,.064f,ink,face);
                    Stroke(b,o,.035f,-.056f,.237f,.007f,.064f,ink,face);
                }else{
                    Stroke(b,o,-.14f,-.04f,-.096f,-.21f,.082f,ink,face);Stroke(b,o,-.096f,-.21f,.03f,-.30f,.076f,ink,face);
                    Stroke(b,o,.03f,-.30f,.149f,-.209f,.076f,ink,face);Stroke(b,o,.149f,-.209f,.194f,.093f,.065f,ink,face);
                    for(int k=0;k<3;k++)Stroke(b,o,-.12f+.095f*k,-.078f,-.174f+.119f*k,.18f+.061f*(k%2),.052f,ink,face);
                    Stroke(b,o,-.25f,-.12f,.105f,.034f,.046f,ink,face);Stroke(b,o,.105f,.034f,-.044f,.19f,.047f,ink,face);Stroke(b,o,-.044f,.19f,.178f,.32f,.048f,ink,face);
                }
            }
            m=b.Finish("Raised colours / "+f);cache[key]=m;return m;
        }
        static void Stroke(Baker b,Vector3 o,float ax,float ay,float bx,float by,float width,uint ink,int side){
            Vector2 a=new Vector2(o.x+ax,o.y+ay),z=new Vector2(o.x+bx,o.y+by);
            int steps=Mathf.Max(1,Mathf.CeilToInt((z-a).magnitude/.075f));
            Vector2 n=new Vector2(-(z.y-a.y),z.x-a.x).normalized*(width*.5f);
            for(int j=0;j<steps;j++){
                var p=Vector2.Lerp(a,z,(float)j/steps);var q=Vector2.Lerp(a,z,(float)(j+1)/steps);
                var p0=Thread(p-n,side);var p1=Thread(q-n,side);var p2=Thread(q+n,side);var p3=Thread(p+n,side);
                if(side>0)b.Quad(p0,p1,p2,p3,ink);else b.Quad(p3,p2,p1,p0,ink);
            }
        }
        static Vector3 Thread(Vector2 p,int side){return V(p.x,p.y,Ripple(p.x)+side*.012f);}
    }
}
