using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static Texture2D CleanFrame(Camera cam,int w,int h){
            var before=RenderTexture.active;var previous=cam.targetTexture;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            rt.filterMode=FilterMode.Bilinear;
            try{
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,w,h),0,0,false);tex.Apply(false);return tex;
            }finally{cam.targetTexture=previous;RenderTexture.active=before;RenderTexture.ReleaseTemporary(rt);}
        }
        void SaveCleanView(string name){
            var tex=CleanFrame(eye,1440,810);
            try{
                string dir=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"Clean-views");Directory.CreateDirectory(dir);
                var px=tex.GetPixels32();var bucket=new HashSet<Color32>();for(int i=0;i<px.Length;i+=101)bucket.Add(px[i]);
                File.WriteAllBytes(Path.Combine(dir,name+".png"),tex.EncodeToPNG());
                Check(bucket.Count>100,"Clean view: "+name+" true camera frame 1440 x 810, sampled colours="+bucket.Count);
            }finally{Destroy(tex);}
        }
        IEnumerator VerifyCleanView(){
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){Check(false,"Clean view: a real GPU is required");yield break;}
            var host=new GameObject("QA monitor camera");var c=host.AddComponent<Camera>();c.enabled=false;
            var fx=host.AddComponent<MonitorEffect>();fx.UseRays=false;fx.Pixels=0;fx.EdgeAA=true;
            const int w=384,h=128;
            var pattern=new Texture2D(w,h,TextureFormat.RGB24,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var p=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int level=x<w/2?125:16+(x-w/2)*216/(w/2-1);
                if(y<34&&x>32&&x<133)level=x>45+y*2?211:26;
                p[y*w+x]=new Color32((byte)level,(byte)level,(byte)level,255);
            }
            pattern.SetPixels32(p);pattern.Apply();
            var source=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
            var sink=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
            source.filterMode=FilterMode.Bilinear;Graphics.Blit(pattern,source);
            var textures=new List<Texture2D>();
            Color32[] Frame(){
                var previous=RenderTexture.active;var previousDepth=Shader.GetGlobalTexture("_CameraDepthTexture");
                try{
                    Shader.SetGlobalTexture("_CameraDepthTexture",Texture2D.whiteTexture);
                    fx.ProcessVisor(source,sink);RenderTexture.active=sink;
                    var f=new Texture2D(w,h,TextureFormat.RGB24,false);textures.Add(f);
                    f.ReadPixels(new Rect(0,0,w,h),0,0,false);f.Apply(false);return f.GetPixels32();
                }finally{Shader.SetGlobalTexture("_CameraDepthTexture",previousDepth);RenderTexture.active=previous;}
            }
            try{
                Check(MonitorEffect.ResolvedWidth(3840,0)==3840&&MonitorEffect.ResolvedWidth(2560,1280)==1280&&MonitorEffect.ResolvedWidth(800,1920)==800,
                      "Clean view: native 4K, low-cost width and no upscaling above source");
                var a=Frame();yield return new WaitForSecondsRealtime(.18f);var b=Frame();
                int drift=0;for(int i=0;i<a.Length;i++)drift=Mathf.Max(drift,Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g));
                int lo=255,hi=0;for(int y=54;y<73;y++)for(int x=154;x<178;x++){int v=a[y*w+x].r;lo=Mathf.Min(lo,v);hi=Mathf.Max(hi,v);}
                Check(drift<=1&&hi-lo<=1,"Clean view: stationary flat field; temporal delta="+drift+" local spread="+(hi-lo));
                var shades=new HashSet<byte>();for(int x=194;x<377;x++)shades.Add(a[67*w+x].g);
                Check(shades.Count>=115,"Clean view: continuous neutral ramp, distinct tones="+shades.Count);
                fx.EdgeAA=false;var raw=Frame();int diagonal=0;
                for(int y=0;y<h;y++)for(int x=34;x<132;x++)if(Mathf.Abs(raw[y*w+x].r-a[y*w+x].r)>=2)diagonal++;
                Check(diagonal>=20,"Clean view: selective edge smoothing affects the diagonal, changed samples="+diagonal);
                fx.Blink=1;var dark=Frame();Check(dark[(h/2)*w+w/2].r<=1,"Clean view: full gameplay blink still closes the image");
                fx.Blink=0;fx.Stress=1;var stress=Frame();Check(stress[4*w+4].g<raw[4*w+4].g,"Clean view: injury state still changes the periphery");
            }finally{foreach(var t in textures)Destroy(t);RenderTexture.ReleaseTemporary(source);RenderTexture.ReleaseTemporary(sink);Destroy(pattern);Destroy(host);}
            monitor.Pixels=0;monitor.EdgeAA=true;SelectBelt(BeltCount-1);
            var cell=world.Sketch.Island.Cells[1];var at=new Vector2((cell.x+.5f)*48,(cell.y+.5f)*48);
            var fwd=world.Sketch.Island.CityOut[1];var side=new Vector2(fwd.y,-fwd.x);at+=fwd*96+side*7.5f;
            var pos=Hv(at.x,world.Height(at.x,at.y)+.24f,at.y);world.LoadAround(pos,true);Physics.SyncTransforms();
            var look=-fwd+side*1.12f;Teleport(pos,Mathf.Atan2(look.x,look.y)*Mathf.Rad2Deg);pitch=-7;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            weatherOverride=0;clock=ShiftLength*.36f;UpdateAmbience();PoseHeldHand(0);yield return null;SaveCleanView("01-city-daylight");
            MoveTo(Location.Vault,"clean-view-fixture/vault");var room=interior;var focus=room.Bay096.TransformPoint(Hv(0,2.1f,0));
            var feet=room.Bay096.TransformPoint(Hv(-8,.09f,-8));Teleport(feet,0);var dir=focus-eye.transform.position;
            yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;pawn.rotation=Quaternion.Euler(0,yaw,0);
            pitch=-Mathf.Atan2(dir.y,new Vector2(dir.x,dir.z).magnitude)*Mathf.Rad2Deg;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            UpdateAmbience();PoseHeldHand(0);yield return null;SaveCleanView("02-interior-steel");Leave();
        }
    }
}
