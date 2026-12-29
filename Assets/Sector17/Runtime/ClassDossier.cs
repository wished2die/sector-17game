using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly string[] AbilityNames = {
            "Стирание присутствия", "Рывок вне поля зрения", "Ярость взгляда", "Фазовый шаг", "Полевой реаниматор"
        };
        static readonly string[] RoleDetails = {
            "Не дай ему тебя видеть! У тебя 30 секунд. Спрячься на две — он забудет. Покажешься снова — всё сначала.",
            "Жди… Все должны отвернуться. Даже свои! Только тогда рвись вперёд. До 5 метров. Сразу в укрытие!",
            "Он смотрит уже 3 секунды? Бей ЕГО! Вблизи удар вдвое сильнее. Ты на 50% быстрее. У тебя 8 секунд!",
            "Дверь заперта? Встань лицом к ней. Не дальше 1,5 м. Шагни насквозь! Тонкие стены тоже. За ними должно быть место.",
            "Упал свой? Спасай! Подойди на 1,8 м. У тебя 15 секунд после падения. Мёртвого врага тоже поднимешь. На 30 секунд он твой."
        };
        static readonly string[] RoleInstructions = {
            "Клавиша Z   /   200 энергии", "Клавиша Z", "Пассивно", "Клавиша Z", "Клавиша Z"
        };
        static readonly string[] RecoveryTimes = { "5 мин", "50 с", "1 мин", "10 мин", "7 мин" };

        // Keep the five original role descriptions and controls above, but replace
        // the paper entirely with a short, unscaled-time nightmare reveal.
        Texture2D nightmareEye;
        bool nightmareEyeLoadAttempted,nightmareRevealActive;
        double nightmarePresentedSeconds,nightmareLastPaintAt=-1;
        int nightmareLastPaintFrame=-1;
        int nightmareRevealSerial,nightmareContentRole=-1;
        NightmareRevealLayout.Eye[] nightmareEyes;
        GUIStyle nightmareTitleStyle,nightmareLabelStyle,nightmareClassStyle,nightmareAbilityStyle,nightmareDetailStyle,nightmareInstructionStyle,nightmareButtonStyle;
        static readonly GUIContent NightmareTitle=new GUIContent("Дары кошмаров");
        static readonly GUIContent NightmareLabel=new GUIContent("Ваш кошмар:");
        static readonly GUIContent NightmareSkip=new GUIContent("[Enter / Esc]   Пропустить");
        static readonly GUIContent NightmareContinue=new GUIContent("[Enter]   Продолжить");
        readonly GUIContent nightmareClassContent=new GUIContent(),nightmareAbilityContent=new GUIContent(),
            nightmareDetailContent=new GUIContent(),nightmareInstructionContent=new GUIContent();
        internal float NightmareElapsed=>nightmareRevealActive?(float)nightmarePresentedSeconds:0f;
        internal bool NightmareRevealActive=>nightmareRevealActive;
        internal bool NightmareEyeReady=>nightmareEye;
        internal string NightmareDisplayedClass=>nightmareClassContent.text;
        internal int NightmareVisibleEyeCount
        {
            get {
                if(nightmareEyes==null||!nightmareRevealActive)return 0;
                int count=0;float t=NightmareElapsed;
                foreach(var e in nightmareEyes)if(t>e.OpenAt)count++;
                return count;
            }
        }

        void BeginNightmareReveal()
        {
            nightmareRevealSerial++;
            int seed=unchecked((state==null?0:state.seed)*486187739 ^ nightmareRevealSerial*16777619);
            nightmareEyes=NightmareRevealLayout.Create(seed);
            nightmarePresentedSeconds=0;nightmareLastPaintAt=-1;nightmareLastPaintFrame=-1;nightmareRevealActive=true;nightmareContentRole=-1;
        }
        void EndNightmareReveal()
        {
            nightmareRevealActive=false;nightmareEyes=null;nightmareContentRole=-1;nightmareLastPaintAt=-1;nightmareLastPaintFrame=-1;
        }
        void AdvanceNightmarePresentation()
        {
            // Begin on the first *visible* repaint, not in world registration.
            // A slower PC or initial HDRP frame must never skip the intro, and
            // closing chat/overlays cannot jump directly through the reveal.
            if(Event.current.type!=EventType.Repaint||nightmareLastPaintFrame==Time.frameCount)return;
            double now=Time.unscaledTimeAsDouble;
            nightmarePresentedSeconds+=NightmareRevealLayout.PresentedDelta(nightmareLastPaintAt,now);
            nightmareLastPaintAt=now;nightmareLastPaintFrame=Time.frameCount;
        }
        static GUIStyle NightmareStyle(GUIStyle basis,int size,Color color,FontStyle weight,bool wrap=false)
        {
            var s=new GUIStyle(basis){fontSize=size,alignment=TextAnchor.MiddleCenter,fontStyle=weight,
                wordWrap=wrap,richText=false,clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0)};
            s.normal.textColor=color;s.hover.textColor=color;s.active.textColor=color;
            return s;
        }
        void PrepareNightmareStyle()
        {
            if(!nightmareEyeLoadAttempted){
                nightmareEyeLoadAttempted=true;nightmareEye=Resources.Load<Texture2D>("Sector17/NightmareEye");
                if(!nightmareEye)Debug.LogWarning("Sector17 nightmare eye reference sprite missing.");
            }
            if(nightmareTitleStyle!=null)return;
            var white=new Color32(239,231,226,255);
            nightmareTitleStyle=NightmareStyle(header,59,white,FontStyle.Bold);
            nightmareLabelStyle=NightmareStyle(header,30,new Color32(220,207,200,255),FontStyle.Normal);
            nightmareClassStyle=NightmareStyle(title,77,white,FontStyle.Bold);
            nightmareAbilityStyle=NightmareStyle(header,24,new Color32(216,150,106,255),FontStyle.Bold);
            nightmareDetailStyle=NightmareStyle(body,17,new Color32(207,195,189,255),FontStyle.Normal,true);
            nightmareInstructionStyle=NightmareStyle(text,15,new Color32(207,166,146,255),FontStyle.Normal);
            nightmareButtonStyle=NightmareStyle(button,16,new Color32(202,189,184,255),FontStyle.Normal);
            nightmareButtonStyle.normal.background=null;nightmareButtonStyle.hover.background=null;nightmareButtonStyle.active.background=null;
            nightmareButtonStyle.focused.background=null;nightmareButtonStyle.hover.textColor=white;nightmareButtonStyle.active.textColor=new Color32(239,156,111,255);
        }
        void PrepareNightmareRole()
        {
            int role=state==null?-1:state.role;
            if(role==nightmareContentRole)return;
            nightmareContentRole=role;
            if(!ValidRole(role)){nightmareClassContent.text="...";nightmareAbilityContent.text=nightmareDetailContent.text=nightmareInstructionContent.text="";return;}
            int i=role-AntiMemory;
            nightmareClassContent.text="SCP-"+RoleName(role);
            nightmareAbilityContent.text=AbilityNames[i];
            nightmareDetailContent.text=RoleDetails[i];
            nightmareInstructionContent.text=RoleInstructions[i]+"     /     "+RecoveryTimes[i];
        }
        static void NightmareText(Rect area,GUIContent content,GUIStyle style,float alpha)
        {
            if(alpha<=.001f)return;
            Color old=GUI.color;GUI.color=new Color(1,1,1,alpha);
            GUI.Label(area,content,style);
            GUI.color=old;
        }

        void DrawDossier()
        {
            if(!nightmareRevealActive)BeginNightmareReveal();
            PrepareNightmareStyle();PrepareNightmareRole();AdvanceNightmarePresentation();
            float t=NightmareElapsed,alpha=NightmareRevealLayout.RevealAlpha(t);
            var original=GUI.matrix;var tint=GUI.color;
            // Entire actual viewport, including bars on ultrawide/tall displays.
            float ox=-uiPadX/uiScale,oy=-uiPadY/uiScale,vw=Screen.width/uiScale,vh=Screen.height/uiScale;
            try{
                if(Event.current.type==EventType.Repaint){
                    Fill(new Rect(ox,oy,vw,vh),new Color32(6,4,5,255));
                    if(nightmareEye&&nightmareEyes!=null){
                        float ratio=(float)nightmareEye.height/nightmareEye.width;
                        foreach(var e in nightmareEyes){
                            float aperture=NightmareRevealLayout.Aperture(e,t);
                            if(aperture<=.001f)continue;
                            float x=ox+vw*e.X,y=oy+vh*e.Y,fullH=e.Width*ratio;
                            // True texture cropping exposes more of the eyelid aperture
                            // without stretching the slit pupil or distorting the art.
                            float visibleH=fullH*aperture;
                            GUI.matrix=original;
                            GUIUtility.RotateAroundPivot(e.Angle,new Vector2(x,y));
                            GUI.color=new Color(1,1,1,e.RestOpacity*NightmareRevealLayout.Ease((t-e.OpenAt)/.22f));
                            GUI.DrawTextureWithTexCoords(new Rect(x-e.Width*.5f,y-visibleH*.5f,e.Width,visibleH),
                                nightmareEye,new Rect(0,(1-aperture)*.5f,1,aperture),true);
                        }
                    }
                    GUI.matrix=original;
                    float titleY=Mathf.Lerp(292f,78f,NightmareRevealLayout.TitleLift(t));
                    NightmareText(new Rect(310,titleY,660,95),NightmareTitle,nightmareTitleStyle,NightmareRevealLayout.TitleAlpha(t));
                    if(alpha>.001f){
                        NightmareText(new Rect(410,256,460,51),NightmareLabel,nightmareLabelStyle,alpha);
                        NightmareText(new Rect(388,301,504,112),nightmareClassContent,nightmareClassStyle,alpha);
                        // Preserve the useful original ability briefing in a restrained,
                        // compact final-state text block, without any paper or dossier art.
                        NightmareText(new Rect(405,416,470,40),nightmareAbilityContent,nightmareAbilityStyle,alpha);
                        NightmareText(new Rect(405,466,470,96),nightmareDetailContent,nightmareDetailStyle,alpha);
                        NightmareText(new Rect(405,567,470,28),nightmareInstructionContent,nightmareInstructionStyle,alpha);
                    }
                }
                GUI.matrix=original;GUI.color=new Color(1,1,1,1);
                // The existing Enter/Esc route remains available immediately, and
                // the same click target is present in every IMGUI event/state.
                if(GUI.Button(new Rect(472,637,336,45),t>=NightmareRevealLayout.ClassAt?NightmareContinue:NightmareSkip,nightmareButtonStyle))
                    Open(null);
            }finally{GUI.matrix=original;GUI.color=tint;}
        }

    }
}
