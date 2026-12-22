using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Original, non-branded field vehicles. Body never contributes gameplay collision.
    // Root at road, +Z forwards, +X passenger side. Steer front wheel parents; roll children around +X.
    internal static class SketchCarArt
    {
        internal static GameObject Cracks(IndustrialArt art,Transform car)
        {
            var cracks=IndustrialArt.Group(car,"Трещины лобового стекла",Vector3.zero);
            var dye=art.Paint("#969F96",.51f);
            Vector3 center=new Vector3(.26f,1.34f,.525f);
            for(int i=0;i<8;i++)
            {
                float angle=i*2.39996f, r=.055f+i*.014f;
                float y=Mathf.Sin(angle)*r;
                var middle=center+new Vector3(Mathf.Cos(angle)*r,y,-y*.81f);
                var end=middle+new Vector3(Mathf.Cos(angle+.43f)*r*.58f,y*.48f,-y*.39f);
                art.Pipe(cracks,center,middle,.0028f,dye);
                art.Pipe(cracks,middle,end,.0021f,dye);
            }
            return cracks.gameObject;
        }
        internal const float TireRadius=.42f, HalfTrack=.84f, HalfWheelbase=1.22f;
        static readonly string[] WheelNames={"Левое переднее","Правое переднее","Левое заднее","Правое заднее"};
        static Material glass;
        internal static GameObject Build(IndustrialArt art,Transform parent,int variant,out Transform[] wheels,out Transform driverAnchor,out Transform steeringWheel)
        {
            bool pickup=(variant&1)!=0;
            var root=IndustrialArt.Group(parent,pickup?"Кузов · полевой пикап":"Кузов · служебный внедорожник",Vector3.zero);
            var b=new Body(art,root,pickup,variant);
            b.Assemble();
            wheels=new Transform[4];
            for(int i=0;i<4;i++){
                float side=i%2==0?-1:1;
                float z=i<2?HalfWheelbase:-HalfWheelbase;
                var steer=IndustrialArt.Group(root,"Кулак · "+WheelNames[i],new Vector3(side*HalfTrack,TireRadius,z));
                wheels[i]=IndustrialArt.Group(steer,"Колесо · "+WheelNames[i],Vector3.zero);
                b.RollingWheel(wheels[i],side,false);
            }
            // Eye above the actual driver's cushion rather than immediately behind the windshield.
            driverAnchor=IndustrialArt.Group(root,"Сиденье водителя",new Vector3(-.44f,pickup?1.39f:1.43f,-.21f));
            steeringWheel=b.SteeringWheel;
            return root.gameObject;
        }

        sealed class Body
        {
            readonly IndustrialArt art;
            readonly Transform root;
            readonly bool pickup;
            readonly int variant;
            readonly Material body,shade,trim,roof,iron,tire,sidewall,teal,seat,head,tail,amber;
            internal Transform SteeringWheel { get; private set; }
            float RoofY=>pickup?1.79f:1.92f;
            public Body(IndustrialArt art,Transform root,bool pickup,int variant){
                this.art=art;this.root=root;this.pickup=pickup;this.variant=variant;
                body=art.Paint(pickup?"#A36742":"#737B4C",.56f);
                shade=art.Paint(pickup?"#735441":"#515B3E",.68f);
                trim=art.Paint(pickup?"#C99765":"#A2AB76",.33f);
                roof=art.Paint(pickup?"#A28164":"#747969",.65f);
                iron=art.Paint("#444843",.49f);
                tire=art.Paint("#272826",.27f,0,Stock.Rubber);sidewall=art.Paint("#383935",.19f,0,Stock.Rubber);
                teal=art.Paint("#697773",.46f); seat=art.Paint("#444A3B",.35f,0,Stock.Canvas);
                head=art.Paint("#DDD6AA",.14f,.22f,Stock.Enamel);tail=art.Paint("#985B46",.26f,.13f);
                amber=art.Paint("#AA7C45",.30f,.11f);
            }
            GameObject Box(string name,Vector3 pos,Vector3 size,Material m,Transform p=null){
                return art.Box(p!=null?p:root,name,pos,size,m);
            }
            void Bar(string name,Vector3 a,Vector3 b,float w,float h,Material m,Transform p=null)
            {
                var d=b-a;
                Box(name,(a+b)*.5f,new Vector3(w,h,d.magnitude),m,p).transform.localRotation=
                    Quaternion.LookRotation(d,Mathf.Abs(d.normalized.y)>.98f?Vector3.right:Vector3.up);
            }
            void Sheet(string name,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Material m)
            {
                // Beaten sheet uses one double-sided mesh; this also works as tinted glazing.
                var node=IndustrialArt.Group(root,name,Vector3.zero);
                var mesh=new Mesh{name=name,vertices=new[]{a,b,c,d}, triangles=new[]{0,1,2,0,2,3,2,1,0,3,2,0},
                    uv=new[]{Vector2.zero, Vector2.right,Vector2.one,Vector2.up}};
                mesh.normals=new Vector3[4];
                Vector3 n=Vector3.Cross(b-a,c-a).normalized;
                mesh.normals=new[]{n,n,n,n};
                node.gameObject.AddComponent<SketchCarDisposableMesh>().Resource=mesh;
                node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=node.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=m;
                if(m==glass) {
                    // Material culls one side on opaque body panels; glass itself is two-sided.
                    mesh.triangles=new[]{0,1,2,0,2,3};
                    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                }
            }
            static Material Glass()
            {
                if(glass!=null)return glass;
                Shader shader=Resources.Load<Shader>("Sector17/VehicleGlass");
                if(shader==null)return null;
                return glass=new Material(shader){name="Пыльное стекло машин"};
            }
            public void Assemble(){
                float rear=pickup?-2.01f:-2.055f;
                Box("Лонжероны",new Vector3(0,.375f,-.04f),new Vector3(1.13f,.23f,3.54f),iron);
                Box("Защитный картер",new Vector3(0,.32f,.63f),new Vector3(.86f,.22f,1.08f),art.Beam);
                Box("Пол кабины",new Vector3(0,.60f,-.06f),new Vector3(1.45f,.13f,3.01f),iron);
                Box("Носовая панель",new Vector3(0,.794f,1.73f),new Vector3(1.63f,.44f,.56f),body);
                Box("Капот",new Vector3(0,1.023f,1.20f),new Vector3(1.55f,.13f,1.44f),body)
                    .transform.localRotation=Quaternion.Euler(1.6f,0,0);
                Box("Выступ капота",new Vector3(0,1.096f,1.22f),new Vector3(.36f,.050f,.85f),trim);
                Box("Забор воздуха",new Vector3(0,.86f,2.025f),new Vector3(.84f,.30f,.057f),art.Beam);
                for(int l=-3;l<=3;l++){
                    Box("Решётка",new Vector3(.105f*l,.855f,2.060f),new Vector3(.054f,.24f,.027f),trim);
                }
                Box("Передний бампер",new Vector3(0,.474f,2.063f),new Vector3(1.89f,.165f,.222f),iron);
                Box("Задний бампер",new Vector3(0,.477f,rear-.025f),new Vector3(1.91f,.157f,.220f),iron);
                Box("Панель номера",new Vector3(0,.65f,rear-.066f),new Vector3(.43f,.191f,.036f),art.Beam);
                IndustrialArt.Sign(root,pickup?"17-02":"17-01",new Vector3(0,.65f,rear-.092f),.085f,new Color(.89f,.82f,.62f));
                for(int s=-1;s<=1;s+=2){
                    float x=s*.775f;
                    Box("Порог дверей",new Vector3(x,.513f,0),new Vector3(.244f,.16f,1.42f),shade);
                    Box("Дверь кабины",new Vector3(x,.872f,.045f),new Vector3(.116f,.505f,1.05f),body);
                    Box("Поясная выштамповка",new Vector3(x+s*.067f,.951f,.06f),new Vector3(.021f,.031f,1.09f),trim);
                    Box("Задняя кромка двери",new Vector3(x+s*.063f,.85f,-.469f),new Vector3(.02f,.42f,.019f),shade);
                    Box("Дверная ручка",new Vector3(x+s*.074f,1.011f,-.333f),new Vector3(.061f,.037f,.16f),iron);
                    Box("Крыло",new Vector3(s*.727f,1.010f,1.21f),new Vector3(.379f,.123f,1.48f),body);
                    Box("Передний фонарь · корпус",new Vector3(s*.624f,.879f,2.035f),new Vector3(.335f,.338f,.091f),shade);
                    if(pickup)Box("Передний фонарь",new Vector3(s*.624f,.88f,2.09f),new Vector3(.247f,.163f,.043f),head);
                    else{
                        var lamp=art.Facet(root,"Круглая фара",new Vector3(s*.622f,.879f,2.075f),new Vector3(.235f,.093f,.235f),head);
                        lamp.transform.localRotation=Quaternion.Euler(90,0,0);
                    }
                    for(int i=-1;i<=1;i++)
                        Box("Защитная сетка фары",new Vector3(s*.621f,.88f+i*.064f,2.127f),new Vector3(.255f,.014f,.019f),iron);
                    Box("Петля капота",new Vector3(s*.626f,1.116f,1.728f),new Vector3(.049f,.044f,.216f),iron);
                    Box("Решётка обдува",new Vector3(s*.443f,1.119f,.837f),new Vector3(.368f,.036f,.217f),tire);
                    for(int i=0;i<5;i++)
                        Box("Ребро",new Vector3(s*.443f,1.142f,.749f+i*.045f),new Vector3(.347f,.015f,.016f),shade);
                    Box("Указатель",new Vector3(s*.751f,.652f,2.029f),new Vector3(.169f,.099f,.047f),amber);
                    Box("Задний фонарь",new Vector3(s*.692f,.781f,rear-.063f),new Vector3(.186f,.237f,.071f),tail);
                    Box("Задний отражатель",new Vector3(s*.693f,.714f,rear-.102f),new Vector3(.116f,.04f,.012f),amber);
                    Box("Петля буксира",new Vector3(s*.502f,.379f,2.069f),new Vector3(.118f,.129f,.226f),trim);
                    Box("Брызговик",new Vector3(x,.245f,-1.621f),new Vector3(.304f,.35f,.036f),art.Rubber);
                    Arch(s,HalfWheelbase);Arch(s,-HalfWheelbase);
                    Bar("Опора зеркала",new Vector3(s*.745f,1.28f,.47f),new Vector3(s*1.022f,1.32f,.49f),.057f,.055f,iron);
                    Box("Корпус зеркала",new Vector3(s*1.031f,1.32f,.494f),new Vector3(.152f,.136f,.09f),iron);
                    Box("Зеркало",new Vector3(s*1.031f,1.32f,.444f),new Vector3(.115f,.101f,.017f),teal);
                }
                Cabin();
                if(pickup)Bed(rear);else Utility(rear);
            }
            void Arch(int side,float z){
                const int parts=7;
                float Outer(float a)=>a*Mathf.PI/parts;
                for(int i=0;i<parts;i++){
                    var a=Outer(i);var b=Outer(i+1);float x=side*.891f;
                    var p=new Vector3(x,.437f+Mathf.Sin(a)*.495f,z+Mathf.Cos(a)*.501f);
                    var q=new Vector3(x,.437f+Mathf.Sin(b)*.495f,z+Mathf.Cos(b)*.501f);
                    Bar("Ребро колёсной арки",p,q,.106f,.092f,shade);
                    Bar("Кромка крыла",p+new Vector3(side*.054f,.034f,0),q+new Vector3(side*.054f,.034f,0),.023f,.037f,trim);
                }
            }
            void Cabin(){
                float rt=RoofY;
                float back=pickup?-.55f:-1.72f;
                Box("Крыша",new Vector3(0,rt,(.13f+back)*.5f),new Vector3(1.48f,.135f,.23f-back),roof);
                Box("Потолок",new Vector3(0,rt-.077f,(.13f+back)*.5f),new Vector3(1.38f,.021f,.19f-back),teal);
                Bar("Верх ветрового стекла",new Vector3(-.69f,rt-.06f,.23f),new Vector3(.69f,rt-.06f,.23f),.085f,.096f,shade);
                Bar("Низ ветрового стекла",new Vector3(-.75f,1.163f,.65f),new Vector3(.75f,1.163f,.65f),.095f,.085f,shade);
                Box("Панель приборов",new Vector3(0,1.037f,.62f),new Vector3(1.409f,.215f,.28f),iron);
                Box("Панель приборов · верх",new Vector3(0,1.153f,.585f),new Vector3(1.42f,.042f,.216f),art.Beam);
                Box("Щиток водителя",new Vector3(-.44f,1.171f,.465f),new Vector3(.346f,.167f,.114f),sidewall);
                Box("Козырёк приборов",new Vector3(-.44f,1.255f,.442f),new Vector3(.369f,.023f,.156f),tire);
                var scale=new DetailMesh();
                for(int k=0;k<2;k++)
                {
                    var c=new Vector3(-.522f+k*.164f,1.177f,.402f);
                    void Dial(float diameter,float z,Material material)
                    {
                        var dial=art.Facet(root,"Шкала",c+Vector3.forward*z,new Vector3(diameter,.014f,diameter),material);
                        dial.transform.localRotation=Quaternion.Euler(90,0,0);
                    }
                    Dial(.148f,0,trim);
                    Dial(.13f,-.008f,art.Rubber);
                    for(int j=0;j<=12;j++)
                    {
                        var angle=Quaternion.Euler(0,0,126-j*21);
                        var tick=c+angle*new Vector3(0,.054f,-.017f);
                        scale.Block(tick,new Vector3(.004f,j%3==0?.017f:.008f,.004f),j>9?new Color(1,.39f,.17f):new Color(1,.88f,.66f),angle);
                    }
                    var indicator=Quaternion.Euler(0,0,61-k*110);
                    Box("Стрелка",c+indicator*new Vector3(0,.02f,-.02f),new Vector3(.006f,.065f,.006f),art.Red).transform.localRotation=indicator;
                    Dial(.023f,-.021f,iron);
                }
                var marks=scale.Finish("Деления приборов");
                var ticks=art.Facet(root,"Латунная шкала",Vector3.zero,Vector3.one,art.ForageStock(),false,marks);
                ticks.AddComponent<SketchCarDisposableMesh>().Resource=marks;
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*.347f;
                    Bar("Рычаг дворника",new Vector3(x-.105f,1.188f,.65f),new Vector3(x+.038f,1.253f,.616f),.016f,.013f,iron);
                    Bar("Щётка",new Vector3(x-.237f,1.222f,.634f),new Vector3(x+.223f,1.268f,.602f),.021f,.017f,tire);
                }
                for(int k=0;k<5;k++) Box("Клавиша",new Vector3(.082f+k*.038f,1.051f,.403f),
                    new Vector3(.023f,.034f,.025f),k==1?amber:iron);
                Box("Решётка динамика",new Vector3(-.095f,1.089f,.475f),new Vector3(.19f,.105f,.029f),tire);
                for(int k=0;k<4;k++) Box("Полоса",new Vector3(-.095f,1.057f+k*.021f,.457f),
                    new Vector3(.174f,.009f,.009f),teal);
                Box("Панель связи",new Vector3(.16f,1.072f,.46f),new Vector3(.25f,.141f,.092f),art.Beam);
                Box("Дисплей",new Vector3(.168f,1.099f,.41f),new Vector3(.146f,.023f,.015f),art.Green);
                for(int k=0;k<4;k++)
                    Box("Деление радиошкалы",new Vector3(.107f+k*.036f,1.102f,.399f),new Vector3(.004f,.011f,.006f),amber);
                Box("Регулятор радио",new Vector3(.27f,1.052f,.398f),new Vector3(.045f,.048f,.031f),iron);
                Box("Крышка бардачка",new Vector3(.52f,1.026f,.421f),new Vector3(.34f,.134f,.031f),seat);
                Box("Ручка бардачка",new Vector3(.51f,1.066f,.40f),new Vector3(.12f,.023f,.015f),trim);
                for(int k=0;k<3;k++)
                    Box("Педаль",new Vector3(-.57f+k*.102f,.62f,.34f),new Vector3(.061f,.081f,.029f),tire)
                        .transform.localRotation=Quaternion.Euler(22,0,0);
                BuildSteeringWheel();
                art.Pipe(root,new Vector3(0,.68f,-.04f),new Vector3(.08f,.923f,.016f),.033f,teal);
                Box("Рукоять переключения",new Vector3(.08f,.932f,.016f),new Vector3(.065f,.050f,.063f),art.Beam);
                var glazing=Glass();
                if(glazing!=null)Sheet("Ветровое стекло",new Vector3(-.713f,1.19f,.641f),new Vector3(.713f,1.19f,.641f),
                    new Vector3(.666f,rt-.07f,.231f),new Vector3(-.666f,rt-.07f,.231f),glazing);
                for(int s=-1;s<=1;s+=2){
                    Vector3 Fl(float y,float z,float x)=>new Vector3(s*x,y,z);
                    Bar("Передняя стойка кабины",Fl(1.147f,.661f,.776f),Fl(rt-.04f,.244f,.684f),.086f,.095f,shade);
                    Bar("Стойка двери",Fl(1.095f,-.51f,.775f),Fl(rt-.04f,-.50f,.715f),.091f,.091f,shade);
                    Bar("Верхний шов двери",Fl(1.151f,.655f,.779f),Fl(1.151f,-.53f,.779f),.080f,.084f,shade);
                    Bar("Верхняя кромка окна",Fl(rt-.076f,.245f,.69f),Fl(rt-.076f,-.51f,.715f),.078f,.080f,shade);
                    if(glazing!=null)Sheet("Боковое стекло",Fl(1.165f,.626f,.773f),Fl(1.165f,-.506f,.773f),Fl(rt-.090f,-.476f,.714f),Fl(rt-.089f,.251f,.686f),glazing);
                    Box("Подушка сиденья",new Vector3(s*.416f,.791f,-.13f),new Vector3(.488f,.175f,.474f),seat);
                    Box("Спинка сиденья",new Vector3(s*.416f,1.063f,-.37f),new Vector3(.487f,.55f,.134f),seat)
                        .transform.localRotation=Quaternion.Euler(-9,0,0);
                    Box("Подголовник",new Vector3(s*.416f,1.39f,-.425f),new Vector3(.269f,.168f,.104f),art.Beam);
                    // Exterior wiper blades project minimally into the camera's windshield area.
                    Bar("Дворник",new Vector3(s*.463f,1.194f,.669f),new Vector3(s*.224f,1.242f,.635f),.021f,.025f,iron);
                }
                if(pickup){
                    Box("Перегородка кабины",new Vector3(0,.924f,-.536f),new Vector3(1.48f,.539f,.104f),body);
                    if(glazing!=null)Sheet("Заднее стекло",new Vector3(.667f,1.21f,-.588f),new Vector3(-.667f,1.21f,-.588f),
                        new Vector3(-.657f,rt-.067f,-.596f),new Vector3(.657f,rt-.067f,-.596f),glazing);
                }
            }
            void BuildSteeringWheel()
            {
                var center=new Vector3(-.44f,1.245f,.356f);
                var column=IndustrialArt.Group(root,"Ось рулевой колонки",center);
                column.localRotation=Quaternion.Euler(20f,0,0);
                SteeringWheel=IndustrialArt.Group(column,"Рулевое колесо",Vector3.zero);
                Bar("Колонка руля",center+new Vector3(0,-.013f,.034f),new Vector3(-.44f,1.124f,.58f),.058f,.058f,art.Beam);

                const float radius=.162f, grip=.0145f;
                const int arcs=36, sides=8;
                var vertices=new Vector3[arcs*sides];
                var normals=new Vector3[vertices.Length];
                var indices=new int[vertices.Length*6];
                for(int a=0;a<arcs;a++){
                    float t=a*Mathf.PI*2/arcs;
                    var radial=new Vector3(Mathf.Cos(t),Mathf.Sin(t),0);
                    for(int j=0;j<sides;j++){
                        float v=j*Mathf.PI*2/sides;
                        int k=a*sides+j, next=((a+1)%arcs)*sides+j, wrap=(j+1)%sides;
                        normals[k]=radial*Mathf.Cos(v)+Vector3.forward*Mathf.Sin(v);
                        vertices[k]=radius*radial+grip*normals[k];
                        int i=k*6, cross=a*sides+wrap, diag=next-j+wrap;
                        indices[i]=k;indices[i+1]=next;indices[i+2]=diag;
                        indices[i+3]=k;indices[i+4]=diag;indices[i+5]=cross;
                    }
                }
                var rim=IndustrialArt.Group(SteeringWheel,"Обод руля",Vector3.zero).gameObject;
                var mesh=new Mesh{name="Резиновый обод",vertices=vertices,normals=normals,triangles=indices};
                mesh.RecalculateBounds();
                rim.AddComponent<SketchCarDisposableMesh>().Resource=mesh;
                rim.AddComponent<MeshFilter>().sharedMesh=mesh;
                rim.AddComponent<MeshRenderer>().sharedMaterial=art.Rubber;
                foreach(float degrees in new[]{-10f,190f,270f}){
                    float t=degrees*Mathf.Deg2Rad;
                    Bar("Спица руля",new Vector3(0,0,.017f),new Vector3(radius*Mathf.Cos(t),radius*Mathf.Sin(t),0),
                        .022f,.029f,teal,SteeringWheel);
                }
                var hub=art.Facet(SteeringWheel,"Ступица руля",new Vector3(0,0,.006f),new Vector3(.105f,.041f,.097f),iron);
                hub.transform.localRotation=Quaternion.Euler(90,0,0);
                Box("Накладка сигнала",new Vector3(0,0,-.022f),new Vector3(.072f,.046f,.018f),sidewall,SteeringWheel);
                Box("Верх руля",new Vector3(0,radius,0),new Vector3(.021f,.031f,.031f),trim,SteeringWheel);
            }
            void Bed(float rear){
                Box("Днище кузова",new Vector3(0,.694f,-1.29f),new Vector3(1.66f,.151f,1.43f),shade);
                Box("Задний борт",new Vector3(0,.909f,rear+.044f),new Vector3(1.661f,.505f,.101f),body);
                Box("Ребро заднего борта",new Vector3(0,1.078f,rear-.013f),new Vector3(1.598f,.066f,.039f),trim);
                Box("Замок борта",new Vector3(0,1.017f,rear-.017f),new Vector3(.183f,.083f,.043f),iron);
                for(int s=-1;s<=1;s+=2){
                    Box("Борт грузовой",new Vector3(s*.794f,.943f,-1.299f),new Vector3(.152f,.421f,1.34f),body);
                    Box("Кромка борта",new Vector3(s*.802f,1.156f,-1.30f),new Vector3(.173f,.078f,1.433f),trim);
                    Box("Короб арки",new Vector3(s*.668f,.821f,-1.23f),new Vector3(.26f,.275f,.80f),shade);
                }
                for(int i=-3;i<=3;i++)Box("Жёлоб платформы",new Vector3(i*.172f,.779f,-1.285f),new Vector3(.029f,.021f,1.223f),iron);
                Box("Сундук инструмента",new Vector3(0,.885f,-.748f),new Vector3(1.153f,.266f,.282f),teal);
                Box("Крышка сундука",new Vector3(0,1.02f,-.738f),new Vector3(1.21f,.061f,.317f),iron);
                Box("Номер автопарка",new Vector3(-.876f,.918f,-1.44f),new Vector3(.014f,.214f,.469f),shade);
                IndustrialArt.Sign(root,"П-02",new Vector3(-.887f,.919f,-1.44f),.075f,new Color(.89f,.80f,.58f),90);
            }
            void Utility(float rear){
                float rt=RoofY;var glazing=Glass();
                for(int s=-1;s<=1;s+=2){
                    float x=s*.775f;
                    Box("Боковина грузового отсека",new Vector3(x,.926f,-1.236f),new Vector3(.13f,.453f,1.49f),body);
                    Box("Пояс задней панели",new Vector3(x+s*.074f,1.119f,-1.236f),new Vector3(.031f,.036f,1.48f),trim);
                    Bar("Задняя стойка",new Vector3(x,1.14f,-1.963f),new Vector3(s*.706f,rt-.038f,-1.727f),.099f,.126f,shade);
                    Bar("Кромка крыши",new Vector3(s*.727f,rt-.044f,-.496f),new Vector3(s*.727f,rt-.044f,-1.751f),.077f,.090f,shade);
                    Bar("Средняя стойка",new Vector3(s*.774f,1.145f,-1.084f),new Vector3(s*.725f,rt-.053f,-1.087f),.068f,.063f,shade);
                    if(glazing!=null)Sheet("Стекло грузового отсека",new Vector3(s*.774f,1.164f,-.528f),new Vector3(s*.774f,1.164f,-1.91f),
                        new Vector3(s*.704f,rt-.063f,-1.725f),new Vector3(s*.724f,rt-.063f,-.528f),glazing);
                    Box("Рейлинг крыши",new Vector3(s*.507f,rt+.132f,-.86f),new Vector3(.06f,.064f,1.39f),iron);
                    Box("Опора рейлинга",new Vector3(s*.507f,rt+.083f,-1.436f),new Vector3(.071f,.120f,.129f),iron);
                    Box("Опора рейлинга",new Vector3(s*.507f,rt+.083f,-.253f),new Vector3(.071f,.120f,.129f),iron);
                }
                Box("Дверь багажника",new Vector3(0,.893f,rear+.051f),new Vector3(1.512f,.502f,.137f),body);
                Box("Перекладина задней двери",new Vector3(0,rt-.09f,-1.755f),new Vector3(1.442f,.10f,.13f),shade);
                if(glazing!=null)Sheet("Стекло багажника",new Vector3(.701f,1.15f,-1.969f),new Vector3(-.701f,1.15f,-1.969f),
                    new Vector3(-.666f,rt-.098f,-1.789f),new Vector3(.666f,rt-.098f,-1.789f),glazing);
                var spare=IndustrialArt.Group(root,"Запасное колесо",new Vector3(.28f,1.061f,rear-.17f));
                spare.localRotation=Quaternion.Euler(0,90,0);spare.localScale=Vector3.one*.81f;RollingWheel(spare,1,true);
                Box("Табличка экспедиции",new Vector3(-.854f,.921f,-1.398f),new Vector3(.026f,.193f,.560f),shade);
                IndustrialArt.Sign(root,"СЕКТОР 17",new Vector3(-.871f,.920f,-1.399f),.075f,new Color(.91f,.86f,.67f),90);
            }
            public void RollingWheel(Transform wheel,float side,bool spare){
                void Disc(string label,Vector3 position,float radius,float thickness,Material mat){
                    var obj=art.Facet(wheel,label,position,new Vector3(radius*2,thickness,radius*2),mat);
                    obj.transform.localRotation=Quaternion.Euler(0,0,90);
                }
                Disc("Каркас шины",Vector3.zero,.406f,.305f,tire);
                Disc("Боковина",Vector3.right*(side*.137f),.356f,.064f,sidewall);
                Disc("Диск",Vector3.right*(side*.159f),.225f,.055f,iron);
                Disc("Обод",Vector3.right*(side*.187f),.179f,.022f,teal);
                Disc("Тормозная ступица",Vector3.right*(side*.199f),.085f,.053f,shade);
                for(int l=0;l<6;l++){
                    float a=Mathf.PI*2*l/6f;
                    Disc("Гайка",new Vector3(side*.206f,Mathf.Sin(a)*.11f,Mathf.Cos(a)*.11f),.022f,.018f,head);
                }
                // Independent tread blocks enhance wheel rotation without a texture dependency.
                for(int l=0;l<12;l++){
                    float a=Mathf.PI*2*l/12f;
                    var obj=Box("Протектор",new Vector3(0,Mathf.Cos(a)*.395f,Mathf.Sin(a)*.395f),new Vector3(.239f,.050f,.134f),tire,wheel);
                    obj.transform.localRotation=Quaternion.Euler(a*Mathf.Rad2Deg,l%2==0?6:-6,0);
                }
            }
        }
    }

    internal sealed class SketchCarDisposableMesh : MonoBehaviour
    {
        internal Mesh Resource;
        void OnDestroy(){if(Resource!=null)Destroy(Resource);}
    }
}
