using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sector17
{
    internal sealed partial class SectorGame : MonoBehaviour
    {
        const float ShiftLength = 560;
        const int HoldLayer = 10;
        const int HazardLayer = 9;
        static readonly string[] RoleNames = { "055", "173", "096", "106", "049" };
        // Keep saved numeric class IDs stable across upgrades.
        static bool ValidRole(int id) => id >= AntiMemory && id <= Doctor;
        static string RoleName(int id) => RoleNames[id - AntiMemory];
        static int RandomRole() => UnityEngine.Random.Range(AntiMemory, Doctor + 1);
        readonly HashSet<string> collected = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<int> tapes = new HashSet<int>();
        readonly List<ReturnFrame> previous = new List<ReturnFrame>();
        readonly Dictionary<string, int> activations = new Dictionary<string, int>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Collider[] hazards = new Collider[16];
        readonly float[] trauma = new float[4];
        Catalog catalog;
        SpecimenLibrary bestiary;
        ExpeditionSave state;
        IndustrialArt art;
        ZoneWorld world;
        Interior interior, outdoors;
        Interior Encounter => interior ?? outdoors;
        Location location;
        Panel? panel = Panel.Main;
        Transform generated, pawn, viewArms;
        CharacterController controller;
        Camera eye;
        Light flash, sun, titleBeacon;
        Material sky;
        AudioSource sounds, roomTone;
        MonitorEffect monitor;
        Interaction target, holding, machine;
        float interactionTime, yaw, pitch, vertical, clock, stepClock, rollClock, dashClock, hitFlash;
        float noticeUntil, blinkClock, blinkLeft = 7, battery, health, energy, stamina;
        float infection, adrenaline, cardiacAt = -1, protection, boost, invisible, wardUntil, markUntil, meleeAt;
        float flashlightBuzz, blackout, parryAt, hazardAt, buildAt, landmarkAt, damageGrace;
        bool started, flashOn, crouched, relayDown, lastNight, archiveFromTitle;
        int verifyTerrainVersion=1;
        int verifyBridgeStyleVersion;
        int verifyUrbanStyleVersion;
        int verifyWorldLayoutVersion;
        int verifyShopVersion;
        Vector3 ward, surge;
        Vector3 landmark;
        SiteKind tracked = SiteKind.Laboratory;
        Creature marked;
        string notice = "", archiveSelected = "", archiveSearch = "";
        int lockerSlot;
        int blueprint = -2;
        float sensitivity = 2, volume = .85f;

        struct ReturnFrame
        {
            internal Interior Interior;
            internal Location Location;
            internal Vector3 Position;
            internal float Yaw;
        }

        internal Vector3 PlayerPosition => pawn.position;
        internal Vector3 EyePosition => eye.transform.position;
        internal bool Running { get; private set; }
        float nightVision, phaseDelay, drinkReady;
        internal string[] ArchiveRooms => catalog.rooms;
        internal string NoteName(int number) => catalog.notes[number];
        internal SpecimenProfile[] Profiles => bestiary.profiles;
        internal bool Scanning => scanUntil > Time.time;
        internal bool Hurt => health < MaxHealth;
        internal bool Hidden => invisible > 0;
        internal bool Infected => infection > 0;
        internal Creature Marked => markUntil > Time.time ? marked : null;
        bool Night => clock >= ShiftLength * .73f;
        bool Frozen => panel.HasValue;
        bool Indoor => location != Location.Zone;
        float MaxHealth => 80 + Stat(0) * 8 + state.operations * 10;
        float MaxStamina => (66 + Stat(1) * 9) * (cardiacAt >= 0 ? .34f : 1);
        float MaxEnergy => ((state.role == AntiMemory ? 170 : 30) + Stat(2) * 15) * (cardiacAt >= 0 ? .5f : 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (SceneManager.GetActiveScene().name != "Expedition") return;
            new GameObject("Sector 17").AddComponent<SectorGame>();
        }

        void Awake()
        {
            InitDiscordPresence();
            art = new IndustrialArt();
            var data = Resources.Load<TextAsset>("Sector17/Archive");
            catalog = data != null ? JsonUtility.FromJson<Catalog>(data.text) : new Catalog();
            bestiary = JsonUtility.FromJson<SpecimenLibrary>(Resources.Load<TextAsset>("Sector17/Specimens").text);
            foreach (var clip in Resources.LoadAll<AudioClip>("Sector17")) clips[clip.name] = clip;
            sensitivity = PlayerPrefs.GetFloat("s17.sensitivity", 2);
            volume = PlayerPrefs.GetFloat("s17.volume", .85f);
            LoadDisplayMode();
            AudioListener.volume = volume;
            BuildPawn();
            PrepareArmoury();
            PrepareEffects();
            BuildTitle();
            SetCursor();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-scp3008-shot") >= 0)
                StartCoroutine(CaptureStorePhotos());
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-landscape") >= 0)
                StartCoroutine(MeasureLandscape());
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-check") >= 0)
                StartCoroutine(VerifyPlayer());
        }

        void BuildPawn()
        {
            pawn = IndustrialArt.Group(transform, "Исследователь", Vector3.zero);
            controller = pawn.gameObject.AddComponent<CharacterController>();
            controller.height = 1.76f;
            controller.center = new Vector3(0, .88f, 0);
            controller.radius = .32f;
            controller.slopeLimit = 51;
            controller.stepOffset = .31f;
            controller.minMoveDistance = 0;
            controller.enabled = false;
            var cameraObject = IndustrialArt.Group(pawn, "Визор", new Vector3(0, 1.58f, 0)).gameObject;
            eye = cameraObject.AddComponent<Camera>();
            eye.fieldOfView = 72;
            eye.nearClipPlane = .035f;
            eye.farClipPlane = 92;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(.22f, .27f, .25f);
            eye.allowMSAA = false;
            eye.depthTextureMode |= DepthTextureMode.Depth;
            var drawRanges=eye.layerCullDistances;
            drawRanges[ZoneWorld.UnderstoryLayer]=48f;
            eye.layerCullDistances=drawRanges;
            eye.layerCullSpherical=true;
            sky = new Material(Resources.Load<Shader>("Sector17/Overcast"));
            cameraObject.AddComponent<Skybox>().material = sky;
            cameraObject.AddComponent<AudioListener>();
            monitor = cameraObject.AddComponent<MonitorEffect>();
            // Old grain/visor-width settings belonged to the pixelated style. Keep those
            // preferences untouched but begin the clean renderer at native resolution.
            int selected=PlayerPrefs.GetInt("s17.cleanViewWidth",MonitorEffect.StandardWidth);
            monitor.Pixels=selected<=0?MonitorEffect.StandardWidth:Mathf.Clamp(selected,300,MonitorEffect.MaxWidth);
            monitor.EdgeAA=PlayerPrefs.GetInt("s17.cleanEdgeAA",1)!=0;
            armSpace=IndustrialArt.Group(eye.transform,"Руки от первого лица",Vector3.zero);
            viewArms = IndustrialArt.Group(armSpace, "Правая рука", new Vector3(.35f,-.32f,.48f));
            art.CreateHand(viewArms,out heldSocket);
            // The held object shares the hands' isolated lighting layer and never creates a world collider.
            var fill=IndustrialArt.Group(eye.transform,"Отблеск визора",new Vector3(.03f,.06f,.19f)).gameObject.AddComponent<Light>();
            fill.type=LightType.Point; fill.range=1.35f; fill.intensity=.9f; fill.cullingMask=1<<11;
            fill.color=new Color(1f,.91f,.79f); fill.shadows=LightShadows.None;
            sounds = gameObject.AddComponent<AudioSource>();
            sounds.spatialBlend = 0;
            roomTone = gameObject.AddComponent<AudioSource>();
            roomTone.loop = true;
            roomTone.spatialBlend = 0;
            roomTone.volume = .18f;
            sun = IndustrialArt.Group(transform, "Небесный свет", Vector3.zero).gameObject.AddComponent<Light>();
            monitor.Sun=sun;
            sun.type = LightType.Directional;
            sun.color = new Color(.84f, .88f, .76f);
            sun.shadows = LightShadows.Hard;
            sun.transform.rotation = Quaternion.Euler(42, -39, 0);
            QualitySettings.pixelLightCount = 5;
            QualitySettings.shadowDistance=94;
            QualitySettings.shadowCascades=4;
            QualitySettings.shadowCascade4Split=new Vector3(.105f,.28f,.56f);
            sun.shadowResolution=UnityEngine.Rendering.LightShadowResolution.High;
            sun.shadowBias=.075f;
            sun.shadowNormalBias=.36f;
            Application.targetFrameRate = 60;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        void BuildTitle()
        {
            if(dWorld!=null) dWorld.SetActive(false);
            eye.clearFlags = CameraClearFlags.SolidColor;
            generated = IndustrialArt.Group(transform, "Фон меню", Vector3.zero);
            titleBeacon = art.TitleAirlock(generated);
            for (int j = 0; j < 11; j++)
            {
                float z = j * 5;
                art.Box(generated, "Пол", new Vector3(0, -.2f, z), new Vector3(10, .4f, 5), art.Concrete, true);
                for (int side = -1; side <= 1; side += 2)
                {
                    art.Box(generated, "Стеновая панель", new Vector3(side * 4.3f, 1.65f, z),
                        new Vector3(.33f, 3.64f, 5), art.Metal, true);
                    art.Facet(generated, "Ребро", new Vector3(side * 3.96f, 1.65f, z + 1.8f),
                        new Vector3(.46f, 3.75f, .46f), art.Beam);
                }
                art.Box(generated, "Потолок", new Vector3(0, 3.7f, z), new Vector3(8.7f,.23f,5), art.Beam, true);
                art.Box(generated, "Жёлтая дорожка", new Vector3(2.28f, .012f, z),
                    new Vector3(.19f,.025f,3.8f), art.Amber);
                if (j % 2 == 0) art.Lamp(generated, new Vector3(2.05f, 2.93f, z),
                    j % 4 == 0 ? new Color(1,.58f,.26f) : new Color(.36f,.59f,.53f), 12, 3);
            }
            art.Pipe(generated, new Vector3(2.9f, 3.32f, 0), new Vector3(2.9f, 3.32f, 54), .24f, art.Amber);
            art.Pipe(generated, new Vector3(3.43f, 3.24f, -2), new Vector3(3.43f, 3.24f, 48), .44f, art.Metal);
            art.Portal(generated, new Vector3(1.7f, 0, 16), art.Amber);
            art.Crate(generated, new Vector3(2.9f, 0, 9.5f));
            viewArms.gameObject.SetActive(false);
            monitor.Helmet = false;
            flashOn=false;
            if(flash!=null) flash.enabled=false;
            sun.enabled = false;
            eye.farClipPlane=92;
            RenderSettings.ambientLight = new Color(.22f, .23f, .23f);
            RenderSettings.fogColor = eye.backgroundColor = new Color(.066f, .083f, .082f);
            RenderSettings.fogDensity = .035f;
        }

        void Update()
        {
            UpdateDiscordPresence();
            TickLanNetwork();
            if(landscapeRun || (verifying&&captureWeaponPose)) return;
            bool lanBlocks=PollLanUiInput();
            TickLanVoice();
            if(panel==Panel.Lan&&!started)return;
            lanBlocks|=LanActive && Frozen;
            FpsFrame(!lanBlocks&&!bindingMenu&&GameKeys.Down(KeyCode.F3),Time.unscaledDeltaTime);
            if (!started)
            {
                float t = Time.unscaledTime;
                pawn.position = new Vector3(.37f + Mathf.Sin(t * .17f) * .11f, 0, 2.04f);
                eye.transform.localPosition = Vector3.up * (1.42f + Mathf.Sin(t * .41f) * .024f);
                eye.transform.localRotation = Quaternion.Euler(-3, -6 + Mathf.Sin(t * .167f) * .81f, -2.4f);
                titleBeacon.intensity = Mathf.Sin(t * 2.34f) > .973f ? .38f : 2.74f + .66f * Mathf.Sin(t * 2.12f);
                if (!lanBlocks && Input.GetKeyDown(KeyCode.Escape) && panel != Panel.Main)
                {
                    if (panel == Panel.Settings) SaveSettings();
                    else if(panel==Panel.Intake)CancelWorldIntake();
                    else if(panel==Panel.WorldSlotArchive)OpenWorldSlots();
                    else Open(Panel.Main);
                }
                return;
            }

            if(!lanBlocks)Windows();
            if (panel == Panel.Security) RefreshSecurity();
            RefreshDroppedItems();
            if (Frozen && (!LanActive || panel==Panel.Lost)) return;
            float dt = Mathf.Min(.05f, Time.deltaTime);
            StepEffects(dt);
            StepDeepMetroLifts(dt);
            StepFactionWorld(dt);
            if(panel==Panel.Lost)return;
            if(metroRiding){StepMetroRide(dt,!lanBlocks);UpdateAmbience();return;}
            if(!lanBlocks&&metroAt>=0)MetroPlatformTick();
            clock += dt;
            if (clock >= ShiftLength)
            {
                clock -= ShiftLength;
                state.shifts++;
                relayDown = false;
                if (location == Location.Store) Sound("store_open0");
                Notice("Наступило утро. Система перешла на дневной режим.");
            }
            if (Night && !lastNight)
            {
                relayDown = true;
                if (location == Location.Store) Sound("store_close0");
                Notice(state.shifts % 5 == 4 ? "Авария содержания · сеть обесточена" : "Ночная смена · сбой питания");
                Spatial("relay", PlayerPosition, .7f, 11);
                if (state.shifts % 5 == 4 && interior != null && (location == Location.Laboratory || location == Location.Factory))
                    interior.SpawnAt(PlayerPosition + Vector3.down * .02f, "280");
            }
            lastNight = Night;

            if(!lanBlocks){if(!passengerRiding)TickRole(dt);Movement(dt);}
            else Running=false;
            CrossResearchDoor(dt);
            Status(dt);
            if (panel == Panel.Lost) return;
            if (Indoor) interior.Tick(PlayerPosition, Night, !relayDown && blackout <= 0);
            else
            {
                world.TickLandFauna(PlayerPosition,dt); AmbientWildlifeTick(dt);
                outdoors.TickCreatures(Night);
                if (Time.time >= buildAt)
                {
                    world.LoadAround(PlayerPosition, false);
                    buildAt = Time.time + (noclipActive || driving || passengerRiding?.045f:.065f);
                }
                if (!pinned && tracked != SiteKind.None && Time.time >= landmarkAt)
                {
                    landmark = world.Nearest(PlayerPosition, tracked);
                    landmarkAt = Time.time + 1;
                }
            }
            if(!lanBlocks && !noclipActive && !driving && !passengerRiding && Time.frameCount!=driveLeaveFrame && Time.frameCount!=passengerLeaveFrame) InteractionInput(dt);
            UpdateAmbience();
            RefreshHeldItem();
        }

        void NewExpedition()
        {
            int seed=UnityEngine.Random.Range(1,int.MaxValue);
            if(pendingWorldSlot>0){CreateWorldInSlot(pendingWorldSlot,seed);return;}
            // The original unslotted verification fixtures still exercise legacy checkpoint IO.
            if(verifying){
                while(SaveDisk.Read(seed)!=null)seed=UnityEngine.Random.Range(1,int.MaxValue);
                Begin(seed,RandomRole(),true);
            }
            else OpenWorldSlots();
        }

        ExpeditionSave FreshWorldState(int seed,int role,ExpeditionSave carry=null)
        {
            int map=carry?.mapVersion??((!verifying || verifySketchWorld)?1:0);
            int terrain=carry?.terrainVersion??(map==0?0:verifying?verifyTerrainVersion:4);
            int shop=carry?.shopVersion??(terrain<2?0:verifying?verifyShopVersion:1);
            int bridge=carry?.bridgeStyleVersion??(terrain>=3?(verifying?verifyBridgeStyleVersion:1):0);
            int urban=carry?.urbanStyleVersion??(terrain>=3?(verifying?verifyUrbanStyleVersion:3):0);
            int layout=carry?.worldLayoutVersion??(terrain>=3?(verifying?verifyWorldLayoutVersion:3):0);
            return new ExpeditionSave{seed=seed,role=role,mapVersion=map,terrainVersion=terrain,shopVersion=shop,
                bridgeStyleVersion=bridge,urbanStyleVersion=urban,worldLayoutVersion=layout,factionWar=carry?.factionWar,skills=new bool[Skills.Length]};
        }

        bool Begin(int seed, int role, bool newWorld = false, bool respawn = false)
        {
            var previousAppearance=state;
            ExpeditionSave loaded=null;
            if(lanGuestWorld && lan!=null){
                activeWorldSlot=pendingWorldSlot=0;activeWorldKey=null;
                loaded=GuestWorldState(lan.World.Seed,LanFind(lan.Self).Origin);
            }
            else if(newWorld){activeWorldSlot=0;activeWorldKey=null;}
            else if(activeWorldSlot>0)
            {
                var slot=SaveDisk.ReadSlot(activeWorldSlot);
                if(slot.Key!=activeWorldKey || slot.State?.seed!=seed){Notice("Выбранное сохранение недоступно");return false;}
                loaded=slot.State;
            }
            else if(!verifying || role==-1)loaded=SaveDisk.Read(seed);
            airBulletSpent=false;
            AmbientWildlifeReset();
            ResetMetroSession();
            ResetPassenger();
            ResetDriving();
            ResetNoclip();
            creativeMode = false;
            openedBlock=null;
            Array.Clear(spent,0,spent.Length);
            if (generated != null)
            {
                generated.gameObject.SetActive(false);
                Destroy(generated.gameObject);
            }
            if (world != null) world.Dispose();
            if (interior != null) interior.Dispose();
            foreach (var frame in previous)
                if (frame.Interior != null) frame.Interior.Dispose();
            previous.Clear();
            interior = null;
            generated = IndustrialArt.Group(transform, "Экспедиция " + seed, Vector3.zero);
            weatherOverride=-1;
            bool reuseAppearance=!newWorld && respawn && previousAppearance!=null && previousAppearance.seed==seed;
            state=loaded??FreshWorldState(seed,role,reuseAppearance?previousAppearance:null);
            if(!lanGuestWorld && newWorld) { state.dFace=intakeFace; state.dSkin=intakeSkin; state.dHair=intakeHair; }
            else if(!lanGuestWorld && reuseAppearance)
            {
                state.dFace=previousAppearance.dFace;state.dSkin=previousAppearance.dSkin;state.dHair=previousAppearance.dHair;
            }
            DressPlayer();
            LoadSkills();
            bool assign = !ValidRole(state.role);
            if (assign)
            {
                state.role = ValidRole(role) ? role : RandomRole();
                state.roleCooldown = 0;
                if(!verifying)WriteCurrentCheckpoint();
            }
            state.encounters ??= new List<string>();
            state.notes ??= new List<int>();
            collected.Clear();
            foreach (string key in state.found) collected.Add(key);
            known.Clear();
            foreach (string id in state.known) known.Add(id);
            tapes.Clear();
            activations.Clear();
            Array.Clear(trauma, 0, trauma.Length);
            infection = adrenaline = protection = boost = invisible = blackout = 0;
            nightVision=phaseDelay=drinkReady=0;
            eraseLeft = rageLeft = 0;
            rageTarget = null;
            Running=false;
            wardUntil = markUntil = dashClock = rollClock = blinkClock = stepClock = 0;
            pendingPocket = false;
            scanUntil = hitFlash = hazardAt = parryAt = meleeAt = buildAt = 0;
            ClearTreeMark(); ResetStrike();
            blinkLeft = 7;
            marked = null;
            lockerSlot=0;
            SyncPackSlots();
            EnsurePackArt();
            blueprint = -2;
            machine = null;
            cardiacAt = state.doses.Count >= 3 && DateTime.UtcNow.Ticks - state.doses[state.doses.Count - 1] < TimeSpan.FromHours(2).Ticks
                ? Time.time : -1;
            health = MaxHealth;
            stamina = MaxStamina;
            energy = MaxEnergy;
            battery = 100;
            clock = 115;
            flashOn = false;
            tracked = SiteKind.Laboratory;
            pinned = false;
            landmarkAt = 0;
            location = Location.Zone;
            lastNight = relayDown = false;
            journalPage = 0;
            journalScroll = Vector2.zero;
            codeBuffer = "";
            world = new ZoneWorld(this, art, generated, seed,state.mapVersion>=1,state.terrainVersion,state.shopVersion,state.bridgeStyleVersion,state.urbanStyleVersion,state.worldLayoutVersion);
            outdoors = new Interior(this, art, generated, Location.Zone, "", seed);
            sky.SetVector("_SeedOffset", new Vector4((seed & 255) * .357f, ((seed >> 8) & 255) * .126f, 0, 0));
            if (state.devices == null) state.devices = new List<FieldDevice>();
            RestoreLocker();
            foreach (var device in state.devices) world.Register(device);
            BeginFactions();
            world.LoadAround(world.Base, true);
            world.InitializeVehicles(state);
            Physics.SyncTransforms();
            Teleport(world.Base, 0);
            landmark = world.Nearest(world.Base, tracked);
            started = true;
            Open(respawn ? (Panel?)null : Panel.Dossier);
            UpdateAmbience();
            if (!Frozen) ArrivalNotice();
            return true;
        }

        void ArrivalNotice()
        {
            Notice($"Идите к лаборатории  ·  [{GameKeys.Label(KeyCode.N)}] Карта    [{GameKeys.Label(KeyCode.L)}] Задание    [{GameKeys.Label(KeyCode.K)}] Планшет");
        }

        internal Interaction Attach(Transform parent, Vector3 pos, string label, ActionKind kind, string key,
            string code = "", string item = "", int variant = 0, Collider associated = null)
        {
            var itemTransform = IndustrialArt.Group(parent, label, pos);
            var node = itemTransform.gameObject;
            node.layer = HoldLayer;
            var trigger = node.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = associated == null ? .53f : .63f;
            var interaction = node.AddComponent<Interaction>();
            interaction.Label = label;
            interaction.Kind = kind;
            interaction.Key = key;
            interaction.Code = code;
            interaction.Variant = variant;
            interaction.Item = item;
            TrackLanGather(interaction);
            return interaction;
        }

        internal void Hazard(Transform parent, Vector3 position, float radius, float damage, bool avoidable)
        {
            var holder = IndustrialArt.Group(parent, "Опасный участок", position);
            holder.gameObject.layer = HazardLayer;
            var shape = holder.gameObject.AddComponent<SphereCollider>();
            shape.isTrigger = true;
            shape.radius = radius;
            var field = holder.gameObject.AddComponent<HazardArea>();
            field.Radius = radius;
            field.Damage = damage;
            field.CanCrouch = avoidable;
        }

        void MoveTo(Location destination, string key, int variant=0)
        {
            if(passengerRiding) ResetPassenger(true);
            // The lifts and service hatch lead beneath this parcel. Unrelated
            // anomalous spaces continue to use their separate simulation.
            Vector3? anchor=null;
            if(openedBlock&&((OnResearchFloor&&(destination==Location.Wing||destination==Location.Dungeon))||
                (location==Location.Wing&&destination==Location.Vault&&previous.Count>0&&previous[previous.Count-1].Interior?.AttachedLab==true))){
                float depth=destination==Location.Wing?12:destination==Location.Vault?23:38;
                anchor=openedBlock.transform.position+new Vector3(0,-depth,destination==Location.Vault?-12:-5);
            }
            previous.Add(new ReturnFrame { Interior = interior, Location = location, Position = PlayerPosition, Yaw = yaw });
            if (interior == null) { world.Show(false); outdoors.Show(false); }
            else if(!anchor.HasValue){
                if(OnResearchFloor){world.Show(false);outdoors.Show(false);}
                else interior.Show(false);
            }
            location = destination;
            interior = new Interior(this, art, generated, destination, key, WorldLayout.TextSeed(state.seed + "/" + key),variant,anchor);
            if(anchor.HasValue)RestoreSpatialDrops(interior);
            Physics.SyncTransforms();
            Teleport(interior.Entrance, interior.Facing);
            blackout = scanUntil = 0;
            phaseDelay=0;
            dashClock = rollClock = 0;
            Sound("relay", .64f);
            if (destination == Location.Store)
            {
                Discover("3008");
                Sound(Night ? "store_close0" : "store_open0",.64f);
            }
            else if (destination == Location.Wing) Notice($"B2 · изучайте существ, сохраняя дистанцию. Сканер [{GameKeys.Label(KeyCode.I)}]");
            else if (destination == Location.Vault) Notice("Ищите кассету за грузовым шлюзом. Код есть у техника.");
            else if (destination == Location.Laboratory || destination == Location.Factory)
                Notice($"Камеры слева, терминалы справа · [{GameKeys.Label(KeyCode.N)}] карта");
            else if(destination==Location.Dungeon) Notice("Отметки над проходами ведут по отсекам. Резерв в глубине, подъём у входа.");
            else if (destination == Location.Maze) Notice("Красные стрелки ведут к выходу");
            else if (destination == Location.Pocket) Notice("Карманное пространство · по стрелкам к зелёной арке");
        }

        void Leave()
        {
            if (previous.Count == 0 || interior == null) return;
            if(OnResearchFloor){Notice("Выход на улицу через транспортный зал на первом этаже");return;}
            int index = previous.Count - 1;
            var frame = previous[index];
            previous.RemoveAt(index);
            interior.Dispose();
            interior = frame.Interior;
            location = frame.Location;
            noticeUntil = 0;
            if(OnResearchFloor){world.Show(true);outdoors.Show(true);}
            else if (interior != null) interior.Show(true);
            else { world.Show(true); outdoors.Show(true); }
            Physics.SyncTransforms();
            Teleport(frame.Position + Vector3.up * .02f, frame.Yaw);
            blackout = scanUntil = dashClock = rollClock = 0;
            phaseDelay=0;
            Sound("relay", .53f);
        }

        void Teleport(Vector3 position, float rotation)
        {
            ClearEffects();
            ResetSprintCamera(); ResetFootMotion(); ResetDriving(); ResetPassenger();
            ResetNoclip();
            ClearTreeMark(); ResetStrike();
            controller.enabled = false;
            pawn.position = position;
            yaw = rotation;
            pitch = vertical = 0;
            pawn.rotation = Quaternion.Euler(0, yaw, 0);
            eye.transform.localRotation = Quaternion.identity;
            controller.enabled = true;
            damageGrace = Time.time + .38f;
            target = holding = null;
            RefreshDroppedItems(true);
        }

        int weatherOverride=-1;
        float ClearSky(float t,float daylight)
        {
            if(weatherOverride>=0)return weatherOverride*daylight;
            // Each expedition begins with a bright morning. A cloud front follows
            // around noon, then the light opens up again ahead of sunset.
            float drift=state==null ? 0 : .018f*Mathf.Sin(state.seed%241+state.shifts*2.39f);
            float morning=Mathf.SmoothStep(0,1,(t-.09f)/.10f);
            float front=Mathf.SmoothStep(0,1,(t-.37f-drift)/.07f);
            float evening=Mathf.SmoothStep(0,1,(t-.52f-drift)/.07f);
            return daylight*morning*(1-front+.84f*evening);
        }

        void UpdateAmbience()
        {
            if (eye == null) return;
            float time = clock / ShiftLength;
            float day = Mathf.SmoothStep(0,1,time/.19f) * (1 - Mathf.SmoothStep(0,1,(time-.62f)/.164f));
            float dusk = (1 - Mathf.SmoothStep(0,1,(time-.17f)/.15f)) + Mathf.SmoothStep(0,1,(time-.51f)/.15f);
            dusk *= day;
            float clear=ClearSky(time,day);
            Color fog = !FieldVisible ? (location == Location.Store && !Night && !relayDown
                ? new Color(.24f,.253f,.248f) : new Color(.086f,.10f,.125f)) :
                Color.Lerp(new Color(.113f,.146f,.192f),new Color(.535f,.582f,.594f),day);
            eye.clearFlags = FieldVisible ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (FieldVisible)
            {
                fog=Color.Lerp(fog,Color.Lerp(new Color(.603f,.755f,.826f),new Color(.83f,.69f,.54f),dusk*.62f),clear);
                sky.SetFloat("_Clear",clear);
                float altitude = 6 + Mathf.Sin(Mathf.Clamp01((time - .13f) / .60f) * Mathf.PI) * 40;
                float azimuth = Mathf.Lerp(36, -103, Mathf.Clamp01((time-.13f)/.60f));
                sun.transform.rotation = Quaternion.Euler(altitude, azimuth+180, 0);
                sun.color = Color.Lerp(Color.Lerp(new Color(.88f,.908f,.93f),new Color(1,.937f,.794f),clear),
                    new Color(1,.746f,.47f),dusk*.79f);
                sky.SetColor("_Haze", fog);
                sky.SetVector("_SunDir", -sun.transform.forward);
                sky.SetFloat("_Day", day);
                sky.SetFloat("_Afterglow", dusk);
            }
            eye.backgroundColor = fog;
            RenderSettings.fogColor = fog;
            if(FieldVisible && world!=null)
            {
                eye.farClipPlane=world.DrawDistance(noclipActive);
                float haze=Mathf.Lerp(3.85f,1.95f,clear);
                RenderSettings.fogDensity=Mathf.Lerp(world.TerrainVersion>=3?.0063f:.039f,haze/eye.farClipPlane,day);
            }
            else
            {
                eye.farClipPlane=92;
                RenderSettings.fogDensity=location==Location.Store?.057f:.048f;
            }
            RenderSettings.ambientLight = Indoor ? (relayDown || blackout > 0 || location == Location.Store && Night
                ? new Color(.072f,.082f,.112f) : location==Location.Laboratory || location==Location.Wing ? new Color(.115f,.144f,.177f) : new Color(.207f,.229f,.274f))
                : Color.Lerp(new Color(.143f,.171f,.229f),new Color(.49f,.549f,.612f),day);
            sun.enabled = FieldVisible;
            monitor.River=FieldVisible && world!=null && world.IsSketch;
            if(FieldVisible)
            {
                Vector4 light=eye.transform.position;
                light.w=flash!=null && flash.isActiveAndEnabled ? 1f:0f;
                Shader.SetGlobalVector("_FieldTorch",light);
                Shader.SetGlobalVector("_FieldBeam",eye.transform.forward);
            }
            if(!Indoor)RenderSettings.ambientLight=Color.Lerp(RenderSettings.ambientLight,new Color(.398f,.506f,.622f),clear);
            if (nightVision>0) RenderSettings.ambientLight = new Color(.37f,.73f,.52f);
            sun.intensity = .20f + day * (.83f+.31f*clear);
            sun.shadowStrength=.68f+.31f*clear;
            UpdateFlashlightPower();
            if(flash!=null && flash.enabled)
            {
                flash.transform.LookAt(eye.transform.position+eye.transform.forward*12f,eye.transform.up);
                flash.intensity = flashlightBuzz > 0 ? .95f : battery < 17 ? 2.35f + Mathf.Sin(Time.time * 17) :
                    Indoor ? 3.65f : Mathf.Lerp(4.3f,1.52f,day);
            }
            monitor.Helmet = true;
            viewArms.gameObject.SetActive(panel!=Panel.Inventory && !driving && !passengerRiding && !metroRiding);
            roomTone.mute = !Indoor || Frozen;
            string atmosphere = location == Location.Store ? "store_hum0" : "drip";
            if (Indoor && clips[atmosphere] != null && (!roomTone.isPlaying || roomTone.clip != clips[atmosphere]))
            {
                roomTone.clip = clips[atmosphere];
                roomTone.Play();
            }
            monitor.Blink = phaseDelay>0 ? .83f : blinkClock > 0 ? Mathf.Clamp01(blinkClock * 8) : 0;
            monitor.Stress = Mathf.Clamp01(hitFlash + (1 - health / MaxHealth) * .66f + (infection > 0 ? .17f : 0));
        }

        void OnDestroy()
        {
            ClearOnlineRoom();
            if(lan!=null)EndLan("Мир закрыт");
            discordPresence?.Dispose();
            DisposeEffects();
            DropIntakePreview();
            if(metroLoop!=null)Destroy(metroLoop);
            if(rangedTraceMaterial!=null)Destroy(rangedTraceMaterial);
            if(opticShade!=null)Destroy(opticShade);
            if(sleeveProfile!=null) Destroy(sleeveProfile);
            if(markMesh!=null) Destroy(markMesh);
            if(woodKnock!=null) Destroy(woodKnock);
            Time.timeScale = 1;
            DropPackArt();
            if (world != null) world.Dispose();
            if (art != null) art.Dispose();
            if (sky != null) Destroy(sky);
            if (mapImage != null) Destroy(mapImage);
            if (titleShade != null) Destroy(titleShade);
            if (talentDisc != null) Destroy(talentDisc);
            if (talentBackdrop != null) Destroy(talentBackdrop);
            if (feedTexture != null)
            {
                feedTexture.Release();
                Destroy(feedTexture);
            }
        }

        internal void Sound(string id, float level = .65f)
        {
            if (clips.TryGetValue(id, out var clip) && clip != null) sounds.PlayOneShot(clip, level);
        }

        internal void Spatial(string id, Vector3 position, float level, float range)
        {
            if (!clips.TryGetValue(id, out var clip) || clip == null) return;
            var emitter = new GameObject(id);
            emitter.transform.position = position;
            var source = emitter.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.2f;
            source.maxDistance = range;
            source.volume = level;
            source.Play();
            Destroy(emitter, clip.length + .15f);
        }

        internal void Notice(string text)
        {
            notice = text;
            noticeUntil = Time.unscaledTime + 4.7f;
        }

        internal void Discover(string id)
        {
            if (string.IsNullOrEmpty(id) || !known.Add(id)) return;
            state.lastArchive = id;
            AwardExperience(20);
            Notice("Досье открыто · SCP-" + id);
        }

        internal void LogSpecimen(SpecimenProfile profile)
        {
            if (state.encounters.Contains(profile.key)) return;
            state.encounters.Add(profile.key);
            if (known.Contains(profile.code)) AwardExperience(12);
            else Discover(profile.code);
            Notice("Наблюдение · " + profile.name);
        }

        void AwardExperience(int amount)
        {
            state.experience += amount + amount * Level(Perk.Study) / 10;
            state.points += state.experience / 100;
            state.experience %= 100;
        }

        internal void TreatWound()
        {
            if (cardiacAt >= 0) return;
            health = Mathf.Min(MaxHealth, health + 6);
            for (int i = 0; i < trauma.Length; i++) trauma[i] = Mathf.Max(0, trauma[i] - .14f);
        }

        internal bool CanSee(Vector3 point, float threshold)
        {
            if (blinkClock > .04f) return false;
            Vector3 offset = point - eye.transform.position;
            return Vector3.Dot(eye.transform.forward, offset.normalized) > threshold &&
                !Physics.Linecast(eye.transform.position, point, 1 << 8, QueryTriggerInteraction.Ignore);
        }

        internal bool LitByFlashlight(Vector3 point)
        {
            return flash!=null && flash.isActiveAndEnabled && Vector3.Distance(point, eye.transform.position) < 13 && CanSee(point, .895f);
        }

        internal bool Repel(Vector3 point) => wardUntil > Time.time && (point - ward).sqrMagnitude < 27;
    }
}
