using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17.Editor
{
    // Import once, not when an NPC spawns. Only Unity-native Mesh and typed asset data
    // enter the player. No dependency on Python, Blender, runtime compression or mesh building.
    [ScriptedImporter(1, "briar")]
    public sealed class Briar096Importer : ScriptedImporter
    {
        [Serializable] private class Meta
        {
            public string sourceSha256;
            public string[] boneNames,materialNames;
            public int[] parentIndices;
            public float[] roughness, emissionStrength, specular;
            public Vector3[] restJointPositions;
            public Vector3 eyePoint,facePoint;
        }

        [StructLayout(LayoutKind.Sequential)] struct Surface
        {
            public Vector3 position;
            public Vector3 normal;
            public Color32 pigment;
        }
        sealed class Part
        {
            public int mat, count, numIndices;
            public byte[] pos, norm, col, joints, weights;
            public int[] triangles;
        }

        static int CheckCount(BinaryReader r,int max)
        {
            int n=r.ReadInt32();if(n<=0||n>max)throw new InvalidDataException("Invalid Briar payload count: "+n);return n;
        }
        static byte[] Get(BinaryReader r,int n)
        {
            var a=r.ReadBytes(n);if(a.Length!=n)throw new EndOfStreamException("Truncated Briar sculpt");return a;
        }
        static float[] Floats(byte[] b)
        {
            var f=new float[b.Length/4];Buffer.BlockCopy(b,0,f,0,b.Length);return f;
        }
        static Vector3 V(float[] a,int i) {return new Vector3(a[i],a[i+1],a[i+2]);}

        static Mesh ReadMesh(BinaryReader r,Briar096Data data,int l)
        {
            int np=CheckCount(r,100),n=0,nw=0,ni=0;
            var parts=new Part[np];int[] subN=new int[data.materialNames.Length];
            for(int p=0;p<np;p++)
            {
                var a=parts[p]=new Part();
                a.mat=r.ReadInt32();a.count=CheckCount(r,2200000);
                a.numIndices=CheckCount(r,12000000);
                if(a.mat<0||a.mat>=subN.Length||a.numIndices%3!=0)throw new InvalidDataException("Bad Briar submesh");
                n=checked(n+a.count);ni=checked(ni+a.numIndices);
                if(n>2200000||ni>12000000)throw new InvalidDataException("Briar mesh exceeds limit");
                subN[a.mat]+=a.numIndices;
                a.pos=Get(r,a.count*12);a.norm=Get(r,a.count*12);a.col=Get(r,a.count*4);a.joints=Get(r,a.count*4);a.weights=Get(r,a.count*4);
                for(int j=0;j<a.weights.Length;j++){if(a.weights[j]!=0)nw++;}
                a.triangles=new int[a.numIndices];Buffer.BlockCopy(Get(r,a.numIndices*4),0,a.triangles,0,a.numIndices*4);
            }
            var m=new Mesh(){name="CH_Briar_v2_LOD"+l,indexFormat=IndexFormat.UInt32};
            var s=new NativeArray<Surface>(n,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
            var boneCount=new NativeArray<byte>(n,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
            var bw=new NativeArray<BoneWeight1>(nw,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
            var indices=new NativeArray<int>(ni,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
            try {
                var begin=new int[subN.Length];var cursor=new int[subN.Length];for(int i=1;i<begin.Length;i++)begin[i]=begin[i-1]+subN[i-1];Array.Copy(begin,cursor,begin.Length);
                int vo=0,wi=0;var bounds=new Bounds();bool have=false;
                foreach(var a in parts)
                {
                    float[] ps=Floats(a.pos),ns=Floats(a.norm);a.pos=a.norm=null;
                    for(int i=0;i<a.count;i++)
                    {
                        int k=i*4,t=i*3;
                        var pos=V(ps,t);
                        if(!have){bounds=new Bounds(pos,Vector3.zero);have=true;}else bounds.Encapsulate(pos);
                        s[vo+i]=new Surface{position=pos,normal=V(ns,t),pigment=new Color32(a.col[k],a.col[k+1],a.col[k+2],a.col[k+3])};
                        int count=0,sum=0;
                        for(int j=0;j<4;j++) {
                            int w=a.weights[k+j],bi=a.joints[k+j];
                            if(w==0)continue;if(bi>=data.boneNames.Length)throw new InvalidDataException("Briar bone index out of range");
                            count++;sum+=w;bw[wi++]=new BoneWeight1{boneIndex=bi,weight=w*(1f/255)};
                        }
                        if(sum!=255)throw new InvalidDataException("Non-normalized Briar weights");
                        boneCount[vo+i]=(byte)count;
                    }
                    int off=cursor[a.mat];
                    for(int i=0;i<a.numIndices;i++) {
                        int v=a.triangles[i];if((uint)v>=(uint)a.count)throw new InvalidDataException("Invalid Briar topology");indices[off+i]=vo+v;
                    }
                    cursor[a.mat]+=a.numIndices;vo+=a.count;
                    a.col=a.joints=a.weights=null;a.triangles=null;
                }
                m.SetVertexBufferParams(n,new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4));
                m.SetVertexBufferData(s,0,0,n);
                m.SetIndexBufferParams(ni,IndexFormat.UInt32);m.SetIndexBufferData(indices,0,0,ni);
                m.subMeshCount=subN.Length;
                for(int i=0;i<subN.Length;i++)
                {
                    if(cursor[i]!=begin[i]+subN[i])throw new InvalidDataException("Incorrect Briar index ranges");
                    m.SetSubMesh(i,new SubMeshDescriptor(begin[i],subN[i],MeshTopology.Triangles){bounds=bounds,firstVertex=0,vertexCount=n},MeshUpdateFlags.DontRecalculateBounds);
                }
                m.bounds=bounds;
                var binds=new Matrix4x4[data.boneNames.Length];for(int b=0;b<binds.Length;b++)binds[b]=Matrix4x4.Translate(-data.restJointPositions[b]);
                m.bindposes=binds;m.SetBoneWeights(boneCount,bw);
                if(m.vertexCount!=n||m.subMeshCount!=subN.Length||bounds.size.y<2.36f||bounds.size.y>2.40f)throw new InvalidDataException("Briar mesh scale or structure mismatch");
                return m;
            } finally {indices.Dispose();bw.Dispose();boneCount.Dispose();s.Dispose();}
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            using(var src=File.OpenRead(ctx.assetPath))
            using(var z=new GZipStream(src,CompressionMode.Decompress))
            using(var r=new BinaryReader(z,Encoding.UTF8))
            {
                if(Encoding.ASCII.GetString(Get(r,8))!="BRR096A1")throw new InvalidDataException("Unsupported Briar format");
                string json=Encoding.UTF8.GetString(Get(r,CheckCount(r,1<<20)));
                var meta=JsonUtility.FromJson<Meta>(json);
                if(meta==null||meta.sourceSha256!="CD8C7BF12808F945E864D69247BDA473A8B80443E583F41D8F61F5EB79FB32F9"||meta.boneNames==null||meta.materialNames==null||meta.materialNames.Length!=5||meta.restJointPositions.Length!=meta.boneNames.Length||meta.parentIndices.Length!=meta.boneNames.Length)throw new InvalidDataException("Unrecognized CH_Briar_v2 master/rig");
                var d=ScriptableObject.CreateInstance<Briar096Data>();d.name="CH_Briar_v2";
                d.sourceSha256=meta.sourceSha256;d.boneNames=meta.boneNames;d.materialNames=meta.materialNames;d.restJointPositions=meta.restJointPositions;d.parentIndices=meta.parentIndices;d.roughness=meta.roughness;d.emissionStrength=meta.emissionStrength;d.specular=meta.specular;d.eyePoint=meta.eyePoint;d.facePoint=meta.facePoint;
                int count=CheckCount(r,4);d.lods=new Mesh[count];
                for(int l=0;l<count;l++){var mesh=ReadMesh(r,d,l);d.lods[l]=mesh;ctx.AddObjectToAsset("lod"+l,mesh);}
                if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing Briar data");
                ctx.AddObjectToAsset("character",d);ctx.SetMainObject(d);
            }
        }
    }
}
