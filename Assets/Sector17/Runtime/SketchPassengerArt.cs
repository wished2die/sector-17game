using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Geometry built onto the same reusable stock template as the wheels and chassis.
    // Local +Z points forward. The dispatcher owns colliders/navigation and the camera link.
    internal static class SketchPassengerArt
    {
        internal static readonly Vector3 SeatedEye=new Vector3(-.84f,2.18f,-1.34f);
        internal static readonly Vector3 DoorPoint=new Vector3(1.24f,1.66f,3.24f);
        static Material glass;
        static readonly float[] rowZ={-2.57f,-1.39f,-.21f,.97f,2.15f};

        internal static void Build(IndustrialArt a,Transform parent,out Vector3 seat,out Vector3 door)
        {
            seat=SeatedEye;door=DoorPoint;
            new Carriage(a,parent).Assemble();
        }

        sealed class Carriage
        {
            const float floor=1.147f, outer=1.20f, crown=3.12f, sill=1.96f, header=2.76f;
            readonly IndustrialArt art;
            readonly Transform root;
            readonly Material body,band,steel,inside,panel,seatCloth,seatEdge,aisle,rubber,brass,baggage,lamp,glassPane;
            internal Carriage(IndustrialArt art,Transform parent)
            {
                this.art=art;root=parent;
                body=art.Paint("#57736C",.56f,.06f,Stock.Enamel);
                band=art.Paint("#BCAC88",.64f,.09f,Stock.Enamel);
                steel=art.Paint("#4A504A",.63f,.05f);
                inside=art.Paint("#B0A68A",.48f,.19f,Stock.Enamel);
                panel=art.Paint("#7F7761",.62f,.11f,Stock.Timber);
                seatCloth=art.Paint("#756057",.65f,.15f,Stock.Canvas);
                seatEdge=art.Paint("#948378",.62f,.16f,Stock.Canvas);
                aisle=art.Paint("#777462",.73f,.13f,Stock.Rubber);
                rubber=art.Paint("#343731",.62f,.07f,Stock.Rubber);
                brass=art.Paint("#969070",.61f,.13f);
                baggage=art.Paint("#675C47",.66f,.11f,Stock.Canvas);
                lamp=art.Paint("#E2D9AB",.49f,.65f,Stock.Enamel);
                if(glass==null){
                    var shader=Resources.Load<Shader>("Sector17/VehicleGlass");
                    if(shader!=null){glass=new Material(shader){name="Пыльные окна пассажирского вагона"};glass.SetColor("_Tint",new Color(.38f,.50f,.46f,.085f));}
                }
                glassPane=glass;
            }

            GameObject Box(string name,float x,float y,float z,float w,float h,float l,Material m)
                =>art.Box(root,name,new Vector3(x,y,z),new Vector3(w,h,l),m);
            void Bar(Vector3 a,Vector3 b,float diameter,Material m)=>art.Pipe(root,a,b,diameter,m);
            static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            void Pane(string name,float x,float y,float z,float w,float h,float yaw)
            {
                if(glassPane==null)return;
                var pane=GameObject.CreatePrimitive(PrimitiveType.Quad);
                pane.name=name;
                pane.transform.SetParent(root,false);
                pane.transform.localPosition=V(x,y,z);
                pane.transform.localRotation=Quaternion.Euler(0,yaw,0);
                pane.transform.localScale=V(w,h,1);
                pane.GetComponent<Collider>().enabled=false;
                var renderer=pane.GetComponent<MeshRenderer>();renderer.sharedMaterial=glassPane;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            }

            internal void Assemble()
            {
                Box("Пол пассажирского салона",0,floor-.011f,0,2.345f,.081f,8.52f,aisle);
                Box("Продольная дорожка",0,floor+.040f,-.18f,.76f,.039f,6.20f,panel);
                Box("Потолок салона",0,3.003f,0,2.15f,.083f,8.23f,inside);
                Box("Крыша вагона",0,crown,0,2.00f,.142f,8.62f,steel);
                for(int s=-1;s<=1;s+=2){
                    var lip=Box("Скат крыши",s*1.065f,3.043f,0,.36f,.118f,8.61f,steel);
                    lip.transform.localRotation=Quaternion.Euler(0,0,-s*24);
                    Side(s);
                    Racks(s);
                }

                for(int e=-1;e<=1;e+=2){
                    float z=e*4.14f;
                    Box("Торец вагона",0,2.09f,z,2.40f,1.90f,.155f,body);
                    Box("Резина межвагонного перехода",0,2.12f,e*4.24f,1.12f,1.80f,.17f,rubber);
                    Box("Закрытая дверь перехода",0,2.10f,e*4.33f,.751f,1.53f,.039f,steel);
                    Box("Смотровое стекло торца",0,2.36f,e*4.354f,.381f,.39f,.014f,rubber);
                    for(int s=-1;s<=1;s+=2){
                        Box("Торцевой поручень",s*.751f,2.07f,e*4.239f,.046f,.92f,.044f,brass);
                        Box("Габаритный знак",s*.841f,1.88f,e*4.224f,.132f,.109f,.046f,band);
                    }
                }
                Bulkhead(-3.17f);
                Bulkhead(2.78f);
                for(int i=0;i<rowZ.Length;i++){
                    if(i==rowZ.Length-1){
                        Seat(-1,rowZ[i],false,i);
                        Box("Сложенная дорожная тумба",.80f,1.49f,rowZ[i],.625f,.58f,.505f,panel);
                        Bag(.82f,1.83f,rowZ[i],false,7);
                    } else {
                        Seat(-1,rowZ[i],i!=0,i);
                        Seat(1,rowZ[i],i!=0,i+6);
                    }
                    var z=rowZ[i]+.22f;
                    Box("Плафон салона",0,2.943f,z,.429f,.126f,.287f,steel);
                    Box("Матовый рассеиватель",0,2.874f,z,.382f,.055f,.225f,lamp);
                }
                Box("Щит связи",.99f,2.00f,3.83f,.18f,.40f,.35f,steel);
                Box("Знак выхода",0,2.81f,2.715f,.43f,.168f,.031f,band);
                for(int i=0;i<4;i++)Box("Полоса тамбура",-.34f+i*.205f,floor+.049f,3.55f,.098f,.031f,.68f,rubber);
            }

            void Side(int s)
            {
                // Both side doors are real recesses, not a painted rectangle over the wall.
                for(int block=0;block<3;block++){
                    float a=block==0?-4.12f:block==1?-3.28f:3.72f;
                    float b=block==0?-3.86f:block==1?2.77f:4.13f;
                    float z=(a+b)*.5f,length=b-a;
                    Box("Нижняя обшивка вагона",s*outer,1.558f,z,.12f,.819f,length,body);
                    Box("Внутренняя обшивка",s*(outer-.091f),1.566f,z,.064f,.832f,length,panel);
                    Box("Окрашенная продольная полоса",s*(outer+.061f),1.895f,z,.020f,.115f,length,band);
                    Box("Подоконная накладка",s*(outer-.064f),1.961f,z,.182f,.071f,length,inside);
                }
                Box("Верхняя боковина",s*outer,2.887f,0,.137f,.272f,8.32f,body);
                Box("Верхняя внутренняя панель",s*(outer-.091f),2.870f,0,.062f,.241f,8.14f,inside);
                Box("Нижний фартук",s*outer,1.172f,0,.16f,.158f,8.60f,steel);
                for(int i=0;i<5;i++){
                    float center=rowZ[i]+.018f;
                    float left=center-.513f,right=center+.513f;
                    Box("Нижняя планка оконной рамы",s*outer,sill+.022f,center,.164f,.065f,1.096f,steel);
                    Box("Верхняя планка оконной рамы",s*outer,header-.017f,center,.164f,.065f,1.096f,steel);
                    Box("Стойка окна",s*outer,(sill+header)*.5f,left-.084f,.137f,.806f,.207f,body);
                    if(i==4)Box("Крайняя стойка окна",s*outer,(sill+header)*.5f,right+.044f,.137f,.806f,.154f,body);
                    if(i!=1 || s>0)Pane("Боковое стекло",s*(outer+.014f),(sill+header)*.5f,center,1.049f,.773f,s*90);
                    Box("Защёлка окна",s*(outer-.104f),2.044f,center-.195f,.062f,.087f,.215f,brass);
                    if(i==0||i==3){
                        Box("Кусок старой шторы",s*(outer-.11f),2.644f,left+.078f,.044f,.245f,.147f,seatEdge);
                        Box("Карниз",s*(outer-.071f),2.739f,center,.043f,.042f,1.064f,brass);
                    }
                }
                Box("Глухой простенок тамбура",s*outer,2.359f,3.922f,.137f,.816f,.422f,body);
                Box("Глухой задний простенок",s*outer,2.359f,-4.002f,.137f,.816f,.324f,body);
                Entry(s,3.242f,.925f);
                Entry(s,-3.573f,.596f);
                Bar(V(s*1.214f,1.12f,-2.86f),V(s*1.214f,.998f,2.86f),.044f,rubber);
            }

            void Entry(int s,float z,float w)
            {
                Box("Порог тамбура",s*1.236f,1.173f,z,.243f,.118f,w+.108f,steel);
                for(int i=0;i<2;i++)Box("Ступень тамбура",s*(1.249f+.042f*i),1.030f-.167f*i,z,.182f,.066f,w-.06f,steel);
                for(int side=-1;side<=1;side+=2){
                    float p=z+side*w*.5f;
                    Box("Стойка дверной ниши",s*outer,2.126f,p,.139f,1.932f,.087f,steel);
                    Bar(V(s*1.256f,1.39f,p+side*.053f),V(s*1.256f,2.38f,p+side*.031f),.049f,brass);
                }
                float x=s*(outer-.11f);
                Box("Низ раздвижной двери",x,1.644f,z,.066f,.933f,w-.099f,body);
                Box("Верх раздвижной двери",x,2.702f,z,.071f,.304f,w-.099f,body);
                Box("Перемычка двери",x,2.13f,z,.069f,.791f,.054f,steel);
                Pane("Стекло тамбура",x,(2.111f+2.55f)*.5f,z,w-.132f,.418f,s*90);
                Box("Ручка двери",s*(outer-.049f),1.904f,z-.125f,.043f,.133f,.070f,brass);
                Box("Плашка номера вагона",s*(outer+.052f),1.783f,z+.26f,.028f,.16f,.243f,band);
            }

            void Bulkhead(float z)
            {
                for(int s=-1;s<=1;s+=2){
                    Box("Перегородка тамбура",s*.780f,1.956f,z,.753f,1.555f,.091f,inside);
                    Box("Панель перегородки",s*.780f,1.584f,z-.035f,.683f,.801f,.051f,panel);
                    Box("Стойка проёма",s*.399f,1.984f,z,.101f,1.646f,.125f,steel);
                }
                Box("Лобовой свод тамбура",0,2.786f,z,2.32f,.298f,.112f,inside);
            }

            void Seat(int s,float z,bool fixedArm,int id)
            {
                float x=s*.775f;
                Box("Каркас парного сиденья",x,1.44f,z,.754f,.104f,.476f,steel);
                for(int u=-1;u<=1;u+=2){
                    float sx=x+u*.181f;
                    Box("Мягкое сиденье",sx,1.536f,z+.022f,.349f,.141f,.466f,seatCloth);
                    var back=Box("Спинка сиденья",sx,1.819f,z-.207f,.349f,.531f,.131f,seatCloth);
                    back.transform.localRotation=Quaternion.Euler(-9,0,0);
                    var top=Box("Протёртый подголовник",sx,1.999f,z-.227f,.297f,.120f,.138f,seatEdge);
                    top.transform.localRotation=Quaternion.Euler(-9,0,0);
                    Box("Трубка опоры сиденья",sx,1.311f,z+.074f,.067f,.249f,.072f,steel);
                }
                if(fixedArm){
                    float edge=s*.395f;
                    Box("Подлокотник у прохода",edge,1.726f,z-.011f,.069f,.073f,.377f,brass);
                    Box("Слой подлокотника",edge,1.777f,z-.010f,.083f,.043f,.286f,seatEdge);
                }
                if((id%3)==1)Box("Задний карман сиденья",x,1.73f,z-.296f,.399f,.17f,.033f,panel);
            }

            void Racks(int s)
            {
                float x=s*.94f;
                Box("Верхняя полка для багажа",x,2.739f,-.236f,.493f,.059f,5.67f,panel);
                for(int j=0;j<3;j++)
                    Bar(V(s*(.718f+.16f*j),2.782f,-3.015f),V(s*(.718f+.16f*j),2.782f,2.539f),.043f,brass);
                for(int k=0;k<5;k++){
                    var z=-2.83f+1.23f*k;
                    Bar(V(s*1.132f,2.600f,z),V(s*.692f,2.766f,z),.052f,steel);
                }
                for(int i=0;i<3;i++){
                    float z=-2.55f+i*1.96f+(s>0?.56f:0);
                    if(s<0&&i==1)continue;
                    Bag(x,2.878f,z,(i+s)%2==0,i);
                }
            }

            void Bag(float x,float y,float z,bool suitcase,int style)
            {
                float len=suitcase?.56f:.41f,h=suitcase?.196f:.216f;
                var bag=Box(suitcase?"Дорожный чемодан":"Мягкая дорожная сумка",x,y,z,.343f,h,len,suitcase?panel:baggage);
                bag.transform.localRotation=Quaternion.Euler(0,(style%5-2)*3,0);
                for(int k=-1;k<=1;k+=2)
                    Box("Ремень багажа",x,y+.095f,z+k*len*.31f,.347f,.028f,.068f,seatEdge);
                Box("Ручка чемодана",x,y+h*.54f,z,.169f,.048f,.063f,steel);
            }
        }
    }
}
