using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        [Serializable] sealed class ReleaseFrame
        {
            public string name, uiRoot, state, pixelFingerprint;
            public int width, height, textCount, sampledRange, bytes;
            public List<string> labels = new List<string>();
        }
        [Serializable] sealed class ReleaseProof
        {
            public string utc, unity, graphics, source;
            public int errors;
            public bool complete;
            public List<ReleaseFrame> frames = new List<ReleaseFrame>();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void MuteReleaseCheckBeforeScene()
        {
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"-sector17-check")<0 || Array.IndexOf(args,"-sector17-ui-release-only")<0)return;
            AudioListener.pause=true;AudioListener.volume=0;
        }
#if UNITY_EDITOR
        internal const string Ui076Session="Sector17/RustUI076/Active";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void PrepareEditorUi076()
        {
            if(!UnityEditor.SessionState.GetBool(Ui076Session,false))return;
            UnityEditor.SessionState.SetBool(Ui076Session+".previousSaveMode",SaveDisk.TestMode);
            UnityEditor.SessionState.SetBool(Ui076Session+".previousAudioPause",AudioListener.pause);
            UnityEditor.SessionState.SetFloat(Ui076Session+".previousAudioVolume",AudioListener.volume);
            SaveDisk.TestMode=true;AudioListener.pause=true;AudioListener.volume=0;
        }
        internal IEnumerator VerifyRustUiInEditor()
        {
            verifying=true;SaveDisk.TestMode=true;AudioListener.pause=true;AudioListener.volume=0;
            Application.logMessageReceived+=CountCheckErrors;
            try{yield return VerifyRustUIRelease();}finally{
                Application.logMessageReceived-=CountCheckErrors;
                Debug.Log("UI076 Editor check errors="+checkErrors);
                UnityEditor.EditorApplication.delayCall+=()=>UnityEditor.EditorApplication.isPlaying=false;
            }
        }
#endif
        // Opt-in via -sector17-check -sector17-ui-release-only. Never capture the desktop.
        IEnumerator VerifyRustUIRelease()
        {
            bool isolated=Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-check")>=0;
#if UNITY_EDITOR
            isolated|=UnityEditor.SessionState.GetBool(Ui076Session,false);
#endif
            if (!verifying || !SaveDisk.TestMode || Application.isBatchMode || !isolated ||
                Screen.width != 1920 || Screen.height != 1080) {
                Check(false, "UI076 requires isolated check mode and an actual 1920x1080 rendering surface (not batchmode)"); yield break;
            }
            var output=Path.Combine(Application.temporaryCachePath,"Sector17UI076",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(output);
            var prior=SaveDisk.SlotTestDirectory;
            var paused=AudioListener.pause;var prevCompact=compactHudVerificationOverride;compactHudVerificationOverride=true;
            var proof=new ReleaseProof{utc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,
                graphics=SystemInfo.graphicsDeviceType.ToString(),source=Application.isEditor?"Unity Editor Game view":"Unity Windows Player backbuffer"};
            SaveDisk.SlotTestDirectory=Path.Combine(output,"TestSave");
            Directory.CreateDirectory(SaveDisk.SlotTestDirectory);
            AudioListener.pause=true;
            void WriteReport(){proof.errors=checkErrors;File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(proof,true));}
            void Assert(bool ok,string detail){Check(ok,"UI076: "+detail);}
            Transform FindRoot(string n){
                if(n=="Title" || n=="Loading"){
                    var front=UnityEngine.Object.FindFirstObjectByType<RustFrontCanvas>();
                    var child=front?front.transform.Find(n):null;
                    return child&&child.gameObject.activeInHierarchy?child:null;
                }
                var obj=GameObject.Find(n);return obj?obj.transform:null;
            }
            IEnumerator Wait(Func<bool> ready,float timeout=20) {
                var until=Time.realtimeSinceStartup+timeout;
                while(!ready() && Time.realtimeSinceStartup<until)yield return null;
            }
            IEnumerator Shot(string name,string root,string stateLabel,int minimumLabels=1) {
                yield return null;
                Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
                var f=new ReleaseFrame{name=name,uiRoot=root,state=stateLabel};
                var target=FindRoot(root);
                if(target)foreach(var t in target.GetComponentsInChildren<TMP_Text>(false)){
                    if(!t.isActiveAndEnabled||!t.canvas||!t.canvas.isActiveAndEnabled||string.IsNullOrWhiteSpace(t.text)||t.canvasRenderer.GetAlpha()<.01f)continue;
                    bool visible=true;
                    foreach(var g in t.GetComponentsInParent<CanvasGroup>(false))if(g.alpha<.02f){visible=false;break;}
                    if(!visible)continue;
                    var corners=new Vector3[4];t.rectTransform.GetWorldCorners(corners);
                    var canvas=t.canvas;var camera=canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
                    var lo=RectTransformUtility.WorldToScreenPoint(camera,corners[0]);var hi=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
                    if(hi.x<=0||hi.y<=0||lo.x>=Screen.width||lo.y>=Screen.height)continue;
                    f.textCount++;if(f.labels.Count<120)f.labels.Add(t.name+": "+t.text);
                }
                Assert(target && f.textCount>=minimumLabels,name+" has visible retained UI text in its own layer ("+f.textCount+")");
                var tex=ScreenCapture.CaptureScreenshotAsTexture();
                if(tex)try{
                    f.width=tex.width;f.height=tex.height;var rgba=tex.GetPixels32();uint fingerprint=2166136261;
                    int min=255,max=0;
                    for(int y=8;y<f.height;y+=13)for(int x=8;x<f.width;x+=13){
                        var c=rgba[y*f.width+x];var l=(54*c.r+183*c.g+19*c.b)>>8;
                        min=Math.Min(min,l);max=Math.Max(max,l);unchecked{fingerprint=(fingerprint^c.r)*16777619;fingerprint=(fingerprint^c.g)*16777619;fingerprint=(fingerprint^c.b)*16777619;}
                    }
                    f.sampledRange=max-min;f.pixelFingerprint=fingerprint.ToString("x8");
                    var png=tex.EncodeToPNG();f.bytes=png.Length;
                    Assert(f.width==1920 && f.height==1080 && f.sampledRange>=20 && f.bytes>20000,name+" full-size nonblank backbuffer");
                    Assert(!proof.frames.Exists(prev=>prev.pixelFingerprint==f.pixelFingerprint),name+" differs from preceding UI frames");
                    File.WriteAllBytes(Path.Combine(output,name+".png"),png);
                } finally{Destroy(tex);}
                else Assert(false,name+" missing backbuffer");
                proof.frames.Add(f);WriteReport();
            }
            Debug.Log("UI076 proof directory: "+output);
            try {
                if(!RustFrontReady && !RustFrontLoading)StartRustTitleForCheck();yield return Wait(()=>RustFrontLoading);
                Assert(RustFrontLoading && RustFrontProgress>=0 && RustFrontProgress<=1,"genuine asynchronous title loading");
                yield return Shot("01-loading","Loading","async progress "+RustFrontProgress.ToString("F3"));
                yield return Wait(()=>RustFrontReady,100);
                Assert(RustFrontReady && !RustFrontLoading,"production title is ready");
                yield return Shot("02-title","Title","front ready "+RustFrontReady,3);
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                Begin(874321,AntiMemory,newWorld:true,respawn:true);yield return null;Open(null);
                yield return new WaitForSecondsRealtime(.4f);
                Assert(started && state!=null && panel==null,"actual seeded expedition");
                var promptCar=Array.Find(generated.GetComponentsInChildren<SketchDriveCar>(true),v=>v.Id==ZoneWorld.PickupId);
                Interaction aimedDoor=null;
                if(promptCar)foreach(var door in promptCar.GetComponentsInChildren<Interaction>()){
                    if(door.Kind!=ActionKind.Vehicle)continue;
                    var outward=Vector3.ProjectOnPlane(door.transform.position-promptCar.transform.position,Vector3.up).normalized;
                    if(NoclipGroundAt(door.transform.position+outward*1.35f,out var feet) && TransportAim(door,feet)){
                        aimedDoor=door;break;
                    }
                }
                yield return new WaitForSecondsRealtime(.35f);
                Assert(aimedDoor && FindInteraction()==aimedDoor && rustHud &&
                    rustHud.Prompt.Contains("["+GameKeys.Label(KeyCode.F)) && rustHud.Prompt.Contains(aimedDoor.Label),
                    "actual aimed vehicle interaction uses the configured F-action and true target label");
                yield return Shot("03-hud","RustHud.Expedition","HP "+health+" / "+MaxHealth+"; energy "+energy+" / "+MaxEnergy,4);

                Open(Panel.Inventory);
                Assert(VerifyRustPackLayouts(),"legacy/current layout migrations preserve items, quantities, equipment and belt");
                detailId=Array.FindIndex(state.pack,n=>n>0); // Actual occupied type, no invented item or count.
                yield return new WaitForSecondsRealtime(.6f);
                var inv=FindRoot("RustInventoryCanvas");int bags=0,belts=0;RawImage portrait=null;
                if(inv)foreach(var t in inv.GetComponentsInChildren<Transform>(false)){
                    int i;if(t.name.StartsWith("Bag") && int.TryParse(t.name.Substring(3),out i) && t.GetComponent<Image>())bags++;
                    if(t.name.StartsWith("Belt") && int.TryParse(t.name.Substring(4),out i) && t.GetComponent<Image>())belts++;
                    if(t.name=="LivePortrait")portrait=t.GetComponent<RawImage>();
                }
                Assert(panel==Panel.Inventory && state.packLayout!=null && state.packBelt!=null && state.packLayout.Length>=24 && state.packBelt.Length==6 && bags>=24 && belts==6,"real inventory data and rendered 24+6 slots ("+bags+"+"+belts+")");
                Assert(portrait && portrait.texture && (!(portrait.texture is RenderTexture rt)||rt.IsCreated()),"inventory portrait has an actual source");
                yield return Shot("04-inventory","RustInventoryCanvas","bag "+bags+" belt "+belts+" portrait "+(portrait&&portrait.texture?portrait.texture.GetType().Name:"missing"),3);
                // Inspect one real static item: first render, idle reuse, drag-triggered
                // render, and recreation after releasing the native texture.
                int oldDetail=detailId,oldStone=state.pack[Supplies.Stone];
                state.pack[Supplies.Stone]=Math.Max(1,oldStone);SyncPackSlots();
                int oldFrames=rustItemStudio?rustItemStudio.RenderedFrames:0;
                detailId=Supplies.Stone;
                yield return Wait(()=>rustItemStudio&&rustItemStudio.RenderedFrames>oldFrames);
                var studio=rustItemStudio;
                Assert(studio&&studio.RenderedFrames>oldFrames&&studio.TargetForCheck&&studio.TargetForCheck.IsCreated(),
                    "FIX15 actual inventory inspection target rendered");
                if(studio&&studio.RenderedFrames>oldFrames){
                    int shown=studio.RenderedFrames;
                    for(int i=0;i<8;i++)yield return null;
                    Assert(studio.RenderedFrames==shown,"FIX15 idle inspected item avoids redundant HDRP renders");
                    studio.Turn(24);yield return Wait(()=>studio&&studio.RenderedFrames>shown);
                    Assert(studio.RenderedFrames>shown,"FIX15 rotation refreshes real item render");
                    int turned=studio.RenderedFrames;
                    if(studio.TargetForCheck)studio.TargetForCheck.Release();
                    yield return Wait(()=>studio&&studio.RenderedFrames>turned);
                    Assert(studio.TargetForCheck&&studio.TargetForCheck.IsCreated()&&studio.RenderedFrames>turned,
                        "FIX15 inspection recovers from released graphics target");
                }
                detailId=oldDetail;state.pack[Supplies.Stone]=oldStone;SyncPackSlots();


                Open(null);Open(Panel.Pause);yield return new WaitForSecondsRealtime(.4f);
                Assert(panel==Panel.Pause,"production pause menu");
                yield return Shot("09-pause","Surface.Pause","Paused",3);
                Open(Panel.Settings);yield return new WaitForSecondsRealtime(.4f);
                Assert(panel==Panel.Settings,"production settings panel");yield return Shot("05-settings","Surface.Settings","Settings",3);
                var settings=FindRoot("Surface.Settings");
                var heading=settings?settings.Find("Page")?.GetComponent<TMP_Text>():null;
                Assert(heading && heading.font && heading.font.HasCharacter('\u2026',true,true) &&
                    heading.font.HasCharacter('\u0401',true,true) && heading.font.HasCharacter('\u0451',true,true),
                    "actual settings TMP font has ellipsis and Cyrillic Yo glyphs (including fallback)");
                rustTab=1;rustRebuild=true;yield return new WaitForSecondsRealtime(.35f);
                settings=FindRoot("Surface.Settings");
                Assert(settings && settings.Find("Master.Caption") && settings.Find("Label.Voice"),
                    "audio settings show real master gain and voice controls");
                yield return Shot("10-settings-audio","Surface.Settings","Audio controls (read-only)",4);
                rustTab=2;rustRebuild=true;yield return new WaitForSecondsRealtime(.35f);
                settings=FindRoot("Surface.Settings");
                Assert(settings && settings.Find("Look.Caption") && settings.Find("Label.Bindings"),
                    "control settings show real sensitivity and keybinding controls");
                yield return Shot("11-settings-controls","Surface.Settings","Input controls (read-only)",4);
                Open(null);
                var car=Array.Find(generated.GetComponentsInChildren<SketchDriveCar>(true),v=>v.Id==ZoneWorld.PickupId);
                if(car)foreach(var door in car.GetComponentsInChildren<Interaction>()){
                    if(door.Kind!=ActionKind.Vehicle)continue;
                    var outward=Vector3.ProjectOnPlane(door.transform.position-car.transform.position,Vector3.up).normalized;
                    if(!NoclipGroundAt(door.transform.position+outward*1.35f,out var feet) || !TransportAim(door,feet))continue;
                    var hit=FindInteraction();if(hit!=door)continue;
                    AdvanceInteraction(hit,false,false,.02f);AdvanceInteraction(hit,true,true,.02f);
                    if(hit.Hold>0 && holding==hit)AdvanceInteraction(hit,false,true,4+hit.Hold);
                    if(drivenCar==car)break;
                }
                Assert(car && drivenCar==car && !controller.enabled && car.Pickup.enabled,"production pickup entered via real door interaction");
                yield return new WaitForSecondsRealtime(.4f);
                var vehicleUi=FindRoot("RustHud.Expedition/Vehicle");
                if(vehicleUi && car && car.Pickup){
                    var gearLabel=vehicleUi.Find("Gear")?.GetComponent<TMP_Text>();
                    var speedLabel=vehicleUi.Find("Speed")?.GetComponent<TMP_Text>();
                    Assert(gearLabel && gearLabel.text==(car.Pickup.Gear<0?"R":car.Pickup.Gear.ToString()),"displayed gear matches actual gearbox");
                    int shown; Assert(speedLabel && int.TryParse(speedLabel.text,out shown) &&
                        Mathf.Abs(shown-Mathf.Abs(car.Pickup.SpeedKmh))<2,"displayed speed matches physics");
                }
                yield return Shot("07-vehicle","RustHud.Expedition/Vehicle","occupied "+(car&&drivenCar==car)+" km/h "+(car?car.Pickup.SpeedKmh:0),4);
                if(drivenCar)ExitVehicle(true);
                MoveTo(Location.Vault,"ui076/isolated-vault");yield return null;yield return null;
                var keypad=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Keypad);
                if(keypad)Activate(keypad);
                Assert(keypad && panel==Panel.Keypad,"production Vault keypad opened by actual device");
                codeBuffer="";CodeKey(2);CodeKey(5);CodeKey(7);CodeKey(-1);
                Assert(codeBuffer=="25","actual keypad digit entry and delete");
                yield return new WaitForSecondsRealtime(.4f);
                yield return Shot("06-keypad","Surface.Keypad","B3 device, entered digit count "+codeBuffer.Length,6);
                string expected=catalog.logs[6].Split('\n')[0].Trim();
                codeBuffer="";
                if(expected.Length==4){foreach(char digit in expected)CodeKey(digit-'0');CodeKey(10);}
                Assert(interior!=null && interior.DoorSeconds>0,"production B3 shutter opened using catalog code");
                Open(null);
                Lose();yield return new WaitForSecondsRealtime(.4f);Assert(panel==Panel.Lost,"actual death handler opened Lost");
                yield return Shot("08-death","Surface.Lost","Lost",2);
                var liveWorld=world;
                yield return Wait(()=>!ContinuousRespawnPending);
                Assert(started && world==liveWorld && health>0 && panel!=Panel.Lost && !ContinuousRespawnPending,
                    "automatic respawn restores a live character in the same world");
                proof.complete=proof.frames.Count==11 && checkErrors==0;
            } finally {WriteReport();SaveDisk.SlotTestDirectory=prior;AudioListener.pause=paused;compactHudVerificationOverride=prevCompact;}
        }
    }
}

#if UNITY_EDITOR
namespace Sector17
{
    /// <summary>Explicit, reversible Play-mode QA. Refuses unsaved scenes and does not manipulate editor windows.</summary>
    [UnityEditor.InitializeOnLoad]
    public static class RustUi076EditorQa
    {
        static RustUi076EditorQa(){UnityEditor.EditorApplication.playModeStateChanged+=Change;}
        [UnityEditor.MenuItem("Sector 17/QA/Verify retained UI 076 (1920x1080)")]
        public static void Run()
        {
            var e=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(Application.isBatchMode || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ||
                UnityEditor.EditorApplication.isCompiling || UnityEditor.BuildPipeline.isBuildingPlayer ||
                UnityEngine.SceneManagement.SceneManager.sceneCount!=1 || e.path!="Assets/Scenes/Expedition.unity" || e.isDirty ||
                UnityEditor.Handles.GetMainGameViewSize()!=new Vector2(1920,1080)) {
                Debug.LogError("UI076: requires the sole saved Expedition scene, fixed Game view 1920x1080, idle rendered Editor. No changes were made.");return;
            }
            UnityEditor.SessionState.SetBool(SectorGame.Ui076Session,true);
            UnityEditor.EditorApplication.EnterPlaymode();
        }
        static void Change(UnityEditor.PlayModeStateChange next)
        {
            if(!UnityEditor.SessionState.GetBool(SectorGame.Ui076Session,false))return;
            if(next==UnityEditor.PlayModeStateChange.EnteredPlayMode){
                var game=UnityEngine.Object.FindFirstObjectByType<SectorGame>();
                if(game)game.StartCoroutine(game.VerifyRustUiInEditor());
                else{Debug.LogError("UI076: Expedition runtime was not bootstrapped");UnityEditor.EditorApplication.isPlaying=false;}
            }
            if(next==UnityEditor.PlayModeStateChange.EnteredEditMode){
                // Also restore static values when Enter Play Mode Options disables domain reload.
                string key=SectorGame.Ui076Session;
                SaveDisk.TestMode=UnityEditor.SessionState.GetBool(key+".previousSaveMode",false);
                AudioListener.pause=UnityEditor.SessionState.GetBool(key+".previousAudioPause",false);
                AudioListener.volume=UnityEditor.SessionState.GetFloat(key+".previousAudioVolume",1f);
                UnityEditor.SessionState.EraseBool(key);UnityEditor.SessionState.EraseBool(key+".previousSaveMode");
                UnityEditor.SessionState.EraseBool(key+".previousAudioPause");UnityEditor.SessionState.EraseFloat(key+".previousAudioVolume");
            }
        }
    }
}
#endif
