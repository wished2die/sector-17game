using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        readonly Dictionary<Vector3Int,Mesh> bevels = new Dictionary<Vector3Int,Mesh>();
        internal readonly Mesh Chest, Calf;

        // Quantised bevels share a mesh across parts with similar proportions. The original
        // colliders retain the full envelope for doors, movable machinery and pickups.
        Mesh CastBlock(Vector3 size)
        {
            float radius = Mathf.Min(.055f, .14f * Mathf.Min(size.x,Mathf.Min(size.y,size.z)));
            int Steps(float side) => Mathf.Clamp(Mathf.RoundToInt(64*radius/side),1,9);
            var key = new Vector3Int(Steps(size.x),Steps(size.y),Steps(size.z));
            if (bevels.TryGetValue(key,out Mesh result)) return result;
            Vector3 core = Vector3.one*.5f - (Vector3)key/64;
            var points = new List<Vector3>(132);
            var indices = new List<int>(132);
            var properties = new List<Vector2>(132);
            void Tri(Vector3 a,Vector3 b,Vector3 c,float edge)
            {
                if(Vector3.Dot(a,Vector3.Cross(b-a,c-a))<0) AddTriangle(points,indices,a,c,b);
                else AddTriangle(points,indices,a,b,c);
                for(int i=0;i<3;i++) properties.Add(new Vector2(0,edge));
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float edge)
            {
                Tri(a,b,c,edge); Tri(a,c,d,edge);
            }
            var axes = new[]{Vector3.right,Vector3.up,Vector3.forward};
            for(int axis=0;axis<3;axis++)
            {
                int next=(axis+1)%3, last=(axis+2)%3;
                Vector3 across=axes[next]*core[next], along=axes[last]*core[last];
                for(int u=-1;u<=1;u+=2)
                {
                    Vector3 mid=axes[axis]*(u*.5f);
                    Quad(mid-across-along,mid+across-along,mid+across+along,mid-across+along,0);
                    for(int v=-1;v<=1;v+=2)
                    {
                        Vector3 a=mid+v*across,b=axes[axis]*(core[axis]*u)+axes[next]*(.5f*v);
                        Quad(a-along,b-along,b+along,a+along,1);
                        if(axis==0) for(int w=-1;w<=1;w+=2)
                            Tri(a+along*w,b+along*w,new Vector3(core.x*u,core.y*v,.5f*w),1);
                    }
                }
            }
            result = new Mesh {name="Катаная кромка"};
            result.SetVertices(points); result.SetUVs(2,properties);
            result.SetTriangles(indices,0); result.RecalculateNormals();
            bevels.Add(key,result);
            return result;
        }
    }
}
