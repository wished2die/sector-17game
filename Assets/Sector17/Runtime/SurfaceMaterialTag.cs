using UnityEngine;

namespace Sector17
{
    /// <summary>Explicit material overrides on real mesh and prop colliders.</summary>
    public sealed class SurfaceMaterialTag : MonoBehaviour
    {
        public RustSurface Material=RustSurface.Dirt;
        public static RustSurface FromName(string name)
        {
            if(string.IsNullOrEmpty(name))return RustSurface.Dirt;
            string n=name.ToLowerInvariant();
            if(n.Contains("grass")||n.Contains("moss"))return RustSurface.Grass;
            if(n.Contains("rock")||n.Contains("stone")||n.Contains("concrete")||n.Contains("asphalt"))return RustSurface.Stone;
            if(n.Contains("wood")||n.Contains("log")||n.Contains("trunk"))return RustSurface.Wood;
            if(n.Contains("metal")||n.Contains("steel")||n.Contains("iron"))return RustSurface.Metal;
            if(n.Contains("water")||n.Contains("lake"))return RustSurface.Water;
            return RustSurface.Dirt;
        }
        public static RustSurface Resolve(Collider hit,Vector3 position)
        {
            if(!hit)return RustSurface.Dirt;
            var tag=hit.GetComponentInParent<SurfaceMaterialTag>();if(tag)return tag.Material;
            var terrain=hit.GetComponent<Terrain>();
            if(terrain&&terrain.terrainData)
            {
                var t=terrain.terrainData;var p=position-terrain.transform.position;
                int x=Mathf.Clamp((int)(p.x/t.size.x*t.alphamapWidth),0,t.alphamapWidth-1);
                int y=Mathf.Clamp((int)(p.z/t.size.z*t.alphamapHeight),0,t.alphamapHeight-1);
                var sample=t.GetAlphamaps(x,y,1,1);int best=0;
                for(int i=1;i<t.alphamapLayers;i++)if(sample[0,0,i]>sample[0,0,best])best=i;
                return best<t.terrainLayers.Length&&t.terrainLayers[best]?FromName(t.terrainLayers[best].name):RustSurface.Dirt;
            }
            return FromName(hit.name);
        }
    }

}
