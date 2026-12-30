using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string BriarDigest="CD8C7BF12808F945E864D69247BDA473A8B80443E583F41D8F61F5EB79FB32F9";
        IEnumerator VerifyBriar096()
        {
            const string tag="BRIAR096 ";
            var prevDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Briar-"+Guid.NewGuid().ToString("N"));
            string folder=Environment.GetEnvironmentVariable("SECTOR17_BRIAR_QA_OUTPUT")??Path.Combine(Application.temporaryCachePath,"PlayerCheck","Briar-captures");
            Directory.CreateDirectory(folder);
            GameObject lens=null;Mesh posed=null;Texture2D frame=null;
            bool oldPause=Time.timeScale==0;bool oldCapture=captureWeaponPose;
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                if(!OpenWildFixture(1,781433)){Check(false,tag+"created disposable game session");yield break;}
                var at=PlayerPosition+Vector3.ProjectOnPlane(eye.transform.forward,Vector3.up).normalized*4.5f;
                at.y=world.Height(at.x,at.z)+.03f;
                var profile=Array.Find(Profiles,p=>p.code=="096");
                var actor=Encounter.SpawnAt(at,"096",profile);
                var rig=actor.GetComponentInChildren<Shy096Rig>();
                Check(actor.Code=="096"&&rig&&string.Equals(rig.SkinSource,BriarDigest,StringComparison.OrdinalIgnoreCase),tag+"production encounter spawns verified CH_Briar_v2.blend geometry");
                if(!rig)yield break;
                var asset=Resources.Load<Briar096Data>(Shy096Rig.BriarKey);
                var skin=rig.GetComponent<SkinnedMeshRenderer>();var lod=rig.GetComponent<LODGroup>();var levels=lod.GetLODs();
                int tris=0;for(int i=0;i<skin.sharedMesh.subMeshCount;i++)tris+=(int)skin.sharedMesh.GetIndexCount(i)/3;
                Check(levels.Length==asset.lods.Length && levels.Length>=2 && skin.sharedMesh==asset.lods[0] && tris>10000,tag+"real source mesh with distance LODs, triangles="+tris+" levels="+levels.Length);
                int verts=skin.sharedMesh.vertexCount;
                Color32[] col=skin.sharedMesh.colors32;int variety=0;
                for(int i=1;i<col.Length;i+=13){var a=col[0];var b=col[i];if(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>28)variety++;}
                Check(col.Length==verts && variety>100 && skin.sharedMaterials.Length==5 && skin.sharedMesh.subMeshCount==5,tag+"five source surfaces plus authored vertex pigment, vertices="+verts);
                var cc=actor.GetComponent<CharacterController>();Check(cc&&Mathf.Abs(cc.height-4)<.035f && Mathf.Abs(cc.radius-Shy096Rig.BodyRadius)<.01f,tag+"production collision capsule unchanged 4m");
                posed=new Mesh();var root=rig.transform;Vector3 firstEye=Vector3.zero;float maxEyeError=0,poseSpan=0;
                foreach(Shy096Rig.Motion motion in Enum.GetValues(typeof(Shy096Rig.Motion))){
                    rig.Pose(motion,.51f,1);skin.BakeMesh(posed,true); // strip the renderer scale; transform it to world exactly once
                    var vertices=posed.vertices;
                    bool good=vertices.Length==verts;
                    float low=100,high=-100;
                    foreach(var p in vertices){
                        Vector3 worldP=skin.transform.TransformPoint(p)-root.position;
                        if((float.IsNaN(worldP.x)||float.IsInfinity(worldP.x))||(float.IsNaN(worldP.y)||float.IsInfinity(worldP.y))||(float.IsNaN(worldP.z)||float.IsInfinity(worldP.z))){good=false;break;}
                        low=Mathf.Min(low,worldP.y);high=Mathf.Max(high,worldP.y);
                    }
                    if(motion==Shy096Rig.Motion.Seated)firstEye=rig.RenderedEyes;
                    poseSpan=Mathf.Max(poseSpan,(rig.RenderedEyes-firstEye).magnitude);
                    maxEyeError=Mathf.Max(maxEyeError,(rig.RenderedEyes-rig.Eyes.position).magnitude);
                    Check(good && high>1.3f && high<4.7f && low>-.39f && low<.60f,tag+motion+" skinned vertices finite + floor/crown bounds "+low.ToString("F3")+".."+high.ToString("F3"));
                }
                Check(maxEyeError<.005f && poseSpan>.6f,tag+"visible eyes follow LOS origin in all eleven poses; worst="+maxEyeError.ToString("F5"));
                // Capture the actual imported renderer with native HDRP lighting and the real encounter actor.
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){Check(false,tag+"native graphics required");yield break;}
                lens=new GameObject("Briar verification lens");var cam=lens.AddComponent<Camera>();cam.CopyFrom(eye);cam.enabled=false;
                cam.cullingMask&=~(1<<HoldLayer);cam.allowHDR=true;cam.allowDynamicResolution=false;
                cam.usePhysicalProperties=false;cam.orthographic=false;cam.aspect=16f/10;cam.fieldOfView=38;cam.nearClipPlane=.04f;
                var hd=SectorCapture.Data(cam);SectorCapture.Data(eye).CopyTo(hd);hd.volumeAnchorOverride=cam.transform;hd.allowDynamicResolution=false;
                int w=1280,h=800;var rnd=actor.transform;
                var savedRot=rnd.rotation;captureWeaponPose=true;
                Vector3 look=Vector3.ProjectOnPlane(eye.transform.position-rnd.position,Vector3.up).normalized;
                if(look.sqrMagnitude<.1f)look=Vector3.forward;
                rnd.rotation=Quaternion.LookRotation(look);
                var named=new[]{"01-world-standing","02-world-face","03-world-pursuit","04-world-vine"};
                for(int n=0;n<named.Length;n++){
                    var mode=n==2?Shy096Rig.Motion.Pursuit:Shy096Rig.Motion.Idle;
                    rig.Pose(mode,n==2?.38f:.20f,1);
                    var center=n==1?rig.RenderedEyes-Vector3.up*.085f:rnd.position+Vector3.up*(n==2?1.8f:1.98f);
                    Vector3 local=n==3?new Vector3(1,.03f,.20f):n==1?new Vector3(.20f,.02f,1):new Vector3(n==2?-.58f:.21f,.005f,1);
                    var axis=rnd.TransformDirection(local.normalized);float distance=n==1?1.24f:n==2?6.7f:6.95f;
                    cam.transform.SetPositionAndRotation(center+axis*distance,Quaternion.LookRotation(-axis));
                    lod.ForceLOD(0);skin.updateWhenOffscreen=true;yield return null;yield return null; // let native GPU skinning publish this exact pose
                    for(int warm=0;warm<4;warm++){
                        if(frame){Destroy(frame);frame=null;}
                        frame=CleanFrame(cam,w,h);
                    }
                    File.WriteAllBytes(Path.Combine(folder,named[n]+".png"),frame.EncodeToPNG());
                    var px=frame.GetPixels32();int bad=0;foreach(var c in px)if(c.r>235&&c.b>235&&c.g<30)bad++;
                    skin.forceRenderingOff=true;var absent=CleanFrame(cam,w,h);skin.forceRenderingOff=false;
                    var bg=absent.GetPixels32();Destroy(absent);int diff=0;
                    for(int j=0;j<px.Length;j++){var a=px[j];var b=bg[j];if(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>45)diff++;}
                    Debug.Log(tag+"HDRP camera "+named[n]+" diff="+diff+" shaderErrorPixels="+bad);
                    Check(diff>w*h/150 && bad<w*h/800,tag+"visible non-magenta native GPU character in "+named[n]);
                }
                lod.ForceLOD(-1);rnd.rotation=savedRot;
                // The authored containment route must also spawn the identical new asset,
                // independently of the outdoor test spawn (no scene-only swap).
                MoveTo(Location.Vault,"briar-qa/vault");var resident=interior.Resident096;
                var residentRig=resident?resident.GetComponentInChildren<Shy096Rig>():null;
                Check(residentRig && string.Equals(residentRig.SkinSource,BriarDigest,StringComparison.OrdinalIgnoreCase) && residentRig.GetComponent<SkinnedMeshRenderer>().sharedMesh==asset.lods[0],tag+"real vault resident uses the same authored mesh");
                if(residentRig){
                    residentRig.Pose(Shy096Rig.Motion.Idle,.21f,1);
                    var axis=resident.transform.forward;var c=residentRig.RenderedEyes-Vector3.up*.10f;
                    cam.transform.SetPositionAndRotation(c+axis*1.35f,Quaternion.LookRotation(-axis));
                    if(frame)Destroy(frame);frame=CleanFrame(cam,w,h);File.WriteAllBytes(Path.Combine(folder,"05-vault-resident.png"),frame.EncodeToPNG());
                }
            }finally{
                if(frame)Destroy(frame);if(posed)Destroy(posed);if(lens)Destroy(lens);
                captureWeaponPose=oldCapture;if(started)BackToTitle();if(oldPause)Time.timeScale=0;SaveDisk.SlotTestDirectory=prevDir;
            }
        }
    }
}
