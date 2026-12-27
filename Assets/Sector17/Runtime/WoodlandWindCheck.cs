using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Verifies the actual resident near/mid mesh and both original procedural LODs, without CPU reads of released buffers.
        void VerifyWoodlandWindGeometryAndGpu()
        {
            var crowns=new HashSet<Mesh>();
            bool anchored=true,animated=true,uploaded=true;
            int surveyVariants=0,legacyVariants=0;
            MeshFilter near=null,mid=null;
            foreach(var tree in generated.GetComponentsInChildren<FellableTree>())
            {
                var procedural=tree.transform.Find("Canopy");
                if(!tree.GetComponent<LODGroup>() && !(procedural && procedural.GetComponent<LODGroup>())) continue;
                foreach(var filter in tree.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.sharedMesh;
                    if(!mesh){anchored=false;animated=false;continue;}
                    if(!crowns.Add(mesh))continue;
                    var r=filter.GetComponent<Renderer>();
                    if(!r){animated=false;continue;}
                    var mats=r.sharedMaterials;
                    if(IndustrialArt.TrySurveyWindEnvelope(mesh,out var proof))
                    {
                        surveyVariants++;
                        anchored &= proof.anchoredVertices>0 && proof.invalidAnchors==0;
                        animated &= proof.upperBends>0 && proof.maximum>80 && proof.vertices==mesh.vertexCount;
                        uploaded &= !mesh.isReadable && mesh.HasVertexAttribute(VertexAttribute.Color);
                        animated &= mats.Length==mesh.subMeshCount;
                        foreach(var m in mats)
                            animated &= m && m.shader && m.shader.isSupported && m.shader.name=="Sector17/SurveyWindLit";
                        if(near==null && mesh.name.EndsWith("_LOD0",StringComparison.Ordinal))near=filter;
                        if(mid==null && mesh.name.EndsWith("_LOD1",StringComparison.Ordinal))mid=filter;
                    }
                    else
                    {
                        // Retain original exact geometry/alpha checks for all readable procedural meshes.
                        legacyVariants++;
                        if(!mesh.isReadable){uploaded=false;continue;}
                        var points=mesh.vertices;
                        var weights=mesh.colors32;
                        if(weights==null||weights.Length!=points.Length){animated=false;continue;}
                        bool bends=false;
                        for(int i=0;i<points.Length;i++)
                        {
                            if(points[i].y<=3.35f && weights[i].a!=0)anchored=false;
                            if(points[i].y>3.35f && weights[i].a>80)bends=true;
                        }
                        animated &= bends && mats.Length==mesh.subMeshCount;
                        foreach(var m in mats)animated &= m && m.shader && m.shader.isSupported && m.IsKeywordEnabled("ZONE_WIND");
                    }
                }
            }
            Debug.Log($"Sector 17 woodland telemetry: crowns={crowns.Count}, survey={surveyVariants}, legacy={legacyVariants}, anchored={anchored}, animated={animated}, uploadColor={uploaded}");
            Check(crowns.Count>=10 && anchored && animated && uploaded && near && mid && legacyVariants>0,
                "woodland: diverse full and distant crowns sway above stationary bark");
            bool nearGpu=false,midGpu=false;
            if(near && mid && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
            {
                nearGpu=SurveyWindGpuProbe(near,"near-LOD0");
                midGpu=SurveyWindGpuProbe(mid,"mid-LOD1");
            }
            Check(nearGpu && midGpu,"woodland: actual HDRP near and mid crowns move on GPU, lower bark remains stationary");
        }

        bool SurveyWindGpuProbe(MeshFilter original,string label)
        {
            // Isolated actual mesh draw with its original shader and cutout maps, emissive silhouette only to avoid time-varying scene lighting.
            var source=original.sharedMesh;
            var bounds=source.bounds;
            var root=new GameObject("QA woodland wind probe "+label);
            var cameraObject=new GameObject("QA isolated woodland HDRP camera");
            var mats=new List<Material>();
            var oldActive=Shader.GetGlobalFloat("_Sector17SurveyWindProbeActive");
            var oldTime=Shader.GetGlobalFloat("_Sector17SurveyWindProbeTime");
            const int size=384,layer=29;
            Texture2D aTex=null,bTex=null,cTex=null;
            try
            {
                root.layer=layer;
                root.transform.position=new Vector3(2400,600,2400);
                root.AddComponent<MeshFilter>().sharedMesh=source;
                var r=root.AddComponent<MeshRenderer>();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                foreach(var sourceMat in original.GetComponent<Renderer>().sharedMaterials)
                {
                    if(!sourceMat || sourceMat.shader.name!="Sector17/SurveyWindLit")return false;
                    var m=new Material(sourceMat){name="QA wind silhouette "+sourceMat.name};
                    // Same actual native UV alpha-tested texture and same real vertex modification, not a surrogate shader/mesh.
                    m.SetColor("_EmissiveColor",Color.white*3f);
                    m.SetFloat("_UseEmissiveIntensity",0);m.SetFloat("_EmissiveExposureWeight",0);
                    m.SetFloat("_AlbedoAffectEmissive",0);
                    mats.Add(m);
                }
                r.sharedMaterials=mats.ToArray();
                var cam=cameraObject.AddComponent<Camera>();cam.enabled=false;
                var centre=root.transform.TransformPoint(bounds.center);
                cam.transform.SetPositionAndRotation(centre-Vector3.forward*28,Quaternion.identity);
                cam.orthographic=true;cam.aspect=1;
                cam.orthographicSize=Mathf.Max(bounds.size.y,bounds.size.x)*.58f+.4f;
                cam.nearClipPlane=.1f;cam.farClipPlane=60;cam.cullingMask=1<<layer;
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;
                SectorCapture.SetupStudio(cam);
                var hd=SectorCapture.Data(cam);hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;
                float yAnchor=cam.WorldToViewportPoint(root.transform.position+Vector3.up*3.35f).y;
                int lower=Mathf.Clamp(Mathf.FloorToInt(yAnchor*size)-5,1,size-2);
                int upper=Mathf.Clamp(Mathf.CeilToInt(yAnchor*size)+12,lower+1,size-1);
                Shader.SetGlobalFloat("_Sector17SurveyWindProbeActive",1);
                Shader.SetGlobalFloat("_Sector17SurveyWindProbeTime",0);aTex=CleanFrame(cam,size,size);
                Shader.SetGlobalFloat("_Sector17SurveyWindProbeTime",2.0f);bTex=CleanFrame(cam,size,size);
                Shader.SetGlobalFloat("_Sector17SurveyWindProbeTime",0);cTex=CleanFrame(cam,size,size);
                var a=aTex.GetPixels32();var b=bTex.GetPixels32();var c=cTex.GetPixels32();
                int upperChange=0,lowerChange=0,upperControl=0,lowerControl=0,upperVisible=0,lowerVisible=0;
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    int i=y*size+x;
                    int d=Mathf.Abs(a[i].r-b[i].r)+Mathf.Abs(a[i].g-b[i].g)+Mathf.Abs(a[i].b-b[i].b);
                    int control=Mathf.Abs(a[i].r-c[i].r)+Mathf.Abs(a[i].g-c[i].g)+Mathf.Abs(a[i].b-c[i].b);
                    bool visible=a[i].r+a[i].g+a[i].b>45;
                    if(y<lower){if(d>30)lowerChange++;if(control>30)lowerControl++;if(visible)lowerVisible++;}
                    if(y>upper){if(d>30)upperChange++;if(control>30)upperControl++;if(visible)upperVisible++;}
                }
                // Compare exact phase against itself as a control, then against a second phase.
                // Require visible canopy and bark, many genuinely changed canopy pixels, and no significant extra bark motion.
                bool pass=upperVisible>100 && lowerVisible>40 && upperChange>Mathf.Max(40,upperControl*3+12)
                    && lowerChange<=lowerControl+8;
                Debug.Log($"Sector 17 woodland GPU {label}: actual shader={mats[0].shader.name}, upper visible={upperVisible}, lower visible={lowerVisible}, phase delta upper/lower={upperChange}/{lowerChange}, same-phase control upper/lower={upperControl}/{lowerControl}, pass={pass}");
                string dir=Path.Combine(Application.persistentDataPath,"PlayerCheck");
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir,"woodland-wind-"+label+"-phase0.png"),aTex.EncodeToPNG());
                File.WriteAllBytes(Path.Combine(dir,"woodland-wind-"+label+"-phase2.png"),bTex.EncodeToPNG());
                return pass;
            }
            catch(Exception e){Debug.Log("Sector 17 woodland GPU probe failed: "+e);return false;}
            finally
            {
                Shader.SetGlobalFloat("_Sector17SurveyWindProbeActive",oldActive);
                Shader.SetGlobalFloat("_Sector17SurveyWindProbeTime",oldTime);
                if(aTex)Destroy(aTex);if(bTex)Destroy(bTex);if(cTex)Destroy(cTex);
                foreach(var m in mats)if(m)Destroy(m);
                root.SetActive(false);cameraObject.SetActive(false); // Remove immediately before deferred Destroy and the next probe.
                Destroy(root);Destroy(cameraObject);
            }
        }

        // Allow the real queue to populate the field of view before inspecting its LODs.
        IEnumerator WarmForestView(Vector3 feet)
        {
            Teleport(feet,32);
            world.LoadAround(feet,true);
            for(int i=0;i<96;i++)
            {
                yield return null;
                if(i%4==0)world.LoadAround(feet,false);
                else world.TickStreamVisualFrame(feet);
            }
            Physics.SyncTransforms();
        }

        /// <summary>Isolated standalone targeted path; uses identical biome seed and world generation as the full suite.</summary>
        IEnumerator VerifyWoodlandWindOnly()
        {
            verifySketchWorld=true;verifyTerrainVersion=2;
            Begin(910172,AntiMemory,newWorld:true,respawn:true);
            var sketch=world.Sketch;
            Check(sketch!=null && world.TerrainVersion==2,"woodland wind targeted: detailed biome generation active");
            if(sketch==null)yield break;
            var core=SketchRegion.FromPixel(630,481);var forest=core;float best=-1;
            for(int j=-4;j<=4;j++)for(int i=-4;i<=4;i++)
            {
                var p=core+new Vector2(i*44,j*44);var b=sketch.BiomeWeights(p);
                if(sketch.Water(p)>-21 || sketch.Road(p)>-13 || sketch.Rail(p)>-15 || sketch.Mountain(p)>.3f)continue;
                float fitness=b.x-new Vector2(i,j).sqrMagnitude*.005f;
                if(fitness>best){best=fitness;forest=p;}
            }
            var treeView=new Vector3(forest.x,world.Height(forest.x,forest.y)+.22f,forest.y);
            bool previousRun=landscapeRun;
            landscapeRun=true;
            try
            {
                yield return WarmForestView(treeView);
                VerifyWoodlandWindGeometryAndGpu();
                var sample=Array.Find(generated.GetComponentsInChildren<FellableTree>(),t=>
                    t.Key!=null && t.Key.Contains("/canopy-v2/") && world.Coordinate(t.transform.position)==world.Coordinate(treeView)
                    && Vector3.Dot(t.transform.position-eye.transform.position,eye.transform.forward)>9 && t.GetComponentInChildren<LODGroup>());
                if(!sample){Check(false,"woodland: no visible streamed tree in the occupied cell");yield break;}
                var old=sample.GetComponentInChildren<LODGroup>();
                var collider=sample.Bark;
                pawn.rotation=Quaternion.Euler(0,212,0);
                for(int i=0;i<32;i++){world.TickStreamVisualFrame(treeView);yield return null;}
                Check(!old && sample && sample.Bark==collider && collider.enabled && collider.gameObject.activeInHierarchy,
                    "woodland: reversal releases an individual crown while keeping harvest and collision in the occupied sector");
                pawn.rotation=Quaternion.Euler(0,32,0);
                for(int i=0;i<64 && sample && !sample.GetComponentInChildren<LODGroup>();i++)
                {world.TickStreamVisualFrame(treeView);yield return null;}
                Check(sample && sample.Bark==collider && sample.GetComponentInChildren<LODGroup>(),
                    "woodland: looking back restores the crown on the same trunk");
            }
            finally{landscapeRun=previousRun;}
        }
    }
}
