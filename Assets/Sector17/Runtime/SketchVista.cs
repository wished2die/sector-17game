using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal const int RangeMultiplier=50;
        internal float DrawDistance(bool flying) => Mathf.Min(RangeMultiplier*(TerrainVersion>=3?
            (flying?1500f:1150f):(flying?185f:92f)),flying?ViewRange*1.65f:ViewRange);

        // Strides are in six-metre grid units. The outermost level reaches beyond
        // the flight camera even at the edge of a cell. No extra physics tiles.
        const int HorizonUnit=6;
        Mesh vistaMesh, apronMesh, skylineMesh;
        Vector2Int skylineCorner=new Vector2Int(int.MinValue,int.MinValue);
        Material vistaMaterial;
        Vector2Int vistaCell=new Vector2Int(int.MinValue,int.MinValue);
        int vistaNearCount;
        readonly Dictionary<Vector2Int,Vector3> vistaHeights=new Dictionary<Vector2Int,Vector3>();
        readonly Dictionary<Vector2Int,Color32> vistaDyes=new Dictionary<Vector2Int,Color32>();
        readonly List<Vector3> horizonVertices=new List<Vector3>(22000);
        readonly List<Color32> horizonColors=new List<Color32>(22000);
        readonly List<int> horizonIndices=new List<int>(65000);

        readonly List<MeshRenderer> distantReliefSolarRenderers=new List<MeshRenderer>(2);
        bool distantReliefSolarShadows;
        // QA only: observe the actual native caster state, not the requested flag.
        internal int DistantReliefSolarCasterCount
        {
            get {
                int count=0;
                foreach(var r in distantReliefSolarRenderers)
                    if(r&&r.enabled&&r.gameObject.activeInHierarchy&&r.shadowCastingMode==ShadowCastingMode.On)count++;
                return count;
            }
        }
        // QA-only: probe the actual triangulated native terrain, not Height()'s coarse
        // procedural samples. The colliders exist only during the solar diagnostic.
        internal MeshCollider[] CreateDistantReliefQaColliders(Transform parent)
        {
            var colliders=new List<MeshCollider>(2);
            foreach(var r in distantReliefSolarRenderers)if(r){
                var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)continue;
                var obj=new GameObject("QA distant terrain ray query");obj.transform.SetParent(parent,false);
                obj.transform.SetPositionAndRotation(r.transform.position,r.transform.rotation);obj.transform.localScale=r.transform.lossyScale;
                obj.layer=31;
                var collider=obj.AddComponent<MeshCollider>();collider.sharedMesh=mf.sharedMesh;colliders.Add(collider);
            }
            Physics.SyncTransforms();return colliders.ToArray();
        }
        internal void SetDistantReliefSolarShadows(bool enabled)
        {
            if(distantReliefSolarShadows==enabled)return;
            distantReliefSolarShadows=enabled;
            foreach(var r in distantReliefSolarRenderers)if(r){
                r.shadowCastingMode=enabled?ShadowCastingMode.On:ShadowCastingMode.Off;
                r.receiveShadows=enabled;
            }
        }

        Mesh Panorama(string label,bool terrainSolarCaster=false)
        {
            var obj=IndustrialArt.Group(root,label,Vector3.zero).gameObject;
            var mesh=new Mesh{name=label,indexFormat=IndexFormat.UInt32};
            mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            if(vistaMaterial==null)
            {
                vistaMaterial=new Material(Resources.Load<Shader>("Sector17/Vista"));
                vistaMaterial.SetTexture("_Earth",art.Soil.GetTexture("_StockMap"));
                vistaMaterial.SetFloat("_S17Waterline",IsSketch?SketchRegion.WaterLevel:-10000f);
                vistaMaterial.SetTexture("_Slope",art.Soil.GetTexture("_Finish"));
                vistaMaterial.SetTexture("_Herbage",terrainMaterial.GetTexture("_Forest"));
                if(TerrainVersion>=4)vistaMaterial.SetFloat("_NaturalTerrain",1);
            }
            renderer.sharedMaterial=vistaMaterial;
            // Only terrain rings/apron within the native shadow limit participate.
            // The giant outer skyline and all canopy/other impostors stay excluded.
            if(terrainSolarCaster)distantReliefSolarRenderers.Add(renderer);
            bool casts=terrainSolarCaster&&distantReliefSolarShadows;
            renderer.shadowCastingMode=casts?ShadowCastingMode.On:ShadowCastingMode.Off;
            renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            renderer.receiveShadows=casts;
            return mesh;
        }

        // Reuse seeded samples between overlapping camera rings. Each record stores
        // elevation, woodland cover and an exclusion flag for water or developed land.
        Vector3 PanoramaPoint(int x,int z)
        {
            var k=new Vector2Int(x,z);
            if(vistaHeights.TryGetValue(k,out var v))return v;
            var p=new Vector2(x*HorizonUnit,z*HorizonUnit);
            float h=Height(p.x,p.y)-.035f;
            float grove=IsSketch?Sketch.Forest(p):Noise(p.x,p.y,.009f,42);
            float trees=0;
            if(IsSketch && h<SketchRegion.WaterLevel+.08f) {h=SketchRegion.WaterLevel-.045f;trees=-1;}
            else if(h<168 && (!IsSketch || !ExcludeSketch(p.x,p.y,2.4f)))
            {
                float patch=Noise(p.x,p.y,.011f,224);
                trees=Mathf.Clamp01(.14f+.74f*grove+(patch-.45f)*.94f);
            }
            return vistaHeights[k]=new Vector3(h,grove,trees);
        }
        void ClearPanorama()
        {
            horizonVertices.Clear();horizonColors.Clear();horizonIndices.Clear();
        }
        Color32 GroundDye(int x,int z,float h)
        {
            var key=new Vector2Int(x,z);
            if(vistaDyes.TryGetValue(key,out var dye))return dye;
            var at=new Vector2(x*HorizonUnit,z*HorizonUnit);
            Vector4 biome=TerrainVersion>=2?Sketch.BiomeWeights(at):Vector4.zero;
            Color soil=TerrainVersion>=2?Sketch.ReliefSoil(at,h,biome):SoilColors[BiomeIndex(at.x,at.y)];
            if(!IsSketch || h>SketchRegion.WaterLevel+.3f)
                soil=Color.Lerp(soil,MeadowEarth,.50f*MeadowClimate(at.x,at.y,h,biome));
            if(IsSketch)soil=SketchTint(at,soil);
            return vistaDyes[key]=soil;
        }
        void UploadPanorama(Mesh mesh)
        {
            mesh.Clear();
            if(horizonVertices.Count==0)return;
            mesh.SetVertices(horizonVertices);
            mesh.SetColors(horizonColors);
            mesh.SetTriangles(horizonIndices,0);
            mesh.RecalculateNormals();
        }

        void UpdateDistantRelief(Vector2Int cell)
        {
            int mask=0;
            for(int z=-2;z<=2;z++)for(int x=-2;x<=2;x++)
                if(chunks.ContainsKey(cell+new Vector2Int(x,z)))mask|=1<<((z+2)*5+x+2);
            if(cell==vistaCell && mask==vistaNearCount)return;
            if(vistaMesh==null)
            {
                vistaMesh=Panorama("Дальний рельеф",true);
                apronMesh=Panorama("Переход к ближнему рельефу",true);
            }
            int cx=cell.x*8+4,cz=cell.y*8+4;
            if(cell!=vistaCell)
            {
                if(vistaHeights.Count>88000)vistaHeights.Clear();
                if(vistaDyes.Count>32000)vistaDyes.Clear();
                ClearPanorama();
                int left=cx-20,bottom=cz-20,right=cx+20,top=cz+20;
                for(int step=1;step<=16;step*=2)
                {
                    int snap=2*step, half=step==1?26:16;
                    int x0=Mathf.RoundToInt(cx/(float)snap)*snap-half*step;
                    int z0=Mathf.RoundToInt(cz/(float)snap)*snap-half*step;
                    int x1=x0+2*half*step,z1=z0+2*half*step;
                    QuadGrid(x0,z0,x1,z1,step,left,bottom,right,top,true);
                    left=x0;bottom=z0;right=x1;top=z1;
                }
                UploadPanorama(vistaMesh);
                // Keep the outside rings until the shared 96 m grid edge moves.
                // The widest ring extends past the flight camera in all directions.
                var corner=new Vector2Int(left,bottom);
                if(corner!=skylineCorner)
                {
                    if(skylineMesh==null)skylineMesh=Panorama("Горизонт Зоны");
                    ClearPanorama();
                    int last=TerrainVersion>=3?1024:128;
                    for(int step=32;step<=last;step*=2)
                    {
                        int snap=2*step,half=step==last?16:12;
                        int x0=Mathf.RoundToInt(cx/(float)snap)*snap-half*step;
                        int z0=Mathf.RoundToInt(cz/(float)snap)*snap-half*step;
                        int x1=x0+2*half*step,z1=z0+2*half*step;
                        QuadGrid(x0,z0,x1,z1,step,left,bottom,right,top,step!=last);
                        left=x0;bottom=z0;right=x1;top=z1;
                    }
                    UploadPanorama(skylineMesh);
                    skylineCorner=corner;
                }
                vistaCell=cell;
            }
            // Only refresh the holes in the 5x5 streaming area as nearby tiles arrive.
            ClearPanorama();
            for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++)
            {
                if((mask&(1<<((dz+2)*5+dx+2)))!=0)
                {
                    var key=cell+new Vector2Int(dx,dz);
                    var rim=chunks[key].Rim;
                    if(!chunks.ContainsKey(key+Vector2Int.left))JoinRim(key,rim,0);
                    if(!chunks.ContainsKey(key+Vector2Int.right))JoinRim(key,rim,1);
                    if(!chunks.ContainsKey(key+Vector2Int.down))JoinRim(key,rim,2);
                    if(!chunks.ContainsKey(key+Vector2Int.up))JoinRim(key,rim,3);
                    continue;
                }
                int x=(cell.x+dx)*8,z=(cell.y+dz)*8;
                QuadGrid(x,z,x+8,z+8,1,0,0,0,0,false);
            }
            UploadPanorama(apronMesh);
            vistaNearCount=mask;
        }

        // Store only the four edges after the fine ground samples are released.
        static float[] KeepRim(Vector3[] ground)
        {
            const int n=Grid+1;
            var rim=new float[4*n];
            for(int i=0;i<n;i++)
            {
                rim[i]=ground[i*n].y;
                rim[n+i]=ground[i*n+Grid].y;
                rim[2*n+i]=ground[i].y;
                rim[3*n+i]=ground[Grid*n+i].y;
            }
            return rim;
        }

        // Close the vertical gap between the 1.5 m playable terrain and its 6 m
        // neighbour. No skirts extending below the map, including at a water edge.
        void JoinRim(Vector2Int key,float[] rim,int side)
        {
            int x=key.x*8+(side==1?8:0),z=key.y*8+(side==3?8:0);
            int dx=side<2?0:1,dz=1-dx;
            float a=PanoramaPoint(x,z).x,b=a;
            for(int i=0;i<=Grid;i++)
            {
                if(i%4==0 && i<Grid)
                {
                    a=b;
                    int next=i/4+1;
                    b=PanoramaPoint(x+dx*next,z+dz*next).x;
                }
                float high=rim[side*(Grid+1)+i],low=i==Grid?b:Mathf.Lerp(a,b,(i%4)*.25f);
                var p=new Vector3(x*HorizonUnit+dx*i*1.5f,high,z*HorizonUnit+dz*i*1.5f);
                int k=horizonVertices.Count;
                horizonVertices.Add(p);p.y=low;horizonVertices.Add(p);
                Color32 shade=IsSketch && low<SketchRegion.WaterLevel?new Color32(38,68,81,255):
                    GroundDye(x+dx*(i/4),z+dz*(i/4),i==Grid?b:a);
                shade.a=(byte)(IsSketch && low<SketchRegion.WaterLevel?0:255);
                horizonColors.Add(shade);horizonColors.Add(shade);
                if(i==0)continue;
                horizonIndices.Add(k-2);horizonIndices.Add(k-1);horizonIndices.Add(k);
                horizonIndices.Add(k);horizonIndices.Add(k-1);horizonIndices.Add(k+1);
            }
        }

        void QuadGrid(int x0,int z0,int x1,int z1,int step,int left,int bottom,int right,int top,bool stitch)
        {
            int start=horizonVertices.Count,width=(x1-x0)/step+1;
            for(int z=z0;z<=z1;z+=step)
            for(int x=x0;x<=x1;x+=step)
            {
                if(x>left && x<right && z>bottom && z<top)
                {
                    horizonVertices.Add(new Vector3(x*HorizonUnit,0,z*HorizonUnit));
                    horizonColors.Add(default);
                    continue;
                }
                var v=PanoramaPoint(x,z);
                if(stitch)
                {
                    if((x==x0 || x==x1) && (z&step)!=0)
                        v=(PanoramaPoint(x,z-step)+PanoramaPoint(x,z+step))*.5f;
                    if((z==z0 || z==z1) && (x&step)!=0)
                        v=(PanoramaPoint(x-step,z)+PanoramaPoint(x+step,z))*.5f;
                }
                var p=new Vector3(x*HorizonUnit,v.x,z*HorizonUnit);
                float moss=Noise(p.x,p.z,.0081f,132);
                var tint=Color.Lerp(new Color(.41f,.447f,.231f),new Color(.179f,.296f,.188f),
                    .21f*moss+.73f*v.y+.22f*Mathf.Max(0,v.z));
                tint=Color.Lerp(tint,new Color(.416f,.428f,.432f),Mathf.InverseLerp(46,189,v.x));
                tint=Color.Lerp(tint,new Color(.745f,.775f,.809f),Mathf.InverseLerp(308,590,v.x));
                tint*=.78f+.37f*moss;
                float cover=Mathf.SmoothStep(0,1,(v.y+.34f*moss-.18f)*1.6f);
                tint=Color.Lerp(tint,new Color(.113f,.23f,.16f),cover*.65f);
                // Continue the biome pigments, roads and scree across the seam.
                // Keep the outside of ring 2 compatible with the cheaper ring 4.
                if(step<=2)
                {
                    float k=step==1?0:Mathf.SmoothStep(0,1,(Mathf.Max(Mathf.Abs(x-(x0+x1)/2),Mathf.Abs(z-(z0+z1)/2))-26)/6f);
                    tint=Color.Lerp(GroundDye(x,z,v.x),tint,k);
                }
                else if(IsSketch && step<=4 && v.z==0)
                {
                    Sketch.Sample(new Vector2(p.x,p.z),out _,out var road,out var rail);
                    if(road>-.8f || rail>-1.6f)tint=road>rail?new Color(.43f,.384f,.309f):new Color(.28f,.267f,.248f);
                }
                if(step>=2 && step<=16 && UrbanStyleVersion>=3 && Sketch.Island!=null && Sketch.Island.Districts)
                    tint=Sketch.Island.UrbanGround(new Vector2(p.x,p.z),tint);
                tint.a=1;
                // A stitched shore vertex can interpolate the negative water sentinel
                // with a high dry summit. Preserve the ground dye above the waterline.
                if(v.z<0 && v.x<SketchRegion.WaterLevel+.08f)tint.a=0;
                horizonVertices.Add(p);
                horizonColors.Add(tint);
                if(x==x0 || z==z0 || (x>left && x<=right && z>bottom && z<=top))continue;
                int d=horizonVertices.Count-1,c=d-1,b=d-width,a=b-1;
                horizonIndices.Add(a);horizonIndices.Add(c);horizonIndices.Add(b);
                horizonIndices.Add(b);horizonIndices.Add(c);horizonIndices.Add(d);
            }
            // Broadleaf and spruce silhouettes share the terrain draw. Position on a real
            // triangle so each trunk stays rooted even where the terrain is very steep.
            if(step>64 || TerrainVersion>=2)return;
            for(int z=z0;z<z1;z+=step)
            for(int x=x0;x<x1;x+=step)
            {
                if(x>=left && x<right && z>=bottom && z<top) continue;
                var field=PanoramaPoint(x,z);
                if(field.z<=0)continue;
                uint bits=WorldLayout.Hash(seed,x,z,1128);
                if((bits&1023)>1023*field.z*(step<=2?1.09f:1.55f)) continue;
                int a=start+((z-z0)/step)*width+(x-x0)/step;
                var p=horizonVertices[a];
                var ax=horizonVertices[a+1]-p;
                var az=horizonVertices[a+width]-p;
                int copies=step==1?1:step>16?3:field.y>.28f?7:step>=4?5:3;
                for(int j=0;j<copies;j++)
                {
                    bits=unchecked(bits*1664525u+1013904223u);
                    float u=(bits&255)/295f,v=((bits>>8)&255)/295f;
                    if(u+v>1){u=1-u;v=1-v;}
                    var foot=p+ax*u+az*v;
                    if(IsSketch && foot.y<SketchRegion.WaterLevel+1.5f) continue;
                    float h=5.1f+((bits>>16)&255)*.026f+field.y*2;
                    float w=(1.64f+step*.31f)*(h/8);
                    float mix=(bits>>24)/255f;
                    bool broad=mix>.56f+field.y*.34f;
                    if(broad)w*=1.24f;
                    if(step>=16)h*=1+step*.011f;
                    var crown=foot+Vector3.up*h;
                    var col=mix<.14f?new Color(.49f,.284f,.096f):broad?new Color(.284f,.372f,.156f):new Color(.137f,.263f,.201f);
                    int id=horizonVertices.Count;
                    if(step<=4)
                    {
                        // Compact trunk, shaded underside and a wind-leaning crown
                        // replace the old triangles with their bases at ground level.
                        var center=foot+Vector3.up*h*(broad?.66f:.38f);
                        var lean=new Vector3((mix-.5f)*w*.67f,0,w*.15f);
                        horizonVertices.Add(foot-Vector3.up*.29f);
                        horizonVertices.Add(center+new Vector3(-w,0,-.52f*w));
                        horizonVertices.Add(center+new Vector3(w*.94f,.03f*h,-.75f*w));
                        horizonVertices.Add(center+new Vector3(w*.28f,-.08f*h,w));
                        horizonVertices.Add(crown+lean);
                        horizonVertices.Add(center-Vector3.up*h*.15f);
                        var shadeLeaf=(Color32)(col*.77f);
                        horizonColors.Add(new Color32(69,51,39,255));
                        horizonColors.Add(shadeLeaf);horizonColors.Add(col);horizonColors.Add(shadeLeaf);
                        horizonColors.Add(col*1.49f);horizonColors.Add(col*.48f);
                        for(int k=0;k<3;k++)
                        {
                            int m=id+1+k,n=id+1+(k+1)%3;
                            horizonIndices.Add(m);horizonIndices.Add(id+4);horizonIndices.Add(n);
                            horizonIndices.Add(n);horizonIndices.Add(id+5);horizonIndices.Add(m);
                        }
                        horizonVertices.Add(foot+new Vector3(.35f,-.29f,.31f));
                        horizonColors.Add(new Color32(66,51,35,255));
                        horizonIndices.Add(id);horizonIndices.Add(id+6);horizonIndices.Add(id+5);
                        continue;
                    }
                    horizonVertices.Add(foot-new Vector3(w,.36f,w*.46f));
                    horizonVertices.Add(foot+new Vector3(w,-.36f,-w));
                    horizonVertices.Add(foot+new Vector3(w*.42f,-.36f,w));
                    horizonVertices.Add(crown);
                    Color32 shade=col*.76f;
                    horizonColors.Add(shade);horizonColors.Add(shade);horizonColors.Add(shade);
                    horizonColors.Add(col*1.46f);
                    for(int k=0;k<3;k++)
                    {
                        horizonIndices.Add(id+k);
                        horizonIndices.Add(id+(k+1)%3);
                        horizonIndices.Add(id+3);
                    }
                }
            }
        }
    }
}
