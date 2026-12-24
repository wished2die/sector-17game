using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string Cf="Containment: ";
        bool PhysicalUse(Interaction action){return action && DungeonProbeAround(action,out var feet) && DungeonUse(action,feet);}
        static Interaction FindDevice(Transform h,ActionKind kind, string code=null)=>
            Array.Find(h.GetComponentsInChildren<Interaction>(),i=>i.Kind==kind&&(code==null||i.Code==code));
        static BoxCollider Footprint(Transform h)=>Array.Find(h.GetComponentsInChildren<BoxCollider>(),b=>b.name=="Несущая плита");
        static bool DownFloor(Transform h,float x,float z){
            return Physics.Raycast(h.TransformPoint(Hv(x,1.4f,z)),Vector3.down,out var hit,1.65f,1<<8,QueryTriggerInteraction.Ignore)&&
                Mathf.Abs(h.InverseTransformPoint(hit.point).y)<.12f;
        }
        bool WalkCampus(Transform h,params Vector2[] path){
            foreach(var p in path){
                var goal=h.TransformPoint(Hv(p.x,.06f,p.y));
                for(int n=0;n<1700;n++){var delta=goal-PlayerPosition;delta.y=0;if(delta.sqrMagnitude<.025f)break;
                    controller.Move(delta.normalized*.14f-Vector3.up*.067f);}
                if(Vector2.Distance(new Vector2(PlayerPosition.x,PlayerPosition.z),new Vector2(goal.x,goal.z))>.32f||
                    Mathf.Abs(PlayerPosition.y-goal.y)>.54f){Debug.Log("Containment obstructed: "+h.InverseTransformPoint(PlayerPosition)+" => "+p);return false;}
            }
            return true;
        }
        void CheckWorldOpticSensor(string name,Camera optic)
        {
            var hd=optic?optic.GetComponent<HDAdditionalCameraData>():null;
            var source=eye.GetComponent<HDAdditionalCameraData>();
            bool isolated=hd&&source&&
                (source.volumeLayerMask.value&SectorCapture.WorldOpticExposureMask)==0&&
                hd.volumeLayerMask.value==(source.volumeLayerMask.value|SectorCapture.WorldOpticExposureMask)&&
                hd.volumeAnchorOverride==optic.transform;
            // StandardRequest renders in HDRP CustomUserHistory0, not the normal Game history.
            // Look up that exact rendered optic, never create a new unevaluated HDCamera.
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
            var channelType=typeof(HDCamera).GetNestedType("HistoryChannel",System.Reflection.BindingFlags.NonPublic);
            var tryGet=channelType==null?null:typeof(HDCamera).GetMethod("TryGet",flags,null,new[]{typeof(Camera),typeof(HDCamera).MakeByRefType(),typeof(int),channelType},null);
            Exposure rendered=null;
            if(optic&&tryGet!=null)
            {
                object[] args={optic,null,0,Enum.Parse(channelType,"CustomUserHistory0")};
                if((bool)tryGet.Invoke(null,args)&&args[1] is HDCamera actual)
                    rendered=actual.volumeStack.GetComponent<Exposure>();
            }
            // Resolve the original player's own volume mask independently, to prove the
            // sensor gain did not overwrite world lighting even in a hidden render test.
            float worldEV=float.NaN;var manager=VolumeManager.instance;
            if(source&&manager.isInitialized)
            {
                var stack=manager.CreateStack();
                try
                {
                    manager.Update(stack,source.volumeAnchorOverride?source.volumeAnchorOverride:eye.transform,source.volumeLayerMask);
                    var worldExposure=stack.GetComponent<Exposure>();
                    if(worldExposure&&worldExposure.mode.value==ExposureMode.Fixed)worldEV=worldExposure.fixedExposure.value;
                }
                finally{manager.DestroyStack(stack);}
            }
            float opticEV=rendered?rendered.fixedExposure.value:float.NaN;
            Check(isolated&&rendered&&rendered.mode.value==ExposureMode.Fixed&&
                  Mathf.Abs(opticEV-SectorCapture.WorldOpticEV)<.01f&&!float.IsNaN(worldEV)&&
                  worldEV>opticEV+2f,Cf+name+" actual rendered HDRP sensor EV="+opticEV.ToString("F2")+
                  " vs gameplay EV="+worldEV.ToString("F2")+"; private optic layer and anchor");
        }

        void SaveContainmentOptic(string name,RenderTexture target,string label)
        {
            var previous=RenderTexture.active;Texture2D frame=null;
            try
            {
                if(!target||!target.IsCreated())throw new InvalidOperationException("HDRP optic produced no actual render target");
                RenderTexture.active=target;
                frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0);frame.Apply();
                string folder=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"Containment-views");
                Directory.CreateDirectory(folder);File.WriteAllBytes(Path.Combine(folder,name+".png"),frame.EncodeToPNG());
                var palette=new System.Collections.Generic.HashSet<Color32>();var pixels=frame.GetPixels32();
                int samples=0,readable=0,pink=0;double lumaSum=0;
                for(int i=0;i<pixels.Length;i+=101)
                {
                    Color32 c=pixels[i];palette.Add(c);samples++;
                    float luma=(54*c.r+183*c.g+19*c.b)/256f;lumaSum+=luma;
                    if(luma>=12f)readable++;
                    if(c.r>=225&&c.b>=225&&c.g<=25)pink++;
                }
                // Retain original distinct-colour threshold; now also reject an almost entirely
                // black image such as the old B2 main view which merely contained 40 dark colours.
                Check(palette.Count>24,Cf+name+" "+label+" rendered distinct scene colours: "+palette.Count);
                Check(samples>0&&readable>=samples*.12f&&pink==0,Cf+name+" real readable pixels >=12 luma="+readable+"/"+samples+
                      ", mean luma="+(samples>0?lumaSum/samples:0).ToString("F2")+", error-magenta="+pink);
            }
            finally{RenderTexture.active=previous;if(frame)Destroy(frame);}
        }

        IEnumerator CaptureCampusView(string name,Transform floor,Vector3 from,Vector3 at)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)yield break;
            bool oldRun=landscapeRun;landscapeRun=true;
            var node=new GameObject("QA external containment survey");
            var camera=node.AddComponent<Camera>();camera.CopyFrom(eye);camera.enabled=false;
            camera.transform.position=floor.TransformPoint(from);camera.transform.LookAt(floor.TransformPoint(at));
            camera.fieldOfView=72;camera.nearClipPlane=.09f;camera.farClipPlane=92f;
            camera.backgroundColor=new Color(.07f,.09f,.08f);
            var target=RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGB32);
            try
            {
                // MoveTo changes rooms synchronously. Apply the actual current interior ambience,
                // without advancing the clock, creatures, doors or a test interaction.
                Physics.SyncTransforms();UpdateAmbience();
                SectorCapture.SetupWorldOptic(camera,eye);
                for(int i=0;i<6;i++)
                {
                    yield return null;
                    bool rendered=true;
                    try{SectorCapture.Render(camera,target);}
                    catch(Exception e){Check(false,Cf+name+" actual HDRP render: "+e.Message);rendered=false;}
                    if(!rendered)yield break;
                }
                try{CheckWorldOpticSensor(name,camera);SaveContainmentOptic(name,target,"offscreen camera");}
                catch(Exception e){Check(false,Cf+name+" capture: "+e.Message);}
            }
            finally
            {
                camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);Destroy(node);
                landscapeRun=oldRun;
            }
        }

        IEnumerator CaptureSelectedSecurity(string name)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)yield break;
            bool oldRun=landscapeRun;landscapeRun=true;
            try
            {
                if(panel!=Panel.Security||relayDown||blackout>0)
                {Check(false,Cf+name+" requires a powered selected live CCTV");yield break;}
                // Use the ordinary live feed, not the survey camera. RefreshSecurity remains
                // the one path that can report an observed 096 / 173 / 895 frame.
                Physics.SyncTransforms();UpdateAmbience();
                for(int i=0;i<6;i++)
                {
                    yield return null;
                    nextFeed=0;bool rendered=true;
                    try{RefreshSecurity();}
                    catch(Exception e){Check(false,Cf+name+" actual live CCTV: "+e.Message);rendered=false;}
                    if(!rendered)yield break;
                }
                CheckWorldOpticSensor(name,feedCamera);
                if(!feedTexture||!feedTexture.IsCreated())yield break;
                try{SaveContainmentOptic(name,feedTexture,"actual selected CCTV");}
                catch(Exception e){Check(false,Cf+name+" actual CCTV capture: "+e.Message);}
            }
            finally{landscapeRun=oldRun;}
        }
        IEnumerator CampusWalkthrough(){
            var cells=world.ResearchSites;
            var cell=cells.Count>0?cells[0]:world.Sites.CellFor(SiteKind.Laboratory);
            var site=world.SiteCenter(cell.x,cell.y);world.LoadAround(site,true);
            var block=Array.Find(generated.GetComponentsInChildren<ResearchBlock>(),b=>(b.transform.position-site).sqrMagnitude<2);
            Check(block && TestLabEntry(block.Access),Cf+"enter the site's existing street door and walk into B1");
            if(!OnResearchFloor)yield break;
            var lab=interior;var lift=FindDevice(lab.Structure,ActionKind.LowerLevel);
            Array.Clear(state.clearance,0,state.clearance.Length);
            Check(PhysicalUse(lift)&&interior==lab,Cf+"uncleared character cannot take the B1 lift");
            state.clearance[0]=state.clearance[1]=state.clearance[2]=true;
            bool foundLift=DungeonProbeAround(lift,out var b1Feet);
            Check(foundLift&&DungeonUse(lift,b1Feet)&&location==Location.Wing,Cf+"authorised lift enters B2 via its actual control");
            if(location!=Location.Wing)yield break;Physics.SyncTransforms();
            var b=interior;var h=b.CampusB2;var deck=Footprint(h);var bounds=deck.bounds;
            var outdoor=new LanPeer{Area=0,Space="0",Position=b1Feet};
            var wingPeer=new LanPeer{Area=(int)Location.Wing,Space=LanLocalSpace,Position=PlayerPosition,Outside=b1Feet,HadOutside=true};
            Check(AcceptCampusLift(outdoor,wingPeer),Cf+"host validates real attached B1-to-B2 arrival");
            var different=new LanPeer{Area=wingPeer.Area,Space="6:00000000",Position=wingPeer.Position};
            var remotePad=new LanPeer{Area=wingPeer.Area,Space=wingPeer.Space,Position=wingPeer.Position+Vector3.right*50};
            Check(!AcceptCampusLift(outdoor,different)&&!AcceptCampusLift(outdoor,remotePad),Cf+"host refuses unrelated room or unrecognised landing");
            yield return CaptureCampusView("B2-main",h,Hv(3,2.4f,5),Hv(-12,2,52));
            yield return CaptureCampusView("B2-106",b.Bay106,Hv(9,1,-17),Hv(0,1.3f,1));
            Check(bounds.size.x>=125.9f&&bounds.size.z>=167.9f,Cf+"B2 deck spans "+bounds.size.x+" x "+bounds.size.z+" m");
            Check(b.Resident173&&b.Resident173.Profile?.code=="173"&&b.Resident173.transform.IsChildOf(b.Bay173)&&
                b.Resident106&&b.Resident106.Profile?.code=="106"&&b.Resident106.transform.IsChildOf(b.Bay106),
                Cf+"existing statue and old man inhabit their actual assigned chambers");
            Check(b.Bay055 && Vector3.Distance(b.Bay055.position,b.Resident173.Home)>50&&
                Vector3.Distance(b.Bay055.position,b.Resident106.Home)>50&&b.Bay055.GetComponentsInChildren<Creature>().Length==0,
                Cf+"shielded 055 room separated from both anomalous residents; no invented likeness");
            var remote=FindDevice(h,ActionKind.ContainmentStation,"106");
            Check(remote&&Vector3.Distance(remote.transform.position,b.Resident106.Home)>=60&&
                Physics.Linecast(b.Resident106.Eyes,b.Bay106.TransformPoint(Hv(8,1.6f,0)),1<<8,QueryTriggerInteraction.Ignore)&&
                b.Bay106.localPosition.y>2,Cf+"separate 106 post at least 60 m away and raised enclosed cell");
            Check(b.CampusB2.GetComponentInChildren<ContainmentShift>()&&
                WalkCampus(h,new Vector2(0,8),new Vector2(-36,8),new Vector2(-36,17)),
                Cf+"walk from entrance to the furnished shift room through its physical doorway");
            Teleport(h.TransformPoint(Hv(0,.1f,9)),0);Physics.SyncTransforms();
            Check(WalkCampus(h,new Vector2(0,102),new Vector2(35,102),new Vector2(36,114))&&DownFloor(h,36,116),
                Cf+"walk the long main gallery and enter the secondary enclosure of 106");
            var lock173=b.Bay173.TransformPoint(Hv(-7,.06f,-4.8f));Teleport(lock173,0);
            pawn.LookAt(new Vector3(b.Resident173.Eyes.x,pawn.position.y,b.Resident173.Eyes.z));eye.transform.LookAt(b.Resident173.Eyes);blinkClock=0;
            Physics.SyncTransforms();
            Check(b.PaneLeft && b.PaneRight && b.PaneLeft.enabled && b.PaneRight.enabled && !b.StatueSeal.Open &&
                WatchesThrough173Pane(b.Resident173),Cf+"watching the statue through the solid observation glazing is real sight");
            var cam=FindDevice(h,ActionKind.ContainmentStation,"106");
            bool selected106=PhysicalUse(cam)&&panel==Panel.Security&&b.Feeds[feedIndex].Label.StartsWith("106");Check(selected106,
                Cf+"staff console opens the external containment feed");if(selected106)yield return CaptureSelectedSecurity("live-B2-106");Open(null);
            var seals=b.Bay055.GetComponentsInChildren<Interaction>().Where(i=>i.Kind==ActionKind.Door).ToArray();
            Check(seals.Length==2&&PhysicalUse(seals[0])&&b.ArchiveSeal.Open,Cf+"055 has two-sided accessible card control");
            var safe=b.Bay055.TransformPoint(Hv(0,0,-6));b.StepArchiveSeal(safe,0);b.StepArchiveSeal(safe,3);
            Check(!b.ArchiveSeal.Open,Cf+"055 card door closes automatically after the vestibule empties");
            var freight=FindDevice(h,ActionKind.Freight);bool foundFreight=DungeonProbeAround(freight,out var b2Feet);
            wingPeer.Position=b2Feet;
            Check(foundFreight&&DungeonUse(freight,b2Feet)&&location==Location.Vault,Cf+"B2 freight control reaches B3");
            if(location!=Location.Vault)yield break;
            var v=interior;var hub=v.CampusB3;Physics.SyncTransforms();bounds=Footprint(hub).bounds;
            var vaultPeer=new LanPeer{Area=(int)Location.Vault,Space=LanLocalSpace,Position=PlayerPosition,Outside=b1Feet,HadOutside=true};
            Check(AcceptCampusLift(wingPeer,vaultPeer),Cf+"host validates same-site B2-to-B3 through the freight landing");
            yield return CaptureCampusView("B3-096",v.Bay096,Hv(-10,2.4f,-10),Hv(0,2.2f,0));
            Check(bounds.size.x>=95.9f&&bounds.size.z>=101.9f,Cf+"B3 deck spans "+bounds.size.x+" x "+bounds.size.z+" m");
            Check(v.Resident049&&v.Resident049.transform.IsChildOf(v.Bay049)&&v.Resident096&&v.Resident096.transform.IsChildOf(v.Bay096)&&
                Vector3.Distance(v.Resident049.Home,v.Resident096.Home)>45,Cf+"live 049 and 096 occupy separate cells");
            bool shell=true;var ctr=v.Bay096.TransformPoint(Hv(0,2.5f,0));
            foreach(var dir in new[]{Vector3.up,Vector3.down,Vector3.left,Vector3.right,Vector3.forward,Vector3.back}){
                shell&=Physics.Raycast(ctr,dir,out var hit,2.86f,1<<8,QueryTriggerInteraction.Ignore)&&
                    Mathf.Abs(hit.distance-2.5f)<.18f&&hit.collider.transform.IsChildOf(v.Bay096);
            }
            Check(shell && v.Feeds.All(f=>!f.Lens.IsChildOf(v.Bay096)) && v.Bay096.GetComponentsInChildren<Camera>().Length==0,
                Cf+"096's steel box has five metres clear in all axes and no lens inside");
            var station=FindDevice(hub,ActionKind.ContainmentStation,"096");v.Read096Panel();
            Check(PhysicalUse(station)&&v.PressureContact&&v.LaserContact,Cf+"both external non-imaging instruments register the live inmate");
            var ctrl=v.Resident096.GetComponent<CharacterController>();var old=v.Resident096.Position;ctrl.enabled=false;
            v.Resident096.transform.position=v.Bay096.TransformPoint(Hv(0,.06f,-7));ctrl.enabled=true;Physics.SyncTransforms();v.Read096Panel();
            Check(!v.PressureContact&&!v.LaserContact,Cf+"both instruments clear when the actual inmate leaves");
            ctrl.enabled=false;v.Resident096.transform.position=old;ctrl.enabled=true;Physics.SyncTransforms();v.Read096Panel();
            var monitor=FindDevice(hub,ActionKind.ContainmentStation,"049");
            bool selected049=PhysicalUse(monitor)&&panel==Panel.Security&&v.Feeds[feedIndex].Label.StartsWith("049");Check(selected049,Cf+"049 can be observed remotely without entering its cell");if(selected049)yield return CaptureSelectedSecurity("live-B3-049");Open(null);
            var work=FindDevice(hub,ActionKind.Workbench);Check(PhysicalUse(work)&&panel==Panel.Workbench,Cf+"service dispatch has a usable workbench");Open(null);
            var pad=FindDevice(hub,ActionKind.Keypad);var tape=Array.Find(hub.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Note&&i.Variant==10);
            Check(PhysicalUse(pad)&&panel==Panel.Keypad&&tape&&v.Feeds.Count>=3,Cf+"the original code gate, tape 10 and freight CCTV still exist and are accessible");Open(null);
            var exit=FindDevice(hub,ActionKind.Exit);
            bool foundExit=DungeonProbeAround(exit,out var b3Feet);vaultPeer.Position=b3Feet;
            Check(foundExit&&DungeonUse(exit,b3Feet)&&location==Location.Wing&&interior==b,Cf+"B3 returns to the same B2 freight landing");
            wingPeer.Position=PlayerPosition;Check(AcceptCampusLift(vaultPeer,wingPeer),Cf+"host validates the exact B3-to-B2 return");
            Check(PhysicalUse(FindDevice(h,ActionKind.Exit))&&OnResearchFloor&&interior==lab,Cf+"B2 returns to the original B1");
        }
        IEnumerator VerifyNewContainment(){
            if(!verifying||!SaveDisk.TestMode||started||lan!=null){Check(false,Cf+"requires a disposable world");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-Containment-"+Guid.NewGuid().ToString("N"));
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=3;verifyWorldLayoutVersion=3;
                if(!OpenWildFixture(1,781433)){Check(false,Cf+"fixture unavailable");yield break;}
                yield return null;
                try{VerifyFactionCampus();}catch(Exception e){Check(false,Cf+"faction fixture: "+e);}
                var walk=CampusWalkthrough();
                while(true)
                {
                    object next=null;bool continuing=false;
                    try{continuing=walk.MoveNext();if(continuing)next=walk.Current;}
                    catch(Exception e){Check(false,Cf+"fixture: "+e);break;}
                    if(!continuing)break;
                    yield return next;
                }
                if(location==Location.Laboratory&&OnResearchFloor)TestLabExit();
            }finally{if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;}
        }
    }
}
