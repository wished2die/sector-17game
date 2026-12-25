using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Texture2D visorFrame, visorFluid, visorRibbon, visorWing, compassRose;
        GUIStyle gaugeTitle, gaugeValue, visorText, visorHint, visorAlert;
        static readonly Color Parchment = new Color32(252,237,204,255);
        static readonly Color Critical = new Color32(255,123,80,255);
        static readonly Color Readout = new Color32(185,221,214,255);

        void LoadVisor()
        {
            if (gaugeTitle != null) return;
            const string path = "Sector17/Instruments/";
            visorFrame = Resources.Load<Texture2D>(path + "Harness");
            visorFluid = Resources.Load<Texture2D>(path + "Fluid");
            visorRibbon = Resources.Load<Texture2D>(path + "Ribbon");
            visorWing = Resources.Load<Texture2D>(path + "Wing");
            compassRose = Resources.Load<Texture2D>(path + "Compass");
            visorText = new GUIStyle(small) {
                fontSize = 14, alignment = TextAnchor.MiddleLeft, wordWrap = false, padding = new RectOffset()
            };
            visorText.normal.textColor = Color.white;
            visorHint = new GUIStyle(visorText) { fontSize = 13 };
            gaugeTitle = new GUIStyle(visorText) { fontSize = 12, fontStyle = FontStyle.Bold };
            gaugeValue = new GUIStyle(gaugeTitle) { alignment = TextAnchor.MiddleRight };
            visorAlert = new GUIStyle(centered) { fontSize = 16, padding = new RectOffset() };
            visorAlert.normal.textColor = Color.white;
        }

        // The metal frame has three transparent apertures, measured in its 340 x 112 design space.
        // Leave the left edge under the portrait so that the glass follows its curved silhouette.
        void Gauge(float x, float y, int row, float current, float maximum)
        {
            float end = 313 - row * 25;
            float w = end - 73;
            float level = Mathf.Clamp01(current / maximum);
            var glass = new Rect(x + 73, y + 21 + row * 27, w, 16);
            Fill(glass, new Color(.03f, .035f, .04f));
            if (level <= 0) return;

            // Crop the liquid rather than scaling its grain as the reading changes.
            float hidden = row == 1 ? 26 : 17;
            float filled = hidden + (w - hidden) * level;
            glass.width = filled;
            GUI.DrawTextureWithTexCoords(glass, visorFluid,
                new Rect(0, (2-row)/3f, filled / w, 1f/3f));
            if (level < .995f)
                Fill(new Rect(glass.xMax - 1,glass.y + 1,1,14),new Color(1,.93f,.74f,.74f));
        }

        void GaugeText(float x, float y, int row, string caption, float current, float maximum)
        {
            float top = y + 17 + row * 27;
            float w = 192 - row * 25;
            int cap = Mathf.CeilToInt(maximum);
            int value = Mathf.Clamp(Mathf.CeilToInt(current),0,cap);
            string reading = value + "/" + cap;
            Label(x + 112,top + 1,w,24,caption,gaugeTitle,Color.black);
            Label(x + 112,top + 1,w,24,reading,gaugeValue,Color.black);
            Label(x + 111,top,w,24,caption,gaugeTitle,Parchment);
            Label(x + 111,top,w,24,reading,gaugeValue,Color.white);
        }

        void VitalInstruments(float x,float y)
        {
            float hp = MaxHealth, endurance = MaxStamina, power = MaxEnergy;
            Gauge(x,y,0,health,hp);
            Gauge(x,y,1,stamina,endurance);
            Gauge(x,y,2,energy,power);
            GUI.DrawTexture(new Rect(x,y,340,112),visorFrame);
            GaugeText(x,y,0,"Здоровье",health,hp);
            GaugeText(x,y,1,"Выносливость",stamina,endurance);
            GaugeText(x,y,2,"Энергия",energy,power);
            if (Infected || cardiacAt >= 0)
            {
                string warning = cardiacAt >= 0 ? $"Сердечная недостаточность  [{GameKeys.Label(KeyCode.M)}]" : $"Чума  ·  требуется сыворотка  [{GameKeys.Label(KeyCode.M)}]";
                ReadoutStrip(x + 172,y + 111,warning,Critical);
            }
        }

        void ReadoutStrip(float centerX,float y,string message,Color color)
        {
            float w = Mathf.Max(248,visorAlert.CalcSize(new GUIContent(message)).x + 80);
            if(CompactHudEnabled)
            {
                w=Mathf.Min(w,1214);
                Fill(new Rect(centerX-w*.5f,y+4,w,30),new Color(.096f,.104f,.105f,.79f));
                Fill(new Rect(centerX-w*.5f,y+4,2,30),new Color(.80f,.27f,.16f,.92f));
            }
            else GUI.DrawTexture(new Rect(centerX - w/2,y,w,38),visorRibbon);
            Label(centerX - w/2,y,w,38,message,visorAlert,color);
        }

        void Navigation(float top)
        {
            if (!Indoor)
            {
                Vector3 point = NavigationPoint;
                Vector3 direction = point - PlayerPosition;
                direction.y = 0;
                float degrees = Mathf.DeltaAngle(yaw, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
                string arrow = Mathf.Abs(degrees) < 23 ? "▲" : degrees < 0 ? "◀" : "▶";
                string track = NavigationText;
                ReadoutStrip(640,top,arrow + "   " + track + "   " + Mathf.RoundToInt(direction.magnitude) + " м",Signal);
            }
            else if (relayDown || blackout > 0)
                ReadoutStrip(640,top,"СБОЙ ПИТАНИЯ",Signal);
            else if (location == Location.Vault && (interior.Alarm || interior.DoorSeconds > 0))
                ReadoutStrip(640,top,interior.Alarm ? "ТРЕВОГА" : "Шлюз открыт   " + Mathf.CeilToInt(interior.DoorSeconds) + " с",Signal);
        }

        // Preserve the safe right margin even with long Russian bindings.
        void FieldHint(float right,float y,string message)
        {
            var content=new GUIContent(message);
            int size=visorHint.fontSize;
            float width=visorHint.CalcSize(content).x+4;
            while(width>334 && visorHint.fontSize>10)
            {
                visorHint.fontSize--;
                width=visorHint.CalcSize(content).x+4;
            }
            width=Mathf.Max(280,width);
            Label(right-16-width,y,width,24,message,visorHint,Readout);
            visorHint.fontSize=size;
        }

        void FieldReadouts(float left, float right, float bottom)
        {
            string region = location == Location.Zone ? world.Biome(PlayerPosition) : location == Location.Store ? "SCP-3008 · магазин" :
                location == Location.Maze ? "SCP-167 · лабиринт" : location == Location.Pocket ? "SCP-106 · карман" :
                location == Location.Wing ? (ExpandedScpWorld?ExpandedScpZoneLabel():"B2 · Сектор содержания") : location == Location.Vault ? (ExpandedScpWorld?ExpandedScpZoneLabel():"B3 · Грузовой шлюз") :
                location == Location.Factory ? "Химический цех" : location == Location.Retail ? "Городской магазин" :
                location == Location.Dungeon ? (StorageDepotActive?"Склад и сервисные тоннели":"Подземные отсеки") : location==Location.Metro?"Метро · "+MetroTitle(metroAt):
                OnResearchFloor?"B1 · Этаж 0"+(interior.Storey(PlayerPosition)+1):"B1 · Подземный комплекс";
            if(CompactHudEnabled)
            {
                Fill(new Rect(left+12,bottom-81,282,57),new Color(.09f,.10f,.105f,.77f));
                Fill(new Rect(left+12,bottom-81,3,57),new Color(.80f,.27f,.16f));
                Label(left+24,bottom-73,48,30,Mathf.RoundToInt(Mathf.Repeat(yaw,360))+"°",gaugeTitle,Readout);
            }
            else
            {
                GUI.DrawTexture(new Rect(left,bottom-90,364,68),visorWing);
                DrawIcon(compassRose,new Vector2(left+47,bottom-56),52,Color.white);
            }
            Label(left+80,bottom-85,266,31,region,text,Parchment);
            Label(left+83,bottom-58,238,25,ClockLabel(),visorHint,Readout);

            if(CompactHudEnabled)
            {
                // Three live vitals occupy the lower edge; keep ammo and control notices clear of them.
                bottom-=146;
                if(driving || passengerRiding)return;
            }
            else GUI.DrawTextureWithTexCoords(new Rect(right-353,bottom-111,353,92),visorWing,new Rect(1,0,-1,1));
            float x=right-296;
            int carried=HeldSupply;
            if(!driving && !passengerRiding && carried==Supplies.Flashlight)
            {
            Color charge = battery < 15 ? Critical : flashOn ? Signal : Muted;
            Label(x,bottom-103,118,24,$"[{GameKeys.Label(KeyCode.E)}] Фонарь",visorText,charge);
            for (int i=0;i<10;i++)
            {
                float segment = Mathf.Clamp01(battery*.1f-i);
                float start = x+110+i*10;
                Fill(new Rect(start,bottom-94,8,7),new Color(.23f,.23f,.21f));
                if (segment>0) Fill(new Rect(start,bottom-94,8*segment,7),charge);
            }
            Label(x+220,bottom-103,60,24,Mathf.CeilToInt(battery)+"%",visorText,charge);
            }
            if(RangedHudActive(out var weapon))
            {
                Label(x,bottom-103,272,24,Supplies.Name[weapon.Item],visorText,Parchment);
                Label(x,bottom-78,272,24,RangedHudText(weapon),visorText,LoadedRanged(weapon.Item)>0?Signal:Critical);
                string trigger=weapon.Mode==RangedMode.Charge?"[ЛКМ] Натянуть":"[ЛКМ] Огонь";
                FieldHint(right,bottom-53,trigger+$"  [ПКМ] Прицел  [{GameKeys.Label(KeyCode.R)}] Зарядить");
            }
            else
            {
                if(!driving && !passengerRiding) Label(x,bottom-78,280,24,carried<0 ? "[ЛКМ] Удар кулаком" : (UsableInPack(carried) ? $"[{GameKeys.Label(KeyCode.X)}] " : "")+Supplies.Name[carried]+(CanStackOnGround(carried)?" ×"+state.pack[carried]:""),visorText,Parchment);
                FieldHint(right,bottom-53,$"[{GameKeys.Label(KeyCode.K)}] Планшет  [{GameKeys.Label(KeyCode.J)}] Навыки  [{GameKeys.Label(KeyCode.Tab)}] Рюкзак");
            }
        }

        void DrawSight(Color tint,float gap)
        {
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            var rect=eye.pixelRect;
            float x=rect.center.x,y=Screen.height-rect.center.y;
            float w=Mathf.Max(1,Mathf.Round(2*uiScale)),l=Mathf.Max(4,Mathf.Round(5*uiScale));
            float gx=Mathf.Round(gap*uiScale),left=Mathf.Round(x-w*.5f),top=Mathf.Round(y-w*.5f);
            float cx=left+w*.5f,cy=top+w*.5f;
            Fill(new Rect(left,top,w,w),tint);
            for(int i=-1;i<=1;i+=2){
                float shift=i*(gx+l*.5f)-l*.5f;
                Fill(new Rect(cx+shift,top,l,w),tint);
                Fill(new Rect(left,cy+shift,w,l),tint);
            }
            GUI.matrix=matrix;
        }

        void Hud()
        {
            if (Event.current.type != EventType.Repaint) return;
            LoadVisor();
            // The centre stays at (640,360). Pin the instruments to the real edges on wide and tall displays.
            float left = -uiPadX/uiScale, top = -uiPadY/uiScale;
            if(RangedHudActive(out var optic) && optic.Family==RangedFamily.Sniper && RangedAimBlend>.73f)DrawScope();
            DrawSelectedVitals(left,top,1280-left,720-top);
            Navigation(top+20);
            FieldReadouts(left,1280-left,720-top);
            if(!CompactHudEnabled)DrawGameplayHotbar(720-top);
            Draw714Hud(left,top);Draw1499Hud(left,top);
            if (creativeMode) ReadoutStrip(640,top+63,"КРЕАТИВ",Moss);
            if(driving){ReadoutStrip(640,top+(creativeMode?91:63),CompactHudEnabled?RustHudDriveLegend():DrivingReadout(),Signal);DrawFieldRadio();}
            if(passengerRiding) ReadoutStrip(640,top+(creativeMode?91:63),PassengerReadout(),Signal);
            if(metroRiding) ReadoutStrip(640,top+63,"МЕТРО · "+MetroTitle(metroDestination)+" · "+Mathf.Max(0,Mathf.CeilToInt(metroDuration-metroElapsed))+" с",Signal);
            if(noclipActive) ReadoutStrip(640,top+(creativeMode?91:63),$"NOCLIP · [{GameKeys.Label(KeyCode.Space)}] ВВЕРХ  [{GameKeys.Label(KeyCode.LeftControl)}] ВНИЗ  [{GameKeys.Label(KeyCode.LeftShift)}] УСКОРЕНИЕ",Signal);

            bool pickup=target&&target.Kind==ActionKind.DroppedItem;
            bool showTarget=target&&(!pickup||focusedDrop==target);
            if(!DrawRangedCrosshair())
            {
                Color reticle=showTarget?(pickup&&!pickupFits?new Color(1f,.63f,.28f):Signal):new Color(.72f,.81f,.71f,.68f);
                if(CompactHudEnabled && eye)RustHudAimPoint(reticle);else DrawSight(reticle,0);
            }
            string status = RoleStatus();
            Label(1009-left,top+5,270,24,status,visorText,Color.black);
            Label(1008-left,top+4,270,24,status,visorText,Signal);
            if (invisible > 0 || protection > 0 || nightVision > 0 || adrenaline>0 || Sleep966Fatigue>.02f)
                Label(1008-left,top+28,255,140,ActiveEffects(),small,Moss);
            if(CompactHudEnabled && rustHud && !showTarget)rustHud.PromptLine("");
            if (showTarget)
            {
                string verb=target.Kind==ActionKind.DroppedItem?$"[{GameKeys.Label(KeyCode.F)}]  ·  ":target.Hold>0?$"[{GameKeys.Label(KeyCode.F)}/{GameKeys.Label(KeyCode.G)}] удерживать  ·  ":$"[{GameKeys.Label(KeyCode.F)}]  ·  ";
                if(target.Kind==ActionKind.Stove && target.TryGetComponent<FieldStove>(out var hearth) &&
                    hearth.Device.campfire && !hearth.Device.lit)verb="";
                string message=pickup?(pickupFits?verb:"")+pickupPrompt:verb+target.Label;
                if(CompactHudEnabled && rustHud)rustHud.PromptLine(message);else ReadoutStrip(640,389,message,Parchment);
                if (holding != null) Meter(496,429,288,4,interactionTime/holding.Hold,Signal);
            }
            else if(!Indoor && !driving && !noclipActive && MeleeTrace(out var h) &&
                h.collider.TryGetComponent<WildlifeHitbox>(out var carcass) && carcass.Animal.Health<=0)
                ReadoutStrip(640,389,"[ЛКМ]  ·  Разделать   "+Mathf.Min(3,carcass.Cuts)+" / 3",Parchment);
            if (blinkLeft < 6.99f)
            {
                ReadoutStrip(640,456,$"МОРГАНИЕ   [{GameKeys.Label(KeyCode.B)}]",Parchment);
                Meter(548,495,184,4,blinkLeft/7f,Signal);
            }
            if(!CompactHudEnabled && Time.unscaledTime<=noticeUntil)ReadoutStrip(640,553,notice,Signal);
            if (scanUntil > Time.time && Encounter != null) ScanLabels();
        }
    }
}
