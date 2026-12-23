using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Only reached via -sector17-check -sector17-radtown-only (isolated test saves).
        IEnumerator VerifyRadtownWorld()
        {
            const int key=781433;
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyWorldLayoutVersion=3;verifyUrbanStyleVersion=3;
            Begin(key,AntiMemory,newWorld:true,respawn:true);
            var prior=world.UrbanPlan.Buildings.ToArray();
            bool written=SaveDisk.Write(state);
            verifyUrbanStyleVersion=4;
            Begin(key,-1,respawn:true);
            Check(written && state.urbanStyleVersion==3 && world.UrbanStyleVersion==3 &&
                !world.RtDirectory(world.Base).Entries.Keys.Any(k=>k.StartsWith("rt_annex_",StringComparison.Ordinal)),
                "Radtown: disk reload keeps 0.18 urban style and omits v4 annexes");
            yield return null;
            Begin(key,AntiMemory,newWorld:true,respawn:true);
            yield return null;
            var urban=world.UrbanPlan.Buildings;
            Check(state.urbanStyleVersion==4 && world.UrbanStyleVersion==4 &&
                SameV3Lots(prior,urban,true,out _),"Radtown: v4 selects the new geometry without shifting original lots and IDs");
            var directory=world.RtDirectory(world.Base);
            var annexes=directory.Entries.Values.Where(e=>e.Id.StartsWith("rt_annex_",StringComparison.Ordinal))
                .OrderBy(e=>e.Id,StringComparer.Ordinal).ToList();
            Check(annexes.Count>0 && directory.Entries.ContainsKey("rt_city_1") && directory.Entries.ContainsKey("rt_city_3"),
                "Radtown: only surveyed annexes are exposed alongside legacy RT addresses; count="+annexes.Count);
            var themes=world.RadtownThemeCount;
            Check(themes==4,"Radtown: all four kinds have real surveyed and addressable sites; themes="+themes);
            bool AnyNewMaterial(Transform root){
                var ms=RadtownMaterialGenerator.GetMaterials();
                return root && root.GetComponentsInChildren<MeshRenderer>().Any(r=>r.sharedMaterials.Any(m=>m && ms.Contains(m) && m.shader && m.shader.isSupported));
            }
            IEnumerator Shot(Vector3 position,Vector3 look,string name){
                // Place the physical player; the verification camera does not construct an independent copy of the scene.
                world.LoadAround(position,true);Physics.SyncTransforms();
                var dir=(look-position).normalized;
                Teleport(position,Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg);
                dir=(look-eye.transform.position).normalized;
                pitch=-Mathf.Asin(Mathf.Clamp(dir.y,-1,1))*Mathf.Rad2Deg;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                noticeUntil=0;weatherOverride=0;clock=ShiftLength*.36f;UpdateAmbience();PoseHeldHand(0);
                // Exclude the dedicated first-person model from architecture proof images only.
                int oldMask=eye.cullingMask;eye.cullingMask=oldMask & ~(1<<11);
                try{yield return SaveSettledCleanView(name);}finally{eye.cullingMask=oldMask;}
            }
            if(annexes.Count>0){
                var rt=annexes.FirstOrDefault(e=>e.Label.StartsWith(RadtownComplexGenerator.Label(RadtownComplexKind.Factory),StringComparison.Ordinal))??annexes[0];world.LoadAround(rt.Approach,true);Physics.SyncTransforms();
                var near=UnityEngine.Object.FindObjectsByType<RadtownWorldMarker>(FindObjectsSortMode.None)
                    .Where(m=>m && m.isActiveAndEnabled && m.StableKey!=null && m.StableKey.StartsWith("radtown-v4/",StringComparison.Ordinal))
                    .OrderBy(m=>(m.transform.position-rt.Position).sqrMagnitude).FirstOrDefault();
                Check(near && AnyNewMaterial(near.transform),"Radtown: a real streamed annex at its catalog destination uses the production shader");
                if(near){
                    var crates=near.GetComponentsInChildren<Interaction>().Where(x=>x.Key!=null && x.Key.StartsWith("house-crate/"+near.StableKey+"/",StringComparison.Ordinal)).ToArray();
                    Check(crates.Length>0 && crates.Select(c=>c.Key).Distinct().Count()==crates.Length,
                        "Radtown: actual interactable annex crates have unique stable save keys; count="+crates.Length);
                    var pos=rt.Approach+new Vector3(-9,6.6f,-11);
                    pos.y=Mathf.Max(pos.y,world.Height(pos.x,pos.z)+3.6f);
                    yield return Shot(pos,rt.Position+Vector3.up*2.7f,"03-radtown-complex");
                    Check(near.HasStairView,"Radtown: streamed complex exposes the real multi-floor stair route");
                    if(near.HasStairView)yield return Shot(near.StairFeet,near.StairLook,"05-radtown-stairwell");
                }
            }
            var lots=urban.Where(t=>t.Crate && !t.Dungeon && RadtownComplexGenerator.IsRadtownLot(t,key))
                .OrderBy(t=>t.Kind==UrbanBuildingKind.Office || t.Kind==UrbanBuildingKind.School ? 0 : 1).ThenBy(t=>t.City).ThenBy(t=>t.Id).ToArray();
            Check(lots.Length>0,"Radtown: v4 planner selects accessible city lots with existing chest keys");
            if(lots.Length>0){
                var t=lots[0];var center=new Vector3(t.Center.x,t.Base,t.Center.y);
                world.LoadAround(center,true);Physics.SyncTransforms();
                string id="urban-house/"+t.City+"/"+t.Id;
                var m=UnityEngine.Object.FindObjectsByType<RadtownWorldMarker>(FindObjectsSortMode.None)
                    .FirstOrDefault(v=>v && v.isActiveAndEnabled && v.StableKey==id);
                Check(m && AnyNewMaterial(m.transform) && m.GetComponentsInChildren<Interaction>().Any(v=>v.Key=="house-crate/"+id),
                    "Radtown: streamed city shell contains the original functional chest "+id);
                if(m){
                    if(t.Kind==UrbanBuildingKind.Office || t.Kind==UrbanBuildingKind.School){
                        var detail=m.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f=>f.sharedMesh && f.sharedMesh.name=="Radtown | architectural silhouette");
                        Check(detail && detail.sharedMesh.vertexCount>150 && detail.sharedMesh.subMeshCount==4,
                            "Radtown: real administrative lot contains extruded roof signage and the portico batch");
                    }
                    var local=new Vector3(-t.Size.x*.46f,2.1f,-t.Size.y*.5f-5.8f);
                    var pos=m.transform.TransformPoint(local);pos.y=Mathf.Max(pos.y,world.Height(pos.x,pos.z)+1.4f);
                    yield return Shot(pos,m.transform.TransformPoint(new Vector3(t.Size.x*.16f,4.1f,-t.Size.y*.46f)),"04-radtown-city");
                }
            }
            Debug.Log("Radtown: final world seed "+key+", annex RT destinations "+annexes.Count+", eligible chest lots "+lots.Length);
        }
    }
}
