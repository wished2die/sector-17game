using System.Collections.Generic;
using UnityEngine;

using Random = System.Random;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // Reuse the exact terrain vertices while dressing a tile. Ground queries outside it
        // still use the continuous generator (e.g. the far end of a bridge).
        Vector3[] groundSamples;
        Vector3 sampleOrigin;
        bool samplingTile;
        float GroundSample(float x,float z)
        {
            if(samplingTile)
            {
                const float inv=Grid/(float)Size;
                int i=Mathf.RoundToInt((x-sampleOrigin.x)*inv),j=Mathf.RoundToInt((z-sampleOrigin.z)*inv);
                if((uint)i<=Grid && (uint)j<=Grid) return groundSamples[j*(Grid+1)+i].y;
            }
            return Height(x,z);
        }

        // Interpolate the actual two triangles used by Terrain, including at a chunk edge.
        float Ground(float x, float z)
        {
            const float stride = (float)Size / Grid;
            float ax = Mathf.Floor(x / stride) * stride, az = Mathf.Floor(z / stride) * stride;
            float u = (x - ax) / stride, v = (z - az) / stride;
            float b = GroundSample(ax + stride, az), c = GroundSample(ax, az + stride);
            if (u + v <= 1) return GroundSample(ax, az) * (1 - u - v) + b * u + c * v;
            return GroundSample(ax + stride, az + stride) * (u + v - 1) + c * (1 - u) + b * (1 - v);
        }



        void Snag(Transform holder,Vector3 position,float scale, Random rng,string key)
        {
            int yaw=rng.Next(360);
            int twist=rng.Next(-14,14);
            GrowTree(holder,position,scale,yaw,4+Mathf.Abs(twist)%5,key);
        }

        void AddGrove(Transform holder,Vector3 origin,Vector2Int cell,bool site)
        {
            if(site&&ResearchParcel(cell))return;
            var rng=new Random((int)WorldLayout.Hash(seed,cell.x,cell.y,531));
            float Next() => (float)rng.NextDouble();
            int ordinal=0;
            void Place(float x,float z,int variant,float scale)
            {
                if(ResearchApproach(cell,x,z)||(IsSketch && ExcludeSketch(origin.x+x,origin.z+z,1.3f)))return;
                var p=new Vector3(x,Ground(origin.x+x,origin.z+z),z);
                float roll=(WorldLayout.Hash(seed,cell.x,cell.y,31072+ordinal)&65535)/65536f;
                int biome=BiomeIndex(x+origin.x,z+origin.z);
                variant=IndustrialArt.Species(variant,biome==1?1:0,biome==0?1:0,roll);
                GrowTree(holder,p,scale,rng.Next(360),variant,TreeKey(cell,"grove",ordinal++));
            }
            if(site)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    Place(24+s*12.7f,25+Next()*4,6+rng.Next(2),1.24f);
                    Place(24+s*11.4f,34+Next()*3,rng.Next(4),1.18f);
                    Place(24+s*5.6f,40+Next()*4,4+rng.Next(4),1.56f);
                }
            }
            int treeCount=IsSketch?Mathf.RoundToInt(7+23*Sketch.Forest(new Vector2(origin.x+24,origin.z+24))):15;
            for(int i=0;i<treeCount;i++)
            {
                float x=2+Next()*44, z=2+Next()*44;
                if(site && (Mathf.Abs(x-24)<15 || z>37)) continue;
                int biome=BiomeIndex(x+origin.x,z+origin.z);
                if (biome==2 || (biome==3 && Next()<.7f)) continue;
                int variant=biome==0 && Next()>.24f ? rng.Next(4) : 4+rng.Next(5);
                Place(x,z,variant,.69f+Next()*.67f);
            }
        }
    }
}
