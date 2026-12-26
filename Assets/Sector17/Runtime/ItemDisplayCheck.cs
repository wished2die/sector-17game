using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Opt-in regression using the real player, inventory cache, equipped meshes and floor pickup.
        // Artifacts stay beside the test player; never touch a player's saves.
        IEnumerator VerifyItemDisplay()
        {
            if(!SaveDisk.TestMode || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            { Check(false,"Item display needs an isolated profile and a real GPU");yield break; }
            var directory=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Item-check");
            Directory.CreateDirectory(directory);
            Begin(371924,AntiMemory,newWorld:true,respawn:true);
            Open(null);
            weatherOverride=0;clock=ShiftLength*.36f;UpdateAmbience();
            yield return null;
            EnsurePackArt();
            // Exercise the same icon, world-drop and legacy collider factories used in this build.
            var proofRoot=IndustrialArt.Group(null,"Ordinary prop regression",Vector3.zero);
            proofRoot.gameObject.SetActive(false);
            try{
                foreach(var k in FieldProp089.Keys){
                    int id=Array.IndexOf(Supplies.Id,k);
                    var a=FieldProp089.For(id);Check(a,"089 resource "+k);
                    if(!a)continue;
                    var icon=IndustrialArt.Group(proofRoot,"Icon",Vector3.zero);InventoryStudio.CreatePresentation(art,icon,id);
                    var ir=icon.GetComponentsInChildren<MeshRenderer>(true);
                    Check(ir.Length==a.near.Length && ir.Select(r=>r.GetComponent<MeshFilter>().sharedMesh).SequenceEqual(a.near.Select(p=>p.mesh)) &&
                        ir.SelectMany(r=>r.sharedMaterials).SequenceEqual(a.near.SelectMany(p=>p.materials)) &&
                        icon.GetComponentsInChildren<Collider>(true).Length==0 && packIcons[id],"089 authored icon "+k);
                    var drop=DropItemArt.Build(art,proofRoot,id);var old=DropItemArt.Build(art,proofRoot,id,false);
                    var actual=drop.GetComponent<BoxCollider>();var original=old.GetComponent<BoxCollider>();
                    var group=drop.GetComponentInChildren<LODGroup>(true);
                    Check(actual&&original&&group&&actual.size==original.size&&actual.center==original.center&&
                        actual.enabled==original.enabled&&actual.isTrigger==original.isTrigger&&drop.gameObject.layer==old.gameObject.layer&&
                        drop.GetComponentsInChildren<Collider>(true).Length==1,"089 exact legacy contact "+k);
                    var levels=group?group.GetLODs():Array.Empty<LOD>();
                    bool Match(LOD level,FieldProp089.Piece[] parts)=>level.renderers.Select(r=>r.GetComponent<MeshFilter>().sharedMesh).SequenceEqual(parts.Select(p=>p.mesh))&&
                        level.renderers.SelectMany(r=>r.sharedMaterials).SequenceEqual(parts.SelectMany(p=>p.materials));
                    Check(levels.Length==2&&Match(levels[0],a.near)&&Match(levels[1],a.far),"089 world shared Near/Far "+k);
                }
                Check(!FieldProp089.For(-1)&&!FieldProp089.For(Supplies.Stone)&&!FieldProp089.For(Supplies.Id.Length),"089 unmapped and invalid keys keep old path");
            }finally{Destroy(proofRoot.gameObject);}
            var samples=new[]{0,1,2,Supplies.Flashlight,Supplies.Hatchet,Supplies.Workbench,Supplies.Stone,Supplies.Wood,Supplies.Backpack};
            var atlas=new Texture2D(112*3,112*3,TextureFormat.RGBA32,false);
            var prior=RenderTexture.active;
            var target=RenderTexture.GetTemporary(112,112,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var readable=new Texture2D(112,112,TextureFormat.RGBA32,false);
            var masks=new HashSet<string>();
            var coldMedians=new int[packIcons.Length];
            try{
                for(int phase=0;phase<2;phase++){
                if(phase==1){
                    // The initial cache is built while the title sky is still active. Rebuild under a fully warmed daylight sky;
                    // a leaking ambient probe made most occupied pixels 255 only on this second path.
                    for(int i=0;i<20;i++)yield return null;
                    DropPackArt();packIcons=null;packOperative=null;EnsurePackArt();
                }
                for(int id=0;id<packIcons.Length;id++){
                    if(!packIcons[id]){Check(false,"Item display: absent icon "+id);continue;}
                    // Read back the uploaded sRGB UI texture without reapplying scene exposure or tonemapping.
                    bool oldSrgb=GL.sRGBWrite;try{GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;Graphics.Blit(packIcons[id],target);}finally{GL.sRGBWrite=oldSrgb;}RenderTexture.active=target;
                    readable.ReadPixels(new Rect(0,0,112,112),0,0);readable.Apply();
                    var px=readable.GetPixels32();var rank=new List<int>();int clear=0,pink=0,clips=0;
                    foreach(var c in px){if(c.a<12)clear++;if(c.a<128)continue;
                        rank.Add((54*c.r+183*c.g+19*c.b)>>8);
                        if(c.r>210&&c.g<47&&c.b>190)pink++;
                        if(c.r>=250&&c.g>=250&&c.b>=250)clips++;
                    }
                    rank.Sort();int count=rank.Count,median=count>0?rank[count/2]:0,high=count>0?rank[(count-1)*95/100]:0;
                    int low=count>0?rank[(count-1)/20]:0;
                    int solidCorners=new[]{px[0],px[111],px[112*111],px[px.Length-1]}.Count(c=>c.a>16);
                    Check(clear>px.Length/10 && count>60 && count<px.Length*95/100 && median>=8 && median<238 && high>=32 && high-low>=15 &&
                        clips<Math.Max(12,count/6) && pink<Math.Max(5,count/25) && solidCorners==0,
                        "Item display "+(phase==0?"cold":"day")+" icon "+id+" "+Supplies.Id[id]+": clear="+clear+" opaque="+count+" L50="+median+" L95="+high+" white="+clips+" magenta="+pink+" solidCorners="+solidCorners);
                    if(phase==0)coldMedians[id]=median;else Check(Math.Abs(coldMedians[id]-median)<=18,"Item display daylight independence "+id+": "+coldMedians[id]+" vs "+median);
                    int n=Array.IndexOf(samples,id);
                    if(n>=0){atlas.SetPixels32(n%3*112,(2-n/3)*112,112,112,px);
                        if(phase==1)masks.Add(Convert.ToBase64String(Array.ConvertAll(px,c=>(byte)(c.a>=128?1:0))));}
                }
                }
                Check(masks.Count==samples.Length,"Item display: selected item silhouettes are distinct ("+masks.Count+")");
                atlas.Apply();File.WriteAllBytes(Path.Combine(directory,"inventory-icon-readback.png"),atlas.EncodeToPNG());
            }finally{RenderTexture.active=prior;RenderTexture.ReleaseTemporary(target);Destroy(readable);Destroy(atlas);}

            void Equip(int id){state.pack[id]=Math.Max(1,state.pack[id]);state.packBelt[0]=id+1;SelectBelt(0);RefreshHeldItem();PoseHeldHand(0);noticeUntil=0;}
            bool HandLayers(Renderer r)=>r.gameObject.layer==11&&(r.renderingLayerMask&(1u<<7))!=0&&r.shadowCastingMode==ShadowCastingMode.Off&&!r.receiveShadows;
            foreach(int id in new[]{0,Supplies.Flashlight,Supplies.GlassFlask}){
                Equip(id);var rs=heldObjects[id].GetComponentsInChildren<Renderer>(true);
                Check(rs.Length>0&&rs.All(HandLayers),"Item display: first-person lighting incl. hidden variants "+Supplies.Id[id]+" ("+rs.Count(HandLayers)+"/"+rs.Length+")");
            }
            var armRs=viewArms.GetComponentsInChildren<Renderer>(true).Concat(leadRoot.GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();
            Check(armRs.Length>0 && armRs.All(HandLayers),"Item display: both hands and grip use first-person lighting ("+armRs.Count(HandLayers)+"/"+armRs.Length+")");
            // Compare against a no-object capture and a no-object repeat at the same camera pose.
            // This measures pixels drawn by the selected object, not just component presence.
            var camData=SectorCapture.Data(eye);
            var aa=camData.antialiasing; camData.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;
            void ConfirmPixels(GameObject item,string label){
                const int w=960,h=540;var parts=item.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
                var l=Vector2.one;var u=Vector2.zero;
                foreach(var r in parts){var b=r.bounds;
                    for(int i=0;i<8;i++){var pt=eye.WorldToViewportPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                        if(pt.z<=eye.nearClipPlane)continue;l=Vector2.Min(l,pt);u=Vector2.Max(u,pt);}
                }
                Texture2D a=null,bg=null,photo=null;try{
                    foreach(var r in parts)r.enabled=false;
                    a=CleanFrame(eye,w,h);bg=CleanFrame(eye,w,h);
                    foreach(var r in parts)r.enabled=true;photo=CleanFrame(eye,w,h);
                    var p=photo.GetPixels32();var q=bg.GetPixels32();var ctrl=a.GetPixels32();int distinct=0,pink=0,region=0;
                    int Distance(Color32 x,Color32 y)=>Mathf.Max(Math.Abs(x.r-y.r),Math.Max(Math.Abs(x.g-y.g),Math.Abs(x.b-y.b)));
                    for(int y=Mathf.Clamp((int)(h*l.y),0,h);y<Mathf.Clamp(Mathf.CeilToInt(h*u.y),0,h);y++)
                    for(int x=Mathf.Clamp((int)(w*l.x),0,w);x<Mathf.Clamp(Mathf.CeilToInt(w*u.x),0,w);x++){
                        int k=y*w+x;region++;if(Distance(p[k],q[k])<=15+Distance(q[k],ctrl[k]))continue;distinct++;
                        if(p[k].r>210&&p[k].g<47&&p[k].b>190)pink++;
                    }
                    Check(parts.Length>0&&distinct>=Math.Max(12,region/150)&&pink<Math.Max(6,distinct/16),"Item display: "+label+" visible GPU contribution="+distinct+"/"+region+" magenta="+pink);
                    File.WriteAllBytes(Path.Combine(directory,label+".png"),photo.EncodeToPNG());
                }finally{foreach(var r in parts)r.enabled=true;if(a)Destroy(a);if(bg)Destroy(bg);if(photo)Destroy(photo);}
            }
            try{
                Equip(0);yield return null;ConfirmPixels(heldObjects[0],"held-medkit");
                if(!DropFixturePlace(world.Base,52,0)){Check(false,"Item display: reachable drop surface");yield break;}
                DropFixtureStock(0,2);int delta=DropFixtureQ(false);
                var rec=state.droppedItems.Find(row=>row.item==0&&row.area==DropAreaKey);
                if(delta!=1 || rec==null){Check(false,"Item display: Q did not emit floor item");yield break;}
                float end=Time.realtimeSinceStartup+1.4f;while(Time.realtimeSinceStartup<end)yield return null;
                var pick=DropFixtureAction(rec.id);
                if(!pick || !DungeonProbeAround(pick,out var near) || !DungeonAim(pick,near))
                {Check(false,"Item display: real floor pickup not aimable");yield break;}
                noticeUntil=0;PoseHeldHand(0);yield return null;ConfirmPixels(pick.transform.parent.gameObject,"floor-medkit");
                Check(pick.transform.parent.GetComponentInChildren<LODGroup>(true) &&
                    pick.transform.parent.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.sharedMesh==FieldProp089.For(0)?.near[0].mesh),"089 Q created authored medkit in active world");
                int stock=state.pack[0];int taken=TryPickDropped(pick);
                Check(taken==1&&state.pack[0]==stock+1&&!state.droppedItems.Exists(d=>d.id==rec.id),"089 real dropped medkit recovered");
                Equip(0);Open(Panel.Inventory);detailId=0;yield return null;yield return null;
                if(!rustItemStudio)rustItemStudio=RustInventoryTurntable.Attach(this);
                rustItemStudio.Show(art,0);yield return null;
                var rendered=rustItemStudio.Show(art,0);
                Check(rendered&&rendered.IsCreated()&&rustItemStudio.ShowsAuthored("kit"),"089 selected medkit rendered by real inspector camera");
                if(!Application.isBatchMode){
                    // Ask the engine to capture the complete back buffer with IMGUI instead of ReadPixels on a hidden window.
                    for(int i=0;i<5;i++)yield return null;
                    string path=Path.Combine(directory,"inventory-ui-"+DateTime.UtcNow.Ticks+".png");
                    var capture=Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
                    var request=capture?.GetMethod("CaptureScreenshot",new[]{typeof(string)});
                    if(request!=null)request.Invoke(null,new object[]{path});
                    float until=Time.realtimeSinceStartup+9f;
                    while(!File.Exists(path)&&Time.realtimeSinceStartup<until)yield return null;
                    Debug.Log("Item display UI capture: "+(File.Exists(path)?path:"not available on this display"));
                }
            }finally{camData.antialiasing=aa;}
        }
    }
}
