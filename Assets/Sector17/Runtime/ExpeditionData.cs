using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal enum ActionKind { Enter, Exit, Door, Camera, Station, Relay, Workbench, Dispatch, Exhibit, Supply, Sample, ArchiveRecord, LowerLevel, Note, Freight, Keypad, Release, Gather, Vehicle, HouseCrate, DungeonEnter, DungeonDoor, TrainDoor, MetroEntrance, MetroSchedule, MetroBoard, MetroExit, DroppedItem, MetroLift, Stove, Newspaper, FactionContact, ContainmentStation, UrbanDoor, Reclamation, ExpandedScpAccess, StorageDepotAccess }
    internal enum Panel { Main, Dossier, Pause, Tablet, Archive, Inventory, Talents, Workbench, Settings, Vitals, Lost, Security, Journal, Keypad, Debrief, Map, Console, Intake, Metro, WorldSlots, WorldSlotArchive, RangedWorkbench, Newspaper, Terminal, Lan }

    internal sealed class Interaction : MonoBehaviour
    {
        internal ActionKind Kind;
        internal string Label, Key, Code, Item;
        internal int Variant;
        internal float Hold;
        internal Door Door;
    }

    internal sealed class HazardArea : MonoBehaviour
    {
        internal float Radius, Damage;
        internal bool CanCrouch;
    }

    [Serializable]
    internal sealed class ArchiveEntry
    {
        public string id = "", title = "", body = "";
        public bool field = false;
    }

    [Serializable]
    internal sealed class Catalog
    {
        public ArchiveEntry[] entries = Array.Empty<ArchiveEntry>();
        public string[] rooms = Array.Empty<string>();
        public string[] notes = Array.Empty<string>();
        public string[] logs = Array.Empty<string>();
    }

    [Serializable]
    internal sealed class SpecimenLibrary
    {
        public SpecimenProfile[] profiles = Array.Empty<SpecimenProfile>();
    }

    [Serializable]
    internal sealed class SpecimenProfile
    {
        public string code = "", name = "", key = "", form = "";
        public float height = 1.8f, width = .6f, speed = .28f, health = 40, damage = 8, range = 16;
        public bool passive = false;
    }

    [Serializable]
    internal sealed class FieldDevice
    {
        public Vector3 position;
        public int department;
        public bool workbench;
        public bool stove, campfire, lit;
        // Non-empty only for a seeded wilderness hearth. Older saves default to null.
        public string wildernessKey;
        public long cookReadyAt;
        public bool cookingMushroom; // absent from older saves: the old recipe is meat
        public float yaw;
    }

    [Serializable]
    internal sealed class ExpeditionSave
    {
        public FactionWarSave factionWar;
        public ScpInteractiveSave scpInteractive;
        public bool backpackEquipped;
        public int noiseWornItem;
        public NoiseCondition[] noiseKit;
        public List<StoredNoiseGear> noiseLocker;
        public List<NoiseWorldRecord> noiseSceneryWear;
        public List<int> newspapers;
        public int version = 1;
        public int shopVersion; // Absent in older checkpoints: keep their original city and entrance.
        public int worldLayoutVersion; // Zero preserves authored anchor positions and legacy routes.
        public int urbanStyleVersion; // Zero preserves the original lot addresses and chest keys.
        public int bridgeStyleVersion; // New ruined spans are generated only for newly started worlds.
        public int terrainVersion; // Missing/0 retains the exact earlier sketch terrain.
        public int railArtVersion; // Layout11 only. Earlier saves use exact legacy stock.
        public int mapVersion; // Absence in saves predating the regional generator means legacy terrain.
        public int seed;
        public int role;
        // Zero is the original/default intake look for checkpoints predating the character creator.
        public int dFace, dSkin, dHair;
        public float roleCooldown;
        public int points = 3;
        public bool[] skills;
        public int secured;
        public int shifts; // legacy wire/calendar day counter, no shift gameplay
        public bool noStarterBase; // absent: original worlds retain their starting structure
        public bool hasSavedWorldClock, hasSavedSurfacePosition;
        public float savedWorldClock;
        public Vector3 savedSurfacePosition;
        public int experience;
        public bool submittedTape;
        public int operations;
        public int[] ranks = new int[3];
        public bool[] clearance = new bool[4];
        public int[] pack = { 1, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0 };
        public int[] rangedLoaded; // Indexed by item ID; absent in saves predating the arsenal.
        public int activeBeltSlot;
        public int[] packLayout, packBelt; // item ID + 1; zero denotes an empty cell.
        public int[] locker = new int[5];
        public int lockerLampBelt; // Previous belt cell + 1. Zero also covers older saves.
        public int[] storage;
        public List<string> known = new List<string>();
        public List<string> found = new List<string>();
        public List<string> encounters = new List<string>();
        // Additive optional 0.49 state: stable non-faction medical-patient transitions.
        public List<string> scpRosterPatients = new List<string>();
        // Optional additive SCP-1048 build records, independent of factions and 049.
        public List<ScpBuilderRecord> scpBuilderRecords = new List<ScpBuilderRecord>();
        public List<int> notes = new List<int>();
        public List<long> doses = new List<long>();
        public string lastArchive = "";
        public List<FieldDevice> devices = new List<FieldDevice>();
        // Mutated natural sites only. Never register these as placed devices: their chunk owns the single visual.
        public List<FieldDevice> wildernessHearths;
        public float mushroomPoisonRemaining; // simulation seconds; zero in older worlds
        internal FieldDevice FindNaturalHearth(string key,Vector3 position,float yaw)
        {
            if(wildernessHearths!=null)foreach(var old in wildernessHearths)
                if(old!=null && old.wildernessKey==key)return old;
            // Do not save an entry for every unvisited/unmodified cold ring streamed near the player.
            return new FieldDevice{wildernessKey=key,position=position,yaw=yaw,campfire=true};
        }
        internal void SaveHearthState(FieldDevice d)
        {
            if(string.IsNullOrEmpty(d.wildernessKey))return; // Player-placed devices are already in state.devices.
            var list=wildernessHearths;
            if(!d.lit && d.cookReadyAt==0){if(list!=null)list.RemoveAll(x=>x!=null&&x.wildernessKey==d.wildernessKey);return;}
            if(list==null)wildernessHearths=list=new System.Collections.Generic.List<FieldDevice>();
            int i=list.FindIndex(x=>x!=null&&x.wildernessKey==d.wildernessKey);
            if(i<0)list.Add(d);else list[i]=d;
        }
        public List<HouseCrateRecord> houseCrates = new List<HouseCrateRecord>();
        public List<string> openBranchDoors; // V6 only; stable signed door addresses.
        public List<DroppedItemRecord> droppedItems = new List<DroppedItemRecord>();
        public List<VehicleRecord> vehicles = new List<VehicleRecord>();
    }

    internal static partial class SaveDisk
    {
        internal static bool TestMode;
        static string PathFor(int seed) => Path.Combine(StorageRoot, "expedition-" + seed + ".json");

        internal static int? LatestSeed()
        {
            var directory = new DirectoryInfo(Path.GetDirectoryName(PathFor(0)));
            if (!directory.Exists) return null;
            try
            {
                var files = directory.GetFiles("expedition-*.json*");
                Array.Sort(files,(a,b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                foreach (var file in files)
                {
                    var name = file.Name.Substring("expedition-".Length);
                    if (!name.EndsWith(".json") && !name.EndsWith(".json.bak")) continue;
                    if (int.TryParse(name.Split('.')[0], out int seed) && Read(seed) != null) return seed;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(e.Message);
            }
            return null;
        }

        internal static ExpeditionSave Read(int seed)
        {
            string path = PathFor(seed);
            return TryRead(path, seed) ?? TryRead(path + ".bak", seed);
        }

        // A missing root field leaves the original value untouched in FromJsonOverwrite.
        [Serializable]
        sealed class SeedProbe { public int seed = 1; }

        static ExpeditionSave TryRead(string path, int? seed)
        {
            if (!File.Exists(path)) return null;
            try
            {
                // JsonUtility applies field initializers even to an empty object. Require
                // explicit persisted checkpoint fields before accepting it as a valid save.
                var value = new ExpeditionSave{version=0,pack=null,ranks=null,clearance=null,locker=null,known=null,found=null,doses=null};
                string json = File.ReadAllText(path);
                JsonUtility.FromJsonOverwrite(json,value);
                if (value == null || (seed.HasValue && value.seed != seed.Value) || value.version != 1 || value.pack == null || value.pack.Length < Supplies.LegacyCount ||
                    value.ranks == null || value.ranks.Length != 3 || value.clearance == null || value.clearance.Length != 4 ||
                    value.locker == null || value.locker.Length != 5 || value.known == null || value.found == null ||
                    value.doses == null) return null;
                // Zero is a valid seed. Only this ambiguous case needs a second read
                // of the same JSON with a different default, before considering the backup.
                if (value.seed == 0)
                {
                    var probe = new SeedProbe();
                    JsonUtility.FromJsonOverwrite(json, probe);
                    if (probe.seed != 0) return null;
                }
                // Keep recoverable progress even if a damaged placement or saved
                // spawn coordinate cannot be used by the world.
                NormalizeSavedSurface(value);
                value.scpInteractive??=new ScpInteractiveSave();
                value.scpInteractive.Normalize();
                value.scpRosterPatients??=new List<string>();
                value.scpRosterPatients.RemoveAll(s=>string.IsNullOrEmpty(s)||s.Length>160||
                    (!s.StartsWith("scp049/patient/converted/",StringComparison.Ordinal)&&
                     !s.StartsWith("scp049/patient/dead/",StringComparison.Ordinal)));
                if(value.scpRosterPatients.Count>64)value.scpRosterPatients.RemoveRange(64,value.scpRosterPatients.Count-64);
                value.scpBuilderRecords??=new List<ScpBuilderRecord>();
                var builderIds=new HashSet<string>(StringComparer.Ordinal);
                value.scpBuilderRecords.RemoveAll(r=>r==null||!SectorGame.ValidStage5BuilderId(r.id)||!builderIds.Add(r.id));
                if(value.scpBuilderRecords.Count>SectorGame.Stage5BuilderLimit)
                    value.scpBuilderRecords.RemoveRange(SectorGame.Stage5BuilderLimit,value.scpBuilderRecords.Count-SectorGame.Stage5BuilderLimit);
                if(value.pack.Length<Supplies.Id.Length)
                {
                    int oldLength=value.pack.Length;
                    Array.Resize(ref value.pack,Supplies.Id.Length);
                    if(oldLength==Supplies.LegacyCount) value.pack[Supplies.Flashlight]=1; // One-time starter; a modern empty pack stays empty.
                }
                if(value.storage!=null && value.storage.Length%5==0 && value.storage.Length>=5*Supplies.LegacyCount && value.storage.Length<5*Supplies.Id.Length)
                {
                    int[] oldStorage=value.storage; int stride=oldStorage.Length/5;
                    value.storage=new int[5*Supplies.Id.Length];
                    for(int i=0;i<5;i++)
                        Array.Copy(oldStorage,i*stride,value.storage,i*Supplies.Id.Length,stride);
                }
                RangedCatalog.Restore(value);
                return value;
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Sector 17 save: " + error.Message);
                return null;
            }
        }

        static bool CheckpointFinite(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static bool CheckpointFinite(Vector3 p)=>CheckpointFinite(p.x)&&CheckpointFinite(p.y)&&CheckpointFinite(p.z);
        static void NormalizeSavedSurface(ExpeditionSave value)
        {
            bool badClock=value.hasSavedWorldClock&&!CheckpointFinite(value.savedWorldClock);
            bool badPosition=value.hasSavedSurfacePosition&&!CheckpointFinite(value.savedSurfacePosition);
            if(badClock){value.hasSavedWorldClock=false;value.savedWorldClock=0;}
            if(badPosition){value.hasSavedSurfacePosition=false;value.savedSurfacePosition=default;}
            // A missing list on an earlier checkpoint is valid; Begin initializes it.
            int badDevices=value.devices?.RemoveAll(device=>device==null||
                !CheckpointFinite(device.position)||!CheckpointFinite(device.yaw))??0;
            if(badClock||badPosition||badDevices>0)
                Debug.LogWarning("Sector 17 save: ignored invalid surface clock, spawn or device records; other progress retained.");
        }

        internal static bool Write(ExpeditionSave state)
        {
            string path = PathFor(state.seed);
            string staging = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(staging, JsonUtility.ToJson(state, true));
                // Protect the last valid backup when recovering a damaged primary (also used by automatic saves).
                if (TryRead(staging,state.seed)==null) return false;
                if (File.Exists(path)) File.Replace(staging,path,TryRead(path,state.seed)!=null?path+".bak":null);
                else File.Move(staging, path);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Sector 17 save: " + error.Message);
                return false;
            }
        }
    }

    internal static class Supplies
    {
        internal const int LegacyCount=12, Flashlight=12, Stone=13, Stick=14, Hatchet=15, Wood=16, Workbench=17;
        internal static int Leather=>RangedCatalog.WeaponEnd;
        internal static int Bone=>Leather+1;
        internal static int RawMeat=>Leather+2;
        internal static int CookedMeat=>Leather+3;
        internal static int TrophyHead=>Leather+4;
        internal static int Berries=>Leather+5;
        internal static int BoneKnife=>Leather+6;
        internal static int Stove=>Leather+7;
        internal static int Backpack=>Leather+8;
        internal static int StoneKnife=>Leather+9;
        internal static int Campfire=>Leather+10;
        internal static int Roast=>Leather+11;
        internal static int FieldMask=>Leather+12;
        internal static int Respirator=>Leather+13;
        internal static int GlassFlask=>Leather+14;
        internal static int Scp714=>Leather+15;
        // Append, never re-index the existing 0.086 catalogue or saved stacks.
        internal static int Mushroom=>Scp714+1;
        internal static int CookedMushroom=>Scp714+2;
        internal static bool IsMushroom(int id)=>id==Mushroom||id==CookedMushroom;
        static string[] AppendMushrooms(string[] previous,string raw,string cooked){
            int n=previous.Length;Array.Resize(ref previous,n+2);
            previous[n]=raw;previous[n+1]=cooked;return previous;
        }
        internal static bool Knife(int id)=>id==BoneKnife || id==StoneKnife;
        internal static bool Placeable(int id)=>id==Workbench || id==Stove || id==Campfire;
        internal static bool Unique(int id)=>RangedCatalog.IsWeapon(id)||id==Flashlight||id==Hatchet||
            Placeable(id)||Knife(id)||id==Backpack||id==Scp714||id==10||id==11||NoiseProps.Kind(id)!=0;
        internal static readonly string[] Id = AppendMushrooms(RangedCatalog.AppendNames(new string[]
        {
            "kit", "cell", "bandage", "serum", "adrenaline", "food", "scrap", "sample",
            "soul", "glue", "cap", "multitool", "flashlight", "stone", "stick", "hatchet", "wood", "workbench1"
        },true),"mushroom","cooked_mushroom");

        internal static readonly string[] Name = AppendMushrooms(RangedCatalog.AppendNames(new string[]
        {
            "Аптечка", "Батарея", "Бинт", "Сыворотка", "Адреналин", "Рацион", "Детали", "Образец",
            "Душа", "Молекулярный клей", "Кепка SCP-268", "Мультитул", "Полевой фонарь", "Камень", "Палка", "Каменный топор", "Древесина", "Верстак I уровня"
        },false),"Сырой гриб","Жареный гриб");

        internal static int Slot(string id) => Array.IndexOf(Id, id);
    }
}
