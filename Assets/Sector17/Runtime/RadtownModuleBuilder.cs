using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    public enum RadtownWindowState { Intact, Shards, Boards, Open }
    public enum RadtownBalconyKind { None, Rail, Solid, Juliet, Glazed, Collapsed }

    [Serializable]
    public sealed class RadtownModuleSettings
    {
        [Range(2.4f, 12f)] public float Width = 4;
        [Range(2.4f, 6f)] public float Height = 3.2f;
        [Range(.18f, 1.2f)] public float WallThickness = .44f;
        public int Seed = 17;
        [Range(0, 1)] public float Decay = .52f;
        public RadtownWindowState WindowState = RadtownWindowState.Shards;
        public RadtownBalconyKind BalconyKind = RadtownBalconyKind.None;
        public bool Canopy, FireEscape, Utility, EdgeDamage = true;
    }

    // Static callers own both meshes. Generate() owns and recycles its own instance only.
    public sealed class RadtownModuleResult
    {
        public readonly Mesh RenderMesh, ColliderMesh;
        public Mesh CollisionMesh => ColliderMesh;
        public readonly Rect WindowOpening;
        internal RadtownModuleResult(Mesh visual, Mesh physical, Rect opening)
        { RenderMesh = visual; ColliderMesh = physical; WindowOpening = opening; }
    }

    [DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class RadtownModuleBuilder : MonoBehaviour
    {
        public RadtownModuleSettings Settings = new RadtownModuleSettings();
        [Tooltip("Concrete, rusted metal, timber, glass; leave blank to use the shared Radtown palette.")]
        public Material[] Materials = new Material[4];
        Mesh ownedVisual, ownedCollider;

        [ContextMenu("Generate facade module")]
        public void Generate()
        {
            var result = BuildMesh(Settings);
            var view = GetComponent<MeshFilter>();
            var shape = GetComponent<MeshCollider>();
            var material = Materials;
            if (material == null || material.Length != 4 || Array.Exists(material, m => !m))
                material = RadtownMaterialGenerator.GetMaterials();
            GetComponent<MeshRenderer>().sharedMaterials = material;
            shape.sharedMesh = null;
            view.sharedMesh = result.RenderMesh;
            shape.sharedMesh = result.ColliderMesh;
            Release(ownedVisual); Release(ownedCollider);
            ownedVisual = result.RenderMesh; ownedCollider = result.ColliderMesh;
        }

        static void Release(UnityEngine.Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }

        void OnDestroy() { Release(ownedVisual); Release(ownedCollider); }

        static float Clamp(float v, float min, float max, float fallback)
            => float.IsNaN(v) || float.IsInfinity(v) ? fallback : Mathf.Clamp(v, min, max);

        // Metres. Local (0,0,0) is midway along the wall at its base. Outside faces -Z.
        public static RadtownModuleResult BuildMesh(RadtownModuleSettings settings)
        {
            var s = settings ?? new RadtownModuleSettings();
            float w = Clamp(s.Width, 2.4f, 12f, 4), h = Clamp(s.Height, 2.4f, 6f, 3.2f);
            float t = Clamp(s.WallThickness, .18f, 1.2f, .44f), wear = Clamp(s.Decay, 0, 1, .52f);
            // Independent, local streams: neither rendering variation nor mesh generation
            // advances UnityEngine.Random/the world's loot and building placement generator.
            var rng = new System.Random(s.Seed);
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            float winW = Mathf.Min(w - .72f, Range(.45f, .61f) * w, 2.85f);
            float winH = Mathf.Clamp(h * Range(.42f, .55f), .98f, 2.16f);
            float sill = Mathf.Min(h - winH - .28f, Mathf.Clamp(h * Range(.21f, .31f), .58f, 1.16f));
            float x = Range(-.11f, .11f) * (w - winW);
            float left = x - winW / 2, right = x + winW / 2, top = sill + winH;
            float face = -t / 2, back = t / 2, glazing = back - .065f;
            var v = new RadtownMeshWriter(w, h, wear, x, sill, winW, winH);
            var c = new RadtownMeshWriter();
            void Wall(float l, float r, float b, float u)
            {
                if (r <= l || u <= b) return;
                Vector3 p = new Vector3((l+r)*.5f, (b+u)*.5f, 0);
                c.Box(p, new Vector3(r-l, u-b, t), 0);
                // The recess behind the beveled facing plates is visible in the joints.
                p.z = .018f;
                v.Box(p, new Vector3(r-l, u-b, t - .036f), 0, .79f, .31f);
            }
            Wall(-w/2, left, 0, h); Wall(right, w/2, 0, h);
            Wall(left, right, 0, sill); Wall(left, right, top, h);
            // Panels follow one continuous coursing grid. We subtract the aperture from
            // every intersecting panel and never draw or collide a full backing wall.
            int rows = Mathf.Max(2, Mathf.RoundToInt(h / 1.68f));
            int cols = Mathf.Max(2, Mathf.RoundToInt(w / 2.15f));
            for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                float a = Mathf.Lerp(-w/2,w/2,(float)i/cols), b = Mathf.Lerp(-w/2,w/2,(float)(i+1)/cols);
                float y = h*j/rows, z = h*(j+1)/rows;
                float tone = Range(.85f,.97f), grime = Range(.035f,.14f)+wear*.12f;
                void Piece(float l, float r, float lo, float hi)
                {
                    if (r-l < .018f || hi-lo < .018f) return;
                    float gap = Mathf.Min(.011f,(r-l)*.08f,(hi-lo)*.08f);
                    v.Facing(l+gap,r-gap,lo+gap,hi-gap,face-.012f,face+.038f,tone,grime);
                }
                if (a >= right || b <= left || y >= top || z <= sill) { Piece(a,b,y,z); continue; }
                Piece(a,Mathf.Min(b,left),y,z); Piece(Mathf.Max(a,right),b,y,z);
                float u = Mathf.Max(a,left), q = Mathf.Min(b,right);
                Piece(u,q,y,Mathf.Min(z,sill)); Piece(u,q,Mathf.Max(y,top),z);
            }
            // Inset profiles live near the *inner* skin; sunlight can strike the deep reveals.
            float f = Mathf.Clamp(winW * .036f, .044f, .078f);
            void Bar(float xx,float yy,float zz,float ww,float hh,float dd,int slot,float ao,float dirt)
                => v.Box(new Vector3(xx,yy,zz),new Vector3(ww,hh,dd),slot,ao,dirt);
            Bar(left+f/2,sill+winH/2,glazing,f,winH,.095f,1,.72f,.42f);
            Bar(right-f/2,sill+winH/2,glazing,f,winH,.095f,1,.78f,.36f);
            Bar(x,sill+f/2,glazing,winW-2*f,f,.095f,1,.66f,.49f);
            Bar(x,top-f/2,glazing,winW-2*f,f,.095f,1,.79f,.25f);
            v.Facing(left-.11f,right+.11f,sill-.095f,sill+.005f,face-.145f,face+.06f,.87f,.21f);
            // Thin, recessed drip edge under the projecting concrete sill.
            Bar(x,sill-.105f,face-.11f,winW+.16f,.019f,.027f,1,.77f,.41f);
            float l0=left+f, r0=right-f, b0=sill+f, u0=top-f;
            if (s.WindowState == RadtownWindowState.Intact)
            {
                float div=Mathf.Lerp(l0,r0,Range(.43f,.57f));
                Bar((l0+div)*.5f,(b0+u0)*.5f,glazing,div-l0,winH-2*f,.012f,3,.94f,.065f);
                Bar((r0+div)*.5f,(b0+u0)*.5f,glazing,r0-div,winH-2*f,.012f,3,.94f,.065f);
                Bar(div,(b0+u0)*.5f,glazing-.012f,.042f,u0-b0,.067f,1,.81f,.23f);
            }
            else if (s.WindowState == RadtownWindowState.Shards)
            {
                // Irregular, non-overlapping shards grow inward from the sill/jamb/head.
                // Keep the centre empty and provide thickness and a back face, not decals.
                for (int side=0;side<4;side++)
                {
                    int n = (side%2==0?4:3) + rng.Next(2);
                    for(int i=0;i<n;i++)
                    {
                        if(rng.NextDouble()<.19) continue;
                        float t0=(i+Range(.01f,.16f))/n, t1=(i+Range(.66f,.99f))/n;
                        float mid=Mathf.Lerp(t0,t1,Range(.12f,.88f));
                        float d=Range(.055f,.23f) * Mathf.Min(winW,winH) * (1.10f-wear*.35f);
                        Vector2 P(float along,float inset) {
                            switch(side) {
                                case 0: return new Vector2(Mathf.Lerp(l0,r0,along),b0+inset);
                                case 1: return new Vector2(r0-inset,Mathf.Lerp(b0,u0,along));
                                case 2: return new Vector2(Mathf.Lerp(r0,l0,along),u0-inset);
                                default: return new Vector2(l0+inset,Mathf.Lerp(u0,b0,along));
                            }
                        }
                        v.Shard(P(t0,0),P(t1,0),P(mid,d),glazing,3);
                    }
                }
            }
            else if (s.WindowState == RadtownWindowState.Boards)
            {
                int n = winH>1.3f ? 3 : 2;
                float z0=face-.067f;
                for(int i=0;i<n;i++)
                {
                    float y0=i<2 ? (b0+u0)*.5f : Mathf.Lerp(b0,u0,.29f);
                    float run=i<2 ? (i==0 ? 1f : -1f)*Range(.28f,.42f)*winH : Range(-.11f,.11f)*winH;
                    Vector3 a=new Vector3(left-Range(.095f,.19f),y0-run,z0-.048f*i);
                    Vector3 b=new Vector3(right+Range(.095f,.19f),y0+run,a.z);
                    float bh=Range(.125f,.20f);
                    v.Plank(a,b,bh,.043f,2,Range(.69f,.88f),Range(.18f,.39f));
                    foreach(float p in new[]{.065f,.935f})
                    { var nail=Vector3.Lerp(a,b,p);nail.z-=.026f;v.Box(nail,new Vector3(.026f,.026f,.008f),1,.58f,.52f); }
                }
            }
            RadtownFacadeDetails.Build(v,c,w,h,t,x,sill,winW,winH,(int)s.BalconyKind,s.Canopy,
                s.FireEscape,s.Utility,s.EdgeDamage,wear,new System.Random(unchecked(s.Seed*397^126817)));
            return new RadtownModuleResult(v.Finish("RT facade | render",true),c.Finish("RT facade | structure",false),
                Rect.MinMaxRect(left,sill,right,top));
        }
    }
    // All primitives feed the same indexed batch, using the exact same four slots.
    // Texturing is metre-based. Corners are duplicated intentionally for hard normals.
    internal sealed class RadtownMeshWriter
    {
        readonly List<Vector3> pos = new List<Vector3>(640), normal = new List<Vector3>(640);
        readonly List<Vector2> uv = new List<Vector2>(640);
        readonly List<Color32> color = new List<Color32>(640);
        readonly List<int>[] tri = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        readonly float width, height, decay, wx, sy, ww, wh;
        internal RadtownMeshWriter(float width=0,float height=0,float decay=0,float wx=0,float sy=0,float ww=0,float wh=0)
        { this.width=width;this.height=height;this.decay=decay;this.wx=wx;this.sy=sy;this.ww=ww;this.wh=wh; }

        static Color32 Tone(float ao,float dirt)
        {
            byte k=(byte)Mathf.RoundToInt(Mathf.Clamp01(ao)*255);
            return new Color32(k,k,k,(byte)Mathf.RoundToInt(Mathf.Clamp01(dirt)*255));
        }

        Color32 Shade(Vector3 p,Color32 basis)
        {
            if (width==0) return basis;
            float foot=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(p.y/Mathf.Min(.84f,height*.3f)));
            float edge=Mathf.Clamp01(1-(width*.5f-Mathf.Abs(p.x))/.17f);
            float under=Mathf.Clamp01(1-(sy-p.y)/.43f)*Mathf.Clamp01((sy-p.y)*75+1)
                *Mathf.Clamp01(1-(Mathf.Abs(p.x-wx)-ww*.5f)*9f);
            float jamb=Mathf.Clamp01(1-Mathf.Abs(Mathf.Abs(p.x-wx)-ww*.5f)*9)
                *Mathf.Clamp01(1-Mathf.Abs(p.y-(sy+wh*.5f))/(wh*.5f+.18f));
            float cavity=foot*.17f+edge*.065f+under*.14f+jamb*.055f;
            float grime=(foot*.36f+under*.27f+edge*.11f+jamb*.13f)*(.38f+.62f*decay);
            return Tone((basis.r/255f)*(1-cavity),Mathf.Clamp01(basis.a/255f+grime));
        }
        void AddV(Vector3 p,Vector3 n,Vector2 tex,Color32 col)
        { pos.Add(p);normal.Add(n);uv.Add(tex);color.Add(Shade(p,col)); }

        // Stable metre-space projection, with texture orientation selected from the face normal.
        static Vector2 UV(Vector3 p, Vector3 n)
        {
            float x=Mathf.Abs(n.x),y=Mathf.Abs(n.y),z=Mathf.Abs(n.z);
            if(y>=x&&y>=z)return new Vector2(p.x,p.z*(n.y>=0?-1:1));
            if(x>=z)return new Vector2(p.z*(n.x>=0?-1:1),p.y);
            return new Vector2(p.x*(n.z<=0?1:-1),p.y);
        }
        internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int material,Color32 col)
        {
            Vector3 n=Vector3.Cross(b-a,c-a);
            if(n.sqrMagnitude<1e-14f)return;
            n.Normalize();int i=pos.Count;
            AddV(a,n,UV(a,n),col);AddV(b,n,UV(b,n),col);AddV(c,n,UV(c,n),col);AddV(d,n,UV(d,n),col);
            var dst=tri[material];dst.Add(i);dst.Add(i+1);dst.Add(i+2);dst.Add(i);dst.Add(i+2);dst.Add(i+3);
        }
        void Triangle(Vector3 a,Vector3 b,Vector3 c,int m,Color32 col)
        {
            Vector3 n=Vector3.Cross(b-a,c-a);
            if(n.sqrMagnitude<1e-14f)return;
            n.Normalize();int i=pos.Count;
            AddV(a,n,UV(a,n),col);AddV(b,n,UV(b,n),col);AddV(c,n,UV(c,n),col);
            var d=tri[m];d.Add(i);d.Add(i+1);d.Add(i+2);
        }

        internal void Shard(Vector2 a,Vector2 b,Vector2 c,float z,int slot)
        {
            Vector3 A=new Vector3(a.x,a.y,z),B=new Vector3(b.x,b.y,z),C=new Vector3(c.x,c.y,z);
            Vector3 v=Vector3.forward*.008f;var col=Tone(.95f,.055f);
            Triangle(A,C,B,slot,col);Triangle(A+v,B+v,C+v,slot,col);
            Quad(A,B,B+v,A+v,slot,col);Quad(B,C,C+v,B+v,slot,col);Quad(C,A,A+v,C+v,slot,col);
        }
        void Cuboid(Vector3 centre,Vector3 x,Vector3 y,Vector3 z,int m,Color32 col)
        {
            Vector3 a=centre-x-y-z,b=centre-x+y-z,c=centre+x+y-z,d=centre+x-y-z;
            Vector3 e=a+2*z,f=b+2*z,g=c+2*z,h=d+2*z;
            Quad(a,b,c,d,m,col);Quad(h,g,f,e,m,col);
            Quad(e,f,b,a,m,col);Quad(d,c,g,h,m,col);
            Quad(b,f,g,c,m,col);Quad(e,a,d,h,m,col);
        }
        internal void Box(Vector3 center,Vector3 size,int material,float ao=1,float dirt=0)
        {
            if(size.x<=0||size.y<=0||size.z<=0)return;
            Cuboid(center,Vector3.right*(size.x*.5f),Vector3.up*(size.y*.5f),Vector3.forward*(size.z*.5f),
                material,Tone(ao,dirt));
        }
        internal void Beam(Vector3 start,Vector3 end,float thickness,int material,float ao=1,float dirt=0)
        {
            Vector3 d=end-start;if(d.sqrMagnitude<1e-10f||thickness<=0)return;
            var q=Quaternion.FromToRotation(Vector3.up,d.normalized);
            Cuboid((start+end)*.5f,q*Vector3.right*(thickness*.5f),d*.5f,
                q*Vector3.forward*(thickness*.5f),material,Tone(ao,dirt));
        }
        internal void Plank(Vector3 start,Vector3 end,float height,float thickness,int material,float ao,float dirt)
        {
            var axis=(end-start).normalized;
            Cuboid((start+end)*.5f,(end-start)*.5f,Vector3.Cross(Vector3.forward,axis)*(height*.5f),
                Vector3.forward*(thickness*.5f),material,Tone(ao,dirt));
        }

        internal void Facing(float l,float r,float b,float t,float z,float rear,float ao,float dirt)
        {
            // Actual front chamfer, with a narrow darker bevel/cavity band. The plate's
            // hidden rear is sealed by the structural backing, so it needs no back face.
            float f=Mathf.Min(.021f,(r-l)*.16f,(t-b)*.16f);
            var inner=new[]{new Vector3(l+f,b+f,z),new Vector3(l+f,t-f,z),
                new Vector3(r-f,t-f,z),new Vector3(r-f,b+f,z)};
            var outer=new[]{new Vector3(l,b,z+f),new Vector3(l,t,z+f),
                new Vector3(r,t,z+f),new Vector3(r,b,z+f)};
            Quad(inner[0],inner[1],inner[2],inner[3],0,Tone(ao,dirt));
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;Vector3 s=outer[i],e=outer[j],sb=s,eb=e;sb.z=eb.z=rear;
                Quad(s,e,inner[j],inner[i],0,Tone(ao*.87f,dirt+.09f));
                Quad(sb,eb,e,s,0,Tone(ao*.72f,dirt+.17f));
            }
        }

        internal Mesh Finish(string name,bool render)
        {
            var mesh=new Mesh{name=name};
            if(pos.Count>65534)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(pos);
            if(render)
            {
                mesh.SetNormals(normal);mesh.SetUVs(0,uv);mesh.SetColors(color);
                mesh.subMeshCount=4;
                for(int i=0;i<4;i++)mesh.SetTriangles(tri[i],i,false);
                mesh.RecalculateTangents();
            }
            else
            {
                // All structural triangles become one physics mesh, independent of material.
                for(int i=1;i<4;i++)tri[0].AddRange(tri[i]);
                mesh.SetTriangles(tri[0],0,false);
            }
            mesh.RecalculateBounds();return mesh;
        }
    }
}
