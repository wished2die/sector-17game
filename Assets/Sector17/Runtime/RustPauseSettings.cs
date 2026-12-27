using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly Color32 RustCoal=new Color32(22,24,26,226), RustPlate=new Color32(45,48,50,245), RustRed=new Color32(205,65,43,255), RustPale=new Color32(230,232,224,255), RustAsh=new Color32(156,164,166,255);
        sealed class RustHit
        {
            public Rect area; public Image face,fill; public Color normal; public Action click;
            public Action<float> set; public Func<float> get; public Func<string> read;
            public TextMeshProUGUI label; public float previousValue=float.NaN;
        }
        readonly List<RustHit> rustHits=new List<RustHit>(26);
        RectTransform rustCanvasRoot,rustStage; CanvasGroup rustGroup; Panel? rustShowing;
        int rustTab,rustPressed=-1,rustHover=-1; bool rustRebuild,rustConfirm; int rustConfirmMode;
        float rustOpened,rustFovCache=-1; AudioSource rustClick;
        internal float RustFieldFov => rustFovCache>=0?rustFovCache:(rustFovCache=Mathf.Clamp(PlayerPrefs.GetFloat("s17.ui.fieldFov",72),55,100));
        static RectTransform RustRect(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        Image RustBlock(string id,Rect rect,Color color)
        {
            var r=RustRect(rustStage,id,rect.x,rect.y,rect.width,rect.height);var im=r.gameObject.AddComponent<Image>();im.color=color;im.raycastTarget=false;return im;
        }
        TextMeshProUGUI RustWord(string id,Rect r,string s,float size,Color color,bool bold=false,bool center=false)
        {
            var go=RustRect(rustStage,id,r.x,r.y,r.width,r.height);var t=go.gameObject.AddComponent<TextMeshProUGUI>();
            var font=RustUITheme.Typeface;if(font!=null)t.font=font;t.color=color;t.raycastTarget=false;t.richText=false;t.text=s;t.fontSize=size;
            t.characterSpacing=bold?1.6f:0f;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.alignment=center?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft;t.overflowMode=TextOverflowModes.Truncate;return t;
        }
        void RustIcon(string id,float x,float y,float size)
        {
            var icon=RustUITheme.Icon(id);if(!icon)return;
            var im=RustBlock("Icon."+id,new Rect(x,y,size,size),RustPale);im.sprite=icon;im.preserveAspect=true;
        }
        void RustButton(Rect r,string id,string titleText,Action click,bool primary=false,bool enabled=true)
        {
            Color baseColor=primary?(Color)RustRed:RustPlate;
            var face=RustBlock("Button."+id,r,enabled?baseColor:new Color(.15f,.16f,.16f,.92f));
            var label=RustWord("Label."+id,new Rect(r.x+8,r.y,r.width-16,r.height),titleText,r.height>50?22:17,enabled?RustPale:RustAsh,true,true);
            if(enabled)rustHits.Add(new RustHit{area=r,face=face,normal=baseColor,click=click,label=label});
        }
        void RustSlider(float y,string id,string titleText,Func<float> get,Action<float> set,Func<string> read)
        {
            RustWord(id+".Caption",new Rect(451,y,284,42),titleText,17,RustPale);
            var track=new Rect(728,y+19,302,5);RustBlock(id+".Track",track,RustPlate);
            var fill=RustBlock(id+".Value",track,RustRed);var label=RustWord(id+".Readout",new Rect(1040,y,108,42),read(),16,RustPale,false,true);
            rustHits.Add(new RustHit{area=new Rect(track.x,y,track.width,42),fill=fill,get=get,set=set,read=read,label=label});
        }
        void RustFoundation(string id,string headline,string eyebrow,string icon)
        {
            rustStage=RustRect(rustCanvasRoot,"Surface."+id,0,0,1280,720);
            rustStage.anchorMin=rustStage.anchorMax=rustStage.pivot=new Vector2(.5f,.5f);rustStage.anchoredPosition=Vector2.zero;
            rustGroup=rustStage.gameObject.AddComponent<CanvasGroup>();rustGroup.blocksRaycasts=false;
            RustBlock("Backdrop",new Rect(-3100,-2000,7480,4720),new Color(.025f,.03f,.032f,.87f));
            RustBlock("Panel",new Rect(80,60,1120,600),RustCoal);
            var grain=RustUITheme.Grain;if(grain){var g=RustRect(rustStage,"Material.Grain",80,60,1120,600).gameObject.AddComponent<RawImage>();g.texture=grain;g.uvRect=new Rect(0,0,3.1f,1.66f);g.color=new Color(.38f,.39f,.40f,.012f);g.raycastTarget=false;}
            RustBlock("Frame.Top",new Rect(80,60,1120,1),RustPlate);RustBlock("Frame.Bottom",new Rect(80,659,1120,1),RustPlate);RustBlock("Frame.Left",new Rect(80,60,1,600),RustPlate);RustBlock("Frame.Right",new Rect(1199,60,1,600),RustPlate);
            RustBlock("Accent",new Rect(80,60,6,104),RustRed);RustIcon(icon,113,102,40);
            RustWord("Section",new Rect(174,77,850,24),eyebrow,14,RustAsh,true);
            RustWord("Title",new Rect(172,100,885,55),headline,43,RustPale,true);
            RustBlock("Divider",new Rect(112,164,1056,1),RustPlate);
        }
        void RustEnsureCanvas()
        {
            if(rustCanvasRoot)return;
            var go=new GameObject("RustSecondaryCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.transform.SetParent(transform,false);
            var c=go.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=16;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            rustCanvasRoot=(RectTransform)go.transform;
            rustClick=go.AddComponent<AudioSource>();rustClick.playOnAwake=false;rustClick.spatialBlend=0;rustClick.ignoreListenerPause=true;
        }
        internal void HideRustSecondary()
        {
            if(rustCanvasRoot&&rustCanvasRoot.gameObject.activeSelf)rustCanvasRoot.gameObject.SetActive(false);
            rustShowing=null;rustPressed=rustHover=-1;rustConfirm=false;
        }
        // Input deliberately uses the same canonical coordinates as the existing IMGUI router.
        // No second EventSystem, capture of LAN chat input, or competing cursor manager.
        internal bool DrawRustSecondary()
        {
            var p=panel;
            if(!p.HasValue|| (p!=Panel.Pause&&p!=Panel.Lost&&p!=Panel.Settings&&p!=Panel.Keypad)||
               (p==Panel.Settings&&(bindingMenu||voiceSettings||worldDetailSettings))){HideRustSecondary();return false;}
            RustEnsureCanvas();if(!rustCanvasRoot.gameObject.activeSelf)rustCanvasRoot.gameObject.SetActive(true);
            bool changed=rustShowing!=p;
            if(changed||rustRebuild)
            {
                if(changed){rustOpened=Time.unscaledTime;rustConfirm=false;rustTab=0;}
                if(rustStage){rustStage.gameObject.SetActive(false);Destroy(rustStage.gameObject);}
                rustHits.Clear();rustShowing=p;rustRebuild=false;rustPressed=rustHover=-1;
                switch(p.Value){case Panel.Settings: RustSettings();break;case Panel.Pause:RustPause();break;case Panel.Keypad:RustLock();break;case Panel.Lost:RustDeath();break;}
            }
            float progress=Mathf.Clamp01((Time.unscaledTime-rustOpened)*6f+.12f);rustGroup.alpha=progress;rustStage.localScale=Vector3.one*Mathf.Lerp(.99f,1,progress);
            var e=Event.current;if(e==null)return true;
            if(p==Panel.Keypad)RustLockInput(e);
            int hover=-1;for(int i=0;i<rustHits.Count;i++)if(rustHits[i].area.Contains(e.mousePosition)){hover=i;break;}
            if(hover!=rustHover){if(hover>=0&&!verifying&&!Application.isBatchMode&&e.type==EventType.MouseMove)RustUITheme.PlayFeedback(rustClick,true);rustHover=hover;}
            for(int i=0;i<rustHits.Count;i++){var h=rustHits[i];if(h.face)h.face.color=i==hover?Color.Lerp(h.normal,Color.white,.14f):h.normal;
                if(h.fill){float val=h.get();if(val!=h.previousValue){h.previousValue=val;var v=h.fill.rectTransform.sizeDelta;v.x=h.area.width*Mathf.Clamp01(val);h.fill.rectTransform.sizeDelta=v;h.label.text=h.read();}}}
            if(e.type==EventType.MouseDown&&e.button==0&&hover>=0){rustPressed=hover;var h=rustHits[hover];if(h.set!=null)h.set(Mathf.InverseLerp(h.area.xMin,h.area.xMax,e.mousePosition.x));e.Use();}
            else if(e.type==EventType.MouseDrag&&rustPressed>=0){var h=rustHits[rustPressed];if(h.set!=null)h.set(Mathf.InverseLerp(h.area.xMin,h.area.xMax,e.mousePosition.x));e.Use();}
            else if(e.type==EventType.MouseUp&&e.button==0&&rustPressed>=0){int i=rustPressed;rustPressed=-1;e.Use();if(i==hover&&rustHits[i].click!=null){if(!verifying&&!Application.isBatchMode)RustUITheme.PlayFeedback(rustClick,false);rustHits[i].click();}}
            return true;
        }
        static string ReadWindowsBuildNumber()
        {
            try
            {
                var stamp=System.IO.File.ReadAllLines(System.IO.Path.Combine(Application.dataPath,"sector17-build.txt"));
                // A stale stamp from a different player must never identify this build.
                if(stamp.Length==2 && string.Equals(stamp[1],Application.buildGUID,StringComparison.OrdinalIgnoreCase) &&
                   DateTime.TryParseExact(stamp[0],"yyyyMMddHHmmss",System.Globalization.CultureInfo.InvariantCulture,
                       System.Globalization.DateTimeStyles.None,out _))
                    return stamp[0];
            }
            catch(System.IO.IOException e){Debug.LogWarning(e.Message);}
            catch(UnauthorizedAccessException e){Debug.LogWarning(e.Message);}
            return "н/д";
        }
        static string pauseBuildInfo;
        void RustPause()
        {
            RustFoundation("Pause","Пауза","ЭКСПЕДИЦИЯ   /   СИСТЕМНОЕ МЕНЮ","settings");
            var api=SystemInfo.graphicsDeviceType;
            string backend=api==UnityEngine.Rendering.GraphicsDeviceType.Direct3D12?"DirectX 12":
                api==UnityEngine.Rendering.GraphicsDeviceType.Direct3D11?"DirectX 11":api.ToString();
            if(pauseBuildInfo==null)
            {
                string build=Application.isEditor?"Editor":"Сборка "+ReadWindowsBuildNumber();
                pauseBuildInfo=$"v{Application.version}   /   {build}   /   {backend}";
                Debug.Log($"SECTOR17_PAUSE {pauseBuildInfo} guid={Application.buildGUID} api={api}");
            }
            RustWord("BuildInfo",new Rect(480,596,673,32),pauseBuildInfo,16,RustPale).alignment=TextAlignmentOptions.MidlineRight;
            RustWord("Session",new Rect(132,208,774,42),LanActive?"Сетевая сессия продолжается":"Экспедиция приостановлена",25,RustPale,true);
            RustWord("Checkpoint",new Rect(132,258,950,44),"Мир автоматически сохраняется каждую минуту.",18,RustAsh);
            if(rustConfirm)
            {
                string warning=rustConfirmMode==1?"Завершить жизнь персонажа и перейти к возрождению?":rustConfirmMode==2?(lanGuestWorld?"Закрыть игру и выйти из сетевого мира?":"Сохранить мир и закрыть игру?"):(lanGuestWorld?"Выйти из сетевого мира?":"Сохранить мир и выйти в главное меню?");
                RustWord("Confirm",new Rect(131,319,990,52),warning,23,RustPale,true);
                RustButton(new Rect(132,403,320,54),"ConfirmAction",rustConfirmMode==1?"Завершить жизнь":rustConfirmMode==2?"Закрыть игру":(lanGuestWorld?"Выйти из мира":"Сохранить и выйти"),()=>{if(rustConfirmMode==1){if(state!=null&&panel==Panel.Pause){Lose(true);RustMarkFatal("Добровольное возрождение");}}else if(rustConfirmMode==2){PlayerPrefs.Save();Application.Quit();}else BackToTitle();},true);
                RustButton(new Rect(472,403,240,54),"Cancel","Остаться",()=>{rustConfirm=false;rustRebuild=true;});return;
            }
            RustButton(new Rect(132,331,402,60),"Continue","Продолжить",()=>Open(null),true);
            RustButton(new Rect(132,404,402,52),"Settings","Настройки",()=>{settingsBack=Panel.Pause;Open(Panel.Settings);});
            RustButton(new Rect(132,471,402,52),"Respawn","Возродиться",()=>{rustConfirmMode=1;rustConfirm=true;rustRebuild=true;},false,started&&state!=null);
            RustButton(new Rect(571,331,402,60),"Exit","В главное меню",()=>{rustConfirmMode=0;rustConfirm=true;rustRebuild=true;});
            RustButton(new Rect(571,404,402,52),"QuitApp","Выход из игры",()=>{rustConfirmMode=2;rustConfirm=true;rustRebuild=true;});
            RustWord("Hint",new Rect(132,600,335,25),"ESC    Вернуться в игру",14,RustAsh);
        }
        static readonly string[] RustSections={"Графика","Звук","Управление","Связь"};
        void RustSettings()
        {
            RustFoundation("Settings","Настройки","ПАРАМЕТРЫ   /   СЕКТОР 17","settings");
            for(int j=0;j<RustSections.Length;j++){int n=j;RustButton(new Rect(115,192+j*63,276,51),"Tab."+j,RustSections[j],()=>{rustTab=n;rustRebuild=true;},j==rustTab);}
            RustButton(new Rect(115,568,276,55),"Apply","Готово",SaveSettings,true);
            RustBlock("ColumnRule",new Rect(416,190,1,427),RustPlate);
            RustWord("Page",new Rect(449,184,700,49),RustSections[rustTab].ToUpperInvariant(),26,RustPale,true);
            if(rustTab==0)
            {
                RustSlider(242,"Resolution","Разрешение рендера",()=>Mathf.InverseLerp(300,MonitorEffect.MaxWidth,MonitorEffect.ResolvedWidth(Screen.width,monitor.Pixels)),v=>monitor.Pixels=Mathf.RoundToInt(Mathf.Lerp(300,MonitorEffect.MaxWidth,v)),()=>MonitorEffect.ResolvedWidth(Screen.width,monitor.Pixels)+" px");
                RustSlider(294,"Fov","Поле зрения",()=>Mathf.InverseLerp(55,100,RustFieldFov),v=>{rustFovCache=Mathf.Round(Mathf.Lerp(55,100,v));PlayerPrefs.SetFloat("s17.ui.fieldFov",rustFovCache);if(started&&eye!=null&&!RangedAiming)eye.fieldOfView=rustFovCache;},()=>Mathf.RoundToInt(RustFieldFov)+"°");
                RustSlider(346,"Vhs","Эффект VHS",()=>monitor.Vhs,v=>monitor.Vhs=v,()=>Mathf.RoundToInt(monitor.Vhs*100)+"%");
                RustButton(new Rect(450,406,215,44),"AA",monitor.EdgeAA?"TAA: вкл.":"TAA: выкл.",()=>{monitor.EdgeAA=!monitor.EdgeAA;rustRebuild=true;});
                RustButton(new Rect(675,406,244,44),"DXR",monitor.CanTrace?(monitor.UseRays?"DXR: вкл.":"DXR: выкл."):"DXR недоступен",()=>{monitor.UseRays=!monitor.UseRays;rustRebuild=true;},monitor.CanTrace&&monitor.UseRays,monitor.CanTrace);
                RustButton(new Rect(929,406,222,44),"Native","Родное разрешение",()=>{monitor.Pixels=0;rustRebuild=true;});
                string[] modes={"Окно","Без рамки","Полный экран"};for(int j=0;j<3;j++){int k=j;RustButton(new Rect(450+j*237,466,226,43),"Display."+j,modes[j],()=>{ChangeDisplayMode((GameDisplayMode)k);rustRebuild=true;},(int)displayMode==j);}
                RustButton(new Rect(450,526,345,45),"Detail","Дальность прорисовки",()=>worldDetailSettings=true);
                var names=QualitySettings.names;
                if(names.Length>0)RustButton(new Rect(806,526,345,45),"Quality","Качество: "+names[Mathf.Clamp(QualitySettings.GetQualityLevel(),0,names.Length-1)],()=>{var next=(QualitySettings.GetQualityLevel()+1)%names.Length;QualitySettings.SetQualityLevel(next,true);PlayerPrefs.SetString("s17.ui.quality",names[next]);rustRebuild=true;});
                RustWord("Graphics.FrameGeneration",new Rect(451,574,700,25),"NVIDIA DLSS Frame Generation: недоступна в этой сборке",14,RustAsh);
                RustWord("Graphics.API",new Rect(451,600,700,26),"Устройство: "+SystemInfo.graphicsDeviceType+"   /   "+SystemInfo.graphicsDeviceName,14,RustAsh);
            }
            else if(rustTab==1)
            {
                RustSlider(242,"Master","Общая громкость",()=>volume,v=>{volume=v;AudioListener.volume=v;},()=>Mathf.RoundToInt(volume*100)+"%");
                RustAudioSlider(304,0,"Транспорт");RustAudioSlider(366,1,"Окружение");RustAudioSlider(428,2,"Аномалии");
                RustButton(new Rect(450,513,470,48),"Voice","Микрофон и голосовой чат",()=>voiceSettings=true);
            }
            else if(rustTab==2)
            {
                RustSlider(249,"Look","Чувствительность мыши",()=>Mathf.InverseLerp(.45f,5,sensitivity),v=>sensitivity=Mathf.Lerp(.45f,5,v),()=>sensitivity.ToString("0.00"));
                RustButton(new Rect(450,331,470,54),"Bindings","Назначение клавиш",()=>{bindingMenu=true;bindingCapture=-1;bindingMessage="";});
                RustWord("Input.Hint",new Rect(450,404,650,70),"Действия и конфликты клавиш проверяются в меню назначений.",18,RustAsh);
            }
            else
            {
                RustButton(new Rect(450,256,520,55),"Network",started?"Открыть по сети":"Сетевая игра",()=>OpenLanPanel(Panel.Settings));
                RustButton(new Rect(450,329,520,51),"VoiceLink","Микрофон и голосовой чат",()=>voiceSettings=true);
                bool valid=SectorPresence.ValidId(discordAppId);
                RustButton(new Rect(450,400,520,51),"Discord",!valid?"Discord не настроен":discordShare?"Статус Discord: виден":"Статус Discord: скрыт",()=>{discordShare=!discordShare;UpdateDiscordPresence();PlayerPrefs.SetInt("s17.discordPresence",discordShare?1:0);rustRebuild=true;},valid&&discordShare,valid);
            }
        }
        internal void RustApplySavedQuality()
        {
            if(verifying||!PlayerPrefs.HasKey("s17.ui.quality"))return;
            string[] names=QualitySettings.names;int index=Array.IndexOf(names,PlayerPrefs.GetString("s17.ui.quality"));
            if(index>=0&&index!=QualitySettings.GetQualityLevel())QualitySettings.SetQualityLevel(index,true);
        }
        void RustAudioSlider(float y,int group,string label)
        {
            RustSlider(y,"Bus."+group,label,()=>RustCategoryVolume.Get(group),v=>RustCategoryVolume.Set(group,v),()=>Mathf.RoundToInt(RustCategoryVolume.Get(group)*100)+"%");
        }
    }

    /// <summary>Linear category gains; applied by the original sound owners, never to voice chat or recordings.</summary>
    internal static class RustCategoryVolume
    {
        static readonly float[] gains={-1,-1,-1};
        static readonly string[] keys={"s17.ui.bus.vehicle","s17.ui.bus.environment","s17.ui.bus.anomaly"};
        internal static float Get(int bus){if(gains[bus]<0)gains[bus]=Mathf.Clamp01(PlayerPrefs.GetFloat(keys[bus],1));return gains[bus];}
        internal static void Set(int bus,float value){gains[bus]=Mathf.Clamp01(value);PlayerPrefs.SetFloat(keys[bus],gains[bus]);if(bus==1)RealEnvironmentAudio.RefreshFireGain(gains[bus]);}
        internal static float Vehicle=>Get(0);internal static float Environment=>Get(1);internal static float Anomaly=>Get(2);
    }
}
