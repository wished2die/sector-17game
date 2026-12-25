using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Sector17
{
    // One static, vertex-painted mesh per prop. Nothing here creates a GameObject per leaf or branch.
    internal sealed class DetailMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> indices = new List<int>();
        internal int Count => vertices.Count;
        internal bool WindMask;
        // Vista pages reuse a native mesh and one managed builder; templates
        // supply flat normals once instead of recalculating a page on every upload.
        List<Vector3> normals;
        internal DetailMesh() { }
        internal DetailMesh(int reserve)
        {
            vertices.Capacity=colors.Capacity=indices.Capacity=reserve;
        }

        /// <summary>Reset geometry while retaining all list capacity for the next page.</summary>
        internal void Clear()
        {
            vertices.Clear(); colors.Clear(); indices.Clear(); normals?.Clear(); WindMask=false;
        }

        /// <summary>Cache outward flat normals once for an immutable triangular template.</summary>
        internal void CacheFaceNormals()
        {
            normals??=new List<Vector3>(vertices.Count);
            normals.Clear();
            for(int i=0;i<vertices.Count;i+=3)
            {
                var n=Vector3.Cross(vertices[i+1]-vertices[i],vertices[i+2]-vertices[i]).normalized;
                normals.Add(n); normals.Add(n); normals.Add(n);
            }
        }

        /// <summary>Append a uniform-scale, yaw-rotated template; no array allocation per tree.</summary>
        internal void AppendRigid(DetailMesh source,Vector3 position,float scale,float yaw)
        {
            int first=vertices.Count;
            float a=yaw*Mathf.Deg2Rad,c=Mathf.Cos(a),s=Mathf.Sin(a);
            // The caller uses CacheFaceNormals on the immutable source. Mixed
            // builders still fall back to Unity normals if they also emitted raw Tri.
            if(normals==null)normals=new List<Vector3>(Mathf.Max(vertices.Capacity,source.Count));
            for(int i=0;i<source.vertices.Count;i++)
            {
                var v=source.vertices[i];
                vertices.Add(position+new Vector3(c*v.x+s*v.z,v.y,c*v.z-s*v.x)*scale);
                var n=source.normals[i];
                normals.Add(new Vector3(c*n.x+s*n.z,n.y,c*n.z-s*n.x));
            }
            colors.AddRange(source.colors);
            for(int i=0;i<source.indices.Count;i++) indices.Add(first+source.indices[i]);
        }


        // Encode bend once. Painted alpha is zero on buildings, planters and bark
        // near the striking area. Bark colliders are never deformed.
        internal void BendFrom(int start,float anchor,float height,float strength)
        {
            WindMask=true;
            for(int i=start;i<vertices.Count;i++)
            {
                var c=colors[i];
                float t=Mathf.Clamp01((vertices[i].y-anchor)/height);
                c.a=(byte)(strength*t*(.49f+.51f*t));
                colors[i]=c;
            }
        }

        internal void Tri(Vector3 a,Vector3 b,Vector3 c,Color color)
        {
            IndustrialArt.AddTriangle(vertices,indices,a,b,c);
            Color32 pigment=color;
            if(WindMask)pigment.a=0;
            colors.Add(pigment); colors.Add(pigment); colors.Add(pigment);
        }

        internal void Leaf(Vector3 a,Vector3 b,Vector3 c,Color color)
        {
            Tri(a,b,c,color);
            Tri(c,b,a,color*.85f);
        }

        internal void Stem(Vector3 a,Vector3 b,float bottom,float top,Color color,int sides=5)
        {
            var dir=(b-a).normalized;
            Vector3 right=Vector3.Cross(dir,Mathf.Abs(dir.y)>.96f ? Vector3.forward : Vector3.up).normalized;
            Vector3 front=Vector3.Cross(dir,right);
            var u=right;
            for(int i=1;i<=sides;i++)
            {
                float angle=i*Mathf.PI*2/sides;
                Vector3 v=right*Mathf.Cos(angle)+front*Mathf.Sin(angle);
                var tone=color*(i%3==0?.79f:1);
                Tri(a+u*bottom,a+v*bottom,b+u*top,tone);
                if(top>.0001f) Tri(b+u*top,a+v*bottom,b+v*top,tone);
                u=v;
            }
        }

        internal void Block(Vector3 center,Vector3 size,Color color,Quaternion rotation)
        {
            var x=rotation*Vector3.right*(.5f*size.x);
            var y=rotation*Vector3.up*(.5f*size.y);
            var z=rotation*Vector3.forward*(.5f*size.z);
            void Pair(Vector3 n,Vector3 u,Vector3 v)
            {
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var c=center+sign*n;
                    var a=c-sign*u-v; var b=c+sign*u-v;
                    var d=c-sign*u+v; var e=c+sign*u+v;
                    Tri(a,b,e,color);Tri(a,e,d,color);
                }
            }
            Pair(x,y,z);Pair(y,z,x);Pair(z,x,y);
        }

        internal Mesh Finish(string name)
        {
            var mesh=new Mesh {name=name};
            Upload(mesh);
            return mesh;
        }
        /// <summary>Replaces a pooled, writable native mesh's contents in place.</summary>
        internal void Upload(Mesh mesh)
        {
            mesh.Clear();
            if(vertices.Count==0)
            {
                mesh.subMeshCount=1;
                mesh.bounds=new Bounds(Vector3.zero,Vector3.zero);
                return;
            }
            if(vertices.Count>65535 && mesh.indexFormat!=UnityEngine.Rendering.IndexFormat.UInt32)
                mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            if(normals!=null && normals.Count==vertices.Count) mesh.SetNormals(normals);
            else mesh.RecalculateNormals();
            if(WindMask)
            {
                var bounds=mesh.bounds;
                bounds.Expand(new Vector3(1.7f,0,1.7f));
                mesh.bounds=bounds;
            }
        }

    }

    internal sealed partial class IndustrialArt
    {
        const int PineTree=9,Larch=10,Birch=11,Oak=12,Willow=13,Poplar=14,TreeVariants=15;
        readonly Mesh[] trees=new Mesh[TreeVariants], barkCollisions=new Mesh[TreeVariants];
        readonly Vector3[][] barkAxes=new Vector3[TreeVariants][];
        Material boughs;
        Material vistaBoughs;
        /// <summary>Opaque, texture-free HDRP surface shared by every canopy page.</summary>
        internal Material VistaBoughs
        {
            get
            {
                if(!vistaBoughs)
                {
                    var shader=Resources.Load<Shader>("Sector17/VistaCanopy");
                    if(!shader || !shader.isSupported)return Boughs;
                    vistaBoughs=new Material(shader){name="Sector 17 | Matte horizon foliage",enableInstancing=true};
                }
                return vistaBoughs;
            }
        }

        internal Material Boughs
        {
            get
            {
                if(boughs!=null)return boughs;
                boughs=new Material(Soil){name="Листва · ветер",enableInstancing=true};
                boughs.EnableKeyword("ZONE_WIND");
                CanopyFinish(boughs);
                return boughs;
            }
        }

        // Keep placement, harvested keys and the old random streams independent
        // of tree variety. Pine dominates the slopes, willow follows wet ground.
        internal static int Species(int original,float wet,float grove,float roll)
        {
            if(wet>.42f && roll<.53f)return Willow;
            if(original<4)
                return roll<.40f?original:roll<.68f?PineTree:roll<.91f?Larch:Birch;
            if(roll<.25f)return original;
            if(roll<.46f+.11f*grove)return Birch;
            if(roll<.68f)return wet>.29f?Willow:Oak;
            if(roll<.86f)return Poplar;
            return wet>.25f?Willow:grove>.4f?PineTree:Oak;
        }

        internal static int ParkSpecies(int kind)=>kind==0?Oak:kind==1?Poplar:Birch;

        internal float Fix14LegacyTreeHeight(int variant)
        {
            if(trees[variant]==null)trees[variant]=MakeTree(variant,out barkCollisions[variant],out barkAxes[variant]);
            return trees[variant].bounds.size.y;
        }

        internal GameObject Woodland(Transform parent,Vector3 p,float size,float yaw,int variant,bool solid)
        {
            if(trees[variant]==null) trees[variant]=MakeTree(variant,out barkCollisions[variant],out barkAxes[variant]);
            var tree=Facet(parent,trees[variant].name,p,Vector3.one*size,Boughs,false,trees[variant]);
            tree.transform.localRotation=Quaternion.Euler(0,yaw,0);
            if(solid) tree.layer=8; // Near-field renderers share the original camera layer.
            // Authored trees inherit the existing deterministic trunk, scale and harvest contract.
            bool authored=Fix14VegetationLibrary.AttachTree(tree,variant,trees[variant].bounds.size.y);
            if(!authored&&SurveyKind(variant)) CanopyDistance(tree,variant);
            if(!solid) return tree;
            tree.layer=8;
            var trunk=tree.AddComponent<MeshCollider>();
            trunk.sharedMesh=barkCollisions[variant];
            tree.AddComponent<FellableTree>().Configure(trunk,barkAxes[variant],trees[variant].bounds.size.y*size);
            return tree;
        }

        static Color TreeBark(int v) => v==Birch?new Color(.74f,.725f,.644f):
            v==PineTree?new Color(.375f,.202f,.12f):new Color(.259f,.193f,.137f);

        // The two detail levels share a skeleton and the same crown envelopes.
        // Keep the coarse hull behind split sprays so that there are no transparent cards.
        static void BranchCrown(DetailMesh m,int v,Vector3[] spine,bool far)
        {
            bool pine=v==PineTree,larch=v==Larch,oak=v==Oak,willow=v==Willow,poplar=v==Poplar;
            Color leaf=pine?new Color(.176f,.348f,.261f):larch?new Color(.69f,.482f,.126f):
                willow?new Color(.344f,.442f,.212f):oak?new Color(.295f,.394f,.109f):
                poplar?new Color(.277f,.44f,.186f):new Color(.58f,.614f,.167f);
            Color bark=TreeBark(v);
            var up=Vector3.up;
            int levels=larch?8:pine?5:poplar?8:6;
            int count=larch?4:pine?4:poplar?3:oak?4:3;
            int low=pine?7:willow?5:4;
            for(int j=0;j<levels;j++)
            for(int k=0;k<count;k++)
            {
                float t=j/(float)(levels-1);
                int n=j*count+k;
                float a=j*2.39996f+6.28318f*k/count+Mathf.Sin(n*7.52f)*.24f;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=Vector3.Cross(up,radial);
                var start=spine[Mathf.RoundToInt(Mathf.Lerp(low,12,t))];
                float radius=pine?2.45f-.94f*t:larch?2.4f*(1-t)+.37f:poplar?.91f-.52f*t:
                    willow?2.46f-t*1.63f:oak?2.9f-t*1.43f:1.82f-1.11f*t;
                float variation=.87f+.15f*Mathf.Sin(3.43f*n+v);
                float reach=radius*variation;
                float lift=(larch?-.16f:pine?.37f:oak?.88f:willow?.42f:.92f)+Mathf.Sin(n*5.2f)*.37f;
                lift*=1-.76f*t*t;
                var elbow=start+radial*reach*.52f+side*.17f+up*(lift*.63f+.08f);
                var end=start+radial*reach+up*lift;
                if(far)m.Stem(start,end,.103f,.032f,bark,3);
                else
                {
                    float thick=(oak?.154f:.083f)*(1-.55f*t);
                    m.Stem(start,elbow,thick,thick*.69f,bark,5);
                    m.Stem(elbow,end,thick*.69f,.012f,bark,4);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var fork=end+side*(s*.55f*variation)+up*(willow?-.47f:.35f);
                        m.Stem(elbow,fork,thick*.43f,0,bark,4);
                    }
                }
                float w=(poplar?.74f:oak?1.31f:larch?.96f:pine?1.23f:1.09f)*(.84f+.35f*variation-.20f*t);
                float h=poplar?1.37f:oak?.99f:pine?.69f:larch?.51f:willow?.73f:1.02f;
                var peak=end+up*h+radial*.13f;
                var belly=end-up*(willow?(far?1.84f:.76f):h*.79f)-radial*(reach*.38f);
                Color pigment=leaf*(.75f+.18f*t+.18f*variation);
                int corners=far?4:7;
                Vector3 rim=radial*w;
                for(int i=1;i<=corners;i++)
                {
                    float phi=6.283185f*i/corners;
                    var next=(radial*Mathf.Cos(phi)+side*Mathf.Sin(phi))*w;
                    if(i!=corners)next+=up*(.17f*Mathf.Sin(n+phi*2.77f));
                    var left=end+rim;var right=end+next;
                    var shade=pigment*(.92f+Mathf.Sin(i*2.81f+n)*.138f);
                    m.Tri(left,right,peak,shade);
                    m.Tri(left,belly,right,shade*.61f);
                    if(!far)
                    {
                        var fork=Vector3.Lerp(left,peak,.41f);
                        var tuft=left+rim*.30f+up*(.24f*Mathf.Cos(n+phi*3));
                        m.Leaf(fork,tuft,Vector3.Lerp(left,right,.66f),shade*1.15f);
                        for(int s=0;s<3;s++)
                        {
                            var root=Vector3.Lerp(left,right,.32f*s);
                            var width=(right-left)*.147f;
                            float drop=(willow?1.4f+1.26f*variation-.89f*t:larch?.57f:pine?.28f:.48f);
                            drop*=.78f+.27f*Mathf.Sin(phi*3.23f+n*2+s);
                            var point=root+rim*(willow?.16f:.49f)-up*drop;
                            m.Leaf(root-width,root+width,point,shade*(s==1?.94f:.78f));
                            if(s==1 && ((n+i)&1)==0){
                                // Break the outer silhouette into individual sprays.
                                var branch=point+rim*.27f+up*(willow?-.36f:.078f);
                                var line=branch-root;
                                for(int l=0;l<4;l++){
                                    var baseLeaf=root+line*(.20f+l*.18f);
                                    var curl=width*((l&1)==0?1.12f:-1.12f);
                                    var tip=baseLeaf+curl+line*.39f+up*(.043f*l-.071f);
                                    var rib=Vector3.Cross(line,curl).normalized*(pine?.029f:.068f);
                                    m.Leaf(baseLeaf-rib,baseLeaf+rib,tip,shade*(.80f+l*.13f));
                                }
                            }
                            if(willow || v==Birch)
                                m.Leaf(root,point+width*1.6f,Vector3.Lerp(root,point,.47f)-width,shade*1.08f);
                        }
                    }
                    rim=next;
                }
            }
        }

        static Mesh MakeTree(int variant,out Mesh collision,out Vector3[] spine)
        {
            var m=new DetailMesh(); var barkShape=new DetailMesh(); spine=new Vector3[13];
            var rng=new Random(271+variant*101);
            float R(float lo,float hi) => Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            Vector3 Dir(float a) => new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            bool fir=variant<4 || variant==PineTree || variant==Larch;
            bool autumn=variant==6 || variant==7;
            var bark=new Color(.245f,.189f,.16f);
            var foliage=new Color(.144f,.248f,.227f)*R(.84f,1.37f);
            var rust=new Color(.595f,.267f,.097f);
            var up=Vector3.up;
            float tall=fir ? R(8.7f,11.8f) : R(6.7f,9.2f);
            if(variant>=PineTree)
            {
                bark=TreeBark(variant);
                tall=variant==PineTree?12.4f:variant==Poplar?11.8f:variant==Willow?6.6f:variant==Oak?8.2f:10.4f;
            }
            for(int n=0;n<7;n++)
            {
                var outwards=Dir(.895f*n);
                Vector3 knot=outwards*R(.25f,.46f)+up*R(.04f,.16f);
                m.Stem(up*R(.5f,.95f),knot,.1f,.14f,bark);
                m.Stem(knot,outwards*R(.85f,1.56f)-up*.26f,.14f,0,bark);
            }
            Vector3 last=-up*.48f; spine[0]=last;
            Vector3 lean=Dir(R(0,6.28f))*R(.04f,fir?.105f:.28f);
            float radius=.36f;
            for(int k=0;k<12;k++)
            {
                float t=(k+1)/12f;
                Vector3 p=last+up*(tall/12)+lean*t+Dir(k*2.7f)*(fir?.048f:.21f);
                float r=.235f*(1-t)+.014f;
                m.Stem(last,p,radius,r,bark,9);
                // Keep the original random stream for the branch and collider layout.
                if(k<6) for(int j=0;j<7;j++)
                {
                    Vector3 stripe=Dir(.8976f*j+.093f*k);
                    var root=last+stripe*(radius*.96f);
                    var tip=p+stripe*(r*.963f);
                    m.Stem(root,tip,radius*.073f,.002f,bark*(j%3==0?.62f:1.24f),3);
                    if((j+2*k)%5==0)
                        m.Stem(root,Vector3.Lerp(root,tip,.45f)+stripe*.024f,.043f,.019f,foliage*.71f,4);
                }
                barkShape.Stem(last,p,radius,r,bark,9); spine[k+1]=p;
                radius=r;
                last=p;
                if(variant==Birch && k<9)
                {
                    for(int i=0;i<4;i++)
                    {
                        var normal=Dir(1.57f*i+k);
                        var side=Vector3.Cross(normal,up);
                        var mark=p+normal*r*1.022f;
                        m.Leaf(mark-side*r*.46f,mark+side*r*.68f,mark+up*.092f,new Color(.15f,.14f,.13f));
                    }
                }
                if(variant>=PineTree)continue;
                if(k<2) continue;
                if(fir)
                {
                    for(int j=0;j<8;j++)
                    {
                        Vector3 dir=Dir(j*.7854f+k*2.4f+R(-.19f,.19f));
                        var side=Vector3.Cross(up,dir);
                        float reach=(.46f+2.35f*(1-t))*R(.63f,1.14f);
                        var start=p+up*R(-.4f,.37f);
                        var tip=start+dir*reach+up*R(-.56f,.31f);
                        m.Stem(start,tip,.052f,.009f,bark,4);
                        if(k==2 && j%3!=0) continue;
                        Color tone=foliage*R(.74f,1.25f);
                        // Overlapping, drooping sprays with separately cut needle tips.
                        for(int q=0;q<5;q++)
                        {
                            float u=q*.18f;
                            Vector3 basePoint=Vector3.Lerp(start,tip,u)+up*(1-u)*.49f;
                            Vector3 end=Vector3.Lerp(start,tip,u+.24f)-up*.1f;
                            for(int s=-1;s<=1;s+=2)
                            {
                                Vector3 leaf=end+(s*side*.48f+dir*.17f)*(.95f-u*.72f)-up*R(.18f,.61f);
                                m.Leaf(basePoint,leaf,end,tone);
                                var spray=tone*R(.7f,1.12f);
                                var shoulder=Vector3.Lerp(basePoint,leaf,.57f);
                                var pin=leaf+dir*.25f-up*.07f;
                                m.Leaf(basePoint,shoulder+dir*.23f,leaf,spray);
                                m.Leaf(shoulder,leaf,pin,spray*.85f);
                                m.Leaf(shoulder,shoulder+dir*.18f,leaf*.68f+pin*.32f-up*.12f,spray*1.14f);
                                if(q%2==0) m.Leaf(shoulder,leaf,leaf+side*s*.12f-up*.16f,tone*.86f);
                            }
                        }
                    }
                }
                else
                {
                    for(int j=0;j<2;j++)
                    {
                        float angle=k*2.4f+j*3.14f;
                        Vector3 dir=Dir(angle);
                        Vector3 limb=p;
                        float length=(1.03f-t)*1.32f+.38f;
                        for(int q=0;q<4;q++)
                        {
                            Vector3 end=limb+length*(dir*R(.4f,.91f)+up*R(.14f,.74f)+Dir(R(0,6.28f))*.34f);
                            m.Stem(limb,end,(4-q)*.024f,(3-q)*.024f,bark,6);
                            for(int f=-1;f<=1;f+=2)
                            {
                                Vector3 fork=Dir(angle+f*R(.39f,1.5f));
                                Vector3 elbow=Vector3.Lerp(limb,end,.65f)+fork*R(.24f,.65f)+up*R(-.2f,.63f);
                                m.Stem(Vector3.Lerp(limb,end,.65f),elbow,.039f,.022f,bark);
                                for(int l=0;l<3;l++)
                                {
                                    var terminal=elbow+Dir(angle+l*2.1f)*R(.19f,.61f)+up*R(.11f,.88f);
                                    m.Stem(elbow,terminal,.023f,0,bark,4);
                                    if(!autumn || R(0,1)<.25f) continue;
                                    for(int n=0;n<6;n++)
                                    {
                                        var leaf=Dir(n*1.047f);
                                        var tip=terminal+leaf*R(.14f,.48f)-up*R(.03f,.3f);
                                        m.Leaf(terminal,tip,tip+Vector3.Cross(leaf,up)*.18f,rust*R(.6f,1.24f));
                                    }
                                }
                            }
                            limb=end;
                        }
                    }
                }
            }
            if(variant>=PineTree)BranchCrown(m,variant,spine,false);
            else if(fir) m.Stem(last-up*1.2f,last+up*.46f,.38f,0,foliage,8);
            collision=barkShape.Finish("Ствол · поверхность коры");
            m.BendFrom(0,3.35f,tall-3.35f,variant==Oak?166:232);
            string label=variant==PineTree?"Сосна":variant==Larch?"Лиственница":variant==Birch?"Берёза":
                variant==Oak?"Дуб":variant==Willow?"Плакучая ива":variant==Poplar?"Тополь":
                fir?"Ель":autumn?"Ржавая роща":"Сухостой";
            return m.Finish(label);
        }
    }
}
