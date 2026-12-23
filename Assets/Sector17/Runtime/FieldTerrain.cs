using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        const string SurfaceRoot = "FieldSurvey/Terrain/";
        const int DetailGrid = 48;
        static TerrainData fieldTemplate;
        static Material fieldMaterial;

        // Keep the triangle collider for placement, vehicles, harvesting and precise metro cutouts.
        // Match every height sample across tiles using one common vertical range.
        UnityEngine.Terrain BuildFieldSurface(Transform parent, Mesh mesh, Vector3 origin, Vector2Int tile)
        {
            if (TerrainVersion < 2 || mesh.vertexCount != Grid * Grid * 6) return null;
            if (!fieldTemplate) fieldTemplate = Resources.Load<TerrainData>(SurfaceRoot+"FieldTile");
            if (!fieldMaterial) fieldMaterial = Resources.Load<Material>(SurfaceRoot+"TerrainLit");
            if (!fieldTemplate || !fieldMaterial) return null;

            const float floor = -128, range = 1024;
            int n = Grid+1;
            var heights = new float[n,n];
            var paint = new float[Grid,Grid,3];
            for (int z=0;z<n;z++)
            for (int x=0;x<n;x++)
            {
                int k=z*n+x;
                Vector3 v=groundSamples[k];
                float y=(v.y-floor)/range;
                if (y<0 || y>1) return null;
                heights[z,x]=y;
                if (x==Grid || z==Grid) continue;
                float px=v.x+.75f, pz=v.z+.75f;
                Vector4 biome=Weights(px,pz);
                float rise=Mathf.Abs(v.y-groundSamples[k+1].y)+Mathf.Abs(v.y-groundSamples[k+n].y);
                float patch=Noise(origin.x+px,origin.z+pz,.081f,127);
                float bare=Mathf.Max(bareGround[k],Mathf.Max(bareGround[k+1],bareGround[k+n]));
                float rock=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,1.42f,rise+.33f*biome.z))*(1-bare);
                float grass=Mathf.Clamp01(.42f+biome.w*.43f+biome.x*.16f-biome.z*.37f+(patch-.5f)*1.5f)*(1-bare)*(1-rock);
                paint[z,x,0]=grass;
                paint[z,x,1]=1-grass-rock;
                paint[z,x,2]=rock;
            }
            var data=Object.Instantiate(fieldTemplate);
            data.size=new Vector3(Size,range,Size);
            data.SetHeights(0,0,heights);
            data.SetAlphamaps(0,0,paint);
            var go=IndustrialArt.Group(parent,"Подлесок • TerrainLit",Vector3.up*floor).gameObject;
            var surface=go.AddComponent<UnityEngine.Terrain>();
            surface.terrainData=data;
            surface.materialTemplate=fieldMaterial;
            surface.drawInstanced=true;
            surface.heightmapPixelError=1;
            surface.basemapDistance=260;
            surface.detailObjectDistance=48;
            surface.shadowCastingMode=ShadowCastingMode.On;
            surface.drawTreesAndFoliage=CanopyRing(current,tile)<=GrassRange;
            return surface;
        }

        // A cell must already have passed the same exclusion tests as the hand-placed cover.
        sealed class FieldDetails
        {
            readonly int[,] tufts=new int[DetailGrid,DetailGrid], gravel=new int[DetailGrid,DetailGrid];
            public void Offer(Vector3 foot,bool stone)
            {
                int i=(int)foot.x, j=(int)foot.z;
                (stone?gravel:tufts)[j,i]=1;
            }
            public void Apply(TerrainData data)
            {
                data.SetDetailLayer(0,0,0,tufts);
                data.SetDetailLayer(0,0,1,gravel);
            }
        }
    }
}
