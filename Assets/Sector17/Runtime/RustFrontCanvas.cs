using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sector17
{
    /// <summary>Retained title and loading presentation. The scene and save workflows remain owned by SectorGame.</summary>
    public sealed class RustFrontCanvas : MonoBehaviour
    {
        public enum ActionId { Play, Garage, Settings, Quit, Network, Archive, Back, Drive }
        static readonly Color Ink = new Color32(231,231,222,255), Ash = new Color32(164,172,168,255),
            Steel = new Color32(44,48,52,255), Rust = new Color32(205,65,43,255), Black = new Color32(22,24,26,255);
        [SerializeField] CanvasGroup menu, garage, loading;
        [SerializeField] TMP_Text stage, percent, tip, cameraTag;
        [SerializeField] Image progressBar;
        [SerializeField] AudioSource uiSounds;
        Action<ActionId> dispatch;
        int shownPercent=-1;
        public bool GarageVisible => garage && garage.gameObject.activeSelf;
        public bool IsComposed => menu && loading;
        const string PrefabPath="Sector17/FrontEnd/MainMenu";
        static readonly string[] Tips = {
            "В экспедиции карта сохраняет уже разведанную территорию.",
            "Ночью фары машины освещают обочину. Вдали лучше заметны огни лагеря.",
            "В настройках управления можно проверить назначенные клавиши." };
        public static RustFrontCanvas Create(Transform owner, Action<ActionId> callback)
        {
            var prefab=Resources.Load<GameObject>(PrefabPath);
            var template=prefab?prefab.GetComponent<RustFrontCanvas>():null;
            var view=template ? Instantiate(template,owner,false) : new GameObject("Sector 17 • Front End",typeof(RectTransform)).AddComponent<RustFrontCanvas>();
            if(!template)view.transform.SetParent(owner,false);
            view.Compose();
            view.dispatch=callback;
            if(template){
                var font=RustUITheme.Typeface;
                foreach(var txt in view.GetComponentsInChildren<TMP_Text>(true))if(font)txt.font=font;
                foreach(var h in view.GetComponentsInChildren<RustFrontHover>(true))h.Connect();
            }
            return view;
        }
        /// <summary>Build independently of scene state so Editor prefab generation uses the same authored UI.</summary>
        public void Compose()
        {
            if(IsComposed)return;
            var canvas=GetComponent<Canvas>(); if(!canvas)canvas=gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=900;
            var scale=GetComponent<CanvasScaler>(); if(!scale)scale=gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1920,1080);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            if(!GetComponent<GraphicRaycaster>())gameObject.AddComponent<GraphicRaycaster>();
            uiSounds=gameObject.AddComponent<AudioSource>();uiSounds.playOnAwake=false;uiSounds.spatialBlend=0;
            menu=Screen("Title"); garage=Screen("MotorPool"); loading=Screen("Loading");
            var main=Plate(menu,630);
            Label(main,"FIELD SYSTEMS     /     NORTH DISTRICT",52,48,480,32,19,Ash);
            Rule(main,52,105,44,5,Rust); Label(main,"ОПЕРАТИВНЫЙ АРХИВ",52,136,520,54,30,Ink);
            Label(main,"СЕКТОР",44,199,560,136,120,Ink,true); Label(main,"17",43,317,320,153,151,Rust,true);
            Rule(main,52,480,496,2,Steel);
            Row(main,ActionId.Play,"01","ИГРАТЬ",520,true);
            Row(main,ActionId.Garage,"02","ТРАНСПОРТ",603);
            Row(main,ActionId.Settings,"03","НАСТРОЙКИ",686);
            Row(main,ActionId.Quit,"04","ВЫХОД",769);
            SmallLink(main,ActionId.Network,"СЕТЕВАЯ ИГРА",52,876,240);
            SmallLink(main,ActionId.Archive,"АРХИВ",309,876,239);
            Label(main,"ТЕРМИНАЛ  017      /      ЭКСПЕДИЦИЯ",52,1003,490,30,18,Ash);
            var badge=Corner(menu.transform,"Live field feed",new Vector2(1,1),new Vector2(-380,-50),new Vector2(315,66));
            Shade(badge,new Color32(22,24,26,223)); Rule(badge,16,19,7,28,Rust);
            cameraTag=Label(badge,"ПРЯМОЙ ЭФИР   /   01",38,13,270,42,19,Ink,true);
            var motor=Plate(garage,640);Rule(motor,52,100,44,5,Rust);
            Label(motor,"02   /   МОТОПАРК",52,142,510,45,24,Ash);
            Label(motor,"ПОЛИГОН",47,211,550,93,76,Ink,true);
            Label(motor,"ПИКАП   /   4 × 4",52,345,520,64,39,Ink,true);
            Label(motor,"Ночная грунтовая дорога, фары и лагерь. Испытательный заезд не изменяет миры и сохранения.",52,430,490,145,27,Ash);
            Row(motor,ActionId.Drive,"01","НАЧАТЬ ЗАЕЗД",660,true);
            Row(motor,ActionId.Back,"02","НАЗАД",745);
            Label(motor,"ESC   /   ВЕРНУТЬСЯ ИЗ ЗАЕЗДА",52,1003,530,30,18,Ash);
            var cover=(RectTransform)loading.transform;
            Shade(cover,Black);
            var photo=Resources.Load<Texture2D>("Sector17/FrontEnd/NightField");
            if(photo){var field=Stretch(cover,"Northern perimeter");var raw=field.gameObject.AddComponent<RawImage>();raw.texture=photo;raw.color=new Color(.61f,.66f,.70f);raw.raycastTarget=false;
                var fit=field.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fit.aspectRatio=(float)photo.width/photo.height;}
            var band=Corner(cover,"Readout",new Vector2(0,0),new Vector2(0,0),new Vector2(1920,274));band.anchorMax=new Vector2(1,0);band.sizeDelta=new Vector2(0,274);band.pivot=Vector2.zero;
            Shade(band,new Color32(22,24,26,247));Rule(band,62,35,48,5,Rust);
            Label(band,"ПОЛЕВОЙ ТЕРМИНАЛ     /     СЕКТОР 17",129,20,670,39,20,Ash);
            stage=Label(band,"ПОДГОТОВКА",62,73,1250,76,52,Ink,true);
            tip=Label(band,Tips[0],64,181,1250,48,23,Ash);
            var readout=Corner(band,"Completion",new Vector2(1,1),new Vector2(-236,-70),new Vector2(178,80));
            percent=Text(readout,"0%",46,Rust,true);percent.alignment=TextAlignmentOptions.Right;
            var track=Stretch(band,"Progress track");track.anchorMin=new Vector2(0,0);track.anchorMax=new Vector2(1,0);track.offsetMin=new Vector2(63,24);track.offsetMax=new Vector2(-63,30);
            Shade(track,Steel);var bar=Stretch(track,"Progress");progressBar=Shade(bar,Rust);
            progressBar.raycastTarget=false;
            garage.gameObject.SetActive(false);loading.gameObject.SetActive(false);
        }
        CanvasGroup Screen(string n) => Stretch(transform,n).gameObject.AddComponent<CanvasGroup>();
        static RectTransform Stretch(Transform p,string n)
        { var r=new GameObject(n,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(p,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;return r; }
        static RectTransform Corner(Transform p,string n,Vector2 anchor,Vector2 offset,Vector2 size)
        { var r=Stretch(p,n);r.anchorMin=r.anchorMax=anchor;r.pivot=new Vector2(0,1);r.sizeDelta=size;r.anchoredPosition=offset;return r; }
        static RectTransform Box(Transform p,string n,float x,float y,float w,float h)
            =>Corner(p,n,new Vector2(0,1),new Vector2(x,-y),new Vector2(w,h));
        static Image Shade(RectTransform r,Color color)
        {var i=r.gameObject.AddComponent<Image>();i.color=color;i.raycastTarget=false;return i;}
        static RectTransform Plate(CanvasGroup parent,int w)
        {
            var slab=Corner(parent.transform,"Field terminal",new Vector2(0,1),Vector2.zero,new Vector2(w,1080));
            slab.anchorMin=new Vector2(0,0);slab.anchorMax=new Vector2(0,1);slab.sizeDelta=new Vector2(w,0);
            Shade(slab,new Color32(22,24,26,246));var grain=RustUITheme.Grain;
            if(grain){var r=Stretch(slab,"Cold rolled steel");var raw=r.gameObject.AddComponent<RawImage>();raw.texture=grain;raw.uvRect=new Rect(0,0,2,3.4f);raw.color=new Color(.40f,.41f,.42f,.018f);raw.raycastTarget=false;}
            return slab;
        }
        static TMP_Text Text(RectTransform r,string s,float size,Color color,bool bold)
        {
            var t=r.gameObject.AddComponent<TextMeshProUGUI>();var font=RustUITheme.Typeface;if(font)t.font=font;
            t.fontSize=size;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.color=color;t.text=s;t.raycastTarget=false;
            t.alignment=TextAlignmentOptions.MidlineLeft;t.richText=false;return t;
        }
        static TMP_Text Label(Transform p,string s,float x,float y,float w,float h,float size,Color c,bool bold=false)
            =>Text(Box(p,s,x,y,w,h),s,size,c,bold);
        static void Rule(Transform p,float x,float y,float w,float h,Color c)
            =>Shade(Box(p,"Rule",x,y,w,h),c);
        void Row(RectTransform p,ActionId id,string index,string label,int y,bool primary=false)
        {
            var box=Box(p,label,52,y,496,68);
            var image=Shade(box,primary?Rust:Steel);image.raycastTarget=true;
            Label(box,index,19,2,42,64,21,primary?Ink:Ash);
            Label(box,label,86,0,335,68,31,Ink,true);
            var chevron=RustUITheme.Icon("chevron-right");
            if(chevron){var glyph=Shade(Box(box,"Go",447,22,22,22),Ink);glyph.sprite=chevron;glyph.preserveAspect=true;}
            Wire(box,image,id,primary);
        }
        void SmallLink(RectTransform p,ActionId id,string label,int x,int y,int width)
        {
            var box=Box(p,label,x,y,width,58);var image=Shade(box,new Color32(35,38,40,255));image.raycastTarget=true;
            Label(box,label,17,0,width-20,58,21,Ink,true);Wire(box,image,id,false);
        }
        void Wire(RectTransform box,Image image,ActionId id,bool primary)
        {
            var b=box.gameObject.AddComponent<Button>();b.targetGraphic=image;
            var c=b.colors;c.normalColor=Color.white;c.highlightedColor=primary?new Color(.92f,.9f,.83f):new Color(1f,1f,1f);
            c.selectedColor=c.highlightedColor;c.pressedColor=new Color(.7f,.73f,.71f);c.fadeDuration=.12f;b.colors=c;
            var hover=box.gameObject.AddComponent<RustFrontHover>();
            hover.Bind(this,image,id);
        }
        internal void Activate(ActionId id){Feedback(false);dispatch?.Invoke(id);}
        internal void Feedback(bool hover){if(uiSounds)RustUITheme.PlayFeedback(uiSounds,hover);}
        public void Show(bool title,bool motor,bool load)
        {
            bool m=title&&!motor&&!load,g=title&&motor&&!load;
            bool selectMenu=m&&!menu.gameObject.activeSelf,selectGarage=g&&!garage.gameObject.activeSelf;
            menu.gameObject.SetActive(m);garage.gameObject.SetActive(g);loading.gameObject.SetActive(load);
            if((selectMenu||selectGarage)&&EventSystem.current){var button=(selectGarage?garage:menu).GetComponentInChildren<Button>();if(button)EventSystem.current.SetSelectedGameObject(button.gameObject);}
        }
        public void Loading(string label,float progress,int message,float alpha=1f)
        {
            int value=Mathf.RoundToInt(progress*100f);if(value!=shownPercent){shownPercent=value;percent.SetText("{0}%",value);}
            if(stage.text!=label)stage.text=label;
            string hint=Tips[Mathf.Abs(message)%Tips.Length];if(tip.text!=hint)tip.text=hint;
            var r=progressBar.rectTransform;r.anchorMax=new Vector2(Mathf.Clamp01(progress),1);r.offsetMax=Vector2.zero;
            loading.alpha=alpha;
        }
    }

}
