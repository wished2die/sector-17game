using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal enum RangedFamily { Pistol, Revolver, Smg, Shotgun, Rifle, Sniper, MachineGun, Bow, Crossbow, Nail, Harpoon, Blowpipe, Launcher, FireProjector }
    internal enum RangedMode { Single, Semi, Burst, Auto, Charge }
    internal enum RangedAmmo { None=-1, Light, Heavy, Shell, Carbine, Precision, Arrow, Nail, Harpoon, Dart, Charge, Fuel }

    internal readonly struct RangedItem
    {
        internal readonly string Code,Label;
        internal readonly int Item,Ammo,Style,Capacity,Pellets,Burst,DropTier;
        internal readonly float Damage,Interval,Range,Spread,Reload,Charge;
        internal readonly RangedFamily Family;
        internal readonly RangedMode Mode;
        internal bool Automatic=>Mode==RangedMode.Auto;
        internal RangedItem(int item,string code,string label,RangedFamily family,int style,RangedAmmo ammo,RangedMode mode,int cap,
            float damage,float interval,float range,float spread,int pellets,int burst,float reload,float charge,int dropTier)
        {
            Item=item;Code=code;Label=label;Family=family;Style=style;Ammo=RangedCatalog.FirstAmmo+(int)ammo; Mode=mode;
            Capacity=cap;Damage=damage;Interval=interval;Range=range;Spread=spread;Pellets=pellets;Burst=burst;Reload=reload;Charge=charge;DropTier=dropTier;
        }
    }

    internal static class RangedCatalog
    {
        internal const int FirstAmmo=18,AmmoTypes=11,FirstWeapon=FirstAmmo+AmmoTypes;
        internal static readonly string[] AmmoCodes={"ammo_light","ammo_heavy","ammo_shell","ammo_carbine","ammo_precision",
            "ammo_arrow","ammo_nail","ammo_harpoon","ammo_dart","ammo_charge","ammo_fuel"};
        internal static readonly string[] AmmoNames={"Лёгкие патроны","Тяжёлые патроны","Картечь","Карабинный боезапас","Точный боезапас",
            "Стрелы","Гвозди","Гарпуны","Дротики","Тяжёлые заряды","Топливные ячейки"};

        static readonly RangedItem[] Weapons=Build();
        internal static int WeaponEnd=>FirstWeapon+Weapons.Length;
        internal static IReadOnlyList<RangedItem> All=>Weapons;

        // Only game HP, cadence, broad sway categories and resource balance; not measurements of real objects.
        static RangedItem[] Build()
        {
            var a=new List<RangedItem>();
            void Add(string code,string name,RangedFamily family,int style,RangedAmmo ammo,RangedMode mode,int cap,
                float damage,float cycle,float range,float spread,float reload,int tier,int pellets=1,int burst=1,float charge=0)
                =>a.Add(new RangedItem(FirstWeapon+a.Count,code,name,family,style,ammo,mode,cap,damage,cycle,range,spread,pellets,burst,reload,charge,tier));

            Add("pistol_scrap","Шомпол · самопал",RangedFamily.Pistol,0,RangedAmmo.Light,RangedMode.Single,1,29,.46f,23,2.1f,1.35f,0);
            Add("pistol_service","Дозор · служебный",RangedFamily.Pistol,1,RangedAmmo.Light,RangedMode.Semi,9,24,.29f,33,1.2f,1.25f,1);
            Add("pistol_precision","Осколок · полуавтомат",RangedFamily.Pistol,2,RangedAmmo.Light,RangedMode.Semi,11,26,.24f,43,.85f,1.42f,2);
            Add("pistol_burst","Вспышка · серийный",RangedFamily.Pistol,3,RangedAmmo.Light,RangedMode.Burst,12,16,.086f,38,1.7f,1.48f,2,burst:3);
            Add("revolver_field","Круг · полевой",RangedFamily.Revolver,0,RangedAmmo.Heavy,RangedMode.Semi,6,36,.40f,36,1.38f,1.65f,1);
            Add("revolver_power","Кремень · усиленный",RangedFamily.Revolver,1,RangedAmmo.Heavy,RangedMode.Semi,5,49,.55f,46,1.5f,1.9f,2);
            Add("revolver_heavy","Обвал · тяжёлый",RangedFamily.Revolver,2,RangedAmmo.Heavy,RangedMode.Semi,4,65,.72f,54,1.9f,2.1f,3);
            Add("smg_salvage","Шлак · кустарный ПП",RangedFamily.Smg,0,RangedAmmo.Light,RangedMode.Auto,16,16,.121f,35,3.0f,1.55f,0);
            Add("smg_compact","Клёпка · компактный ПП",RangedFamily.Smg,1,RangedAmmo.Light,RangedMode.Auto,22,17,.106f,43,2.25f,1.67f,1);
            Add("smg_classic","Сменщик · классический ПП",RangedFamily.Smg,2,RangedAmmo.Light,RangedMode.Auto,27,19,.117f,50,1.9f,1.9f,2);
            Add("smg_modern","Тень · служебный ПП",RangedFamily.Smg,3,RangedAmmo.Light,RangedMode.Auto,23,21,.092f,58,1.4f,1.56f,3);
            Add("shotgun_pipe","Труба · кустарный",RangedFamily.Shotgun,0,RangedAmmo.Shell,RangedMode.Single,1,10,.64f,17,5.6f,1.42f,0,6);
            Add("shotgun_double","Клещи · двустволка",RangedFamily.Shotgun,1,RangedAmmo.Shell,RangedMode.Semi,2,12,.37f,20,5.1f,1.68f,1,7);
            Add("shotgun_pump","Затвор · помповый",RangedFamily.Shotgun,2,RangedAmmo.Shell,RangedMode.Semi,5,12,.72f,25,4.0f,1.92f,1,7);
            Add("shotgun_tactical","Караул · тактический",RangedFamily.Shotgun,3,RangedAmmo.Shell,RangedMode.Semi,6,11,.40f,23,4.2f,1.80f,2,7);
            Add("shotgun_assault","Вьюга · автоматика",RangedFamily.Shotgun,4,RangedAmmo.Shell,RangedMode.Auto,6,9,.315f,23,4.9f,2.2f,3,7);
            Add("rifle_semi","Просека · полуавтомат",RangedFamily.Rifle,0,RangedAmmo.Carbine,RangedMode.Semi,8,35,.325f,69,1.1f,1.68f,0);
            Add("rifle_surplus","Вахта · карабин",RangedFamily.Rifle,1,RangedAmmo.Carbine,RangedMode.Semi,10,39,.33f,77,1.08f,1.86f,1);
            Add("rifle_marksman","Веха · дальняя",RangedFamily.Rifle,2,RangedAmmo.Carbine,RangedMode.Semi,12,43,.42f,95,.65f,2.05f,2);
            Add("rifle_salvage","Пласт · штурмовая",RangedFamily.Rifle,3,RangedAmmo.Carbine,RangedMode.Auto,22,28,.148f,68,1.9f,2.14f,2);
            Add("rifle_issued","Контур · штурмовая",RangedFamily.Rifle,4,RangedAmmo.Carbine,RangedMode.Auto,26,31,.134f,82,1.42f,2.06f,3);
            Add("sniper_field","Даль · дозорная",RangedFamily.Sniper,0,RangedAmmo.Precision,RangedMode.Single,4,83,1.05f,126,.36f,2.25f,2);
            Add("sniper_heavy","Камертон · тяжёлая",RangedFamily.Sniper,1,RangedAmmo.Precision,RangedMode.Single,3,111,1.36f,155,.25f,2.74f,3);
            Add("mg_salvage","Зола · пулемёт",RangedFamily.MachineGun,0,RangedAmmo.Carbine,RangedMode.Auto,36,24,.134f,61,2.78f,2.48f,2);
            Add("mg_heavy","Гранит · пулемёт",RangedFamily.MachineGun,1,RangedAmmo.Carbine,RangedMode.Auto,54,29,.122f,76,2.2f,3.05f,3);
            Add("mg_rotor","Метель · роторный",RangedFamily.MachineGun,2,RangedAmmo.Carbine,RangedMode.Auto,62,18,.065f,61,3.1f,3.45f,3);
            Add("bow_hunt","Лещина · охотничий лук",RangedFamily.Bow,0,RangedAmmo.Arrow,RangedMode.Charge,1,45,.68f,58,1.2f,.43f,0,charge:.65f);
            Add("bow_compound","Сучок · блочный лук",RangedFamily.Bow,1,RangedAmmo.Arrow,RangedMode.Charge,1,62,.72f,77,.86f,.52f,1,charge:.85f);
            Add("crossbow_field","Упор · арбалет",RangedFamily.Crossbow,0,RangedAmmo.Arrow,RangedMode.Single,1,57,.69f,68,.93f,1.36f,1);
            Add("crossbow_mini","Щепка · мини-арбалет",RangedFamily.Crossbow,1,RangedAmmo.Arrow,RangedMode.Single,1,32,.43f,43,1.46f,.77f,0);
            Add("nail_driver","Гвоздь · гвоздомёт",RangedFamily.Nail,0,RangedAmmo.Nail,RangedMode.Semi,12,15,.20f,28,2.25f,1.08f,0);
            Add("harpoon_line","Якорь · гарпун",RangedFamily.Harpoon,0,RangedAmmo.Harpoon,RangedMode.Single,1,66,.89f,59,1.12f,1.42f,1);
            Add("blowpipe_reed","Камыш · духовая трубка",RangedFamily.Blowpipe,0,RangedAmmo.Dart,RangedMode.Single,1,17,.49f,30,1.54f,.52f,0);
            Add("launcher_thumper","Колокол · тяжёлая установка",RangedFamily.Launcher,0,RangedAmmo.Charge,RangedMode.Single,1,95,1.4f,43,3.2f,2.38f,3);
            Add("launcher_rocket","Заря · тяжёлая установка",RangedFamily.Launcher,1,RangedAmmo.Charge,RangedMode.Single,1,122,1.9f,59,2.9f,2.77f,3);
            Add("launcher_guided","Звезда · сигнальная установка",RangedFamily.Launcher,2,RangedAmmo.Charge,RangedMode.Single,1,137,2.3f,62,2.7f,3.03f,3);
            Add("fire_projector","Горн · огнемёт",RangedFamily.FireProjector,0,RangedAmmo.Fuel,RangedMode.Auto,25,13,.104f,13,4.1f,2.42f,3);
            return a.ToArray();
        }

        internal static bool TryGet(int item,out RangedItem weapon)
        {
            int at=item-FirstWeapon;
            if(at>=0 && at<Weapons.Length){weapon=Weapons[at];return true;}
            weapon=default;return false;
        }
        internal static bool IsWeapon(int item)=>item>=FirstWeapon && item<FirstWeapon+Weapons.Length;
        internal static bool IsAmmo(int item)=>item>=FirstAmmo && item<FirstWeapon;
        internal static RangedAmmo AmmoKind(int item)=>IsAmmo(item)?(RangedAmmo)(item-FirstAmmo):RangedAmmo.None;
        internal static int AmmoCapacity(int item)=>AmmoKind(item) switch {
            RangedAmmo.Light=>180,RangedAmmo.Carbine=>210,RangedAmmo.Heavy=>72,RangedAmmo.Shell=>55,RangedAmmo.Precision=>36,
            RangedAmmo.Arrow=>56,RangedAmmo.Nail=>130,RangedAmmo.Harpoon=>22,RangedAmmo.Dart=>64,RangedAmmo.Charge=>12,
            RangedAmmo.Fuel=>125,_=>int.MaxValue
        };
        internal static int CarriedLimit(int item)=>IsWeapon(item)||(item>=WeaponEnd&&Supplies.Unique(item))?1:AmmoCapacity(item);
        internal static string[] AppendNames(string[] legacy,bool codes)
        {
            int n=legacy.Length;
            string[] survival=codes
                ? new[]{"leather","bone","raw_meat","cooked_meat","trophy_head","berries","bone_knife","stove","backpack","stone_knife","campfire","roast","field_mask","respirator","glass_flask","scp714"}
                : new[]{"Кожа","Кость","Сырое мясо","Жареное мясо","Трофейная голова","Ягоды","Костяной нож","Полевая печка","Простой рюкзак","Каменный нож","Костёр","Мясо на углях","Полевая маска","Усиленный респиратор","Стеклянная колба","SCP-714 · Нефритовое кольцо"};
            var all=new string[n+AmmoTypes+Weapons.Length+survival.Length];
            Array.Copy(legacy,all,n);
            Array.Copy(codes?AmmoCodes:AmmoNames,0,all,n,AmmoTypes);
            for(int i=0;i<Weapons.Length;i++)all[n+AmmoTypes+i]=codes?Weapons[i].Code:Weapons[i].Label;
            Array.Copy(survival,0,all,n+AmmoTypes+Weapons.Length,survival.Length);
            return all;
        }
        internal static void EnsureStorage(ExpeditionSave state)
        {
            if(state.pack==null || state.pack.Length<Supplies.Id.Length)Array.Resize(ref state.pack,Supplies.Id.Length);
            if(state.rangedLoaded==null || state.rangedLoaded.Length<Supplies.Id.Length)Array.Resize(ref state.rangedLoaded,Supplies.Id.Length);
        }
        internal static void Restore(ExpeditionSave state)
        {
            EnsureStorage(state);
            for(int i=FirstAmmo;i<FirstWeapon+Weapons.Length;i++){
                state.pack[i]=Mathf.Clamp(state.pack[i],0,CarriedLimit(i));
                state.rangedLoaded[i]=TryGet(i,out var weapon) && state.pack[i]>0?Mathf.Clamp(state.rangedLoaded[i],0,weapon.Capacity):0;
            }
        }
        internal static int RoundsPerPickup(int ammo)=>AmmoKind(ammo) switch {
            RangedAmmo.Light=>14,RangedAmmo.Carbine=>19,RangedAmmo.Heavy=>8,RangedAmmo.Shell=>6,RangedAmmo.Precision=>5,
            RangedAmmo.Arrow=>8,RangedAmmo.Nail=>18,RangedAmmo.Harpoon=>3,RangedAmmo.Dart=>7,RangedAmmo.Charge=>1,RangedAmmo.Fuel=>15,_=>0
        };

        internal static RangedItem PickForLoot(System.Random random)
        {
            int roll=random.Next(100);
            int tier=roll<42?0:roll<75?1:roll<96?2:3;
            int n=0;
            RangedItem selected=default;
            foreach(var weapon in Weapons)if(weapon.DropTier==tier && random.Next(++n)==0)selected=weapon;
            return selected;
        }
    }
}
