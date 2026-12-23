using System.Collections.Generic;
using UnityEngine;
namespace Sector17
{
    // Generated per-building geometry belongs to the streamed building, not to the shared material assets.
    public sealed class RadtownBuildingMeshLifetime:MonoBehaviour
    {
        readonly List<Mesh> meshes=new List<Mesh>();
        internal void Take(Mesh m){meshes.Add(m);}
        void OnDestroy(){foreach(var m in meshes)RadtownBuildingGenerator.Free(m);meshes.Clear();}
    }
}
