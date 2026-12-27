using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const float RustMinimumCover = 2.5f;
        RustFrontCanvas rustFront;
        Scene rustPreview;
        AsyncOperation rustUnload;
        Transform rustFrontCar, rustFrontFire;
        Terrain rustFrontGround;
        Vector3 rustStartCamera, rustStartAim;
        float rustFrontClock, rustProgress;
        bool rustReady, rustBusy, rustGarage, rustCommit, rustForce, rustFailed;
        int rustGeneration;
        internal bool RustFrontLoading => rustBusy;
        internal float RustFrontProgress => rustProgress;
        internal bool RustFrontReady => rustReady && !rustBusy;
        internal void StartRustTitleForCheck()
        {
            if(started || rustFront)return;
            rustForce=true;
            if(generated){generated.gameObject.SetActive(false);Destroy(generated.gameObject);generated=null;}
            if(!TryStartRustTitle())BuildTitle();
            rustForce=false;
        }
        bool TryStartRustTitle()
        {
            if(rustFailed || !Application.CanStreamedLevelBeLoaded(RustEnvironmentLaunch.SceneName))return false;
            if(!rustForce){
                if(Application.isBatchMode || verifying)return false;
                foreach(string arg in Environment.GetCommandLineArgs())
                    if(arg.StartsWith("-sector17-",StringComparison.OrdinalIgnoreCase) && (arg.Contains("check")||arg.Contains("only")||arg.Contains("shot")||arg.Contains("landscape")))return false;
            }
            if(rustFront)return true;
            if(dWorld)dWorld.SetActive(false);
            if(viewArms)viewArms.gameObject.SetActive(false);
            monitor.Helmet=false;monitor.Blink=0;monitor.Stress=0;
            flashOn=false;if(flash)flash.enabled=false;
            generated=null;rustReady=false;rustGarage=false;rustBusy=true;rustProgress=0;
            rustFront=RustFrontCanvas.Create(transform,OnRustAction);
            if(!EventSystem.current){var es=new GameObject("Title input",typeof(EventSystem),typeof(StandaloneInputModule));es.transform.SetParent(rustFront.transform,false);}
            rustFront.Show(false,false,true);
            rustFront.Loading("ОТКРЫВАЕМ ПЕРИМЕТР",0,0);
            StartCoroutine(RustTitleLoad(++rustGeneration));return true;
        }

        IEnumerator RustTitleLoad(int token)
        {
            float since=Time.realtimeSinceStartup;
            yield return null;
            while(rustUnload!=null&&!rustUnload.isDone)yield return null;
            if(token!=rustGeneration)yield break;
            string targetName=RustEnvironmentLaunch.SceneName;
            if(SceneManager.GetSceneByName(targetName).isLoaded){RustFallback(token);yield break;}
            // Subscribe per request; if gameplay starts before activation the owned scene is discarded
            // in the load callback without ever enabling its independent range simulation.
            UnityEngine.Events.UnityAction<Scene,LoadSceneMode> onLoad=null;
            onLoad=(s,mode)=>{
                if(mode!=LoadSceneMode.Additive || s.name!=targetName)return;
                SceneManager.sceneLoaded-=onLoad;
                if(!this || token!=rustGeneration){MuteRustScene(s);SceneManager.UnloadSceneAsync(s);return;}
                rustPreview=s;PrepareRustPreview(s);
            };
            SceneManager.sceneLoaded+=onLoad;
            AsyncOperation op=null;
            try{op=SceneManager.LoadSceneAsync(targetName,new LoadSceneParameters(LoadSceneMode.Additive,LocalPhysicsMode.Physics3D));}
            catch(Exception e){Debug.LogWarning("Sector17 title: "+e.Message);}
            if(op==null){SceneManager.sceneLoaded-=onLoad;RustFallback(token);yield break;}
            while(!op.isDone)
            {
                if(token!=rustGeneration)yield break;
                rustProgress=Mathf.Min(.9f,op.progress);
                rustFront.Loading("ЗАГРУЖАЕМ ЛЕСНОЙ УЧАСТОК",rustProgress,0);
                yield return null;
            }
            if(token!=rustGeneration)yield break;
            if(!rustPreview.isLoaded||!rustFrontCar||!rustFrontFire){RustFallback(token);yield break;}
            rustReady=true;rustFrontClock=Time.unscaledTime;TickRustBackdrop();rustProgress=1f;
            while(Time.realtimeSinceStartup-since<RustMinimumCover){
                rustFront.Loading("СВЯЗЬ УСТАНОВЛЕНА",1,1);yield return null;
                if(token!=rustGeneration)yield break;
            }
            float t=0f;
            while(t<.25f){
                rustFront.Loading("СВЯЗЬ УСТАНОВЛЕНА",1,1,1f-t/.25f);
                yield return null;if(token!=rustGeneration)yield break;
                t+=Time.unscaledDeltaTime;
            }
            rustBusy=false;rustFront.Show(!started&&panel==Panel.Main,false,false);
        }

        void PrepareRustPreview(Scene s)
        {
            Camera authoredCamera=null;
            foreach(var root in s.GetRootGameObjects())
            {
                foreach(var run in root.GetComponentsInChildren<RustEnvironmentRange>(true)){run.enabled=false;run.BindStream(eye);}
                foreach(var cam in root.GetComponentsInChildren<Camera>(true)){if(!authoredCamera)authoredCamera=cam;cam.enabled=false;}
                foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
                foreach(var v in root.GetComponentsInChildren<Volume>(true))v.enabled=false;
                foreach(var l in root.GetComponentsInChildren<Light>(true))if(l.type==LightType.Directional)l.enabled=false;
                var terrain=root.GetComponentInChildren<Terrain>(true);if(terrain)rustFrontGround=terrain;
                foreach(var sound in root.GetComponentsInChildren<AudioSource>(true)){sound.Stop();sound.mute=true;}
                var car=root.GetComponentInChildren<RustCarController>(true);
                if(car){
                    rustFrontCar=car.transform;
                    if(!car.HeadlightsOn)car.ToggleHeadlights();
                    var audioRig=car.GetComponent<RustCarAudio>();if(audioRig)audioRig.enabled=false;
                    car.enabled=false;
                    foreach(var wheel in car.GetComponentsInChildren<WheelCollider>(true))wheel.enabled=false;
                    var rb=car.GetComponent<Rigidbody>();if(rb)rb.isKinematic=true;
                }
                var fire=root.GetComponentInChildren<RustCampfire>(true);
                if(fire){rustFrontFire=fire.transform;fire.SetLit(true);if(fire.Crackle && !verifying && !Application.isBatchMode){fire.Crackle.mute=false;if(fire.Crackle.clip && !fire.Crackle.isPlaying)fire.Crackle.Play();}}
            }
            if(authoredCamera){rustStartCamera=authoredCamera.transform.position;rustStartAim=rustStartCamera+authoredCamera.transform.forward*16f;}
            else if(rustFrontCar&&rustFrontFire){rustStartCamera=rustFrontCar.position+new Vector3(-10,4,8);rustStartAim=Vector3.Lerp(rustFrontCar.position,rustFrontFire.position,.25f);}
            eye.farClipPlane=420;
            s17Lighting.Apply(true,false,false,false,false,false,(20*60+25)/1440f,0f,0f,0f,420f,1f);
        }
        bool TickRustBackdrop()
        {
            if(!rustFront)return false;
            if(rustFrontCar && rustReady){
                float phase=(Time.unscaledTime-rustFrontClock)*.078f;
                Vector3 side=Vector3.Cross(Vector3.up,(rustStartAim-rustStartCamera).normalized);
                Vector3 pos=rustStartCamera+side*Mathf.Sin(phase)*2.65f+Vector3.up*(.45f*(1-Mathf.Cos(phase)));
                if(rustFrontGround)pos.y=Mathf.Max(pos.y,rustFrontGround.SampleHeight(pos)+rustFrontGround.transform.position.y+1.5f);
                Vector3 aim=rustStartAim+Vector3.up*.27f-side*(rustGarage?.2f:2.1f);
                if(rustGarage)aim=Vector3.Lerp(aim,rustFrontCar.position+Vector3.up*.7f,.50f);
                pawn.position=pos;eye.transform.localPosition=Vector3.zero;eye.transform.rotation=Quaternion.LookRotation(aim-pos,Vector3.up);
            }
            return true;
        }
        bool TickRustFrontControls()
        {
            if(!rustFront)return false;
            bool title=!started&&panel==Panel.Main&&!lanChatOpen;
            rustFront.Show(title,rustGarage,rustBusy);
            if(rustBusy){if(!started)TickRustBackdrop();return true;}
            if(title&&rustGarage&&Input.GetKeyDown(KeyCode.Escape)){rustGarage=false;return true;}
            return false;
        }
        bool RustFrontConsumesGui()=>rustFront && (rustBusy || (!started && panel==Panel.Main&&!lanChatOpen));
        void OnRustAction(RustFrontCanvas.ActionId action)
        {
            if(started||rustBusy||panel!=Panel.Main)return;
            switch(action){
                case RustFrontCanvas.ActionId.Play:OpenWorldSlots();break;
                case RustFrontCanvas.ActionId.Garage:rustGarage=true;break;
                case RustFrontCanvas.ActionId.Back:rustGarage=false;break;
                case RustFrontCanvas.ActionId.Settings:settingsBack=Panel.Main;Open(Panel.Settings);break;
                case RustFrontCanvas.ActionId.Network:OpenLanPanel(Panel.Main);break;
                case RustFrontCanvas.ActionId.Archive:archiveFromTitle=true;archiveSelected="";Open(Panel.Archive);break;
                case RustFrontCanvas.ActionId.Quit:Application.Quit();break;
                case RustFrontCanvas.ActionId.Drive:StartCoroutine(RustDriveRange());break;
            }
            if(rustFront)rustFront.Show(panel==Panel.Main,rustGarage,rustBusy);
        }
        void RustFallback(int token)
        {
            if(token!=rustGeneration)return;
            Debug.LogWarning("Sector17 title: no usable range preview; keeping the expedition menu available.");
            ReleaseRustFrontEnd();rustFailed=true;BuildTitle();rustFailed=false;
        }

        static void MuteRustScene(Scene s){if(s.IsValid()&&s.isLoaded)foreach(var root in s.GetRootGameObjects())root.SetActive(false);}
        AsyncOperation UnloadRustPreview()
        {
            rustReady=false;rustFrontCar=rustFrontFire=null;rustFrontGround=null;
            if(!rustPreview.IsValid()||!rustPreview.isLoaded)return rustUnload;
            var owned=rustPreview;rustPreview=default;
            MuteRustScene(owned);rustUnload=SceneManager.UnloadSceneAsync(owned);
            return rustUnload;
        }
        bool QueueRustSlot(int id,string key)
        {
            if(!rustFront || rustCommit || verifying || lanGuestWorld)return false;
            if(rustBusy)return true;
            StartCoroutine(LoadRustSlot(id,key));return true;
        }
        IEnumerator LoadRustSlot(int id,string key)
        {
            rustBusy=true;float since=Time.realtimeSinceStartup;int token=rustGeneration;rustProgress=0;
            rustFront.Show(false,false,true);rustFront.Loading("ПРОВЕРЯЕМ СОХРАНЕНИЕ",0,0);yield return null;
            if(token!=rustGeneration)yield break;
            var async=UnloadRustPreview();
            while(async!=null&&!async.isDone){rustProgress=.5f*async.progress;rustFront.Loading("ЗАКРЫВАЕМ ТЕРМИНАЛ",rustProgress,1);yield return null;if(token!=rustGeneration)yield break;}
            rustProgress=.5f;rustFront.Loading("ЧИТАЕМ СОХРАНЕНИЕ",rustProgress,1);
            while(Time.realtimeSinceStartup-since<RustMinimumCover){yield return null;if(token!=rustGeneration)yield break;}
            var latest=SaveDisk.ReadSlot(id);
            if(latest.State==null||latest.Key!=key){RecoverRustSlot();yield break;}
            rustProgress=.75f;rustFront.Loading("СОБИРАЕМ ЭКСПЕДИЦИЮ",rustProgress,2);yield return null;
            if(token!=rustGeneration)yield break;
            rustCommit=true;bool ok;
            try{ok=SelectWorldSlot(id);}finally{rustCommit=false;}
            if(!ok){RecoverRustSlot();yield break;}
            rustProgress=1;rustFront.Loading("ЭКСПЕДИЦИЯ ГОТОВА",1,2);yield return null;
            if(token==rustGeneration)ReleaseRustFrontEnd();
        }
        void RecoverRustSlot()
        {
            ReleaseRustFrontEnd();BuildTitle();OpenWorldSlots();
            worldSlotsStatus="Сохранение изменилось или недоступно. Выберите мир повторно.";
        }
        IEnumerator RustDriveRange()
        {
            rustBusy=true;int token=rustGeneration;float since=Time.realtimeSinceStartup;rustProgress=0;
            rustFront.Show(false,false,true);rustFront.Loading("ГОТОВИМ ПИКАП",0,1);yield return null;
            if(token!=rustGeneration)yield break;
            var unload=UnloadRustPreview();while(unload!=null&&!unload.isDone){yield return null;if(token!=rustGeneration)yield break;}
            var op=SceneManager.LoadSceneAsync(RustEnvironmentLaunch.SceneName,LoadSceneMode.Single);
            if(op==null){RustFallback(token);yield break;}
            op.allowSceneActivation=false;
            while(op.progress<.9f||Time.realtimeSinceStartup-since<RustMinimumCover){rustProgress=op.progress;rustFront.Loading("ОТКРЫВАЕМ АВТОПОЛИГОН",rustProgress,2);yield return null;}
            RustFrontRangeReturn.Arm();op.allowSceneActivation=true;
        }
        void RetireRustTitle()
        {
            if(rustCommit)return;
            ReleaseRustFrontEnd();
        }
        void ReleaseRustFrontEnd()
        {
            ++rustGeneration;UnloadRustPreview();
            rustBusy=false;rustGarage=false;
            if(rustFront){rustFront.gameObject.SetActive(false);Destroy(rustFront.gameObject);rustFront=null;}
        }
    }

    /// <summary>Allows the opted-in, isolated garage test drive to return to the title without touching slot saves.</summary>
    internal sealed class RustFrontRangeReturn : MonoBehaviour
    {
        static void RangeLoaded(Scene s,LoadSceneMode m)
        {
            if(s.name!=RustEnvironmentLaunch.SceneName || m!=LoadSceneMode.Single)return;
            SceneManager.sceneLoaded-=RangeLoaded;new GameObject("Test drive • Esc to return").AddComponent<RustFrontRangeReturn>();
        }
        internal static void Arm(){SceneManager.sceneLoaded-=RangeLoaded;SceneManager.sceneLoaded+=RangeLoaded;}
        void Update()
        {
            if(!Input.GetKeyDown(KeyCode.Escape))return;
            enabled=false;SceneManager.sceneLoaded+=ExpeditionLoaded;SceneManager.LoadSceneAsync("Expedition",LoadSceneMode.Single);
        }
        static void ExpeditionLoaded(Scene s,LoadSceneMode m)
        {
            if(s.name!="Expedition"||m!=LoadSceneMode.Single)return;
            SceneManager.sceneLoaded-=ExpeditionLoaded;
            if(!UnityEngine.Object.FindFirstObjectByType<SectorGame>())new GameObject("Sector 17").AddComponent<SectorGame>();
        }
    }
}
