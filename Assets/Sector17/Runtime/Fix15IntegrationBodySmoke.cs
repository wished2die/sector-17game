using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // QA only: preserve the *rendered frame* skin, projection, bone palette and
        // material state for the two confirmed visual failures. No gameplay or asset
        // changes, and no per-frame mesh allocation during ordinary play.
        void DumpFix15NativeBody(string path,ExpeditionFirstPersonParts parts,Animator anim)
        {
            using(var output=new BinaryWriter(File.Create(path))){
                void Vec(Vector3 v){output.Write(v.x);output.Write(v.y);output.Write(v.z);}
                void Mat(Matrix4x4 m){for(int row=0;row<4;row++)for(int col=0;col<4;col++)output.Write(m[row,col]);}
                float Prop(Material m,string key)=>m&&m.HasProperty(key)?m.GetFloat(key):float.NaN;
                output.Write("FIX15_BODY_NATIVE_V1");output.Write(Time.frameCount);
                output.Write(eye.pixelWidth);output.Write(eye.pixelHeight);
                output.Write(eye.nearClipPlane);output.Write(eye.farClipPlane);
                Mat(eye.worldToCameraMatrix);Mat(eye.projectionMatrix);Mat(pawn.localToWorldMatrix);
                var original=dWorld.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                SkinnedMeshRenderer source=null;
                foreach(var candidate in original)if(candidate.name=="Body_Mesh"){source=candidate;break;}
                if(!source||!parts.Legs)throw new InvalidOperationException("Missing actual original/local body");
                foreach(var r in new[]{parts.Legs,source}){
                    output.Write(r.name);output.Write(r.sharedMesh.name);
                    output.Write(r.enabled);output.Write(r.forceRenderingOff);output.Write(r.gameObject.layer);
                    Mat(r.localToWorldMatrix);output.Write(r.rootBone?r.rootBone.name:"");
                    // BakeMesh(false) returns local vertices, including current
                    // post-Animator/IK deformation. Do not apply scale twice.
                    var baked=new Mesh();
                    try{
                        r.BakeMesh(baked,false);
                        var vs=baked.vertices;
                        output.Write(vs.Length);
                        foreach(var v in vs){
                            Vec(v);
                            // Baked vertices are already in metre scale for this skin; only rotate + translate.
                            Vector3 world=r.transform.position+r.transform.rotation*v;
                            Vec(eye.WorldToViewportPoint(world));
                            Vec(pawn.InverseTransformPoint(world));
                        }
                        var mats=r.sharedMaterials;
                        output.Write(baked.subMeshCount);
                        for(int i=0;i<baked.subMeshCount;i++){
                            var m=i<mats.Length?mats[i]:null;
                            output.Write(m?m.name:"");output.Write(m&&m.shader?m.shader.name:"");
                            output.Write(Prop(m,"_CullMode"));output.Write(Prop(m,"_CullModeForward"));
                            output.Write(Prop(m,"_DoubleSidedEnable"));output.Write(Prop(m,"_AlphaCutoffEnable"));
                            output.Write(Prop(m,"_SurfaceType"));output.Write(Prop(m,"_ZWrite"));
                            var tri=baked.GetTriangles(i);
                            output.Write(tri.Length);foreach(var idx in tri)output.Write(idx);
                        }
                    }finally{Destroy(baked);}
                    var bones=r.bones;output.Write(bones.Length);
                    foreach(var b in bones){
                        output.Write(b?b.name:"");Mat(b?b.localToWorldMatrix:Matrix4x4.identity);
                    }
                    // Shared Mesh readability varies with import settings. A
                    // successful baked capture is still usable even without weights.
                    bool readable=r.sharedMesh.isReadable;output.Write(readable);
                    if(readable){
                        var bind=r.sharedMesh.bindposes;output.Write(bind.Length);foreach(var m in bind)Mat(m);
                        var weights=r.sharedMesh.boneWeights;output.Write(weights.Length);
                        foreach(var w in weights){
                            output.Write(w.boneIndex0);output.Write(w.weight0);output.Write(w.boneIndex1);output.Write(w.weight1);
                            output.Write(w.boneIndex2);output.Write(w.weight2);output.Write(w.boneIndex3);output.Write(w.weight3);
                        }
                    }
                }
                // Independent source/replica joint positions for classification.
                var joints=new[]{HumanBodyBones.Hips,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,
                    HumanBodyBones.LeftFoot,HumanBodyBones.LeftToes,HumanBodyBones.RightUpperLeg,
                    HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot,HumanBodyBones.RightToes};
                output.Write(joints.Length);
                foreach(var joint in joints){
                    var b=anim.GetBoneTransform(joint);var local=parts.LocalLegJointForCheck(b);
                    output.Write(joint.ToString());output.Write(b&&local);
                    if(b&&local){
                        Vec(pawn.InverseTransformPoint(b.position));Vec(pawn.InverseTransformPoint(local.position));
                        Vec(eye.WorldToViewportPoint(local.position));
                    }
                }
            }
        }
        // Candidate-only native proof. Uses the real local rig and movement; no asset creation.
        IEnumerator VerifyFix15SafeBody()
        {
            const string tag="FIX15 BODY: ";
            if(!SaveDisk.TestMode||started||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){
                Check(false,tag+"requires an isolated native GPU Player");yield break;
            }
            string outDir=Environment.GetEnvironmentVariable("SECTOR17_EVIDENCE");
            if(string.IsNullOrEmpty(outDir)){Check(false,tag+"missing isolated evidence path");yield break;}
            string evidence=Path.Combine(outDir,"Body");
            Directory.CreateDirectory(evidence);
            string prior=SaveDisk.SlotTestDirectory;
            bool oldRun=landscapeRun,oldHidden=hudHidden;
            int oldRate=Time.captureFramerate;
            GameObject wall=null;
            StreamWriter csv=null;
            int frames=0,badVisual=0,idleCount=0,idleBad=0,heldCount=0,heldBad=0,airCount=0,plantedCount=0,plantedBad=0,plantedOutside=0;
            try
            {
                SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"FIX15Body-"+Guid.NewGuid().ToString("N"));
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                if(!OpenWildFixture(1,781433)){Check(false,tag+"failed isolated world");yield break;}
                landscapeRun=true;Open(null);
                if(!hudHidden)ToggleHudShortcut(true,true);
                monitor.Vhs=0;monitor.Pixels=0;nightVision=0;flashOn=false;
                weatherOverride=1;clock=.4f*ShiftLength;UpdateAmbience();
                Time.captureFramerate=30;
                // Find an actual walkable low-slope meadow, not an artificial visible floor.
                Vector2 home=FlatPoint(world.Base),site=home;
                float best=float.NegativeInfinity;
                for(int i=0;i<400;i++){
                    float a=2.39996323f*i,r=70+6*Mathf.Sqrt(i);
                    var p=home+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r;
                    if(!WorldBounds.Contains(p,30)||world.Sketch.Water(p)>-15||world.Sketch.Road(p)>-8||
                       world.Sketch.Rail(p)>-12||world.SketchUrbanObstacle(p,12)||world.SketchOccupied(p))continue;
                    float h=world.Height(p.x,p.y),rough=0;
                    foreach(var offset in new[]{new Vector2(5,0),new Vector2(-5,0),new Vector2(0,5),new Vector2(0,-5)})
                        rough+=Mathf.Abs(world.Height(p.x+offset.x,p.y+offset.y)-h);
                    float score=2*world.Sketch.BiomeWeights(p)[3]-.4f*rough;
                    if(score>best){best=score;site=p;}
                }
                Check(!float.IsNegativeInfinity(best),tag+"found actual deterministic dry ground");
                if(float.IsNegativeInfinity(best))yield break;
                Vector3 start=new Vector3(site.x,world.Height(site.x,site.y)+.11f,site.y);
                Teleport(start,0);world.LoadAround(start,true);Physics.SyncTransforms();controller.Move(Vector3.down*.24f);
                var parts=dWorld?dWorld.GetComponent<ExpeditionFirstPersonParts>():null;
                var rig=dWorld?dWorld.GetComponent<ExpeditionArmRetarget>():null;
                var anim=dWorld?dWorld.GetComponentInChildren<Animator>(true):null;
                Check(parts&&parts.Ready&&rig&&rig.ActiveHands&&anim&&controller.enabled,tag+"actual imported local rig and physical capsule");
                if(!parts||!rig||!anim)yield break;
                var hips=parts.LocalLegJointForCheck(anim.GetBoneTransform(HumanBodyBones.Hips));
                var handL=parts.LocalArmBone(anim.GetBoneTransform(HumanBodyBones.LeftHand));
                var handR=parts.LocalArmBone(anim.GetBoneTransform(HumanBodyBones.RightHand));
                if(!hips||!handL||!handR){Check(false,tag+"local bone mirror absent");yield break;}
                bool InView(Renderer r)=>r&&r.enabled&&!r.forceRenderingOff&&r.gameObject.activeInHierarchy&&
                    (eye.cullingMask&(1<<r.gameObject.layer))!=0&&r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly;
                void Equip(int item){
                    ResetStrike();stamina=MaxStamina;
                    if(item>=0)state.pack[item]=Mathf.Max(1,state.pack[item]);
                    for(int i=0;i<state.packBelt.Length;i++)if(i!=state.activeBeltSlot&&state.packBelt[i]==item+1)state.packBelt[i]=0;
                    state.packBelt[state.activeBeltSlot]=item+1;RefreshHeldItem();PoseHeldHand(0);rig.RefreshPose();parts.RefreshVisibility();
                }
                void Shot(string name){
                    var tex=ScreenCapture.CaptureScreenshotAsTexture();
                    if(!tex){Check(false,tag+"no actual backbuffer "+name);return;}
                    try{var bytes=tex.EncodeToPNG();File.WriteAllBytes(Path.Combine(evidence,name+".png"),bytes);Check(bytes.Length>1024,tag+"fresh native frame "+name);}
                    finally{Destroy(tex);}
                }
                bool Finite(Vector3 v)=>!(float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)||float.IsInfinity(v.x)||float.IsInfinity(v.y)||float.IsInfinity(v.z));
                csv=new StreamWriter(Path.Combine(evidence,"body.csv"),false);
                csv.WriteLine("cycle,phase,frame,pitch,yaw,grounded,natural,hipsY,leftDx,leftDy,leftDz,rightDx,rightDy,rightDz,wristM,rightPads,padM,leftPads,leftPadM,armsVisible,legsVisible,duplicateLegacy,travelM");
                const float dt=1f/30;
                for(int cycle=0;cycle<2;cycle++){
                    Teleport(start,0);Physics.SyncTransforms();controller.Move(Vector3.down*.24f);Equip(-1);
                    foreach(var phase in new[]{"idle","walk","backward","strafe","sprint-turn","jump-lookdown","crouch","flashlight","wall"}){
                        int length=phase=="jump-lookdown"?42:24;
                        if(phase=="flashlight"){Equip(Supplies.Flashlight);}
                        if(phase=="wall"){
                            // Isolated collision-only QA object, not a render mesh or authored world asset.
                            wall=new GameObject("FIX15 body collision fixture");wall.layer=8;
                            var forward=Vector3.ProjectOnPlane(eye.transform.forward,Vector3.up).normalized;
                            if(forward.sqrMagnitude<.1f)forward=pawn.forward;
                            wall.transform.SetPositionAndRotation(pawn.position+forward*.42f+Vector3.up*.90f,Quaternion.LookRotation(forward));
                            wall.AddComponent<BoxCollider>().size=new Vector3(3,2,.10f);
                            Physics.SyncTransforms();
                        }
                        for(int i=0;i<length;i++){
                            float t=(float)i/(length-1);bool sprint=phase=="sprint-turn";
                            bool jump=phase=="jump-lookdown"&&i==2;
                            bool grounded=SampleFootSupport();crouched=phase=="crouch"&&i>=4;
                            controller.height=crouched?1.14f:1.76f;controller.center=Vector3.up*(controller.height*.5f);
                            if(phase!="wall")yaw=phase=="sprint-turn"?Mathf.Lerp(-40,95,t):cycle*25;
                            pitch=phase=="jump-lookdown"?Mathf.Lerp(15,76,Mathf.Sin(Mathf.PI*t)):
                                phase=="crouch"?Mathf.Lerp(0,70,t):phase=="flashlight"?Mathf.Lerp(-30,60,t):phase=="wall"?8:Mathf.Lerp(0,25,t);
                            pawn.rotation=Quaternion.Euler(0,yaw,0);eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                            Vector3 direction=phase=="backward"?-pawn.forward:phase=="strafe"?pawn.right:
                                phase=="walk"||sprint||phase=="jump-lookdown"||phase=="flashlight"||phase=="wall"?pawn.forward:Vector3.zero;
                            var velocity=FootVelocity(direction,FootMoveSpeed(sprint),grounded,jump&&grounded,sprint,dt);
                            float travel=MoveOnFoot(velocity,grounded,jump&&grounded,sprint,dt);
                            UpdateFootCamera(dt,crouched?.96f:1.58f,0,sprint&&grounded,travel);
                            var local=pawn.InverseTransformDirection(velocity);
                            UpdateExpeditionLocomotion(new Vector2(local.x,local.z),controller.isGrounded,jump&&grounded,crouched,dt);
                            PoseHeldHand(HandMotion(dt,grounded,travel/dt));UpdateAmbience();
                            yield return null;
                            rig.RefreshPose();parts.RefreshVisibility();
                            yield return new WaitForEndOfFrame();
                            Vector3 l=pawn.InverseTransformDirection(handL.position-hips.position),r=pawn.InverseTransformDirection(handR.position-hips.position);
                            bool arms=InView(parts.Arms),legs=InView(parts.Legs);
                            bool duplicate=InView(handSkin.surface)||InView(leadHand.surface);
                            if(!arms||!legs||duplicate||!parts.SingleVisualSkeleton||!Finite(l)||!Finite(r))badVisual++;
                            if(!controller.isGrounded&&phase=="jump-lookdown")airCount++;
                            if(phase=="crouch"&&i>=length-3){
                                plantedCount++;
                                bool ok=parts.PlantedCrouchMetrics(out float err,out float angle,out float width);
                                if(!ok||parts.PlantedCrouchBlend<.90f||err>.035f||angle>9f||width<.22f||width>.40f)plantedBad++;
                                Debug.Log(FormattableString.Invariant($"FIX15_PLANTED_CROUCH cycle={cycle} frame={i} blend={parts.PlantedCrouchBlend:F4} heightErrorM={err:F5} restAngleDeg={angle:F3} widthM={width:F4}"));
                            }
                            if(phase!="crouch"&&parts.PlantedCrouchBlend>.001f)plantedOutside++;                            if(phase=="idle"&&i>=8){idleCount++;if(!rig.NaturalEmptyPose||Mathf.Abs(l.y)>.25f||Mathf.Abs(r.y)>.25f||Mathf.Abs(l.z)>.25f||Mathf.Abs(r.z)>.25f)idleBad++;}
                            if((phase=="flashlight"||phase=="wall")&&i>=6){
                                heldCount++;
                                float padLimit=.012f*Mathf.Max(.001f,Mathf.Abs(freePalm.lossyScale.x));
                                if(rig.NaturalEmptyPose||rig.RightGripError>.012f||rig.RightPadContacts<2||
                                   float.IsNaN(rig.RightPadContactError)||rig.RightPadContactError>padLimit)heldBad++;
                            }
                            csv.WriteLine(FormattableString.Invariant($"{cycle},{phase},{i},{pitch:F3},{yaw:F3},{controller.isGrounded},{rig.NaturalEmptyPose},{pawn.InverseTransformPoint(hips.position).y:F4},{l.x:F4},{l.y:F4},{l.z:F4},{r.x:F4},{r.y:F4},{r.z:F4},{rig.RightGripError:F5},{rig.RightPadContacts},{rig.RightPadContactError:F5},{rig.LeftPadContacts},{rig.LeftPadContactError:F5},{arms},{legs},{duplicate},{travel:F4}"));
                            frames++;
                            if(i==length/2||(phase=="crouch"&&i==length-1)){
                                string shotName=$"{cycle}-{phase}"+(i==length-1?"-lookdown":"");
                                Shot(shotName);
                                if(phase=="crouch"||phase=="jump-lookdown"){
                                    try{
                                        DumpFix15NativeBody(Path.Combine(evidence,shotName+".bodygeom"),parts,anim);
                                        Check(true,tag+"native skinned geometry "+shotName);
                                    }catch(Exception e){Check(false,tag+"native geometry dump "+shotName+": "+e.Message);}
                                }
                            }
                        }
                        if(wall){Destroy(wall);wall=null;}
                    }
                }
                csv.Flush();
                Check(frames>=450&&idleCount>=20&&heldCount>=40,tag+"two complete independent movement/tilt and hand cycles");
                Check(badVisual==0,tag+"visible arm/leg mirror without duplicate legacy skin or non-finite joints: "+badVisual);
                Check(idleBad==0,tag+"resting local mirrored wrists near pelvis, not permanent fist guard: "+idleBad+"/"+idleCount);
                Check(heldBad==0,tag+"safe flashlight grip follows object, measured native pad contact and wrist error: "+heldBad+"/"+heldCount);
                Check(airCount>=4,tag+"actual airborne frames with downward camera: "+airCount);
                Check(plantedCount==6&&plantedBad==0&&plantedOutside==0,tag+"settled grounded crouch ankle height/rest rotation/bilateral width, no correction outside crouch: "+plantedBad+"/"+plantedCount+" outside="+plantedOutside);
                Debug.Log($"FIX15_BODY_TELEMETRY frames={frames} idle={idleCount} idleBad={idleBad} held={heldCount} heldBad={heldBad} air={airCount} badVisual={badVisual} planted={plantedCount} plantedBad={plantedBad} plantedOutside={plantedOutside}");
            }
            finally{
                csv?.Dispose();if(wall)Destroy(wall);Time.captureFramerate=oldRate;landscapeRun=oldRun;
                if(hudHidden!=oldHidden){hudHidden=oldHidden;if(monitor)monitor.HudHidden=oldHidden;}
                SaveDisk.SlotTestDirectory=prior;
            }
        }
    }
}