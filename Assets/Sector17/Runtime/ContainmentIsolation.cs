using UnityEngine;

namespace Sector17
{
    internal sealed partial class Interior
    {
        Creature Inmate(Transform room,string id,Vector3 position,bool profile)
        {
            var record=profile?System.Array.Find(game.Profiles,v=>v.code==id):null;
            var c=Creature.Create(art,room,position,id,record);
            Creatures.Add(c);return c;
        }
        void FitB2Isolation(Transform h)
        {
            var stone=art.Paint("#797B72",.72f);var cold=art.Paint("#55706F");
            var statue=Bay173=Suite(h,"173  /  ВИЗУАЛЬНЫЙ КОНТРОЛЬ",-36,56,31,26,6.1f,stone,4.2f);
            var cell=Node(statue,"Шлюз группового доступа",0,0,3.8f);
            Front(cell,-5,19,4,3.5f,art.Metal);
            SecurityDoor(cell,-5,3.48f,"Камера 173",1,out StatueSeal);
            foreach(int s in new[]{-1,1})Part(cell,"Боковая стена камеры",s*9.5f,2,0,.32f,4,10.3f,art.Concrete,true);
            Part(cell,"Задняя стенка камеры",0,2,5,19,4,.32f,art.Concrete,true);
            Part(cell,"Крышка камеры",0,4.12f,0,19.5f,.24f,10.3f,art.Concrete,true);
            // Three separated observation positions have unobstructed views through solid glazing.
            foreach(int s in new[]{-1,1}){
                float x=s*5.2f;
                // Glass is in the SIDE wall of the prep vestibule; an internal dedicated viewer
                // looks through the actual reinforced observation aperture cut below.
                Part(statue,"Разметка группы",x,.015f,-4,1.3f,.025f,1.3f,art.Amber);
            }
            Part(statue,"Позиция группы",0,.015f,-4,1.3f,.025f,1.3f,art.Amber);
            // Replace the two opaque cheeks by sill, transparent barrier and lintel; no hole for a character.
            var original=new System.Collections.Generic.List<Transform>(); foreach(Transform t in cell)original.Add(t);
            foreach(Transform child in original){
                if(child.name!="Простенок")continue;
                var pos=child.localPosition;var sz=child.localScale;
                child.gameObject.SetActive(false);Object.Destroy(child.gameObject);
                Part(cell,"Нижняя кромка",pos.x,.42f,pos.z,sz.x,.84f,.32f,art.Metal,true);
                var pane=Part(cell,"Защитное окно наблюдения",pos.x,1.77f,pos.z,sz.x,1.86f,.14f,art.LabGlass(0),true).GetComponent<Collider>();
                if(pos.x<0)PaneLeft=pane;else PaneRight=pane;
                Part(cell,"Верхняя кромка",pos.x,3.35f,pos.z,sz.x,1.3f,.32f,art.Concrete,true);
            }
            Resident173=Inmate(cell,"173",CPos(0,.01f,2),true);Resident173.transform.localRotation=Quaternion.Euler(0,180,0);
            var statueLens=Node(Bay173,"173 | camera lens",-7f,2.1f,-4.8f);
            statueLens.LookAt(Resident173.Eyes);
            Feeds.Add(new SecurityFeed("173 | containment observation",statueLens));
            LintelLamp(statue,0,5.75f,-7,true);
            Caption(statue,"ТРИ ПОЗИЦИИ  /  НЕ ТЕРЯТЬ ИЗ ВИДУ",0,2.8f,-8,.073f);
            var archive=Bay055=Suite(h,"055  /  ОТДЕЛЬНЫЙ КОНТУР",-38,132,5.4f,5.4f,2.7f,stone,1.6f);
            // Effective clear space: 5.08 x 5.08 m; beam ceiling is 2.5 m above the floor.
            Part(archive,"Экранированный потолок",0,2.6f,0,5.1f,.2f,5.1f,art.Metal,true);
            foreach(int s in new[]{-1,1})Part(archive,"Экранирующая облицовка",s*2.52f,1.25f,0,.04f,2.5f,5,art.Metal);
            Part(archive,"Экранирующая облицовка",0,1.25f,2.52f,5,2.5f,.04f,art.Metal);
            SecurityDoor(archive,-2.7f,1.59f,"Шлюз 055",0,out ArchiveSeal);
            Caption(archive,"НЕ НАЗНАЧАТЬ ПОСТ",0,1.54f,-3.15f,.058f);
            // No NPC or defined likeness: 055 exists in this game as a playable role, not a bestiary pawn.
            var outer=Suite(h,"106  /  ДИСТАНЦИОННАЯ ИЗОЛЯЦИЯ",36,134,40,44,7.85f,stone,5);
            Bay106=Node(outer,"Подвешенный контейнер",0,2.5f,3.5f);
            // Three closed, separated skins; no load-bearing links touch the cell.
            for(int i=0;i<3;i++){
                float half=3+i*.55f, ht=3.55f+i*.53f,y=1.79f;
                foreach(int s in new[]{-1,1}){
                    Part(Bay106,"Изолирующая оболочка",s*half,y,0,.17f,ht,2*half,art.Metal,true);
                    Part(Bay106,"Изолирующая оболочка",0,y,s*half,2*half,ht,.17f,art.Metal,true);
                    Part(Bay106,"Изолирующая оболочка",0,y+s*ht*.5f,0,2*half,.14f,2*half,art.Metal,true);
                }
            }
            Resident106=Inmate(Bay106,"106",CPos(0,.13f,.35f),true);
            foreach(int s in new[]{-1,1})for(int j=0;j<3;j++){
                float z=-11+j*11;var tank=CPos(s*13.9f,1.82f,z);
                art.Facet(outer,"Резервуар вторичной зоны",tank,CPos(3.2f,3.64f,3.2f),cold,true);
                Part(outer,"Канал вторичного контура",s*9,.12f,z,4.2f,.24f,7.4f,art.Rubber,true);
                art.Pipe(outer,CPos(s*14,3.49f,z),CPos(s*10,3.49f,z),.34f,art.Metal);
                Part(outer,"Узел внешней подвески",s*5.55f,6.52f,z*.45f,.65f,.73f,1.1f,art.Amber);
            }
            LintelLamp(outer,-7,7.4f,3,true);LintelLamp(outer,7,7.4f,3,true);
            var remote=Suite(h,"УДАЛЁННЫЙ ПОСТ 106",-32,83,24,16,4.4f,art.Concrete);
            // The console is placed at the far end of this room (>60 m from the suspended chamber).
            ShiftRoom(remote,0,20,16);
            Part(remote,"Мнемосхема вторичной зоны",0,2.38f,4.7f,5.1f,2.55f,.18f,art.Beam);
            Caption(remote,"SCP-106  /  40 СЛОЁВ",0,3.18f,4.56f,.071f);
            Caption(remote,"16 ВТОРИЧНЫХ МОДУЛЕЙ",0,1.56f,4.56f,.065f);
            for(int row=0;row<4;row++)for(int col=0;col<4;col++)
                Part(remote,"Схема модуля "+(1+row*4+col),(col-1.5f)*.7f,1.98f+.23f*row,4.56f,.52f,.14f,.035f,(row+col)%5==0?art.Amber:art.Green);
            var lens=Node(outer,"Камера вторичной зоны",13,6.7f,-13);
            lens.LookAt(Bay106.TransformPoint(CPos(0,1.8f,0)));Feeds.Add(new SecurityFeed("106 · внешняя оболочка",lens));
            game.Attach(remote,CPos(0,1.03f,1.85f),"Монитор внешней оболочки",ActionKind.ContainmentStation,key+"/protocol/106","106");
        }
        internal void StepArchiveSeal(Vector3 player,float now)
        {
            if(ArchiveSeal!=null && archiveLeaf){
                if(ArchiveSeal.Open){
                    if(archiveOpenedAt<0)archiveOpenedAt=now;
                    var p=Bay055.InverseTransformPoint(player);
                    if(now-archiveOpenedAt>=2.7f && (Mathf.Abs(p.z+2.7f)>.85f || Mathf.Abs(p.x)>1.24f))
                        ArchiveSeal.Open=false;
                }else archiveOpenedAt=-1;
            }
        }
        void UpdateContainmentState(Vector3 player)
        {
            StepArchiveSeal(player,Time.time);
            if(!Bay096 || !Resident096 || Time.time<nextSensors)return;
            nextSensors=Time.time+.2f;
            Vector3 a=Bay096.InverseTransformPoint(Resident096.Position);
            PressureContact=Mathf.Abs(a.x)<2.5f && Mathf.Abs(a.z)<2.5f && a.y>=-.2f && a.y<.53f;
            LaserContact=Mathf.Abs(a.x)<2.5f && Mathf.Abs(a.z)<2.5f && a.y>-1 && a.y<4.8f;
            if(PressureLamp)PressureLamp.sharedMaterial=PressureContact?art.Green:art.Red;
            if(LaserLamp)LaserLamp.sharedMaterial=LaserContact?art.Green:art.Red;
        }
    }
}
