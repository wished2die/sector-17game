using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static Mesh AdamMesh(GameObject obj)=>obj?obj.GetComponent<MeshFilter>()?.sharedMesh:null;
        static bool AdamShape(Mesh m){
            if(!m)return false;
            var v=m.vertices;
            return Array.Exists(v,p=>p.y>=1.57f&&p.y<=1.59f&&Mathf.Abs(p.x)>.086f)
                && Array.Exists(v,p=>p.y>=1.53f&&p.y<=1.56f&&p.z>=.108f);
        }

        // Real production portrait booth, rendered into a texture; no desktop or visible game window.
        bool CaptureAdamPortrait(string dir){
            var cam=previewCamera;var prevTarget=cam.targetTexture;var prev=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(384,384,24,RenderTextureFormat.ARGB32);
            var tex=new Texture2D(384,384,TextureFormat.RGBA32,false);
            var fog=RenderSettings.fog;
            try{
                previewBooth.gameObject.SetActive(true);previewBag.gameObject.SetActive(false);RenderSettings.fog=false;
                Vector3 center=previewBody.TransformPoint(new Vector3(0,1.665f,.015f)),axis=new Vector3(.28f,.025f,1).normalized;
                cam.targetTexture=rt;cam.aspect=1;cam.orthographicSize=.176f;
                cam.transform.SetPositionAndRotation(center+axis*2,Quaternion.LookRotation(-axis,Vector3.up));
                cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,384,384),0,0);tex.Apply();
                int opaque=0,lo=255,hi=0;
                foreach(var c in tex.GetPixels32()){if(c.a<180)continue;opaque++;int lum=(c.r*3+c.g*6+c.b)/10;lo=Math.Min(lo,lum);hi=Math.Max(hi,lum);}
                if(opaque<5000||opaque>135000||hi-lo<32)return false;
                string file=Path.Combine(dir,"true-adam.png");File.WriteAllBytes(file,tex.EncodeToPNG());Debug.Log("Sector17 face portrait: "+file);
                return true;
            }finally{
                cam.targetTexture=prevTarget;RenderTexture.active=prev;RenderSettings.fog=fog;
                previewBooth.gameObject.SetActive(false);RenderTexture.ReleaseTemporary(rt);Destroy(tex);
            }
        }

        IEnumerator VerifyTrueAdamRegression(){
            const string tag="True Adam: ";const int adam=3,skin=2,hair=1;
            if(!SaveDisk.TestMode||started||lan!=null){Check(false,tag+"isolated test launch required");yield break;}
            string dir=Path.Combine(Path.GetTempPath(),"Sector17-Face-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);string oldDir=SaveDisk.SlotTestDirectory;int oldLook=testDefaultLook;
            SaveDisk.SlotTestDirectory=dir;
            var holder=new GameObject("Face check");holder.SetActive(false);
            try{
                string[] names={"Овальное","Угловатое","Вытянутое","True Adam"};
                bool oldNames=DClassArt.FaceCount==4&&DClassArt.TrueAdamFace==adam;
                for(int f=0;f<names.Length;f++)oldNames&=IntakeFaceName(f)==names[f];
                Check(oldNames,tag+"three original names and indices unchanged; fourth intake option is True Adam");
                float[] jaws={.066f,.079f,.058f};bool original=true,slots=true;
                for(int f=0;f<3;f++){
                    var mesh=AdamMesh(DClassArt.Build(art,holder.transform,f,skin,0));
                    original&=mesh&&!AdamShape(mesh)&&Array.Exists(mesh.vertices,p=>Mathf.Abs(p.y-1.592f)<.0001f&&Mathf.Abs(p.x-jaws[f]*1.04f)<.0001f);
                    var save=SlotFixtureSave(80450+f,2);save.dFace=f;save.dSkin=skin;save.dHair=hair;
                    slots&=SaveDisk.CreateSlot(f+2,save)&&SaveDisk.ReadSlot(f+2).State?.dFace==f;
                }
                Check(original,tag+"all three original jaw profiles retain their original mesh landmarks");
                Check(slots,tag+"isolated legacy face IDs 0, 1, 2 survive a real disk slot round trip");
                var bald=DClassArt.Build(art,holder.transform,adam,skin,0);
                var styled=DClassArt.Build(art,holder.transform,adam,skin,hair);
                var dark=DClassArt.Build(art,holder.transform,adam,4,0);
                var bm=AdamMesh(bald);var sm=AdamMesh(styled);var dm=AdamMesh(dark);
                var palette=new System.Collections.Generic.HashSet<Color32>(bm.colors32);
                Check(AdamShape(bm)&&AdamShape(sm)&&AdamShape(dm)&&sm.vertexCount!=bm.vertexCount&&
                    bm.colors32.Length==bm.vertexCount&&dm.colors32.Length==dm.vertexCount&&
                    Array.Exists(dm.colors32,c=>!palette.Contains(c)),tag+"new 3D chin and jaw survive hair/skin changes; both styles and pigment really differ");
                Check(bald.GetComponentsInChildren<MeshRenderer>(true).Length==1&&bald.GetComponent<MeshRenderer>().sharedMaterials.Length==1&&
                    bald.GetComponentsInChildren<Collider>(true).Length==0,tag+"one vertex-painted mesh without extra colliders or material slots");
                int key=LookKey(adam,skin,hair);bool gpu=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
                if(gpu){
                    testDefaultLook=LookKey(2,skin,hair);OpenWorldSlots();
                    bool selected=SelectWorldSlot(1);
                    if(!selected||panel!=Panel.Intake){Check(false,tag+"empty slot opens intake");yield break;}
                    ChangeIntake(0,1);
                    MakePackPreview(previewLook);
                    Check(intakeFace==adam&&intakePhoto&&previewLook==key&&ExpeditionSurvivorVisual.HasImportedHead(previewBody.gameObject),
                        tag+"selecting fourth option preserves its ID and both previews keep the authored head");
                    Check(CaptureAdamPortrait(dir),tag+"offscreen GPU portrait has a visible shaded head, not an empty render");
                    if(SurvivorLooks088.Ready)Check(SurvivorLooks088.Ready.Matches(previewBody.gameObject,adam,skin,hair),LookProof+"actual rotating intake preview selected mesh/atlas/hair index");
                    ChangeIntake(0,1);bool wrapped=intakeFace==0;ChangeIntake(0,-1);
                    Check(wrapped&&intakeFace==adam,tag+"selector cycles between the first and new last face in both directions");
                    AcceptIntake();
                    var disk=SaveDisk.ReadSlot(1);
                    Check(started&&DefaultLook==key&&disk.State?.dFace==adam&&disk.State.dSkin==skin&&disk.State.dHair==hair&&
                        worldLook==key&&ExpeditionSurvivorVisual.HasImportedHead(dWorld),tag+"accepting intake writes the appearance IDs without substituting a legacy head");
                    if(SurvivorLooks088.Ready&&started){
                        var looks=SurvivorLooks088.Ready;
                        Check(looks.Matches(dWorld,adam,skin,hair),LookProof+"actual accepted host/local world visual");
                        var fp=dWorld.GetComponent<ExpeditionFirstPersonParts>();
                        Check(fp&&fp.Ready&&fp.Arms&&fp.Legs&&Array.IndexOf(fp.Arms.sharedMaterials,looks.BodyMaterial(skin))>=0&&
                            Array.IndexOf(fp.Legs.sharedMaterials,looks.BodyMaterial(skin))>=0,
                            LookProof+"actual first-person local mirrored arms/legs share selected skin material");
                        Open(Panel.Inventory);MakePackPreview(key);
                        Check(previewBody&&looks.Matches(previewBody.gameObject,adam,skin,hair),LookProof+"actual inventory rotating portrait retains look");
                        Open(null);
                    }
                    if(started)BackToTitle();
                    intakeFace=0;bool loaded=SelectWorldSlot(1);
                    Check(loaded&&state?.dFace==adam&&ExpeditionSurvivorVisual.HasImportedHead(dWorld),tag+"reopening a slot restores the saved appearance ID despite a different draft");
                    if(SurvivorLooks088.Ready)Check(loaded&&SurvivorLooks088.Ready.Matches(dWorld,adam,skin,hair),LookProof+"actual saved face/material index restored to real visual");
                    if(started)BackToTitle();
                }else{
                    var s=SlotFixtureSave(80453,2);s.dFace=adam;s.dSkin=skin;s.dHair=hair;
                    Check(SaveDisk.CreateSlot(1,s)&&SaveDisk.ReadSlot(1).State?.dFace==adam,tag+"new face survives a real disk slot round trip without graphics");
                    Debug.Log("Sector17 face check: GPU portrait not run on the Null graphics device.");
                }
                testDefaultLook=key;intakeFace=0;intakeSkin=0;intakeHair=0;
                yield return VerifyAdamNetwork();
            }finally{
                if(started)BackToTitle();DisposePackPreview();Destroy(holder);testDefaultLook=oldLook;SaveDisk.SlotTestDirectory=oldDir;
            }
        }

        IEnumerator VerifyAdamNetwork(){
            const string tag="True Adam LAN: ";
            var host=new LanSession{Face=1,Skin=1,Hair=2};var adam=NewLan();var observer=new LanSession{Face=2,Skin=4,Hair=0};
            int port=TestFreeLanPort();var spawn=PlayerPosition;
            try{
                Check(adam.Face==3&&adam.Skin==2&&adam.Hair==1,tag+"joining from the title uses the confirmed look, never a cancelled draft");
                var data=new LanWorldData{Seed=80453,Map=0,Start=spawn};
                if(!host.Host(data,5,port,true)||!adam.Join("127.0.0.1",port)||!observer.Join("127.0.0.1",port)){
                    Check(false,tag+"two loopback guests connect");yield break;
                }
                float until=Time.realtimeSinceStartup+9;
                do{host.Tick();adam.Tick();observer.Tick();if(host.Roster.Count==3&&observer.Roster.Count==3&&adam.Roster.Count==3)break;yield return null;}while(Time.realtimeSinceStartup<until);
                bool Has(LanSession s,int id,int f,int k,int h){foreach(var p in s.Roster)if(p.Id==id)return p.Face==f&&p.Skin==k&&p.Hair==h;return false;}
                bool delivered=adam.Active&&observer.Active&&Has(host,adam.Self,3,2,1)&&Has(observer,adam.Self,3,2,1)&&Has(adam,host.Self,1,1,2)&&Has(adam,observer.Self,2,4,0);
                Check(delivered,tag+"real hello and roster preserve face 3 for host and third player; other avatars keep separate looks");
                if(!delivered)yield break;
                // Seat lookup and avatar path run synchronously, with no Update while we borrow the isolated session.
                lan=observer;UpdateLanBodies();
                Check(lanBodies.TryGetValue(adam.Self,out var body)&&ExpeditionSurvivorVisual.HasImportedHead(body)&&
                    lanBodies.TryGetValue(host.Self,out var other)&&ExpeditionSurvivorVisual.HasImportedHead(other),
                    tag+"the third player sees detailed imported heads for both announced appearance IDs");
                if(SurvivorLooks088.Ready){
                    lanBodies.TryGetValue(adam.Self,out var realAdam);lanBodies.TryGetValue(host.Self,out var realHost);
                    Check(SurvivorLooks088.Ready.Matches(realAdam,3,2,1)&&SurvivorLooks088.Ready.Matches(realHost,1,1,2),
                        LookProof+"real LAN third player renders independent face weights and skin atlas references from roster");
                }
                lan=adam;var personal=GuestWorldState(data.Seed,5);
                Check(personal.dFace==3&&personal.dSkin==2&&personal.dHair==1,tag+"guest world construction preserves its own announced face, not the host or draft");
            }finally{
                lan=null;foreach(var b in lanBodies.Values)if(b){b.SetActive(false);Destroy(b);}
                lanBodies.Clear();lanBodyLooks.Clear();host.Dispose();adam.Dispose();observer.Dispose();
            }
        }
    }
}
