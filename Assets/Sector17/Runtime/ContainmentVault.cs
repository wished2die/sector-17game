using UnityEngine;

namespace Sector17
{
    internal sealed partial class Interior
    {
        internal Door Seal096;
        void BuildContainmentVault()
        {
            var h=CampusB3=Node(root,"B3 • изоляционный корпус",0,0,0);
            Deck(h,96,-3,99,7.65f,false);
            var grey=art.Paint("#929B93",.68f);var blue=art.Paint("#4C686A");
            RunningWay(h,51,83,4.7f,"B3  /  ТРАНСПОРТНАЯ ОСЬ");
            for(int j=0;j<5;j++){
                float z=4+j*20;
                foreach(int s in new[]{-1,1}){
                    Part(h,"Колонна",s*9,3.8f,z,.72f,7.6f,.87f,art.Concrete,true);
                    Part(h,"Лоток инженерных сетей",s*7,6.6f,z,.69f,.28f,19.7f,art.Metal);
                }
                LintelLamp(h,0,6.97f,z,j%2==0);
            }
            art.Portal(h,CPos(0,0,-2.54f),art.Green);Caption(h,"ПОДЪЁМ B2",0,2.64f,-2.55f,.11f,180);
            game.Attach(h,CPos(0,1.21f,-2.40f),"Подняться на B2",ActionKind.Exit,key).Hold=1;
            // Keep the original story gate, collision and archive/release positions.
            var lockroom=Suite(h,"АРХИВ  /  D-617",0,19.5f,11.8f,15,3.7f,art.Concrete,2.51f);
            var leaf=Part(h,"Гермодверь D-617",0,1.27f,12,2.51f,2.56f,.31f,art.Metal,true);
            shutter=new Door(leaf.transform,leaf.GetComponent<Collider>());doors.Add(shutter);
            Part(h,"Кодовая панель",1.67f,1.27f,11.68f,.49f,.65f,.23f,art.Beam,true);
            for(int i=0;i<9;i++)Part(h,"Кнопка",1.55f+(i%3)*.116f,1.12f+(i/3)*.12f,11.54f,.071f,.066f,.045f,grey);
            game.Attach(h,CPos(1.66f,1.22f,11.39f),"Считыватель B3",ActionKind.Keypad,key);
            Part(h,"Аварийный выпуск",-1.61f,1.36f,12.33f,.34f,.45f,.13f,art.Green);
            game.Attach(h,CPos(-1.56f,1.34f,12.48f),"Аварийный выпуск",ActionKind.Release,key);
            siren=art.Lamp(h,CPos(0,2.83f,10.95f),new Color(1,.09f,.025f),9,0);
            art.Bench(h,CPos(-2.87f,0,2.31f));FieldNote(h,CPos(-2.8f,.888f,2.04f),9);
            art.Bench(h,CPos(0,0,19));FieldNote(h,CPos(0,.92f,18.86f),10);
            Caption(h,"D-617",0,2.05f,26.8f,.21f);
            var first=Node(h,"Камера грузового зала",2.1f,2.8f,16.33f);
            first.LookAt(h.TransformPoint(CPos(0,.91f,19)));Feeds.Add(new SecurityFeed("Камера 04",first));
            var med=Suite(h,"049  /  МЕДИЦИНСКАЯ ИЗОЛЯЦИЯ",-27,33,31,34,5.6f,grey,4.3f);
            Bay049=Node(med,"Камера гуманоида",0,0,7);
            var c=Bay049;
            foreach(int s in new[]{-1,1})Part(c,"Контур палаты",s*6,2,0,.32f,4,11.3f,grey,true);
            Part(c,"Задняя стенка",0,2,5.5f,12,4,.32f,grey,true);
            Part(c,"Палатное перекрытие",0,4.13f,0,12.3f,.26f,11.4f,art.Concrete,true);
            Part(c,"Ограждение смотровой",0,.49f,-5.5f,12,.98f,.35f,art.Metal,true);
            Part(c,"Стекло поста",0,2.07f,-5.5f,12,2.18f,.18f,art.LabGlass(0),true);
            Part(c,"Верх простенка",0,3.55f,-5.5f,12,.9f,.35f,art.Metal,true);
            Part(c,"Койка",4.1f,.49f,2.8f,1.18f,.38f,2.18f,art.Rubber,true);
            art.Bench(c,CPos(-3.2f,0,2.6f));
            Resident049=Inmate(c,"049",CPos(0,0,1),false);
            Resident049.transform.localRotation=Quaternion.Euler(0,180,0);
            AddRoster049Patient(c,CPos(1.6f,0,-1.7f));
            ShiftRoom(Node(med,"Медицинский пост",0,0,-9),0,22,10);
            LintelLamp(med,-8,5.1f,-8,true);
            var interview=Node(med,"Дистанционная связь",-5.2f,2.78f,-5.8f);
            interview.LookAt(Resident049.Eyes);Feeds.Add(new SecurityFeed("049 · медицинское наблюдение",interview));
            game.Attach(med,CPos(-4,1.32f,-7),"Открыть медицинский монитор",ActionKind.ContainmentStation,key+"/049","049");
            var quiet=Suite(h,"096  /  ЗАКРЫТЫЙ МОДУЛЬ",26,40,31,35,6.95f,blue,4.3f);
            Bay096=Node(quiet,"096 • стальная камера 5 × 5 × 5",0,.01f,4);
            var b=Bay096;const float o=2.625f;
            Part(b,"Стальной поддон",0,-.12f,0,5.5f,.24f,5.5f,art.Metal,true);
            Part(b,"Глухое перекрытие",0,5.125f,0,5.5f,.25f,5.5f,art.Metal,true);
            foreach(int s in new[]{-1,1})Part(b,"Непрозрачная сталь",s*o,2.5f,0,.25f,5,5.5f,art.Metal,true);
            Part(b,"Непрозрачная сталь",0,2.5f,o,5.5f,5,.25f,art.Metal,true);
            Front(b,-o,5.5f,5,1.86f,art.Metal,.25f);
            SecurityDoor(b,-o,1.84f,"Герметичная дверь 096",2,out Seal096);
            // Readers and the operator are outside. Only pressure and a non-imaging light grid enter the chamber.
            var panel=Node(quiet,"Щит без оптики",-4,0,-3);
            Part(panel,"Приборная панель",0,1.26f,0,2.65f,1.14f,.34f,art.Beam,true);
            PressureLamp=Part(panel,"Нагрузка на пол",-.52f,1.48f,-.2f,.34f,.18f,.05f,art.Green).GetComponent<Renderer>();
            LaserLamp=Part(panel,"ИК-присутствие",.52f,1.48f,-.2f,.34f,.18f,.05f,art.Green).GetComponent<Renderer>();
            Caption(panel,"ВЕС   /   ИК",0,1.05f,-.2f,.082f);
            game.Attach(panel,CPos(0,1.24f,-.36f),"Прочитать неформирующие изображение датчики",ActionKind.ContainmentStation,key+"/096","096");
            Resident096=Inmate(b,"096",CPos(0,.03f,.25f),false);
            Resident096.transform.localRotation=Quaternion.Euler(0,180,0);
            // The camera is in the TRANSPORT corridor, faces across it and cannot see through the box.
            var lens=Node(quiet,"Камера внешней грузовой галереи",-8,3.72f,-8);
            lens.LookAt(quiet.TransformPoint(CPos(2,2.45f,-8)));
            Part(lens,"Корпус внешней камеры",0,0,-.13f,.24f,.18f,.22f,art.Beam);
            var optic=Node(lens,"Объектив вне камеры содержания",0,0,.08f);
            Feeds.Insert(1,new SecurityFeed("Галерея · изолятор 02",optic));
            LintelLamp(quiet,0,6.22f,-11,true);
            var service=Suite(h,"ВЕНТИЛЯЦИОННАЯ СТАНЦИЯ",-25,73,30,27,5.5f,art.Concrete);
            ShiftRoom(service,2,27,24);
            foreach(int s in new[]{-1,1})art.Pipe(service,CPos(s*11,3.5f,-10),CPos(s*11,3.5f,10),.57f,art.Metal);
            var kit=Suite(h,"ТРАНСПОРТНАЯ ЭКСПЕДИЦИЯ",25,78,29,25,5.5f,grey);
            ShiftRoom(kit,2,27,23);art.Bench(kit,CPos(0,0,-5));
            game.Attach(kit,CPos(0,1,-5.2f),"Служебный верстак",ActionKind.Workbench,key+"/maintenance");
            for(int i=0;i<2;i++){
                var p=CPos(i==0?-5:5,0,20.21f);art.Crate(h,p,true);
                game.Attach(h,p+Vector3.up*.48f,"Резерв отдела",ActionKind.Supply,key+"/supply/"+(i==0?-1:1),"",i==0?"serum":"sample");
            }
            BuildInteractiveScpBatchA(service,kit);
            BuildInteractiveScpBatchB(service,kit);
            BatchFixed(h);
        }
        internal string Read096Panel(){
            nextSensors=0;UpdateContainmentState(game.PlayerPosition);
            return "Плита: "+(PressureContact?"под нагрузкой":"свободна")+"   /   ИК-сетка: "+(LaserContact?"присутствие":"нет сигнала")+". Видеоканала внутри нет.";
        }
    }
}
