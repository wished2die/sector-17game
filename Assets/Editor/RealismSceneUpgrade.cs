using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sector17.EditorTools
{
    public static class RealismSceneUpgrade
    {
        const string ScenePath = "Assets/Scenes/Expedition.unity";
        const string Survey = "Assets/Resources/FieldSurvey/";
        const string Ground = "Assets/Resources/Sector17/GroundSurvey/";
        const string Maps = "Assets/Resources/PortMaterials/Maps/";
        const string TerrainDir = Survey + "Terrain/";
        const string Preview = "Assets/Scenes/ExpeditionForest/";
        const string Profiles = "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/";
        const string PreviewName = "Лесная тропа • TerrainLit";

        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

        static T Asset<T>(string path, Func<T> create) where T : Object
        {
            if (File.Exists(path)) return Load<T>(path);
            var asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        [MenuItem("Tools/Sector 17/Apply HDRP Realism Scene")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Open Expedition in Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            if (Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Save open scenes first.");
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
            if (!AssetDatabase.IsValidFolder(TerrainDir.TrimEnd('/'))) AssetDatabase.CreateFolder(Survey.TrimEnd('/'), "Terrain");
            if (!AssetDatabase.IsValidFolder(Preview.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Scenes", "ExpeditionForest");

            var leaf = Load<DiffusionProfileSettings>(Profiles+"FoliageDiffusionProfile.asset");
            var volume = RustGraphicsPipelineSetup.Apply();
            ConfigureVolume(volume, leaf);
            GraphicsUpgraderWindow.ApplyMorning(volume,18f,.008f);
            var rig = scene.GetRootGameObjects().Single(o=>o.GetComponent<GraphicsMorningRig>());
            if (!rig.CompareTag("EditorOnly") || !RenderSettings.sun.transform.IsChildOf(rig.transform))
                throw new InvalidOperationException("Expected the Expedition preview rig.");
            ConfigureMaterials(leaf);
            var layers = new[] { Layer("Grass",3f), Layer("Dirt",4f), Layer("Rock",6f) };
            var mat = Asset(TerrainDir+"TerrainLit.mat",()=>new Material(Shader.Find("HDRP/TerrainLit")));
            mat.enableInstancing=true;
            mat.SetFloat("_EnableHeightBlend",1);
            mat.SetFloat("_HeightTransition",.28f);
            mat.SetFloat("_EnableInstancedPerPixelNormal",1);
            HDMaterial.ValidateMaterial(mat);
            mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_MASKMAP");
            Save(mat);
            var details = new[] {
                Detail("GrassTuft",Ground+"Scan_grass.asset",Ground+"FieldMeadow.mat",2.4f,4.2f),
                Detail("Scree",Survey+"ClosedRock_24.asset",Survey+"SurveyRock.mat",.10f,.37f)
            };
            var tile = Asset(TerrainDir+"FieldTile.asset",()=>new TerrainData());
            tile.heightmapResolution=33;
            tile.alphamapResolution=32;
            tile.baseMapResolution=32;
            tile.size=new Vector3(48,1024,48);
            tile.terrainLayers=layers;
            tile.SetDetailResolution(48, 16);
            tile.detailPrototypes=details;
            Save(tile);
            var trees=new[] { Prefab("Birch_0","BirchBark","BirchLeaves"),
                Prefab("Conifer_0","SurveyBark","SurveyFoliage"), Prefab("Conifer_1","SurveyBark","SurveyFoliage"),
                Prefab("Conifer_2","SurveyBark","SparseEvergreen"), Prefab("Conifer_3","SurveyBark","SurveyFoliage") };
            var rock=Prefab("Outcrop","SurveyRock",null);
            PlantPreview(rig.transform,layers,details,mat,trees,rock);
            if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save Expedition");
            Validate();
        }

        static void Save(Object obj)
        {
            EditorUtility.SetDirty(obj);
            AssetDatabase.SaveAssetIfDirty(obj);
        }

        static void ConfigureVolume(VolumeProfile p, DiffusionProfileSettings leaf)
        {
            T Get<T>() where T:VolumeComponent
            {
                if(!p.TryGet(out T c))
                {
                    c=p.Add<T>();
                    c.name=typeof(T).Name;
                    AssetDatabase.AddObjectToAsset(c,p);
                }
                c.active=true;
                EditorUtility.SetDirty(c);
                return c;
            }
            var env=Get<VisualEnvironment>();
            env.skyType.Override(SkySettings.GetUniqueID(typeof(PhysicallyBasedSky)));
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky=Get<PhysicallyBasedSky>();
            sky.type.Override(PhysicallyBasedSkyModel.EarthAdvanced);
            sky.atmosphericScattering.Override(true);
            var fog=Get<Fog>();
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            fog.meanFreePath.Override(RustMorningLight.FogMeanFreePath);
            fog.baseHeight.Override(-8f);
            fog.maximumHeight.Override(RustMorningLight.FogHeight);
            fog.depthExtent.Override(RustMorningLight.FogDepth);
            var exposure=Get<Exposure>();
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(RustMorningLight.MorningEV);
            var ssr=Get<ScreenSpaceReflection>();
            ssr.enabled.Override(true);
            ssr.tracing.Override(RayCastingMode.RayMarching);
            var list=Get<DiffusionProfileList>().diffusionProfiles;
            list.Override((list.value??Array.Empty<DiffusionProfileSettings>()).Append(leaf).Distinct().ToArray());
            Save(p);
        }

        // Pack linear data in the Editor. Terrain uses B for relief, Lit uses B for detail weight.
        static Texture2D Packed(string set, bool terrain)
        {
            var path=TerrainDir+set+(terrain?"_HeightMask":"_Detail")+".asset";
            var src=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            if(!src.LoadImage(File.ReadAllBytes(Maps+set+(terrain?"_Mask.png":"_Normal.jpg"))))
                throw new InvalidDataException(set);
            int size=terrain?512:128;
            var dst=Asset(path,()=>new Texture2D(size,size,TextureFormat.RGBA32,true,true));
            var px=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                Color sample=src.GetPixelBilinear((x+.5f)/size,(y+.5f)/size);
                float height=Mathf.Clamp01(.52f+(sample.g-.85f)*.90f+(.32f-sample.a)*.64f);
                px[x+y*size]=terrain?new Color(0,sample.g,height,sample.a):
                    new Color(.5f+(sample.r-sample.g)*.43f,sample.g,.5f+(sample.b-1f)*.7f,sample.r);
            }
            Object.DestroyImmediate(src);
            dst.SetPixels32(px);
            dst.wrapMode=TextureWrapMode.Repeat;
            dst.filterMode=FilterMode.Trilinear;
            dst.anisoLevel=4;
            dst.Apply();
            Save(dst);
            return dst;
        }

        static void ConfigureMaterials(DiffusionProfileSettings leaf)
        {
            var lit=Shader.Find("HDRP/Lit");
            if(!lit) throw new InvalidOperationException("Missing HDRP/Lit");
            var grain=Packed("Rock",false);
            var wood=Packed("Bark",false);
            var blade=Packed("Grass",false);
            foreach(string path in AssetDatabase.FindAssets("t:Material",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath)
                .Where(s=>s.EndsWith(".mat") && s!=TerrainDir+"TerrainLit.mat"))
            {
                var m=Load<Material>(path);
                if (m.shader!=lit) m.shader=lit;
                bool plant=path.StartsWith(Ground) || m.name=="BirchLeaves" || m.name=="SparseEvergreen" ||
                    m.name=="SurveyFoliage" || m.name=="Grass";
                bool bark=m.name.Contains("Bark");
                m.enableInstancing=true;
                if(plant)
                {
                    m.SetFloat("_DoubleSidedEnable",1);
                    m.SetFloat("_DoubleSidedNormalMode",1);
                    m.SetFloat("_AlphaCutoffEnable",1);
                    if(m.name=="Grass") HDMaterial.SetAlphaCutoff(m,.3f);
                    m.SetFloat("_MaterialID",(float)MaterialId.LitTranslucent);
                    m.SetFloat("_TransmissionEnable",1);
                    m.SetFloat("_TransmissionMask",.58f);
                    m.SetFloat("_Thickness",.18f);
                    HDMaterial.SetDiffusionProfile(m,leaf);
                }
                if(plant || bark || m.name=="SurveyRock")
                {
                    string set=plant?"Grass":bark?"Bark":"Rock";
                    if(!m.GetTexture("_NormalMap"))
                    {
                        m.SetTexture("_NormalMap",Load<Texture2D>(Maps+set+"_Normal.jpg"));
                        m.SetFloat("_NormalScale",plant?.21f:.48f);
                    }
                    if(!m.GetTexture("_MaskMap"))m.SetTexture("_MaskMap",Load<Texture2D>(Maps+set+"_Mask.png"));
                }
                m.SetTexture("_DetailMap",plant?blade:bark||m.name=="Wood"?wood:grain);
                m.SetTextureScale("_DetailMap",Vector2.one*(plant?2:5));
                m.SetFloat("_DetailAlbedoScale",.15f);
                m.SetFloat("_DetailNormalScale",plant?.10f:.23f);
                m.SetFloat("_DetailSmoothnessScale",.07f);
                HDMaterial.ValidateMaterial(m);
                Save(m);
            }
            GraphicsMaterialCalibrator.ApplyReleaseCalibration();
        }

        static TerrainLayer Layer(string set,float metres)
        {
            var layer=Asset(TerrainDir+set+".terrainlayer",()=>new TerrainLayer());
            layer.tileSize=Vector2.one*metres;
            layer.diffuseTexture=Load<Texture2D>(Maps+set+"_Base.jpg");
            layer.normalMapTexture=Load<Texture2D>(Maps+set+"_Normal.jpg");
            layer.maskMapTexture=Packed(set,true);
            layer.maskMapRemapMin=new Vector4(0,.15f,0,.055f);
            layer.maskMapRemapMax=new Vector4(0,1,1,set=="Rock"?.24f:.18f);
            layer.normalScale=set=="Rock"?.95f:.65f;
            Save(layer);
            return layer;
        }

        static MeshRenderer Part(GameObject go, string mesh, params Material[] mats)
        {
            go.AddComponent<MeshFilter>().sharedMesh=Load<Mesh>(mesh);
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterials=mats;
            return r;
        }

        static DetailPrototype Detail(string label,string mesh,string mat,float min,float max)
        {
            var root=new GameObject(label);
            try
            {
                Part(root,mesh,Load<Material>(mat));
                var prefab=PrefabUtility.SaveAsPrefabAsset(root,TerrainDir+label+".prefab");
                var detail=new DetailPrototype{prototype=prefab,usePrototypeMesh=true,useInstancing=true,
                    renderMode=DetailRenderMode.VertexLit,minWidth=min,maxWidth=max,minHeight=min*.86f,maxHeight=max,
                    alignToGround=.78f,positionJitter=.84f,noiseSpread=.43f,noiseSeed=170};
                if(!detail.Validate(out string error))throw new InvalidOperationException(error);
                return detail;
            }
            finally {Object.DestroyImmediate(root);}
        }

        static GameObject Prefab(string label,string primary,string crown)
        {
            var root=new GameObject(label);
            try
            {
                var materials=crown==null?new[]{Load<Material>(Survey+primary+".mat")}:
                    new[]{Load<Material>(Survey+primary+".mat"),Load<Material>(Survey+crown+".mat")};
                var lods=new LOD[2];
                for(int i=0;i<2;i++)
                {
                    var child=new GameObject("LOD"+i);
                    child.transform.SetParent(root.transform,false);
                    string mesh=crown==null?"ClosedRock_"+(i==0?"52":"24"):label+"_LOD"+i;
                    var r=Part(child,Survey+mesh+".asset",materials);
                    lods[i]=new LOD(i==0?(crown==null?.08f:.23f):.012f,new Renderer[]{r});
                }
                var group=root.AddComponent<LODGroup>();
                group.fadeMode=LODFadeMode.CrossFade;
                group.animateCrossFading=true;
                group.SetLODs(lods);
                group.RecalculateBounds();
                return PrefabUtility.SaveAsPrefabAsset(root,Preview+label+".prefab");
            }
            finally {Object.DestroyImmediate(root);}
        }

        static void PlantPreview(Transform rig,TerrainLayer[] layers,DetailPrototype[] details,Material mat,GameObject[] trees,GameObject rock)
        {
            var previous=rig.Find(PreviewName);
            if(previous)Object.DestroyImmediate(previous.gameObject);
            var data=Asset(Preview+"Trail.asset",()=>new TerrainData());
            const int n=128;
            data.heightmapResolution=n+1;
            data.alphamapResolution=n;
            data.baseMapResolution=256;
            data.size=new Vector3(96,16,96);
            data.terrainLayers=layers;
            data.SetDetailResolution(n,16);
            data.detailPrototypes=details;
            var h=new float[n+1,n+1];
            var weight=new float[n,n,3];
            var grass=new int[n,n];
            var gravel=new int[n,n];
            var rng=new System.Random(17026);
            float Next()=>(float)rng.NextDouble();
            float Trail(float z)=>48+5*Mathf.Sin(.102f*z)+2*Mathf.Sin(.21f*z);
            for(int j=0;j<=n;j++)
            for(int i=0;i<=n;i++)
            {
                float x=i*.75f,z=j*.75f;
                float edge=Mathf.Abs(x-Trail(z));
                float hummock=Mathf.PerlinNoise(x*.11f,z*.11f);
                float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.3f,14,edge));
                h[j,i]=.05f+.062f*Mathf.Sin(z*.076f)+.04f+.21f*rise*Mathf.PerlinNoise(x*.05f,z*.05f)
                    +(.006f+.045f*rise)*hummock;
                if(j==n||i==n) continue;
                float verge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,2.1f,edge+hummock-.6f));
                float cliff=rise*Mathf.InverseLerp(.54f,.85f,hummock);
                weight[j,i,0]=verge*(1-cliff);
                weight[j,i,1]=1-verge;
                weight[j,i,2]=verge*cliff;
                grass[j,i]=Next()<weight[j,i,0]*.63f?1:0;
                gravel[j,i]=Next()<.016f+cliff*.33f?1:0;
            }
            data.SetHeights(0,0,h);
            data.SetAlphamaps(0,0,weight);
            data.SetDetailLayer(0,0,0,grass);
            data.SetDetailLayer(0,0,1,gravel);
            Save(data);
            var root=new GameObject(PreviewName);
            root.transform.SetParent(rig,false);
            root.transform.localPosition=new Vector3(-48,-1.5f,-48);
            var t=root.AddComponent<Terrain>();
            t.terrainData=data;
            t.drawInstanced=true;
            t.materialTemplate=mat;
            t.detailObjectDistance=64;
            t.heightmapPixelError=2;
            for(int j=0;j<12;j++)
            for(int i=0;i<12;i++)
            {
                float x=8*i+1+Next()*6,z=8*j+1+Next()*6;
                float edge=Mathf.Abs(x-Trail(z));
                if(edge<2.8f || Next()<.13f)continue;
                bool stone=Next()<.24f;
                var source=stone?rock:trees[rng.Next(trees.Length)];
                var tr=((GameObject)PrefabUtility.InstantiatePrefab(source,root.transform)).transform;
                float scale=stone?.45f+Next()*1.7f:.72f+Next()*.59f;
                tr.localPosition=new Vector3(x,data.GetInterpolatedHeight(x/96,z/96)+(stone?.09f:-.09f),z);
                tr.localRotation=Quaternion.Euler(0,Next()*360,0);
                tr.localScale=new Vector3(scale,scale*(stone?.72f:.88f+.24f*Next()),scale);
                PrefabUtility.RecordPrefabInstancePropertyModifications(tr);
            }
        }

        public static void Validate()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var root=scene.GetRootGameObjects().Single(o=>o.GetComponent<GraphicsMorningRig>());
            var t=root.GetComponentInChildren<Terrain>();
            var tile=Load<TerrainData>(TerrainDir+"FieldTile.asset");
            if(!t || !t.drawInstanced || !t.materialTemplate.IsKeywordEnabled("_TERRAIN_BLEND_HEIGHT") ||
                tile.terrainLayers.Length!=3 || tile.terrainLayers.Any(l=>!l.diffuseTexture || !l.normalMapTexture || !l.maskMapTexture) ||
                tile.detailPrototypes.Length!=2 || tile.detailPrototypes.Any(d=>!d.useInstancing || !d.Validate(out _)))
                throw new InvalidOperationException("Terrain layer or detail setup");
            var lods=root.GetComponentsInChildren<LODGroup>();
            if(lods.Length<50 || lods.Any(l=>l.fadeMode!=LODFadeMode.CrossFade || l.lodCount!=2))
                throw new InvalidOperationException("Forest LODs");
            foreach(string path in AssetDatabase.FindAssets("t:Material",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath)
                .Where(s=>s.EndsWith(".mat") && s!=TerrainDir+"TerrainLit.mat"))
            {
                var m=Load<Material>(path);
                if(m.shader.name!="HDRP/Lit" || !m.GetTexture("_DetailMap"))throw new InvalidOperationException(path);
                if(m.GetFloat("_MaterialID")==(float)MaterialId.LitTranslucent &&
                    (!HDMaterial.GetDiffusionProfile(m) || !m.IsKeywordEnabled("_ALPHATEST_ON") ||
                     !m.IsKeywordEnabled("_DOUBLESIDED_ON") || !m.IsKeywordEnabled("_MATERIAL_FEATURE_TRANSMISSION")))
                    throw new InvalidOperationException("Missing foliage settings on "+path);
            }
            if(!root.GetComponent<Volume>().sharedProfile.TryGet<ScreenSpaceReflection>(out var ssr) || !ssr.enabled.value ||
                RenderSettings.sun.intensity!=90000f)throw new InvalidOperationException("Lighting");
            Debug.Log($"S17_REALISM_OK LODs={lods.Length} terrain=3 details=2 lux={RenderSettings.sun.intensity}");
        }
    }
}
