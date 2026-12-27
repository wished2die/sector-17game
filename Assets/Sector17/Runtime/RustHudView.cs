using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17
{
    /// <summary>A retained, pointer-transparent survival HUD. Only actual game data enters the view.</summary>
    internal sealed class RustHudView : MonoBehaviour
    {
        static readonly Color32 Ink=new(231,231,218,255), Muted=new(171,176,168,255), Rust=new(208,79,51,255),
            Graphite=new(27,30,31,218), Steel=new(50,56,56,221), Amber=new(224,168,46,255);
        static readonly Vector2 C=new(.5f,.5f), B=new(.5f,0), BR=new(1,0);
        internal Canvas Canvas {get;private set;}
        internal CanvasScaler Scaler {get;private set;}
        internal RectTransform Root {get;private set;}
        internal string Prompt=>promptText?promptText.text:"";
        internal bool CarVisible=>Canvas && Canvas.enabled && vehicle && vehicle.gameObject.activeSelf;
        internal bool SkillsVisible=>skills && skills.gameObject.activeSelf;
        Behaviour owner;
        Func<bool> allow;
        RectTransform belt,skills,vehicle,prompt,notification;
        TMP_Text beltName,promptText,noteText,speed,gear,rpm,lights,brake;
        Image rpmFill;
        GameObject gearCaption,rpmTrack;
        readonly float[] targetVital=new float[4],animatedVital={-1,-1,-1,-1};
        readonly Image[] vitalBars=new Image[4],slotFills=new Image[6],slotState=new Image[6];
        readonly RustHudDial[] dial=new RustHudDial[3];
        readonly TMP_Text[] vitalText=new TMP_Text[4],slotQty=new TMP_Text[6],slotFallback=new TMP_Text[6],skillTitle=new TMP_Text[3],skillInfo=new TMP_Text[3];
        readonly RawImage[] slotIcon=new RawImage[6];
        // TMP's numeric SetText overload marks layout and vertices dirty on every call.
        // Compare the exact input value, without slowing the animated bar or pose updates.
        struct NumericLabel
        {
            bool valid;
            float last;
            internal bool Changed(float value)
            {
                if(valid && value==last)return false;
                last=value;valid=true;return true;
            }
            internal void Forget()=>valid=false;
        }
        readonly NumericLabel[] vitalNumbers=new NumericLabel[4],slotNumbers=new NumericLabel[6];
        NumericLabel speedNumber,gearNumber,rpmNumber;
        static RectTransform BoxRect(string name,Transform parent,Vector2 anchor,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=anchor;r.pivot=C;r.anchoredPosition=new(x,y);r.sizeDelta=new(w,h);return r;
        }
        static Image Box(string name,Transform p,Vector2 a,float x,float y,float w,float h,Color color)
        { var b=BoxRect(name,p,a,x,y,w,h).gameObject.AddComponent<Image>();b.raycastTarget=false;b.color=color;return b;}
        internal static TMP_Text Text(string name,Transform p,Vector2 a,float x,float y,float w,float h,float size,
            TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft,bool bold=false)
        {
            var t=BoxRect(name,p,a,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            var type=RustUITheme.Typeface;if(type)t.font=type;t.fontSize=size;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            t.color=Ink;t.alignment=align;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Truncate;
            t.richText=false;t.raycastTarget=false;return t;
        }
        static RectTransform Panel(string id,Transform parent,Vector2 anchor,float x,float y,float w,float h)
        {
            var p=Box(id,parent,anchor,x,y,w,h,Graphite).rectTransform;
            if(RustUITheme.Grain)
            {
                var g=BoxRect("Grain",p,C,0,0,w,h).gameObject.AddComponent<RawImage>();
                g.texture=RustUITheme.Grain;g.color=new Color(.44f,.45f,.46f,.012f);g.raycastTarget=false;g.uvRect=new Rect(0,0,w/96f,h/96f);
            }
            return p;
        }
        static void On(GameObject o,bool v){ if(o.activeSelf!=v)o.SetActive(v); }
        static void Set(TMP_Text t,string v){v??="";if(t.text!=v)t.SetText(v);}
        internal static RustHudView Create(Behaviour host,string id,bool expedition,Func<bool> visible=null)
        {
            var go=new GameObject(id,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(RustHudView));
            var h=go.GetComponent<RustHudView>();h.owner=host;h.allow=visible;h.Root=(RectTransform)go.transform;
            h.Canvas=go.GetComponent<Canvas>();h.Canvas.renderMode=RenderMode.ScreenSpaceOverlay;h.Canvas.sortingOrder=12;
            h.Scaler=go.GetComponent<CanvasScaler>();h.Scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            h.Scaler.referenceResolution=new(1920,1080);h.Scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            h.Build(expedition);return h;
        }
        void LateUpdate()
        {
            if(!owner){Destroy(gameObject);return;}
            Canvas.enabled=owner.isActiveAndEnabled && (allow==null||allow());if(!Canvas.enabled)return;
            for(int i=0;i<4;i++)if(vitalBars[i] && animatedVital[i]!=targetVital[i])
            {
                animatedVital[i]=animatedVital[i]<0?targetVital[i]:Mathf.MoveTowards(animatedVital[i],targetVital[i],Time.unscaledDeltaTime*2.7f);
                vitalBars[i].rectTransform.sizeDelta=new(236*animatedVital[i],4);
            }
        }
        void Build(bool expedition)
        {
            var vit=BoxRect("Vitals",Root,BR,-145,33,236,16);
            if(expedition)
            {
                Gauge(vit,0,74,"ЗДОРОВЬЕ","health",new Color32(122,161,80,255));
                Gauge(vit,1,37,"ВЫНОСЛИВОСТЬ","",new Color32(103,164,179,255));
                Gauge(vit,2,0,"ЭНЕРГИЯ","energy",Amber);
            }
            else
            {
                Gauge(vit,0,111,"ЗДОРОВЬЕ","health",new Color32(122,161,80,255));
                Gauge(vit,1,74,"ЭНЕРГИЯ","energy",Amber);
                Gauge(vit,2,37,"ВОДА","water",new Color32(68,139,189,255));
                Gauge(vit,3,0,"ЕДА","food",new Color32(201,122,43,255));
            }
            notification=Panel("Notification",Root,BR,-177,expedition?166:192,300,49);
            noteText=Text("Message",notification,C,5,0,275,45,15);noteText.textWrappingMode=TextWrappingModes.Normal;
            Box("Rule",notification,C,-148,0,3,49,Rust);notification.gameObject.SetActive(false);
            if(expedition)
            {
                belt=BoxRect("Belt",Root,B,0,54,480,78);
                for(int i=0;i<6;i++)
                {
                    float x=(i-2.5f)*79;
                    slotFills[i]=Box("Slot"+(i+1),belt,C,x,0,75,72,Graphite);
                    var cell=slotFills[i].transform;slotState[i]=Box("Selected",cell,C,0,-34,75,4,Rust);
                    var key=Text("Key",cell,C,-23,23,20,19,14,TextAlignmentOptions.Center,true);key.text=(i+1).ToString();
                    slotIcon[i]=BoxRect("Item",cell,C,2,3,53,53).gameObject.AddComponent<RawImage>();slotIcon[i].raycastTarget=false;
                    slotFallback[i]=Text("ItemName",cell,C,0,0,69,32,12,TextAlignmentOptions.Center);slotFallback[i].textWrappingMode=TextWrappingModes.Normal;
                    slotQty[i]=Text("Quantity",cell,C,7,-23,54,20,13,TextAlignmentOptions.MidlineRight,true);
                }
                beltName=Text("HeldItem",belt,C,0,53,600,26,17,TextAlignmentOptions.Center,true);
            }
            skills=BoxRect("Skills",Root,B,0,expedition?157:57,454,44);
            for(int i=0;i<3;i++)
            {
                var cell=Panel("Skill"+i,skills,C,(i-1)*154,0,149,43);
                dial[i]=BoxRect("RadialCooldown",cell,C,-57,0,19,19).gameObject.AddComponent<RustHudDial>();
                dial[i].raycastTarget=false;
                skillTitle[i]=Text("Name",cell,C,12,8,113,19,14,TextAlignmentOptions.MidlineLeft,true);
                skillInfo[i]=Text("Status",cell,C,12,-10,113,18,12);
            }
            skills.gameObject.SetActive(false);
            vehicle=Panel("Vehicle",Root,B,0,expedition?164:85,454,98);
            Box("IgnitionAccent",vehicle,C,-225,0,4,98,Rust);
            speed=Text("Speed",vehicle,C,-151,5,115,74,55,TextAlignmentOptions.Center,true);
            var unit=Text("Unit",vehicle,C,-151,-30,105,19,12,TextAlignmentOptions.Center);unit.text="КМ/Ч";
            gear=Text("Gear",vehicle,C,-40,14,87,32,24,TextAlignmentOptions.Center,true);
            var transmission=Text("Transmission",vehicle,C,-40,-10,98,15,10,TextAlignmentOptions.Center);transmission.text="ПЕРЕДАЧА";gearCaption=transmission.gameObject;
            rpm=Text("RPM",vehicle,C,110,24,181,20,16,TextAlignmentOptions.MidlineLeft,true);
            rpmTrack=Box("TachometerTrack",vehicle,C,110,4,180,5,Steel).gameObject;rpmFill=Box("Tachometer",vehicle,C,20,4,180,5,Amber);rpmFill.rectTransform.pivot=new(0,.5f);
            lights=Text("Headlights",vehicle,C,64,-20,90,19,12);brake=Text("Handbrake",vehicle,C,159,-20,98,19,12);
            vehicle.gameObject.SetActive(false);
            prompt=Panel("Interaction",Root,C,0,-77,490,40);var actionIcon=RustUITheme.Icon("chevron-right");if(actionIcon){var icon=Box("ActionIcon",prompt,C,-220,0,20,20,Rust);icon.sprite=actionIcon;icon.preserveAspect=true;}promptText=Text("Action",prompt,C,15,0,435,36,19,TextAlignmentOptions.Center,true);prompt.gameObject.SetActive(false);
            if(!expedition)Box("Aim",Root,C,0,0,3,3,new Color(1,1,1,.78f));
        }
        void Gauge(RectTransform vit,int i,float y,string name,string icon,Color32 accent)
        {
            var row=Panel(name,vit,C,0,y,236,33);
            Box("Track",row,C,0,-14,236,4,Steel);vitalBars[i]=Box("Fill",row,C,-118,-14,236,4,accent);vitalBars[i].rectTransform.pivot=new(0,.5f);
            if(icon.Length>0){var sprite=RustUITheme.Icon(icon);if(sprite){var pic=Box("Icon",row,C,-99,1,18,18,accent);pic.sprite=sprite;pic.preserveAspect=true;}}
            else {var tick=Text("Stamina",row,C,-99,1,18,18,15,TextAlignmentOptions.Center,true);tick.text="»";tick.color=accent;}
            Text("Caption",row,C,-14,1,141,25,13,TextAlignmentOptions.MidlineLeft,true).text=name;
            vitalText[i]=Text("Value",row,C,77,1,66,26,19,TextAlignmentOptions.MidlineRight,true);
        }
        internal void Vital(int i,float current,float max)
        {
            targetVital[i]=Mathf.Clamp01(max>0?current/max:0);
            float value=Mathf.Clamp(Mathf.Ceil(current),0,max);
            if(vitalNumbers[i].Changed(value))vitalText[i].SetText("{0}",value);
        }
        internal void Slot(int i,bool active,Texture image,string title,int quantity)
        {
            slotFills[i].color=active?new Color32(102,61,44,240):Graphite;On(slotState[i].gameObject,active);
            slotIcon[i].texture=image;slotIcon[i].enabled=image;Set(slotFallback[i],image?"":title);
            if(quantity>1){if(slotNumbers[i].Changed(quantity))slotQty[i].SetText("×{0}",quantity);}
            else {slotNumbers[i].Forget();Set(slotQty[i],"");}
        }
        internal void Held(string value)=>Set(beltName,value);
        internal void Skill(int i,string title,string info,bool ready,float countdown)
        {Set(skillTitle[i],title);Set(skillInfo[i],info);skillInfo[i].color=ready?Muted:Amber;dial[i].Set(ready,countdown);}
        internal void PromptLine(string value){On(prompt.gameObject,!string.IsNullOrEmpty(value));Set(promptText,value);}
        internal void Notify(string value){On(notification.gameObject,!string.IsNullOrEmpty(value));Set(noteText,value);}
        internal void Drive(bool occupied,float speedKmh,global::RustCarController car)
        {
            On(vehicle.gameObject,occupied);if(!occupied)return;
            float speedValue=Mathf.Abs(Mathf.Round(speedKmh));
            if(speedNumber.Changed(speedValue))speed.SetText("{0}",speedValue);
            bool detailed=car;On(gear.gameObject,detailed);On(rpm.gameObject,detailed);On(rpmTrack,detailed);
            On(gearCaption,detailed);On(rpmFill.gameObject,detailed);
            if(detailed){
                if(car.Gear<0){gearNumber.Forget();Set(gear,"R");}
                else if(gearNumber.Changed(car.Gear))gear.SetText("{0}",car.Gear);
                float rpmValue=Mathf.Round(car.Rpm);
                if(rpmNumber.Changed(rpmValue))rpm.SetText("{0}  ОБ/МИН",rpmValue);
                rpmFill.rectTransform.sizeDelta=new(180*Mathf.Clamp01(car.Rpm/6300f),5);
            }
            Set(lights,detailed&&car.HeadlightsOn?"ФАРЫ":"");lights.color=Ink;
            Set(brake,detailed&&car.HandbrakeOn?"РУЧНИК":"");brake.color=Rust;
        }
    }
}