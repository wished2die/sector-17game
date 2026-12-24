using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal readonly struct WildernessMasonrySpan
    {
        internal readonly Vector3 Center,Size;
        internal readonly Quaternion Rotation;
        internal readonly bool Brick,Solid;
        internal readonly int BaseStart,ModuleStart;
        internal WildernessMasonrySpan(Vector3 center,Vector3 size,Quaternion rotation,bool brick,bool solid,int baseStart,int moduleStart)
        {Center=center;Size=size;Rotation=rotation;Brick=brick;Solid=solid;BaseStart=baseStart;ModuleStart=moduleStart;}
    }

    /// <summary>Two closed authored Blender .54 masonry panel donors, bounded by the
    /// exact irregular seeded wall and exposed brick envelopes. Renderer-only batches;
    /// no new GameObject, collider, seed roll or save field.</summary>
    internal sealed class WildernessMasonryModules
    {
        internal const int VerticesPerPanel=132;
        const string BankSha="e5a79a67bac3304e01b42fd0fd663ffffe714b450000def596149b64e463116c";
        static Vector3[][] source;
        static bool attempted;
        readonly List<Vector3> walls=new List<Vector3>(VerticesPerPanel*64);
        readonly List<Vector3> bricks=new List<Vector3>(VerticesPerPanel*128);
        internal readonly Material Main,Brick;
        WildernessMasonryModules(Material main,Material brick){Main=main;Brick=brick;}
        internal int VertexCount(bool brick)=>(brick?bricks:walls).Count;

        static Material Stock(string semantic)
        {
            var m=Resources.Load<Material>("Sector17/RustArchitecture/"+semantic);
            return m&&m.shader&&m.shader.isSupported&&m.shader.name=="HDRP/Lit"&&
                m.HasProperty("_BaseColorMap")&&m.GetTexture("_BaseColorMap")&&
                m.HasProperty("_MaskMap")&&m.GetTexture("_MaskMap")&&
                m.HasProperty("_NormalMap")&&m.GetTexture("_NormalMap")?m:null;
        }
        internal static WildernessMasonryModules TryCreate(bool farm)
        {
            if(!attempted)
            {
                attempted=true;TextAsset asset=null;
                try
                {
                    asset=Resources.Load<TextAsset>("Sector17/RustArchitecture/WildernessMasonry");
                    if(!asset||asset.bytes.Length!=3188)throw new InvalidDataException("masonry bank length");
                    var data=asset.bytes;
                    using(var sha=SHA256.Create())
                        if(BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant()!=BankSha)
                            throw new InvalidDataException("masonry bank SHA");
                    using(var input=new MemoryStream(data,false))
                    using(var r=new BinaryReader(input))
                    {
                        if(new string(r.ReadChars(8))!="S17MAS01"||r.ReadInt32()!=2)throw new InvalidDataException("masonry bank header");
                        var modules=new Vector3[2][];
                        for(int k=0;k<2;k++)
                        {
                            if(r.ReadInt32()!=VerticesPerPanel)throw new InvalidDataException("masonry descriptor");
                            var points=new Vector3[VerticesPerPanel];
                            for(int i=0;i<points.Length;i++)
                            {
                                var p=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                                if(!(Mathf.Abs(p.x)<=.500001f&&Mathf.Abs(p.y)<=.500001f&&Mathf.Abs(p.z)<=.500001f))
                                    throw new InvalidDataException("masonry unit envelope");
                                points[i]=p;
                            }
                            for(int i=0;i<points.Length;i+=3)
                                if(Vector3.Cross(points[i+1]-points[i],points[i+2]-points[i]).sqrMagnitude<1e-14f)
                                    throw new InvalidDataException("masonry triangle");
                            modules[k]=points;
                        }
                        if(input.Position!=input.Length)throw new InvalidDataException("masonry bank trailing bytes");
                        source=modules;
                    }
                }
                catch(Exception e){source=null;Debug.LogWarning("Wilderness masonry source unavailable, original wall retained: "+e.Message);}
                finally{if(asset)Resources.UnloadAsset(asset);}
            }
            if(source==null)return null;
            var main=Stock(farm?"DampConcreteMoss":"CrackedConcrete");var brick=Stock("OldBrick");
            return main&&brick?new WildernessMasonryModules(main,brick):null;
        }
        internal void Add(Vector3 center,Vector3 size,Quaternion rotation,bool brick)
        {
            var group=brick?bricks:walls;
            foreach(var p in source[brick?1:0])group.Add(center+rotation*Vector3.Scale(p,size));
        }
        internal Mesh Join(Mesh prior)
        {
            int a=prior.vertexCount,b=walls.Count,c=bricks.Count;
            var positions=new Vector3[a+b+c];var normals=new Vector3[a+b+c];var colors=new Color32[a+b+c];
            var uv=new Vector2[a+b+c];var tangents=new Vector4[a+b+c];var wallIndices=new int[b];var brickIndices=new int[c];
            Array.Copy(prior.vertices,positions,a);Array.Copy(prior.normals,normals,a);Array.Copy(prior.colors32,colors,a);
            for(int i=0;i<a;i++){var n=normals[i];var t=Vector3.ProjectOnPlane(Mathf.Abs(n.y)<.98f?Vector3.up:Vector3.right,n).normalized;tangents[i]=new Vector4(t.x,t.y,t.z,1);}
            var white=new Color32(255,255,255,255);
            void Fill(List<Vector3> group,int start,int[] indices,float tile)
            {
                for(int i=0;i<group.Count;i+=3)
                {
                    var n=Vector3.Cross(group[i+1]-group[i],group[i+2]-group[i]).normalized;
                    var tangent=Vector3.ProjectOnPlane(Mathf.Abs(n.x)<.98f?Vector3.right:Vector3.forward,n).normalized;
                    int axis=Mathf.Abs(n.x)>Mathf.Abs(n.y)?(Mathf.Abs(n.x)>Mathf.Abs(n.z)?0:2):
                        (Mathf.Abs(n.y)>Mathf.Abs(n.z)?1:2);
                    for(int j=0;j<3;j++)
                    {
                        int k=start+i+j;var p=group[i+j];
                        positions[k]=p;normals[k]=n;colors[k]=white;
                        uv[k]=(axis==0?new Vector2(p.z,p.y):axis==1?new Vector2(p.x,p.z):new Vector2(p.x,p.y))/tile;
                        tangents[k]=new Vector4(tangent.x,tangent.y,tangent.z,1);indices[i+j]=k;
                    }
                }
            }
            Fill(walls,a,wallIndices,2);Fill(bricks,a+b,brickIndices,2);
            var result=new Mesh{name=prior.name+" | photographed masonry"};
            if(positions.Length>65535)result.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            result.vertices=positions;result.normals=normals;result.colors32=colors;result.uv=uv;result.tangents=tangents;
            result.subMeshCount=3;result.SetTriangles(prior.GetIndices(0),0,false);result.SetTriangles(wallIndices,1,false);
            result.SetTriangles(brickIndices,2,false);result.RecalculateBounds();Object.Destroy(prior);
            return result;
        }
    }
}
