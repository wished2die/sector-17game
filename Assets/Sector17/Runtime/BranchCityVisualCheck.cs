using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Opt-in extension of the existing V6 real-world suite, after seed 781433
        // has passed its actual save/reload. Never called by normal gameplay.
        IEnumerator VerifyBranchCityVisual()
        {
            if(!verifying||!SaveDisk.TestMode||world==null||world.WorldLayoutVersion!=6||LanActive)
            { Check(false,"V6 capture requires the isolated V6 checkpoint"); yield break; }
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            { Check(false,"V6 capture requires real graphics"); yield break; }
            var oldPos=PlayerPosition;float oldYaw=yaw,oldPitch=pitch,oldClock=clock;
            int oldWeather=weatherOverride,oldMask=eye.cullingMask;
            try
            {
                clock=ShiftLength*.36f;weatherOverride=0;UpdateAmbience();
                // Not a test-stage building: look up the exact saved city parcel and
                // require the production stream to materialize its stable marker.
                foreach(int city in new[]{2,3})
                {
                    var choices=world.UrbanPlan.Buildings.Where(x=>x.City==city&&!x.Dungeon&&x.Crate)
                        .OrderByDescending(x=>x.Floors).ThenBy(x=>x.Id).ToArray();
                    Check(choices.Length>0,"V6 capture: actual city "+city+" has a non-dungeon property");
                    if(choices.Length==0)continue;
                    var lot=choices[0];
                    var center=new Vector3(lot.Center.x,lot.Base+.015f,lot.Center.y);
                    world.LoadAround(center,true);Physics.SyncTransforms();
                    string key="urban-house/"+lot.City+"/"+lot.Id;
                    var marker=UnityEngine.Object.FindObjectsByType<RadtownWorldMarker>(FindObjectsSortMode.None)
                        .FirstOrDefault(m=>m&&m.gameObject.activeInHierarchy&&m.StableKey==key);
                    Check(marker,"V6 capture: streamed production property "+key);
                    if(!marker)continue;
                    var colliders=marker.GetComponentsInChildren<Collider>();
                    var structural=colliders.OfType<MeshCollider>().Where(c=>c.enabled&&!c.isTrigger).ToArray();
                    Check(structural.Length>0&&structural.All(c=>c.gameObject.layer==8),
                        "V6 capture: real structural colliders use the F-occlusion layer");
                    var root=marker.transform;
                    var entrance=root.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="Entrance 0");
                    var leaves=root.GetComponentsInChildren<BranchDoorLeaf>();
                    Check(entrance&&leaves.Length>0,"V6 capture: actual entrance and physical leaves");
                    if(!entrance||leaves.Length==0)continue;
                    var leaf=leaves.OrderBy(d=>(d.Solid.bounds.center-entrance.position).sqrMagnitude).First();
                    var door=leaf.GetComponent<Interaction>();
                    var portal=leaf.Solid.bounds.center;
                    var inward=root.forward;
                    // Camera is the real Expedition camera and the view uses the
                    // same chunk, weather, materials and lighting as gameplay.
                    var overview=root.TransformPoint(new Vector3(-lot.Size.x*.72f,Mathf.Max(6,lot.Floors*1.7f),-lot.Size.y*.5f-15));
                    overview.y=Mathf.Max(overview.y,world.Height(overview.x,overview.z)+4);
                    Pose(overview,center+Vector3.up*(lot.Floors*1.3f));
                    eye.cullingMask=oldMask&~(1<<11);noticeUntil=0;
                    yield return SaveSettledCleanView("079-city-"+city+"-street");
                    eye.cullingMask=oldMask;
                    // Separate opt-in frame-time observation, not an FPS acceptance gate.
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-branch-city-timing")>=0){
                        var intervals=new float[32];
                        for(int f=0;f<intervals.Length;f++){yield return null;intervals[f]=Time.unscaledDeltaTime*1000;}
                        Array.Sort(intervals);
                        Debug.Log($"V6 city {city} actual frame intervals: median {intervals[16]:F2}ms, p95 {intervals[30]:F2}ms, n={intervals.Length}; no baseline or FPS guarantee");
                    }
                    var broad=root.TransformPoint(new Vector3(-lot.Size.x*1.5f,53,-67));
                    broad.y=Mathf.Max(broad.y,world.Height(broad.x,broad.z)+45);
                    Pose(broad,center+inward*36+Vector3.up*5);
                    eye.cullingMask=oldMask&~(1<<11);noticeUntil=0;
                    yield return SaveSettledCleanView("079-city-"+city+"-panorama");
                    eye.cullingMask=oldMask;
                    // Re-stream selected property because the panoramic camera moved.
                    world.LoadAround(center,true);Physics.SyncTransforms();
                    marker=UnityEngine.Object.FindObjectsByType<RadtownWorldMarker>(FindObjectsSortMode.None)
                        .FirstOrDefault(m=>m&&m.gameObject.activeInHierarchy&&m.StableKey==key);
                    if(!marker){Check(false,"V6 capture: property must re-stream for physical inspection");continue;}
                    root=marker.transform;
                    structural=root.GetComponentsInChildren<MeshCollider>().Where(c=>c.enabled&&!c.isTrigger).ToArray();
                    entrance=root.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="Entrance 0");
                    leaves=root.GetComponentsInChildren<BranchDoorLeaf>();
                    if(!entrance||leaves.Length==0){Check(false,"V6 capture: re-streamed entry must retain real leaves");continue;}
                    leaf=leaves.OrderBy(d=>(d.Solid.bounds.center-entrance.position).sqrMagnitude).First();
                    door=leaf.GetComponent<Interaction>();portal=leaf.Solid.bounds.center;inward=root.forward;
                    var groundLoot=root.GetComponentsInChildren<Interaction>()
                        .Where(a=>a&&a.Kind==ActionKind.HouseCrate&&a.transform.position.y-center.y<2.8f)
                        .OrderBy(a=>a.Key,StringComparer.Ordinal).ToArray();
                    bool wallSample=false,wallBlocked=false;
                    foreach(var chest in groundLoot){
                        var trigger=chest.GetComponent<Collider>();
                        if(!trigger)continue;
                        for(int i=0;i<16&&!wallSample;i++){
                            Vector3 probe=chest.transform.position+Quaternion.Euler(0,22.5f*i,0)*Vector3.forward*2.35f;
                            if(!Physics.Raycast(probe+Vector3.up*.4f,Vector3.down,out var floor,2.1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                                ||floor.normal.y<.8f||floor.collider is CharacterController)continue;
                            var stand=floor.point+Vector3.up*.065f;
                            if(Physics.CheckCapsule(stand+Vector3.up*.32f,stand+Vector3.up*1.46f,.29f,1<<8,QueryTriggerInteraction.Ignore))continue;
                            Teleport(stand,0);Aim(chest.transform.position);
                            var ray=new Ray(eye.transform.position,eye.transform.forward);
                            // SphereCollider.Raycast can miss if starting inside; this
                            // probe remains more than two metres away.
                            if(!trigger.Raycast(ray,out var itemHit,3.55f))continue;
                            // Independent geometry check: a real solid building mesh
                            // intersects before the target, even on a broken mask.
                            if(!structural.Any(c=>c&&c.Raycast(ray,out _,itemHit.distance-.025f)))continue;
                            wallSample=true;
                            wallBlocked=Physics.Raycast(ray,out var wallHit,3.55f,(1<<8)|(1<<HoldLayer),QueryTriggerInteraction.Collide)
                                &&structural.Contains(wallHit.collider)&&wallHit.distance<itemHit.distance&&FindInteraction(false)==null;
                        }
                        if(wallSample)break;
                    }
                    Check(wallSample&&wallBlocked,"V6 capture: real structural wall blocks gameplay FindInteraction toward an actual crate behind it");
                    // Approach from the surveyed street side. No ray through an
                    // emulated stand-in, no moving the camera independently of pawn.
                    var outside=entrance.position-inward*1.10f;
                    if(Physics.Raycast(outside+Vector3.up*1.1f,Vector3.down,out var support,3f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))outside.y=support.point.y+.065f;
                    Teleport(outside,0);Aim(portal);
                    controller.Move(Vector3.down*.12f);Aim(portal);
                    var focused=FindInteraction(false);
                    bool aimed=focused==door&&Mathf.Abs(leaf.Angle)<5;
                    Check(aimed,"V6 capture: real closed front door in the player's F ray");
                    if(!aimed)continue;
                    // Pick a frame jamb beyond the 1.2m aperture; genuine mask hit.
                    var jamb=(portal+root.right*.88f)-inward*.80f;
                    bool opaque=Physics.Raycast(jamb,inward,out var face,1.6f,1<<8,QueryTriggerInteraction.Ignore)
                        &&face.collider is MeshCollider&&face.collider.transform.IsChildOf(root);
                    Check(opaque,"V6 capture: actual wall jamb occludes the interaction layer");
                    AdvanceInteraction(focused,true,true,.02f);
                    float until=Time.unscaledTime+3;
                    while(leaf.IsMoving&&Time.unscaledTime<until)yield return null;
                    Check(!leaf.IsMoving&&Mathf.Abs(leaf.Angle)>90,
                        "V6 capture: gameplay input physically opens the real doorway");
                    if(leaf.IsMoving||Mathf.Abs(leaf.Angle)<90)continue;
                    // CharacterController travels through the opening, including
                    // the physical threshold. No teleport or disabled collider here.
                    var start=PlayerPosition;
                    for(int i=0;i<24;i++)controller.Move(inward*.125f+Vector3.down*.045f);
                    Physics.SyncTransforms();
                    bool entered=Vector3.Dot(PlayerPosition-start,inward)>2.35f&&
                        Vector3.Dot(PlayerPosition-entrance.position,inward)>.65f;
                    Check(entered,"V6 capture: real capsule enters streamed property via F");
                    if(!entered)continue;
                    Aim(PlayerPosition+inward*3+Vector3.up*1.4f);
                    eye.cullingMask=oldMask&~(1<<11);noticeUntil=0;
                    yield return SaveSettledCleanView("079-city-"+city+"-interior");
                    eye.cullingMask=oldMask;
                    // Reuse ordinary existing loot-ray/activation helper. This
                    // proves local interaction, not a walk through every room.
                    var loot=groundLoot.FirstOrDefault();
                    bool opened=loot&&LootStandingRay(loot,out var feet)&&LootActivate(loot,feet);
                    Check(opened,"V6 capture: real ground-floor crate is reachable by normal interaction");
                    if(opened){yield return CaptureFrame("079-city-"+city+"-loot");Open(null);}
                    Debug.Log("V6 visual proof | "+key+" | "+lot.Kind+" | parcel "+lot.Size+" | floors="+lot.Floors);
                }
            }
            finally
            {
                if(panel!=null)Open(null);
                eye.cullingMask=oldMask;clock=oldClock;weatherOverride=oldWeather;
                world.LoadAround(oldPos,true);Physics.SyncTransforms();
                Teleport(oldPos,oldYaw);pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                UpdateAmbience();
            }

            void Aim(Vector3 look)
            {
                var dir=look-eye.transform.position;
                yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
                pawn.rotation=Quaternion.Euler(0,yaw,0);
                pitch=-Mathf.Atan2(dir.y,new Vector2(dir.x,dir.z).magnitude)*Mathf.Rad2Deg;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                Physics.SyncTransforms();PoseHeldHand(0);
            }
            void Pose(Vector3 pos,Vector3 look)
            {
                world.LoadAround(pos,true);Physics.SyncTransforms();
                Teleport(pos,0);Aim(look);
            }
        }
    }
}
