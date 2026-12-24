using System;
using System.Collections;
using System.Linq;
using System.IO;
using UnityEngine.Rendering;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string RosterNextProof="SCP roster next: ";
        // Only a test-player's explicitly requested diagnostic lens. It sees the real rigs
        // in the actual encounter fixture, using the existing world-optic exposure; never
        // force renderers visible, bake a new pose, alter world lighting or move the pawn.
        bool RosterNextCaptureRequested=>SaveDisk.TestMode&&verifying&&
            SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null&&
            Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-roster-next-capture")>=0;
        IEnumerator CaptureRosterNextActor(Creature who,string label,float height,float lensDistance)
        {
            if(!who||!who.RosterVisual)yield break;
            const int w=1280,h=720;
            string folder=Path.Combine(Path.GetTempPath(),"Sector17-RosterNextCapture-"+SystemInfo.graphicsDeviceType);
            Directory.CreateDirectory(folder);
            var lens=new GameObject("QA only | "+label+" actual encounter lens");
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            try
            {
                var cam=lens.AddComponent<Camera>();cam.CopyFrom(eye);cam.enabled=false;
                cam.cullingMask&=~((1<<HoldLayer)|(1<<11));cam.allowHDR=true;cam.allowDynamicResolution=false;
                cam.usePhysicalProperties=false;cam.orthographic=false;cam.aspect=(float)w/h;
                cam.fieldOfView=39;cam.nearClipPlane=.035f;cam.farClipPlane=35f;
                cam.useOcclusionCulling=false;cam.targetTexture=rt;cam.ResetProjectionMatrix();
                SectorCapture.SetupWorldOptic(cam,eye);
                // Frame the actual actor by its world-facing direction, not through the
                // camera-attached player hands. The cat's near-profile/back angle reveals
                // the rib termination; the hunter's front-quarter angle shows the full rig.
                bool cat=who.Code=="529";
                var forward=Vector3.ProjectOnPlane(who.transform.forward,Vector3.up).normalized;
                var axis=Quaternion.AngleAxis(cat?100f:52f,Vector3.up)*forward;
                Vector3 center=who.Position+Vector3.up*(height*.51f);
                Vector3 from=who.Position+axis*lensDistance+Vector3.up*(height*(cat?.88f:.76f));
                cam.transform.SetPositionAndRotation(from,Quaternion.LookRotation(center-from,Vector3.up));
                // Tablet keeps encounter gameplay frozen. A real frame lets the actual
                // animator submit its skin; synchronous HDRP rendering also works in batch.
                SectorCapture.Render(cam,rt);yield return null;
                SectorCapture.Render(cam,rt);
                try{RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,w,h),0,0,false);image.Apply(false);}
                finally{RenderTexture.active=previous;}
                var colors=new System.Collections.Generic.HashSet<Color32>();var pixels=image.GetPixels32();
                for(int p=0;p<pixels.Length;p+=101)colors.Add(pixels[p]);
                string path=Path.Combine(folder,label+".png");byte[] png=image.EncodeToPNG();
                File.WriteAllBytes(path,png);
                bool visible=who.RosterVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Any(r=>r&&r.enabled&&r.gameObject.activeInHierarchy&&r.sharedMesh);
                Check(visible&&png.Length>8192&&colors.Count>35,RosterNextProof+label+" actual HDRP evidence, "+colors.Count+" sampled colours");
                Debug.Log("ROSTER NEXT GPU EVIDENCE: "+path+" ("+png.Length+" bytes; diagnostic low-light lens)");
            }
            finally
            {
                var cam=lens.GetComponent<Camera>();if(cam)cam.targetTexture=null;
                lens.SetActive(false);Destroy(lens);Destroy(image);
                RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
            }
        }

        IEnumerator VerifyScpRosterNext()
        {
            if(!verifying||!SaveDisk.TestMode){Check(false,RosterNextProof+"isolated runner required");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Sector17-RosterNext-"+Guid.NewGuid().ToString("N"));
            Transform fixture=null;Creature hunter=null,other=null,cat=null;Interior room=null;
            bool oldCreative=creativeMode;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                Begin(874966,AntiMemory,newWorld:true,respawn:true);yield return null;
                MoveTo(Location.Wing,"qa/scp-roster-next/wing");yield return null;
                room=interior;Check(room!=null,RosterNextProof+"real B2 encounter");if(room==null)yield break;
                Open(Panel.Tablet);Time.timeScale=1f;
                fixture=IndustrialArt.Group(room.Structure,"QA only | 966/529 actual collider arena",new Vector3(125,0,-84));
                GameObject Box(Vector3 pos,Vector3 size)
                {
                    var item=GameObject.CreatePrimitive(PrimitiveType.Cube);item.layer=8;
                    item.transform.SetParent(fixture,false);item.transform.localPosition=pos;item.transform.localScale=size;return item;
                }
                Box(new Vector3(0,-.15f,0),new Vector3(46,.3f,46));
                Vector3 At(float x,float z)=>fixture.position+new Vector3(x,.045f,z);
                void Place(Creature who,Vector3 at)
                {
                    var cc=who.GetComponent<CharacterController>();cc.enabled=false;
                    who.transform.SetPositionAndRotation(at,Quaternion.identity);cc.enabled=true;Physics.SyncTransforms();
                }
                void Player(Vector3 at,Vector3 eyeTarget)
                {
                    Teleport(at,0);controller.Move(Vector3.down*.14f);eye.transform.LookAt(eyeTarget);
                    damageGrace=0;rollClock=0;blinkClock=0;Physics.SyncTransforms();
                }
                void Step(Creature who,float dt=.12f){who.Tick(this,room,false,dt);Physics.SyncTransforms();}
                void Sample(int n){for(int i=0;i<n;i++)TickSleep966Exposure(.1f);}
                bool Rig(Creature who,string code)
                {
                    var v=who.RosterVisual;
                    return v&&v.Valid&&v.sourceCode==code&&v.animator&&v.hasWalk&&
                        v.transform.localScale==Vector3.one&&
                        v.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(m=>m&&m.sharedMesh&&m.sharedMesh.vertexCount>0)&&
                        !v.GetComponentInChildren<Collider>(true);
                }
                var hp=Array.Find(Profiles,p=>p.code=="966");var cp=Array.Find(Profiles,p=>p.code=="529");
                string[] originalKeys=Profiles.Select(p=>p.key).ToArray();
                string factionBefore=JsonUtility.ToJson(state.factionWar);
                hunter=room.SpawnAt(At(0,0),"966",hp);hunter.TestSpawn=true;
                other=room.SpawnAt(At(4,0),"966",hp);other.TestSpawn=true;
                cat=room.SpawnAt(At(-10,0),"529",cp);cat.TestSpawn=true;
                other.gameObject.SetActive(false);Physics.SyncTransforms();
                creativeMode=false;health=MaxHealth;energy=MaxEnergy;stamina=MaxStamina;
                Check(Rig(hunter,"966")&&Rig(cat,"529"),RosterNextProof+"two actual authored-size converted skinned rigs, no visual colliders");
                Check(Mathf.Abs(hunter.GetComponent<CharacterController>().height-Creature.Sleep966Height)<.005f&&
                    Mathf.Abs(cat.GetComponent<CharacterController>().height-Creature.JosieHeight)<.005f&&
                    hp.key=="ld_scp966"&&cp.key=="ld_scp_josie",RosterNextProof+"1.55 m hunter and small 34 cm cat controllers, stable keys");
                Player(At(0,-3.3f),hunter.Eyes);
                // Starter lamp is intentionally an unbound backpack item. Equip and switch
                // the actual carried spotlight using the existing hotbar and light routines.
                SyncPackSlots();
                int lamp=Supplies.Flashlight;
                int lampSlot=Array.IndexOf(state.packBelt,lamp+1);
                int lampPack=Array.IndexOf(state.packLayout,lamp+1);
                if(lampSlot<0&&lampPack>=0){lampSlot=BeltCount-1;MoveInPack(false,lampPack,true,lampSlot);}
                if(lampSlot>=0)SelectBelt(lampSlot);
                if(!flashOn)ToggleFlashlight();
                UpdateAmbience();
                scanUntil=0;nightVision=0;Step(hunter);
                // The creature has just moved. Re-aim the normal eyes and their physically
                // mounted lamp, then verify both game LOS and the real spotlight cone/LOS.
                eye.transform.LookAt(hunter.Eyes);UpdateAmbience();Physics.SyncTransforms();
                bool hidden=!hunter.Sleep966VisualVisible&&hunter.gameObject.activeSelf&&hunter.GetComponent<CharacterController>().enabled&&
                    hunter.RosterVisual&&!hunter.RosterVisual.GetComponentsInChildren<Renderer>(true).Any(r=>r&&r.enabled);
                bool heldLamp=HeldSupply==lamp&&flashOn&&flash&&flash.isActiveAndEnabled&&flash.type==LightType.Spot;
                var beamDelta=flash?hunter.Eyes-flash.transform.position:Vector3.zero;
                float beamDot=flash?Vector3.Dot(flash.transform.forward,beamDelta.normalized):-1f;
                bool beamClear=flash&&!Physics.Linecast(flash.transform.position,hunter.Eyes,1<<8,QueryTriggerInteraction.Ignore);
                bool spotlight=heldLamp&&beamClear&&beamDot>=Mathf.Cos(flash.spotAngle*.5f*Mathf.Deg2Rad)&&beamDelta.magnitude<flash.range;
                bool gameplayLit=LitByFlashlight(hunter.Eyes);
                Debug.Log(RosterNextProof+$"flashlight proof hidden={hidden} held={heldLamp} gameLit={gameplayLit} cone={beamDot:F3} beamClear={beamClear} physicalSpotlight={spotlight}");
                Check(hidden&&spotlight&&gameplayLit,RosterNextProof+"ordinary visible flashlight cannot expose actual 966 rig; physical body remains");
                scanUntil=Time.time+4;Step(hunter);
                Check(hunter.Sleep966VisualVisible&&hunter.RosterVisual.GetComponentsInChildren<Renderer>(true).Any(r=>r&&r.enabled),
                    RosterNextProof+"actual scanner reveal enables renderers");
                if(RosterNextCaptureRequested)yield return CaptureRosterNextActor(hunter,"scp-966-scanner-revealed",Creature.Sleep966Height,2.85f);
                scanUntil=0;nightVision=10;Step(hunter);
                Check(hunter.Sleep966VisualVisible,RosterNextProof+"actual night vision reveal");
                nightVision=0;Step(hunter);
                Check(!hunter.Sleep966VisualVisible,RosterNextProof+"vision effect expiration hides the model again");

                Place(hunter,At(-2,0));Place(other,At(2,0));
                Player(At(0,-5),hunter.Eyes);ResetSleep966();
                float initialHP=health;
                Sample(40);float single=Sleep966Fatigue;
                Check(single>.24f&&single<.52f&&Sleep966Recovery<1&&health==initialHP,
                    RosterNextProof+"nearby 966 gradually builds fatigue before any health damage");
                other.gameObject.SetActive(true);Physics.SyncTransforms();ResetSleep966();
                Sample(40);
                Check(Mathf.Abs(Sleep966Fatigue-single)<.018f,RosterNextProof+"two equal-distance hunters use strongest exposure rather than stacking");
                var wall=Box(new Vector3(0,1.45f,-2.5f),new Vector3(9f,2.9f,.22f));Physics.SyncTransforms();
                ResetSleep966();Sample(50);
                Check(Sleep966Fatigue==0&&Sleep966Recovery==1,RosterNextProof+"real solid wall blocks both fatigue sources");
                wall.SetActive(false);Destroy(wall);Physics.SyncTransforms();
                creativeMode=true;Sample(35);creativeMode=false;
                Check(Sleep966Fatigue==0,RosterNextProof+"creative player cannot acquire fatigue");
                var hc=hunter.GetComponent<CharacterController>();var oc=other.GetComponent<CharacterController>();
                hc.enabled=oc.enabled=false;Physics.SyncTransforms();ResetSleep966();Sample(35);
                Check(Sleep966Fatigue==0,RosterNextProof+"disabled captured/projection-style controllers cannot emit gameplay fatigue");
                hc.enabled=oc.enabled=true;other.gameObject.SetActive(false);Physics.SyncTransforms();

                Place(hunter,At(0,0));Player(At(0,-1.30f),hunter.Eyes);
                ResetSleep966();health=MaxHealth;stamina=MaxStamina;energy=MaxEnergy;
                float fullHp=health;
                for(int i=0;i<20;i++)Step(hunter);
                Check(hunter.Sleep966State==Sleep966Phase.Waiting&&health==fullHp&&!Sleep966Exhausted,
                    RosterNextProof+"living healthy player at contact is stalked without immediate generic attack");
                Sample(130);
                Check(Sleep966Fatigue>.95f&&Sleep966Exhausted&&stamina<MaxStamina*.28f&&
                    energy<MaxEnergy&&health==fullHp,RosterNextProof+"sustained exposure caps fatigue and drains recovery resources without instant HP damage");
                Step(hunter);
                Check(hunter.Sleep966State==Sleep966Phase.Strike&&health<fullHp,RosterNextProof+"only exhausted target receives the existing gameplay strike");
                Player(At(0,20),hunter.Eyes);float escapeEnergy=energy,escapeStamina=stamina;
                Sample(160);
                Check(Sleep966Fatigue<.01f&&Sleep966Recovery>.99f&&energy==escapeEnergy&&stamina==escapeStamina,
                    RosterNextProof+"escaping real range clears reversible fatigue and removes resource drain");
                ResetSleep966();

                Place(cat,At(-8,0));Player(At(-8,-4),cat.Eyes);
                float startGap=Vector3.Distance(PlayerPosition,cat.Position);
                for(int i=0;i<8;i++)Step(cat);
                Check(cat.JosieState==JosiePhase.Follow&&Vector3.Distance(PlayerPosition,cat.Position)<startGap-.75f&&
                    !cat.AcceptsVoiceClues,RosterNextProof+"real cat follows at walking speed, never receives hostile voice clues");
                if(RosterNextCaptureRequested)yield return CaptureRosterNextActor(cat,"scp-529-live-half-cat",Creature.JosieHeight,.78f);
                Place(cat,At(-8,-2.5f));float healthBefore=health,catHp=cat.HitPoints;
                marked=hunter;markUntil=Time.time+15f;
                cat.HitPoints=catHp-1;float beforeFear=Vector3.Distance(PlayerPosition,cat.Position);float hunterHp=hunter.HitPoints;
                for(int i=0;i<12;i++)Step(cat);
                Check(cat.JosieState==JosiePhase.Flee&&Vector3.Distance(PlayerPosition,cat.Position)>beforeFear+.65f&&
                    health==healthBefore&&hunter.HitPoints==hunterHp,RosterNextProof+"injured cat flees without attacking player or marked creature");
                marked=null;markUntil=0;
                for(int i=0;i<50;i++)Step(cat);
                Check(cat.JosieState!=JosiePhase.Flee&&cat.HitPoints==catHp-1&&health==healthBefore,
                    RosterNextProof+"fear cooldown is bounded and does not heal or harm automatically");
                Check(originalKeys.SequenceEqual(Profiles.Select(p=>p.key))&&factionBefore==JsonUtility.ToJson(state.factionWar),
                    RosterNextProof+"seeded profile order and faction save unchanged by test creatures");
            }
            finally
            {
                ResetSleep966();creativeMode=oldCreative;scanUntil=nightVision=0;marked=null;markUntil=0;
                foreach(var who in new[]{hunter,other,cat})if(who)
                {room?.Creatures.Remove(who);who.gameObject.SetActive(false);Destroy(who.gameObject);}
                if(fixture){fixture.gameObject.SetActive(false);Destroy(fixture.gameObject);}
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=oldDir;
            }
        }
    }
}
