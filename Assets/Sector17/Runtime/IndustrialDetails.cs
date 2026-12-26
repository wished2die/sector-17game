using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        internal Transform Round(Transform root, Vector3 center, Vector3 size, Material finish)
        {
            return Facet(root, "Литой корпус", center, size, finish, profile: oval).transform;
        }

        internal Transform Cone(Transform root, Vector3 center, Vector3 size, Material finish)
        {
            return Facet(root, "Конус", center, size, finish, profile: taper).transform;
        }

        internal void Cable(Transform parent, Vector3 a, Vector3 b, float drop, float width, Material material)
        {
            Vector3 last = a;
            for (int i = 1; i <= 8; i++)
            {
                float t = i / 8f;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (4 * drop * t * (1 - t));
                Pipe(parent, last, p, width, material);
                last = p;
            }
        }

        internal void Wheel(Transform parent, Vector3 pos, float radius, Material material)
        {
            var hub = Group(parent, "Вентиль", pos);
            Vector3 previousPoint = Vector3.up * radius;
            for (int i = 1; i <= 16; i++)
            {
                float a = i * Mathf.PI / 8;
                var point = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * radius;
                Pipe(hub, previousPoint, point, radius * .15f, material);
                if (i % 4 == 0) Pipe(hub, point, Vector3.forward * .04f, radius * .11f, material);
                previousPoint = point;
            }
            Pipe(hub, Vector3.back * .06f, Vector3.forward * .2f, radius * .31f, Metal);
        }

        internal void WarningBand(Transform parent, Vector3 pos, float width, int count)
        {
            var band = Group(parent, "Предупредительная полоса", pos);
            float period = width / count;
            Box(band, "Эмаль", Vector3.zero, new Vector3(width + .05f, .16f, .035f), Rubber);
            for (int i = 0; i < count; i++)
                Box(band, "Насечка", new Vector3((i + .5f) * period - width * .5f, 0, -.024f),
                    new Vector3(period * .34f, .15f, .019f), Amber).transform.localRotation = Quaternion.Euler(0, 0, -31);
        }

        internal void Arch(Transform root, Vector3 center, float halfWidth, float ceiling, Material material)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = side * halfWidth;
                Box(root, "Силовая рама", center + new Vector3(edge, (ceiling - .6f) * .5f, 0),
                    new Vector3(.21f, ceiling - .6f, .29f), material);
                Box(root, "Скос", center + new Vector3(edge - side * .30f, ceiling - .34f, 0),
                    new Vector3(.21f, .91f, .29f), material).transform.localRotation = Quaternion.Euler(0, 0, side * 45);
                Box(root, "Обойма", center + new Vector3(edge, .54f, 0), new Vector3(.27f, .21f, .36f), Amber);
            }
            Box(root, "Ригель", center + new Vector3(0, ceiling - .04f, 0), new Vector3(halfWidth * 2 - 1.10f, .21f, .29f), material);
        }

        internal Light TitleAirlock(Transform parent)
        {
            var door = Group(parent, "Аварийный шлюз", new Vector3(2.26f, 0, 5.85f));
            door.localRotation = Quaternion.Euler(0, 18, 0);
            Material oxide = Paint("#924431", .83f);
            Material worn = Paint("#707971", .87f);
            Material warning = Paint("#FC4B1D", .05f, 2.2f);
            Box(door, "Простенок", new Vector3(0, 1.74f, .25f), new Vector3(3.83f, 3.64f, .55f), Beam);
            Box(door, "Кессон", new Vector3(0, 1.53f, -.072f), new Vector3(2.52f, 3.04f, .23f), Rubber);
            Box(door, "Бронеплита", new Vector3(0, 1.47f, -.17f), new Vector3(2.22f, 2.94f, .21f), oxide);
            Arch(door, new Vector3(0, 0, -.34f), 1.28f, 3.03f, worn);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .97f;
                Box(door, "Уплотнитель", new Vector3(x, 1.41f, -.306f), new Vector3(.053f, 2.74f, .06f), Beam);
                for (int i = 0; i < 4; i++)
                    Box(door, "Гидрозатвор", new Vector3(x, .41f + i * .65f, -.37f), new Vector3(.36f, .115f, .14f), Metal);
                Pipe(door, new Vector3(side * 1.53f, -.21f, -.27f), new Vector3(side * 1.53f, 3.57f, -.27f), .22f, worn);
                for (int i = 0; i < 6; i++)
                    Facet(door, "Хомут", new Vector3(side * 1.53f, .35f + .56f * i, -.27f),
                        new Vector3(.29f, .105f, .29f), Beam);
            }

            WarningBand(door, new Vector3(0, .28f, -.315f), 1.55f, 9);
            WarningBand(door, new Vector3(0, 2.59f, -.315f), 1.55f, 9);
            Box(door, "Щит", new Vector3(0, 2.01f, -.285f), new Vector3(1.33f, .97f, .09f), Beam);
            Sign(door, "17", new Vector3(0, 2.01f, -.34f), .279f, new Color(.86f, .85f, .68f));
            Wheel(door, new Vector3(-.14f, 1.01f, -.54f), .34f, Amber);
            Rosette(door,new Vector3(-.14f,1.01f,-.6f),.247f,true);
            Chain(door,new Vector3(-1.72f,3.54f,-.59f),2.14f);
            Box(door, "Блокировка", new Vector3(.57f, .98f, -.36f), new Vector3(.26f,.49f,.17f), Rubber);
            Box(door, "Кнопка", new Vector3(.57f, 1.06f, -.46f), new Vector3(.149f,.083f,.028f), Red);
            Box(door, "Световой пост", new Vector3(0, 3.27f, -.28f), new Vector3(1.68f,.27f,.26f), Metal);
            Box(door, "Лампа", new Vector3(0, 3.24f, -.422f), new Vector3(1.40f,.105f,.068f), warning);
            for (int i = -3; i <= 3; i++)
                Box(door, "Решётка", new Vector3(i * .18f, 3.25f, -.47f), new Vector3(.027f,.22f,.035f), Beam);
            Cable(door, new Vector3(-1.88f, 3.46f, -.52f), new Vector3(-.12f, 3.47f, -.51f), .36f, .034f, Rubber);
            Cable(door, new Vector3(-1.88f, 3.49f, -.46f), new Vector3(-.79f, 3.47f, -.52f), .61f, .048f, Rubber);
            for (int i = 0; i < 6; i++)
                Box(door, "Указатель", new Vector3((i - 2.5f) * .34f, .024f, -1.02f),
                    new Vector3(.185f, .035f, .53f), Amber).transform.localRotation = Quaternion.Euler(0, 38, 0);
            Lamp(door, new Vector3(-1.44f, 1.17f, -1.47f), new Color(.38f, .67f, .72f), 5, 1.8f);
            return Lamp(door, new Vector3(.05f, 2.99f, -.94f), new Color(1,.24f,.07f), 6, 3.4f, true);
        }

        internal void CreateHand(Transform root, out Transform socket)
        {
            // DressViewArm builds both hands after registration. Props only attach once.
            Group(root,"D-class forearm",Vector3.zero);
            socket=Group(root,"Right equipment socket",new Vector3(0,0,.107f));
            socket.localRotation=Quaternion.Euler(-5,-15,-9);
            PrepareHandRenderers(root);
        }

        // The equipment socket and the item studio share this forward-facing (+Z) shell.
        internal GameObject FlashlightBody(Transform parent)
        {
            // Paint's third argument is emission, not metallic. Off-state housing
            // is ordinary reflective material; the attached spot provides the beam.
            var leather=Paint("#28262A",.45f,0f,Stock.Rubber);
            var brass=Paint("#BF7834",.52f,0f);
            var enamel=Paint("#ECC126",.38f,0f,Stock.Enamel);
            var rim=Paint("#747168",.61f,0f);
            var lens=Paint("#BEC9B8",.16f,0,Stock.Enamel);
            var indicator=Paint("#678B75",.30f);

            void Ring(float z,float length,float width,Material finish)
            {
                Facet(parent,"Кольцо корпуса",new Vector3(0,0,z),new Vector3(width,length,width),finish)
                    .transform.localRotation=Quaternion.Euler(90,0,0);
            }

            Ring(.02f,.344f,.127f,enamel);
            Ring(-.132f,.032f,.137f,leather);
            Ring(-.115f,.014f,.135f,brass);
            Ring(.088f,.024f,.145f,leather);
            Ring(.114f,.04f,.16f,enamel);
            Ring(.168f,.114f,.199f,enamel);
            Ring(.197f,.018f,.207f,brass);
            Ring(.22f,.042f,.212f,leather);
            Ring(.238f,.012f,.211f,rim);
            Ring(.246f,.013f,.18f,lens);
            Ring(-.149f,.009f,.112f,rim);
            Ring(-.155f,.008f,.087f,leather);
            Ring(-.16f,.008f,.054f,brass);
            Ring(.152f,.008f,.204f,rim);
            for(int i=0;i<6;i++)
            {
                float t=i*Mathf.PI/3;
                var pin=new Vector3(.047f*Mathf.Cos(t),.047f*Mathf.Sin(t),-.155f);
                Pipe(parent,pin,pin+Vector3.forward*.014f,.009f,brass);
            }
            for(int i=0;i<16;i++)
            {
                var fin=Group(parent,"Рифление",Vector3.zero);
                fin.localRotation=Quaternion.Euler(0,0,i*22.5f);
                Box(fin,"Защитное ребро",new Vector3(0,.098f,.169f),new Vector3(.012f,.009f,.04f),i%4==0?leather:brass);
                if(i%2==1)
                    Box(fin,"Накладка",new Vector3(0,.061f,-.012f),new Vector3(.011f,.008f,.151f),leather);
            }
            Box(parent,"Блок питания",new Vector3(0,.064f,.028f),new Vector3(.057f,.031f,.113f),leather);
            Box(parent,"Выключатель",new Vector3(0,.083f,.002f),new Vector3(.032f,.015f,.046f),brass);
            for(int i=0;i<3;i++)
                Box(parent,"Зубец",new Vector3(0,.091f,i*.011f-.011f),new Vector3(.031f,.004f,.003f),rim);
            return Box(parent,"Индикатор питания",new Vector3(0,.081f,.056f),new Vector3(.028f,.005f,.016f),indicator);
        }

        internal GameObject Flashlight(Transform root,out Transform socket,bool lamp=true)
        {
            CreateHand(root,out socket);
            if(!lamp) return null;
            var indicator=FlashlightBody(socket);
            PrepareHandRenderers(socket);
            return indicator;
        }

        static void PrepareHandRenderers(Transform root)
        {
            foreach(var renderer in root.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.gameObject.layer=11;
            }
        }
    }
}
