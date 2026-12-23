using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyViewmodels(bool preview)
        {
            if (!SaveDisk.TestMode || started || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            { Check(false, "FPS checks need an isolated GPU player"); yield break; }

            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "FPS-check", preview ? "preview" : "default");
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
                    bool imported = preview || Resources.Load<GameObject>(WeaponViewmodel.Folder + code);
                    Check(imported == (bool)rig.View && activeView == rig.View, "FPS " + code + " correct source");
                    Check(held.GetComponentsInChildren<Renderer>().All(r => r.gameObject.layer == 11) &&
                        !held.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), "FPS " + code + " isolated layer");
                    if (rig.View)
                    {
                        var palm = heldSocket.TransformPoint(GripFor(item.Item).contact);
                        var left = leadPalm.TransformPoint(rig.View.SupportContact);
                        Check(Vector3.Distance(palm,rig.View.RightHandGrip.position) < .002f &&
                            Vector3.Distance(left,rig.View.LeftHandGrip.position) < .002f &&
                            Vector3.Distance(rig.Front.position,rig.View.MuzzlePoint.position) < .002f, "FPS " + code + " two grips and muzzle");
                    }

                    void Photo(string label)
                    {
                        var frame = CleanFrame(eye, 1280, 720);
                        try { File.WriteAllBytes(Path.Combine(folder, code + "-" + label + ".png"), frame.EncodeToPNG()); }
                        finally { Destroy(frame); }
                    }
                    Photo("idle");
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
                    if (rig.View && item.Family == RangedFamily.Pistol)
                        Check(brass[cases % brass.Length].Body &&
                            Vector3.Distance(brass[cases % brass.Length].Body.position, rig.View.ShellEjection.position) < .002f,
                            "FPS case starts at ejection marker");
                    var slide = rig.View ? rig.View.Slide : null;
                    var rest = slide ? slide.localPosition : Vector3.zero;
                    RangedTestWait(item.Interval * .18f);
                    PoseHeldHand(0);
                    if (preview) Check(slide && Vector3.Distance(slide.localPosition,rest) > .001f, "FPS " + code + " moving bolt");
                    RangedTestWait(.5f);
                    Check(rangedShotsFired == shots + 1 && LoadedRanged(item.Item) == item.Capacity - 1 &&
                        nextCase == cases + 1 && Voice(item).A && Voice(item).B, "FPS " + code + " fire, brass and audio");
                    RangedTestWait(item.Interval);
                    ClearEffects();
                    foreach (var trace in rangedTraces) if (trace) trace.enabled = false;
                    var magazine = rig.View ? rig.View.Magazine : null;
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
            }
            finally { captureWeaponPose = false; SaveDisk.SlotTestDirectory = prior; }
        }
    }
}
