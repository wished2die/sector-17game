using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyViewmodels()
        {
            if (!SaveDisk.TestMode || started || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            { Check(false, "FPS checks need an isolated GPU player"); yield break; }

            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "FPS-check", "default");
            Directory.CreateDirectory(folder);
            var prior = SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory = Path.Combine(Application.temporaryCachePath, "Viewmodels-" + Guid.NewGuid().ToString("N"));
            try
            {
                Begin(371924, AntiMemory, newWorld:true, respawn:true);
                Open(null);
                weatherOverride = 0;
                clock = ShiftLength * .36f;
                UpdateAmbience();
                for (int i = 0; i < 10; i++) yield return null;
                captureWeaponPose = true;
                var visual=dWorld?dWorld.GetComponent<ExpeditionArmRetarget>():null;
                var localParts=dWorld?dWorld.GetComponent<ExpeditionFirstPersonParts>():null;
                Check(localParts&&localParts.Ready&&localParts.FullPartsHiddenForEye&&localParts.LocalPartsVisible,
                    "FPS real isolated first-person skin subsets and full external actor");
                Check(RangedIconGeometry(RangedCatalog.All), "FPS switch, markers, distinct held meshes and icons across the catalogue");
                foreach (string code in new[] { "pistol_service", "sniper_field" })
                {
                    var item = RangedCatalog.All.First(w => w.Code == code);
                    RangedTestEquip(item);
                    SetLoadedRanged(item.Item, item.Capacity);
                    state.pack[item.Ammo] = 8;
                    RangedTestWait(2);
                    PoseHeldHand(0);
                    var held = heldObjects[item.Item];
                    var rig = held.GetComponent<FieldWeaponRig>();
                    // A missing prefab falls back to procedural art in play, but must fail this check.
                    Check(rig.View && activeView == rig.View && rig.View.Valid() &&
                        (item.Family != RangedFamily.Pistol || rig.View.Magazine), "FPS " + code + " default prefab active");
                    if (!rig.View) continue;
                    Check(held.GetComponentsInChildren<Renderer>().All(r => r.gameObject.layer == 11) &&
                        !held.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), "FPS " + code + " isolated layer");
                    var palm = heldSocket.TransformPoint(GripFor(item.Item).contact);
                    var support = leadPalm.TransformPoint(rig.View.SupportContact);
                    Check(Vector3.Distance(palm,rig.View.RightHandGrip.position) < .002f &&
                        Vector3.Distance(support,rig.View.LeftHandGrip.position) < .002f &&
                        Vector3.Distance(rig.Front.position,rig.View.MuzzlePoint.position) < .002f, "FPS " + code + " two grips and muzzle");

                    void Photo(string label)
                    {
                        // This fixture advances gameplay pose synchronously; apply the same
                        // actual local retarget that LateUpdate runs in a presented frame.
                        if(visual){visual.RefreshPose();Debug.Log($"FPS skin {code}/{label}: wrist R={visual.RightGripError:F4}m L={visual.LeftGripError:F4}m stretch={visual.ArmStretchError:F4}m");}
                        var frame = CleanFrame(eye, 1280, 720);
                        try { File.WriteAllBytes(Path.Combine(folder, code + "-" + label + ".png"), frame.EncodeToPNG()); }
                        finally { Destroy(frame); }
                    }
                    Photo("idle");
                    if(visual)Check(visual.ArmStretchError<.005f&&visual.RightGripError<.012f&&visual.LeftGripError<.012f,
                        "FPS "+code+" actual mirrored hands meet both grips without stretching the limbs");
                    if(code=="pistol_service"&&localParts&&localParts.Ready){
                        // Proven actual contributions of each derived renderer, not hidden
                        // body geometry. Save real camera variants for visual review.
                        localParts.DiagnosticParts(true,false);Photo("arms-only");
                        localParts.DiagnosticParts(false,true);Photo("legs-only");
                        localParts.RefreshVisibility();
                        var priorLook=eye.transform.localRotation;var priorEye=eye.transform.localPosition;
                        try{
                            eye.transform.localRotation=Quaternion.Euler(68,0,0);Photo("lookdown");
                            Check(localParts.LegClearance>.30f&&Vector3.Distance(priorEye,eye.transform.localPosition)<.001f,
                                "FPS downward clearance shifts only the real leg visual, never the interaction camera");
                        }finally{eye.transform.localRotation=priorLook;if(visual)visual.RefreshPose();}
                    }
                    var wall = new GameObject("FPS test wall") { layer = 8 };
                    wall.transform.SetPositionAndRotation(eye.transform.position + eye.transform.forward * .38f, eye.transform.rotation);
                    wall.AddComponent<BoxCollider>().size = new Vector3(3, 3, .04f);
                    Physics.SyncTransforms();
                    PoseHeldHand(0);
                    Check(eye.transform.InverseTransformPoint(rig.Front.position).z < .36f, "FPS " + code + " barrel stays clear of wall");
                    wall.SetActive(false);
                    Destroy(wall);
                    Physics.SyncTransforms();
                    RangedTestWait(.35f, aim:true);
                    PoseHeldHand(0);
                    var sight = eye.WorldToViewportPoint(rig.Sight.position);
                    Check(RangedAimBlend > .99f && Mathf.Abs(sight.x - .5f) < .01f &&
                        (item.Family == RangedFamily.Sniper || Mathf.Abs(sight.y - .5f) < .05f), "FPS " + code + " ADS");
                    if (item.Family != RangedFamily.Sniper) Photo("ads");
                    int shots = rangedShotsFired, cases = nextCase;
                    RangedTestInput(down:true, held:true, aim:true);
                    if (item.Family == RangedFamily.Pistol)
                        Check(brass[cases % brass.Length].Body &&
                            Vector3.Distance(brass[cases % brass.Length].Body.position, rig.View.ShellEjection.position) < .002f,
                            "FPS case starts at ejection marker");
                    var slide = rig.View.Slide;
                    var rest = slide ? slide.localPosition : Vector3.zero;
                    RangedTestWait(item.Interval * .18f);
                    PoseHeldHand(0);
                    Check(slide && Vector3.Distance(slide.localPosition,rest) > .001f, "FPS " + code + " moving bolt");
                    RangedTestWait(.5f);
                    Check(rangedShotsFired == shots + 1 && LoadedRanged(item.Item) == item.Capacity - 1 &&
                        nextCase == cases + 1 && Voice(item).A && Voice(item).B, "FPS " + code + " fire, brass and audio");
                    RangedTestWait(item.Interval);
                    ClearEffects();
                    foreach (var trace in rangedTraces) if (trace) trace.enabled = false;
                    var magazine = rig.View.Magazine;
                    var seated = magazine ? magazine.localPosition : Vector3.zero;
                    RangedTestInput(reload:true);
                    RangedTestWait(item.Reload * .48f);
                    PoseHeldHand(0);
                    Check(RangedReloading && manipulation.clip == Voice(item).Load, "FPS " + code + " reload and sound");
                    if (magazine)
                    {
                        var part = magazine.GetComponentInChildren<Renderer>();
                        var left = leadPalm.TransformPoint(rig.View.SupportContact);
                        Check(Vector3.Distance(magazine.localPosition,seated) > .01f &&
                            Vector3.Distance(part ? part.bounds.center : magazine.position,left) < .01f, "FPS left hand follows the magazine");
                    }
                    Photo("reload");
                    RangedTestWait(item.Reload);
                    PoseHeldHand(0);
                    if (magazine) Check(Vector3.Distance(magazine.localPosition,seated) < .001f, "FPS magazine returns to rest");
                    Check(LoadedRanged(item.Item) == item.Capacity && state.pack[item.Ammo] == 7, "FPS " + code + " ammo after reload");
                }
                RangedTestEquip(RangedCatalog.All.First(w => w.Code == "bow_hunt"));
                Check(!activeView && heldObjects[shownHeld].GetComponent<FieldWeaponRig>().HasCord, "FPS switch back to procedural archery");
                VerifyUnarmedBootView077(folder,visual,localParts);
            }
            finally { captureWeaponPose = false; SaveDisk.SlotTestDirectory = prior; }
        }

        // Real on-foot unarmed look using the existing player test input, not a second
        // camera or an isolated model render. The two hidden-leg captures reject
        // temporal background changes; actual boot-near pixels must disappear.
        void VerifyUnarmedBootView077(string folder,ExpeditionArmRetarget visual,ExpeditionFirstPersonParts parts)
        {
            if(!visual||!parts||!parts.Ready){Check(false,"FPS unarmed boot proof requires actual local skins");return;}
            int slotBefore=state.activeBeltSlot,heldBefore=HeldSupply;
            int empty=Array.FindIndex(state.packBelt,n=>n==0);
            if(empty<0)empty=(slotBefore+1)%state.packBelt.Length;
            int savedCell=state.packBelt[empty];
            float oldYaw=yaw,oldPitch=pitch;
            var oldPawnRotation=pawn.rotation;var oldEyeRotation=eye.transform.localRotation;
            var oldEyePosition=eye.transform.localPosition;
            Texture2D full=null,hiddenA=null,hiddenB=null;
            try{
                state.packBelt[empty]=0;SelectBelt(empty);RefreshHeldItem();PoseHeldHand(0);
                Check(HeldSupply<0&&!activeView,"FPS 077 unarmed stance selected through actual belt logic");
                var direction=Quaternion.Euler(76f,oldYaw,0)*Vector3.forward;
                RangedTestLook(eye.transform.position+direction*3);
                PoseHeldHand(0);visual.RefreshPose();parts.RefreshVisibility();
                var animator=dWorld.GetComponentInChildren<Animator>(true);
                const int w=1280,h=720;
                Vector3 Joint(HumanBodyBones id){
                    var original=animator?animator.GetBoneTransform(id):null;
                    var local=parts.LocalLegJointForCheck(original);
                    return local?eye.WorldToViewportPoint(local.position):new Vector3(-1,-1,-1);
                }
                var lf=Joint(HumanBodyBones.LeftFoot);var lt=Joint(HumanBodyBones.LeftToes);
                var rf=Joint(HumanBodyBones.RightFoot);var rt=Joint(HumanBodyBones.RightToes);
                full=CleanFrame(eye,w,h);
                File.WriteAllBytes(Path.Combine(folder,"unarmed-lookdown-76.png"),full.EncodeToPNG());
                parts.DiagnosticParts(true,false);
                hiddenA=CleanFrame(eye,w,h);hiddenB=CleanFrame(eye,w,h);
                File.WriteAllBytes(Path.Combine(folder,"unarmed-lookdown-76-without-legs.png"),hiddenA.EncodeToPNG());
                var f=full.GetPixels32();var a=hiddenA.GetPixels32();var b=hiddenB.GetPixels32();
                int D(Color32 c,Color32 d)=>Mathf.Max(Mathf.Abs(c.r-d.r),Mathf.Max(Mathf.Abs(c.g-d.g),Mathf.Abs(c.b-d.b)));
                bool InFrame(Vector3 q)=>q.z>eye.nearClipPlane&&q.x>0&&q.x<1&&q.y>0&&q.y<1;
                int BootPixels(Vector3 q){
                    if(!InFrame(q))return 0;
                    int x=Mathf.RoundToInt(q.x*(w-1)),y=Mathf.RoundToInt(q.y*(h-1)),hits=0;
                    for(int yy=Mathf.Max(0,y-34);yy<=Mathf.Min(h-1,y+34);yy+=2)
                    for(int xx=Mathf.Max(0,x-34);xx<=Mathf.Min(w-1,x+34);xx+=2){
                        int i=yy*w+xx,background=D(a[i],b[i]);
                        if(Mathf.Min(D(f[i],a[i]),D(f[i],b[i]))>16+Mathf.Min(120,background*2))hits++;
                    }
                    return hits;
                }
                int left=Mathf.Max(BootPixels(lf),BootPixels(lt)),right=Mathf.Max(BootPixels(rf),BootPixels(rt));
                bool actualFoot=left>=20||right>=20;
                Debug.Log($"FPS 077 unarmed boots left joint={InFrame(lf)||InFrame(lt)} visible samples={left}; right joint={InFrame(rf)||InFrame(rt)} visible samples={right}; clearance={parts.LegClearance:F3}m");
                Check(actualFoot&&parts.LegClearance>.40f&&Vector3.Distance(oldEyePosition,eye.transform.localPosition)<.001f,
                    "FPS 077 steep unarmed view contains actual mirrored boot pixels (legs-hidden comparison), camera unchanged");
            }finally{
                if(full)Destroy(full);if(hiddenA)Destroy(hiddenA);if(hiddenB)Destroy(hiddenB);
                state.packBelt[empty]=savedCell;SelectBelt(slotBefore);RefreshHeldItem();
                yaw=oldYaw;pitch=oldPitch;pawn.rotation=oldPawnRotation;eye.transform.localRotation=oldEyeRotation;eye.transform.localPosition=oldEyePosition;
                PoseHeldHand(0);visual.RefreshPose();parts.RefreshVisibility();
                Check(HeldSupply==heldBefore&&state.activeBeltSlot==slotBefore,"FPS 077 boot proof restores real held item, belt slot and view");
            }
        }
    }
}
