using UnityEngine;
using Random = System.Random;

namespace Sector17
{
    internal sealed partial class Interior
    {
        static readonly string[] StoreDrops = { "kit", "food", "scrap", "bandage", "scrap", "food", "serum", "cell" };

        internal int StorePlan(Vector2Int cell) => cell == Vector2Int.zero ? 0 :
            (int)(WorldLayout.Hash(interiorSeed,cell.x,cell.y,294) % (uint)StoreType.Length);

        void Strip(Transform parent,Vector3 position,Vector3 size)
        {
            var strip = art.Box(parent,"Люминесцентная лампа",position,size,lightsOn?art.White:art.Beam);
            strips.Add(strip.GetComponent<MeshRenderer>());
        }

        void DressStore(Transform block,Vector2Int cell, int display)
        {
            var blue = art.Paint("#254C78",.38f);
            var gold = art.Paint("#DEA93C",.37f);
            var banner = IndustrialArt.Group(block,"Подвесная вывеска",new Vector3(4.41f,3.35f,0));
            banner.localRotation = Quaternion.Euler(0,90,0);
            art.Box(banner,"Поле",Vector3.zero,new Vector3(4.55f,.81f,.19f),blue);
            art.Box(banner,"Кант",new Vector3(0,-.415f,0),new Vector3(4.56f,.103f,.21f),gold);
            art.Box(banner,"Маркер",new Vector3(1.86f,0,0),new Vector3(.80f,.83f,.22f),gold);
            string label = StoreType[display].ToUpperInvariant();
            for(int side=-1;side<=1;side+=2)
            {
                art.Pipe(banner,new Vector3(side*1.93f,.41f,0),new Vector3(side*1.93f,1.31f,0),.052f,art.Beam);
                IndustrialArt.Sign(banner,label,new Vector3(-.34f,.02f,side*.112f),.103f,Color.white,side==-1?0:180);
                IndustrialArt.Sign(banner,(display+1).ToString("00"),new Vector3(1.86f,.02f,side*.129f),.088f,Color.white,side==-1?0:180);
                art.Box(block,"Балка",new Vector3(side*3.48f,4.35f,0),new Vector3(.31f,.42f,14),art.Beam);
                art.Truss(block,new Vector3(side*3.48f,3.86f,0),13.92f,90);
                art.Pipe(block,new Vector3(-6.99f,4.18f,side*2.9f),new Vector3(6.99f,4.18f,side*2.9f),.12f,art.Amber);
                art.Box(block,"Направляющая",new Vector3(0,4.19f,side*3.33f),new Vector3(14,.14f,.38f),art.Concrete);
                Strip(block,new Vector3(0,4.09f,side*3.33f),new Vector3(6.43f,.074f,.23f));
                art.Box(block,"Разметка",new Vector3(0,.009f,side*1.31f),new Vector3(13.9f,.016f,.068f),gold);
                art.Box(block,"Охранная полоса",new Vector3(0,.01f,side*1.42f),new Vector3(13.9f,.017f,.089f),blue);
                var light = art.Lamp(block,new Vector3(0,3.82f,side*3.33f),
                    side>0?new Color(.97f,.84f,.63f):new Color(.73f,.84f,.89f),11f,3.77f);
                light.enabled = lightsOn;
                lights.Add(light);
                PropAudioBinder.Bind(light.transform,RustPropAudioKind.Fluorescent,false,light);
            }
            Vector3 post = new Vector3(-6.48f,2.28f,6.42f);
            art.Box(block,"Колонна",post,new Vector3(.66f,4.62f,.66f),blue,true);
            art.Box(block,"Демпфер",post-Vector3.up*1.77f,new Vector3(.74f,1.02f,.74f),gold,true);
            IndustrialArt.Sign(block,cell.x+" / "+cell.y,post+Vector3.back*.34f,.053f,Color.white);
        }

        void StoreFixture(Transform block,Vector3 pos,int display,int side,int end,Random random)
        {
            var stand = IndustrialArt.Group(block,StoreType[display],pos);
            stand.localRotation = Quaternion.Euler(0, end>0?0:180,0);
            var canvas = art.Paint(side>0?"#89503E":"#3E6864",.55f);
            var cream = art.Paint("#ADA489");
            var yellow = art.Paint("#D6993E");
            var blue = art.Paint("#304F70");
            void Box(string label, float x,float y,float z,float w,float h,float d, Material mat,bool solid=false) =>
                art.Box(stand,label,new Vector3(x,y,z),new Vector3(w,h,d),mat,solid);
            void Cylinder(float x, float y, float z, float w, float h, Material mat) =>
                art.Facet(stand,"Деталь",new Vector3(x,y,z),new Vector3(w,h,w),mat);
            switch (display)
            {
                case 0:
                    Box("Кассовая стойка",0,.44f,0,3.18f,.89f,.85f,blue,true);
                    Box("Окантовка",0,.89f,0,3.28f,.12f,.93f,yellow);
                    Box("Лента",.57f,.97f,0,1.91f,.057f,.76f,art.Rubber);
                    Box("Регистратор",-1,1.15f,0,.81f,.39f,.64f,art.Metal);
                    Box("Дисплей",-1,1.42f,0,.67f,.24f,.2f,art.Beam);
                    Box("Строка",-1,1.43f,-.112f,.51f,.086f,.034f,art.Green);
                    Cylinder(-1.43f,1.62f,.31f,.062f,1.52f,art.Beam);
                    Box("Номер кассы",-1.43f,2.31f,.3f,.62f,.62f,.13f,yellow);
                    IndustrialArt.Sign(stand, ((side+1)+(end>0?1:2)).ToString(),new Vector3(-1.43f,2.31f,.22f),.097f,Color.white);
                    break;
                case 1:
                    Box("Фартук",0,1.16f,.45f,3.55f,2.32f,.11f,canvas,true);
                    Box("Столешница",0,.96f,0,3.56f,.1f,.91f,cream,true);
                    for (int i=-1;i<=1;i++)
                    {
                        Box("Тумба",i*1.14f,.44f,0,1.12f,.94f,.82f,art.Timber,true);
                        Box("Шкаф",i*1.14f,1.99f,.21f,1.12f,.72f,.42f,cream,true);
                        Box("Ручка",i*1.14f,.78f,-.436f,.36f,.058f,.064f,art.Beam);
                    }
                    Cylinder(-1.05f,1.116f,0,.45f,.24f,art.Metal);
                    Cylinder(.34f,1.04f,0,.45f,.064f,art.Beam);
                    break;
                case 2:
                case 4:
                    stand.localRotation *= Quaternion.Euler(0,random.Next(2)*90,0);
                    Box("Спинка",0,1.4f,.55f,3.44f,2.83f,.13f,display==4?blue:art.Metal,true);
                    for(int s=-1;s<=1;s+=2)
                        Box("Стойка стеллажа",s*1.71f,1.46f,-.5f,.107f,2.92f,.124f,art.Beam);
                    for (int level=0;level<4;level++)
                    {
                        float y = .28f + level * .78f;
                        Box("Полка",0,y,0,3.54f,.115f,1.18f,yellow,true);
                        for (int i=-1;i<2;i++)
                        {
                            if (random.Next(3)==0) continue;
                            if (display==4)
                            {
                                Box("Коробка",i*1.02f,y+.32f,0,.92f,.54f,.81f,i==0?cream:art.Timber);
                                Box("Стяжка",i*1.02f-.14f,y+.32f,0,.066f,.552f,.83f,art.Beam);
                                Box("Ярлык",i*1.02f+.185f,y+.37f,-.412f,.235f,.127f,.018f,i==0?blue:cream);
                            }
                            else Cylinder(i*1.08f,y+.295f,-.088f,.58f,.48f,i==1?art.Metal:canvas);
                        }
                    }
                    break;
                case 3:
                    Box("Диван",0,.32f,.11f,2.77f,.55f,1.08f,canvas,true);
                    Box("Спинка",0,.74f,.52f,2.83f,.83f,.33f,canvas,true);
                    for (int i=-1;i<=1;i+=2)
                    {
                        Box("Подлокотник",i*1.39f,.50f,.04f,.26f,.71f,1.13f,canvas,true);
                        Box("Подушка",i*.86f,.79f,.13f,.64f,.54f,.22f,cream);
                    }
                    Box("Ковёр",0,.014f,-.79f,3.54f,.023f,2.36f,art.Paint("#805E49"));
                    Cylinder(0,.27f,-1.23f,.18f,.51f,art.Timber);
                    Box("Стол",0,.54f,-1.23f,1.66f,.11f,.66f,art.Timber,true);
                    break;
                case 5:
                    Box("Стол кафе",0,.85f,0,2.16f,.12f,1.05f,cream,true);
                    for(int i=-1;i<=1;i+=2)
                    {
                        Box("Опора",i*.81f,.42f,0,.14f,.85f,.81f,art.Metal,true);
                        Cylinder(i*.53f,.95f,0,.35f,.078f,art.Concrete);
                        Cylinder(i*.37f,1.023f,.31f,.126f,.23f,canvas);
                        for (int j=-1;j<=1;j+=2)
                        {
                            Box("Сиденье",i*.68f,.47f,j*.97f,.54f,.12f,.54f,canvas,true);
                            Cylinder(i*.68f,.22f,j*.97f,.12f,.48f,art.Metal);
                            Box("Спинка",i*.68f,.77f,j*1.24f,.53f,.63f,.086f,canvas,true);
                        }
                    }
                    break;
                case 6:
                    Box("Каркас",0,.28f,0,2.19f,.46f,2.72f,art.Timber,true);
                    Box("Матрас",0,.56f,0,2.14f,.27f,2.61f,cream);
                    Box("Одеяло",0,.71f,-.42f,2.17f,.11f,1.78f,canvas,true);
                    Box("Изголовье",0,.66f,1.33f,2.23f,1.32f,.13f,art.Timber,true);
                    for (int i=-1;i<=1;i+=2)
                        art.Round(stand,new Vector3(i*.53f,.778f,.933f),new Vector3(.91f,.24f,.55f),cream);
                    break;
                default:
                    Box("Стойка",0,.28f,0,3.68f,.59f,1.02f,blue,true);
                    for (int i=-1;i<=1;i++)
                    {
                        float h = 1.73f + random.Next(5) * .17f;
                        Cylinder(i*1.27f,.67f,0,.53f,.13f,art.Beam);
                        Cylinder(i*1.27f,.31f+h*.5f,0,.078f,h-.59f,art.Beam);
                        art.Cone(stand,new Vector3(i*1.27f,h,0),new Vector3(.89f,.52f,.89f),i==1?cream:yellow);
                        Strip(stand,new Vector3(i*1.27f,h-.26f,0),new Vector3(.27f,.12f,.27f));
                    }
                    break;
            }
        }
    }
}
