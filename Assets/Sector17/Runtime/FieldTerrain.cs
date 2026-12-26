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
        static TerrainLayer[] fieldLayers;
        byte[] freshMeadow;
        static readonly Color MeadowLeaf=new Color32(92,151,73,255);
        static readonly Color MeadowEarth=new Color32(75,111,62,255);

        // A world-space pigment field, never an input to world layout or vegetation RNG.
        float MeadowClimate(float x,float z,float h,Vector4 biome)
        {
            float band=.76f*Noise(x,z,.026f,185)+.24f*Noise(x,z,.087f,519)+.048f*biome.w-.065f*biome.z;
            // Seed-jittered soil pockets with a soft boundary well inside each 64 m cell.
            const float size=64;
            int ix=Mathf.FloorToInt(x/size),iz=Mathf.FloorToInt(z/size);
            uint hash=WorldLayout.Hash(seed,ix,iz,6851);
            float cx=(ix+.24f+.52f*(hash&1023u)/1023f)*size;
            float cz=(iz+.24f+.52f*((hash>>10)&1023u)/1023f)*size;
            float core=5.1f+1.4f*((hash>>20)&255u)/255f;
            float distance=Mathf.Sqrt((x-cx)*(x-cx)+(z-cz)*(z-cz));
            float sod=Mathf.SmoothStep(0,1,Mathf.InverseLerp(core,core+3,distance));
            return sod*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.26f,band))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(180,360,h)));
        }

        // Newly authored V12 footprints do not belong to meadow ground. Both
        // pigments and actual plant placement consult their live reserved geometry.
        internal bool MeadowFixedFootprint(Vector2 p,float margin=0)
        {
            return WorldLayoutVersion>=12 && (FieldReserved(p,margin)||RailRoadsideReserved(p,margin));
        }

        // Non-pigment structural exclusions shared by the renderer and regression probe.
        bool MeadowStructuresReserved(Vector2 p)
        {
            return MeadowFixedFootprint(p,1.3f) || FactionGroundReserved(p.x,p.y,1.3f) || (IsSketch && (TerrainVersion<2 ?
                ExcludeSketch(p.x,p.y,1.3f) :
                SketchOccupied(p) || (TerrainVersion>=3 && SketchUrbanObstacle(p,1.3f)) ||
                RadtownReserved(p,1.3f) || RoadWreckReserved(p,1.3f) ||
                (MetroAvailable && MetroEntranceReserved(p,1.3f))));
        }

        // Test probes actual soil/grass only, not paved or intentionally bare building pads.
        internal bool MeadowNaturalProbe(Vector3 point)
        {
            var cell=Coordinate(point);
            var p=new Vector2(point.x,point.z);
            bool site=cell==Vector2Int.zero || (IsSketch?SketchSite(cell.x,cell.y):WorldLayout.Site(seed,cell.x,cell.y))!=SiteKind.None;
            if(site && Mathf.Abs(point.x-cell.x*Size-24)<14 && Mathf.Abs(point.z-cell.y*Size-24)<14)return false;
            if(TryWildernessRuin(cell,out var hut) && (hut.Center-p).sqrMagnitude<(hut.Radius+1.5f)*(hut.Radius+1.5f))return false;
            return !MeadowStructuresReserved(p);
        }

        // Built once while streaming. Both the ground and the blade colours sample this grid.
        void SampleFreshMeadow(Vector3 origin)
        {
            int n=Grid+1;
            freshMeadow=new byte[n*n];
            var cell=Coordinate(origin+new Vector3(Size*.5f,0,Size*.5f));
            bool site=cell==Vector2Int.zero || (IsSketch?SketchSite(cell.x,cell.y):WorldLayout.Site(seed,cell.x,cell.y))!=SiteKind.None;
            bool rural=TryWildernessRuin(cell,out var hut);
            for(int j=0;j<n;j++)for(int i=0;i<n;i++)
            {
                int k=j*n+i;
                Vector3 v=groundSamples[k];
                float px=origin.x+v.x,pz=origin.z+v.z;
                float s=MeadowClimate(px,pz,v.y,Weights(v.x,v.z));
                if(s<=0 || (IsSketch && v.y<=SketchRegion.WaterLevel+.30f))continue;
                if(site && Mathf.Abs(v.x-24)<14 && Mathf.Abs(v.z-24)<14)continue;
                var p=new Vector2(px,pz);
                if(rural && (hut.Center-p).sqrMagnitude<(hut.Radius+1.5f)*(hut.Radius+1.5f))continue;
                // Reuse the cached transport and water mask from the terrain tint; the
                // conservative cutoff also reserves a verge around tracks/roads/banks.
                if(TerrainVersion>=2 && bareGround[k]>.20f)continue;
                float hx=i<Grid?groundSamples[k+1].y:Height(px+Size/(float)Grid,pz);
                float hz=j<Grid?groundSamples[k+n].y:Height(px,pz+Size/(float)Grid);
                float rise=Mathf.Abs(hx-v.y)+Mathf.Abs(hz-v.y);
                s*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,1.08f,rise));
                if(s<.5f/255)continue;
                if(MeadowStructuresReserved(p))continue;
                freshMeadow[k]=(byte)Mathf.RoundToInt(255*s);
            }
        }

        float FreshAt(float x,float z)
        {
            const float scale=Grid/(float)Size;
            float u=Mathf.Clamp(x*scale,0,Grid),v=Mathf.Clamp(z*scale,0,Grid);
            int i=Mathf.Min((int)u,Grid-1),j=Mathf.Min((int)v,Grid-1),k=j*(Grid+1)+i;
            return Mathf.Lerp(Mathf.Lerp(freshMeadow[k],freshMeadow[k+1],u-i),
                Mathf.Lerp(freshMeadow[k+Grid+1],freshMeadow[k+Grid+2],u-i),v-j)/255f;
        }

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
            if(fieldLayers==null)
            {
                var old=fieldTemplate.terrainLayers;
                var fresh=Resources.Load<TerrainLayer>(SurfaceRoot+"FreshGrass");
                if(!fresh || old.Length!=3)return null;
                fieldLayers=new[]{old[0],old[1],old[2],fresh};
            }
            var paint = new float[Grid,Grid,4];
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
                // Average opposing edge gradients in metres per metre. Rotating a
                // hillside must not turn a grass edge into a diagonal rock band.
                float east=groundSamples[k+1].y,north=groundSamples[k+n].y,corner=groundSamples[k+n+1].y;
                float dx=(east-v.y+corner-north)/3f,dz=(north-v.y+corner-east)/3f;
                float grade=Mathf.Sqrt(dx*dx+dz*dz);
                float patch=.68f*Noise(origin.x+px,origin.z+pz,.036f,127)+.32f*Noise(origin.x+px,origin.z+pz,.081f,127);
                // The road/track/bank mask is a feathered signed distance, not
                // a coverage average. Keep any fully protected corner bare (also
                // fixes rotation dependence), and guard the true centre at edges.
                float bare=Mathf.Max(Mathf.Max(bareGround[k],bareGround[k+1]),Mathf.Max(bareGround[k+n],bareGround[k+n+1]));
                var center=new Vector2(origin.x+px,origin.z+pz);
                if(bare>0 && bare<1){
                    Sketch.Sample(center,out float water,out float road,out float rail);
                    bare=Mathf.Max(bare,Mathf.InverseLerp(-2.2f,0,Mathf.Max(water,Mathf.Max(road,rail+1))));
                }
                if(MeadowFixedFootprint(center))bare=1;
                float cliff=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.91f,grade+.15f*biome.z+.19f*(patch-.5f)));
                float rock=cliff*(1-bare);
                float grass=Mathf.Clamp01(.42f+biome.w*.43f+biome.x*.16f-biome.z*.37f+(patch-.5f)*1.28f)*(1-bare)*(1-rock);
                float fresh=Mathf.Clamp01(FreshAt(px,pz))*(1-bare)*(1-cliff);
                paint[z,x,0]=grass*(1-fresh);
                paint[z,x,1]=(1-grass-rock)*(1-fresh);
                paint[z,x,2]=rock;
                paint[z,x,3]=(1-rock)*fresh;
            }
            var data=Object.Instantiate(fieldTemplate);
            data.terrainLayers=fieldLayers;
            data.size=new Vector3(Size,range,Size);
            data.SetHeights(0,0,heights);
            data.SetAlphamaps(0,0,paint);
            RustTerrainAudioGrid.Register(parent,paint,Size);
            var go=IndustrialArt.Group(parent,"Подлесок • TerrainLit",Vector3.up*floor).gameObject;
            var surface=go.AddComponent<UnityEngine.Terrain>();
            surface.terrainData=data;
            surface.materialTemplate=fieldMaterial;
            surface.drawInstanced=true;
            // Only loaded near terrain joins the native RT acceleration structure; grass and distant vista meshes stay raster-only.
            surface.enableHeightmapRayTracing=HdrpNativeRayTracing.Available;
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
