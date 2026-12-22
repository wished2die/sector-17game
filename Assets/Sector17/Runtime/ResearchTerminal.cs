using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly string[] ResearchTitles={"Изоляция","Послесвечение","Сдвиг фазы","Учёт грузов","Сводка аварий"};
        static readonly string[] ResearchLogs={
            "Пост наблюдения 03   /   01:12\n\nПри отключённой вентиляции стекло запотевает изнутри. Тепловизор фиксирует на стенке три тёплых пятна. На видимой записи резервуар пуст.\n\n01:26   Поменяли местами две камеры. Пятна остались на том же стекле. За смену они поднялись на 11 см. Снять повторный кадр после запуска резервного питания.",
            "Оптический стенд   /   02:40\n\nПосле перекрытия луча на экране остаётся узкая зелёная линия. На запасном экране след держится те же 14 секунд. У контрольного образца следа нет.\n\n02:58   На последнем кадре появилась тень оператора. В журнале проходной за этот час нет ни одной отметки. Оригинал передан в вычислительную.",
            "Сверка часов   /   03:17\n\nСравнили ход двух автономных часов по обе стороны шлюза. За час дальние отстали на девять секунд. При обмене местами отстали уже другие часы.\n\n03:42   Оба циферблата остановились одновременно с сигналом из нижнего блока. Проверить запись камеры напротив и сохранить обе временные шкалы.",
            "Хранилище   /   04:04\n\nВесы под контейнером № 12 показали прибавку 2,8 кг. На платформе рядом масса уменьшилась ровно на столько же. Пломбы обеих секций целы.\n\n04:11   На обороте накладной нашли оттиск нашей печати с завтрашним числом. Отгрузку задержать. Дубликат накладной помещён в архив перед лифтом B2.",
            "Смена 17   /   аварийный канал\n\nВ коллекторе под залом перегрузки растёт уровень воды. Из стыков перекрытия в медблоке свисают корни. В последней заявке техника указано, что над ним ещё два этажа бетона.\n\nРезервный щит находится у входа в основной коридор. Носители забрать с камер слева, прочитать на терминалах справа. После допуска проверить шлюз следующей пары комнат."
        };
        ArchiveEntry protocol;
        int researchFile;
        Vector2 researchScroll;
        GUIStyle phosphorText;

        void OpenResearchTerminal(string code)
        {
            if(Indoor && (relayDown || blackout>0)){Notice("Нет питания · проверьте щит в коридоре");return;}
            protocol=string.IsNullOrEmpty(code)?null:System.Array.Find(catalog.entries,e=>e.id==code);
            researchFile=protocol==null?4:5;
            if(protocol==null)for(int i=0;i<4;i++)if(tapes.Contains(i)){researchFile=i;break;}
            researchScroll=Vector2.zero;
            Open(Panel.Terminal);
            Sound("relay",.42f);
        }

        void OpenResearchFeeds()
        {
            if(interior!=null && interior.Feeds.Count>0)Open(Panel.Security);
            else Notice("Нет подключённых камер");
        }

        void ResearchScreen()
        {
            Frame("Архив наблюдений","RAISA   /   УЗЕЛ  17");
            var green=new Color(.37f,1,.69f);
            var alert=new Color(1,.42f,.27f);
            var baseColor=new Color(.009f,.056f,.039f);
            if(phosphorText==null)
            {
                phosphorText=new GUIStyle(body){font=small.font,fontSize=18};
                phosphorText.normal.textColor=Color.white;
            }
            Fill(new Rect(118,160,1039,392),new Color(.09f,.35f,.239f));
            Fill(new Rect(120,162,1035,388),baseColor);
            Fill(new Rect(433,162,1,388),new Color(.12f,.41f,.28f));
            Label(139,172,278,28,"ФАЙЛЫ   /   ЛОКАЛЬНЫЙ УЗЕЛ",small,green);
            for(int i=0;i<(protocol==null?5:6);i++)
            {
                string name=i==5?"SCP-"+protocol.id:ResearchTitles[i];
                bool marked=i<4 && tapes.Contains(i);
                string badge=i==4?"!":marked?"+":i==5 && known.Contains(protocol.id) || i<4 && state.clearance[i]?"*":" ";
                var r=new Rect(138,208+i*49,274,42);
                if(researchFile==i || r.Contains(Event.current.mousePosition))Fill(r,new Color(.052f,.213f,.15f));
                Fill(new Rect(r.x,r.y,3,r.height),i==4?alert:marked?Signal:green);
                Label(r.x+12,r.y+6,258,29,"0"+(i+1)+"  ["+badge+"]  "+name,small,i==4?alert:green);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none)){researchFile=i;researchScroll=Vector2.zero;Sound("page",.26f);}
            }
            bool file=researchFile==5;
            bool warning=researchFile==4;
            string titleLine=file?"SCP-"+protocol.id+"   /   "+protocol.title:warning?"НАРУШЕНА ГЕРМЕТИЧНОСТЬ":Interior.Departments[researchFile]+"   /   "+ResearchTitles[researchFile];
            string document=file?protocol.body:ResearchLogs[researchFile];
            Label(461,178,673,39,titleLine.ToUpperInvariant(),text,warning?alert:green);
            Fill(new Rect(463,221,657,1),warning?alert:green);
            float height=Mathf.Max(263,phosphorText.CalcHeight(new GUIContent(document),625)+12);
            researchScroll=GUI.BeginScrollView(new Rect(462,236,667,267),researchScroll,new Rect(0,0,630,height));
            Label(0,0,625,height,document,phosphorText,green);
            GUI.EndScrollView();
            Label(462,510,659,28,file?known.Contains(protocol.id)?"ДОСЬЕ СОХРАНЕНО":"ПРОТОКОЛ ОТКРЫТ ТОЛЬКО ДЛЯ ЧТЕНИЯ":
                "НОСИТЕЛЕЙ В БУФЕРЕ   "+tapes.Count+"     /     ДОПУСК   "+AccessLevel+" из 4",small,green);
            if(Event.current.type==EventType.Repaint)
            {
                for(int i=0;i<96;i++)Fill(new Rect(120,163+i*4,1035,1),new Color(0,0,0,.104f));
                Fill(new Rect(120,163+Mathf.Repeat(Time.unscaledTime*28,383),1035,3),new Color(.36f,1,.68f,.039f));
            }
            if(Button(119,568,198,47,"Отключиться [Esc]"))Open(null);
            if(Button(333,568,204,47,"Видеонаблюдение"))OpenResearchFeeds();
            if(file)
            {
                if(Button(560,568,363,47,"Сохранить досье в планшет")){Discover(protocol.id);Sound("page");}
            }
            else if(Button(560,568,363,47,"Расшифровать записи  ["+tapes.Count+"]",tapes.Count>0))Upload();
        }
    }
}
