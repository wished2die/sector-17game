using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyFix15ImportedAssets()
        {
            const string tag="FIX15 ASSETS: ";
            if(!SaveDisk.TestMode||started||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){Check(false,tag+"requires isolated GPU Player");yield break;}
            string evidence=Environment.GetEnvironmentVariable("SECTOR17_EVIDENCE");
            if(string.IsNullOrEmpty(evidence)){Check(false,tag+"no isolated evidence path");yield break;}
            var catalog=Fix14VegetationLibrary.Ready;
            Check(catalog&&catalog.Complete,tag+"actual imported runtime vegetation catalog");
            if(!catalog)yield break;
            int barkSets=0;
            foreach(string species in new[]{"SpruceA","PineB","Birch"}){
                int id=catalog.Id(species);Check(id>=0,tag+"catalog "+species);if(id<0)continue;
                var entry=catalog.records[id];
                bool all=true;
                for(int l=0;l<3;l++){
                    var level=entry.levels[l];
                    var mats=level.parts.SelectMany(x=>x.materials).Where(m=>m&&m.name.IndexOf("Bark",StringComparison.OrdinalIgnoreCase)>=0).Distinct().ToArray();
                    all&=mats.Length>0;
                    foreach(var material in mats){
                        foreach(string key in new[]{"_BaseColorMap","_NormalMap","_MaskMap"}){
                            var tile=material.GetTexture(key);
                            all&=tile&&tile.wrapModeU==TextureWrapMode.Repeat&&tile.wrapModeV==TextureWrapMode.Repeat&&
                                material.GetTextureScale(key)==Vector2.one&&material.GetTextureOffset(key)==Vector2.zero;
                        }
                        if(species=="Birch")all&=material.name.Contains("MAT_Birch_Bark_Fix15");
                        barkSets++;
                    }
                }
                Check(all,tag+"authored bark UV and Repeat maps at all 3 geometric LODs, no double scaling "+species);
            }
            Check(barkSets>=9,tag+"real per-level bark materials acquired "+barkSets);
            string[] ids={"S17_WoodFence","S17_SupplyCrate","S17_ConcreteBarrier","S17_CaveEntrance","S17_CaveTunnel",
                "S17_AbandonedStation","S17_MaintenanceWorkshop","S17_WatchTower"};
            int[] boxes={9,8,3,0,0,67,35,75};
            int checkedPrefabs=0;
            using(var report=new StreamWriter(Path.Combine(evidence,"worldkit-native.csv"),false)){
                report.WriteLine("prefab,lods,boxColliders,meshColliders,opaqueMaterials,worldGenerationProven");
                for(int i=0;i<ids.Length;i++){
                    var obj=Resources.Load<GameObject>("Sector17/FIX15/WorldKit/"+ids[i]);
                    Check(obj,tag+"native Resources prefab "+ids[i]);if(!obj)continue;
                    var group=obj.GetComponent<LODGroup>();var lods=group?group.GetLODs():Array.Empty<LOD>();
                    var primitive=obj.GetComponentsInChildren<BoxCollider>(true);
                    var mesh=obj.GetComponentsInChildren<MeshCollider>(true);
                    bool collision=boxes[i]>0?primitive.Length==boxes[i]&&mesh.Length==0:
                        primitive.Length==0&&mesh.Length>0&&mesh.All(x=>x.sharedMesh&&!x.convex&&!x.isTrigger&&x.gameObject.layer==8);
                    bool material=lods.Length==2&&lods.All(l=>l.renderers.Length>0&&l.renderers.All(renderer=>renderer&&
                        renderer.sharedMaterials.Length>0&&renderer.sharedMaterials.All(m=>m&&m.shader.name=="HDRP/Lit"&&!m.IsKeywordEnabled("_ALPHATEST_ON")&&
                            m.GetTexture("_BaseColorMap")&&m.GetTexture("_NormalMap")&&m.GetTexture("_MaskMap"))));
                    Check(collision&&material,tag+"actual native LOD, physical collider types and all opaque explicit HDRP maps "+ids[i]);
                    report.WriteLine($"{ids[i]},{lods.Length},{primitive.Length},{mesh.Length},{material},false");
                    checkedPrefabs++;
                }
            }
            Check(checkedPrefabs==8,tag+"all 8 world kit native prefabs");
            // This proves shipped resource bindings only, not that procedural streaming placed them in the world.
            Debug.Log("FIX15_ASSET_BINDINGS_ONLY worldPlacementRequiresSeparateFixture");
            yield return null;
        }
    }
}