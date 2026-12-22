using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        internal void Exhibit(Transform pedestal, string code, Material accent)
        {
            var top = Group(pedestal, "Экспонат", Vector3.up * .86f);
            var brass = Paint("#B88A49", .27f);
            var paper = Paint("#C7BFA5", .42f);
            var lens = Paint("#75C0BA", .12f, .43f);
            var enamel = Paint("#8C3A2D", .5f);
            var steel = Paint("#97A3A6", .41f);
            switch (code)
            {
                case "063":
                    Pipe(top, new Vector3(-.29f,.07f,.04f), new Vector3(.26f,.12f,-.08f), .069f, lens);
                    Box(top, "Щетина", new Vector3(.21f,.16f,-.072f), new Vector3(.12f,.064f,.063f), paper);
                    break;
                case "077":
                case "141":
                    Box(top, "Переплёт", new Vector3(0,.045f,0), new Vector3(.61f,.07f,.46f), enamel);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Box(top, "Лист", new Vector3(side * .142f,.10f,0), new Vector3(.273f,.044f,.43f), paper)
                            .transform.localRotation = Quaternion.Euler(0,0,side * 9);
                        for (int i = 0; i < 6; i++)
                            Box(top, "Строка", new Vector3(side * .148f,.126f,i * .043f - .123f),
                                new Vector3(.17f,.005f,.012f), code == "077" ? Red : Beam)
                                .transform.localRotation = Quaternion.Euler(0,0,side * 9);
                    }
                    break;
                case "090":
                case "167":
                    var cube = Box(top, "Ядро", new Vector3(0,.38f,0), Vector3.one * .4f, code == "090" ? Rubber : paper);
                    cube.transform.localRotation = Quaternion.Euler(22,33,19);
                    for (int i = -1; i <= 1; i++)
                    {
                        Box(cube.transform, "Паз", new Vector3(i * .25f,0,-.51f), new Vector3(.027f,1,.024f), accent);
                        Box(cube.transform, "Паз", new Vector3(i * .25f,.51f,0), new Vector3(.027f,.024f,1), accent);
                    }
                    break;
                case "094":
                case "233":
                    var core = new Vector3(0,.52f,0);
                    Round(top, core, Vector3.one * .48f, code == "094" ? Paint("#020204", 0) : brass);
                    Orbit(top, core, .31f, .015f, code == "094" ? Red : lens, 65);
                    Orbit(top, core, .34f, .018f, steel, -31);
                    break;
                case "117":
                case "287":
                    var blade = Group(top, "Клинок", new Vector3(-.19f,.104f,0));
                    blade.localRotation = Quaternion.Euler(0, 0, -39);
                    Pipe(blade, Vector3.down * .09f, Vector3.up * .18f,.077f, Timber);
                    Box(blade, "Гарда", Vector3.up * .19f, new Vector3(.27f,.04f,.072f), brass);
                    Cone(blade, Vector3.up * .46f, new Vector3(.146f,.55f,.071f), code == "287" ? enamel : steel);
                    break;
                case "158":
                case "212":
                    var steelArm = new Vector3(.235f,.68f,.155f);
                    Pipe(top, new Vector3(.235f,0,.155f), steelArm, .087f, steel);
                    Pipe(top, steelArm, new Vector3(0,.47f,-.07f), .086f, steel);
                    Round(top, steelArm, Vector3.one * .148f, brass);
                    Cone(top, new Vector3(0,.376f,-.07f), new Vector3(.14f,.22f,.14f), Metal).localRotation = Quaternion.Euler(180,0,0);
                    Facet(top, "Лоток", new Vector3(0,.054f,0), new Vector3(.48f,.10f,.48f), Beam);
                    Round(top, new Vector3(0,.15f,0), new Vector3(.18f,.16f,.18f), code == "158" ? Green : Red);
                    break;
                case "159":
                    Pipe(top, Vector3.zero, Vector3.up * .46f,.073f,Beam);
                    Box(top, "Вывеска", Vector3.up * .48f, new Vector3(.75f,.39f,.091f), Rubber);
                    Sign(top, "OPEN", new Vector3(0,.48f,-.05f), .055f,new Color(.83f,.34f,.23f));
                    break;
                case "170":
                case "195":
                    Facet(top, "Флакон", Vector3.up * .22f, new Vector3(.26f,.44f,.26f), code == "170" ? lens : enamel);
                    Facet(top, "Горлышко", Vector3.up * .47f, new Vector3(.126f,.18f,.126f), Beam);
                    Facet(top, "Пломба", Vector3.up * .57f, new Vector3(.144f,.087f,.144f), brass);
                    Facet(top, "Этикетка", Vector3.up * .24f, new Vector3(.272f,.15f,.272f), paper);
                    break;
                case "179":
                    Round(top, new Vector3(0,.34f,.1f), new Vector3(.63f,.60f,.137f), steel)
                        .localRotation = Quaternion.Euler(32,0,0);
                    Pipe(top, Vector3.zero, new Vector3(0,.34f,.1f), .081f, Metal);
                    Pipe(top, new Vector3(0,.34f,.1f), new Vector3(0,.51f,-.15f), .041f, Beam);
                    Round(top, new Vector3(0,.51f,-.15f), Vector3.one * .087f, Red);
                    break;
                case "183":
                    for (int i = 0; i < 3; i++)
                    {
                        var center = new Vector3(.2f * (i - 1),.177f,0);
                        Facet(top,"Катушка",center,new Vector3(.151f,.35f,.151f),Metal);
                        for (int j = -2; j < 3; j++)
                            Facet(top,"Волокно",center + Vector3.up * (.045f * j),new Vector3(.19f,.034f,.19f),steel);
                    }
                    break;
                case "216":
                    Box(top, "Сейф", Vector3.up * .36f, new Vector3(.81f,.72f,.66f), Metal, true);
                    Box(top, "Створка", new Vector3(0,.36f,-.342f), new Vector3(.66f,.56f,.06f), Beam);
                    Wheel(top, new Vector3(.064f,.36f,-.431f), .136f, brass);
                    break;
                case "243":
                    for (int i = -1; i <= 1; i++)
                    {
                        var p = new Vector3(i * .19f,.156f,.06f * i);
                        Facet(top, "Элемент", p, new Vector3(.155f,.3f,.155f), Beam);
                        Facet(top, "Заряд", p + Vector3.up * .105f, new Vector3(.159f,.099f,.159f), Amber);
                        Facet(top, "Клемма", p + Vector3.up * .163f, new Vector3(.067f,.046f,.067f), steel);
                    }
                    break;
                case "259":
                case "301":
                    Vector3 last = Vector3.right * .24f;
                    for (int i = 1; i <= 32; i++)
                    {
                        float a = i * .52f;
                        var point = new Vector3(Mathf.Cos(a) * .24f, .019f * i, Mathf.Sin(a) * .24f);
                        Pipe(top,last,point,.041f,code == "259" ? brass : lens);
                        last = point;
                    }
                    break;
                case "268":
                    Round(top, new Vector3(0,.119f,.07f), new Vector3(.398f,.285f,.41f), accent);
                    Round(top, new Vector3(0,.053f,-.147f), new Vector3(.346f,.045f,.285f), accent);
                    break;
                case "288":
                    Orbit(top, new Vector3(.11f,.17f,.04f),.146f,.046f,brass,0);
                    Orbit(top, new Vector3(-.11f,.17f,-.04f),.146f,.046f,steel,47);
                    break;
                case "343":
                    BenchChair(top, Vector3.zero, Timber, .68f);
                    break;
                case "3008":
                    var arch = Group(top, "Макет входа", Vector3.zero);
                    arch.localScale = Vector3.one * .27f;
                    Portal(arch, Vector3.zero, Green);
                    break;
                case "155":
                case "261":
                case "294":
                case "914":
                    Box(top, "Автомат", Vector3.up * .49f, new Vector3(.82f,.98f,.54f), code == "261" ? enamel : Metal, true);
                    Box(top,"Лицевая панель",new Vector3(0,.52f,-.274f),new Vector3(.72f,.76f,.065f),Beam);
                    if (code == "914")
                    {
                        Wheel(top, new Vector3(0,.53f,-.41f), .219f, brass);
                        WarningBand(top, new Vector3(0,.14f,-.302f),.62f,4);
                    }
                    else
                    {
                        Box(top, "Монитор", new Vector3(-.076f,.72f,-.311f), new Vector3(.45f,.204f,.02f), lens);
                        for (int i = 0; i < 4; i++)
                            Box(top, "Клавиша", new Vector3(.25f,.78f-.078f*i,-.327f), new Vector3(.086f,.056f,.032f), i == 0 ? Red : paper);
                        Box(top, "Гнездо", new Vector3(-.04f,.29f,-.313f), new Vector3(.49f,.30f,.045f), Rubber);
                        if (code == "294") Facet(top, "Стакан", new Vector3(-.076f,.24f,-.35f), new Vector3(.16f,.19f,.16f), paper);
                    }
                    break;
            }
        }

        void Orbit(Transform parent, Vector3 center, float radius, float width, Material material, float tilt)
        {
            var pivot = Group(parent,"Кольцо",center);
            pivot.localRotation = Quaternion.Euler(tilt,0,0);
            Vector3 last = Vector3.right * radius;
            for (int i = 1; i <= 16; i++)
            {
                float a = Mathf.PI * i / 8;
                var point = new Vector3(Mathf.Cos(a),Mathf.Sin(a),0) * radius;
                Pipe(pivot,last,point,width,material);
                last = point;
            }
        }

        internal void BenchChair(Transform holder, Vector3 pos, Material surface, float scale = 1)
        {
            var chair = Group(holder, "Стул", pos);
            chair.localScale = Vector3.one * scale;
            Box(chair, "Сиденье", Vector3.up * .45f, new Vector3(.58f,.077f,.51f), surface);
            Box(chair, "Спинка", new Vector3(0,.69f,.223f), new Vector3(.58f,.51f,.076f), surface);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Pipe(chair, new Vector3(.24f*i,0,.21f*j), new Vector3(.21f*i,.45f,.19f*j),.052f,Beam);
        }
    }
}
