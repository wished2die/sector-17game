using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal readonly struct WildernessRoofSpan
    {
        internal readonly Vector3 Center,Size;
        internal readonly Quaternion Rotation;
        internal readonly int BaseStart,RoofStart;
        internal WildernessRoofSpan(Vector3 center,Vector3 size,Quaternion rotation,int baseStart,int roofStart)
        {Center=center;Size=size;Rotation=rotation;BaseStart=baseStart;RoofStart=roofStart;}
    }

    /// <summary>Render-only real .54 Blender corrugation donor, fitted to the nine existing
    /// collapsed shelter slats. A single additional PBR material slot on the original renderer.
    /// No new collider, GameObject, random draw, save field or per-frame work.</summary>
    internal sealed class WildernessRoofModules
    {
        internal const int VerticesPerSlat=324;
        const string BankSha="4b9fce6ad5c6d9cbb79dc79f69108008f692b6101c3f523234925ca9678a63a6";
        static Vector3[] source;
        static bool attempted;
        readonly List<Vector3> vertices=new List<Vector3>(VerticesPerSlat*9);
        internal readonly Material Material;
        internal int VertexCount=>vertices.Count;

        WildernessRoofModules(Material material){Material=material;}
        internal static WildernessRoofModules TryCreate()
        {
            // Validate the actual immutable donor before substituting any of the original strips.
            if(!attempted)
            {
                attempted=true;TextAsset asset=null;
                try
                {
                    asset=Resources.Load<TextAsset>("Sector17/RustArchitecture/WildernessShelterRoof");
                    if(!asset||asset.bytes.Length!=3900)throw new InvalidDataException("roof bank length");
                    var data=asset.bytes;
                    using(var sha=SHA256.Create())
                        if(BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant()!=BankSha)
                            throw new InvalidDataException("roof bank SHA");
                    using(var input=new MemoryStream(data,false))
                    using(var reader=new BinaryReader(input))
                    {
                        if(new string(reader.ReadChars(8))!="S17WRF01"||reader.ReadInt32()!=VerticesPerSlat)
                            throw new InvalidDataException("roof bank descriptor");
                        var points=new Vector3[VerticesPerSlat];
                        for(int i=0;i<points.Length;i++)
                        {
                            var p=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                            if(!(Mathf.Abs(p.x)<=.500001f&&Mathf.Abs(p.y)<=.500001f&&Mathf.Abs(p.z)<=.500001f))
                                throw new InvalidDataException("roof envelope");
                            points[i]=p;
                        }
                        for(int i=0;i<points.Length;i+=3)
                            if(Vector3.Cross(points[i+1]-points[i],points[i+2]-points[i]).sqrMagnitude<1e-14f)
                                throw new InvalidDataException("roof triangle");
                        if(input.Position!=input.Length)throw new InvalidDataException("roof bank trailing bytes");
                        source=points;
                    }
                }
                catch(Exception e){source=null;Debug.LogWarning("Wilderness shelter source unavailable, original roof retained: "+e.Message);}
                finally{if(asset)Resources.UnloadAsset(asset);}
            }
            if(source==null)return null;
            var paint=Resources.Load<Material>("Sector17/RustArchitecture/CorrugatedRust");
            if(!paint||!paint.shader||!paint.shader.isSupported||paint.shader.name!="HDRP/Lit"||
                !paint.HasProperty("_BaseColorMap")||!paint.GetTexture("_BaseColorMap")||
                !paint.HasProperty("_MaskMap")||!paint.GetTexture("_MaskMap")||
                !paint.HasProperty("_NormalMap")||!paint.GetTexture("_NormalMap"))return null;
            return new WildernessRoofModules(paint);
        }
        internal void Add(Vector3 center,Vector3 size,Quaternion rotation)
        {
            // Same original local transform and exact bounded envelope. Length varies with
            // the existing seed; only ridge length stretches, never its fixed 0.18m pitch.
            for(int i=0;i<source.Length;i++)vertices.Add(center+rotation*Vector3.Scale(source[i],size));
        }
        internal Mesh Join(Mesh prior)
        {
            // Original triangles remain in slot zero, in exactly their previous order, with
            // their original color and normals. New photographed material is slot one.
            int a=prior.vertexCount,b=vertices.Count;
            var positions=new Vector3[a+b];var normals=new Vector3[a+b];var colors=new Color32[a+b];
            var uv=new Vector2[a+b];var tangents=new Vector4[a+b];var roof=new int[b];
            Array.Copy(prior.vertices,positions,a);Array.Copy(prior.normals,normals,a);Array.Copy(prior.colors32,colors,a);
            for(int i=0;i<a;i++){var n=normals[i];var t=Vector3.ProjectOnPlane(Mathf.Abs(n.y)<.98f?Vector3.up:Vector3.right,n).normalized;tangents[i]=new Vector4(t.x,t.y,t.z,1);}
            var white=new Color32(255,255,255,255);
            for(int i=0;i<b;i+=3)
            {
                var n=Vector3.Cross(vertices[i+1]-vertices[i],vertices[i+2]-vertices[i]).normalized;
                var t=Vector3.ProjectOnPlane(Mathf.Abs(n.x)<.98f?Vector3.right:Vector3.forward,n).normalized;
                for(int j=0;j<3;j++)
                {
                    int k=a+i+j;var p=vertices[i+j];
                    positions[k]=p;normals[k]=n;colors[k]=white;uv[k]=new Vector2(p.x,p.z)*.5f;
                    tangents[k]=new Vector4(t.x,t.y,t.z,1);roof[i+j]=k;
                }
            }
            var result=new Mesh{name=prior.name+" | photographed shelter slats"};
            if(positions.Length>65535)result.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            result.vertices=positions;result.normals=normals;result.colors32=colors;result.uv=uv;result.tangents=tangents;
            result.subMeshCount=2;result.SetTriangles(prior.GetIndices(0),0,false);result.SetTriangles(roof,1,false);
            result.RecalculateBounds();Object.Destroy(prior);
            return result;
        }
    }
}
