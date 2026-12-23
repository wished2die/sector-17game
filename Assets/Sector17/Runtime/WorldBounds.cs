using UnityEngine;

namespace Sector17
{
    /// <summary>The playable surface of layout V5, aligned to complete 48 m chunks.</summary>
    internal static class WorldBounds
    {
        internal const int Layout=5, MinX=-6384, MaxX=5136, MinZ=-2640, MaxZ=7488;
        internal static readonly Vector2 Min=new Vector2(MinX,MinZ), Max=new Vector2(MaxX,MaxZ),
            Size=new Vector2(MaxX-MinX,MaxZ-MinZ);

        internal static bool Enabled(int layoutVersion)=>layoutVersion>=Layout;
        /// <summary>Point inclusion; a positive margin keeps the whole footprint away from the boundary.</summary>
        internal static bool Contains(Vector2 xz,float margin=0)=>
            xz.x>=MinX+margin && xz.x<=MaxX-margin && xz.y>=MinZ+margin && xz.y<=MaxZ-margin;
        internal static bool Contains(Vector3 xyz,float margin=0)=>Contains(new Vector2(xyz.x,xyz.z),margin);
        /// <summary>Half-open cell range, so no additional chunk is built across the east or north edge.</summary>
        internal static bool ContainsCell(Vector2Int cell)=>
            cell.x>=MinX/WorldLayout.ChunkSize && cell.x<MaxX/WorldLayout.ChunkSize &&
            cell.y>=MinZ/WorldLayout.ChunkSize && cell.y<MaxZ/WorldLayout.ChunkSize;
        internal static bool ContainsChunk(Vector2Int cell)=>ContainsCell(cell);
        internal static Vector2 Clamp(Vector2 xz,float margin=0)=>
            new Vector2(Mathf.Clamp(xz.x,MinX+margin,MaxX-margin),Mathf.Clamp(xz.y,MinZ+margin,MaxZ-margin));
        internal static Vector3 Clamp(Vector3 xyz,float margin=0)=>
            new Vector3(Mathf.Clamp(xyz.x,MinX+margin,MaxX-margin),xyz.y,Mathf.Clamp(xyz.z,MinZ+margin,MaxZ-margin));
    }
}
