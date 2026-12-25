using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyHeroDisplay()
        {
            if(Application.isBatchMode || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null || !SaveDisk.TestMode || started || lan!=null){
                Check(false,"Hero display: launch a windowed isolated GPU player on the main menu");yield break;
            }
            var run=Guid.NewGuid().ToString("N");
            var directory=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Hero-check",run);
            Directory.CreateDirectory(directory);
            Debug.Log("Hero display artifacts: "+directory);
            var prior=SaveDisk.SlotTestDirectory;int savedLook=testDefaultLook;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"Hero-display-"+run);
            try{
                testDefaultLook=LookKey(0,1,1);
                Open(Panel.Main);
                yield return CheckHeroScreen(directory,"menu",new Rect(813,97,304,507),Panel.Main);
                Begin(371924,AntiMemory,newWorld:true,respawn:true);
                yield return null;yield return new WaitForEndOfFrame();
                var local=dWorld?dWorld.GetComponent<ExpeditionArmRetarget>():null;
                var skin=dWorld?dWorld.GetComponentsInChildren<SkinnedMeshRenderer>(true):Array.Empty<SkinnedMeshRenderer>();
                if(local)Debug.Log($"077 Expedition rig measured grip={local.RightGripError:F4}m boneStretch={local.ArmStretchError:F4}m");
                Check(local && local.ArmStretchError<.005f,"077 Expedition upper arm and forearm preserve anatomical segment lengths");
                Check(local && local.ActiveHands && local.RightGripError<.012f && handSkin.surface.forceRenderingOff && leadHand.surface.forceRenderingOff,
                    "077 main Expedition: actual gloved wrist follows existing grip within 12mm; no duplicate legacy hands");
                var firstPerson=dWorld?dWorld.GetComponent<ExpeditionFirstPersonParts>():null;
                Check(firstPerson&&firstPerson.Ready&&firstPerson.LocalPartsVisible&&firstPerson.FullPartsHiddenForEye&&
                      (eye.cullingMask&(1<<firstPerson.Legs.gameObject.layer))!=0&&
                      (eye.cullingMask&(1<<firstPerson.Arms.gameObject.layer))!=0&&
                      (eye.cullingMask&(1<<ActorLayer))==0&&ExpeditionSurvivorVisual.HasImportedHead(dWorld),
                    "077 main Expedition: camera sees real derived skinned legs and forearms, not full torso/head");
                state.dFace=1;state.dSkin=2;state.dHair=1;
                state.pack[Supplies.Backpack]=1;state.backpackEquipped=true;
                Open(Panel.Inventory);
                Check(local&&local.InventoryHidden&&skin.All(r=>r.forceRenderingOff),
                    "077 local world actor is hidden during frozen inventory without touching the separate portrait");
                yield return CheckHeroScreen(directory,"inventory",new Rect(86,78,284,470),Panel.Inventory);
                Open(null);
                if(firstPerson)firstPerson.RefreshVisibility();
                Check(local&&!local.InventoryHidden&&firstPerson&&firstPerson.LocalPartsVisible&&
                      !firstPerson.Legs.forceRenderingOff&&!firstPerson.Arms.forceRenderingOff,
                    "077 actual local skinned legs and arms resume when inventory closes");
            }finally{SaveDisk.SlotTestDirectory=prior;testDefaultLook=savedLook;}
        }

        static Texture2D HeroReadScreen()
        {
            // Call at end-of-frame, after the real menu/inventory OnGUI repaint.
            var type=Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
            var cap=type?.GetMethod("CaptureScreenshotAsTexture",new[]{typeof(int)});
            if(cap!=null){try{if(cap.Invoke(null,new object[]{1}) is Texture2D shot && shot)return shot;}
                catch(Exception e){Debug.Log("Hero display backbuffer fallback: "+e.Message);}}
            var prev=RenderTexture.active;Texture2D result=null;
            try{RenderTexture.active=null;
                result=new Texture2D(Screen.width,Screen.height,TextureFormat.RGBA32,false);
                result.ReadPixels(new Rect(0,0,result.width,result.height),0,0);result.Apply(false);return result;
            }catch{if(result)Destroy(result);throw;}finally{RenderTexture.active=prev;}
        }

        static Texture2D HeroReadPortrait(RenderTexture src)
        {
            var old=RenderTexture.active;var sRGB=GL.sRGBWrite;Texture2D tex=null;
            var target=RenderTexture.GetTemporary(src.width,src.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            try{
                GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
                Graphics.Blit(src,target);RenderTexture.active=target;
                tex=new Texture2D(src.width,src.height,TextureFormat.RGBA32,false);
                tex.ReadPixels(new Rect(0,0,src.width,src.height),0,0);tex.Apply(false);return tex;
            }catch{if(tex)Destroy(tex);throw;}finally{
                GL.sRGBWrite=sRGB;RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);
            }
        }

        IEnumerator CheckHeroScreen(string dir,string key,Rect area,Panel page)
        {
            string tag="Hero display "+key+": ";
            var eof=new WaitForEndOfFrame();
            for(int i=0;i<8;i++)yield return null;
            yield return eof;
            Check(panel==page && previewAt>0 && previewTexture && previewTexture.IsCreated() && previewBody,tag+"real page and live portrait ready");
            if(panel!=page || !previewTexture || !previewTexture.IsCreated() || !previewBody)yield break;
            int w=previewTexture.width,h=previewTexture.height;
            var activeParts=previewBody.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray();
            Check(activeParts.OfType<SkinnedMeshRenderer>().Any(r=>r.name=="Body_Mesh")&&
                  activeParts.OfType<SkinnedMeshRenderer>().Any(r=>r.name=="Arms_Mesh")&&
                  ExpeditionSurvivorVisual.HasImportedHead(previewBody.gameObject),
                  tag+"customized saved indices retain the imported detailed head, body and arms (no legacy head)");
            Texture2D full=null,model=null,emptyA=null,emptyB=null;
            try{
                full=HeroReadScreen();model=HeroReadPortrait(previewTexture);
                File.WriteAllBytes(Path.Combine(dir,key+"-ui.png"),full.EncodeToPNG());
                File.WriteAllBytes(Path.Combine(dir,key+"-portrait.png"),model.EncodeToPNG());
                var px=model.GetPixels32();var rank=new List<int>();int pink=0,white=0,black=0,chroma=0;
                int lx=w,rx=-1,ly=h,ry=-1;
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    var c=px[x+y*w];if(c.a<170)continue;
                    lx=Math.Min(lx,x);rx=Math.Max(rx,x);ly=Math.Min(ly,y);ry=Math.Max(ry,y);
                    int hi=Math.Max(c.r,Math.Max(c.g,c.b)),lo=Math.Min(c.r,Math.Min(c.g,c.b));
                    rank.Add((54*c.r+183*c.g+19*c.b)>>8);
                    if(lo>=244)white++;if(hi<=11)black++;if(hi-lo>15)chroma++;
                    if(c.r>200&&c.g<52&&c.b>190)pink++;
                }
                rank.Sort();int count=rank.Count,range=Math.Max(0,count-1);
                int p10=count>0?rank[range/10]:0,p50=count>0?rank[range/2]:0,p90=count>0?rank[range*9/10]:0;
                int clearCorners=new[]{px[0],px[w-1],px[(h-1)*w],px[px.Length-1]}.Count(c=>c.a<18);
                Check(clearCorners==4 && count>w*h*.045f && count<w*h*.70f && lx>=1 && rx<w-1 && ly>=1 && ry<h-1 &&
                    ry-ly>h*.59f && rx-lx>w*.12f && rx-lx<w*.93f,tag+"framing / transparency: bounds="+lx+","+ly+".."+rx+","+ry+" in "+w+"x"+h+" opaque="+count+" clearCorners="+clearCorners);
                Check(count>0 && p50>=16 && p50<=228 && p90>=53 && p90-p10>=28 && white<count*.27f &&
                    black<count*.50f && chroma>count*.035f && pink<Math.Max(5,count/90),tag+"model color: L10/50/90="+p10+"/"+p50+"/"+p90+" white="+white+" black="+black+" chromatic="+chroma+" pink="+pink);
                // Only hide this portrait's renderers. Leave the real page, the shadows drawn
                // by IMGUI, icons, UI and world untouched. Capture twice to reject moving backgrounds.
                foreach(var r in activeParts)r.enabled=false;
                yield return new WaitForSecondsRealtime(.18f);yield return eof;emptyA=HeroReadScreen();
                yield return null;yield return eof;emptyB=HeroReadScreen();
                if(full.width!=emptyA.width || full.height!=emptyA.height || full.width!=emptyB.width || full.height!=emptyB.height){
                    Check(false,tag+"screen dimensions changed during comparison");yield break;
                }
                var f=full.GetPixels32();var a=emptyA.GetPixels32();var b=emptyB.GetPixels32();
                int sw=full.width,sh=full.height;float ui=Mathf.Min(sw/1280f,sh/720f),ox=(sw-1280*ui)/2,oy=(sh-720*ui)/2;
                float fit=Mathf.Min(area.width/w,area.height/h)*ui;
                float left=ox+area.center.x*ui-w*fit*.5f,bottom=sh-(oy+area.center.y*ui)-h*fit*.5f;
                int[] hits=new int[3],total=new int[3];int screenWhite=0,screenBlack=0;
                int D(Color32 c,Color32 d)=>Math.Max(Math.Abs(c.r-d.r),Math.Max(Math.Abs(c.g-d.g),Math.Abs(c.b-d.b)));
                for(int y=Mathf.Max(0,ly);y<=ry;y+=2)for(int x=Mathf.Max(0,lx);x<=rx;x+=2){
                    if(px[x+y*w].a<190)continue;
                    int sx=Mathf.FloorToInt(left+(x+.5f)*fit),sy=Mathf.FloorToInt(bottom+(y+.5f)*fit);
                    if(sx<0||sx>=sw||sy<0||sy>=sh)continue;
                    int region=Mathf.Clamp((y-ly)*3/Math.Max(1,ry-ly+1),0,2);
                    total[region]++;int p=sx+sw*sy;
                    if(Math.Min(D(f[p],a[p]),D(f[p],b[p]))<=12+Math.Min(120,2*D(a[p],b[p])))continue;
                    var c=f[p];if(Math.Min(c.r,Math.Min(c.g,c.b))>245)screenWhite++;
                    if(Math.Max(c.r,Math.Max(c.g,c.b))<12)screenBlack++;
                    hits[region]++;
                }
                int visible=hits.Sum();
                bool bands=Enumerable.Range(0,3).All(i=>total[i]>32 && hits[i]>total[i]*.19f);
                Check(activeParts.Length>0 && bands && visible>150 && screenWhite<visible*.45f && screenBlack<visible*.65f,
                    tag+"actual composited character vs hidden, feet/body/head="+string.Join(",",hits)+" / "+string.Join(",",total)+" white="+screenWhite+" black="+screenBlack);
            }finally{
                foreach(var r in activeParts)if(r)r.enabled=true;
                if(full)Destroy(full);if(model)Destroy(model);if(emptyA)Destroy(emptyA);if(emptyB)Destroy(emptyB);
            }
        }
    }
}
