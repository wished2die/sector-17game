using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Sector17
{
    internal enum Location { Zone, Laboratory, Factory, Store, Maze, Pocket, Wing, Vault, Retail, Dungeon, Metro, Anomaly1499 }

    internal sealed partial class Interior
    {
        internal static readonly string[] Departments = { "Биозащита", "Оптика", "Фазовая физика", "Логистика" };
        static readonly string[][] Exhibits =
        {
            new[] { "049", "063", "077", "158", "195", "212", "343", "170" },
            new[] { "173", "090", "094", "159", "179", "183", "280", "141" },
            new[] { "096", "155", "167", "216", "233", "243", "259", "301" },
            new[] { "261", "294", "3008", "268", "117", "287", "288", "914" }
        };
        static readonly string[] Stripes = { "#AA4E40", "#4A9A94", "#816796", "#B29048" };
        static readonly string[] RoomType = { "Изолятор", "Диагностика", "Камера", "Архив" };
        internal static readonly string[] StoreType = { "Кассы", "Кухни", "Инструменты", "Гостиные", "Склад", "Кафе", "Спальни", "Свет" };
        static readonly Vector2Int[] GridDirections = { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
        static readonly Color Tube = new Color(.72f, .85f, .77f);
        readonly SectorGame game;
        readonly IndustrialArt art;
        readonly Location kind;
        readonly string key;
        readonly int interiorSeed;
        readonly Transform root;
        readonly Dictionary<Vector2Int, Transform> tiles = new Dictionary<Vector2Int, Transform>();
        readonly List<Vector2Int> discard = new List<Vector2Int>();
        readonly List<Light> lights = new List<Light>();
        readonly List<MeshRenderer> strips = new List<MeshRenderer>();
        readonly List<Door> doors = new List<Door>();
        readonly HashSet<Vector2Int> clearedRooms = new HashSet<Vector2Int>();
        internal readonly List<Creature> Creatures = new List<Creature>();
        internal readonly List<SecurityFeed> Feeds = new List<SecurityFeed>();
        bool lightsOn = true;
        const int Tile = WorldLayout.StoreTileSize;
        const int Rows = 8;
        const int Bay = 7;

        internal Transform Structure=>root;
        internal bool AttachedLab {get;}
        internal Interior(SectorGame game, IndustrialArt art, Transform parent, Location kind, string key, int seed, int variant=0,Vector3? anchor=null)
        {
            this.game = game;
            this.art = art;
            this.kind = kind;
            this.key = key;
            interiorSeed = seed;
            if (kind == Location.Zone)
            {
                root = IndustrialArt.Group(parent, "Существа Зоны", Vector3.zero);
                return;
            }
            AttachedLab=anchor.HasValue&&kind==Location.Laboratory;
            root = IndustrialArt.Group(parent, kind.ToString(), anchor??new Vector3(0, -115, 0));
            if (kind == Location.Laboratory || kind == Location.Factory) BuildLab();
            else if (kind == Location.Vault) BuildVault();
            else if (kind == Location.Wing){ BuildContainmentHub(); Stream(Entrance,true); }
            else if (kind == Location.Retail) BuildRetailInterior();
            else if (kind == Location.Dungeon){if(IsStorageDepotTunnels)BuildStorageDepotTunnels();else BuildDungeon(variant);}
            else if (kind == Location.Metro) BuildMetroStation(variant);
            else if (kind == Location.Anomaly1499) Build1499Dimension();
            else Stream(Entrance, true);
        }

        Vector2Int ArrivalCell
        {
            get
            {
                if(kind!=Location.Maze && kind!=Location.Pocket) return Vector2Int.zero;
                uint h=WorldLayout.Hash(interiorSeed,0,0,718);
                return new Vector2Int((kind==Location.Maze?4:2)*((h&1)==0?1:-1), (2+(int)((h>>2)%2))*((h&2)==0?1:-1));
            }
        }

        internal Vector3 Entrance => root.position + (kind == Location.Metro ? new Vector3(0,.14f,-6f) : kind == Location.Dungeon ? new Vector3(0,.13f,-1.15f) :
            kind == Location.Laboratory ? new Vector3(0,.13f,-14.8f) : kind == Location.Factory ? new Vector3(0,.13f,-.8f) : new Vector3(ArrivalCell.x*Tile,.13f,ArrivalCell.y*Tile));

        internal float Facing
        {
            get
            {
                if(kind==Location.Store) return 90;
                if(kind!=Location.Pocket && kind!=Location.Maze) return 0;
                Vector2Int origin=ArrivalCell;
                WorldLayout.ParentStep(interiorSeed,origin.x,origin.y,out int x,out int z);
                return Mathf.Atan2(x,z)*Mathf.Rad2Deg;
            }
        }

        internal Vector3 NextExitStep(Vector3 player)
        {
            Vector2Int cell=TileAt(player-root.position);
            WorldLayout.ParentStep(interiorSeed,cell.x,cell.y,out int x,out int z);
            return root.position+new Vector3((cell.x+x)*Tile,.13f,(cell.y+z)*Tile);
        }

        internal void Dispose()
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }

        internal void Show(bool value) { root.gameObject.SetActive(value); }

        internal void Tick(Vector3 position, bool night, bool hasPower)
        {
            if(kind==Location.Wing)ShadowCellPower(hasPower);
            if(kind==Location.Wing||kind==Location.Vault) UpdateContainmentState(position);
            if (kind == Location.Vault) UpdateVault(position);
            else if (kind != Location.Laboratory && kind != Location.Factory && kind != Location.Retail && kind != Location.Dungeon && kind != Location.Metro && kind != Location.Anomaly1499) Stream(position, false);
            bool illuminated = hasPower && (kind != Location.Store || !night);
            if (illuminated != lightsOn)
            {
                lightsOn = illuminated;
                foreach (var light in lights)
                    if (light != null) light.enabled = illuminated;
                foreach (var strip in strips)
                    if (strip != null) strip.sharedMaterial = illuminated ? art.White : art.Beam;
            }

            foreach (var door in doors)
                door.Tick(Time.deltaTime);
            UpdateInteractiveScpPower(hasPower);
            TickCreatures(night);
        }

        internal void TickCreatures(bool night)
        {
            for (int i = Creatures.Count - 1; i >= 0; i--)
            {
                var creature = Creatures[i];
                if (creature == null) Creatures.RemoveAt(i);
                else creature.Tick(game, this, night, Time.deltaTime);
            }
        }

        void TubeLight(Transform holder, Vector3 position, Color color, float range)
        {
            art.Box(holder, "Плафон", position + Vector3.up * .08f, new Vector3(1.42f, .12f, .29f), art.Beam);
            var tube = art.Box(holder, "Рассеиватель", position, new Vector3(1.12f, .07f, .18f), lightsOn ? art.White : art.Beam);
            strips.Add(tube.GetComponent<MeshRenderer>());
            art.LightCage(holder,position);
            var light = art.Lamp(holder, position - Vector3.up * .26f, color, range, kind==Location.Laboratory?1.52f:kind==Location.Wing?1.65f:2.4f);
            light.enabled = lightsOn;
            lights.Add(light);
            PropAudioBinder.Bind(light.transform,RustPropAudioKind.Fluorescent,false,light);
        }

        void BuildLab()
        {
            var random = new Random(interiorSeed);
            bool factory = kind == Location.Factory;
            Material floor = art.Paint(factory ? "#514741" : "#50565A", .43f, 0, Stock.Masonry);
            float length = Rows * Bay;
            if(AttachedLab)BuildResearchFloors(floor);
            else
            {
                art.Box(root, "Пол коридора", new Vector3(0, -.17f, length * .5f - 1), new Vector3(4.5f, .34f, length + 4), floor, true);
                art.Box(root, "Потолок коридора", new Vector3(0, 3.18f, length * .5f - 1), new Vector3(4.5f, .26f, length + 4), art.Concrete, true);
                float back=factory?-2.95f:-18f;
                if(factory)art.Box(root, "Шлюзовая стена", new Vector3(0,1.57f,back), new Vector3(4.7f,3.3f,.3f), art.Metal,true);
                else BuildTransferHall();
                art.Portal(root, new Vector3(0,.05f,back+.3f), art.Green);
                var escape = game.Attach(root, new Vector3(0,1.05f,back+.42f), "Подняться в Зону", ActionKind.Exit, key);
                escape.Hold = .75f;
            }
            if(!AttachedLab)
            {
                art.Pipe(root, new Vector3(-1.64f, 2.81f, -2.92f), new Vector3(-1.64f, 2.81f, length), .29f, art.Amber);
                art.Pipe(root, new Vector3(1.67f, 2.78f, -2.92f), new Vector3(1.67f, 2.78f, length), .22f, art.Metal);
            }
            TubeLight(root, new Vector3(0, 2.85f, -1.7f), factory ? new Color(1,.46f,.19f) : Tube, 8);
            var panel = IndustrialArt.Group(root, "Пульт питания", new Vector3(1.84f, 0, .6f));
            panel.localRotation = Quaternion.Euler(0, 64, 0);
            art.Box(panel, "Блок реле", new Vector3(0, 1.13f, 0), new Vector3(.76f, 1.46f, .38f), art.Metal, true);
            art.Box(panel, "Щиток", new Vector3(0, 1.33f, -.21f), new Vector3(.58f, .68f, .085f), art.Beam);
            art.WarningBand(panel, new Vector3(0, .7f, -.208f), .55f, 4);
            for (int i = -1; i < 2; i++)
                art.Box(panel, "Плавкая вставка", new Vector3(i * .15f, 1.34f, -.27f), new Vector3(.067f,.28f,.082f), i == 0 ? art.Red : art.Amber);
            IndustrialArt.Sign(panel, "СЕТЬ", new Vector3(0, 1.77f, -.206f), .049f, Color.white);
            game.Attach(panel, new Vector3(0, 1.25f, -.29f), "Перезапустить питание", ActionKind.Relay, key).Hold = 2;

            if (factory)
            {
                var oxide=art.Paint("#803C29",.78f);
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*1.35f;
                    art.Pipe(root,new Vector3(x,2.77f,-2.8f),new Vector3(x,2.77f,length),.31f,oxide);
                    for(int i=0;i<Rows;i++)
                    {
                        float z=Bay*i+1.6f;
                        var elbow=new Vector3(x,2.77f,z);
                        art.Pipe(root,elbow-Vector3.forward*.09f,elbow+Vector3.forward*.09f,.396f,art.Beam);
                        var column=new Vector3(s*1.911f,2.77f,z);
                        art.Pipe(root,elbow,column,.17f,oxide);
                        art.Pipe(root,column,new Vector3(column.x,.14f,z),.195f,oxide);
                        for(int j=0;j<3;j++)
                            art.Facet(root,"Хомут",column-Vector3.up*(.57f+.92f*j),new Vector3(.247f,.089f,.247f),art.Amber);
                        if(i%2==0) art.Wheel(root,new Vector3(s*1.87f,1.27f,z-.128f),.168f,art.Amber);
                        art.Chain(root,elbow-Vector3.up*.116f,s<0?.91f:.42f);
                    }
                }
                art.Facet(root, "Адсорбер", new Vector3(1.55f, 1.05f, -1.6f), new Vector3(.81f, 2.1f, .81f), art.Amber);
                game.Attach(root, new Vector3(1.42f, 1.13f, -1.2f), "Архив химического цеха", ActionKind.Exhibit, key + "/176", "176");
            }

            int[] departments = { 0, 1, 2, 3 };
            WorldLayout.Shuffle(departments, random);
            for (int section = 0; section < departments.Length; section++)
            {
                int department = departments[section];
                string[] exhibits = (string[])Exhibits[department].Clone();
                WorldLayout.Shuffle(exhibits, random);
                Material trim = art.Paint(Stripes[department]);
                for (int row = 0; row < 2; row++)
                {
                    int number = section * 2 + row;
                    var level=AttachedLab?decks[section]:root;
                    float z=((AttachedLab?row:number)+.5f)*Bay;
                    art.Arch(level, new Vector3(0, 0, z - 2.52f), 1.99f, 2.93f, art.Beam);
                    art.ServiceBay(level,z,number,trim);
                    TubeLight(level, new Vector3(0, 2.9f, z), factory ? new Color(1,.51f,.22f) : Tube, 7.6f);
                    art.Cable(level, new Vector3(-1.22f, 2.98f, z - 2.52f), new Vector3(-1.22f, 2.98f, z + 4.48f),
                        number % 2 == 0 ? .54f : .23f, .044f, art.Rubber);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        art.Box(level, "Жёлоб", new Vector3(side * 1.54f, .005f, z), new Vector3(.23f, .012f, 6.96f), art.Rubber);
                        art.Drain(level,new Vector3(side*1.54f,.013f,z));
                        art.Box(level, "Путевая полоса", new Vector3(side * 1.28f, .015f, z), new Vector3(.068f, .017f, 6.92f), trim);
                        art.Box(level, "Сигнал секции", new Vector3(side * 1.99f, 1.94f, z - 2.68f), new Vector3(.091f, .51f, .068f), row == 0 ? art.White : art.Red);
                    }
                    art.Box(level, "Полоса секции", new Vector3(0, .006f, z - 2.2f), new Vector3(3.9f, .016f, .17f), trim);
                    art.Box(level, "Код отдела", new Vector3(0, 2.62f, z - 2.53f), new Vector3(2.46f, .37f, .17f), trim);
                    IndustrialArt.Sign(level, Departments[department].ToUpperInvariant(), new Vector3(0, 2.62f, z - 2.625f),
                        .057f, new Color(.94f, .96f, .89f));
                    for (int side = 0; side < 2; side++)
                    {
                        int direction = side == 0 ? -1 : 1;
                        int index = (row * 2 + side) * 2;
                        BuildRoom(level,direction, z, number, department, trim, floor, exhibits[index], exhibits[index + 1], random,
                            gated: row == 1 && side == 1, recording: row == 0 && side == 0, station: row == 0 && side == 1);
                    }
                }
            }
            BuildAnnex(length, floor, random, factory);
        }

        void BuildAnnex(float start, Material floor, Random random, bool factory)
        {
            var annex = IndustrialArt.Group(AttachedLab?decks[3]:root, "Хранилище протоколов",
                new Vector3(0,0,AttachedLab?-5.2f:start+5.2f));
            if(AttachedLab)annex.localRotation=Quaternion.Euler(0,180,0);
            art.Box(annex, "Пол хранилища", new Vector3(0, -.16f, 0), new Vector3(13.45f, .33f, 10.36f), floor, true);
            art.Box(annex, "Потолок хранилища", new Vector3(0, 3.19f, 0), new Vector3(13.45f, .29f, 10.36f), art.Concrete, true);
            art.Box(annex, "Задняя стенка", new Vector3(0, 1.51f, 5.09f), new Vector3(13.45f, 3.4f, .3f), art.Metal, true);
            art.Portal(annex, new Vector3(0,.01f,4.52f),art.Amber);
            art.Box(annex, "Лифт", new Vector3(0,1.08f,4.83f), new Vector3(1.69f,2.16f,.18f),art.Beam,true);
            IndustrialArt.Sign(annex, "B2", new Vector3(0,1.42f,4.69f),.165f, Color.white);
            game.Attach(annex,new Vector3(0,1.22f,4.58f),"Лифт в сектор содержания B2",ActionKind.LowerLevel,key + "/lower").Hold = 1.1f;
            IndustrialArt.Sign(annex, "ХРАНИЛИЩЕ ПРОТОКОЛОВ", new Vector3(0, 2.67f, -3.1f), .106f, Color.white);
            TubeLight(annex, new Vector3(0, 2.87f, -2.54f), Tube, 8);
            TubeLight(annex, new Vector3(0, 2.87f, 2.54f), Tube, 8);

            var codes = (string[])game.ArchiveRooms.Clone();
            WorldLayout.Shuffle(codes, random);
            int current = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                art.Box(annex, "Боковина хранилища", new Vector3(side * 6.57f, 1.51f, 0),
                    new Vector3(.3f, 3.4f, 10.34f), art.Concrete, true);
                art.Box(annex, "Стена на входе", new Vector3(side * 4.47f, 1.51f, -5.05f),
                    new Vector3(4.36f, 3.4f, .37f), art.Metal, true);
                for (int row = 0; row < 5 && current < codes.Length; row++)
                {
                    string code = codes[current++];
                    Vector3 pos = new Vector3(side * 4.92f, 0, row * 1.7f - 3.27f);
                    art.Box(annex, "Архивный корпус", pos + Vector3.up * .74f, new Vector3(.9f, 1.48f, 1.27f), art.Beam, true);
                    art.Box(annex, "Панель протокола", pos + new Vector3(-side * .47f, 1.22f, 0), new Vector3(.05f, .25f, .71f), art.Amber);
                    IndustrialArt.Sign(annex, "SCP-" + code, pos + new Vector3(-side * .505f, 1.22f, 0), .088f, Color.white, side * 90);
                    game.Attach(annex, pos + new Vector3(-side * .55f, 1.1f, 0), "Считать протокол SCP-" + code,
                        ActionKind.ArchiveRecord, key + "/protocol/" + code, code).Hold = 1;
                }
            }
            if(game.HasProceduralDungeons)
                game.PlaceDungeonEntrance(annex,new Vector3(factory?-2.9f:2.9f,.015f,3.72f),key+(factory?"/collector":"/service"),factory?1:0);
            if (factory) Spawn(annex, new Vector3(1.6f, 0, 3.82f), "106");
        }

        void BuildRoom(Transform level,int side, float z, int row, int department, Material trim, Material floor,
            string first, string second, Random random, bool gated, bool recording, bool station)
        {
            float width = 8.7f + random.Next(3) * .65f;
            float far = side * (2.24f + width);
            float center = side * (2.24f + width * .5f);
            var room = IndustrialArt.Group(level, key + " · " + row + " · " + side, new Vector3(0, 0, z));
            art.Box(room, "Пол камеры", new Vector3(center, -.16f, 0), new Vector3(width + .05f, .32f, Bay), floor, true);
            art.Box(room, "Панели потолка", new Vector3(center, 3.19f, 0), new Vector3(width + .05f, .28f, Bay), art.Concrete, true);
            art.Box(room, "Дальняя стена", new Vector3(far, 1.54f, 0), new Vector3(.28f, 3.34f, Bay), art.Concrete, true);
            for (int end = -1; end <= 1; end += 2)
            {
                art.Box(room, "Перегородка", new Vector3(center, 1.49f, end * (Bay * .5f - .08f)),
                    new Vector3(width + .16f, 3.36f, .26f), art.Concrete, true);
                art.Box(room, "Фронт камеры", new Vector3(side * 2.25f, 1.49f, end * 2.27f),
                    new Vector3(.26f, 3.35f, 2.47f), art.Metal, true);
                art.Box(room, "Отбойник", new Vector3(side * 2.11f, .60f, end * 2.29f),
                    new Vector3(.08f, .13f, 2.24f), trim);
                art.Box(room, "Стойка", new Vector3(side * 2.25f, 1.18f, end * 1.07f),
                    new Vector3(.45f, 2.36f, .19f), art.Beam);
            }
            art.Box(room, "Перемычка двери", new Vector3(side * 2.25f, 2.78f, 0), new Vector3(.32f, .89f, 2.14f), art.Metal, true);
            var roomType = RoomType[random.Next(RoomType.Length)];
            if(kind==Location.Laboratory)
                roomType=DressResearchRoom(room,side,far,row,department,trim);
            bool clockworkRoom=first=="914"||second=="914";
            if(clockworkRoom&&kind==Location.Laboratory)RoomFunctions[row*2+(side>0?1:0)]="SCP-914 / Механизм";
            var tag = (clockworkRoom?"SCP-914":station ? "ТЕРМИНАЛ" : recording ? "КАМЕРА" : gated ? "ШЛЮЗ" : roomType.ToUpperInvariant()) +
                "  " + (row * 2 + (side == 1 ? 2 : 1)).ToString("00");
            IndustrialArt.Sign(room, tag, new Vector3(side * 2.055f, 2.5f, 0), .052f, new Color(.9f, .89f, .77f), side * 90);
            TubeLight(room, new Vector3(center, 2.9f, 0), kind==Location.Laboratory && Damaged(row,side)
                ? new Color(1,.29f,.12f) : Tube, kind==Location.Laboratory ? 6.8f : 8.6f);
            art.Pipe(room, new Vector3(far - side * .47f, 2.81f, -3.4f),
                new Vector3(far - side * .47f, 2.81f, 3.4f), .22f, trim);
            string roomKey = key + "/" + row + "/" + side;
            if (side == -1)
            {
                var desk = new Vector3(center,0,2.77f);
                art.Bench(room,desk);
                FieldNote(room,desk + new Vector3(.06f,.895f,-.21f),row);
            }
            if (gated)
            {
                var panel = art.Box(room, "Плита шлюза", new Vector3(side * 2.24f, 1.17f, 0),
                    new Vector3(.21f, 2.35f, 2.04f), art.Beam, true);
                var door = new Door(panel.transform, panel.GetComponent<Collider>());
                doors.Add(door);
                game.Attach(room, new Vector3(side * 2.04f, 1.16f, 0), "Шлюз · допуск «" + Departments[department] + "»",
                    ActionKind.Door, roomKey, "", "", department).Door = door;
                RestoreExpandedLabDoor(door,roomKey,department);
                art.Box(panel.transform, "Полоса шлюза", new Vector3(-side * .57f, .2f, 0), new Vector3(.17f, .041f, .89f), trim);
            }

            if (recording)
            {
                var camera = IndustrialArt.Group(room, "Фотоархив", new Vector3(side * 3.4f, 2.22f, -1.72f));
                art.Pipe(camera, new Vector3(0, .56f, 0), Vector3.zero, .16f, art.Beam);
                art.Box(camera, "Корпус", Vector3.zero, new Vector3(.75f, .31f, .4f), art.Concrete);
                art.Facet(camera, "Объектив", new Vector3(-side * .42f, 0, 0), new Vector3(.23f, .28f, .28f), art.Rubber);
                art.Box(camera, "Запись", new Vector3(0, -.02f, .213f), new Vector3(.10f, .075f, .04f), art.Red);
                var lens = IndustrialArt.Group(camera, "Объектив CCTV", new Vector3(side * .38f, 0, .13f));
                lens.LookAt(room.TransformPoint(new Vector3(side * 7.15f, 1.04f, .78f)));
                Feeds.Add(new SecurityFeed(Departments[department], lens));
                game.Attach(camera, Vector3.zero, "Извлечь запись · " + Departments[department],
                    ActionKind.Camera, roomKey, "", "", department).Hold = 2.6f;
            }

            if (station)
            {
                Vector3 p = new Vector3(side * 4.12f, .95f, -1.65f);
                art.Box(room, "Стойка терминала", p + Vector3.down * .47f, new Vector3(1.26f, .96f, .68f), art.Beam, true);
                BuildWorkstation(room,p);
                game.Attach(room,p+new Vector3(0,.37f,.21f),"Открыть архив",ActionKind.Station,roomKey).Hold=.58f;
            }

            for (int i = 0; i < 2; i++)
            {
                var pos = new Vector3(far - side * (i == 0 ? 2.25f : 4.48f), 0, i == 0 ? 1.46f : -1.41f);
                Exhibit(room, pos, i == 0 ? first : second, roomKey + "/" + i, trim);
            }
            Vector3 crate = new Vector3(side * 4.0f, 0, 2.62f);
            art.Crate(room, crate, true);
            string[] supplies = { "kit", "cell", "scrap", "sample", "bandage", "serum", "adrenaline" };
            game.Attach(room, crate + Vector3.up * .44f, "Обыскать ящик", ActionKind.Supply, roomKey + "/crate",
                "", supplies[random.Next(supplies.Length)]);
        }

        void Exhibit(Transform parent, Vector3 pos, string id, string objectKey, Material accent)
        {
            if (id == "049" || id == "096" || id == "173" || id == "280")
            {
                Spawn(parent, pos + new Vector3(.17f, 0, 0), id);
                art.Box(parent, "Контур содержания", pos + new Vector3(0, .009f, -.97f), new Vector3(1.44f, .018f, .10f), accent);
                return;
            }
            if(id=="914"){Build914Exhibit(parent,pos,objectKey,accent);return;}
            art.Box(parent, "Тумба экспоната", pos + Vector3.up * .39f, new Vector3(.89f,.78f,.81f), art.Beam, true);
            art.Box(parent, "Основание экспоната", pos + Vector3.up * .80f, new Vector3(.98f, .10f, .91f), art.Metal);
            var display = IndustrialArt.Group(parent, "SCP-" + id, pos);
            display.localRotation = Quaternion.Euler(0, pos.x > 0 ? 90 : -90, 0);
            art.Exhibit(display, id, accent);
            MountImportedLegacyMachine(display,id);
            art.Box(display, "Бирка", new Vector3(0, .54f, -.413f), new Vector3(.83f,.24f,.029f), accent);
            IndustrialArt.Sign(display, "SCP-" + id, new Vector3(0, .54f, -.44f), .044f, new Color(.92f, .95f, .84f));
            // One non-critical device per laboratory has lost its power bus. Keep its dossier readable.
            bool broken=kind==Location.Laboratory && id==((interiorSeed&1)==0?"155":"261");
            if(broken)
            {
                art.Box(display,"Повреждённая крышка",new Vector3(.28f,1.28f,-.41f),new Vector3(.44f,.56f,.06f),art.Beam)
                    .transform.localRotation=Quaternion.Euler(19,-28,23);
                art.Cable(display,new Vector3(.08f,1.55f,-.39f),new Vector3(-.32f,.92f,-.52f),.46f,.038f,art.Rubber);
                art.Box(display,"Отказ",new Vector3(0,.71f,-.47f),new Vector3(.63f,.056f,.032f),art.Red);
            }
            string prompt=broken?"Неисправен · осмотреть SCP-":id=="216"?"Открыть сейф SCP-":"Изучить SCP-";
            game.Attach(parent,pos+Vector3.up*1.1f,prompt+id,ActionKind.Exhibit,objectKey,id,variant:broken?1:0);

            if (id == "094") game.Hazard(parent, pos, .76f, 38, false);
            if (id == "183")
            {
                for (int n = -2; n <= 2; n++)
                    art.Pipe(parent, pos + new Vector3(-1.2f, .11f, n * .12f), pos + new Vector3(1.2f, .25f, n * .17f), .018f, accent);
                game.Hazard(parent, pos + new Vector3(0, 0, -.86f), .68f, 20, true);
            }
        }

        readonly StreamingView tileView = new();
        readonly Dictionary<Vector2Int, Transform> floorGuards = new();
        int lastTileFrame = -1;

        Bounds RoomBounds(Vector2Int cell) => new Bounds(
            root.position + new Vector3(cell.x * Tile, 2.25f, cell.y * Tile), new Vector3(Tile, 5.5f, Tile));

        // Rear floors and partition walls still stop the player walking through the
        // back of the maze. They have no light, mesh, interaction or AI payload.
        void FloorGuard(Vector2Int cell)
        {
            if (floorGuards.ContainsKey(cell) || tiles.ContainsKey(cell) || (kind==Location.Wing && CampusTile(cell))) return;
            var floor = IndustrialArt.Group(root, "Опора зала " + cell, new Vector3(cell.x * Tile, 0, cell.y * Tile));
            floorGuards.Add(cell, floor);
            var box = floor.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.down * .15f;
            box.size = new Vector3(Tile, .3f, Tile);
            if (kind == Location.Store) return;
            Boundary(floor, null, cell, cell + Vector2Int.right, false);
            Boundary(floor, null, cell, cell + Vector2Int.up, true);
        }

        static void RemoveTile(Dictionary<Vector2Int, Transform> map, Vector2Int key)
        {
            if (!map.TryGetValue(key, out var tile)) return;
            map.Remove(key);
            tile.gameObject.SetActive(false);
            Object.Destroy(tile.gameObject);
        }

        void Stream(Vector3 player, bool immediate)
        {
            var center = TileAt(player - root.position);
            tileView.Capture(game.StreamCamera, player - game.PlayerPosition);
            int radius = kind == Location.Store ? 2 : 1;
            discard.Clear();
            foreach (var pair in tiles)
            {
                var cell = pair.Key;
                int ring = ViewSectorPolicy.Ring(cell, center);
                // Retain original room geometry and actual lights through any camera rotation.
                // A back wall can still occlude GI / shadows; its collider alone is not sufficient.
                if (ring <= 2) continue;
                discard.Add(cell);
            }
            foreach (var key in discard) RemoveTile(tiles, key);
            if (discard.Count > 0 || lights.Count > 55)
            {
                lights.RemoveAll(light => light == null || !light.gameObject.activeInHierarchy);
                strips.RemoveAll(strip => strip == null || !strip.gameObject.activeInHierarchy);
            }
            discard.Clear();
            foreach (var cell in floorGuards.Keys)
                if (ViewSectorPolicy.Ring(cell, center) > 1) discard.Add(cell);
            foreach (var key in discard) RemoveTile(floorGuards, key);

            // The original immediate room entry populated nine complete neighbouring tiles.
            if(immediate){
                for(int ring=0;ring<=1;ring++)for(int x=-ring;x<=ring;x++)for(int z=-ring;z<=ring;z++){
                    if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                    var cell=center+new Vector2Int(x,z);
                    if(tiles.ContainsKey(cell)||(kind==Location.Wing&&CampusTile(cell)))continue;
                    RemoveTile(floorGuards,cell);
                    BuildTile(cell);
                }
                lastTileFrame=Time.frameCount;
            }
            float nearest = float.PositiveInfinity;
            Vector2Int next = default;
            for (int x = -radius; x <= radius; x++)
            for (int z = -radius; z <= radius; z++)
            {
                var cell = center + new Vector2Int(x,z);
                if (tiles.ContainsKey(cell) || (kind==Location.Wing && CampusTile(cell))) continue;
                var box = RoomBounds(cell);
                if(immediate)continue;
                float distance = cell == center ? -1 : box.SqrDistance(player);
                if(cell!=center && !tileView.Includes(box,radius*Tile))distance+=Tile*Tile*20f;
                if (distance < nearest) { nearest = distance; next = cell; }
            }
            if (nearest < float.PositiveInfinity && (lastTileFrame != Time.frameCount || next == center))
            {
                RemoveTile(floorGuards, next);
                BuildTile(next);
                lastTileFrame = Time.frameCount;
            }
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                FloorGuard(center + new Vector2Int(x,z));
        }

        static Vector2Int TileAt(Vector3 pos) => new Vector2Int(Mathf.FloorToInt(pos.x / Tile + .5f), Mathf.FloorToInt(pos.z / Tile + .5f));

        void BuildTile(Vector2Int cell)
        {
            var random = new Random(unchecked((int)WorldLayout.Hash(interiorSeed, cell.x, cell.y, 3)));
            var block = IndustrialArt.Group(root, "Зал " + cell, new Vector3(cell.x * Tile, 0, cell.y * Tile));
            tiles.Add(cell, block);
            bool store = kind == Location.Store;
            bool lower = kind == Location.Wing;
            bool voidRoom = kind == Location.Pocket;
            Material wall = art.Paint(store ? "#405969" : voidRoom ? "#493B39" : kind==Location.Maze ? "#86877D" : "#555A53");
            Material beam = store ? art.Paint("#AC8542") : art.Beam;
            string tileKey = key + "/" + kind + "/" + WorldLayout.Key(cell.x, cell.y);
            art.Box(block, "Пол зала", new Vector3(0, -.15f, 0), new Vector3(Tile, .3f, Tile),
                voidRoom ? art.Paint("#312727",.9f) : art.Concrete, true);
            art.Box(block, "Потолок зала", new Vector3(0, store ? 4.77f : 3.72f, 0),
                new Vector3(Tile, .33f, Tile), store ? art.Metal : wall, true);
            int display = store ? StorePlan(cell) : -1;
            if (!store)
            {
                Boundary(block, wall, cell, cell + Vector2Int.right, false);
                Boundary(block, wall, cell, cell + Vector2Int.up, true);
            }
            if (store) DressStore(block,cell,display);
            else if(voidRoom) PocketChamber(block,cell);
            else TubeLight(block, new Vector3(0, 3.38f, 0), Tube, 12);
            if (lower)
            {
                ContainmentRoom(block, cell, random, tileKey);
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 pos = new Vector3(side * 3.55f, 0, end * 3.55f);
                if (store) StoreFixture(block,pos,display,side,end,random);
                else if (!voidRoom)
                {
                    bool rotated = random.Next(2) == 0;
                    art.Box(block, "Глухая секция", pos + Vector3.up * 1.7f,
                        rotated ? new Vector3(.36f, 3.39f, 5.3f) : new Vector3(5.3f, 3.39f, .36f), wall, true);
                    art.Box(block, "Кабельный лоток", pos + Vector3.up * 3.39f,
                        rotated ? new Vector3(.58f, .22f, 5.4f) : new Vector3(5.4f, .22f, .58f), beam);
                    if(kind==Location.Maze)
                    {
                        art.Pipe(block,pos+new Vector3(0,2.62f,0)+(rotated?Vector3.right:Vector3.forward)*.236f,
                            pos+new Vector3(0,3.41f,0)+(rotated?Vector3.right:Vector3.forward)*.236f,.187f,beam);
                        art.Rosette(block,pos+new Vector3(0,1.96f,0)+(rotated?Vector3.right:Vector3.forward)*.23f,.32f,false)
                            .localRotation=Quaternion.Euler(0,rotated?90:0,0);
                        art.Box(block,"Линия пути",pos+Vector3.up*1.14f,
                            rotated?new Vector3(.391f,.087f,5.32f):new Vector3(5.32f,.087f,.391f),art.Paint("#784336"));
                        art.Box(block,"Карниз",pos+Vector3.up*.167f,
                            rotated?new Vector3(.443f,.31f,5.36f):new Vector3(5.36f,.31f,.443f),art.Beam);
                    }
                }
            }

            int spacing = store ? 8 : 6;
            if (cell.x % spacing == 0 && cell.y % spacing == 0)
            {
                Vector3 pos = new Vector3(0, 0, -2.4f);
                art.Portal(block, pos, art.Green);
                art.Lamp(block, pos + new Vector3(0, 1.7f, -.19f), new Color(.30f, .95f, .52f), 5, 1.8f);
                IndustrialArt.Sign(block, "ВЫХОД", pos + new Vector3(0, 2.34f, -.28f), .105f, Color.white);
                IndustrialArt.Sign(block, "ВЫХОД", pos + new Vector3(0, 2.34f, .28f), .105f, Color.white, 180);
                game.Attach(block, pos + Vector3.up * 1.16f, "Покинуть пространство", ActionKind.Exit, tileKey).Hold = .75f;
            }
            else
            {
                if (!store)
                {
                    if (!voidRoom)
                    {
                        art.Box(block,"Номер секции",new Vector3(0,3.04f,-3.20f),new Vector3(2.22f,.61f,.155f),art.Beam);
                        IndustrialArt.Sign(block, cell.x + " / " + cell.y, new Vector3(0,3.04f,-3.3f), .102f,
                            new Color(.97f, .74f, .51f));
                    }
                    WorldLayout.ParentStep(interiorSeed, cell.x, cell.y, out int x, out int z);
                    var arrow = IndustrialArt.Group(block, "Метка к центральному выходу", new Vector3(x * 2, .014f, z * 2));
                    arrow.localRotation = Quaternion.LookRotation(new Vector3(x, 0, z));
                    art.Box(arrow, "Разметка", Vector3.zero, new Vector3(.14f, .018f, 1.18f), art.Red);
                    for (int side = -1; side <= 1; side += 2)
                        art.Box(arrow, "Стрелка", new Vector3(side * .18f, 0, .45f), new Vector3(.14f, .018f, .56f), art.Red)
                            .transform.localRotation = Quaternion.Euler(0, side * -43, 0);
                }
                var drop = store ? new Vector3(-5.96f,0,-1.7f) : new Vector3(-2,0,-2);
                art.Crate(block, drop, true);
                game.Attach(block, drop + Vector3.up*.47f, store ? "Припасы с полки" : "Полевой контейнер",
                    ActionKind.Supply, tileKey + "/crate", "", store ? StoreDrops[display] : "cell");
                if (cell!=ArrivalCell && ((store && cell == Vector2Int.right) || random.Next(3) == 0))
                    Spawn(block, new Vector3(0, 0, store ? 1 : 4), store ? "3008-2" : kind == Location.Pocket ? "106" : "280");
            }
        }

        void ContainmentRoom(Transform block, Vector2Int cell, Random random, string tileKey)
        {
            var lining = art.Paint(Stripes[random.Next(Stripes.Length)]);
            bool entry = cell == Vector2Int.zero;
            var files = game.Profiles;
            int index = (int)(WorldLayout.Hash(interiorSeed, cell.x, cell.y, 37) % (uint)files.Length);
            // The dedicated cells are unique in B2/B3; other legacy gallery occupants stay procedural.
            if(kind==Location.Wing)for(int n=0;n<files.Length;n++){string id=files[index].code;if(id!="173"&&id!="106"&&id!="049"&&id!="096")break;index=(index+1)%files.Length;}
            var file = files[index];
            string label = entry ? "B2    /    ПРИЁМНЫЙ ШЛЮЗ" : "SCP-" + file.code;
            art.Box(block, "Номер отсека", new Vector3(0, 2.98f, 3.2f), new Vector3(3.84f, .66f, .25f), lining);
            art.Truss(block,new Vector3(0,3.22f,3.2f),13.9f);
            IndustrialArt.Sign(block, label, new Vector3(0,2.98f,3.06f),.068f,Color.white);
            for (int i = -1; i <= 1; i += 2)
            {
                art.Box(block, "Полоса", new Vector3(i * 1.13f,.01f,0), new Vector3(.10f,.018f,13.55f),lining);
                art.Pipe(block, new Vector3(-6.9f,3.18f,i*4.9f), new Vector3(6.9f,3.18f,i*4.9f), .22f, art.Metal);
                for (int j = -1; j <= 1; j += 2)
                {
                    Vector3 pos = new Vector3(i*4.43f,0,j*4.54f);
                    if(entry || (index+i*j)%3!=0)
                    {
                        bool cracked=!entry && i==1 && j==-1 && index%2==1;
                        Specimen(block,pos,cracked);
                        if(cracked || (entry && i==-1 && j==1))Leak(block,pos+new Vector3(-i*.94f,0,-j*.76f),3.38f);
                        continue;
                    }
                    art.Facet(block, "Резервуар", pos + Vector3.up * 1.54f, new Vector3(1.48f,3.12f,1.48f),art.Metal,true);
                    art.Facet(block, "Маркировка", pos + Vector3.up * 1.61f, new Vector3(1.52f,.22f,1.52f),lining);
                    art.TankCage(block,pos,i,j);
                }
            }
            if (entry)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    art.Standard(block,new Vector3(2.82f*s,3.17f,4.52f),.95f);
                    art.Chain(block,new Vector3(2.24f*s,3.49f,3.18f),1.81f);
                }
                art.Portal(block, new Vector3(0,0,-2.62f), art.Green);
                IndustrialArt.Sign(block, "B1", new Vector3(0,1.48f,-2.62f), .165f, Color.white, 180);
                game.Attach(block, new Vector3(0,1.28f,-2.48f),"Лифт в архив",ActionKind.Exit,tileKey).Hold = 1;
                art.Bench(block, new Vector3(3.03f,0,2));
                FieldNote(block, new Vector3(3.04f,.895f,1.76f), 8);
                art.Portal(block, new Vector3(0,0,4.59f),art.Amber);
                art.Box(block,"Спуск",new Vector3(0,1.1f,4.69f),new Vector3(1.71f,2.2f,.19f),art.Beam,true);
                IndustrialArt.Sign(block,"B3",new Vector3(0,1.42f,4.53f),.174f,Color.white);
                game.Attach(block,new Vector3(0,1.21f,4.45f),"Грузовой спуск на B3",ActionKind.Freight,tileKey).Hold=1;
            }
            else
            {
                WorldLayout.ParentStep(interiorSeed, cell.x, cell.y, out int x, out int z);
                art.Box(block,"Направление к лифту", new Vector3(x*5.87f,.011f,z*5.87f),
                    x == 0 ? new Vector3(1.67f,.022f,.16f) : new Vector3(.16f,.022f,1.67f),art.Green);
                if (!clearedRooms.Contains(cell))
                {
                    Creature occupant = Creature.Create(art, block, new Vector3(1.98f,0,1.8f), file.code, file);
                    occupant.Refresh966Visual(game);
                    Creatures.Add(occupant);
                }
                var crate = new Vector3(-3.16f,0,-2.09f);
                art.Crate(block, crate, true);
                game.Attach(block, crate + Vector3.up * .39f,"Ящик исследователя",ActionKind.Supply,tileKey,"",
                    random.Next(3) == 0 ? "sample" : "scrap");
            }
        }

        internal void ClearRoom(Vector3 home)
        {
            if (kind == Location.Wing) clearedRooms.Add(TileAt(home - root.position));
        }

        void Boundary(Transform block, Material wall, Vector2Int from, Vector2Int to, bool alongX)
        {
            void Segment(string label, Vector3 position, Vector3 size)
            {
                if (wall) art.Box(block, label, position, size, wall, true);
                else
                {
                    var collider = block.gameObject.AddComponent<BoxCollider>();
                    collider.center = position;
                    collider.size = size;
                }
            }
            bool passage = WorldLayout.Passage(interiorSeed, from.x, from.y, to.x, to.y);
            if(kind==Location.Wing && from==new Vector2Int(0,-1) && to==Vector2Int.zero)passage=true;
            float edge = Tile * .5f - .15f;
            if (!passage)
            {
                Vector3 pos = alongX ? new Vector3(0, 1.77f, edge) : new Vector3(edge, 1.77f, 0);
                Vector3 scale = alongX ? new Vector3(Tile, 3.54f, .29f) : new Vector3(.29f, 3.54f, Tile);
                Segment("Глухой торец ячейки", pos, scale);
                return;
            }
            float width = Tile * .5f - 1.1f;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float span = sign * (width * .5f + 1.1f);
                Vector3 pos = alongX ? new Vector3(span, 1.77f, edge) : new Vector3(edge, 1.77f, span);
                Vector3 size = alongX ? new Vector3(width, 3.54f, .29f) : new Vector3(.29f, 3.54f, width);
                Segment("Проход ячейки", pos, size);
            }
        }

        internal void Spawn(Transform host, Vector3 position, string id)
        {
            var creature = Creature.Create(art, host, position, id);
            creature.Refresh966Visual(game);
            Creatures.Add(creature);
        }

        internal Creature SpawnAt(Vector3 point, string id, SpecimenProfile profile = null)
        {
            var creature = Creature.Create(art,root,point-root.position,id,profile);
            creature.Refresh966Visual(game);
            Creatures.Add(creature);
            return creature;
        }

        internal Vector3 Navigate(Vector3 from, Vector3 target)
        {
            if (kind == Location.Zone || Clear(from, target)) return target;
            Vector3 a = from - root.position;
            Vector3 b = target - root.position;
            if (kind == Location.Vault)
            {
                if (Mathf.Abs(a.x) > .43f) return new Vector3(root.position.x, from.y, from.z);
                return new Vector3(root.position.x, from.y, target.z);
            }
            if (kind == Location.Laboratory || kind == Location.Factory)
            {
                if(AttachedLab&&Mathf.Abs(a.y-b.y)>2.6f)return from;
                float row = Mathf.Clamp(Mathf.Floor(a.z / Bay) * Bay + Bay * .5f, Bay * .5f, (Rows - .5f) * Bay);
                if (Mathf.Abs(a.x) > 1.78f)
                {
                    if (Mathf.Abs(a.z - row) > .3f) return new Vector3(from.x, from.y, root.position.z + row);
                    return root.position + new Vector3(0, a.y, row);
                }
                float targetRow = Mathf.Clamp(Mathf.Floor(b.z / Bay) * Bay + Bay * .5f, Bay * .5f, (Rows - .5f) * Bay);
                if (Mathf.Abs(a.z - targetRow) > .28f)
                    return root.position + new Vector3(0, a.y, targetRow);
                return root.position + new Vector3(b.x, a.y, targetRow);
            }

            var tile = TileAt(a);
            var destination = TileAt(b);
            var center = root.position + new Vector3(tile.x * Tile, a.y, tile.y * Tile);
            if (kind != Location.Store && tile != destination)
            {
                var next = NextPassage(tile, destination);
                if (next != tile)
                {
                    if ((from - center).sqrMagnitude > .32f && Clear(from, center))
                    {
                        Vector3 corridor = new Vector3(next.x - tile.x, 0, next.y - tile.y);
                        if (Vector3.Dot(from - center, corridor) < .02f) return center;
                        Vector3 across = center + corridor * Tile;
                        if (Clear(from, across)) return across;
                    }
                    else
                    {
                        Vector3 across = center + new Vector3(next.x - tile.x, 0, next.y - tile.y) * Tile;
                        if (Clear(from, across)) return across;
                    }
                }
                destination = tile;
            }
            var candidates = new[]
            {
                new Vector3(center.x, from.y, from.z), new Vector3(from.x, from.y, center.z),
                center, center + Vector3.right * (destination.x - tile.x) * Tile,
                center + Vector3.forward * (destination.y - tile.y) * Tile
            };
            Vector3 closest = from;
            float cost = float.PositiveInfinity;
            foreach (var waypoint in candidates)
            {
                if ((waypoint - from).sqrMagnitude < .04f || !Clear(from, waypoint)) continue;
                float score = (target - waypoint).sqrMagnitude;
                if (score >= cost) continue;
                cost = score;
                closest = waypoint;
            }
            return closest;
        }

        Vector2Int NextPassage(Vector2Int from, Vector2Int target)
        {
            var queue = new Queue<Vector2Int>();
            var first = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var direction in GridDirections)
                {
                    var next = current + direction;
                    if (first.ContainsKey(next) || !tiles.ContainsKey(next) ||
                        !WorldLayout.Passage(interiorSeed, current.x, current.y, next.x, next.y)) continue;
                    var initial = current == from ? next : first[current];
                    if (next == target) return initial;
                    first.Add(next, initial);
                    queue.Enqueue(next);
                }
            }
            return from;
        }

        internal static bool Clear(Vector3 from, Vector3 to)
        {
            from.y += .76f;
            to.y = from.y;
            return !Physics.Linecast(from, to, 1 << 8, QueryTriggerInteraction.Ignore);
        }
    }

    internal sealed class SecurityFeed
    {
        internal readonly string Label;
        internal readonly Transform Lens;

        internal SecurityFeed(string label, Transform lens)
        {
            Label = label;
            Lens = lens;
        }
    }

    internal sealed class Door
    {
        readonly Transform panel;
        readonly Collider collider;
        readonly Vector3 closed;
        internal bool Open;
        bool audioState, audioInitialized;

        internal Door(Transform panel, Collider collider)
        {
            this.panel = panel;
            this.collider = collider;
            closed = panel.localPosition;
        }

        internal void Tick(float dt)
        {
            if (panel == null) return;
            if(!audioInitialized){audioState=Open;audioInitialized=true;}
            else if(audioState!=Open){audioState=Open;RustDoorAudio.Transition(panel,Open);}
            Vector3 goal = closed + Vector3.up * (Open ? 2.53f : 0);
            panel.localPosition = Vector3.MoveTowards(panel.localPosition, goal, dt * 3.9f);
            collider.enabled = panel.localPosition.y < closed.y + 1.91f;
        }
    }
}
