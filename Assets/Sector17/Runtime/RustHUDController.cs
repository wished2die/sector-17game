using UnityEngine;
using UnityEngine.UI;

namespace Sector17
{
    /// <summary>Range-local ScreenSpaceOverlay HUD with a real 1920x1080 CanvasScaler.</summary>
    public sealed class RustHUDController : MonoBehaviour
    {
        RustPlayerController player;
        Canvas canvas;
        RectTransform root;
        CanvasScaler scaler;
        Font font;
        Text hp,energy,water,food,prompt,speed,coolQ,coolV,coolX,scanCount;
        Image hpBar,energyBar,waterBar,foodBar,promptBack;
        Text[] scanText;
        RectTransform[] scanRoots;
        float refreshAt;
        public CanvasScaler Scaler=>scaler;
        public int ScannerMarkers {get;private set;}
        public int ScannerNearby {get;private set;}
        public bool CarPanelVisible=>speed&&speed.gameObject.activeSelf;
        public string PromptText=>prompt?prompt.text:"";
        static readonly Color Ink=new Color(.91f,.93f,.86f,1);
        static readonly Color Dark=new Color(.035f,.055f,.065f,.78f);
        void Rect(RectTransform r,Vector2 anchor,Vector2 pos,Vector2 size,Vector2? pivot=null)
        {r.anchorMin=r.anchorMax=anchor;r.pivot=pivot??new Vector2(.5f,.5f);r.anchoredPosition=pos;r.sizeDelta=size;}
        RectTransform Node(string name,Transform parent,Vector2 anchor,Vector2 p,Vector2 s)
        {
            var obj=new GameObject(name,typeof(RectTransform));obj.transform.SetParent(parent,false);
            var r=(RectTransform)obj.transform;Rect(r,anchor,p,s);return r;
        }
        Image Box(string name,Transform parent,Vector2 anchor,Vector2 p,Vector2 s,Color color)
        {var r=Node(name,parent,anchor,p,s);var a=r.gameObject.AddComponent<Image>();a.color=color;a.raycastTarget=false;return a;}
        Text Label(string name,Transform parent,Vector2 anchor,Vector2 p,Vector2 s,int fs,TextAnchor alignment=TextAnchor.MiddleCenter)
        {
            var r=Node(name,parent,anchor,p,s);var t=r.gameObject.AddComponent<Text>();
            t.font=font;t.fontSize=fs;t.color=Ink;t.alignment=alignment;t.raycastTarget=false;
            t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;return t;
        }
        void Meter(string label,Color c,float dy,out Image fill,out Text text)
        {
            var frame=Box(label,root,new Vector2(1,0),new Vector2(-190,dy),new Vector2(288,32),Dark);
            var tr=(RectTransform)frame.transform;
            Box("track",tr,new Vector2(.5f,.5f),new Vector2(22,0),new Vector2(202,15),new Color(.12f,.15f,.17f,.85f));
            fill=Box("fill",tr,new Vector2(.5f,.5f),new Vector2(22,0),new Vector2(202,15),c);
            fill.rectTransform.pivot=new Vector2(0,.5f);fill.rectTransform.anchoredPosition=new Vector2(-79,0);
            text=Label("value",tr,new Vector2(.5f,.5f),new Vector2(-115,0),new Vector2(70,24),17);
        }
        void Slot(string key,string name,float x,out Text cooldown)
        {
            var p=Box(key+" / "+name,root,new Vector2(.5f,0),new Vector2(x,82),new Vector2(130,56),Dark);
            var t=Label("title",p.transform,new Vector2(.5f,.5f),new Vector2(0,12),new Vector2(122,26),17);
            t.text=key+"  "+name;
            cooldown=Label("cooldown",p.transform,new Vector2(.5f,.5f),new Vector2(0,-12),new Vector2(122,20),15);
        }

        public void Initialize(RustPlayerController controller)
        {
            player=controller;
            var go=new GameObject("Rust player HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            // Screen Space Overlay must be a scene-root canvas, never inherit character pitch/position.
            root=(RectTransform)go.transform;canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=120;
            scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;scaler.matchWidthOrHeight=.5f;
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // Four exact survival categories, bars and numeric values.
            Meter("HP",new Color(.23f,.69f,.31f,1),182,out hpBar,out hp);
            Meter("ENERGY",new Color(.91f,.66f,.18f,1),143,out energyBar,out energy);
            Meter("WATER",new Color(.20f,.57f,.91f,1),104,out waterBar,out water);
            Meter("FOOD",new Color(.92f,.40f,.13f,1),65,out foodBar,out food);
            Slot("Q","Рывок",-145,out coolQ);Slot("V","Сканер",0,out coolV);Slot("X","Лечение",145,out coolX);
            promptBack=Box("interaction prompt",root,new Vector2(.5f,.5f),new Vector2(0,-88),new Vector2(580,38),new Color(.01f,.025f,.04f,.65f));
            prompt=Label("prompt",promptBack.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(568,36),20);
            var cross=Label("crosshair",root,new Vector2(.5f,.5f),Vector2.zero,new Vector2(28,30),19);
            cross.text="+";cross.color=new Color(.9f,.92f,.9f,.72f);
            speed=Label("driving status",root,new Vector2(.5f,0),new Vector2(0,158),new Vector2(590,38),22);
            speed.gameObject.SetActive(false);
            scanCount=Label("scanner nearby",root,new Vector2(.5f,1),new Vector2(0,-75),new Vector2(440,32),19);
            scanCount.color=new Color(.31f,.86f,.86f,1);scanCount.gameObject.SetActive(false);
            scanText=new Text[24];scanRoots=new RectTransform[24];
            for(int i=0;i<scanText.Length;i++)
            {
                var marker=Box("scanner marker",root,new Vector2(.5f,.5f),Vector2.zero,new Vector2(172,29),new Color(.025f,.10f,.12f,.72f));
                scanRoots[i]=(RectTransform)marker.transform;
                scanText[i]=Label("marker text",marker.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(166,28),16);
                scanText[i].color=new Color(.31f,.86f,.86f,1);marker.gameObject.SetActive(false);
            }
        }
        void OnDestroy(){if(canvas)Destroy(canvas.gameObject);}
        static void SetMeter(Image fill,Text text,string name,float val)
        {fill.rectTransform.sizeDelta=new Vector2(202*Mathf.Clamp01(val/100f),15);text.text=name+" "+Mathf.RoundToInt(val);}
        static void Cool(Text txt,float left,string cost)
        {txt.text=left>0?Mathf.CeilToInt(left)+" сек":cost+" EN";}
        void Update()
        {
            if(!player||!canvas)return;
            var s=player.Skills;
            bool refresh=Time.unscaledTime>=refreshAt;
            if(refresh)
            {
                refreshAt=Time.unscaledTime+.10f;
                SetMeter(hpBar,hp,"HP",s.Health);SetMeter(energyBar,energy,"EN",s.Energy);
                SetMeter(waterBar,water,"H2O",s.Water);SetMeter(foodBar,food,"FOOD",s.Food);
                Cool(coolQ,s.DashCooldown,"25");Cool(coolV,s.ScannerCooldown,"30");Cool(coolX,s.HealCooldown,"45");
                string p=player.Prompt;prompt.text=p;promptBack.gameObject.SetActive(!string.IsNullOrEmpty(p));
                var car=player.Vehicle.Occupied;
                speed.gameObject.SetActive(car);
                if(car)speed.text=$"{car.SpeedKmh:0} км/ч   |   Передача {(car.Gear<0?"R":car.Gear.ToString())}   |   Фары {(car.HeadlightsOn?"ВКЛ":"ВЫКЛ")}";
            }
            ScannerMarkers=0;ScannerNearby=0;
            if(s.Scanning&&player.View)
            {
                var candidates=RustRangeInteractable.Active;
                for(int i=0;i<candidates.Count;i++)
                {
                    var item=candidates[i];if(!item||!item.isActiveAndEnabled)continue;
                    float dist=Vector3.Distance(player.transform.position,item.Marker);
                    if(dist>PlayerSkillsSystem.ScanRadius)continue;ScannerNearby++;
                    if(ScannerMarkers>=scanText.Length)continue;
                    var screen=player.View.WorldToScreenPoint(item.Marker);
                    if(screen.z<=0||screen.x<0||screen.y<0||screen.x>Screen.width||screen.y>Screen.height)continue;
                    var slot=scanRoots[ScannerMarkers];
                    if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,null,out var p))continue;
                    slot.anchoredPosition=p;slot.gameObject.SetActive(true);
                    if(refresh||string.IsNullOrEmpty(scanText[ScannerMarkers].text))scanText[ScannerMarkers].text=item.Title+"  "+Mathf.RoundToInt(dist)+"m";ScannerMarkers++;
                }
            }
            scanCount.gameObject.SetActive(s.Scanning);if(s.Scanning&&refresh)scanCount.text="Объектов в 35 м: "+ScannerNearby;
            for(int i=ScannerMarkers;i<scanRoots.Length;i++)if(scanRoots[i].gameObject.activeSelf)scanRoots[i].gameObject.SetActive(false);
        }
    }
}