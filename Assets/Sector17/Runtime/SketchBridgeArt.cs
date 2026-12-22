using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // This artist receives the already authoritative solid slices. No render mesh here
        // has collision, and no render piece spans the open centre of a ruined crossing.
        void DecorateBridgeV3(Transform slice,SketchRegion.Crossing c,float lo,float hi,float gapHalf,int ordinal)
        {
            new SketchBridgeArt(art,slice,c,lo,hi,gapHalf,ordinal).Build();
        }
    }

    internal sealed class SketchBridgeArt
    {
        const int Stone=0,Edge=1,Dark=2,Oxide=3,Iron=4,Aggregate=5,Moss=6;
        static readonly Vector3 R=Vector3.right,U=Vector3.up,F=Vector3.forward;
        readonly Material[] paint;
        readonly Transform slice;
        readonly SketchRegion.Crossing cross;
        readonly BridgeMesh mesh=new BridgeMesh();
        readonly float length,w,left,right,water,edge,lo,hi;
        readonly bool start,end,cut;
        readonly int toward,ordinal;

        internal SketchBridgeArt(IndustrialArt art,Transform slice,SketchRegion.Crossing c,float lo,float hi,float gapHalf,int ordinal)
        {
            this.slice=slice;cross=c;this.lo=lo;this.hi=hi;this.ordinal=ordinal;
            var a=c.span.At(lo);var b=c.span.At(hi);
            length=Vector2.Distance(a,b);left=-length*.5f;right=length*.5f;
            w=c.width;edge=w*.50f;water=SketchRegion.WaterLevel-slice.position.y;
            start=Mathf.Abs(lo-c.span.Low)<.06f;end=Mathf.Abs(hi-c.span.High)<.06f;
            toward=hi<=c.midArc+.04f?1:-1;
            cut=c.broken&&gapHalf>.20f&&(toward>0?Mathf.Abs(hi-(c.midArc-gapHalf))<.07f:Mathf.Abs(lo-(c.midArc+gapHalf))<.07f);
            Material masonry(string color,float age)=>art.Paint(color,age,0,Stock.Masonry);
            paint=new[]{masonry("#908D80",.69f),masonry("#A5A393",.62f),masonry("#625F57",.74f),
                art.Paint("#795743",.78f),art.Paint("#4D4D48",.73f),masonry("#786E60",.81f),masonry("#5F624A",.76f)};
        }

        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        void Box(float x,float y,float z,float a,float b,float c,int mat)
        {
            if(a>.014f&&b>.014f&&c>.014f)mesh.Box(V(x,y,z),V(a,b,c),Quaternion.identity,mat);
        }
        void Beam(Vector3 a,Vector3 b,float width,float depth,int m)
        {
            Vector3 diff=b-a;
            if(diff.sqrMagnitude>.0003f)
                mesh.Box((a+b)*.5f,V(width,diff.magnitude,depth),Quaternion.FromToRotation(U,diff),m);
        }

        internal void Build()
        {
            if(length<.1f)return;
            if(cross.broken)Damaged();
            else if(cross.rail)Rail();
            else Intact();
            var node=IndustrialArt.Group(slice,cross.broken?"Оборванный пролёт · ржавый каркас":
                cross.rail?"Решётчатый железнодорожный пролёт":"Железобетонный пролёт · арки",Vector3.zero).gameObject;
            node.AddComponent<MeshFilter>().sharedMesh=mesh.Flush(paint,out var materials);
            node.AddComponent<MeshRenderer>().sharedMaterials=materials;
            node.AddComponent<SketchBridgeMeshLifetime>().Mesh=node.GetComponent<MeshFilter>().sharedMesh;
        }

        void Intact()
        {
            bool modest=w<5.4f||length<2.8f;
            float spring=Mathf.Min(-1.6f,water+.07f);
            for(int s=-1;s<=1;s+=2){
                float x=s*(edge-.29f);
                Box(x,-.30f,0,.60f,.33f,length+.03f,Edge);
                Box(x,.095f,0,.48f,.19f,length+.025f,Stone);
                if(modest)Box(s*w*.32f,-.54f,0,.34f,.45f,length+.11f,Dark);
                else Arch(s*(edge-.62f),Mathf.Clamp(w*.113f,.52f,1.3f),spring);
                Barrier(s,left,right,true);
            }
            Pier(left,start);
            if(end)Pier(right,true);
            if(!modest)Box(0,-.55f,0,w*.71f,.31f,Mathf.Min(length*.9f,5.4f),Stone);
        }

        void Arch(float x,float thickness,float bottom)
        {
            const int n=12;
            const float top=-.39f,soffit=-.57f;
            float Aperture(float z)
            {
                float t=Mathf.Clamp(z/Mathf.Max(.20f,right*.88f),-1f,1f);
                return Mathf.Lerp(bottom,soffit,Mathf.Sqrt(1-t*t));
            }
            for(int i=1;i<=n;i++){
                float a=Mathf.Lerp(left,right,(i-1f)/n),b=Mathf.Lerp(left,right,(float)i/n);
                float y=Aperture(a),j=Aperture(b);
                mesh.SidePrism(x,thickness,V(0,y,a),V(0,top,a),V(0,top,b),V(0,j,b),Stone);
                if(i==1||i==n||i%4==0)
                    Beam(V(x,y+.046f,a),V(x,j+.046f,b),thickness+.095f,.19f,Edge);
            }
        }

        void Pier(float z,bool abutment)
        {
            float baseY=Mathf.Min(water-1.6f,-3.15f),top=-.51f;
            float thickness=abutment?1.50f:Mathf.Clamp(length*.149f,.93f,1.70f);
            float cap=abutment?w*.99f:w*.89f,baseWidth=abutment?w*.94f:w*.77f;
            Box(0,top-.19f,z,cap,.46f,thickness+.39f,Edge);
            Box(0,(baseY+top)*.5f,z,baseWidth,top-baseY,thickness,Stone);
            Box(0,baseY+.25f,z,baseWidth+.46f,.50f,thickness+.55f,Dark);
            if(water+.08f<top-.27f)Box(0,water+.015f,z,baseWidth+.026f,.20f,thickness+.029f,Moss);
            float y=top-.88f;
            if(y>baseY+.48f)Box(0,y,z,baseWidth+.04f,.09f,thickness+.044f,Dark);
            for(int s=-1;s<=1;s+=2)
                Box(s*(baseWidth*.5f-.31f),(baseY+top-.28f)*.5f,z,.72f,top-baseY-.28f,thickness+.19f,Aggregate);
        }

        void Barrier(int s,float a,float b,bool good)
        {
            if(b-a<.08f)return;
            float x=s*(edge-.10f),mid=(a+b)*.5f;
            ZoneWorld.FenceBlocker(slice,V(x,.47f,mid),V(.098f,.94f,b-a));
            Box(x,.90f,mid,.096f,.095f,b-a+.023f,good?Iron:Oxide);
            SteelContact(V(x,.90f,mid),V(.096f,.095f,b-a+.023f));
            if(good && w>6.1f)
            {
                Box(x,.48f,mid,.067f,.060f,b-a,Iron);
                SteelContact(V(x,.48f,mid),V(.067f,.060f,b-a));
            }
            int n=Mathf.Max(1,Mathf.CeilToInt((b-a)/2.45f));
            for(int j=0;j<n;j++){
                float z=Mathf.Lerp(a,b,(j+.16f)/n);
                Box(x,.46f,z,.095f,.93f,.097f,Iron);
                SteelContact(V(x,.46f,z),V(.095f,.93f,.097f));
                Box(x,.036f,z,.23f,.082f,.23f,Dark);
            }
        }

        void SteelContact(Vector3 center,Vector3 size)
        {
            var contact=IndustrialArt.Group(slice,"Коллизия балки",center).gameObject;
            contact.layer=8;
            contact.AddComponent<BoxCollider>().size=size;
        }

        void Rail()
        {
            Box(0,-.45f,0,w*.79f,.40f,length+.04f,Dark);
            for(int s=-1;s<=1;s+=2){
                float x=s*(edge-.12f);
                Box(x,-.39f,0,.46f,.39f,length+.02f,Iron);
                Truss(s,left,right,Mathf.Clamp(w*.36f,1.24f,2.4f),false);
            }
            if(start || ordinal%2==0)Pier(left,start);
            if(end)Pier(right,true);
        }

        void Truss(int s,float a,float b,float railTop,bool damaged)
        {
            if(b-a<.12f)return;
            float x=s*(edge-.11f),size=damaged?.155f:.126f;
            int n=Mathf.Max(1,Mathf.CeilToInt((b-a)/2.67f));
            float bottom=.19f,top=railTop;
            int steel=damaged?Oxide:Iron;
            Beam(V(x,bottom,a),V(x,bottom,b),size*1.27f,size*1.18f,steel);
            Beam(V(x,top,a),V(x,top,b),size*1.24f,size*1.34f,steel);
            for(int i=0;i<n;i++){
                float z=Mathf.Lerp(a,b,i/(float)n),e=Mathf.Lerp(a,b,(i+1f)/n);
                bool up=(i+ordinal)%2==0;
                float z0=up?z:e,z1=up?e:z;
                Beam(V(x,bottom,z0),V(x,top,z1),size,size*.86f,steel);
                if(i==0||damaged||n>=3)Beam(V(x,bottom,z),V(x,top,z),size,size*.78f,steel);
                Box(x,bottom,z,.25f,.31f,.32f,Dark);
                Box(x,top,z,.24f,.27f,.34f,steel);
                for(int r=-1;r<=1;r+=2)Box(x+s*.128f,top+r*.061f,z+r*.071f,.035f,.055f,.054f,Dark);
            }
            if(end||cut)Beam(V(x,bottom,b),V(x,top,b),size,size*.82f,steel);
        }

        void Damaged()
        {
            float e=toward>0?right:left;
            float trussTop=Mathf.Clamp(w*.41f,2.36f,3.8f);
            float a=left,b=right;
            if(cut){
                if(toward>0)b-=.66f;else a+=.66f;
                BreakDeck(e);
            }
            if(!cut)Box(0,-.56f,0,w*.84f,.34f,length+.025f,Aggregate);
            if(start||end)Pier(start?left:right,true);
            if(cut)Pier(e-toward*Mathf.Min(length*.38f,2.9f),false);
            else if(!start && ordinal%2==1)Pier(left,false);
            for(int s=-1;s<=1;s+=2){
                Box(s*w*.33f,-.66f,(a+b)*.5f,.29f,.42f,Mathf.Max(.13f,b-a),Oxide);
                Truss(s,a,b,trussTop,true);
                if(cut)Twisted(s,e,trussTop);
            }
            if(!cut&&ordinal%2==0&&w>4f)
                Beam(V(-edge+.10f,trussTop,left+.25f),V(edge-.10f,trussTop,left+.25f),.135f,.145f,Oxide);
        }

        void BreakDeck(float z)
        {
            int n=10;float step=w/n;
            float seam=z-toward*Mathf.Min(length*.34f,.88f);
            float anchor=toward>0?left:right;
            Box(0,-.185f,(anchor+seam)*.5f,w,.37f,Mathf.Abs(seam-anchor)+.018f,Stone);
            for(int i=0;i<n;i++){
                float x=-edge+(i+.5f)*step;
                float drift=((i*9+ordinal*3)%11)/10f;
                float endZ=z+toward*Mathf.Lerp(-.04f,.20f,drift);
                float pitch=toward*Mathf.Lerp(5,14,drift);
                float mid=(endZ+seam)*.5f;
                mesh.Box(V(x,-.215f,mid),V(step+.021f,.34f,Mathf.Abs(endZ-seam)),Quaternion.Euler(pitch,0,0),i%4==0?Aggregate:Stone);
                Beam(V(x,-.16f,z-toward*.24f),V(x+((i%3)-1)*.138f,-.33f-drift*.40f,z+toward*(.35f+drift*.72f)),.043f,.042f,Oxide);
                if(i%3==0)
                    mesh.Box(V(x,-.76f-drift*.38f,z+toward*.32f),V(step*.94f,.26f,.68f),Quaternion.Euler(toward*42,i*17,-16),Aggregate);
            }
        }

        void Twisted(int side,float z,float top)
        {
            float x=side*(edge-.11f);
            var p=V(x,top,z-toward*.72f);
            var kink=V(x+side*.23f,top-.23f,z+toward*.35f);
            var tip=V(x+side*.44f,top-(side>0?1.77f:1.04f),z+toward*(side>0?2.36f:1.72f));
            Beam(p,kink,.18f,.22f,Oxide);Beam(kink,tip,.16f,.19f,Oxide);
            Beam(V(x,.19f,z-toward*.62f),V(x-side*.15f,-.47f,z+toward*.61f),.17f,.19f,Oxide);
            Beam(V(x-side*.15f,-.47f,z+toward*.61f),V(x+side*.10f,-1.23f,z+toward*1.86f),.17f,.21f,Oxide);
            Beam(V(x,.34f,z-toward*1.63f),kink,.12f,.134f,Oxide);
            Beam(V(x+.08f,-.56f,z-toward*.47f),V(x+.24f,-1.29f,z+toward*1.04f),.19f,.43f,Iron);
            if(side*toward>0){
                float under=water+.18f;
                mesh.Box(V(x+side*.92f,under,z+toward*1.17f),V(.83f,.34f,1.95f),Quaternion.Euler(-22*toward,13*side,26),Dark);
                Beam(V(x+side*.60f,under+.52f,z-toward*.26f),V(x+side*1.34f,under+.098f,z+toward*2.71f),.22f,.23f,Oxide);
            }
        }

        sealed class BridgeMesh
        {
            readonly List<Vector3> vs=new List<Vector3>(420),ns=new List<Vector3>(420);
            readonly List<int>[] slots={new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>()};

            public void Box(Vector3 c,Vector3 scale,Quaternion q,int m)
            {
                Vector3 x=q*(R*scale.x*.5f),y=q*(U*scale.y*.5f),z=q*(F*scale.z*.5f);
                Quad(c+x-y-z,c+x+y-z,c+x+y+z,c+x-y+z,q*R,m);
                Quad(c-x-y+z,c-x+y+z,c-x+y-z,c-x-y-z,-(q*R),m);
                Quad(c-x+y-z,c-x+y+z,c+x+y+z,c+x+y-z,q*U,m);
                Quad(c-x-y+z,c-x-y-z,c+x-y-z,c+x-y+z,-(q*U),m);
                Quad(c+x-y+z,c+x+y+z,c-x+y+z,c-x-y+z,q*F,m);
                Quad(c-x-y-z,c-x+y-z,c+x+y-z,c+x-y-z,-(q*F),m);
            }
            public void SidePrism(float x,float width,Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat)
            {
                Vector3 l=R*(x-width*.5f),r=R*(x+width*.5f);
                Quad(a+r,b+r,c+r,d+r,R,mat);Quad(d+l,c+l,b+l,a+l,-R,mat);
                Side(a,b);Side(b,c);Side(c,d);Side(d,a);
                void Side(Vector3 p,Vector3 q) {
                    var normal=Vector3.Cross(q-p,R).normalized;
                    Quad(p+l,q+l,q+r,p+r,normal,mat);
                }
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m)
            {
                int i=vs.Count;
                vs.Add(a);vs.Add(b);vs.Add(c);vs.Add(d);ns.Add(n);ns.Add(n);ns.Add(n);ns.Add(n);
                var slot=slots[m];slot.Add(i);slot.Add(i+1);slot.Add(i+2);slot.Add(i);slot.Add(i+2);slot.Add(i+3);
            }
            public Mesh Flush(Material[] palette,out Material[] active)
            {
                var m=new Mesh{name="Бетон, обшивка и фермы"};
                m.SetVertices(vs);m.SetNormals(ns);
                var used=new List<int>();for(int i=0;i<slots.Length;i++)if(slots[i].Count>0)used.Add(i);
                m.subMeshCount=used.Count;active=new Material[used.Count];
                for(int i=0;i<used.Count;i++){m.SetTriangles(slots[used[i]],i,false);active[i]=palette[used[i]];}
                m.RecalculateBounds();m.UploadMeshData(true);return m;
            }
        }
    }

    internal sealed class SketchBridgeMeshLifetime : MonoBehaviour
    {
        internal Mesh Mesh;
        void OnDestroy(){if(Mesh!=null)Destroy(Mesh);}
    }
}
