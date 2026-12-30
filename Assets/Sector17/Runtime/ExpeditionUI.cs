using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly Color Ink = new Color32(231,231,225,255);
        static readonly Color Muted = new Color32(166,173,177,255);
        static readonly Color Signal = new Color32(242,119,94,255); // readable warning text
        static readonly Color RustAccent = new Color32(205,65,43,255);
        static readonly Color Moss = new Color(.49f,.87f,.688f);
        static readonly Color Dark = new Color32(22,24,26,232);
        static readonly Color Edge = new Color32(44,48,52,244);
        static readonly string[] Anatomy = { "Голова", "Грудь", "Руки", "Ноги" };
        GUIStyle text, centered, small, header, title, button, field, body, menuOption;
        Texture2D titleShade;
        Texture2D[] attributeIcons;
        Texture2D visorDial, talentCrest;
        Vector2 fileScroll, bodyScroll;
        float uiScale, uiPadX, uiPadY, scanUntil;
        int feedIndex;
        float nextFeed;
        Camera feedCamera;
        RenderTexture feedTexture;
        Panel settingsBack = Panel.Main;
        bool hudHidden;

        bool ToggleHudShortcut(bool focused,bool pressed)
        {
            if(!focused || !pressed || !started || (panel.HasValue && panel!=Panel.Pause))return false;
            hudHidden=!hudHidden;
            if(monitor)monitor.HudHidden=hudHidden;
            if(hudHidden&&focusPass!=null)focusPass.subject=null;
            if(rustHud)rustHud.Canvas.enabled=RustHudVisible();
            return true;
        }


        void Windows()
        {
            // Unattended checks drive panels explicitly. Live shortcuts can pause a scenario mid-frame.
            if(standaloneCheck)return;
            ToggleHudShortcut(Application.isFocused,Input.GetKeyDown(KeyCode.F1));
            if(metroRiding){
                if(Input.GetKeyDown(KeyCode.Escape)){
                    if(panel==Panel.Settings)SaveSettings();else Open(panel.HasValue?(Panel?)null:Panel.Pause);
                }else if(GameKeys.Down(KeyCode.N) && (panel==null||panel==Panel.Map))Open(panel==Panel.Map?(Panel?)null:Panel.Map);
                return;
            }
            if (!(panel==Panel.Settings && bindingMenu) && PollConsoleShortcut()) return;
            if (panel == Panel.Dossier)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                    Input.GetKeyDown(KeyCode.Escape)) Open(null);
                return;
            }
            if (HandleConsoleEscape(Input.GetKeyDown(KeyCode.Escape)) || panel == Panel.Console) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (panel == Panel.Lost) return;
                if (panel == Panel.Settings) SaveSettings();
                else Open(panel.HasValue ? (Panel?)null : Panel.Pause);
            }
            if (panel == Panel.Lost || panel == Panel.Pause || panel == Panel.Settings) return;
            Toggle(KeyCode.K, Panel.Tablet);
            if (GameKeys.Down(KeyCode.Tab)) ToggleInventory();
            Toggle(KeyCode.J, Panel.Talents);
            Toggle(KeyCode.M, Panel.Vitals);
            Toggle(KeyCode.L, Panel.Journal);
            Toggle(KeyCode.N, Panel.Map);
        }

        void Toggle(KeyCode key, Panel choice)
        {
            if (GameKeys.Down(key)) Open(panel == choice ? (Panel?)null : choice);
        }

        void Open(Panel? choice)
        {
            if(choice==Panel.Security && panel!=choice){feedIndex=0;nextFeed=0;}
            if(choice!=panel)lanOtherTextFocus=false;
            if(choice.HasValue && lanChatOpen)CloseLanEditor();
            if(choice!=panel&&(choice==Panel.Console||panel==Panel.Console))ResetConsoleCompletion();
            if (panel == Panel.Dossier && !choice.HasValue) ArrivalNotice();
            if(choice==Panel.Dossier&&panel!=choice)BeginNightmareReveal();
            if(panel==Panel.Dossier&&choice!=Panel.Dossier)EndNightmareReveal();
            if (choice.HasValue) { ResetSprintCamera(); ResetStrike(); ClearTreeMark(); HideWorkbenchPreview(); }
            bool wasInventory = panel == Panel.Inventory;
            if(choice!=Panel.Inventory){activeHouseCrate=null;dropKeyHeld=false;}
            if(panel==Panel.Intake && choice!=Panel.Intake) DropIntakePreview();
            if(panel!=choice){rustPanelChangedAt=Time.unscaledTime;HideRustSecondary();if(choice==Panel.Lost)RustFreezeLife();}
            panel = choice;
            if(metroSound!=null)metroSound.mute=choice.HasValue;
            if (monitor != null) monitor.PackFocus = choice == Panel.Inventory;
            if (choice == Panel.Inventory) { PrepPack(); if (viewArms != null) viewArms.gameObject.SetActive(false); }
            else if (wasInventory && viewArms != null) viewArms.gameObject.SetActive(started && !driving && !passengerRiding);
            // Legacy view arms and the new local skinned actor are different renderers.
            // Inventory pauses the Animator at its last grip pose, so hide that local
            // actor too. The disjoint preview and all remote/driver state keep their rigs.
            if(dWorld && dWorld.TryGetComponent<ExpeditionArmRetarget>(out var retarget))
                retarget.SetInventoryHidden(choice==Panel.Inventory);
            if (started && !choice.HasValue) RefreshHeldItem();
            if (choice == Panel.Map){factionBoard=false;labPlan=location==Location.Laboratory;}
            SyncSurveyWindow(choice);
            Time.timeScale = choice.HasValue && choice!=Panel.Lost && started && !LanActive ? 0 : 1;
            holding = null;
            interactionTime = 0;
            if (roomTone != null) roomTone.mute = choice.HasValue || !Indoor;
            SetCursor();
        }

        void SetCursor()
        {
            bool free = verifying || !started || Frozen || lanChatOpen;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void Styles()
        {
            if (text != null) return;
            var font = RustUITheme.LegacyFont ?? Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 18) ?? IndustrialArt.Font;
            var compact = RustUITheme.LegacyFont ?? Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Arial" }, 72) ?? font;
            var mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 15) ?? font;
            text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17, clipping = TextClipping.Clip };
            text.normal.textColor = Ink;
            centered = new GUIStyle(text) { alignment = TextAnchor.MiddleCenter };
            small = new GUIStyle(text) { font = mono, fontSize = 15 };
            small.normal.textColor = Muted;
            header = new GUIStyle(text) { font = compact, fontSize = 32, fontStyle = FontStyle.Bold };
            title = new GUIStyle(header) { fontSize = 86, richText = true };
            title.normal.textColor = Ink;
            body = new GUIStyle(text) { fontSize = 18, wordWrap = true, clipping = TextClipping.Overflow };
            button = new GUIStyle(text) { padding = new RectOffset(14, 14, 4, 4), alignment = TextAnchor.MiddleLeft };
            button.hover.textColor = Signal;
            button.active.textColor = Color.white;
            menuOption = new GUIStyle(button) { font = compact, fontSize = 23, padding = new RectOffset(22, 12, 4, 4) };
            field = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 18, padding = new RectOffset(8, 8, 5, 5) };
            RustApplyFieldStyle(field);
            const string symbols = "Sector17/Attributes/";
            attributeIcons = new[] {
                Resources.Load<Texture2D>(symbols + "Strength"),
                Resources.Load<Texture2D>(symbols + "Agility"),
                Resources.Load<Texture2D>(symbols + "Intellect")
            };
            visorDial = Resources.Load<Texture2D>(symbols + "VisorDial");
            talentCrest = Resources.Load<Texture2D>(symbols + "Crest");
            titleShade = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < titleShade.width; x++)
            {
                float fade = Mathf.SmoothStep(1, 0, (x - 10) / 113f);
                titleShade.SetPixel(x, 0, new Color(.014f,.026f,.027f, fade * .96f));
            }
            titleShade.Apply();
        }

        void UpdateUiScale()
        {
            uiScale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            uiPadX = (Screen.width - 1280 * uiScale) * .5f;
            uiPadY = (Screen.height - 720 * uiScale) * .5f;
        }

        void OnGUI()
        {
            if(storePhotoMode && (hudHidden || !storePhotoShowPrompt))return;
            if(!standaloneCheck && !LanTyping && !(panel==Panel.Settings && bindingMenu))RouteConsoleGuiEvent(Event.current, Application.isFocused, Time.frameCount);
            if(RustFrontConsumesGui()){HideRustSecondary();return;}
            Styles();
            GUISkin oldSkin=GUI.skin;
            GUI.skin=RustSkin();
            try{
            UpdateUiScale();
            GUI.matrix = Matrix4x4.TRS(new Vector3(uiPadX, uiPadY, 0), Quaternion.identity, new Vector3(uiScale, uiScale, 1));
            if(storePhotoMode)
            {
                if(Event.current.type==EventType.Repaint && target!=null)
                {
                    LoadVisor();
                    ReadoutStrip(640,490,$"[{GameKeys.Label(KeyCode.F)}]  ·  "+target.Label,Parchment);
                }
                return;
            }
            if(lanChatOpen && panel.HasValue){
                HideRustSecondary();
                // Keep the underlying panel state, but do not deliver keyboard/mouse events to it.
                Fill(new Rect(-uiPadX/uiScale,-uiPadY/uiScale,Screen.width/uiScale,Screen.height/uiScale),new Color(.02f,.04f,.04f,.56f));
                DrawLanChat();DrawFpsBadge();return;
            }
            if(DrawRustSecondary()){MenuChatShortcut();DrawFpsBadge();return;}
            if (!panel.HasValue)
            {
                if(!hudHidden)
                {
                    Hud();
                    DrawNoiseMaskOverlay();
                    DrawLanChat();
                    DrawFpsBadge();
                }
                else if(lanChatOpen)DrawLanChat(); // explicit text editor, not a passive HUD
                return;
            }
            switch (panel.Value)
            {
                case Panel.Console: DrawConsole(); break;
                case Panel.Main: TitleScreen(); break;
                case Panel.WorldSlots: DrawWorldSlots(); break;
                case Panel.WorldSlotArchive: DrawWorldSlotArchive(); break;
                case Panel.Intake: DrawIntake(); MenuChatShortcut(); DrawFpsBadge(); return;
                case Panel.Dossier: DrawDossier(); MenuChatShortcut(); DrawFpsBadge(); return;
                case Panel.Pause: PauseScreen(); break;
                case Panel.Tablet: TabletScreen(); break;
                case Panel.Archive: ArchiveScreen(); break;
                case Panel.Inventory: InventoryScreen(); break;
                case Panel.Talents: TalentScreen(); break;
                case Panel.Workbench: BenchScreen(); break;
                case Panel.RangedWorkbench: DrawRangedWorkbench(); break;
                case Panel.Settings: SettingsScreen(); break;
                case Panel.Lan: DrawLanPanel(); break;
                case Panel.Vitals: VitalsScreen(); break;
                case Panel.Lost: LostScreen(); break;
                case Panel.Security: SecurityScreen(); break;
                case Panel.Terminal: ResearchScreen(); break;
                case Panel.Journal: JournalScreen(); break;
                case Panel.Newspaper: NewspaperScreen(); break;
                case Panel.Keypad: KeypadScreen(); break;
                case Panel.Debrief: DebriefScreen(); break;
                case Panel.Map:
                    if(ExpandedScpActive){DrawExpandedScpPlan();break;}
                    if (!surveyLegacy && surveyUI) return;
                    MapScreen();
                    if (Button(860,82,242,40,"Карта разведки")) SwitchSurveyAtlas();
                    break;
                case Panel.Metro: MetroScheduleScreen(); break;
            }
            if (panel != Panel.Talents && panel != Panel.Inventory) Toast(670);
            MenuChatShortcut();DrawFpsBadge();
            }finally{GUI.skin=oldSkin;}
        }

        static void Fill(Rect area, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void DrawIcon(Texture2D icon, Vector2 center, float size, Color tint)
        {
            if (icon == null || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(new Rect(center.x - size / 2, center.y - size / 2, size, size), icon);
            GUI.color = old;
        }

        void Label(float x, float y, float w, float h, string content, GUIStyle style = null, Color? color = null)
        {
            Color old = GUI.contentColor;
            GUI.contentColor = color ?? Color.white;
            GUI.Label(new Rect(x, y, w, h), content, style ?? text);
            GUI.contentColor = old;
        }

        bool Button(float x, float y, float w, float h, string wording, bool selected = false)
        {
            var area = new Rect(x, y, w, h);
            bool hover = area.Contains(Event.current.mousePosition) && GUI.enabled;
            RustPanel(area, selected ? new Color32(104,40,30,247) : hover ? new Color32(45,48,50,245) : new Color32(29,31,34,241), selected || hover ? RustAccent : Edge, .12f);
            Fill(new Rect(x, y, selected || hover ? 4 : 2, h), selected || hover ? RustAccent : Muted * .38f);
            var clicked = GUI.Button(area, wording, button);
            RustButtonFeedback(area, hover, clicked);
            return clicked;
        }

        void Frame(string name, string locationLabel)
        {
            Fill(new Rect(-uiPadX / uiScale, -uiPadY / uiScale, Screen.width / uiScale, Screen.height / uiScale),
                new Color(.045f,.05f,.06f,Mathf.Lerp(.48f,.78f,Mathf.Clamp01((Time.unscaledTime-rustPanelChangedAt)*7f))));
            Color accent=RustAccent;
            RustPanel(new Rect(80,51,1120,619),new Color32(15,17,19,250),new Color32(60,63,66,255),.20f);
            RustPanel(new Rect(91,61,1098,597),Dark,Edge,.11f);
            RustPanel(new Rect(103,72,1074,62),new Color32(30,33,36,250),Edge,.16f);
            Fill(new Rect(104,72,4,62),accent);
            Fill(new Rect(111,143,1058,1),Edge);
            for(int i=0;i<11;i++)Fill(new Rect(890+i*10,120,7,3),i<3?accent:Muted*.40f);
            Fill(new Rect(112,640,1057,1),Edge);
            Fill(new Rect(112,639,66,3),accent);
            Label(114, 75, 772, 55, name, header);
            Label(890, 86, 260, 24, locationLabel, small);
        }

        void TitleScreen()
        {
            GUI.DrawTexture(new Rect(-uiPadX / uiScale, -uiPadY / uiScale, 847 + uiPadX / uiScale, Screen.height / uiScale), titleShade);
            Label(79, 131, 452, 34, "АРХИВ ЗОНЫ ОТЧУЖДЕНИЯ", small, new Color(1,.92f,.74f));
            Label(72, 165, 565, 122, "СЕКТОР <color=#FFAD46>17</color>", title);
            Fill(new Rect(81, 286, 400, 1), new Color(.84f, .73f, .55f, .38f));
            DrawPackPreview(new Rect(813,97,304,507),true);
            Fill(new Rect(838,604,254,36),new Color(.024f,.032f,.029f,.91f));
            Fill(new Rect(838,604,3,36),Signal);
            Label(853,609,234,26,"ЛКМ  ·  ПОВЕРНУТЬ ПЕРСОНАЖА",small,Parchment);
            if (MenuChoice(337, "Миры", true))
            {
                OpenWorldSlots();
                return;
            }
            if (MenuChoice(399, "Архив объектов"))
            {
                archiveFromTitle = true;
                archiveSelected = "";
                Open(Panel.Archive);
            }
            if (MenuChoice(452, "Настройки"))
            {
                settingsBack = Panel.Main;
                Open(Panel.Settings);
            }
            if (MenuChoice(505, "Сетевая игра и друзья"))OpenLanPanel(Panel.Main);
            if (MenuChoice(558, "Выйти")) Application.Quit();
            Label(81, 618, 450, 24, "SCP-939  /  DeathYou", small, Muted);
        }

        bool MenuChoice(float y, string caption, bool primary = false)
        {
            var area = new Rect(81, y, 397, primary ? 54 : 46);
            bool hover = area.Contains(Event.current.mousePosition);
            Fill(area, primary ? new Color(.87f,.52f,.18f,hover ? 1 : .90f) :
                hover ? new Color(.26f,.32f,.29f,.95f) : new Color(.046f,.071f,.066f,.52f));
            Fill(new Rect(area.x, area.y, 3, area.height), primary || hover ? Signal : Edge);
            var ink = primary ? new Color(.058f,.043f,.025f) : hover ? Signal : Ink;
            menuOption.normal.textColor = menuOption.hover.textColor = ink;
            return GUI.Button(area, caption, menuOption);
        }

        void PauseScreen()
        {
            Frame("Экспедиция приостановлена", "СЕКТОР 17");
            Label(120, 171, 960, 34, lanGuestWorld?"Мир сохраняет его владелец.":"Мир автоматически сохраняется каждую минуту.", body);
            if (Button(119, 226, 342, 46, "Продолжить", true)) Open(null);
            if (Button(119, 284, 342, 46, "Настройки"))
            {
                settingsBack = Panel.Pause;
                Open(Panel.Settings);
            }
            if (Button(119, 342, 342, 46, lanGuestWorld?"Выйти из сетевого мира":"Сохранить и выйти в меню")) BackToTitle();
        }

        void BackToTitle()=>BackToTitle(true);
        void BackToTitle(bool saveCheckpoint)
        {
            if(saveCheckpoint&&started&&!verifying&&!lanGuestWorld)WriteCurrentCheckpoint();
            RetireContinuousRooms();
            expandedWingKey=null;
            RetireSurveyMap();
            SuspendNoiseCapture();
            Reset939Habitat();
            if(lan!=null)EndLan("Мир закрыт");
            ResetMetroSession();
            ResetPassenger();
            ResetDriving();
            ResetNoclip();
            started = false;ClearLanChat();
            world?.Dispose();
            world = null;
            StreamWorldRetired();
            interior = null;
            previous.Clear();
            if (generated != null)
            {
                generated.gameObject.SetActive(false);
                Destroy(generated.gameObject);
            }
            controller.enabled = false;
            pawn.rotation = Quaternion.identity;
            roomTone.Stop();
            StopNightWind();
            monitor.Blink = monitor.Stress = 0;
            state = null;
            activeWorldSlot=pendingWorldSlot=0;
            activeWorldKey=null;
            titleWorldSlots=null;
            BuildTitle();
            Open(Panel.Main);
        }

        void SettingsScreen()
        {
            if(voiceSettings){VoiceSettingsScreen();return;}
            if(bindingMenu){KeybindingScreen();return;}
            if(worldDetailSettings){WorldDetailSettings();return;}
            Frame("Настройки", "ВИЗОР И УПРАВЛЕНИЕ");
            Label(122, 175, 300, 32, "Чувствительность мыши");
            sensitivity = GUI.HorizontalSlider(new Rect(426, 184, 487, 24), sensitivity, .45f, 5);
            Label(949, 178, 136, 25, sensitivity.ToString("0.00"), small);

            Label(122, 233, 300, 32, "Громкость");
            volume = GUI.HorizontalSlider(new Rect(426, 242, 487, 24), volume, 0, 1);
            AudioListener.volume = volume;
            Label(949, 236, 136, 25, Mathf.RoundToInt(volume * 100) + "%", small);

            Label(122,291,300,32,"Сглаживание краёв");
            if(Button(426,285,487,40,monitor.EdgeAA?"Вкл.  /  TAA":"Выкл.",monitor.EdgeAA))monitor.EdgeAA=!monitor.EdgeAA;

            Label(122,349,300,32,"Разрешение визора");
            int shown=monitor.Pixels<=0?Mathf.Clamp(Screen.width,300,MonitorEffect.MaxWidth):monitor.Pixels;
            int chosen=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(426,358,325,24),shown,300,MonitorEffect.MaxWidth));
            if(chosen!=shown)monitor.Pixels=chosen;
            Label(759,352,119,25,MonitorEffect.ResolvedWidth(Screen.width,monitor.Pixels)+" px",small);
            if(Button(878,344,87,37,"1280",monitor.Pixels==1280))monitor.Pixels=1280;
            if(Button(976,344,122,37,"Родное",monitor.Pixels==0))monitor.Pixels=0;
            Label(122, 413, 300, 32, "Трассировка лучей");
            if(monitor.CanTrace)
            {
                if(Button(426,405,487,44,monitor.UseRays?"DXR  /  Тени, отражения и свет":"Выкл.  /  Обычные тени",monitor.UseRays))
                    monitor.UseRays=!monitor.UseRays;
            }
            else Label(426,413,620,32,"HDRP без DXR: нужен DirectX 12 и видеокарта с трассировкой",small);
            DrawDisplayModeControls();
            if(Button(822,517,272,37,"Назначение клавиш")){bindingMenu=true;bindingCapture=-1;bindingMessage="";return;}
            if(Button(121,513,270,37,started?"Открыть по сети":"Сетевая игра")){OpenLanPanel(Panel.Settings);return;}
            DrawDiscordPresence();
            if(Button(121,622,270,34,"Микрофон и голосовой чат")){voiceSettings=true;return;}
            Label(426,622,160,32,"Эффект VHS");
            monitor.Vhs=GUI.HorizontalSlider(new Rect(590,630,323,24),monitor.Vhs,0,1);
            Label(949,622,136,25,Mathf.RoundToInt(monitor.Vhs*100)+"%",small);
            if(Button(825,567,271,48,"Дальность прорисовки"))worldDetailSettings=true;
            if (Button(120, 567, 212, 48, "Готово", true))
                SaveSettings();
        }

        void SaveSettings()
        {
            if(CloseVoiceSettings()||CloseKeybindingLayer())return;
            if(worldDetailSettings){worldDetailSettings=false;return;}
            PlayerPrefs.SetFloat("s17.sensitivity", sensitivity);
            PlayerPrefs.SetFloat("s17.volume", volume);
            PlayerPrefs.SetFloat("s17.vhs",monitor.Vhs);
            PlayerPrefs.SetInt("s17.cleanEdgeAA",monitor.EdgeAA?1:0);
            PlayerPrefs.SetInt("s17.cleanViewWidth",monitor.Pixels);
            if(monitor.CanTrace) PlayerPrefs.SetInt("s17.dxr",monitor.UseRays?1:0);
            RememberDisplayPreferences();
            PlayerPrefs.Save();
            Open(settingsBack);
        }

        void TabletScreen()
        {
            Frame("Полевой планшет", "КЛАСС " + RoleName(state.role));
            Label(119, 163, 495, 34, "Маршрут", header);
            Label(119, 207, 490, 56, Objective(), body);
            if (Button(119, 269, 245, 40, "Лаборатория", tracked == SiteKind.Laboratory)) Track(SiteKind.Laboratory);
            if (Button(374, 269, 245, 40, world.HasHiddenShops ? "Город 1" : "Магазин", tracked == SiteKind.Store)) Track(SiteKind.Store);
            if (Button(119, 320, 245, 40, "Химический цех", tracked == SiteKind.Factory)) Track(SiteKind.Factory);
            if (Button(374, 320, 245, 40, "Пост Сектора 17", tracked == SiteKind.None)) Track(SiteKind.None);
            Label(119, 386, 500, 48, "Сдано образцов " + state.secured + "   /   В рюкзаке " + state.pack[7], text, Moss);
            Label(119, 433, 498, 65, $"{GameKeys.Label(KeyCode.W)}/{GameKeys.Label(KeyCode.A)}/{GameKeys.Label(KeyCode.S)}/{GameKeys.Label(KeyCode.D)} · ходьба    {GameKeys.Label(KeyCode.F)}/{GameKeys.Label(KeyCode.G)} · взаимодействие и запись\n{GameKeys.Label(KeyCode.E)} · фонарь в руке    {GameKeys.Label(KeyCode.Tab)} · снаряжение    {GameKeys.Label(KeyCode.X)} · применить", body);
            if (Button(119,504,500,40,$"Карта Зоны [{GameKeys.Label(KeyCode.N)}]")) Open(Panel.Map);

            Label(669, 165, 490, 44, "Допуски", header);
            for (int i = 0; i < Interior.Departments.Length; i++)
            {
                string locked = state.clearance[i] ? "Открыт" : tapes.Contains(i) ? "Есть запись" : "Закрыт";
                Fill(new Rect(669, 218 + i * 47, 477, 33), Edge);
                Label(681, 222 + i * 47, 290, 28, Interior.Departments[i]);
                Label(1013, 224 + i * 47, 125, 22, locked, small, state.clearance[i] ? Moss : Signal);
            }
            if (OnResearchFloor && Button(669, 423, 477, 42, "Выход через зал 01   /   Показать план"))
                Open(Panel.Map);
            else if (Indoor && !OnResearchFloor && Button(669, 423, 477, 42, "Аварийный выход на предыдущий уровень"))
            {
                Leave();
                Open(null);
            }
            if (interior != null && interior.Feeds.Count > 0 && Button(669, 478, 477, 43, "Камеры наблюдения"))
                Open(Panel.Security);
            if (Button(119, 567, 240, 49, "Закрыть планшет")) Open(null);
            if (Button(374, 567, 245, 49, $"Полевой журнал [{GameKeys.Label(KeyCode.L)}]")) Open(Panel.Journal);
            if (Button(669, 567, 477, 49, "Архив объектов", true))
            {
                archiveFromTitle = false;
                archiveSelected = state.lastArchive;
                bodyScroll = Vector2.zero;
                Open(Panel.Archive);
            }
        }

        void RefreshSecurity()
        {
            if (!started || panel!=Panel.Security || interior == null || interior.Feeds.Count == 0 ||
                relayDown || blackout > 0 || Time.unscaledTime < nextFeed) return;
            nextFeed = Time.unscaledTime + .12f;
            if (feedCamera == null)
            {
                feedCamera = IndustrialArt.Group(transform, "Контрольная камера", Vector3.zero).gameObject.AddComponent<Camera>();
                feedCamera.enabled = false;
                feedCamera.nearClipPlane = .09f;
                feedCamera.farClipPlane = 32;
                feedCamera.fieldOfView = 65;
                feedCamera.clearFlags = CameraClearFlags.SolidColor;
                feedCamera.backgroundColor = new Color(.07f, .09f, .08f);
                feedTexture = new RenderTexture(384, 216, 16) { filterMode = FilterMode.Point, name = "CCTV" };
                SectorCapture.SetupWorldOptic(feedCamera,eye);
                feedCamera.targetTexture = feedTexture;
            }
            feedIndex = Mathf.Clamp(feedIndex, 0, interior.Feeds.Count - 1);
            Transform lens = interior.Feeds[feedIndex].Lens;
            if(!lens || !lens.gameObject.activeInHierarchy)return;
            feedCamera.transform.SetPositionAndRotation(lens.position, lens.rotation);
            SectorCapture.Render(feedCamera,feedTexture);
            // The local operator has just received this live frame. Text logs, static art,
            // unselected cameras and a powered-down display never report observations.
            if(feedTexture.IsCreated())
            {
                foreach(var mob in interior.Creatures)
                {
                    if(mob && mob.Code=="096" && mob.ShownShyFace(feedCamera))mob.ObserveShyViewer(this);
                    else if(mob && mob.Code=="173")mob.ObserveStatueFeed(feedCamera,lens);
                }
                Observe895Feed(feedCamera,lens);
            }
        }

        void SecurityScreen()
        {
            Frame("Камеры наблюдения", "CCTV / ЛОКАЛЬНАЯ СЕТЬ");
            if (interior != null)
            {
                for (int i = 0; i < interior.Feeds.Count; i++)
                {
                    if (Button(120, 167 + i * 57, 275, 46, interior.Feeds[i].Label, i == feedIndex))
                    {
                        feedIndex = i;
                        nextFeed = 0;
                    }
                }
            }
            var image = new Rect(421, 163, 728, 410);
            Fill(image, new Color(.07f,.09f,.082f));
            if (relayDown || blackout > 0) Label(663, 340, 250, 40, "НЕТ СИГНАЛА", centered, Signal);
            else if (feedTexture != null)
            {
                GUI.DrawTexture(image, feedTexture, ScaleMode.StretchToFill);
                Draw895Glitch(image);
                for (int y = 0; y < image.height; y += 6)
                    Fill(new Rect(image.x, image.y + y, image.width, 1), new Color(0, .14f, .1f, .24f));
                Label(436, 180, 161, 30, "КАНАЛ " + (feedIndex + 1).ToString("00"), small, Moss);
            }
            if (Button(120, 567, 275, 49, "Назад к планшету")) Open(Panel.Tablet);
        }

        void Track(SiteKind kind)
        {
            pinned = false;
            tracked = kind;
            landmark = world.Nearest(ExteriorPoint, kind);
        }

        void ArchiveScreen()
        {
            Frame("Архив объектов", catalog.entries.Length + " ДОСЬЕ");
            string before = archiveSearch;
            GUI.SetNextControlName("s17-archive-search");archiveSearch = GUI.TextField(new Rect(119, 163, 315, 33), archiveSearch, 45, field);
            if (archiveSearch != before) fileScroll = Vector2.zero;
            if (archiveSearch.Length == 0) Label(130, 168, 300, 22, "Поиск по номеру или названию", small);
            var results = new System.Collections.Generic.List<ArchiveEntry>();
            ArchiveEntry selected = null;
            foreach (var entry in catalog.entries)
            {
                if (entry.id == archiveSelected) selected = entry;
                if (archiveSearch.Length != 0 && !entry.id.Contains(archiveSearch) &&
                    entry.title.IndexOf(archiveSearch, System.StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                results.Add(entry);
            }
            fileScroll = GUI.BeginScrollView(new Rect(119, 207, 333, 329), fileScroll, new Rect(0, 0, 311, results.Count * 32));
            for (int i = 0; i < results.Count; i++)
            {
                ArchiveEntry entry = results[i];
                bool available = archiveFromTitle || known.Contains(entry.id);
                if (Button(0, i * 32, 306, 29, available ? "SCP-" + entry.id + " · " + entry.title : "SCP-" + entry.id + " · закрыто",
                    entry.id == archiveSelected))
                {
                    archiveSelected = entry.id;
                    selected = entry;
                    bodyScroll = Vector2.zero;
                }
            }
            GUI.EndScrollView();
            Fill(new Rect(474, 163, 674, 374), Edge);
            if (selected == null) Label(491, 183, 623, 50, "Выберите досье в списке.", body);
            else
            {
                bool open = archiveFromTitle || known.Contains(selected.id);
                Label(490, 174, 634, 43, "SCP-" + selected.id + (open ? " · " + selected.title : ""), header);
                string description = open ? selected.body : "Изучите объект или найдите его протокол во время вылазки.";
                float height = Mathf.Max(275, body.CalcHeight(new GUIContent(description), 617));
                bodyScroll = GUI.BeginScrollView(new Rect(491, 230, 641, 292), bodyScroll, new Rect(0, 0, 617, height));
                Label(0, 0, 615, height, description, body);
                GUI.EndScrollView();
            }
            if (Button(119, 567, 202, 49, "Назад")) Open(archiveFromTitle ? Panel.Main : Panel.Tablet);
            Label(474, 576, 669, 29, "Игровые протоколы и архивные материалы Lockdown", small);
        }

        void InventoryScreen() => FieldInventoryScreen();

        static string ItemDescription(int slot)
        {
            if(slot==Supplies.Mushroom)return "Собирается в лесу. Можно съесть или приготовить на горящем костре через "+GameKeys.Label(KeyCode.F)+".";
            if(slot==Supplies.CookedMushroom)return "Приготовлен на костре. Восстанавливает здоровье, силы и энергию.";
            if(slot==Supplies.Scp714)return "На поясе в активной руке удерживайте "+GameKeys.Label(KeyCode.E)+" непрерывно: прямой положительный урон — 1 HP; движение ×0,5 → ×0,25. КД 7 с.";
            if(RangedCatalog.TryGet(slot,out var weapon))return "ЛКМ · выстрел. R · зарядить.\n"+Supplies.Name[weapon.Ammo]+" · ёмкость "+weapon.Capacity+".";
            if(RangedCatalog.IsAmmo(slot))return "Резерв для совместимого предмета. Запас: до "+RangedCatalog.AmmoCapacity(slot)+".";
            switch (slot)
            {
                case 0: return "Восстанавливает здоровье и снимает все травмы.";
                case 1: return "Восполняет 52% заряда фонаря.";
                case 2: return "Лечит наиболее тяжёлую травму.";
                case 3: return "Снимает чуму и сердечную недостаточность.";
                case 4: return "Усиливает силу и ловкость. Третья доза за два часа вызывает передозировку.";
                case 5: return "Быстро восстанавливает выносливость.";
                case 6: return "Идёт на полевую сборку и питание установок.";
                case 7: return "Сдаётся у терминала поста или расходуется на установке SCP-212.";
                case 8: return "Редкий фазовый материал.";
                case 9: return "Обездвиживает находящихся рядом существ.";
                case 10: return "Скрывает исследователя на 20 секунд при наличии оптического допуска.";
                case Supplies.Stone: return $"Соберите камни на земле [{GameKeys.Label(KeyCode.F)}]. Два камня и две палки нужны для каменного топора.";
                case Supplies.Stick: return $"Подбирается с земли [{GameKeys.Label(KeyCode.F)}]. Вместе с камнями идёт на полевую сборку топора.";
                case Supplies.Hatchet: return "Рубите по красной зарубке на стволе [ЛКМ].";
                case Supplies.Workbench: return $"На поясе: ЛКМ или {GameKeys.Label(KeyCode.Q)} — поставить в Зоне, ПКМ — повернуть. {GameKeys.Label(KeyCode.F)} — работать.";
                case Supplies.Wood: return "Доски с поваленного дерева. Для костра нужна 1 древесина и 2 камня.";
                case Supplies.Flashlight: return $"Перетащите на хотбар и выберите слот. {GameKeys.Label(KeyCode.E)} включает свет. Батарея восполняет 52% заряда.";
                default: return "Усиливает удар в ближнем бою.";
            }
        }


        void BenchScreen()
        {
            string code = machine != null ? machine.Code : "";
            Frame(code=="tier1" ? "Верстак I уровня" : code.Length == 0 ? "Полевой верстак" : "Установка SCP-" + code, "СЕКТОР 17");
            if(code=="079"){Draw079Panel();}
            else if (code == "294")
            {
                for(int i=0;i<Drinks.Length;i++)
                {
                    if (Button(120, 173+i*58, 555, 45, Drinks[i])) Drink(i);
                }
                Label(707,241,419,109,"Стоимость порции — 2 детали. Между заказами требуется перезапуск подачи.",body);
                if(drinkReady>Time.time) Label(707,355,424,65,"Вернитесь в игру на "+Mathf.CeilToInt(drinkReady-Time.time)+" с",body,Signal);
            }
            else if(code=="914")
            {if(!Draw914Panel())Label(125,220,860,56,"Станция недоступна. Подойдите к пульту SCP-914.",body,Signal);}
            else if (code == "216")
            {
                LockerScreen();
            }
            else
            {
                Craft(173, "Бинт ×2", "scrap", 1, "bandage",2);
                Craft(229, "Батарея", "scrap", 2, "cell");
                ResearchRecipe(285,"Аптечка",0,2,2,6,"kit");
                ResearchRecipe(341,"Сыворотка",0,2,1,7,"serum");
                ResearchRecipe(397,"Адреналин",1,7,1,6,"adrenaline");
                ResearchRecipe(453,"Молекулярный клей",2,7,1,8,"glue");
                ResearchRecipe(509,"Мультитул",3,6,3,7,"multitool");
                Label(708, 219, 428, 28, $"Развернуть в Зоне [{GameKeys.Label(KeyCode.Q)}]", text, Moss);
                for (int i = 0; i < Interior.Departments.Length; i++)
                    if (Button(706, 252 + i * 44, 437, 39, "Камера · " + Interior.Departments[i], blueprint == i))
                        SelectBlueprint(i);
                if (Button(706, 437, 437, 39, "Полевой терминал", blueprint == -1)) SelectBlueprint(-1);
                Label(708, 479, 430, 48, creativeMode ? "Креатив · приборы устанавливаются без затрат." : "Камера — 4 детали и батарея. Терминал — 6 деталей и батарея.", body);
                if(Button(706,533,437,39,"Оружейные чертежи")){EnsurePackArt();rangedRecipesScroll=Vector2.zero;Open(Panel.RangedWorkbench);}
            }
            if(code != "216" && code!="914") Label(707, 175, 438, 32, "Детали " + state.pack[6] + "    Образцы " + state.pack[7] + "    Души " + state.pack[8]);
            if (Button(119, 567, 224, 49, "Закрыть")) Open(null);
        }

        void SelectBlueprint(int index)
        {
            blueprint = index;
            Notice($"Выберите ровное место и нажмите [{GameKeys.Label(KeyCode.Q)}]");
            Open(null);
        }

        void Craft(float y, string titleText, string cost, int amount, string reward, int count = 1)
        {
            string price = creativeMode ? "без затрат" : Supplies.Name[Supplies.Slot(cost)] + " ×" + amount;
            if (Button(120, y, 571, 44, titleText + "  /  " + price)) Fabricate(cost, amount, reward, count);
        }

        bool Fabricate(string cost, int amount, string reward, int count=1)
        {
            int source=Supplies.Slot(cost);
            if(source<0)return false;
            int released=!creativeMode && state.pack[source]==amount?1:0;
            if(PackAcceptable(Supplies.Slot(reward),released)<count){Notice("В рюкзаке нет места для результата.");return false;}
            if (!creativeMode && !Require(cost, amount)) return false;
            return Receive(reward,count)==count;
        }

        void VitalsScreen()
        {
            Frame("Состояние", RoleName(state.role).ToUpperInvariant());
            for (int i = 0; i < trauma.Length; i++)
            {
                float y = 174 + i * 81;
                Label(120, y, 380, 35, Anatomy[i]);
                Meter(120, y + 37, 520, 9, 1 - trauma[i], trauma[i] > .48f ? Signal : Moss);
            }
            for (int b = 0; b < BranchNames.Length; b++)
            {
                float x = 120 + 177 * b;
                var center = new Vector2(x + 20, 510);
                DrawIcon(visorDial, center, 42, BranchColor[b]);
                DrawIcon(attributeIcons[b], center, 29, Color.white);
                Label(x + 46, 495, 130, 30, BranchNames[b] + "  " + Stat(b).ToString("0"), text, BranchColor[b]);
            }
            Label(703, 182, 420, 40, "Симптомы", header);
            Label(705, 239, 417, 34, Infected ? "Чума · требуется сыворотка" : "Инфекция отсутствует", text, Infected ? Signal : Moss);
            Label(705, 281, 417, 34, cardiacAt >= 0 ? "Сердечная недостаточность" : "Пульс стабилен", text, cardiacAt >= 0 ? Signal : Moss);
            Label(705, 331, 417, 194, ActiveEffects()+InteractiveScpStatus(),body,Moss);
            if(!string.IsNullOrEmpty(state?.scpInteractive?.mask035)&&Button(705,535,415,36,"Снять SCP-035"))
                Remove035();
            VitalsInteractiveB();
            if (Button(119, 567, 224, 49, "Закрыть")) Open(null);
        }

        void LostScreen()
        {
            Frame("Связь с исследователем потеряна", "СЕКТОР 17");
            Label(120, 174, 960, 59, "Ищем безопасное место в текущем мире.", body);
            if (Button(120, 260, 376, 51, "Повторить поиск", true)) TryContinuousRespawn();
            if (Button(120, 323, 376, 45, "В главное меню")) BackToTitle();
        }

        readonly System.Collections.Generic.List<Creature> sightings = new System.Collections.Generic.List<Creature>();
        readonly Rect[] scanRects = new Rect[5];

        void ScanLabels()
        {
            sightings.Clear();
            foreach (var creature in Encounter.Creatures)
            {
                if (creature == null || (creature.Position - PlayerPosition).sqrMagnitude > ClockworkScanRange*ClockworkScanRange || !CanSee(creature.Eyes, .44f)) continue;
                sightings.Add(creature);
            }
            sightings.Sort((a,b) => (a.Position-PlayerPosition).sqrMagnitude.CompareTo((b.Position-PlayerPosition).sqrMagnitude));
            int drawn = 0;
            foreach (Creature creature in sightings)
            {
                if (drawn == scanRects.Length) break;
                Vector3 pixel = eye.WorldToScreenPoint(creature.Eyes);
                float x = (pixel.x - uiPadX) / uiScale;
                float y = (Screen.height - pixel.y - uiPadY) / uiScale;
                if (pixel.z <= 0 || x < 12 || x > 1268 || y < 18 || y > 690) continue;
                var specimen = creature.Profile;
                string caption = (specimen != null ? specimen.name : "SCP-" + creature.Code) +
                    "   " + Mathf.RoundToInt(Vector3.Distance(PlayerPosition,creature.Position)) + " м";
                if(creature.Code=="939")
                    caption="939 · слеп · слышит шум · имитирует речь · "+Mathf.RoundToInt(Vector3.Distance(PlayerPosition,creature.Position))+" м";
                float width = Mathf.Min(creature.Code=="939"?540:415, small.CalcSize(new GUIContent(caption)).x + 26);
                Color signal = specimen != null && specimen.passive ? Moss : Signal;
                var box = new Rect(Mathf.Clamp(x + 33, 25, 1255 - width), Mathf.Clamp(y - 70, 116, 503), width, 29);
                if (x > 1230 - width) box.x = x - width - 33;
                float minY = box.x < 370 ? (Infected || cardiacAt >= 0 ? 162 : 120) : 89;
                box.y = Mathf.Max(box.y, minY);
                for (int i = 0; i < drawn; i++)
                {
                    if (!box.Overlaps(scanRects[i])) continue;
                    box.y = scanRects[i].y - 33;
                    i = -1;
                }
                if (box.y < minY) continue;
                scanRects[drawn++] = box;
                Fill(box, Dark);
                Fill(new Rect(box.x,box.y,3,box.height),signal);
                Label(box.x+10,box.y+3,width-14,24,caption,small,signal);
            }
        }

        int cachedClockMinute = -1;
        string cachedClockText;

        string ClockLabel()
        {
            if(!LegacyDayCycle)return "СУМЕРКИ";
            // Keep an exact requested HH:MM from falling one minute short through float rounding.
            int total=Mathf.Clamp(Mathf.FloorToInt(clock / ShiftLength * 1440f+.0002f),0,1439);
            if(total!=cachedClockMinute){
                cachedClockText=(total/60).ToString("00") + ":" + (total%60).ToString("00");
                cachedClockMinute=total;
            }
            return cachedClockText;
        }

        static void Meter(float x, float y, float w, float h, float value, Color fill)
        {
            Fill(new Rect(x, y, w, h), Edge);
            Fill(new Rect(x, y, w * Mathf.Clamp01(value), h), fill);
        }

        void Toast(float y)
        {
            if (Time.unscaledTime > noticeUntil) return;
            Fill(new Rect(337, y, 606, 36), new Color(.054f,.075f,.062f,.94f));
            Label(346, y + 3, 588, 30, notice, centered, Signal);
        }
    }
}
