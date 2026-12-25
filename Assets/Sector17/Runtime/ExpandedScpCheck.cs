using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool ExpandedScpUse(Interaction action)
        {
            if(!action||!action.gameObject.activeInHierarchy||!LootStandingRay(action,out var feet)||!LootAim(action,feet))return false;
            var hit=FindInteraction(false);if(hit!=action)return false;
            if(action.Kind==ActionKind.ExpandedScpAccess&&action.GetComponentInParent<ExpandedScpAccess>() is ExpandedScpAccess access&&access.Gate!=null)
            {
                float boundary=access.Part=="gate-lcz"?Interior.ExpandedLczBoundary:Interior.ExpandedHczBoundary;
                if(!access.Gate.Open&&interior.ExpandedComplexZ(PlayerPosition)>=boundary)return false;
            }
            AdvanceInteraction(hit,true,true,.02f);
            if(hit.Hold>0&&holding==hit)AdvanceInteraction(hit,false,true,4+hit.Hold);
            return true;
        }

        bool ExpandedScpEnterB1(Vector3 site,out ResearchBlock block)
        {
            block=null;world.LoadAround(site,true);Physics.SyncTransforms();
            float best=1e9f;
            foreach(var b in generated.GetComponentsInChildren<ResearchBlock>())
            {
                float d=(b.transform.position-site).sqrMagnitude;if(d<best){best=d;block=b;}
            }
            if(!block)return false;
            OpenResearchBlock(block);block.Slide(1f);
            Teleport(block.transform.TransformPoint(new Vector3(0,.15f,ResearchBlock.Threshold+1)),0);
            CrossResearchDoor(.05f);return OnResearchFloor;
        }

        // These captures are optional QA only. Use the actual gameplay camera and
        // current underground HDRP ambience; no extra lights/exposure or free camera.
        IEnumerator ExpandedScpVisualFrame(string name,Interior wing,Vector3 localFeet,Vector3 localLook,ExpandedScpAccess gate=null,bool open=false)
        {
            var floor=wing.Structure;Vector3 oldFeet=PlayerPosition;float oldYaw=yaw,oldPitch=pitch;
            int oldMask=eye.cullingMask;bool oldCapture=captureWeaponPose;
            Texture2D image=null;
            try{
                captureWeaponPose=true;eye.cullingMask=oldMask&~(1<<11);noticeUntil=0;
                Vector3 p=floor.TransformPoint(localFeet);Physics.SyncTransforms();
                bool grounded=Physics.Raycast(p+Vector3.up*1.35f,Vector3.down,out var support,1.8f,1<<8,QueryTriggerInteraction.Ignore)&&
                    support.collider.transform.IsChildOf(floor)&&support.normal.y>.65f&&Mathf.Abs(floor.InverseTransformPoint(support.point).y)<.2f;
                Vector3 feet=grounded?support.point+Vector3.up*.075f:p;
                bool clear=grounded&&!Physics.CheckCapsule(feet+Vector3.up*.34f,feet+Vector3.up*1.42f,.31f,1<<8,QueryTriggerInteraction.Ignore);
                Check(clear,"Expanded SCP visual "+name+": real supported floor and clear standing capsule");
                if(!clear)yield break;
                Teleport(feet,0);ReclamationLook(floor.TransformPoint(localLook));Physics.SyncTransforms();UpdateAmbience();
                bool playerPose=controller.enabled&&Vector3.Distance(PlayerPosition,feet)<.2f&&interior==wing&&ExpandedScpActive;
                Check(playerPose,"Expanded SCP visual "+name+": actual seated-free gameplay eye remains on permitted B2 floor");
                if(!playerPose)yield break;
                float expectedEV=relayDown||blackout>0?3.6f:name=="081-scp-lcz-archive"?5.25f:4.2f;
                Check(Mathf.Abs(s17Lighting.CurrentExpandedB2ExposureEV-expectedEV)<.06f&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-expectedEV)<.06f&&
                    float.IsNaN(ExpandedScpEyeExposure(floor.TransformPoint(new Vector3(64f,1.65f,0)),false)),
                    "Expanded SCP visual "+name+": local actual eye EV "+expectedEV+" and no adaptation outside B2 bounds");
                if(gate){
                    // A central torso-height ray must hit the actual gate leaf while
                    // closed and must clear the same aperture after the real F unlock.
                    Vector3 center=gate.transform.TransformPoint(new Vector3(0,1.35f,0));
                    Vector3 normal=gate.transform.forward;
                    bool collision=Physics.Raycast(center-normal*1.3f,normal,out var hit,2.6f,1<<8,QueryTriggerInteraction.Ignore);
                    bool blocked=collision&&hit.collider.transform.IsChildOf(gate.transform)&&hit.collider.bounds.size.y>2.5f;
                    bool correct=gate.Gate!=null&&gate.Gate.Open==open&&(open?!collision:blocked);
                    Check(correct,"Expanded SCP visual "+name+": actual central gate collision "+(open?"clear":"blocked by solid leaf"));
                    if(!correct)yield break;
                }
                yield return SaveSettledCleanView(name);
                string png=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"Clean-views",name+".png");
                image=new Texture2D(2,2,TextureFormat.RGB24,false);
                bool decoded=File.Exists(png)&&ImageConversion.LoadImage(image,File.ReadAllBytes(png),false)&&image.width==1440&&image.height==810;
                if(!decoded){Check(false,"Expanded SCP visual "+name+": actual captured PNG unreadable");yield break;}
                var pixels=image.GetPixels32();var rank=new int[256];int n=0,readable=0,white=0,pink=0;double sum=0;
                // Central 90% region: real display-referred 8-bit luma, excluding thin outer edges.
                for(int yy=40;yy<770;yy+=8)for(int xx=72;xx<1368;xx+=8){
                    var c=pixels[yy*1440+xx];int l=(54*c.r+183*c.g+19*c.b)/256;
                    rank[l]++;sum+=l;n++;if(l>=12)readable++;
                    if(c.r>=250&&c.g>=250&&c.b>=250)white++;
                    if(c.r>=225&&c.b>=225&&c.g<=25)pink++;
                }
                int p90=0,count=0;for(int i=0;i<256;i++){count+=rank[i];if(count>=n*.9f){p90=i;break;}}
                double mean=sum/Math.Max(1,n);
                Debug.Log($"Expanded SCP actual PNG {name} ROI n={n} mean={mean:F2} p90={p90} readable={readable}/{n} near-white={white}/{n} error-magenta={pink}/{n} gameplayEV={s17Lighting.CurrentExposureEV:F2}");
                // The old optic QA accepts >=12% readable pixels. Keep that real-scene
                // minimum and reject broad clipping/black rather than equating richness
                // of a few dark colours with a legible underground room.
                Check(n>0&&mean>=8&&p90>=20&&readable>=n*.12f&&white<=n*.15f&&pink<=Math.Max(2,n/1000),
                    "Expanded SCP visual "+name+": existing underground HDRP readable without broad black/white clipping or error-magenta");
            }
            finally{
                if(image)Destroy(image);eye.cullingMask=oldMask;
                Teleport(oldFeet,oldYaw);pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(oldPitch,0,0);
                Physics.SyncTransforms();captureWeaponPose=oldCapture;UpdateAmbience();
            }
        }
        int ExpandedHiddenRooms()=>survivalRooms.Keys.Count(k=>k.StartsWith("Wing/",StringComparison.Ordinal)||
            k.StartsWith("Vault/",StringComparison.Ordinal));

        IEnumerator VerifyExpandedScp()
        {
            if(!SaveDisk.TestMode||started||lan!=null){Check(false,"Expanded SCP needs disposable world");yield break;}
            bool visual=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-expanded-scp-visual")>=0;
            if(visual&&SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
            {Check(false,"Expanded SCP visual requires real graphics");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            bool oldBase=verifyNoStarterBase,oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldShop=verifyShopVersion,oldBridge=verifyBridgeStyleVersion,
                oldUrban=verifyUrbanStyleVersion,oldLayout=verifyWorldLayoutVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","ExpandedScp081-"+Guid.NewGuid().ToString("N"));
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=7;verifyNoStarterBase=true;
                if(!OpenWildFixture(2,781433)){Check(false,"Expanded SCP old V7 fixture");yield break;}
                var oldLots=world.UrbanPlan.Buildings.ToArray();var oldStreets=world.UrbanPlan.Streets.ToArray();
                bool oldMonument=world.TryReclamationSite(out var oldSite,out var oldApproach);
                Check(oldMonument&&!world.HasStarterBase&&state.noStarterBase,"Expanded SCP previous V7 site and no-base state");
                BackToTitle();verifyWorldLayoutVersion=Interior.ExpandedComplexLayout;
                if(!OpenWildFixture(1,781433)){Check(false,"Expanded SCP V8 actual slot");yield break;}
                Check(world.WorldLayoutVersion==8&&state.noStarterBase&&!world.HasStarterBase,"Expanded SCP V8 world preserves continuous survival");
                Check(oldStreets.SequenceEqual(world.UrbanPlan.Streets)&&SameV3Lots(oldLots,world.UrbanPlan.Buildings,true,out _)&&
                    world.TryReclamationSite(out var newSite,out var newApproach)&&newSite==oldSite&&newApproach==oldApproach,
                    "Expanded SCP V8 preserves V6 city and V7 reclamation reservations exactly");
                var site=world.Nearest(PlayerPosition,SiteKind.Laboratory);
                bool entered=ExpandedScpEnterB1(site,out var block);
                Check(block&&entered,"Expanded SCP original B1 threshold remains physical");
                if(!entered)yield break;
                state.clearance[0]=true;relayDown=false;blackout=0;
                var original=interior;
                var labDoor=FindDevice(original.Structure,ActionKind.Door);
                string ordinaryKey=null;
                if(labDoor){state.clearance[labDoor.Variant]=true;Activate(labDoor);ordinaryKey=labDoor.Key;
                    Check(labDoor.Door.Open&&ExpandedScpMarked(labDoor.Key,"lab-open"),"Expanded SCP ordinary B1 door records stable progress");}
                var lower=FindDevice(interior.Structure,ActionKind.LowerLevel);
                Check(lower!=null,"Expanded SCP original B1 lower elevator retained");
                if(!lower)yield break;
                Activate(lower);Physics.SyncTransforms();
                Check(ExpandedScpActive&&interior!=original&&interior.Structure.position.y<block.transform.position.y,
                    "Expanded SCP original elevator enters actual anchored underground B2");
                if(!ExpandedScpActive)yield break;
                var wing=interior;
                var allFixtures=wing.Structure.GetComponentsInChildren<Light>(true);
                var batteryFixtures=allFixtures.Where(l=>l.name.StartsWith("V8 emergency fixture ",StringComparison.Ordinal)).ToArray();
                var poweredFixtures=allFixtures.Where(l=>l.name.StartsWith("V8 powered fixture ",StringComparison.Ordinal)).ToArray();
                Check(batteryFixtures.Length==8&&batteryFixtures.All(l=>l.enabled&&
                    l.lightUnit==UnityEngine.Rendering.LightUnit.Candela&&
                    ((l.type==LightType.Spot&&Mathf.Abs(l.intensity-1800f)<.1f)||(l.type==LightType.Point&&Mathf.Abs(l.intensity-950f)<.1f))&&
                    l.range<=9f&&l.shadows==LightShadows.Soft&&l.transform.parent.name.StartsWith("V8 emergency battery ",StringComparison.Ordinal))&&
                    batteryFixtures.Count(l=>l.type==LightType.Point)==4&&batteryFixtures.Count(l=>l.type==LightType.Spot)==4,
                    "Expanded SCP four actual diffuse and four directional native-candela battery heads independently mounted on both approaches");
                var actualSpots=poweredFixtures.Where(l=>l.type==LightType.Spot).ToArray();
                var actualGlobes=poweredFixtures.Where(l=>l.type==LightType.Point).ToArray();
                Check(poweredFixtures.Length==16&&poweredFixtures.All(l=>l.enabled&&l.lightUnit==UnityEngine.Rendering.LightUnit.Candela)&&
                    actualSpots.Length==14&&actualSpots.All(l=>Vector3.Dot(l.transform.forward,Vector3.down)>.999f&&
                        Mathf.Abs(l.intensity-(l.name.Contains("aisle/")?4400f:4200f))<.1f&&l.range<=15f)&&
                    actualGlobes.Length==2&&actualGlobes.All(l=>Mathf.Abs(l.intensity-650f)<.1f&&l.range<=6.5f&&l.shadows==LightShadows.Soft)&&
                    poweredFixtures.Count(l=>l.shadows!=LightShadows.None)==10,
                    "Expanded SCP real native-candela room high-bays, diffuse globes and corridor lights with bounded local shadow/range");
                Debug.Log("Expanded SCP fixture photometry "+string.Join("; ",batteryFixtures.Concat(poweredFixtures)
                    .Select(l=>l.name+"="+l.intensity+" "+l.lightUnit+"/"+l.type+" range "+l.range)));
                ExpandedScpAccess Device(string part)=>Array.Find(interior.Structure.GetComponentsInChildren<ExpandedScpAccess>(true),x=>x.Part==part);
                var card1=Device("card-lcz");var card2=Device("card-hcz");var gate1=Device("gate-lcz");var gate2=Device("gate-hcz");
                Check(card1&&card2&&gate1&&gate2,"Expanded SCP four actual checkpoint devices");
                if(!card1||!card2||!gate1||!gate2)yield break;
                Check(GetRtDestinations().Any(d=>d.Id=="rt_scp_entrance")&&
                    !GetRtDestinations().Any(d=>d.Id=="rt_scp_lcz"||d.Id=="rt_scp_hcz")&&
                    !ExpandedScpAllowsPoint(wing.Structure.TransformPoint(new Vector3(0,0,10))),
                    "Expanded SCP RT locator cannot bypass locked entrance checkpoint");
                if(visual)yield return ExpandedScpVisualFrame("081-scp-entrance-lcz-locked",wing,new Vector3(0,0,3.0f),new Vector3(0,2.7f,9),gate1,false);
                ActivateExpandedScp(gate1.Use);ActivateExpandedScp(card2.Use);
                Check(!gate1.Gate.Open&&!ExpandedScpMarked(wing.ExpandedComplexKey,"card-hcz")&&!ExpandedScpCanFreight(),
                    "Expanded SCP cannot skip LCZ credential or B3 lock");
                Check(ExpandedScpUse(card1.Use)&&!card1.Token.activeSelf,"Expanded SCP actual F picks unique first credential");
                relayDown=true;yield return null;yield return null;
                Check(poweredFixtures.Length==16&&poweredFixtures.All(l=>!l.enabled)&&batteryFixtures.Length==8&&batteryFixtures.All(l=>l.enabled),
                    "Expanded SCP real B1 power loss disables all new mains fixtures but emergency battery lighting remains");
                bool poweredUse=ExpandedScpUse(gate1.Use);
                Check(poweredUse&&!gate1.Gate.Open,"Expanded SCP actual no-power F lock rejects card");
                if(visual)yield return ExpandedScpVisualFrame("081-scp-entrance-emergency-only",wing,new Vector3(0,0,3f),new Vector3(0,2.7f,9),gate1,false);
                relayDown=false;yield return null;yield return null;
                Check(poweredFixtures.Length==16&&poweredFixtures.All(l=>l.enabled)&&batteryFixtures.Length==8&&batteryFixtures.All(l=>l.enabled),
                    "Expanded SCP real B1 power restoration enables all new mains fixtures without disturbing battery lighting");
                bool use1=ExpandedScpUse(gate1.Use);gate1.Gate.Tick(1f);Physics.SyncTransforms();
                Check(use1&&gate1.Gate.Open&&!gate2.Gate.Open,"Expanded SCP actual first reader opens LCZ");
                if(visual)yield return ExpandedScpVisualFrame("081-scp-entrance-lcz-open",wing,new Vector3(0,0,3.0f),new Vector3(0,2.7f,9),gate1,true);
                Check(GetRtDestinations().Any(d=>d.Id=="rt_scp_lcz_archive")&&!GetRtDestinations().Any(d=>d.Id=="rt_scp_hcz"),
                    "Expanded SCP unlocked LCZ RT rooms visible, HCZ still protected");
                Teleport(wing.Structure.TransformPoint(new Vector3(0,.06f,6)),0);
                Check(WalkCampus(wing.Structure,new Vector2(0,13),new Vector2(0,14),new Vector2(-12,14),new Vector2(-12,19)),
                    "Expanded SCP physical route from ENTRANCE through LCZ to archive");
                if(visual)yield return ExpandedScpVisualFrame("081-scp-lcz-archive",wing,new Vector3(-12,0,19),new Vector3(-12,1.45f,25));
                var supply=Array.Find(wing.Structure.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.HouseCrate&&i.Key.Contains("/complex-v8/lcz-archive/"));
                Check(supply!=null,"Expanded SCP actual persistent LCZ supply crate exists");
                string lootKey=supply?supply.Key:"";int[] lootSlots=null,lootCounts=null;
                if(supply)
                {
                    bool opened=LootStandingRay(supply,out var feet)&&LootActivate(supply,feet);
                    var box=activeHouseCrate;int moved=0;
                    if(opened&&box!=null)for(int i=0;i<box.counts.Length&&moved==0;i++)if(box.counts[i]>0)moved=TakeHouseStack(i);
                    Check(opened&&moved>0,"Expanded SCP real LCZ F crate transfers a real generated stack");
                    if(box!=null){lootSlots=(int[])box.slots.Clone();lootCounts=(int[])box.counts.Clone();}
                    Open(null);
                }
                bool picked2=ExpandedScpUse(card2.Use);
                // Return from archive to the central reader without crossing the still-locked HCZ.
                Teleport(wing.Structure.TransformPoint(new Vector3(0,.06f,34)),0);
                if(visual)yield return ExpandedScpVisualFrame("081-scp-hcz-locked",wing,new Vector3(0,0,31),new Vector3(0,2.7f,37),gate2,false);
                bool use2=ExpandedScpUse(gate2.Use);gate2.Gate.Tick(1f);Physics.SyncTransforms();
                Check(picked2&&use2&&gate2.Gate.Open&&!card2.Token.activeSelf,"Expanded SCP actual second credential opens HCZ");
                if(visual)yield return ExpandedScpVisualFrame("081-scp-hcz-open",wing,new Vector3(0,0,31),new Vector3(0,2.7f,37),gate2,true);
                Check(GetRtDestinations().Any(d=>d.Id=="rt_scp_hcz")&&ExpandedScpAllowsPoint(wing.Structure.TransformPoint(new Vector3(0,0,40))),
                    "Expanded SCP completed HCZ RT paths exposed");
                Teleport(wing.Structure.TransformPoint(new Vector3(0,.06f,34)),0);
                Check(WalkCampus(wing.Structure,new Vector2(0,40),new Vector2(0,45)),
                    "Expanded SCP physical HCZ route crosses real gate");
                if(visual)yield return ExpandedScpVisualFrame("081-scp-hcz-corridor",wing,new Vector3(0,0,45),new Vector3(0,1.8f,55));
                var freight=FindDevice(wing.Structure,ActionKind.Freight);
                Check(freight&&wing.ExpandedComplexZ(freight.transform.position)>Interior.ExpandedHczBoundary,
                    "Expanded SCP B3 freight moved behind HCZ without changing key");
                Interior vault=null;
                if(freight)
                {
                    string wingSpace=LanLocalSpace;
                    bool used=ExpandedScpUse(freight);
                    Check(used&&location==Location.Vault&&interior.Resident049!=null&&interior.Resident096!=null,
                        "Expanded SCP original HCZ deep 049/096 facilities retained through real freight interaction");
                    if(location==Location.Vault)
                    {
                        vault=interior;
                        UpdateAmbience();
                        Check(float.IsNaN(s17Lighting.CurrentExpandedB2ExposureEV)&&Mathf.Abs(s17Lighting.CurrentExposureEV-6.1f)<.06f,
                            "Expanded SCP B3 freight exit restores exact original powered underground eye EV");
                        var prior=new LanPeer{Area=(int)Location.Wing,Space=wingSpace,Position=previous[previous.Count-1].Position,
                            HadOutside=true,Outside=block.transform.position};
                        var next=new LanPeer{Area=(int)Location.Vault,Space=LanLocalSpace,Position=PlayerPosition};
                        bool accepted=AcceptCampusLift(prior,next);
                        var basePoint=world.SiteCenter(world.Coordinate(block.transform.position).x,world.Coordinate(block.transform.position).y);
                        prior.Position=basePoint+Hv(3.9f,-12,-.57f);
                        Check(accepted&&!AcceptCampusLift(prior,next),"Expanded SCP rev14 host validates new actual B3 socket and rejects old V8 bypass");
                        Leave();
                    }
                }
                string key=wing.ExpandedComplexKey;
                Leave();
                Check(interior==original&&ExpandedHiddenRooms()<=2,"Expanded SCP B2 returns to original B1 instance; bounded cache");
                UpdateAmbience();
                Check(float.IsNaN(s17Lighting.CurrentExpandedB2ExposureEV)&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-s17Lighting.CurrentUnadaptedB2ExposureEV)<.06f,
                    "Expanded SCP B1 return restores the actual pre-adaptation exposure calculation for its current time/location");
                MoveTo(Location.Wing,key);Physics.SyncTransforms();
                Check(ReferenceEquals(wing,interior),"Expanded SCP ordinary return retains same live containment instance");
                gate1=Device("gate-lcz");gate2=Device("gate-hcz");card1=Device("card-lcz");card2=Device("card-hcz");
                Check(gate1&&gate2&&gate1.Gate.Open&&gate2.Gate.Open&&!card1.Token.activeSelf&&!card2.Token.activeSelf,
                    "Expanded SCP persisted physical gates and no duplicated credentials on re-entry");
                if(lootSlots!=null)
                {
                    var existing=state.houseCrates.Find(r=>r.key==lootKey);
                    Check(existing!=null&&existing.slots.SequenceEqual(lootSlots)&&existing.counts.SequenceEqual(lootCounts),
                        "Expanded SCP actual looted contents stay changed in same live floor");
                }
                health=0;Lose();TryContinuousRespawn();
                float timeout=Time.unscaledTime+15;
                while(ContinuousRespawnPending&&Time.unscaledTime<timeout)yield return null;
                Check(!Indoor&&health>0&&ExpandedHiddenRooms()<=2&&survivalRooms.Values.Contains(wing)&&
                    (vault==null||survivalRooms.Values.Contains(vault)),
                    "Expanded SCP death uses same bounded cache, no duplicate/destroyed B2/B3 frame");
                if(Indoor||health<=0)yield break;
                Check(ExpandedScpEnterB1(site,out block),"Expanded SCP re-enters original B1 after ordinary survival respawn");
                if(!OnResearchFloor)yield break;
                MoveTo(Location.Wing,key);Physics.SyncTransforms();
                Check(ReferenceEquals(wing,interior)&&!survivalRooms.Values.Contains(wing)&&ExpandedHiddenRooms()<=1,
                    "Expanded SCP death re-entry consumes single cached B2 instance");
                Leave();DisposeExpandedScpRooms();MoveTo(Location.Wing,key);Physics.SyncTransforms();
                gate1=Device("gate-lcz");gate2=Device("gate-hcz");card1=Device("card-lcz");card2=Device("card-hcz");
                Check(!ReferenceEquals(wing,interior)&&gate1&&gate2&&card1&&card2&&gate1.Gate.Open&&gate2.Gate.Open&&
                    !card1.Token.activeSelf&&!card2.Token.activeSelf,
                    "Expanded SCP retired complex rehydrates all saved access flags");
                Check(WriteCurrentCheckpoint(),"Expanded SCP active world slot checkpoint written");
                var disk=SaveDisk.ReadSlot(1).State;
                Check(disk!=null&&disk.found.Contains(ExpandedScpToken(key,"gate-lcz"))&&disk.found.Contains(ExpandedScpToken(key,"gate-hcz")),
                    "Expanded SCP both gate flags stored in real isolated slot");
                BackToTitle();
                Check(SelectWorldSlot(1)&&world.WorldLayoutVersion==8&&state.noStarterBase&&!world.HasStarterBase,
                    "Expanded SCP reload preserves V8 slot and NoStarterBase");
                if(!started||world==null)yield break;
                Check(ExpandedScpEnterB1(site,out block),"Expanded SCP actual B1 site reload");
                if(!OnResearchFloor)yield break;
                if(ordinaryKey!=null)
                {
                    var restored=Array.Find(interior.Structure.GetComponentsInChildren<Interaction>(),i=>i.Key==ordinaryKey);
                    Check(restored&&restored.Door.Open,"Expanded SCP authorized ordinary B1 door persisted after actual slot reload");
                }
                MoveTo(Location.Wing,key);Physics.SyncTransforms();gate1=Device("gate-lcz");gate2=Device("gate-hcz");
                Check(gate1&&gate2&&gate1.Gate.Open&&gate2.Gate.Open,"Expanded SCP physical gates rehydrated after true slot reload");
                if(lootSlots!=null)
                {
                    var existing=state.houseCrates.Find(r=>r.key==lootKey);
                    Check(existing!=null&&existing.slots.SequenceEqual(lootSlots)&&existing.counts.SequenceEqual(lootCounts),
                        "Expanded SCP actual LCZ loot persists through true slot reload");
                }
                BackToTitle();
                Check(SelectWorldSlot(2)&&world.WorldLayoutVersion==7&&state.noStarterBase&&!world.HasStarterBase,
                    "Expanded SCP cannot migrate old V7 checkpoint");
                if(!started||world==null)yield break;
                MoveTo(Location.Wing,"qa/old/wing");UpdateAmbience();
                Check(float.IsNaN(s17Lighting.CurrentExpandedB2ExposureEV)&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-s17Lighting.CurrentUnadaptedB2ExposureEV)<.06f,
                    "Expanded SCP old V7 B2 has its original exposure, never V8 adaptation");
                Check(!ExpandedScpActive&&interior.Structure.GetComponentsInChildren<ExpandedScpAccess>(true).Length==0&&
                    SameV3Lots(oldLots,world.UrbanPlan.Buildings,true,out _)&&oldStreets.SequenceEqual(world.UrbanPlan.Streets),
                    "Expanded SCP old V7 and earlier complex stays unmodified");
                yield return null;
            }
            finally
            {
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=oldDir;verifyNoStarterBase=oldBase;verifySketchWorld=oldSketch;
                verifyTerrainVersion=oldTerrain;verifyShopVersion=oldShop;verifyBridgeStyleVersion=oldBridge;
                verifyUrbanStyleVersion=oldUrban;verifyWorldLayoutVersion=oldLayout;
            }
        }
    }
}
