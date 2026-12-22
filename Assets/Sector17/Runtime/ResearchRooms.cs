using UnityEngine;

namespace Sector17
{
    internal sealed partial class Interior
    {
        static readonly string[] Functions={"Медблок","Вычислительная","Спектрометрия","Хранилище"};
        bool Damaged(int row,int side)=>WorldLayout.Hash(interiorSeed,row,side,408)%4==0;

        void BuildWorkstation(Transform room,Vector3 p)
        {
            var desk=IndustrialArt.Group(room,"Рабочая станция",p);
            desk.localRotation=Quaternion.Euler(0,180,0);
            art.Box(desk,"Столешница",Vector3.zero,new Vector3(1.48f,.072f,.96f),art.Concrete);
            art.Box(desk,"Подставка",new Vector3(0,.14f,.13f),new Vector3(.21f,.24f,.16f),art.Metal);
            art.Box(desk,"Монитор",new Vector3(0,.41f,.09f),new Vector3(.92f,.54f,.17f),art.Rubber);
            art.Box(desk,"Люминофор",new Vector3(0,.41f,-.004f),new Vector3(.837f,.454f,.024f),art.Paint("#08271F",.05f,.26f));
            art.FoundationMark(desk,new Vector3(0,.445f,-.024f),.122f,art.Green);
            IndustrialArt.Sign(desk,"S C P    /    RAISA",new Vector3(0,.247f,-.024f),.024f,new Color(.42f,1,.69f));
            art.Box(desk,"Блок",new Vector3(.583f,.282f,.104f),new Vector3(.192f,.5f,.49f),art.Beam);
            art.Box(desk,"Дисковод",new Vector3(.583f,.43f,-.145f),new Vector3(.162f,.035f,.023f),art.Rubber);
            art.Box(desk,"Сеть",new Vector3(.61f,.33f,-.146f),new Vector3(.022f,.021f,.02f),art.Green);
            art.Box(desk,"Клавиатура",new Vector3(-.06f,.06f,-.288f),new Vector3(.62f,.048f,.237f),art.Rubber);
            for(int i=0;i<5;i++)
                art.Box(desk,"Клавиши",new Vector3(-.06f,.089f,-.37f+i*.042f),new Vector3(i==0?.23f:.584f,.017f,.034f),art.Metal);
            art.Round(desk,new Vector3(.394f,.067f,-.282f),new Vector3(.11f,.064f,.17f),art.Rubber);
            art.Cable(desk,new Vector3(-.1f,.12f,.29f),new Vector3(.64f,.35f,.38f),.1f,.014f,art.Rubber);
        }

        string DressResearchRoom(Transform room,int side,float far,int row,int department,Material trim)
        {
            int theme=(department+2*(row%2)+(side>0?1:0)+(interiorSeed&3))%4;
            int number=2*row+(side>0?2:1);
            bool ruined=Damaged(row,side) || number==13;
            RoomFunctions[number-1]=Functions[theme];
            RoomDamage[number-1]=ruined;
            RoomAccess[row]=department;
            var wall=IndustrialArt.Group(room,Functions[theme],new Vector3(far-side*.21f,0,0));
            wall.localRotation=Quaternion.Euler(0,90*side,0);
            var tile=art.Paint("#385769",.79f,0,Stock.Enamel);
            var blue=art.Paint("#51C7E4",.14f,1.3f);
            var pale=art.Paint("#ADBBB6",.78f,0,Stock.Enamel);
            void B(string name,float x,float y,float z,float w,float h,float d,Material m,bool solid=false)
                =>art.Box(wall,name,new Vector3(x,y,z),new Vector3(w,h,d),m,solid);
            B("Защитный пояс",0,1.19f,0,6.52f,.34f,.09f,trim);
            B("Шина",0,2.52f,-.046f,6.51f,.12f,.11f,art.Beam);
            IndustrialArt.Sign(wall,number.ToString("00"),new Vector3(2.64f,1.82f,-.082f),.21f,Color.white);
            IndustrialArt.Sign(wall,Functions[theme].ToUpperInvariant(),new Vector3(0,2.63f,-.31f),.079f,Color.white);
            if(theme==0)
            {
                for(int n=0;n<6;n++)B("Кафель",0,.16f+n*.315f,-.077f,4.87f,.30f,.045f,tile);
                for(int n=-7;n<=7;n++)B("Шов",n*.316f,.94f,-.103f,.014f,1.85f,.012f,art.Beam);
                B("Каталка",0,.74f,-.68f,2.08f,.13f,.83f,art.Metal,true);
                B("Обивка",0,.845f,-.68f,2.02f,.11f,.72f,art.Paint("#566660",.91f,0,Stock.Canvas));
                B("Подголовник",-.76f,.974f,-.68f,.4f,.16f,.61f,pale);
                foreach(int s in new[]{-1,1})
                {
                    B("Ножка",s*.73f,.39f,-.68f,.086f,.74f,.46f,art.Metal,true);
                    art.Round(wall,new Vector3(s*.73f,.1f,-.93f),new Vector3(.21f,.21f,.068f),art.Rubber);
                    B("Блок ЭКГ",s*1.7f,1.52f,-.24f,.8f,.65f,.4f,pale);
                    B("Экран",s*1.7f,1.54f,-.45f,.68f,.46f,.036f,art.Rubber);
                    B("Развёртка",s*1.7f,1.52f,-.474f,.56f,.013f,.01f,ruined?art.Beam:art.Green);
                }
                art.Pipe(wall,new Vector3(-.86f,3.04f,-.88f),new Vector3(-.86f,2.44f,-.88f),.089f,art.Metal);
                art.Pipe(wall,new Vector3(-.86f,2.44f,-.88f),new Vector3(.12f,2.16f,-.78f),.08f,pale);
                art.Facet(wall,"Лампа",new Vector3(.12f,2.13f,-.78f),new Vector3(.67f,.17f,.67f),art.Metal);
                art.Facet(wall,"Отражатель",new Vector3(.12f,2.04f,-.78f),new Vector3(.56f,.04f,.56f),ruined?art.Beam:art.White);
            }
            else if(theme==1)
            {
                for(int j=-2;j<=2;j++)
                {
                    float x=j*.86f;
                    B("Сервер",x,1.17f,-.43f,.81f,2.34f,.71f,art.Rubber,true);
                    for(int i=0;i<8;i++)
                    {
                        B("Кассета",x,.24f+i*.26f,-.79f,.714f,.225f,.077f,art.Beam);
                        B("Порт",x-.17f,.25f+i*.26f,-.836f,.24f,.032f,.037f,ruined?art.Metal:(i+j)%5==0?art.Amber:blue);
                    }
                    art.Cable(wall,new Vector3(x,2.28f,-.46f),new Vector3(x+.68f,3.02f,-1.03f),.39f,.045f,art.Rubber);
                }
                for(int s=-1;s<=1;s+=2)
                {
                    B("Профиль",s*2.23f,1.32f,-1,.085f,2.64f,.107f,art.Metal,true);
                    if(!ruined || s<0)B("Стеклянный экран",s*1.11f,1.32f,-1,2.21f,2.62f,.035f,art.LabGlass(0),true);
                }
                B("Подсветка",0,.098f,-1.06f,4.56f,.083f,.076f,ruined?art.Red:blue);
                if(!ruined)lights.Add(art.Lamp(wall,new Vector3(0,.51f,-1.34f),new Color(.19f,.72f,1),4.6f,1.79f));
            }
            else if(theme==2)
            {
                B("Оптический стол",0,.84f,-.62f,4.12f,.19f,.82f,pale,true);
                for(int j=-1;j<=1;j++)
                {
                    float x=j*1.37f;
                    B("Тумба",x,.42f,-.57f,.73f,.84f,.69f,art.Metal,true);
                    B("Стойка",x,1.29f,-.55f,.09f,.76f,.09f,art.Beam);
                    art.Pipe(wall,new Vector3(x,1.61f,-.55f),new Vector3(x+.26f,1.36f,-.69f),.18f,pale);
                    art.Facet(wall,"Кювета",new Vector3(x+.25f,1.04f,-.68f),new Vector3(.22f,.19f,.22f),j==0?art.Green:art.LabGlass(0));
                    art.Cable(wall,new Vector3(x,1.49f,-.51f),new Vector3(x-.53f,2.52f,-.14f),.47f,.034f,art.Rubber);
                }
            }
            else
            {
                for(int j=-2;j<=2;j++)
                {
                    float x=j*.93f;
                    B("Архив",x,1.12f,-.4f,.895f,2.24f,.68f,art.Metal,true);
                    for(int i=0;i<4;i++)
                    {
                        float z=ruined && (j+i)%3==0?-1.03f:-.77f;
                        B("Картотека",x,.33f+i*.52f,z,.81f,.46f,.14f,art.Beam);
                        B("Ярлык",x,.43f+i*.52f,z-.076f,.31f,.092f,.021f,pale);
                        B("Скоба",x,.28f+i*.52f,z-.108f,.29f,.056f,.063f,art.Metal);
                    }
                }
            }
            if(ruined)
            {
                var corner=new Vector3(side*5.04f,0,-2.91f);
                Leak(room,corner,3.01f);
                art.Box(room,"Провал потолка",corner+new Vector3(side*.5f,3.016f,.34f),new Vector3(2.1f,.09f,1.23f),art.Rubber);
                art.Box(room,"Сорванная панель",corner+new Vector3(-.2f,2.59f,.24f),new Vector3(1.28f,.09f,.73f),pale)
                    .transform.localRotation=Quaternion.Euler(31,13,-32);
                for(int j=0;j<13;j++)
                {
                    var p=corner+new Vector3(side*(j%5)*.51f,.11f+(j%3)*.07f,(j%4)*.154f);
                    art.Box(room,"Обломок",p,new Vector3(.59f,.27f,.47f),j%3==0?tile:art.Concrete,true)
                        .transform.localRotation=Quaternion.Euler(j*21,j*42,17);
                }
                for(int j=0;j<7;j++)
                    art.Box(room,"Лист",new Vector3(side*(4+j*.48f),.022f+j*.001f,.44f*Mathf.Sin(j*7)),new Vector3(.2f,.007f,.29f),pale)
                        .transform.localRotation=Quaternion.Euler(0,j*67,0);
            }
            return Functions[theme];
        }

        void Leak(Transform holder,Vector3 origin,float height)
        {
            var t=IndustrialArt.Group(holder,"Протечка",origin);
            var moss=art.Paint("#36432B",.87f,0,Stock.Field);
            art.Facet(t,"Затопленный пол",new Vector3(0,.018f,0),new Vector3(2.93f,.024f,1.68f),art.LabGlass(2));
            art.Facet(t,"Лужа",new Vector3(.72f,.016f,.64f),new Vector3(1.74f,.022f,1.28f),art.LabGlass(2));
            art.Pipe(t,new Vector3(0,height-.34f,0),new Vector3(0,height,0),.21f,art.Metal);
            art.Pipe(t,new Vector3(0,height-.34f,0),new Vector3(0,.042f,0),.026f,art.LabGlass(0));
            for(int j=-1;j<=1;j++)
            {
                var p=new Vector3(.38f*j,height,.2f*j);
                for(int i=0;i<5;i++)
                {
                    var q=p+new Vector3(.11f*Mathf.Sin(i+j),-.38f-.09f*j,.062f*Mathf.Cos(i*4));
                    art.Pipe(t,p,q,.039f,moss);
                    art.Round(t,q+Vector3.right*.073f,new Vector3(.25f,.055f,.14f),art.Pine)
                        .localRotation=Quaternion.Euler(i*13,j*32,42*Mathf.Sin(j+i));
                    p=q;
                }
            }
        }
    }
}
