using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Geometry only; the MetroRide owns camera, station coordinates and traversal.
    // Rail axis +Z. One shared coach mesh and one shared 8m tunnel mesh per world palette.
    internal static class MetroArt
    {
        internal const float BayLength=8f;
        internal static readonly Vector3 SeatEye=new Vector3(-.48f,1.49f,0);
        const int Steel=0,Blue=1,Stripe=2,Wall=3,Lower=4,Floor=5,Seat=6,Lamp=7,Rust=8,Glass=9,
            Lining=10,Joint=11,Track=12,Signal=13,Wet=14,Yellow=15;
        static readonly ConditionalWeakTable<IndustrialArt,Depot> depots=new ConditionalWeakTable<IndustrialArt,Depot>();
        static readonly Vector3 R=Vector3.right,U=Vector3.up,F=Vector3.forward;
        static Material glass;
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);

        internal static void BuildCoach(IndustrialArt art,Transform parent)
        {
            var depot=depots.GetValue(art,a=>new Depot(a));
            if(depot.Coach==null)depot.Coach=CoachMesh().Finish("Электровагон · кабина и салон",depot.Materials,out depot.CoachPaint,keepCpuData:true);
            Mount(parent,"Электровагон · салон",depot.Coach,depot.CoachPaint,depot);
            var ambient=art.Lamp(parent,V(0,2.01f,.75f),new Color(.83f,.90f,.83f),5.65f,.73f);
            ambient.name="Свет салона метро";ambient.renderMode=LightRenderMode.Auto;
            IndustrialArt.Group(parent,"Сиденье у окна",SeatEye);
        }
        internal static void BuildTunnelBay(IndustrialArt art,Transform parent)
        {
            var depot=depots.GetValue(art,a=>new Depot(a));
            if(depot.Tunnel==null)depot.Tunnel=TunnelMesh().Finish("Тюбинги, пути и кабель-канал",depot.Materials,out depot.TunnelPaint);
            var node=Mount(parent,"Тоннель · 8 м",depot.Tunnel,depot.TunnelPaint,depot);
            var r=node.GetComponent<MeshRenderer>();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        }

        static GameObject Mount(Transform parent,string name,Mesh mesh,Material[] materials,Depot depot)
        {
            var node=IndustrialArt.Group(parent,name,Vector3.zero).gameObject;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.AddComponent<MeshRenderer>().sharedMaterials=materials;
            depot.Refs++;
            node.AddComponent<MetroArtLease>().Depot=depot;
            return node;
        }

        internal sealed class Depot
        {
            readonly IndustrialArt art;
            internal readonly Material[] Materials;
            internal Mesh Coach,Tunnel;
            internal Material[] CoachPaint,TunnelPaint;
            internal int Refs;
            internal Depot(IndustrialArt art)
            {
                this.art=art;
                if(glass==null){
                    var shader=Resources.Load<Shader>("Sector17/VehicleGlass");
                    if(shader!=null){glass=new Material(shader){name="Стекло электропоезда"};glass.SetColor("_Tint",new Color(.37f,.50f,.46f,.075f));}
                }
                Materials=new[]{
                    art.Paint("#333D3D",.63f,.11f),art.Paint("#436F83",.53f,.12f,Stock.Enamel),
                    art.Paint("#B3C0B2",.52f,.18f,Stock.Enamel),art.Paint("#ADA88F",.55f,.29f,Stock.Enamel),
                    art.Paint("#827963",.71f,.24f,Stock.Timber),art.Paint("#615D51",.69f,.14f,Stock.Rubber),
                    art.Paint("#696651",.64f,.21f,Stock.Canvas),art.Paint("#DDD6AA",.29f,.92f,Stock.Enamel),
                    art.Paint("#664C3D",.79f,.10f),glass!=null?glass:art.Paint("#6B8483",.47f,.20f,Stock.Enamel),
                    art.Paint("#666862",.77f,.115f,Stock.Masonry),art.Paint("#424740",.85f,.17f,Stock.Masonry),
                    art.Paint("#535852",.77f,.16f),art.Paint("#86AA92",.48f,.78f),art.Paint("#484C3C",.84f,.13f,Stock.Masonry),
                    art.Paint("#D7AD6D",.47f,.50f,Stock.Enamel)
                };
            }
            internal void Release()
            {
                if(--Refs!=0)return;
                if(Coach!=null)Object.Destroy(Coach);
                if(Tunnel!=null)Object.Destroy(Tunnel);
                depots.Remove(art);
            }
        }

        static MetroBatch CoachMesh()
        {
            var b=new MetroBatch();
            void B(float x,float y,float z,float w,float h,float l,int m)
                =>b.Box(V(x,y,z),V(w,h,l),Quaternion.identity,m);
            void Bar(Vector3 a,Vector3 c,float d,int m)=>b.Bar(a,c,d,m);
            const float edge=1.43f;
            // Underframe and captured bogies are below the no-collision walk-through car shell.
            B(0,-.24f,0,2.51f,.28f,9.78f,Steel);
            B(0,-.060f,0,2.78f,.15f,9.61f,Floor);
            B(0,.021f,0,1.22f,.039f,8.52f,Lower);
            B(0,-.44f,2.93f,2.06f,.46f,1.56f,Steel);
            B(0,-.44f,-2.93f,2.06f,.46f,1.56f,Steel);
            B(0,-.44f,.13f,1.91f,.38f,2.83f,Wet);
            for(int s=-1;s<=1;s+=2){
                for(int end=-1;end<=1;end+=2){
                    for(int i=-1;i<=1;i+=2){
                        float z=end*2.96f+i*.53f;
                        b.Round(V(s*.77f,-.49f,z),V(s*1.04f,-.49f,z),.36f,Steel,12);
                        b.Round(V(s*1.04f,-.49f,z),V(s*1.11f,-.49f,z),.185f,Track,10);
                    }
                    B(s*1.08f,-.372f,end*2.96f,.16f,.21f,1.54f,Rust);
                }
                B(s*1.299f,-.218f,0,.137f,.166f,9.45f,Blue);
            }

            B(0,2.355f,0,2.49f,.142f,9.61f,Wall);
            B(0,2.456f,0,2.13f,.106f,9.81f,Blue);
            for(int s=-1;s<=1;s+=2){
                b.Box(V(s*1.204f,2.365f,0),V(.51f,.151f,9.77f),Quaternion.Euler(0,0,-s*19),Blue);
                B(s*edge,2.172f,0,.134f,.342f,9.66f,Blue);
                B(s*(edge-.092f),2.157f,0,.066f,.311f,9.53f,Wall);
                B(s*(edge+.056f),2.283f,0,.029f,.092f,9.44f,Stripe);
                for(int window=-1;window<=1;window++){
                    float z=window*2.74f;
                    SideSeat(s,z);
                    SideWindow(s,z);
                }
                for(int i=-1;i<=1;i+=2)Doors(s,i*1.37f);
                for(int i=-1;i<=1;i+=2){
                    B(s*edge,.971f,i*4.29f,.135f,2.01f,1.00f,Blue);
                    B(s*edge,1.029f,i*3.615f,.136f,2.057f,.371f,Blue);
                    B(s*(edge-.082f),1.032f,i*4.27f,.054f,2.06f,.98f,Wall);
                }

                // Ceiling hang rails and grab handles stay to the sides of the uninterrupted central aisle.
                float x=s*.86f;
                Bar(V(x,2.115f,-3.79f),V(x,2.115f,3.79f),.055f,Stripe);
                for(int j=0;j<7;j++){
                    float z=-3.52f+j*1.17f;
                    Bar(V(x,2.137f,z),V(x,1.983f,z),.034f,Steel);
                    Bar(V(x,1.984f,z-.082f),V(x,1.984f,z+.088f),.046f,Stripe);
                }
                for(int j=-1;j<=1;j+=2){
                    float z=j*1.37f;
                    Bar(V(s*.942f,.051f,z-.482f),V(s*.942f,2.271f,z-.482f),.058f,Stripe);
                    Bar(V(s*1.229f,1.042f,z-.632f),V(s*1.228f,1.88f,z-.632f),.048f,Stripe);
                }
                // Stops and transfer line diagrams above both door banks, rendered with enamel strips.
                B(s*(edge-.13f),2.116f,-1.37f,.055f,.193f,1.031f,Wall);
                B(s*(edge-.172f),2.11f,-1.37f,.022f,.028f,.833f,Blue);
                for(int i=0;i<5;i++)B(s*(edge-.188f),2.11f,-1.73f+i*.18f,.024f,.062f,.052f,i==1?Signal:Stripe);
                B(s*(edge-.13f),2.116f,1.37f,.055f,.193f,1.031f,Wall);
                B(s*(edge-.177f),2.11f,1.37f,.026f,.027f,.836f,Blue);
                for(int i=0;i<5;i++)B(s*(edge-.190f),2.11f,1.01f+i*.18f,.025f,.058f,.047f,i==3?Signal:Stripe);
            }

            for(int k=-1;k<=1;k++){
                float z=k*2.51f;
                B(0,2.244f,z,.473f,.129f,1.139f,Steel);
                B(0,2.161f,z,.377f,.053f,.968f,Lamp);
            }
            End(-1);End(1);
            return b;

            void SideSeat(int s,float z)
            {
                B(s*1.163f,.267f,z,.399f,.353f,1.144f,Lower);
                for(int i=-1;i<=1;i++){
                    float zz=z+i*.345f;
                    B(s*1.067f,.462f,zz,.535f,.150f,.332f,Seat);
                    b.Box(V(s*1.303f,.755f,zz),V(.149f,.448f,.337f),Quaternion.Euler(0,0,s*-11),Seat);
                    B(s*1.228f,.970f,zz,.160f,.085f,.327f,Lower);
                }
                Bar(V(s*.827f,.501f,z-.551f),V(s*.827f,.751f,z-.551f),.040f,Stripe);
                Bar(V(s*.827f,.501f,z+.551f),V(s*.827f,.751f,z+.551f),.040f,Stripe);
            }

            void SideWindow(int s,float z)
            {
                float x=s*edge;
                B(x,.526f,z,.146f,1.061f,1.515f,Blue);
                B(s*(edge-.09f),.559f,z,.065f,1.03f,1.48f,Lower);
                B(s*(edge+.064f),.970f,z,.032f,.136f,1.55f,Stripe);
                B(x,1.950f,z,.146f,.158f,1.56f,Blue);
                B(x,1.532f,z-.753f,.139f,.886f,.112f,Steel);
                B(x,1.532f,z+.753f,.139f,.886f,.112f,Steel);
                B(x,1.091f,z,.165f,.081f,1.55f,Steel);
                B(x,1.905f,z,.165f,.081f,1.55f,Steel);
                B(s*(edge-.07f),1.584f,z,.051f,.688f,.055f,Steel);
                var a=V(x,1.127f,z-.70f);var c=V(x,1.87f,z+.70f);
                if(s>0 || z!=0)b.GlassQuad(a,V(x,1.87f,a.z),c,V(x,a.y,c.z),s*R);
                // Open glazing on the hero side centre leaves a clear outside view on the old sealed train.
                B(s*(edge-.128f),1.216f,z+.175f,.061f,.081f,.209f,Stripe);
            }

            void Doors(int s,float z)
            {
                float x=s*edge;
                B(x,.548f,z,.148f,1.093f,1.185f,Blue);
                B(s*(edge-.092f),.562f,z,.059f,1.04f,1.16f,Wall);
                B(s*(edge+.076f),.905f,z,.024f,.091f,1.163f,Stripe);
                B(x,1.969f,z,.160f,.16f,1.22f,Blue);
                B(x,1.569f,z-.571f,.145f,.854f,.135f,Blue);
                B(x,1.569f,z+.571f,.145f,.854f,.135f,Blue);
                B(x,1.565f,z,.173f,.84f,.107f,Steel);
                B(x,1.120f,z,.180f,.086f,1.216f,Steel);
                var a=V(x,1.162f,z-.493f);var c=V(x,1.885f,z+.493f);
                b.GlassQuad(a,V(x,1.885f,a.z),c,V(x,a.y,c.z),s*R);
                B(s*(edge-.103f),.783f,z,.064f,.19f,.104f,Steel);
                B(s*(edge-.183f),.036f,z,.43f,.063f,1.267f,Yellow);
            }

            void End(int sign)
            {
                float z=sign*4.76f;
                B(0,.445f,z,2.76f,.915f,.211f,Blue);
                B(0,.771f,z+sign*.118f,2.58f,.185f,.048f,Stripe);
                B(0,2.247f,z,2.66f,.314f,.282f,Blue);
                B(-1.18f,1.57f,z,.452f,1.386f,.252f,Blue);
                B(1.18f,1.57f,z,.452f,1.386f,.252f,Blue);
                B(0,1.496f,z,.194f,1.377f,.224f,Steel);
                for(int s=-1;s<=1;s+=2){
                    float x=s*.59f;
                    var a=V(x-.454f,1.022f,z);var c=V(x+.454f,2.031f,z);
                    b.GlassQuad(a,V(a.x,c.y,z),c,V(c.x,a.y,z),sign*F);
                    b.Round(V(s*.807f,.571f,z),V(s*.807f,.571f,z+sign*.15f),.192f,Steel,12);
                    b.Round(V(s*.807f,.571f,z+sign*.151f),V(s*.807f,.571f,z+sign*.19f),.144f,sign>0?Lamp:Yellow,12);
                }
                B(0,.961f,z,.807f,.305f,.219f,Wall);
                B(.12f,.947f,z-sign*.25f,.957f,.146f,.734f,Steel);
                B(.47f,1.023f,z-sign*.129f,.217f,.083f,.267f,Signal);
                B(-.67f,.386f,z-sign*.534f,.447f,.122f,.371f,Seat);
                B(-.67f,.635f,z-sign*.716f,.435f,.342f,.118f,Seat);
                B(0,-.299f,z+sign*.414f,.304f,.186f,.465f,Steel);
            }
        }

        static MetroBatch TunnelMesh()
        {
            var b=new MetroBatch();
            const int arch=18;
            const float radius=3.55f,spring=1.10f,rise=3.08f,lo=-4,hi=4;
            Vector3 Arc(float a,float z,float inner=0)=>V(Mathf.Cos(a)*(radius-inner),spring+Mathf.Sin(a)*(rise-inner),z);
            void B(float x,float y,float z,float w,float h,float d,int m)
                =>b.Box(V(x,y,z),V(w,h,d),Quaternion.identity,m);
            B(0,-1.16f,0,7.13f,.445f,8.02f,Lining);
            B(0,-.928f,0,1.93f,.034f,8.01f,Wet);
            for(int s=-1;s<=1;s+=2){
                B(s*radius,-.005f,0,.185f,2.229f,8.02f,Lining);
                B(s*(radius-.14f),-.779f,0,.42f,.353f,8.022f,Joint);
                B(s*2.80f,-.488f,0,.622f,.29f,8.014f,Lining);
                B(s*2.83f,-.316f,0,.615f,.054f,8.012f,Wet);
                B(s*3.393f,.36f,0,.115f,.135f,8.016f,Joint);
                B(s*3.386f,.529f,0,.110f,.041f,8.012f,Track);
                B(s*3.391f,.834f,0,.079f,.043f,8.021f,Steel);
                B(s*3.353f,1.268f,-2.63f,.177f,.215f,.392f,Joint);
                B(s*3.249f,1.268f,-2.63f,.054f,.109f,.289f,s>0?Signal:Yellow);
                B(s*.892f,-.858f,0,.125f,.126f,8.028f,Track);
                B(s*.892f,-.827f,0,.074f,.046f,8.022f,Steel);
                B(s*1.42f,-.786f,0,.156f,.082f,8.011f,Track);
                for(int j=0;j<6;j++){
                    float zz=lo+.32f+j*1.34f;
                    B(s*3.315f,.462f,zz,.23f,.22f,.068f,Steel);
                    B(s*3.315f,-.177f,zz+.266f,.12f,.076f,.364f,Joint);
                    B(s*2.04f,-.93f,zz,.44f,.037f,.68f,Wet);
                }
            }
            for(int i=0;i<12;i++)
                B(0,-.881f,lo+.27f+i*.667f,2.018f,.109f,.214f,i%4==0?Joint:Track);
            for(int i=1;i<=arch;i++){
                float p=(i-1)*Mathf.PI/arch,q=i*Mathf.PI/arch,mid=(p+q)*.5f;
                var normal=-V(Mathf.Cos(mid),Mathf.Sin(mid),0);
                b.Quad(Arc(p,lo),Arc(q,lo),Arc(q,hi),Arc(p,hi),normal,i%7==3?Wet:Lining,false);
                // Bolted ring at both reproducible seam positions, projecting inside the actual arch.
                for(int k=0;k<2;k++){
                    float z=lo+.18f+4f*k;
                    b.Quad(Arc(p,z-.095f,.074f),Arc(q,z-.095f,.074f),Arc(q,z+.095f,.074f),Arc(p,z+.095f,.074f),normal,Joint,false);
                    var p0=Arc(mid,z,.096f);
                    b.Box(p0,V(.092f,.062f,.08f),Quaternion.Euler(0,0,mid*Mathf.Rad2Deg-90),Track);
                }
            }
            B(0,3.95f,0,.190f,.098f,8.02f,Track);
            B(.18f,3.887f,-.50f,.069f,.060f,5.37f,Joint);
            return b;
        }

        sealed class MetroBatch
        {
            readonly List<Vector3> pos=new List<Vector3>(640),norm=new List<Vector3>(640);
            readonly List<Vector2> uv=new List<Vector2>(640);
            readonly List<int>[] slots=new List<int>[16];
            public MetroBatch(){for(int i=0;i<slots.Length;i++)slots[i]=new List<int>();}
            public void Box(Vector3 center,Vector3 size,Quaternion rotation,int m)
            {
                Vector3 x=rotation*(R*size.x*.5f),y=rotation*(U*size.y*.5f),z=rotation*(F*size.z*.5f);
                Quad(center+x-y-z,center+x+y-z,center+x+y+z,center+x-y+z,rotation*R,m,false);
                Quad(center-x-y+z,center-x+y+z,center-x+y-z,center-x-y-z,-(rotation*R),m,false);
                Quad(center-x+y-z,center-x+y+z,center+x+y+z,center+x+y-z,rotation*U,m,false);
                Quad(center-x-y+z,center-x-y-z,center+x-y-z,center+x-y+z,-(rotation*U),m,false);
                Quad(center+x-y+z,center+x+y+z,center-x+y+z,center-x-y+z,rotation*F,m,false);
                Quad(center-x-y-z,center-x+y-z,center+x+y-z,center+x-y-z,-(rotation*F),m,false);
            }
            public void Bar(Vector3 a,Vector3 b,float dia,int m)=>Round(a,b,dia*.5f,m,6);
            public void Round(Vector3 a,Vector3 b,float radius,int m,int n)
            {
                var ax=(b-a).normalized;
                var u=Vector3.Cross(ax,Mathf.Abs(ax.y)<.91f?U:F).normalized;
                var v=Vector3.Cross(ax,u);
                for(int i=0;i<n;i++){
                    float p=i*Mathf.PI*2/n,q=(i+1)*Mathf.PI*2/n;
                    var p0=u*Mathf.Cos(p)+v*Mathf.Sin(p);var p1=u*Mathf.Cos(q)+v*Mathf.Sin(q);
                    Quad(a+p0*radius,a+p1*radius,b+p1*radius,b+p0*radius,(p0+p1).normalized,m,false);
                    Quad(b,b+p0*radius,b+p1*radius,b,ax,m,false);
                    Quad(a,a+p1*radius,a+p0*radius,a,-ax,m,false);
                }
            }
            public void GlassQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)=>Quad(a,b,c,d,normal,Glass,true);
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m,bool glazing)
            {
                int i=pos.Count;
                pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
                norm.Add(n);norm.Add(n);norm.Add(n);norm.Add(n);
                uv.Add(Vector2.zero);uv.Add(glazing?Vector2.up:Vector2.zero);
                uv.Add(glazing?Vector2.one:Vector2.zero);uv.Add(glazing?Vector2.right:Vector2.zero);
                var idx=slots[m];idx.Add(i);
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),n)<0){
                    idx.Add(i+2);idx.Add(i+1);idx.Add(i);idx.Add(i+3);idx.Add(i+2);
                } else {
                    idx.Add(i+1);idx.Add(i+2);idx.Add(i);idx.Add(i+2);idx.Add(i+3);
                }
            }
            public Mesh Finish(string name,Material[] palette,out Material[] materials,bool keepCpuData=false)
            {
                var output=new Mesh{name=name};
                if(pos.Count>65535)output.indexFormat=IndexFormat.UInt32;
                output.SetVertices(pos);output.SetNormals(norm);output.SetUVs(0,uv);
                var colors=new List<Material>();
                for(int i=0;i<slots.Length;i++)if(slots[i].Count>0)colors.Add(palette[i]);
                output.subMeshCount=colors.Count;
                int s=0;for(int i=0;i<slots.Length;i++)if(slots[i].Count>0)output.SetTriangles(slots[i],s++,false);
                output.RecalculateBounds();
                // The coach shell also backs a runtime MeshCollider. Keep the one shared
                // CPU copy until MetroArtLease releases it; tunnel bays stay render-only.
                output.UploadMeshData(!keepCpuData);
                materials=colors.ToArray();return output;
            }
        }
    }

    internal sealed class MetroArtLease : MonoBehaviour
    {
        internal MetroArt.Depot Depot;
        void OnDestroy(){Depot?.Release();}
    }
}
