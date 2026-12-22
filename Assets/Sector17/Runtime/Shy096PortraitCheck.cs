using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Product mesh and animation, rendered by an offscreen camera; does not change screen resolution,
        // UI, active camera or save. Independent of a window / WaitForEndOfFrame.
        System.Collections.IEnumerator VerifyShy096LiveSkin()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null||!verifying||!SaveDisk.TestMode)yield break;
            const int layer=30,w=144,h=172;
            var stage=new GameObject("096 two-frame live-skin studio");
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var shot=new Texture2D(w,h,TextureFormat.RGBA32,false);
            var active=RenderTexture.active;Camera cam=null;
            try{
                var profile=Array.Find(Profiles,p=>p.code=="096");
                var subject=Creature.Create(art,stage.transform,new Vector3(1800,4100,1800),"096",profile);
                var rig=subject.GetComponentInChildren<Shy096Rig>(true);
                foreach(var t in subject.GetComponentsInChildren<Transform>(true))t.gameObject.layer=layer;
                var skin=rig.GetComponent<SkinnedMeshRenderer>();
                // No static snapshot here: both reads must come from the original deforming GPU renderer.
                skin.updateWhenOffscreen=true;
                var lens=new GameObject("096 live camera");lens.transform.SetParent(stage.transform,false);
                cam=lens.AddComponent<Camera>();cam.targetTexture=rt;cam.cullingMask=1<<layer;cam.orthographic=true;
                cam.enabled=false;cam.orthographicSize=1.42f*Shy096Rig.WorldScale;cam.aspect=(float)w/h;
                cam.allowHDR=false;cam.allowMSAA=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;
                var axis=new Vector3(.26f,.03f,1).normalized;
                cam.transform.SetPositionAndRotation(rig.transform.position+(Vector3.up*1.15f+axis*4)*Shy096Rig.WorldScale,
                    Quaternion.LookRotation(-axis,Vector3.up));cam.nearClipPlane=.1f;cam.farClipPlane=8*Shy096Rig.WorldScale;
                Color32[] ReadFrame(){
                    cam.Render();var prior=RenderTexture.active;
                    try{RenderTexture.active=rt;shot.ReadPixels(new Rect(0,0,w,h),0,0);shot.Apply(false,false);return shot.GetPixels32();}
                    finally{RenderTexture.active=prior;}
                }
                rig.Pose(Shy096Rig.Motion.Idle,.5f);yield return null;yield return null;
                var idle=ReadFrame();
                rig.Pose(Shy096Rig.Motion.Distress,1.35f);yield return null;yield return null;
                var panic=ReadFrame();int changed=0,union=0;
                for(int i=0;i<idle.Length;i++){
                    bool a=idle[i].a>128,b=panic[i].a>128;if(a||b)union++;if(a!=b)changed++;
                }
                Check(union>w*h/50 && changed>union*.10f,"096 portrait: actual GPU-skinned creature changes silhouette across game frames");
            }finally{
                if(cam)cam.targetTexture=null;stage.SetActive(false);Destroy(stage);Destroy(shot);
                RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
            }
        }

        void VerifyShy096Portraits()
        {
            const string tag="096 portrait: ";
            if(!verifying||!SaveDisk.TestMode){Check(false,tag+"requires an isolated test session");return;}
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){Debug.Log("096 studio: no GPU; portraits not captured.");return;}

            const int layer=30,w=440,h=600,pad=12,total=w*3+pad*4;
            var stage=new GameObject("096 offscreen specimen studio");
            stage.transform.position=new Vector3(1800,4100,1800);
            bool originalFog=RenderSettings.fog;
            var ambient=RenderSettings.ambientLight;var ambientMode=RenderSettings.ambientMode;
            var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var shot=new Texture2D(w,h,TextureFormat.RGBA32,false);
            var sheet=new Texture2D(total,h+2*pad,TextureFormat.RGB24,false);
            var canvas=new Color32[total*(h+2*pad)];
            for(int i=0;i<canvas.Length;i++)canvas[i]=new Color32(18,23,26,255);

            var outdoorLights=FindObjectsByType<Light>(FindObjectsSortMode.None);
            var priorMasks=new int[outdoorLights.Length];
            for(int i=0;i<outdoorLights.Length;i++){
                priorMasks[i]=outdoorLights[i].cullingMask;outdoorLights[i].cullingMask&=~(1<<layer);
            }
            try{
                var profile=Array.Find(Profiles,p=>p.code=="096");
                var subject=Creature.Create(art,stage.transform,Vector3.zero,"096",profile);
                var rig=subject.GetComponentInChildren<Shy096Rig>(true);
                Check(subject.Code=="096"&&rig!=null,tag+"spawned SCP-096 uses the production articulated rig");
                if(!rig)return;
                foreach(var t in subject.GetComponentsInChildren<Transform>(true))t.gameObject.layer=layer;
                var cam=IndustrialArt.Group(stage.transform,"096 orthographic portrait lens",Vector3.zero).gameObject.AddComponent<Camera>();
                cam.enabled=false;cam.orthographic=true;cam.aspect=(float)w/h;cam.nearClipPlane=.1f;cam.farClipPlane=16;
                cam.cullingMask=1<<layer;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;
                cam.allowHDR=false;cam.allowMSAA=false;cam.targetTexture=rt;
                RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.16f,.18f,.21f);
                void Lamp(Vector3 direction,Color color,float strength){
                    var light=IndustrialArt.Group(stage.transform,"096 studio light",Vector3.zero).gameObject.AddComponent<Light>();
                    light.type=LightType.Directional;light.shadows=LightShadows.None;light.color=color;light.intensity=strength;
                    light.cullingMask=1<<layer;light.transform.rotation=Quaternion.LookRotation(direction.normalized,Vector3.up);
                }
                Lamp(new Vector3(.88f,-.58f,-.66f),new Color(.91f,.96f,1f),.62f);
                Lamp(new Vector3(-.85f,-.1f,-.55f),new Color(.78f,.87f,1f),.16f);
                Lamp(new Vector3(-.6f,-.18f,.93f),new Color(.75f,.88f,1f),.39f);

                Color32[] Draw(int column,Shy096Rig.Motion pose,float phase,Vector3 axis,bool close){
                    rig.Pose(pose,phase,1f);
                    axis.Normalize();
                    var skin=rig.GetComponent<SkinnedMeshRenderer>();
                    // Camera.Render in one frame may reuse a previous skinning upload. Bake the CURRENT
                    // production pose, then draw that very mesh, with the original material, as a still.
                    var baked=new Mesh();skin.BakeMesh(baked,true); // strip renderer scale; the child snapshot reapplies it once
                    baked.RecalculateBounds();
                    var still=new GameObject("096 posed mesh snapshot");still.layer=layer;
                    still.transform.SetParent(skin.transform,false);
                    still.AddComponent<MeshFilter>().sharedMesh=baked;
                    still.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                    bool hidden=skin.forceRenderingOff;skin.forceRenderingOff=true;
                    try{
                    cam.transform.rotation=Quaternion.LookRotation(-axis,Vector3.up);
                    Vector3 center=rig.Face.position;float extent=.5f;
                    if(close){center=rig.Face.position-Vector3.up*(.11f*Shy096Rig.WorldScale);extent=.355f*Shy096Rig.WorldScale;}
                    else{
                        // A skinned character uses conservative culling bounds for every pose. Fit this
                        // pose's actual deforming vertices instead, or the long arms make the portrait tiny.
                        float minX=float.PositiveInfinity,maxX=float.NegativeInfinity,minY=minX,maxY=maxX;
                        var matrix=still.transform.localToWorldMatrix;
                        foreach(var v in baked.vertices){
                            Vector3 d=matrix.MultiplyPoint3x4(v)-center;
                            float x=Vector3.Dot(cam.transform.right,d),y=Vector3.Dot(cam.transform.up,d);
                            minX=Mathf.Min(minX,x);maxX=Mathf.Max(maxX,x);minY=Mathf.Min(minY,y);maxY=Mathf.Max(maxY,y);
                        }
                        if(float.IsInfinity(minX))throw new InvalidOperationException("No visible skinned 096 mesh in portrait booth");
                        center+=cam.transform.right*((minX+maxX)*.5f)+cam.transform.up*((minY+maxY)*.5f);
                        extent=Mathf.Max((maxY-minY)*.5f,(maxX-minX)*.5f/cam.aspect)*1.12f;
                    }
                    cam.transform.position=center+axis*(5.2f*Shy096Rig.WorldScale);cam.orthographicSize=extent;cam.Render();
                    RenderTexture.active=rt;shot.ReadPixels(new Rect(0,0,w,h),0,0);shot.Apply(false,false);
                    var pix=shot.GetPixels32();int visible=0,lo=255,hi=0,clipped=0,washed=0,minVisibleY=h,maxVisibleY=-1;
                    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                        int i=y*w+x;var c=pix[i];int lum=(3*c.r+6*c.g+c.b)/10;
                        if(c.a>180){visible++;minVisibleY=Math.Min(minVisibleY,y);maxVisibleY=Math.Max(maxVisibleY,y);lo=Math.Min(lo,lum);hi=Math.Max(hi,lum);if(lum>246)washed++;if(x==0||x==w-1||y==0||y==h-1)clipped++;}
                        int tone=(int)(7*(float)y/h);
                        if(c.a<255){
                            int a=c.a,k=255-a;c=new Color32((byte)((c.r*a+(34+tone)*k)/255),(byte)((c.g*a+(40+tone)*k)/255),
                                (byte)((c.b*a+(43+tone)*k)/255),255);
                        }
                        canvas[(y+pad)*total+pad+column*(w+pad)+x]=c;
                    }
                    Check(visible>w*h/50&&visible<w*h*.96f&&hi-lo>20,tag+pose+" offscreen view contains a shaded visible subject");
                    Check((close||(clipped==0&&maxVisibleY-minVisibleY>h*.55f))&&washed<visible*.45f,tag+pose+" framing and skin exposure preserve detail");
                    return pix;
                    }finally{skin.forceRenderingOff=hidden;still.SetActive(false);Destroy(still);Destroy(baked);}
                }
                var idle=Draw(0,Shy096Rig.Motion.Idle,.5f,new Vector3(.29f,.07f,1),false);
                var panic=Draw(1,Shy096Rig.Motion.Distress,1.35f,new Vector3(-.37f,.10f,1),false);
                Draw(2,Shy096Rig.Motion.Pursuit,.32f,new Vector3(.25f,.025f,1),true);
                int changed=0;for(int i=0;i<idle.Length;i++)if((idle[i].a>128)!=(panic[i].a>128))changed++;
                Check(changed>w*h/100,tag+"calm and distress have visibly different silhouettes");
                sheet.SetPixels32(canvas);sheet.Apply(false,false);
                var dir=Path.Combine(Path.GetTempPath(),"Sector17-096-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
                string file=Path.Combine(dir,"SCP-096.png");File.WriteAllBytes(file,sheet.EncodeToPNG());Debug.Log("096 studio PNG: "+file);
            }finally{
                for(int i=0;i<outdoorLights.Length;i++)if(outdoorLights[i])outdoorLights[i].cullingMask=priorMasks[i];
                RenderTexture.active=active;RenderSettings.fog=originalFog;RenderSettings.ambientMode=ambientMode;RenderSettings.ambientLight=ambient;
                foreach(var cam in stage.GetComponentsInChildren<Camera>())cam.targetTexture=null;
                stage.SetActive(false);Destroy(stage);Destroy(shot);Destroy(sheet);RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
