using System;
using UnityEngine;

namespace Sector17
{
    // B2 occupies nine by twelve of the original 14 m sector tiles. Older saves,
    // service galleries and the key returned by the B1 lift keep their identity.
    internal sealed partial class Interior
    {
        internal const float CampusWidth=126, CampusLength=168;
        internal Transform CampusB2, CampusB3, Bay173, Bay106, Bay055, Bay049, Bay096;
        internal Creature Resident173, Resident106, Resident049, Resident096;
        internal Renderer PressureLamp, LaserLamp;
        internal Door StatueSeal, ArchiveSeal;
        Transform archiveLeaf;
        float archiveOpenedAt=-1, nextSensors;
        internal bool PressureContact,LaserContact;
        static Vector3 CPos(float x,float y,float z)=>new Vector3(x,y,z);
        internal static bool CampusTile(Vector2Int p)=>p.x>=-4&&p.x<=4&&p.y>=0&&p.y<=11;
        GameObject Part(Transform h,string n,float x,float y,float z,float w,float t,float d,Material m,bool solid=false)=>
            art.Box(h,n,CPos(x,y,z),CPos(w,t,d),m,solid);
        Transform Node(Transform h,string name,float x,float y,float z)=>IndustrialArt.Group(h,name,CPos(x,y,z));
        void Caption(Transform h,string s,float x,float y,float z,float scale=.105f,float rot=0)=>
            IndustrialArt.Sign(h,s,CPos(x,y,z),scale,new Color(.87f,.88f,.76f),rot);
        void Front(Transform h,float z,float width,float height,float door,Material material,float depth=.32f)
        {
            float side=(width-door)*.5f, offset=(width+door)*.25f;
            foreach(int s in new[]{-1,1})Part(h,"Простенок",s*offset,height*.5f,z,side,height,depth,material,true);
            if(height>2.65f)Part(h,"Перемычка",0,(height+2.65f)*.5f,z,door,height-2.65f,depth,material,true);
        }
        Transform Suite(Transform h,string name,float x,float z,float w,float d,float ht,Material wall,float opening=3.3f)
        {
            var n=Node(h,name,x,0,z);
            foreach(int side in new[]{-1,1})Part(n,"Наружная стена",side*w*.5f,ht*.5f,0,.32f,ht,d,wall,true);
            Part(n,"Торец",0,ht*.5f,d*.5f,w,ht,.32f,wall,true);Front(n,-d*.5f,w,ht,opening,wall);
            Part(n,"Кровля сектора",0,ht+.12f,0,w+.3f,.24f,d+.3f,art.Concrete,true);
            Part(n,"Табло у входа",0,3.04f,-d*.5f-.19f,Mathf.Min(w-1,10),.69f,.1f,art.Beam);
            Caption(n,name,0,3.04f,-d*.5f-.26f,.072f);
            return n;
        }
        void Deck(Transform host,float w,float start,float end,float top,bool southOpening)
        {
            float mid=(end+start)*.5f,d=end-start;
            Part(host,"Несущая плита",0,-.17f,mid,w,.34f,d,art.Concrete,true);
            Part(host,"Перекрытие периметра",0,top+.15f,mid,w,.3f,d,art.Beam,true);
            foreach(int s in new[]{-1,1})Part(host,"Внешний контур",s*(w*.5f-.2f),top*.5f,mid,.4f,top,d,art.Concrete,true);
            Part(host,"Внешний контур",0,top*.5f,end-.2f,w,top,.4f,art.Concrete,true);
            if(southOpening)Front(host,start+.2f,w,top,2.2f,art.Concrete,.4f);
            else Part(host,"Внешний контур",0,top*.5f,start+.2f,w,top,.4f,art.Concrete,true);
        }
        void RunningWay(Transform h,float z,float depth,float width,string sign)
        {
            Part(h,"Антискользящая дорожка",0,.009f,z,width,.018f,depth,art.Rubber);
            foreach(int s in new[]{-1,1})Part(h,"Линия пути",s*(width*.5f+.18f),.014f,z,.13f,.019f,depth,art.Amber);
            Caption(h,sign,0,3.55f,z,.105f);
        }
        void ShiftRoom(Transform h,int style,float w,float d)
        {
            for(int i=0;i<3;i++){
                float x=(i-1)*w*.27f;
                if(style==0){
                    art.Bench(h,CPos(x,0,2));Part(h,"Терминал смены",x,1.28f,2.2f,.81f,.5f,.12f,art.Beam,true);
                    Part(h,"Строка состояния",x,1.30f,2.135f,.58f,.065f,.02f,art.Green);
                    Part(h,"Кресло",x,.48f,.9f,.64f,.13f,.65f,art.Rubber,true);
                    Part(h,"Спинка",x,.83f,.61f,.64f,.65f,.1f,art.Beam);
                }else if(style==1){
                    for(int j=0;j<2;j++){float y=.49f+j*1.03f;
                        Part(h,"Койка",x,y,1.1f,1.15f,.23f,2.22f,art.Rubber,true);
                        Part(h,"Сложенное одеяло",x,y+.16f,1.63f,1.11f,.15f,.76f,art.Paint("#566357"));
                    }
                    Part(h,"Шкаф смены",x,.99f,3.3f,.97f,1.98f,.7f,art.Metal,true);
                }else{
                    Part(h,"Стеллаж",x,1.25f,2.6f,.13f,2.5f,1.3f,art.Beam,true);
                    for(int j=0;j<3;j++){
                        Part(h,"Полка",x,.24f+j*.86f,2.6f,2.62f,.1f,1.3f,art.Metal,true);
                        Part(h,"Контейнер смены",x+.27f,.48f+j*.86f,2.6f,1.3f,.35f,.83f,j==1?art.Green:art.Rubber);
                    }
                }
            }
            Part(h,"Светильник",0,3.32f,.8f,3.85f,.1f,.32f,art.White);
            Part(h,"Журнал смены",w*.28f,.92f,2f,.28f,.025f,.37f,art.White);
        }
        void LintelLamp(Transform h,float x,float y,float z,bool active=false){
            Part(h,"Световая кассета",x,y,z,3.2f,.14f,.38f,art.White);
            if(active)art.Lamp(h,CPos(x,y-.2f,z),new Color(.73f,.84f,.82f),15,1.7f);
        }
        void SecurityDoor(Transform h,float z,float w,string name,int dept,out Door door)
        {
            var leaf=Part(h,name,0,1.3f,z,w,2.6f,.24f,art.Metal,true);
            door=new Door(leaf.transform,leaf.GetComponent<Collider>());doors.Add(door);
            foreach(int s in new[]{-1,1}){
                Part(h,"Считыватель допуска",w*.5f+.35f,1.37f,z+s*.24f,.39f,.48f,.12f,art.Green);
                var use=game.Attach(h,CPos(w*.5f+.34f,1.32f,z+s*.34f),"Открыть шлюз: "+name,ActionKind.Door,key+"/seal/"+dept,"","",dept);
                use.Door=door;
            }
            if(dept==0)archiveLeaf=leaf.transform;
        }
        void BuildContainmentHub()
        {
            var h=CampusB2=Node(root,"B2 • производственный уровень",0,0,0);
            Deck(h,CampusWidth,-7,161,8.35f,true);
            RunningWay(h,76,151,5.9f,"B2  /  ЦЕНТРАЛЬНАЯ ГАЛЕРЕЯ");
            for(int k=0;k<8;k++){
                float z=7+k*20;
                foreach(int s in new[]{-1,1}){
                    Part(h,"Пилон галереи",s*7.4f,4.1f,z,.59f,8.2f,.84f,art.Beam,true);
                    Part(h,"Подвес кабельной трассы",s*5.7f,7.36f,z,.15f,1.7f,.17f,art.Metal);
                }
                Part(h,"Поперечная балка",0,7.84f,z,15.4f,.42f,.66f,art.Metal);
                LintelLamp(h,0,7.53f,z,k%2==0);
            }
            foreach(int s in new[]{-1,1})Part(h,"Продольная кабельная трасса",s*5.7f,6.65f,77,.82f,.24f,162,art.Metal);
            foreach(float z in new[]{8f,39f,69f,102f})Part(h,"Поперечный служебный проход",0,.012f,z,107,.02f,3.2f,art.Rubber);
            var duty=Suite(h,"ЦЕНТР СМЕНЫ",-36,21,34,21,4.6f,art.Concrete);ShiftRoom(duty,0,31,20);
            var rest=Suite(h,"ЖИЛОЙ БЛОК",34,21,34,21,4.6f,art.Concrete);ShiftRoom(rest,1,31,20);
            var stores=Suite(h,"СКЛАД И РЕМОНТ",34,52,34,21,4.6f,art.Concrete);ShiftRoom(stores,2,31,20);
            art.Crate(stores,CPos(-9,0,-4),true);
            game.Attach(stores,CPos(-9,.55f,-4),"Запас ремонтной смены",ActionKind.Supply,key+"/campus-stock","","scrap");
            var dutyDesk=CPos(-6,0,3);
            art.Bench(h,dutyDesk);FieldNote(h,dutyDesk+CPos(0,.91f,-.2f),8);
            art.Portal(h,CPos(0,0,-2.62f),art.Green);Caption(h,"ЛИФТ B1",0,2.65f,-2.63f,.12f,180);
            game.Attach(h,CPos(0,1.28f,-2.48f),"Лифт в архив",ActionKind.Exit,key+"/Wing/"+WorldLayout.Key(0,0)).Hold=1;
            float freightZ=game.ExpandedScpWorld?41.9f:4.59f;
            art.Portal(h,CPos(3.9f,0,freightZ),art.Amber);Caption(h,"ГРУЗОВОЙ  B3",3.9f,2.69f,freightZ-.13f,.11f);
            game.Attach(h,CPos(3.9f,1.21f,freightZ-.16f),"Грузовой спуск на B3",ActionKind.Freight,key+"/Wing/"+WorldLayout.Key(0,0)).Hold=1;
            Caption(h,"ГАЛЕРЕЯ ДОПОЛНИТЕЛЬНЫХ КАМЕР",0,3.25f,-6.69f,.085f,180);
            FitB2Isolation(h);FitB2ShadowCell(h);FitDutyStaff(h);BatchFixed(h);
            BuildExpandedComplex(h);
        }
    }
}
