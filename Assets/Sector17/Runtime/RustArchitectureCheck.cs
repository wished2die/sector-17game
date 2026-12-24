using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        // Used exclusively by the opt-in architecture regression. Temporarily reuse
        // the already-created exact legacy palette instances for an A/B mesh build.
        // Never introduce new materials, geometry or a production settings switch.
        internal Dictionary<string,Material> ArchitectureCheckUseLegacy()
        {
            var restore=new Dictionary<string,Material>();
            var legacy=new Dictionary<int,Material>();
            foreach(var pair in palette)
                if(!pair.Key.StartsWith("architecture/",StringComparison.Ordinal)&&pair.Value)
                    legacy[pair.Value.GetInstanceID()]=pair.Value;
            foreach(var pair in palette.ToArray())
                if(pair.Key.StartsWith("architecture/",StringComparison.Ordinal)&&
                    int.TryParse(pair.Key.Substring(pair.Key.LastIndexOf('/')+1),out int id)&&legacy.TryGetValue(id,out var before))
                {restore[pair.Key]=pair.Value;palette[pair.Key]=before;}
            return restore;
        }
        internal void ArchitectureCheckRestore(Dictionary<string,Material> restore)
        {if(restore!=null)foreach(var pair in restore)palette[pair.Key]=pair.Value;}
    }

    internal sealed partial class SectorGame
    {
        const string ArchitectureProof="Rust architecture: ";
        static readonly string[] ArchitectureSemantics={"CorrugatedRust","WeatheredPlanks","CrackedConcrete","DampConcreteMoss","RustSteel","OldBrick"};
        static bool RealArchitectureMaterial(Material actual,Material source)
        {
            if(!actual||!source||!actual.shader||actual.shader.name!="HDRP/Lit"||!actual.shader.isSupported||
                !actual.IsKeywordEnabled("_NORMALMAP")||!actual.IsKeywordEnabled("_MASKMAP")||
                !actual.IsKeywordEnabled("_MAPPING_TRIPLANAR")||!actual.enableInstancing)return false;
            foreach(string k in new[]{"_BaseColorMap","_NormalMap","_MaskMap"})
            {
                var t=actual.GetTexture(k) as Texture2D;
                if(!t||t!=source.GetTexture(k)||t.width!=2048||t.height!=2048||t.mipmapCount<=1)return false;
            }
            return true;
        }
        static BoxCollider[] MainArchitectureBoxes(Transform root)
        {
            if(!root)return Array.Empty<BoxCollider>();
            var groups=root.GetComponentsInChildren<SurfaceMaterialTag>(true);
            BoxCollider[] best=Array.Empty<BoxCollider>();
            foreach(var g in groups)
            {
                if(!g||g.Material!=RustSurface.Stone)continue;
                var c=g.GetComponents<BoxCollider>();
                if(c.Length>best.Length)best=c;
            }
            return best;
        }
        static string CollisionKey(BoxCollider b)
        {
            // Generator's local collision geometry only, not translated world coordinates.
            if(!b)return "";
            var c=b.center;var s=b.size;
            return string.Format(CultureInfo.InvariantCulture,"{0:R}/{1:R}/{2:R}/{3:R}/{4:R}/{5:R}/{6}/{7}/{8}",
                c.x,c.y,c.z,s.x,s.y,s.z,b.gameObject.layer,b.isTrigger,b.enabled);
        }
        static IEnumerable<Material> ArchitectureRenderMaterials(Transform root)
        {
            if(!root)return Enumerable.Empty<Material>();
            return root.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct();
        }
        IEnumerator VerifyRustArchitecture()
        {
            const int seed=781433;
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyWorldLayoutVersion=3;verifyUrbanStyleVersion=4;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);yield return null;
            var stocks=ArchitectureSemantics.ToDictionary(s=>s,s=>Resources.Load<Material>("Sector17/RustArchitecture/"+s));
            foreach(var pair in stocks)
                Check(RealArchitectureMaterial(pair.Value,pair.Value),ArchitectureProof+"licensed 2K base/normal/mask, HDRP/Lit metre triplanar "+pair.Key);
            var plan=world.UrbanPlan;
            Check(plan!=null&&world.UrbanStyleVersion==4,ArchitectureProof+"real procedural v4 world");
            if(plan==null)yield break;

            // Prefer a crate-bearing ordinary city building, explicitly not a v4 Radtown lot.
            var candidates=plan.Buildings.Where(l=>l.City==1&&l.Crate&&!l.Dungeon&&l.Kind!=UrbanBuildingKind.Rubble&&
                !RadtownComplexGenerator.IsRadtownLot(l,seed)).OrderBy(l=>l.Id).ToArray();
            Check(candidates.Length>0,ArchitectureProof+"original non-Radtown city lot exists");
            if(candidates.Length>0)
            {
                var lot=candidates[0];var center=new Vector3(lot.Center.x,lot.Base+.015f,lot.Center.y);
                world.LoadAround(center,true);Physics.SyncTransforms();
                var audio=BuildingInteriorAudio.Active.FirstOrDefault(b=>b&&b.isActiveAndEnabled&&
                    Vector3.Distance(b.transform.position,center)<.20f&&
                    ArchitectureRenderMaterials(b.transform).Any(m=>m.name.StartsWith("Rust Architecture | ",StringComparison.Ordinal)));
                var actual=audio?audio.transform:null;
                Check(actual,ArchitectureProof+"streamed production District shell has real semantic PBR and original .53 audio zone");
                if(actual)
                {
                    var semantics=ArchitectureRenderMaterials(actual).Where(m=>m.name.StartsWith("Rust Architecture | ",StringComparison.Ordinal)).ToArray();
                    bool matched=semantics.Length>=4;
                    foreach(var m in semantics)
                    {
                        var key=ArchitectureSemantics.FirstOrDefault(s=>m.name.StartsWith("Rust Architecture | "+s+" | ",StringComparison.Ordinal));
                        matched&=key!=null&&RealArchitectureMaterial(m,stocks[key]);
                    }
                    Check(matched,ArchitectureProof+"actual rendered district slots use shared real maps and native HDRP/Lit (materials="+semantics.Length+")");
                    var boxes=MainArchitectureBoxes(actual);
                    Check(boxes.Length>6&&boxes.All(b=>b&&b.gameObject.layer==8&&!b.isTrigger&&b.enabled)&&
                        boxes.Any(b=>(b.size-new Vector3(lot.Size.x,.57f,lot.Size.y)).sqrMagnitude<.0001f),
                        ArchitectureProof+"original structural collision group and exact lot foundation bounds");
                    var crateKey="house-crate/urban-house/"+lot.City+"/"+lot.Id;
                    Check(actual.GetComponentsInChildren<Interaction>(true).Any(i=>i&&i.Key==crateKey)&&
                        Mathf.Abs(Mathf.DeltaAngle(actual.eulerAngles.y,lot.Yaw))<.1f&&Vector3.Distance(actual.position,center)<.20f,
                        ArchitectureProof+"unchanged lot origin, rotation and original chest save key");
                    Check(BuildingInteriorAudio.Active.Contains(audio)&&audio.Coverage(actual.TransformPoint(new Vector3(0,1.3f,0)))>.90f&&
                        audio.Coverage(actual.TransformPoint(new Vector3(lot.Size.x+3,1.3f,0)))==0,
                        ArchitectureProof+"production sound binder covers actual interior and excludes exterior");

                    // A/B run the very same old shell generator with the original plain
                    // palette values from the loaded lot. No synthetic reference boxes.
                    var restored=art.ArchitectureCheckUseLegacy();
                    var reference=new GameObject("QA only | exact production legacy palette A-B");
                    reference.transform.position=actual.position+Vector3.up*160f;
                    try
                    {
                        Check(restored.Count>=4,ArchitectureProof+"legacy palette reference available for independent A/B");
                        SketchUrbanArt.Build(art,reference.transform,lot.Kind,lot.Size,lot.Floors,lot.Style,true);
                        var refBoxes=MainArchitectureBoxes(reference.transform);
                        var oldMats=ArchitectureRenderMaterials(reference.transform).ToArray();
                        Check(oldMats.Length>0&&oldMats.All(m=>!m.name.StartsWith("Rust Architecture | ",StringComparison.Ordinal)),
                            ArchitectureProof+"A/B reference actually uses legacy materials, not the new palette");
                        Check(refBoxes.Length==boxes.Length&&refBoxes.Select(CollisionKey).OrderBy(k=>k,StringComparer.Ordinal)
                            .SequenceEqual(boxes.Select(CollisionKey).OrderBy(k=>k,StringComparer.Ordinal)),
                            ArchitectureProof+"A/B all "+boxes.Length+" original structural collider centers/sizes/layers/flags identical");
                        var end=reference.transform.GetChild(reference.transform.childCount-2);
                        var loot=reference.transform.GetChild(reference.transform.childCount-1);
                        var actualEntry=actual.Find(end.name);var actualLoot=actual.Find(loot.name);
                        Check(actualEntry&&actualLoot&&Vector3.Distance(end.localPosition,actualEntry.localPosition)<.001f&&
                            Vector3.Distance(loot.localPosition,actualLoot.localPosition)<.001f,
                            ArchitectureProof+"A/B original entrance and loot placement identical");
                        var legacyAudio=reference.GetComponent<BuildingInteriorAudio>();
                        Check(legacyAudio&&Mathf.Abs(legacyAudio.Coverage(reference.transform.TransformPoint(new Vector3(0,1.3f,0)))-
                            audio.Coverage(actual.TransformPoint(new Vector3(0,1.3f,0))))<.001f,
                            ArchitectureProof+"A/B .53 interior audio coverage unchanged");
                    }
                    finally{art.ArchitectureCheckRestore(restored);reference.SetActive(false);Destroy(reference);}
                }
            }

            var rad=RadtownMaterialGenerator.GetMaterials();
            Check(rad.Length==4&&RealArchitectureMaterial(rad[0],stocks["CrackedConcrete"])&&
                RealArchitectureMaterial(rad[1],stocks["RustSteel"])&&RealArchitectureMaterial(rad[2],stocks["WeatheredPlanks"])&&
                rad[3]&&rad[3].shader&&rad[3].shader.name=="Sector17/RadtownGlass",
                ArchitectureProof+"Radtown native opaque 3-slot PBR, original transparent glass retained");
            var rLots=plan.Buildings.Where(l=>l.Crate&&!l.Dungeon&&RadtownComplexGenerator.IsRadtownLot(l,seed))
                .OrderBy(l=>l.City).ThenBy(l=>l.Id).ToArray();
            Check(rLots.Length>0,ArchitectureProof+"actual Radtown urban lot exists");
            if(rLots.Length>0)
            {
                var lot=rLots[0];var center=new Vector3(lot.Center.x,lot.Base+.015f,lot.Center.y);
                world.LoadAround(center,true);Physics.SyncTransforms();
                string id="urban-house/"+lot.City+"/"+lot.Id;
                var mark=Object.FindObjectsByType<RadtownWorldMarker>(FindObjectsSortMode.None)
                    .FirstOrDefault(m=>m&&m.isActiveAndEnabled&&m.StableKey==id);
                Check(mark,ArchitectureProof+"streamed production Radtown lot "+id);
                if(mark)
                {
                    var mats=ArchitectureRenderMaterials(mark.transform).ToArray();
                    Check(rad.Take(3).Count(x=>mats.Contains(x))>=2&&
                        mats.Where(m=>rad.Take(3).Contains(m)).All(m=>m.shader.name=="HDRP/Lit"&&m.GetTexture("_NormalMap")&&m.GetTexture("_MaskMap")),
                        ArchitectureProof+"real generated Radtown opaque mesh slots use the photo PBR override");
                    var col=mark.GetComponentsInChildren<MeshCollider>(true);
                    Check(col.Length>0&&col.Any(c=>c&&c.enabled&&!c.isTrigger&&!c.convex&&c.sharedMesh&&
                        c.sharedMesh.vertexCount>0&&c.bounds.size.sqrMagnitude>.01f&&c.GetComponent<SurfaceMaterialTag>()),
                        ArchitectureProof+"Radtown physical mesh and stone surface-audio tag remain");
                    var a=mark.GetComponentsInChildren<BuildingInteriorAudio>(true);
                    Check(a.Any(x=>x&&x.isActiveAndEnabled&&BuildingInteriorAudio.Active.Contains(x))&&
                        mark.GetComponentsInChildren<Interaction>(true).Any(i=>i&&i.Key=="house-crate/"+id)&&
                        Vector3.Distance(mark.transform.position,center)<.20f,
                        ArchitectureProof+"Radtown .53 acoustic zones, actual original chest and placement remain");
                }
            }
            // Source shell prefabs were validated directly in Editor; no fake in-world placement
            // or new scenes are created merely to keep unused prefab assets in this player.
            yield return null;
        }
    }
}
