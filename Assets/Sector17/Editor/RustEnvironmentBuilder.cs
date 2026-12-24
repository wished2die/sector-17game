using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.AI;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Sector17.EditorTools
{
    /// <summary>Deterministic art-range construction from actual licensed model/texture files. No primitives
    /// replace imported objects and no flat generated texture replaces a photographed PBR material.</summary>
    public static class RustEnvironmentBuilder
    {
        public const string ScenePath = "Assets/Scenes/RustEnvironmentQA.unity";
        const string ManifestPath = "Assets/Models/Environment/RustEnvironmentManifest.json";
        const string Generated = "Assets/Sector17/RustEnvironment048/Generated";
        const string Textures = "Assets/Textures/Environment";
        const string PickupPath = "Assets/Resources/Sector17/RustCar.prefab";
        const int Seed = 481731, HeightResolution = 1025, SplatResolution = 1024;
        const float MapSize = 300f, Elevation = 32f, CarZ = 175f;
        const float RoadHalf = 2.85f, Shoulder = 5.6f;
        static readonly string[] Surfaces={"forrest_ground_03","muddy_tracks","mossy_rock"};
        static readonly string[] RequiredModels={"scots_pine","norway_spruce","dead_tree_trunk","rock_moss_set_01",
            "barrel_03","old_military_crate","concrete_road_barrier","metal_jerrycan","stone_fire_pit","corrugated_sheet_barricade_fence"};

        [Serializable] sealed class Manifest { public ModelRecord[] models; }
        [Serializable] sealed class ModelRecord {
            public string id,path; public string[] lodPaths,variantPaths; public MaterialRecord[] materials; public float[] dimensions;
        }
        [Serializable] sealed class MaterialRecord {
            public string slot,albedo,normal,roughness,ao,mask,opacity;
            public bool alphaCutout,normalDX,doubleSided; public float[] color; public float smoothness=.5f,metallic,cutoff=.5f;
        }
        struct Puddle {
            public Vector2 center,right,forward; public float rx,rz,level,phase;
            public float Distance(Vector2 p) {
                var d=p-center; float x=Vector2.Dot(d,right)/rx,z=Vector2.Dot(d,forward)/rz; return Mathf.Sqrt(x*x+z*z);
            }
            public Vector2 At(float angle,float radius) {
                float ripple=1+.09f*Mathf.Sin(3*angle+phase)+.055f*Mathf.Sin(7*angle-phase);
                return center + right*(Mathf.Cos(angle)*rx*radius*ripple) + forward*(Mathf.Sin(angle)*rz*radius*ripple);
            }
        }
        sealed class BuildContext
        {
            public Scene Scene;
            public readonly Dictionary<string,GameObject[]> Prefabs=new Dictionary<string,GameObject[]>();
            public readonly Dictionary<string,Material> Mats=new Dictionary<string,Material>();
            public readonly List<Puddle> Puddles=new List<Puddle>();
            public readonly List<Vector2> Trees=new List<Vector2>();
            public readonly System.Random Rand=new System.Random(Seed);
            public Vector2 Car,Camp;
            public float CampHeight;
            public Terrain Land;
        }

        [MenuItem("Tools/Sector 17/Rust Environment/Build 300 m HDRP range")]
        public static void BuildRange()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode before generating the range.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var manifest=LoadManifest();
            EnsureFolder(Generated);EnsureFolder(Generated+"/Materials");EnsureFolder(Generated+"/Prefabs");
            EnsureFolder(Generated+"/Terrain");EnsureFolder(Generated+"/Maps");
            var previous=SceneManager.GetActiveScene();
            // Never replace an open dirty user scene. A generated prior range can be rebuilt from
            // this menu only after it has been closed/saved by the operator.
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).path==ScenePath)
                throw new InvalidOperationException("Close the existing RustEnvironmentQA scene before rebuilding it.");
            var c=new BuildContext{Scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive)};
            bool keep=false;
            try
            {
                SceneManager.SetActiveScene(c.Scene);
                c.Car=new Vector2(RoadX(CarZ),CarZ);
                Vector2 f=Forward(CarZ),r=Right(f);
                c.Camp=c.Car + r*22f + f*11.87f; // Horizontal separation of exactly 25 m.
                c.CampHeight=RoadY(CarZ)+.16f;
                MakePuddlePlan(c);
                var terrainRoot=Root(c,"rt_Terrain_300m");
                c.Land=BuildTerrain(c,terrainRoot.transform);
                BuildPuddles(c,terrainRoot.transform);
                foreach(var model in manifest.models)BuildModelPrefabs(c,model);
                var forest=Root(c,"rt_Forest_Real_Pines_And_Spruce");
                var roadside=Root(c,"rt_Roadside_Rocks_And_Logs");
                var camp=Root(c,"rt_Rust_Roadside_Camp");
                camp.transform.position=Ground(c,c.Camp);
                ScatterForest(c,forest.transform);
                ScatterRoadside(c,roadside.transform);
                BuildCamp(c,camp.transform);
                var navMesh=BakeNavigation(c,terrainRoot.transform,forest.transform,roadside.transform,camp.transform,out int navAgent,out Vector3 navFrom,out Vector3 navTo);

                var support=Root(c,"Range | isolated controls and production night lighting");
                var car=CreatePickup(c,support.transform);
                var camera=CreateCamera(c,car.transform);
                var sun=Root(c,"Range solar directional");var sunLight=sun.AddComponent<Light>();sunLight.type=LightType.Directional;sunLight.enabled=false;
                var fireObj=Root(c,"Campfire | physical #FF7824");
                fireObj.transform.SetParent(camp.transform,false);fireObj.transform.localPosition=new Vector3(0,.66f,0);
                var fire=fireObj.AddComponent<Light>();fire.type=LightType.Point;fire.useColorTemperature=false;fire.color=new Color32(255,120,36,255);
                fire.lightUnit=LightUnit.Lumen;fire.intensity=1000f;fire.range=12f;fire.shadows=LightShadows.Soft;
                var fireHd=fire.GetComponent<HDAdditionalLightData>();if(!fireHd)fireHd=fireObj.AddComponent<HDAdditionalLightData>();
                fireHd.shapeRadius=.09f;fireHd.volumetricDimmer=.8f;fireHd.includeForRayTracing=true;
                fireHd.useScreenSpaceShadows=true;fireHd.useRayTracedShadows=true;fireHd.filterTracedShadow=true;fireHd.numRayTracingSamples=4;
                var preview=BuildEditorPreview(c);
                var flameSprite=BuildFlamePhoto(c,camp.transform,camera.transform);
                var range=support.AddComponent<RustEnvironmentRange>();
                range.SetSceneReferences(c.Land,car,camera,sunLight,fire,camp.transform,forest.transform,roadside.transform,flameSprite,preview,Seed);
                range.SetNavigation(navMesh,navAgent,navFrom,navTo);
                EditorSceneManager.MarkSceneDirty(c.Scene);
                if(!EditorSceneManager.SaveScene(c.Scene,ScenePath))throw new IOException("Could not save generated RustEnvironmentQA.unity.");
                AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                RegisterScene();
                var sceneView=SceneView.lastActiveSceneView;
                if(sceneView){sceneView.orthographic=false;sceneView.sceneLighting=true;sceneView.sceneViewState.showFog=true;
                    sceneView.sceneViewState.showSkybox=true;sceneView.sceneViewState.showImageEffects=true;
                    sceneView.drawGizmos=false;sceneView.AlignViewToObject(camera.transform);sceneView.Repaint();}
                Selection.activeGameObject=support;
                keep=true;
                Debug.Log($"RUST_ENVIRONMENT_BUILD: scene={ScenePath}, TerrainData={Generated}/Terrain/RustTerrain300.asset, "+
                    $"trees={forest.GetComponentsInChildren<LODGroup>().Length}, roadside colliders={roadside.GetComponentsInChildren<MeshCollider>().Length}, "+
                    $"puddles={c.Puddles.Count}, camp distance={Vector2.Distance(c.Camp,c.Car):F2}m, seed={Seed}");
            }
            finally
            {
                if(!keep && c.Scene.IsValid() && c.Scene.isLoaded)EditorSceneManager.CloseScene(c.Scene,true);
                if(!keep && previous.IsValid() && previous.isLoaded)SceneManager.SetActiveScene(previous);
            }
        }

        static Manifest LoadManifest()
        {
            if(!File.Exists(ManifestPath))throw new FileNotFoundException("Missing licensed environment asset manifest.",ManifestPath);
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            if(manifest==null||manifest.models==null)throw new InvalidDataException("Invalid environment asset manifest.");
            foreach(var id in RequiredModels)if(!manifest.models.Any(x=>x!=null&&x.id==id))
                throw new InvalidDataException("Missing required real model: "+id);
            foreach(var m in manifest.models)
            {
                if(m==null||string.IsNullOrEmpty(m.id)||string.IsNullOrEmpty(m.path)||m.materials==null||m.materials.Length==0)
                    throw new InvalidDataException("Incomplete real model entry.");
                if(!AssetDatabase.LoadAssetAtPath<GameObject>(m.path))throw new MissingReferenceException(m.path);
            }
            return manifest;
        }

        static void RegisterScene()
        {
            var list=EditorBuildSettings.scenes.ToList();
            int index=list.FindIndex(i=>i.path==ScenePath);
            if(index<0)list.Add(new EditorBuildSettingsScene(ScenePath,true));
            else list[index]=new EditorBuildSettingsScene(ScenePath,true);
            // Preserve Expedition as index 0 and all other scene entries in their original order.
            EditorBuildSettings.scenes=list.ToArray();
        }

        static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            string parent=Path.GetDirectoryName(path).Replace('\\','/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }

        static GameObject Root(BuildContext c,string name)
        { var o=new GameObject(name);SceneManager.MoveGameObjectToScene(o,c.Scene);return o; }

        static float RoadX(float z)=>150f+24f*Mathf.Sin((z-150f)/38f)+11f*Mathf.Sin((z-210f)/21f)+6f*Mathf.Sin((z-165f)/12f);
        static float RoadSlope(float z)=>24f/38f*Mathf.Cos((z-150f)/38f)+11f/21f*Mathf.Cos((z-210f)/21f)+.5f*Mathf.Cos((z-165f)/12f);
        // Travelling south on the road, facing the 20° production moon at the starting bend.
        static Vector2 Forward(float z)=>new Vector2(-RoadSlope(z),-1f).normalized;
        static Vector2 Right(Vector2 f)=>new Vector2(f.y,-f.x);
        static float RoadDistance(Vector2 p)=>(p.x-RoadX(p.y))/Mathf.Sqrt(1f+RoadSlope(p.y)*RoadSlope(p.y));
        static float RoadY(float z)=>9f+.65f*Mathf.Sin(z*.032f)+.29f*Mathf.Sin(z*.080f+.7f);
        static float Smooth(float a,float b,float x)=>Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a,b,x));
        static float Noise(float x,float z,float scale)=>Mathf.PerlinNoise(x*scale+Seed*.00127f,z*scale+Seed*.00231f);
        static float Rand(BuildContext c,float a,float b)=>Mathf.Lerp(a,b,(float)c.Rand.NextDouble());
        static Vector2 OnRoad(float z,float side)
        { var p=new Vector2(RoadX(z),z);return p+Right(Forward(z))*side; }

        static float BaseHeight(BuildContext c,Vector2 p)
        {
            float x=p.x,z=p.y,d=RoadDistance(p),dist=Mathf.Abs(d);
            float natural=9.6f+5.25f*(Noise(x,z,.016f)-.5f)+2.05f*(Noise(x,z,.043f)-.5f)+.7f*(Noise(x,z,.115f)-.5f);
            float flank=Smooth(RoadHalf,Shoulder+2f,dist);
            float tracks=Mathf.Exp(-Mathf.Pow((dist-1.04f)/.38f,2));
            float road=RoadY(z)-.072f*tracks + .048f*(Noise(x,z,.70f)-.5f) + .11f*(Noise(x,z,.17f)-.5f);
            float h=Mathf.Lerp(road,natural,flank);
            float campDist=Vector2.Distance(c.Camp,p);
            h=Mathf.Lerp(c.CampHeight+.12f*(Noise(x,z,.17f)-.5f),h,Smooth(7.5f,13.4f,campDist));
            return h;
        }

        static float HeightAt(BuildContext c,Vector2 p)
        {
            float h=BaseHeight(c,p);
            foreach(var puddle in c.Puddles)
            {
                if((p-puddle.center).sqrMagnitude>puddle.rz*puddle.rz*2.7f)continue;
                float d=puddle.Distance(p);
                if(d>1.31f)continue;
                float basin=puddle.level-.028f-.10f*Mathf.Clamp01(1f-d*d);
                h=Mathf.Lerp(h,Mathf.Min(h,basin),1f-Smooth(.92f,1.31f,d));
            }
            return h;
        }

        static Vector3 Ground(BuildContext c,Vector2 p)=>new Vector3(p.x,c.Land.SampleHeight(new Vector3(p.x,0f,p.y))+c.Land.transform.position.y,p.y);

        static void MakePuddlePlan(BuildContext c)
        {
            void Add(float z,float side,float rx,float rz){
                var center=OnRoad(z,side);var f=Forward(z);
                float y=BaseHeight(c,center)-.045f;
                c.Puddles.Add(new Puddle{center=center,right=Right(f),forward=f,rx=rx,rz=rz,level=y,phase=Rand(c,0,6.28f)});
            }
            Add(168.2f,.81f,.82f,2.4f);Add(158.5f,-.89f,.91f,2.95f);
            Add(149.0f,.26f,1.51f,3.8f);Add(137.0f,-1.04f,.78f,2.0f);
            for(float z=15;z<288;z+=Rand(c,14f,22f))
            {
                if(z>131&&z<186)continue;
                Add(z,Rand(c,-1.1f,1.1f),Rand(c,.64f,1.04f),Rand(c,1.5f,2.9f));
            }
        }

        static Texture2D TextureAt(string path,bool normal=false,bool linear=false,bool flipDX=false)
        {
            if(string.IsNullOrWhiteSpace(path))return null;
            var imp=AssetImporter.GetAtPath(path) as TextureImporter;
            if(imp==null)throw new MissingReferenceException("Real texture not imported: "+path);
            var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            bool srgb=!normal&&!linear;
            if(imp.textureType!=type||imp.sRGBTexture!=srgb||(normal&&imp.flipGreenChannel!=flipDX)||!imp.mipmapEnabled)
            {
                imp.textureType=type;imp.sRGBTexture=srgb;if(normal)imp.flipGreenChannel=flipDX;
                imp.mipmapEnabled=true;imp.anisoLevel=8;imp.SaveAndReimport();
            }
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!tex||tex.width<16||tex.height<16)throw new InvalidDataException("Invalid real texture: "+path);
            return tex;
        }

        static TerrainLayer Layer(int index)
        {
            string id=Surfaces[index],path=Textures+"/"+id+"/"+id;
            string asset=Generated+"/Terrain/"+id+".terrainlayer";
            var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(asset);
            if(!layer){layer=new TerrainLayer{name=id};AssetDatabase.CreateAsset(layer,asset);}
            layer.diffuseTexture=TextureAt(path+"_albedo_2k.jpg");
            layer.normalMapTexture=TextureAt(path+"_normal_dx_2k.jpg",true,true,true);
            layer.maskMapTexture=TextureAt(path+"_mask_hdrp_2k.png",false,true);
            layer.tileSize=Vector2.one*(index==1?4f:index==0?4.5f:3.1f);
            layer.normalScale=index==1?.72f:1f;layer.metallic=0;layer.diffuseRemapMax=index==1?Vector4.one:index==0?new Vector4(.73f,.80f,.63f,1):new Vector4(.76f,.81f,.71f,1);
            layer.smoothness=index==1?.65f:.25f;
            // Keep the real image's roughness variation; only the compacted wet road remaps it upwards.
            layer.maskMapRemapMin=new Vector4(0,0,0,index==1?.43f:0f);
            layer.maskMapRemapMax=new Vector4(1,1,1,index==1?.89f:.56f);
            EditorUtility.SetDirty(layer);return layer;
        }

        static Terrain BuildTerrain(BuildContext c,Transform root)
        {
            string path=Generated+"/Terrain/RustTerrain300.asset";
            var td=AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if(!td){td=new TerrainData{name="Rust terrain 300x300 metres"};AssetDatabase.CreateAsset(td,path);}
            td.heightmapResolution=HeightResolution;td.size=new Vector3(MapSize,Elevation,MapSize);
            float[,] heights=new float[HeightResolution,HeightResolution];
            float spacing=MapSize/(HeightResolution-1);
            for(int z=0;z<HeightResolution;z++)for(int x=0;x<HeightResolution;x++)
                heights[z,x]=Mathf.Clamp01(HeightAt(c,new Vector2(x*spacing,z*spacing))/Elevation);
            td.SetHeights(0,0,heights);
            td.terrainLayers=new[]{Layer(0),Layer(1),Layer(2)};
            td.alphamapResolution=SplatResolution;td.baseMapResolution=1024;
            float[,,] splat=new float[SplatResolution,SplatResolution,3];
            for(int z=0;z<SplatResolution;z++)for(int x=0;x<SplatResolution;x++)
            {
                Vector2 p=new Vector2((x+.5f)*MapSize/SplatResolution,(z+.5f)*MapSize/SplatResolution);
                float d=Mathf.Abs(RoadDistance(p)),distCamp=Vector2.Distance(c.Camp,p);
                float road=Mathf.Max(1f-Smooth(RoadHalf-.38f,Shoulder,d),.83f*(1-Smooth(6.6f,12.0f,distCamp)));
                float mottle=Noise(p.x,p.y,.17f);
                float stone=Mathf.Lerp(.04f,.30f,Smooth(.45f,.79f,mottle))*(1f-road)+ .13f*road*Smooth(.33f,.78f,mottle);
                float mud=road*(1f-stone);
                splat[z,x,0]=1f-stone-mud;splat[z,x,1]=mud;splat[z,x,2]=stone;
            }
            td.SetAlphamaps(0,0,splat);
            EditorUtility.SetDirty(td);
            var go=Terrain.CreateTerrainGameObject(td);SceneManager.MoveGameObjectToScene(go,c.Scene);
            go.name="Genuine 300m HDRP TerrainLit";go.transform.SetParent(root,false);go.transform.position=Vector3.zero;
            var terrain=go.GetComponent<Terrain>();
            var shader=Shader.Find("HDRP/TerrainLit");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("HDRP TerrainLit is unavailable.");
            string matPath=Generated+"/Materials/RangeTerrain.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,matPath);}
            else mat.shader=shader;
            terrain.materialTemplate=mat;terrain.drawInstanced=true;terrain.heightmapPixelError=3f;
            terrain.basemapDistance=220f;terrain.detailObjectDistance=0f;
            go.GetComponent<TerrainCollider>().terrainData=td;
            return terrain;
        }

        static Material PuddleMaterial()
        {
            string path=Generated+"/Materials/WetPuddleDielectric.mat";
            var shader=Shader.Find("HDRP/Lit");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("HDRP Lit unavailable.");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}else mat.shader=shader;
            string source=Textures+"/muddy_tracks/muddy_tracks";
            mat.SetTexture("_BaseColorMap",TextureAt(source+"_albedo_2k.jpg"));
            mat.SetTexture("_NormalMap",TextureAt(source+"_normal_dx_2k.jpg",true,true,true));
            mat.SetTexture("_MaskMap",TextureAt(source+"_mask_hdrp_2k.png",false,true));
            mat.SetColor("_BaseColor",new Color(.31f,.35f,.34f,1f));
            mat.SetFloat("_Metallic",0f);mat.SetFloat("_MetallicRemapMin",0f);mat.SetFloat("_MetallicRemapMax",0f);
            mat.SetFloat("_Smoothness",.97f);mat.SetFloat("_SmoothnessRemapMin",.86f);mat.SetFloat("_SmoothnessRemapMax",.99f);
            mat.SetFloat("_NormalScale",.06f);mat.SetFloat("_SurfaceType",0f);
            // Opaque physically reflective thin water over real dark mud. Native HDRP reflections
            // see it directly; no custom screen overlay or baked reflection picture is used.
            HDMaterial.ValidateMaterial(mat);EditorUtility.SetDirty(mat);return mat;
        }

        static Mesh SaveMesh(Mesh mesh,string path)
        {
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!existing){AssetDatabase.CreateAsset(mesh,path);return mesh;}
            EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(existing);return existing;
        }

        static void BuildPuddles(BuildContext c,Transform root)
        {
            // Actual shallow, irregular basins in TerrainData with textured reflective top surfaces.
            // One static mesh asset, no primitive planes/cubes and no colliders over the wet road.
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            const int segments=36;
            foreach(var p in c.Puddles){
                int first=vertices.Count;
                vertices.Add(new Vector3(p.center.x,p.level,p.center.y));uv.Add(p.center/3.5f);
                for(int j=0;j<segments;j++){
                    var point=p.At(j*2*Mathf.PI/segments,.86f);
                    vertices.Add(new Vector3(point.x,p.level,point.y));uv.Add(point/3.5f);
                }
                for(int j=0;j<segments;j++){triangles.Add(first);triangles.Add(first+1+(j+1)%segments);triangles.Add(first+1+j);}
            }
            var mesh=new Mesh{name="Irregular puddle surfaces over carved real terrain"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            var asset=SaveMesh(mesh,Generated+"/Terrain/RoadPuddles.asset");
            var o=Root(c,"Wet road | HDRP reflective puddles");o.transform.SetParent(root,false);
            o.AddComponent<MeshFilter>().sharedMesh=asset;
            var renderer=o.AddComponent<MeshRenderer>();renderer.sharedMaterial=PuddleMaterial();
            renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Static;renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        static string SafeName(string value)
        {
            foreach(var ch in Path.GetInvalidFileNameChars())value=value.Replace(ch,'_');
            return value.Replace(' ','_');
        }

        static Material ModelMaterial(BuildContext c,ModelRecord model,MaterialRecord spec)
        {
            string key=model.id+"/"+spec.slot;
            if(c.Mats.TryGetValue(key,out var existing)&&existing)return existing;
            if(string.IsNullOrEmpty(spec.albedo)||string.IsNullOrEmpty(spec.normal))
                throw new InvalidDataException("A real albedo and normal are required for "+key);
            var shader=Shader.Find("HDRP/Lit");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("HDRP Lit unavailable for real materials.");
            string path=Generated+"/Materials/"+SafeName(model.id+"_"+spec.slot)+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}else mat.shader=shader;
            var albedo=TextureAt(spec.albedo);
            if(spec.alphaCutout)
            {
                var imp=AssetImporter.GetAtPath(spec.albedo) as TextureImporter;
                float cutoff=spec.cutoff>0f?spec.cutoff:.5f;
                if(imp.alphaSource!=TextureImporterAlphaSource.FromInput || !imp.alphaIsTransparency ||
                    !imp.mipMapsPreserveCoverage || !Mathf.Approximately(imp.alphaTestReferenceValue,cutoff))
                {
                    imp.alphaSource=TextureImporterAlphaSource.FromInput;imp.alphaIsTransparency=true;
                    imp.mipMapsPreserveCoverage=true;imp.alphaTestReferenceValue=cutoff;imp.SaveAndReimport();
                    albedo=AssetDatabase.LoadAssetAtPath<Texture2D>(spec.albedo);
                }
            }
            mat.SetTexture("_BaseColorMap",albedo);
            mat.SetTexture("_NormalMap",TextureAt(spec.normal,true,true,spec.normalDX||spec.normal.IndexOf("_dx",StringComparison.OrdinalIgnoreCase)>=0));
            mat.SetFloat("_NormalScale",1f);
            if(!string.IsNullOrEmpty(spec.mask))mat.SetTexture("_MaskMap",TextureAt(spec.mask,false,true));
            else mat.SetTexture("_MaskMap",null); // Original tree material's imported scalar roughness, not a fake texture.
            Color color=spec.color!=null&&spec.color.Length>=3?new Color(spec.color[0],spec.color[1],spec.color[2],spec.color.Length>3?spec.color[3]:1f):Color.white;
            mat.SetColor("_BaseColor",color);
            mat.SetFloat("_Metallic",Mathf.Clamp01(spec.metallic));mat.SetFloat("_Smoothness",Mathf.Clamp01(spec.smoothness));
            mat.SetFloat("_SurfaceType",0f);mat.SetFloat("_AlphaCutoffEnable",spec.alphaCutout?1f:0f);
            mat.SetFloat("_AlphaCutoff",spec.cutoff>0f?spec.cutoff:.5f);
            mat.SetFloat("_AlphaCutoffShadow",spec.cutoff>0f?spec.cutoff:.5f);
            mat.SetFloat("_DoubleSidedEnable",spec.doubleSided||spec.alphaCutout?1f:0f);
            mat.SetFloat("_DoubleSidedNormalMode",1f);
            mat.enableInstancing=true;
            HDMaterial.ValidateMaterial(mat);EditorUtility.SetDirty(mat);
            c.Mats[key]=mat;return mat;
        }

        static void AssignModelMaterials(BuildContext c,ModelRecord model,GameObject instance)
        {
            foreach(var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var original=renderer.sharedMaterials;
                if(original.Length==0)throw new InvalidDataException("A real model has no FBX material slots: "+model.id);
                var assigned=new Material[original.Length];
                for(int j=0;j<original.Length;j++)
                {
                    string slot=original[j]?original[j].name:"";
                    var spec=Array.Find(model.materials,x=>string.Equals(x.slot,slot,StringComparison.OrdinalIgnoreCase));
                    if(spec==null&&model.materials.Length==1)spec=model.materials[0]; // Unity may rename the sole verified FBX slot.
                    if(spec==null)throw new InvalidDataException($"Unmapped PBR material slot '{slot}' in {model.id} / {renderer.name}.");
                    assigned[j]=ModelMaterial(c,model,spec);
                }
                renderer.sharedMaterials=assigned;
                renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Static;
                renderer.shadowCastingMode=ShadowCastingMode.On;
                renderer.receiveShadows=true;
            }
        }

        static GameObject ImportModelInstance(BuildContext c,ModelRecord model,string path,Transform parent)
        {
            var importer=AssetImporter.GetAtPath(path) as ModelImporter;
            if(!importer)throw new InvalidDataException("Expected real FBX importer "+path);
            // Bake the FBX coordinate system into geometry instead of erasing the -90 degree conversion.
            if(!importer.bakeAxisConversion){importer.bakeAxisConversion=true;importer.SaveAndReimport();}
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!asset)throw new MissingReferenceException("Real FBX not imported: "+path);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,c.Scene);
            if(!go)throw new InvalidDataException("Could not instantiate imported model "+path);
            // Unpack only the generated copy; the original imported model remains untouched.
            if(PrefabUtility.IsPartOfPrefabInstance(go))PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            go.transform.SetParent(parent,false); // preserve imported local axis/scale compensation
            AssignModelMaterials(c,model,go);return go;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers=go.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0)throw new InvalidDataException("Imported asset has no real renderers "+go.name);
            var bounds=renderers[0].bounds;
            for(int i=1;i<renderers.Length;i++)bounds.Encapsulate(renderers[i].bounds);
            if(bounds.size.y<.03f||bounds.size.sqrMagnitude<.01f)throw new InvalidDataException("Degenerate imported geometry "+go.name);
            return bounds;
        }

        static bool TreeId(string id)=>id=="scots_pine"||id=="norway_spruce";

        static GameObject BuildOnePrefab(BuildContext c,ModelRecord model,string main,string[] lodPaths,int variant)
        {
            bool tree=TreeId(model.id),rock=model.id=="rock_moss_set_01";
            var wrapper=Root(c,model.id+(variant>=0?"_"+variant.ToString("00"):""));
            try
            {
                var holder=new GameObject("Imported mesh hierarchy");holder.transform.SetParent(wrapper.transform,false);
                var paths=tree?lodPaths:new[]{main};
                if(tree&&(paths==null||paths.Length<3))throw new InvalidDataException("Missing all three authored forest LODs for "+model.id);
                var levels=new GameObject[paths.Length];
                for(int j=0;j<paths.Length;j++)
                {
                    levels[j]=ImportModelInstance(c,model,paths[j],holder.transform);
                    levels[j].name=tree?"Authored LOD "+j:"Actual FBX mesh";
                }
                Bounds b=BoundsOf(levels[0]);
                if(tree&&(b.size.y<1.38f*Mathf.Max(b.size.x,b.size.z)))
                    throw new InvalidDataException("Tree FBX not upright after real Unity import "+model.id+" Unity bounds="+b.size);
                if(main==model.path && model.dimensions!=null&&model.dimensions.Length>=3)
                {
                    Vector3 expected=new Vector3(model.dimensions[0],model.dimensions[1],model.dimensions[2]);
                    if(Mathf.Abs(b.size.x-expected.x)>Mathf.Max(.08f,expected.x*.12f)||
                        Mathf.Abs(b.size.y-expected.y)>Mathf.Max(.08f,expected.y*.12f)||
                        Mathf.Abs(b.size.z-expected.z)>Mathf.Max(.08f,expected.z*.12f))
                        throw new InvalidDataException("Actual Unity FBX dimensions disagree with source "+model.id+" Unity="+b.size+" expected="+expected);
                    Debug.Log("RUST_ENVIRONMENT_FBX_ORIENTATION "+model.id+" actual="+b.size+" expected="+expected+" root="+levels[0].transform.localEulerAngles);
                }
                float uniform=1f;
                // Retain original unit proportions. Tree pivot X/Z is the exported trunk origin;
                // all author LODs receive the exact same scale and normalization.
                if(tree)uniform=(model.id=="scots_pine"?17f:18f)/b.size.y;
                else if(rock)uniform=1.65f/Mathf.Max(b.size.x,b.size.z);
                holder.transform.localScale=Vector3.one*uniform;
                holder.transform.localPosition=new Vector3(tree?0f:-b.center.x*uniform,-b.min.y*uniform,tree?0f:-b.center.z*uniform);
                if(tree)
                {
                    var lod=wrapper.AddComponent<LODGroup>();
                    lod.fadeMode=LODFadeMode.CrossFade;lod.animateCrossFading=true;
                    var entries=new LOD[3];
                    float[] transitions={.32f,.11f,.011f};
                    for(int i=0;i<3;i++)entries[i]=new LOD(transitions[i],levels[i].GetComponentsInChildren<Renderer>(true));
                    lod.SetLODs(entries);lod.RecalculateBounds();
                    float height=b.size.y*uniform;
                    var collider=wrapper.AddComponent<CapsuleCollider>();
                    collider.direction=1;collider.radius=model.id=="scots_pine"?.36f:.43f;
                    collider.height=height*.72f;collider.center=Vector3.up*(collider.height*.5f);
                }
                else
                {
                    // Mesh collision uses the existing real triangles of opaque imported props.
                    // Static non-convex colliders are appropriate for the fixed logs/rocks/camp.
                    foreach(var mf in levels[0].GetComponentsInChildren<MeshFilter>(true))
                    {
                        if(!mf.sharedMesh)continue;
                        var mc=mf.GetComponent<MeshCollider>();if(!mc)mc=mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh=mf.sharedMesh;mc.convex=false;
                    }
                }
                string file=Generated+"/Prefabs/"+SafeName(wrapper.name)+".prefab";
                var prefab=PrefabUtility.SaveAsPrefabAsset(wrapper,file);
                if(!prefab)throw new IOException("Could not save real-world prefab "+file);
                return prefab;
            }
            finally{Object.DestroyImmediate(wrapper);}
        }

        static void BuildModelPrefabs(BuildContext c,ModelRecord model)
        {
            if(TreeId(model.id))c.Prefabs[model.id]=new[]{BuildOnePrefab(c,model,model.path,model.lodPaths,-1)};
            else if(model.id=="rock_moss_set_01"){
                var paths=new[]{model.path}.Concat(model.variantPaths??Array.Empty<string>()).Distinct().ToArray();
                if(paths.Length<6)throw new InvalidDataException("The six natural mossy rock variants are required.");
                c.Prefabs[model.id]=paths.Select((p,i)=>BuildOnePrefab(c,model,p,null,i)).ToArray();
            }
            else c.Prefabs[model.id]=new[]{BuildOnePrefab(c,model,model.path,null,-1)};
        }

        static GameObject Place(BuildContext c,string id,Transform parent,Vector2 p,float yaw,float scale=1f,bool settle=true)
        {
            if(!c.Prefabs.TryGetValue(id,out var variants)||variants.Length==0)throw new InvalidOperationException("Missing real prefab "+id);
            var prefab=variants[c.Rand.Next(variants.Length)];
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,c.Scene);
            go.transform.SetParent(parent,true);
            var ground=Ground(c,p);
            Vector3 normal=c.Land.terrainData.GetInterpolatedNormal(p.x/MapSize,p.y/MapSize);
            Quaternion rotation=Quaternion.Euler(0,yaw,0);
            if(settle&&!TreeId(id))rotation=Quaternion.FromToRotation(Vector3.up,normal)*rotation;
            go.transform.SetPositionAndRotation(ground+Vector3.up*(settle?-.045f:0f),rotation);
            go.transform.localScale=Vector3.one*scale;
            if(settle&&!TreeId(id))SettleContact(c,go);
            return go;
        }

        static void SettleContact(BuildContext c,GameObject go)
        {
            // Real lowest transformed vertices after rotation. Rest irregular props on the
            // actual terrain and bury their base slightly, rather than floating on a centre pivot.
            Bounds b=BoundsOf(go);
            float topOfFoot=b.min.y+Mathf.Max(.065f,Mathf.Min(.22f,b.size.y*.20f));
            var offsets=new List<float>(256);
            foreach(var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!mf.sharedMesh)continue;
                var mesh=mf.sharedMesh;Vector3[] points=null;
                try{points=mesh.vertices;}catch(UnityException){}
                if(points!=null&&points.Length>0)
                {
                    int step=Mathf.Max(1,points.Length/3500);
                    for(int i=0;i<points.Length;i+=step)
                    {
                        Vector3 w=mf.transform.TransformPoint(points[i]);if(w.y>topOfFoot)continue;
                        offsets.Add(c.Land.SampleHeight(w)+c.Land.transform.position.y-w.y);
                    }
                }
                else
                {
                    var local=mesh.bounds;
                    for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                    {
                        var w=mf.transform.TransformPoint(new Vector3(local.center.x+x*local.extents.x,local.min.y,local.center.z+z*local.extents.z));
                        offsets.Add(c.Land.SampleHeight(w)+c.Land.transform.position.y-w.y);
                    }
                }
            }
            if(offsets.Count==0)return;
            offsets.Sort();
            float seat=offsets[Mathf.Clamp(Mathf.RoundToInt((offsets.Count-1)*.58f),0,offsets.Count-1)];
            go.transform.position+=Vector3.up*(seat-.065f);
        }

        static float SegmentDistance(Vector2 p,Vector2 a,Vector2 b)
        {
            var d=b-a;float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude));
            return Vector2.Distance(p,a+d*t);
        }

        static bool FarFromTrees(BuildContext c,Vector2 p,float gap)
        {
            foreach(var t in c.Trees)if((t-p).sqrMagnitude<gap*gap)return false;
            return true;
        }

        static Vector2 ShowcaseCameraPosition(BuildContext c)=>c.Car+Right(Forward(CarZ))*(-9.8f)+Forward(CarZ)*7.8f;

        // Reserve actual canopy width, not just trunks, around the front-quarter view and
        // physical road/campsite. Relocate the few obstructing trees by deterministic resampling.
        static bool ClearShowcase(BuildContext c,Vector2 p)
        {
            Vector2 camera=ShowcaseCameraPosition(c);
            if(Vector2.Distance(p,camera)<11.1f || Vector2.Distance(p,c.Car)<11.4f)return false;
            if(SegmentDistance(p,camera,c.Car)<8.6f || SegmentDistance(p,camera,c.Camp)<8.3f)return false;
            return Mathf.Abs(p.y-CarZ)>38f || Mathf.Abs(RoadDistance(p))>10.9f;
        }

        static void ScatterForest(BuildContext c,Transform root)
        {
            void Tree(Vector2 p,bool roadside){
                if(p.x<5||p.x>MapSize-5||p.y<5||p.y>MapSize-5)return;
                if(Mathf.Abs(RoadDistance(p))<(roadside?7.2f:8.4f)||Vector2.Distance(p,c.Camp)<14.6f||SegmentDistance(p,c.Car,c.Camp)<5.5f||!ClearShowcase(c,p)||!FarFromTrees(c,p,roadside?5.8f:7.3f))return;
                string id=c.Rand.NextDouble()<.55f?"scots_pine":"norway_spruce";
                Place(c,id,root,p,Rand(c,0,360),Rand(c,.73f,1.18f),false);c.Trees.Add(p);
            }
            // Clusters on both sides, controlled clear verge, no billboard impostor substituted for the real tree LODs.
            const float stride=11.2f;
            for(float z=8;z<MapSize-5;z+=stride)for(float x=8;x<MapSize-5;x+=stride)
            {
                Vector2 p=new Vector2(x+Rand(c,-3.9f,3.9f),z+Rand(c,-3.9f,3.9f));
                float probability=Mathf.Lerp(.48f,.78f,Noise(p.x,p.y,.021f));
                if(c.Rand.NextDouble()<probability)Tree(p,false);
            }
            // Deliberate forest walls along the entire winding route, with camp clearing preserved.
            for(float z=12;z<289;z+=Rand(c,8f,13.2f))
            {
                for(int s=-1;s<=1;s+=2)Tree(OnRoad(z,s*Rand(c,9f,15f)),true);
            }
            // Keep at least the previous 372 authored trees; new samples avoid all sightlines.
            for(int i=0;i<1800&&c.Trees.Count<372;i++){
                Tree(new Vector2(Rand(c,7,MapSize-7),Rand(c,7,MapSize-7)),false);
            }
        }

        static void ScatterRoadside(BuildContext c,Transform root)
        {
            for(float z=11;z<288;z+=Rand(c,8f,13f))
            {
                for(int s=-1;s<=1;s+=2)
                {
                    var p=OnRoad(z,s*Rand(c,5.7f,9.3f));
                    if(Vector2.Distance(p,c.Camp)<10f||!FarFromTrees(c,p,1.35f))continue;
                    bool trunk=c.Rand.NextDouble()<.23f;
                    Place(c,trunk?"dead_tree_trunk":"rock_moss_set_01",root,p,
                        trunk?Mathf.Atan2(Forward(z).x,Forward(z).y)*Mathf.Rad2Deg+Rand(c,65f,115f):Rand(c,0,360),
                        trunk?Rand(c,.65f,1.03f):Rand(c,.35f,.95f));
                }
            }
        }

        static void BuildCamp(BuildContext c,Transform root)
        {
            var f=Forward(CarZ);var r=Right(f);
            float yaw=Mathf.Atan2(f.x,f.y)*Mathf.Rad2Deg;
            void At(string id,float x,float z,float rotate,float scale=1){
                Place(c,id,root,c.Camp+r*x+f*z,yaw+rotate,scale);
            }
            At("stone_fire_pit",0,0,22f);
            At("barrel_03",-2.5f,1.6f,19f);At("barrel_03",-3.25f,1.35f,77f);At("barrel_03",3.1f,2.4f,-39f);
            At("old_military_crate",2.0f,.65f,14f,1.12f);At("old_military_crate",2.8f,1.12f,51f,1.07f);
            At("old_military_crate",-1.7f,-2.25f,75f);
            At("metal_jerrycan",2.1f,-.2f,-27f);At("metal_jerrycan",-2.3f,2.15f,46f);
            At("concrete_road_barrier",-3.35f,-2.7f,112f,1.20f);
            At("concrete_road_barrier",3.4f,-2.6f,-74f,1.1f);
            At("corrugated_sheet_barricade_fence",-.9f,4.2f,9f);
            At("corrugated_sheet_barricade_fence",3.0f,4.9f,-17f,.91f);
            At("dead_tree_trunk",-1.1f,-3.0f,22f,.62f);
        }

        /// <summary>Actual Unity navigation bake from this scene's terrain and static obstacle colliders,
        /// not a hand-authored line or inferred walkability. The moving pickup is intentionally excluded.</summary>
        static NavMeshData BakeNavigation(BuildContext c,Transform terrain,Transform forest,Transform roadside,Transform camp,
            out int agentType,out Vector3 pathFrom,out Vector3 pathTo)
        {
            var settings=NavMesh.GetSettingsCount()>0?NavMesh.GetSettingsByIndex(0):NavMesh.CreateSettings();
            settings.agentRadius=.40f;settings.agentHeight=1.80f;settings.agentClimb=.36f;settings.agentSlope=45f;
            settings.overrideVoxelSize=true;settings.voxelSize=.18f;settings.minRegionArea=2f;
            agentType=settings.agentTypeID;
            var bounds=new Bounds(new Vector3(150f,18f,150f),new Vector3(MapSize,52f,MapSize));
            var sources=new List<NavMeshBuildSource>();
            var temp=new List<NavMeshBuildSource>();
            var markups=new List<NavMeshBuildMarkup>();
            void Collect(Transform root,int area)
            {
                temp.Clear();
                NavMeshBuilder.CollectSources(root,~0,NavMeshCollectGeometry.PhysicsColliders,area,markups,temp);
                sources.AddRange(temp);
            }
            Collect(terrain,0); // Actual TerrainCollider, all painted road and ground.
            Collect(forest,1);Collect(roadside,1);Collect(camp,1); // Not Walkable real tree/mesh obstacle volumes.
            if(sources.Count<50)throw new InvalidOperationException("Insufficient real geometry for NavMesh source bake: "+sources.Count);
            const string assetPath=Generated+"/Terrain/RustRangeNavMesh.asset";
            var data=AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath);
            if(!data)
            {
                data=NavMeshBuilder.BuildNavMeshData(settings,sources,bounds,Vector3.zero,Quaternion.identity);
                if(!data)throw new InvalidOperationException("Unity NavMesh bake returned no data.");
                data.name="RustRange baked humanoid navigation";AssetDatabase.CreateAsset(data,assetPath);
            }
            else if(!NavMeshBuilder.UpdateNavMeshData(data,settings,sources,bounds))
                throw new InvalidOperationException("Unity NavMesh update returned false.");
            EditorUtility.SetDirty(data);
            pathFrom=Ground(c,OnRoad(CarZ-9f,0f));
            pathTo=Ground(c,OnRoad(CarZ-53f,0f));
            var instance=NavMesh.AddNavMeshData(data);
            try
            {
                var filter=new NavMeshQueryFilter{agentTypeID=agentType,areaMask=NavMesh.AllAreas};
                var route=new NavMeshPath();
                bool complete=instance.valid && NavMesh.SamplePosition(pathFrom,out var from,3f,filter) &&
                    NavMesh.SamplePosition(pathTo,out var to,3f,filter) &&
                    NavMesh.CalculatePath(from.position,to.position,filter,route) &&
                    route.status==NavMeshPathStatus.PathComplete && route.corners.Length>=2;
                if(!complete)throw new InvalidOperationException("Actual baked NavMesh could not find a complete sample road path.");
                Debug.Log($"RUST_ENVIRONMENT_NAVMESH: sources={sources.Count}, agent={agentType}, path corners={route.corners.Length}, asset={assetPath}");
            }
            finally{if(instance.valid)NavMesh.RemoveNavMeshData(instance);}
            return data;
        }


        static RustCarController CreatePickup(BuildContext c,Transform support)
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);
            if(!asset)throw new MissingReferenceException("The existing 0.47 pickup prefab is missing.");
            var car=(GameObject)PrefabUtility.InstantiatePrefab(asset,c.Scene);
            car.name="RustCar | actual 0.47 pickup";car.transform.SetParent(support,true);
            var f=Forward(CarZ);Quaternion q=Quaternion.LookRotation(new Vector3(f.x,0f,f.y),Vector3.up);
            var ground=Ground(c,c.Car);
            // Preserve the actual prefab dimensions and rig; only place it at terrain height.
            car.transform.SetPositionAndRotation(ground+Vector3.up*1.17f,q);
            var controller=car.GetComponent<RustCarController>();
            if(!controller)throw new InvalidDataException("Actual pickup controller missing.");
            foreach(var spot in car.GetComponentsInChildren<Light>(true))
                if(spot.type==LightType.Spot){spot.enabled=true;spot.shadows=LightShadows.Soft;spot.lightUnit=LightUnit.Lumen;spot.intensity=1400f;spot.range=48f;var hd=spot.GetComponent<HDAdditionalLightData>();if(hd){hd.volumetricDimmer=.30f;hd.includeForRayTracing=true;}}
            return controller;
        }

        static Camera CreateCamera(BuildContext c,Transform car)
        {
            var cam=Root(c,"Main Camera | Night showcase and chase").AddComponent<Camera>();
            cam.tag="MainCamera";cam.nearClipPlane=.1f;cam.farClipPlane=420f;cam.fieldOfView=59f;
            cam.allowHDR=true;cam.allowMSAA=false;cam.allowDynamicResolution=false;
            cam.transform.position=car.TransformPoint(new Vector3(-9.8f,4.0f,7.8f)); cam.transform.position=new Vector3(cam.transform.position.x,Mathf.Max(cam.transform.position.y,c.Land.SampleHeight(cam.transform.position)+c.Land.transform.position.y+2.7f),cam.transform.position.z);
            var target=car.TransformPoint(new Vector3(6.6f,.2f,3.55f));
            cam.transform.rotation=Quaternion.LookRotation(target-cam.transform.position,Vector3.up);
            var hd=cam.GetComponent<HDAdditionalCameraData>();if(!hd)hd=cam.gameObject.AddComponent<HDAdditionalCameraData>();
            hd.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
            hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            hd.customRenderingSettings=true;hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.RayTracing,true);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.RayTracing]=true;
            cam.gameObject.AddComponent<AudioListener>();
            return cam;
        }


        static Transform BuildFlamePhoto(BuildContext c,Transform camp,Transform camera)
        {
            // Actual CC0 flame photograph (Thisik). This is only transparent VFX above the real
            // scanned stone fire pit: its production PointLight is the sole lighting source.
            const string photo=Textures+"/campfire_flame/campfire_flame_rgba.png";
            var texture=TextureAt(photo);
            var shader=Shader.Find("HDRP/Unlit");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("HDRP Unlit unavailable for real flame photo.");
            string matPath=Generated+"/Materials/CampfirePhoto.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,matPath);}else mat.shader=shader;
            mat.SetTexture("_UnlitColorMap",texture);mat.SetColor("_UnlitColor",Color.white);
            mat.SetTexture("_EmissiveColorMap",texture);HDMaterial.SetEmissiveColor(mat,new Color(2.4f,1.9f,1.35f));
            mat.SetFloat("_SurfaceType",1f);mat.SetFloat("_BlendMode",0f);mat.SetFloat("_DoubleSidedEnable",1f);
            mat.SetFloat("_TransparentZWrite",0f);HDMaterial.ValidateMaterial(mat);EditorUtility.SetDirty(mat);
            var mesh=new Mesh{name="Transparent real photographed flame billboard"};
            mesh.vertices=new[]{new Vector3(-.5f,0,0),new Vector3(.5f,0,0),new Vector3(.5f,1,0),new Vector3(-.5f,1,0)};
            mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};mesh.triangles=new[]{0,1,2,0,2,3};
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            var asset=SaveMesh(mesh,Generated+"/Terrain/RealFlameBillboard.asset");
            var o=Root(c,"Actual CC0 photographed flame");o.transform.SetParent(camp,false);
            o.transform.localPosition=Vector3.up*.21f;o.transform.localScale=new Vector3(.86f,1.27f,1f);
            Vector3 facing=Vector3.ProjectOnPlane(camera.position-o.transform.position,Vector3.up);
            if(facing.sqrMagnitude>.0001f)o.transform.rotation=Quaternion.LookRotation(facing.normalized,Vector3.up);
            o.AddComponent<MeshFilter>().sharedMesh=asset;
            var renderer=o.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            return o.transform;
        }

        static T PreviewComponent<T>(VolumeProfile p) where T:VolumeComponent
        {
            if(!p.TryGet<T>(out var v)){v=p.Add<T>(true);AssetDatabase.AddObjectToAsset(v,p);}
            v.active=true;return v;
        }

        static GameObject BuildEditorPreview(BuildContext c)
        {
            // Edit-mode convenience only. The runtime explicitly disables this entire parent and
            // invokes the production HDRP world-lighting component instead.
            var root=Root(c,"Editor only | nocturnal lighting preview");
            var light=new GameObject("Preview moon");light.transform.SetParent(root.transform,false);
            light.transform.rotation=Quaternion.Euler(20f,37.5f,0f);
            var moon=light.AddComponent<Light>();moon.type=LightType.Directional;moon.lightUnit=LightUnit.Lux;
            moon.color=new Color32(142,178,229,255);moon.useColorTemperature=false;moon.intensity=1.2f;moon.shadows=LightShadows.Soft;
            var moonHd=light.GetComponent<HDAdditionalLightData>();if(!moonHd)moonHd=light.AddComponent<HDAdditionalLightData>();moonHd.angularDiameter=2f;moonHd.lightAngle=2f;moonHd.interactsWithSky=true;
            var bounce=new GameObject("Preview moon atmosphere bounce");bounce.transform.SetParent(root.transform,false);
            bounce.transform.rotation=Quaternion.Euler(38f,210f,0f);
            var ambient=bounce.AddComponent<Light>();ambient.type=LightType.Directional;ambient.lightUnit=LightUnit.Lux;
            ambient.intensity=.78f;ambient.color=new Color32(133,167,220,255);ambient.shadows=LightShadows.None;
            var bd=bounce.GetComponent<HDAdditionalLightData>();if(!bd)bd=bounce.AddComponent<HDAdditionalLightData>();
            bd.affectSpecular=false;bd.interactsWithSky=false;bd.volumetricDimmer=0f;
            var volume=root.AddComponent<Volume>();volume.isGlobal=true;volume.priority=180f;volume.weight=1f;
            string path=Generated+"/Terrain/EditorNightPreview.asset";
            var p=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if(!p){p=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(p,path);}
            volume.sharedProfile=p;
            var env=PreviewComponent<VisualEnvironment>(p);env.skyType.Override(SkySettings.GetUniqueID(typeof(GradientSky)));
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky=PreviewComponent<GradientSky>(p);sky.top.Override(new Color32(6,11,22,255));sky.middle.Override(new Color32(18,32,54,255));
            sky.bottom.Override(new Color32(6,11,22,255));sky.skyIntensityMode.Override(SkyIntensityMode.Exposure);sky.exposure.Override(-2f);
            var fog=PreviewComponent<Fog>(p);fog.enabled.Override(true);fog.enableVolumetricFog.Override(true);fog.colorMode.Override(FogColorMode.ConstantColor);
            fog.color.Override(new Color32(17,30,50,255));fog.albedo.Override(new Color32(17,30,50,255));
            fog.meanFreePath.Override(100f);fog.baseHeight.Override(-8f);fog.maximumHeight.Override(92f);fog.depthExtent.Override(160f);
            var exposure=PreviewComponent<Exposure>(p);exposure.mode.Override(ExposureMode.Fixed);exposure.fixedExposure.Override(.5f);
            PreviewComponent<Tonemapping>(p).mode.Override(TonemappingMode.ACES);
            var bloom=PreviewComponent<Bloom>(p);bloom.intensity.Override(.25f);bloom.threshold.Override(1.1f);
            foreach(var component in p.components)if(component)EditorUtility.SetDirty(component);EditorUtility.SetDirty(p);
            return root;
        }
    }
}
