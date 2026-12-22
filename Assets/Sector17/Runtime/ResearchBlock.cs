using UnityEngine;

namespace Sector17
{
    // All coordinates are relative to the original 48 m research parcel.
    internal sealed class ResearchBlock : MonoBehaviour
    {
        internal const float Threshold=-13.30f;
        internal static readonly Vector3 Anchor=new Vector3(0,.18f,4.7f);
        internal Interior Rooms;
        internal Interaction Access;
        internal string Key;
        readonly Transform[] leaves=new Transform[2];
        internal float Fraction;
        IndustrialArt art;
        DetailMesh shell;
        Mesh owned;
        static readonly Color dark=new Color(.14f,.155f,.152f),steel=new Color(.32f,.36f,.37f),
            window=new Color(.068f,.115f,.135f),sill=new Color(.57f,.57f,.51f),
            ochre=new Color(.79f,.55f,.19f),rust=new Color(.46f,.28f,.18f);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        void Plate(float x,float y,float z,float w,float h,float d,Color c,float roll=0,float yaw=0)
            =>shell.Block(V(x,y,z),V(w,h,d),c,Quaternion.Euler(0,yaw,roll));
        void Rod(Vector3 from,Vector3 to,float thickness,Color c)
            =>shell.Stem(from,to,thickness,thickness,c,5);
        GameObject Box(string name,float x,float y,float z,float w,float h,float d,Material m,bool solid=false)
            =>art.Box(transform,name,V(x,y,z),V(w,h,d),m,solid);
        void Text(string word,float x,float y,float z,float scale,Color color,float yaw=0)
            =>IndustrialArt.Sign(transform,word,V(x,y,z),scale,color,yaw);

        internal void Build(SectorGame game,IndustrialArt palette,string key,int number)
        {
            art=palette;Key=key;shell=new DetailMesh();
            var id=number.ToString("00");
            var wall=art.Paint("#929184",.96f,0,Stock.Masonry);
            var concrete=art.Paint("#666A67",.96f,0,Stock.Masonry);
            var tar=art.Paint("#343C41",.87f,0,Stock.Masonry);
            var cold=art.Paint("#D1EFFC",.14f,1.66f,Stock.Enamel);
            var worklight=art.Paint("#A9CCD6",.28f,.47f,Stock.Enamel);
            var sodium=art.Paint("#D99652",.35f,.48f,Stock.Enamel);
            // The higher central bay caps the double-height transfer hall.
            for(int s=-1;s<=1;s+=2){
                Box("Литой фасад",s*6.08f,8.64f,-13.57f,9.36f,18.42f,.42f,wall,true);
                Box("Стена главного нефа",s*10.54f,8.62f,-6.61f,.41f,18.46f,13.68f,wall,true);
                Box("Боковой корпус",s*13.04f,8.12f,11.06f,.48f,17.44f,24.50f,wall,true);
                Box("Простенок",s*11.83f,8.12f,-1.03f,2.4f,17.44f,.42f,concrete,true);
                Box("Цоколь",s*6.63f,1.45f,-13.86f,8.32f,3.54f,.34f,concrete,true);
                // Vertical lights with recessed split mullions and missing panes.
                for(int bay=0;bay<3;bay++){
                    float x=s*(4.08f+bay*2.39f);
                    Plate(x,10.06f,-13.814f,2.05f,12.58f,.076f,dark);
                    for(int col=0;col<2;col++)for(int row=0;row<10;row++){
                        float px=x+(col==0?-.44f:.44f);
                        int k=(bay*16+row*7+col*13+number+(s==1?3:0))%17;
                        Color glass=k==2?dark:k==0?new Color(.25f,.295f,.304f):window*(.85f+.11f*(k%5));
                        Plate(px,4.68f+row*1.204f,-13.865f,.823f,1.157f,.036f,glass);
                        if(k==8||k==13&&row>4){
                            Box("Дежурный свет",px,4.68f+row*1.204f,-13.898f,.787f,1.127f,.015f,k==8?worklight:sodium);
                            Plate(px,4.68f+row*1.204f,-13.919f,.052f,1.16f,.027f,dark);
                            Plate(px,4.79f+row*1.204f,-13.919f,.806f,.06f,.028f,dark);
                        }
                        if(k==4||k==9)Plate(px,4.7f+row*1.204f,-13.894f,.03f,1.28f,.027f,steel,28*s);
                    }
                    Plate(x,10.08f,-13.88f,.075f,12.14f,.12f,steel);
                    Plate(x,3.72f,-13.98f,2.19f,.17f,.52f,sill);
                    Plate(x+s*1.2f,9.12f,-13.91f,.28f,16.9f,.38f,sill);
                    Plate(x,1.89f,-14.08f,1.46f,1.38f,.06f,window);
                    for(int j=-2;j<=2;j++)Plate(x+j*.26f,1.88f,-14.14f,.04f,1.38f,.069f,steel);
                    for(int j=0;j<4;j++)Plate(x-.7f+j*.424f,3.2f,-13.8f,.042f,.64f+.41f*j,.03f,rust);
                }
                for(int j=0;j<8;j++){
                    float z=.48f+j*2.96f;
                    Plate(s*13.34f,8.15f,z,.18f,16.72f,.24f,sill);
                    for(int k=0;k<4;k++){
                        float y=2.28f+k*4.09f;
                        Plate(s*13.33f,y,z+1.4f,.12f,2.32f,2.14f,window);
                        Plate(s*13.41f,y+.39f,z+1.4f,.105f,.083f,2.14f,steel);
                        for(int c=-1;c<=1;c++)Plate(s*13.43f,y,z+1.4f+c*.49f,.096f,2.32f,.068f,steel);
                        Plate(s*13.43f,y-1.21f,z+1.4f,.45f,.13f,2.41f,sill);
                    }
                }
                // East and west risers, gutter brackets and roof lightning rods.
                for(int n=0;n<2;n++){
                    float x=s*(10.08f+.32f*n);
                    Rod(V(x,.12f,-14.19f),V(x,17.53f,-14.19f),.085f,n==1?rust:steel);
                    for(int j=0;j<9;j++)Plate(x,1.48f+1.92f*j,-14.09f,.29f,.08f,.48f,dark);
                }
                for(int j=0;j<5;j++){
                    float z=-11.63f+j*2.27f;
                    Plate(s*10.81f,8.5f,z,.105f,12.77f,1.87f,window);
                    for(int n=-1;n<=1;n++)Plate(s*10.9f,8.5f,z+n*.51f,.065f,12.72f,.049f,steel);
                    for(int n=0;n<10;n++)Plate(s*10.9f,2.63f+n*1.3f,z,.08f,.05f,1.9f,steel);
                }
                for(int i=0;i<4;i++)Rod(V(s*10.22f,17.99f,-12+i*4),V(s*10.22f,19.13f,-12+i*4),.034f,dark);
                Box("Торец крыла",s*10.53f,8.23f,23.12f,5.33f,17.35f,.48f,concrete,true);
            }
            Box("Задний экран",0,8.33f,23.66f,15.77f,17.31f,.23f,wall,true);
            Box("Перекрытие крыла",0,16.84f,11.39f,26.99f,.56f,24.96f,concrete,true);
            Box("Портал",0,10.44f,-13.57f,2.82f,14.82f,.42f,wall,true);
            Box("Кровля",0,17.98f,-7.42f,22.07f,.54f,13.65f,concrete,true);
            Plate(0,16.94f,-13.89f,21.5f,.39f,.48f,sill);
            Plate(0,12.06f,-13.87f,5.47f,9.44f,.31f,steel);
            Plate(0,12.06f,-14.06f,4.95f,9.04f,.12f,dark);
            art.FoundationMark(transform,V(0,13.68f,-14.21f),1.53f,art.Paint("#C2C5B9",.62f,.31f));
            Text("S C P",0,10.72f,-14.18f,.50f,sill);
            Text("СЕКТОР   17",0,9.22f,-14.18f,.143f,new Color(.89f,.72f,.37f));
            for(int j=0;j<3;j++){
                float x=-7.65f+7.65f*j;
                Plate(x,18.96f,-4.27f,3.88f,1.4f,3.4f,steel);
                for(int n=0;n<6;n++)Plate(x,18.47f+n*.167f,-6.02f,3.41f,.089f,.146f,dark);
            }
            Mast(-7.7f,17.14f,10.4f,11.5f);
            Mast(8.2f,17.14f,5.43f,6.6f);
            Entrance(game,id,concrete,cold);
            Yard(id,concrete,tar,cold);
            owned=shell.Finish("Корпус · сталь и стекло");
            var mesh=IndustrialArt.Group(transform,"Фасад, ограда и мачты",Vector3.zero).gameObject;
            mesh.AddComponent<MeshFilter>().sharedMesh=owned;
            mesh.AddComponent<MeshRenderer>().sharedMaterial=art.Soil;
            shell=null;
        }
        void Mast(float x,float y,float z,float height)
        {
            for(int i=0;i<3;i++){
                Vector3 Side(int k,float f){
                    float a=2.0943951f*k;
                    return V(x+Mathf.Cos(a)*(.77f-.58f*f),y+height*f,z+Mathf.Sin(a)*(.77f-.58f*f));
                }
                Rod(Side(i,0),Side(i,1),.072f,steel);
                for(int j=0;j<8;j++){
                    Rod(Side(i,j/8f),Side(i+1,(j+1)/8f),.035f,steel);
                    Rod(Side(i,j/8f),Side(i+1,j/8f),.044f,dark);
                }
            }
            Plate(x,y+height-.8f,z,.24f,1.89f,.26f,sill);
            Box("Заградительный огонь",x,y+height+.18f,z,.24f,.28f,.24f,art.Red);
        }
        void Entrance(SectorGame game,string id,Material concrete,Material cold)
        {
            var blast=art.Paint("#3C4341",.81f);
            var copper=art.Paint("#9B5937",.83f);
            Box("Отмостка",0,.004f,-14.82f,6.6f,.35f,3.04f,concrete,true);
            Box("Кромка ступени",0,.024f,-16.46f,6.66f,.13f,.26f,art.Amber,true);
            Box("Козырёк",0,4.81f,-14.93f,6.42f,.47f,3.2f,concrete,true);
            Plate(0,4.76f,-16.56f,6.45f,.34f,.09f,dark);
            Plate(0,6.02f,-13.93f,5.2f,2.1f,.4f,steel);
            Plate(0,6.02f,-14.15f,4.92f,1.89f,.08f,dark);
            Text("B1  /  "+id,0,6.14f,-14.23f,.27f,new Color(.87f,.82f,.62f));
            Text("ИССЛЕДОВАТЕЛЬСКИЙ БЛОК",0,5.52f,-14.23f,.058f,Color.white);
            for(int s=-1;s<=1;s+=2){
                Box("Контрфорс",s*2.52f,2.22f,-14.82f,.98f,4.85f,2.59f,concrete,true);
                Box("Портальная рама",s*1.65f,1.62f,-14.12f,.5f,3.11f,.62f,art.Beam,true);
                for(int n=0;n<6;n++)Plate(s*2.52f,.59f+n*.65f,-16.125f,.98f,.026f,.04f,dark);
                Box("Бронзовая накладка",s*1.66f,1.64f,-14.46f,.31f,2.91f,.1f,copper);
                for(int j=0;j<12;j++)Plate(s*1.66f,.39f+j*.225f,-14.528f,.32f,.082f,.05f,dark,s*25);
                Box("Маяк",s*2.52f,3.63f,-16.16f,.61f,.22f,.19f,art.Red);
                for(int j=-1;j<=1;j++)Plate(s*2.52f+j*.19f,3.63f,-16.28f,.032f,.28f,.029f,dark);
                art.Lamp(transform,V(s*2.52f,3.67f,-16.62f),new Color(1,.21f,.066f),4.8f,2.22f);
                var door=IndustrialArt.Group(transform,"Створка гермозатвора",V(s*.7f,.18f,-13.92f));
                leaves[s<0?0:1]=door;
                art.Box(door,"Плита",V(0,1.419f,0),V(1.397f,2.837f,.216f),blast,true);
                foreach(int j in new[]{-1,1}){
                    art.Box(door,"Окантовка",V(j*.565f,1.44f,-.121f),V(.059f,2.74f,.067f),art.Beam);
                    for(int i=0;i<4;i++)art.Box(door,"Замок",V(j*.585f,.37f+.68f*i,-.168f),V(.12f,.12f,.058f),copper);
                }
                art.Box(door,"Бронестекло",V(0,2.12f,-.136f),V(.78f,.21f,.065f),art.Rubber);
                art.FoundationMark(door,V(0,1.37f,-.151f),.31f,s<0?cold:art.Concrete);
                IndustrialArt.Sign(door,s<0?"S C P":"B 1",V(0,.69f,-.151f),.074f,Color.white);
            }
            Box("Герметичная перемычка",0,3.81f,-14.18f,4.23f,1.55f,.81f,art.Beam,true);
            Text("КОНТРОЛЬ ДОСТУПА",0,3.71f,-14.63f,.093f,new Color(1,.68f,.24f));
            Box("Свет над шлюзом",0,4.49f,-15.58f,2.7f,.087f,.21f,cold);
            art.Lamp(transform,V(0,3.23f,-15.08f),new Color(1,.52f,.31f),5.95f,1.82f);
            Box("Считыватель",1.94f,1.51f,-14.71f,.38f,.62f,.24f,art.Rubber);
            Box("Индикация",1.94f,1.65f,-14.84f,.22f,.16f,.03f,art.Green);
            Access=game.Attach(transform,V(0,1.57f,-14.10f),"Открыть шлюз  /  B1 · "+id,
                ActionKind.Enter,Key,"","",(int)SiteKind.Laboratory);
            // Thin trigger in front of both leaves. A player pressed up against the
            // door must still be able to target it without stepping backwards.
            Access.GetComponent<SphereCollider>().enabled=false;
            var touch=Access.gameObject.AddComponent<BoxCollider>();
            touch.isTrigger=true;
            touch.size=V(2.78f,2.77f,.10f);
        }
        void Yard(string id,Material concrete,Material tar,Material cold)
        {
            Box("Подъездная дорога",0,-.045f,-19.52f,10,.21f,6.95f,tar,true);
            for(int s=-1;s<=1;s+=2){
                Plate(s*.129f,.068f,-19.8f,.084f,.014f,6.4f,ochre);
                Plate(s*4.86f,.088f,-19.49f,.23f,.15f,6.91f,sill);
                for(int n=0;n<5;n++)Plate(s*3.79f,.068f,-16.79f-n*1.19f,1.31f,.012f,.18f,sill,0,s*34);
                Box("Забор КПП",s*11.52f,.75f,-21.42f,15.46f,2.01f,.45f,concrete,true);
                Box("Внешний периметр",s*19.04f,.73f,1.21f,.42f,2.1f,45.68f,concrete,true);
                for(int j=0;j<=15;j++)
                {
                    float z=-21.45f+2.99f*j;
                    Plate(s*19.04f,2.33f,z,.105f,2.03f,.105f,dark);
                    Rod(V(s*19.04f,3.3f,z),V(s*19.46f,3.78f,z),.053f,dark);
                    if(j<6){
                        float x=s*(3.92f+2.99f*j);
                        Plate(x,2.47f,-21.44f,.13f,2.03f,.13f,dark);
                        Rod(V(x,3.44f,-21.44f),V(x,3.84f,-21.83f),.058f,dark);
                        Plate(x,.74f,-21.69f,.21f,1.96f,.18f,steel);
                    }
                }
                for(int k=0;k<6;k++){
                    Plate(s*19.04f,1.87f+k*.29f,1.1f,.031f,.033f,45.2f,dark);
                    Plate(s*11.48f,1.96f+k*.30f,-21.47f,15.03f,.033f,.03f,dark);
                }
                Plate(s*11.48f,3.82f,-21.82f,15.04f,.04f,.04f,steel);
                for(int i=0;i<30;i++)Plate(s*(4.2f+.49f*i),3.83f,-21.82f,.027f,.18f,.035f,steel,i%2==0?38:-38);
                Box("Ворота",s*3.72f,2.37f,-21.48f,.54f,5.34f,.73f,concrete,true);
                Plate(s*3.72f,1.37f,-21.884f,.29f,2.74f,.09f,ochre);
                for(int k=0;k<8;k++)Plate(s*3.72f,.22f+.33f*k,-21.95f,.33f,.137f,.04f,dark,28*s);
                for(int j=0;j<2;j++){
                    float x=s*(5.71f+9.13f*j),z=j==0?-18.7f:-7.05f;
                    var post=V(x,6.21f,z);var lamp=post+V(-s*1.1f,.35f,0);
                    Rod(V(x,0,z),post,.083f,steel);Rod(post,lamp,.082f,steel);
                    Box("Тумба опоры",x,.68f,z,.38f,1.36f,.38f,concrete,true);
                    Box("Прожектор",lamp.x,lamp.y,z,1.46f,.32f,.63f,art.Beam);
                    Box("Матрица",lamp.x,lamp.y-.18f,z,1.27f,.071f,.51f,cold);
                    var light=art.Lamp(transform,lamp-Vector3.up*.29f,new Color(.64f,.82f,1),12.8f,5.7f);
                    light.type=LightType.Spot;light.spotAngle=72;light.innerSpotAngle=32;
                    light.transform.rotation=Quaternion.LookRotation(V(-s*.36f,-1,-.28f));
                }
                for(int n=0;n<3;n++){
                    float x=s*(2.25f+n*.71f);
                    Box("Отбойник",x,.5f,-17.35f,.2f,.94f,.2f,art.Amber,true);
                    Plate(x,.71f,-17.35f,.21f,.175f,.21f,dark);
                }
                Plate(s*7.26f,2.37f,-21.59f,2.91f,1.14f,.07f,ochre);
                Text("ОПАСНО",s*7.26f,2.56f,-21.66f,.101f,Color.black);
                Text("ЗАКРЫТАЯ ЗОНА",s*7.26f,2.16f,-21.66f,.062f,Color.black);
            }
            Box("Балка проходной",0,4.98f,-21.41f,8.34f,1.88f,.37f,art.Beam,true);
            Box("Световой щит",0,4.98f,-21.64f,8.08f,1.61f,.113f,art.Paint("#C1C1A3",.51f,.54f,Stock.Enamel));
            for(int s=-1;s<=1;s+=2){
                Plate(s*3.94f,4.98f,-21.72f,.06f,1.54f,.029f,dark);
                for(int j=0;j<3;j++)Plate(s*3.82f,4.36f+j*.613f,-21.72f,.08f,.072f,.033f,steel);
            }
            Text("SITE  17    /    "+id,0,5.28f,-21.74f,.216f,Color.black);
            Text("CONTAINMENT    AREA",0,4.62f,-21.74f,.116f,Color.black);
            for(int i=-1;i<=1;i++){
                Rod(V(i*2.68f,5.89f,-21.38f),V(i*2.68f,6.14f,-22.28f),.04f,steel);
                Box("Галоген",i*2.68f,6.12f,-22.29f,.54f,.103f,.21f,cold);
                art.Lamp(transform,V(i*2.68f,5.91f,-22.46f),new Color(.97f,.92f,.65f),2.9f,1.23f);
            }
            for(int j=0;j<5;j++)art.Crate(transform,V(11.25f+1.24f*(j%3),0,-16.9f+1.36f*(j/3)));
            // Parked industrial tug in the service lane.
            var orange=art.Paint("#AA712B",.83f);
            Box("Электрокар",-8.7f,.69f,-17.53f,1.55f,1.12f,2.65f,orange,true);
            for(int s=-1;s<=1;s+=2){
                for(int j=-1;j<=1;j+=2){
                    art.Facet(transform,"Колесо",V(-8.7f+s*.79f,.38f,-17.53f+j*.87f),V(.75f,.29f,.75f),art.Rubber).transform.localRotation=Quaternion.Euler(0,0,90);
                    Plate(-8.7f+s*.68f,1.81f,-17.34f+j*.69f,.084f,1.45f,.084f,dark);
                }
                Plate(-8.7f+s*.48f,1.51f,-18.96f,.13f,2.98f,.18f,steel);
                Plate(-8.7f+s*.48f,.15f,-19.63f,.13f,.085f,1.39f,steel);
            }
            Plate(-8.7f,2.58f,-17.34f,1.69f,.16f,1.59f,ochre);
            Plate(-8.7f,1.47f,-17.13f,.93f,.58f,.57f,dark);
        }
        internal void Slide(float step)
        {
            Fraction=Mathf.MoveTowards(Fraction,1,step*1.85f);
            float x=.7f+1.47f*Mathf.SmoothStep(0,1,Fraction);
            for(int i=0;i<2;i++)leaves[i].localPosition=V(i==0?-x:x,.18f,-13.92f);
        }
        internal void Seal()
        {
            Fraction=0;Slide(0);
            Access.gameObject.SetActive(true);
            Rooms?.Show(false);
        }
        void OnDestroy(){if(owned)Destroy(owned);}
    }
}
