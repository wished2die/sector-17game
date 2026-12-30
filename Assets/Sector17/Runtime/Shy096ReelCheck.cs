using System;
using System.IO;
using UnityEngine;
using Move096=Sector17.Shy096Rig.Motion;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Optional isolated capture. Run with -sector17-check -sector17-096-reel.
        // Evaluate each actual pose at a fixed timestep, independent of player frame rate.
        void Render096Reel(){
            const int layer=30,width=1152,height=648,fps=24;
            if(!verifying||!SaveDisk.TestMode)return;
            var dir=Path.Combine(Path.GetTempPath(),"Reel");
            Directory.CreateDirectory(dir);
            var stage=new GameObject("B3 | 096 motion study").transform;
            stage.position=new Vector3(0,600,0);
            stage.localScale=Vector3.one*Shy096Rig.WorldScale; // scale the studio set, lights and framing, not the actor twice
            var prior=RenderTexture.active;
            var fog=RenderSettings.fog;var ambient=RenderSettings.ambientLight;
            var oldMode=RenderSettings.ambientMode;
            int pixelLights=QualitySettings.pixelLightCount;
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,2);
            var shot=new Texture2D(width,height,TextureFormat.RGB24,false);
            var posed=new Mesh();posed.MarkDynamic();
            Camera cam=null;
            try{
                Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
                RenderSettings.fog=false;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.21f,.226f,.26f);
                QualitySettings.pixelLightCount=8;
                var subject=Creature.Create(art,stage,Vector3.down*.03f,"096",Array.Find(Profiles,p=>p.code=="096"));
                subject.transform.localScale=Vector3.one/Shy096Rig.WorldScale;
                var rig=subject.GetComponentInChildren<Shy096Rig>();
                var skin=rig.GetComponent<SkinnedMeshRenderer>();skin.forceRenderingOff=true;
                var view=IndustrialArt.Group(rig.transform,"096 skin sample",Vector3.zero).gameObject;
                view.AddComponent<MeshFilter>().sharedMesh=posed;
                view.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                cam=IndustrialArt.Group(stage,"Observation",Vector3.zero).gameObject.AddComponent<Camera>();
                cam.enabled=false;cam.cullingMask=1<<layer;cam.targetTexture=rt;cam.aspect=width/(float)height;
                cam.allowHDR=false;cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.016f,.026f,.034f);cam.nearClipPlane=.042f;cam.farClipPlane=46*Shy096Rig.WorldScale;
                var wall=art.Paint("#4D5755",.87f,0,Stock.Masonry);
                var paint=art.Paint("#88502D",.76f);var glow=art.Paint("#CEEBFF",.04f,1.8f);
                void Box(float x,float y,float z,float a,float b,float c,Material m)=>art.Box(stage,"B3",V(x,y,z),V(a,b,c),m);
                Box(0,-.093f,-12,9,.18f,46,art.Beam);
                Box(0,4.36f,-12,9,.17f,46,art.Rubber);
                Box(0,2.1f,-28,9,4.4f,.3f,wall);
                for(int s=-1;s<=1;s+=2){
                    Box(s*4.28f,2,-12,.27f,4.65f,46,wall);
                    Box(s*4.13f,1.03f,-12,.08f,.122f,46,paint);
                    Box(s*1.41f,.001f,-12,.075f,.007f,46,paint);
                    for(int i=0;i<3;i++)art.Pipe(stage,V(s*3.76f,2.89f+.31f*i,-31),V(s*3.76f,2.89f+.31f*i,7),.22f,art.Metal);
                }
                for(int i=-6;i<=1;i++){
                    float z=i*4;
                    Box(0,4.1f,z,8.4f,.29f,.33f,art.Beam);
                    Box(0,3.90f,z,2.44f,.14f,.38f,art.Rubber);
                    Box(0,3.82f,z,2.26f,.052f,.22f,glow);
                    Box(0,0,z,8.36f,.005f,.036f,art.Rubber);
                    for(int s=-1;s<=1;s+=2){
                        Box(s*3.87f,1.98f,z,.49f,4.12f,.35f,art.Beam);
                        Box(s*3.61f,2.54f,z,.08f,.46f,.19f,art.Red);
                        for(int k=0;k<6;k++)Box(s*3.61f,.41f+.17f*k,z,.071f,.081f,.36f,paint);
                        IndustrialArt.Sign(stage,"B3    /    096",V(s*4.05f,1.79f,z-1.89f),.13f,new Color(.27f,.265f,.23f),90*s);
                    }
                }
                var tracking=IndustrialArt.Group(stage,"Tracking lights",Vector3.zero);
                void LightAt(Vector3 p,Color tint,float power,float radius,bool shadow=false){
                    var light=art.Lamp(tracking,p,tint,radius*Shy096Rig.WorldScale,power,shadow);
                    light.cullingMask=1<<layer;
                }
                LightAt(V(-2.31f,3.51f,1.53f),new Color(.82f,.91f,1),5.65f,6.6f,true);
                LightAt(V(2.07f,2.33f,-1.19f),new Color(1,.41f,.22f),4.33f,5.25f);
                LightAt(V(1,2.33f,2.91f),new Color(.56f,.71f,.81f),1.24f,6.20f);
                LightAt(V(-2.3f,2.05f,-5.7f),new Color(.42f,.66f,.71f),2.3f,8.1f);
                foreach(var tr in stage.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=layer;
                bool draft=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-096-contacts")>=0;
                for(int frame=0;frame<15*fps;frame+=draft?8:1){
                    float t=frame/(float)fps;
                    float z=0;
                    void See(Vector3 at,Vector3 from,float fov){
                        cam.fieldOfView=fov;
                        cam.transform.SetPositionAndRotation(stage.TransformPoint(from+Vector3.forward*z),Quaternion.LookRotation(at-from,Vector3.up));
                    }
                    if(t<3){
                        z=.50f*t;
                        rig.Pose(Move096.Pace,t,1,z/Shy096Rig.WalkStride);
                        See(V(0,1.2f,.21f),V(3.06f-.41f*t,1.32f,2.72f+.29f*t),38);
                    }else if(t<6){
                        float u=t-3;
                        if(u<.92f)rig.Pose(Move096.Idle,u+2.75f);
                        else if(u<1.51f)rig.Pose(Move096.Startle,u-.92f,(u-.92f)/.59f);
                        else rig.Pose(Move096.Distress,u-.92f);
                        float q=Mathf.SmoothStep(0,1,(u-.86f)/.79f);
                        See(V(0,2.17f-.74f*q,.30f),V(-.38f+.11f*u,2.20f,1.15f+1.50f*q),37);
                    }else if(t<9){
                        float u=t-6;
                        if(u<2.18f)rig.Pose(Move096.Wail,u+2.08f,Mathf.SmoothStep(0,1,u/.62f)*Mathf.SmoothStep(0,1,(2.18f-u)/.48f));
                        else rig.Pose(Move096.Launch,u+2.08f,(u-2.18f)/.82f);
                        See(V(0,1.45f,.3f),V(1.34f-u*.56f,1.47f,3.16f+.33f*u),37);
                    }else if(t<11.5f){
                        float u=t-9;
                        z=-24.25f+u*9.72f;
                        if(u<2.05f)rig.Pose(Move096.Pursuit,u,.498f);
                        else rig.Pose(Move096.Lunge,u,(u-2.05f)/.40f);
                        float rush=Mathf.SmoothStep(0,1,(u-1.9f)/.61f);
                        See(V(0,1.18f+.36f*rush,.33f),V(-2.9f*(1-u/2.5f),1.09f+.58f*rush,3.23f+.57f*u-3.13f*rush),40);
                    }else{
                        float u=t-11.5f;
                        if(u<1.46f)rig.Pose(Move096.Sink,u,u/1.46f);
                        else rig.Pose(Move096.Seated,u);
                        float q=Mathf.SmoothStep(0,1,u/1.64f);
                        See(V(0,1.09f-.51f*q,.19f),V(-2.7f+.27f*u,.89f+.28f*u,2.91f-1.09f*q),39);
                    }
                    subject.transform.localPosition=V(0,0,z);
                    tracking.localPosition=V(0,0,z);
                    skin.BakeMesh(posed,true);posed.RecalculateBounds();
                    cam.Render();RenderTexture.active=rt;
                    shot.ReadPixels(new Rect(0,0,width,height),0,0);shot.Apply(false,false);
                    File.WriteAllBytes(Path.Combine(dir,frame.ToString("D4")+".jpg"),shot.EncodeToJPG(96));
                }
                Check(true,"096 studio metrics: "+posed.vertexCount+" vertices, "+skin.bones.Length+" joints, one skinned renderer");
            }finally{
                RenderSettings.fog=fog;RenderSettings.ambientMode=oldMode;RenderSettings.ambientLight=ambient;
                QualitySettings.pixelLightCount=pixelLights;
                if(cam)cam.targetTexture=null;RenderTexture.active=prior;RenderTexture.ReleaseTemporary(rt);
                stage.gameObject.SetActive(false);Destroy(stage.gameObject);Destroy(shot);Destroy(posed);
            }
        }
    }
}
