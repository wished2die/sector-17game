using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    // Called only by the explicit isolated Rust-player check. Never samples desktop or microphone.
    public sealed partial class RustEnvironmentRange
    {
        string survivorEvidenceFolder;

        static SkinnedMeshRenderer Part077(GameObject root,string key)
        {
            foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(r.name==key || (r.sharedMesh && r.sharedMesh.name==key))return r;
            return null;
        }
        static bool Map077(Material m,string slot)
        {
            var t=m.HasProperty(slot)?m.GetTexture(slot):null;
            return t && t.width==2048 && t.height==2048;
        }
        void AuditSurvivor077(RustPlayerController p,Action<bool,string> check)
        {
            var a=p.Animator;var head=Part077(p.Visual,"Head_Mesh");
            var body=Part077(p.Visual,"Body_Mesh");var arms=Part077(p.Visual,"Arms_Mesh");
            check(head&&body&&arms&&head==p.Head&&head!=arms&&body!=arms,"077 separately skinned head, arms and body are actually bound");
            var mats=new HashSet<Material>();long triangles=0;
            foreach(var r in p.Visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(!r.enabled||!r.sharedMesh)continue;
                var mesh=r.sharedMesh;
                for(int s=0;s<mesh.subMeshCount;s++)
                    if(mesh.GetTopology(s)==MeshTopology.Triangles)triangles+=mesh.GetIndexCount(s)/3;
                foreach(var m in r.sharedMaterials)mats.Add(m);
            }
            check(triangles>=30000&&triangles<=60000,"077 rendered geometry "+triangles+" triangles (budget 30k-60k)");
            bool valid=mats.Count>0;
            foreach(var m in mats)
            {
                bool ok=m&&m.shader&&m.shader.name=="HDRP/Lit"&&Map077(m,"_BaseColorMap")&&Map077(m,"_NormalMap")&&Map077(m,"_MaskMap")&&
                    m.HasProperty("_NormalScale")&&Mathf.Abs(m.GetFloat("_NormalScale")-1.2f)<.015f;
                valid&=ok;if(!ok)Debug.LogWarning("077 material audit failed: "+(m?m.name:"null slot"));
            }
            check(valid,"077 all visible skin, clothing and equipment slots have HDRP Lit/2K albedo, normal 1.2 and mask maps ("+mats.Count+")");
            bool human=a&&a.avatar&&a.avatar.isHuman&&a.avatar.isValid;
            check(human,"077 valid Humanoid avatar");
            if(human)
            {
                var mapped=new HashSet<Transform>();
                for(int i=(int)HumanBodyBones.LeftThumbProximal;i<=(int)HumanBodyBones.RightLittleDistal;i++)
                {var b=a.GetBoneTransform((HumanBodyBones)i);if(b)mapped.Add(b);}
                check(mapped.Count==30,"077 distinct mapped anatomical finger bones "+mapped.Count+"/30");
                foreach(var b in new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Head,HumanBodyBones.LeftUpperArm,
                    HumanBodyBones.RightUpperArm,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot})
                    check(a.GetBoneTransform(b)!=null,"077 Humanoid mapping "+b);
                var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if(a.runtimeAnimatorController)foreach(var clip in a.runtimeAnimatorController.animationClips)
                    if(clip&&clip.length>.05f&&!clip.empty)names.Add(clip.name);
                foreach(var clip in new[]{"Idle_relaxed","Walk_forwards","Run_jog_forwards","Idle_crouching","Jump_in_the_air","Idle_sitting"})
                    check(names.Contains(clip),"077 authored controller clip "+clip);
            }
            // Measure actual imported geometry in its serialized neutral pose, not animation/collider bounds.
            var prefab=Resources.Load<GameObject>("Sector17/RustPlayer");
            var source=prefab?prefab.GetComponent<RustPlayerController>():null;
            if(!source||!source.Visual){check(false,"077 serialized visual source missing");return;}
            var staging=new GameObject("077 non-rendered bind-pose inspection");staging.SetActive(false);
            var vertices=new List<Vector3>();var baked=new Mesh();
            try
            {
                var copy=Instantiate(source.Visual,staging.transform,false);
                float low=float.PositiveInfinity,high=float.NegativeInfinity;
                foreach(var r in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!r.enabled||!r.sharedMesh)continue;
                    r.BakeMesh(baked,true);baked.GetVertices(vertices);
                    foreach(var v in vertices){float y=r.transform.TransformPoint(v).y;low=Mathf.Min(low,y);high=Mathf.Max(high,y);}
                }
                check(Mathf.Abs((high-low)-1.80f)<=.0051f,"077 unanimated baked visual height "+(high-low).ToString("F4")+" m");
            }
            finally{Destroy(baked);Destroy(staging);}
        }

        static bool InFrame077(Camera c,Transform t)
        {
            if(!t)return false;var s=c.WorldToViewportPoint(t.position);
            return s.z>c.nearClipPlane&&s.x>.01f&&s.x<.99f&&s.y>.01f&&s.y<.99f;
        }
        IEnumerator CaptureSurvivor077(RustPlayerController p,bool seated,Action<bool,string> check)
        {
            if(Application.isBatchMode||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {check(false,"077 real Game render context required");yield break;}
            if(p.Vehicle.Driving!=seated){check(false,"077 wrong actual seat occupancy");yield break;}
            var c=p.View;var a=p.Animator;if(!c||!a||!a.isHuman){check(false,"077 valid gameplay camera/animator required");yield break;}
            bool prevThird=p.ThirdPerson,lamps=seated&&pickup.HeadlightsOn;
            float oldPitch=Mathf.DeltaAngle(0,c.transform.eulerAngles.x);
            Vector3 oldPosition=p.transform.position;float oldYaw=p.transform.eulerAngles.y;bool movedForFire=false;
            if(!seated&&fireRig&&terrain)
            {
                // Stay within the real heat radius but leave the harsh immediate light spill. The gameplay camera,
                // fire and character are unchanged; locate a genuinely traversable nearby spot.
                Vector3 outward=Vector3.ProjectOnPlane(oldPosition-fireRig.transform.position,Vector3.up).normalized;
                if(outward.sqrMagnitude>.5f)
                {
                    var spot=fireRig.transform.position+outward*3.5f;
                    spot.y=terrain.SampleHeight(spot)+terrain.transform.position.y+.09f;
                    if(p.InRange(spot)&&!Physics.CheckCapsule(spot+Vector3.up*.39f,spot+Vector3.up*1.45f,.34f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    {
                        p.Warp(spot,Mathf.Atan2(-outward.x,-outward.z)*Mathf.Rad2Deg);movedForFire=true;
                    }
                }
            }
            if(prevThird!=seated)p.ToggleView();
            if(seated&&!lamps)pickup.ToggleHeadlights();
            // The same look API and camera as gameplay. An oblique driver's-side view avoids the closed tailgate.
            float dy=seated?0:oldPitch-66f,dx=seated?103:0;
            p.Step(new RustPlayerInput{Look=new Vector2(dx,dy)},.025f);
            try
            {
                float until=Time.realtimeSinceStartup+(seated?2.2f:3.0f);
                while(Time.realtimeSinceStartup<until){p.Step(default,Mathf.Clamp(Time.deltaTime,.005f,.05f));yield return null;}
                yield return new WaitForEndOfFrame();
                var h=a.GetBoneTransform(HumanBodyBones.Head);var left=a.GetBoneTransform(HumanBodyBones.LeftHand);
                var right=a.GetBoneTransform(HumanBodyBones.RightHand);
                bool headIncluded=p.Head&&(c.cullingMask&(1<<p.Head.gameObject.layer))!=0;
                bool partVisible(string part){var r=Part077(p.Visual,part);return r&&r.enabled&&r.gameObject.activeInHierarchy&&!r.forceRenderingOff&&
                    (c.cullingMask&(1<<r.gameObject.layer))!=0&&GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(c),r.bounds);}
                if(seated)
                {
                    var ik=a.GetComponent<RustDriverHandIK>();
                    check(ik&&ik.IsBound&&ik.AppliedFrames>0&&ik.Weight>.8f,"077 seated IK actively drives both arms");
                    if(ik&&ik.IsBound&&left&&right)
                    {
                        float le=Vector3.Distance(left.position,ik.LeftWrist),re=Vector3.Distance(right.position,ik.RightWrist);
                        check(le<=.09f&&re<=.09f,"077 actual wrist errors vs steering-wheel grips "+le.ToString("F3")+"/"+re.ToString("F3")+" m");
                        var hips=a.GetBoneTransform(HumanBodyBones.Hips);
                        var diff=hips?pickup.transform.InverseTransformVector(hips.position-ik.SeatEye):Vector3.one*999;
                        check(Mathf.Abs(diff.x)<.45f&&diff.y<-.12f&&diff.y>-.95f&&Mathf.Abs(diff.z)<.60f,"077 pelvis below the real driver's eye inside cab");
                    }
                    var clips=a.GetCurrentAnimatorClipInfo(0);bool sits=false;
                    foreach(var info in clips)sits|=info.clip&&info.clip.name=="Idle_sitting"&&info.weight>.5f;
                    check(sits&&p.ThirdPerson&&pickup.HeadlightsOn&&headIncluded&&partVisible("Head_Mesh")&&InFrame077(c,h),"077 seated pose, head rendered in external camera, headlamps on");
                }
                else
                {
                    // The authored boot extends beyond the ankle. Test both actual ankle and toe joints,
                    // including a boot whose ankle is just below the image (the toe can still be visible).
                    bool hands=InFrame077(c,left)||InFrame077(c,right);
                    bool leftBoot=InFrame077(c,a.GetBoneTransform(HumanBodyBones.LeftFoot))||InFrame077(c,a.GetBoneTransform(HumanBodyBones.LeftToes));
                    bool rightBoot=InFrame077(c,a.GetBoneTransform(HumanBodyBones.RightFoot))||InFrame077(c,a.GetBoneTransform(HumanBodyBones.RightToes));
                    bool arms=partVisible("Arms_Mesh"),body=partVisible("Body_Mesh"),fire=p.NearFire&&fireRig&&fireRig.IsLit;
                    Debug.Log($"077 actual first person frame hands={hands}, boots={leftBoot}/{rightBoot}, arms/body={arms}/{body}, near lit fire={fire}, headIncluded={headIncluded}");
                    check(!p.ThirdPerson&&!headIncluded&&fire&&arms&&body&&hands&&(leftBoot||rightBoot),
                        "077 first-person shows actual arms/feet near burning campfire, not head");
                }
                bool rays=configuredRays&&HdrpNativeRayTracing.Enabled&&HDCamera.GetOrCreate(c).frameSettings.IsEnabled(FrameSettingsField.RayTracing);
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12)check(rays,"077 real camera uses native DX12 ray tracing");
                var tex=ScreenCapture.CaptureScreenshotAsTexture();
                if(!tex){check(false,"077 capture returned null");yield break;}
                try
                {
                    float lo=1,hi=0;
                    for(int y=1;y<20;y++)for(int x=1;x<32;x++)
                    {float v=tex.GetPixelBilinear(x/32f,y/20f).grayscale;lo=Mathf.Min(lo,v);hi=Mathf.Max(hi,v);}
                    check(hi-lo>.08f&&tex.width>=640&&tex.height>=360,"077 nonblank actual rendered Game frame "+tex.width+"x"+tex.height);
                    if(survivorEvidenceFolder==null)survivorEvidenceFolder=Path.Combine(Application.temporaryCachePath,"Sector17Survivor077",Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(survivorEvidenceFolder);
                    var path=Path.Combine(survivorEvidenceFolder,(seated?"Driver":"FirstPerson")+"-"+SystemInfo.graphicsDeviceType+".png");
                    File.WriteAllBytes(path,tex.EncodeToPNG());Debug.Log($"SURVIVOR077 GAME evidence={path} rays={rays} range={lo:F3}..{hi:F3}");
                }
                finally{Destroy(tex);}
            }
            finally
            {
                p.Step(new RustPlayerInput{Look=new Vector2(-dx,-dy)},.025f);
                if(movedForFire)p.Warp(oldPosition,oldYaw);
                if(prevThird!=p.ThirdPerson)p.ToggleView();
                if(seated&&!lamps&&pickup.HeadlightsOn)pickup.ToggleHeadlights();
            }
        }
    }
}
