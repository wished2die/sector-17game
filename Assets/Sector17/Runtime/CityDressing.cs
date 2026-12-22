using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        Vector3 DecorateCityHouse(Transform building,UrbanLot lot,Vector3 original)
        {
            float side=(lot.Style&1)==0?-1:1;
            float wall=lot.Size.x*.5f, depth=lot.Size.y*.5f;
            var paper=art.Paint("#AD9D77",.63f,0,Stock.Canvas);
            var timber=art.Paint("#625244",.66f,0,Stock.Timber);
            var corner=new Vector3(side*(wall-.81f),original.y,-depth*.27f);
            if(lot.Dungeon)return original;

            var furniture=IndustrialArt.Group(building,"Предметы жильцов",corner+Vector3.forward*.93f);
            if((lot.Style&2)==0)
            {
                art.Box(furniture,"Письменный стол",new Vector3(0,.76f,0),new Vector3(.94f,.078f,.49f),timber,true);
                for(int s=-1;s<=1;s+=2)
                    art.Box(furniture,"Ножка стола",new Vector3(s*.36f,.36f,0),new Vector3(.075f,.72f,.42f),timber,true);
                for(int i=0;i<4;i++)
                    art.Box(furniture,"Листы бумаги",new Vector3(-.15f+i*.022f,.807f+i*.006f,.04f),
                        new Vector3(.19f,.008f,.14f),paper).transform.localRotation=Quaternion.Euler(0,i*8-17,0);
            }
            else
            {
                art.Box(furniture,"Низкая тумба",new Vector3(0,.29f,0),new Vector3(.85f,.57f,.44f),timber,true);
                art.Box(furniture,"Стопка бумаг",new Vector3(.14f,.297f+.295f,.028f),new Vector3(.23f,.037f,.16f),paper);
                art.Box(furniture,"Папка жильца",new Vector3(-.15f,.592f,-.044f),new Vector3(.26f,.025f,.18f),art.Paint("#595D4B"));
            }
            if(lot.Style%5==0)
            {
                float y=(lot.Style&2)==0?.83f:.61f;
                var issue=art.Box(furniture,"Газета",new Vector3(.22f,y,-.09f),new Vector3(.19f,.014f,.25f),paper);
                issue.transform.localRotation=Quaternion.Euler(0,14,0);
                game.Attach(furniture,new Vector3(.22f,y+.09f,-.09f),"Газета · прочитать",ActionKind.Newspaper,
                    "newspaper/"+lot.Id,variant:(lot.Style/5)%3).GetComponent<SphereCollider>().radius=.30f;
            }
            if(lot.Style%3==0)
            {
                float x=-side*(wall-.55f),z=-depth+.05f;
                art.Box(building,"Оборванный плакат",new Vector3(x,1.64f,z-.21f),new Vector3(.56f,.59f,.017f),paper)
                    .transform.localRotation=Quaternion.Euler(0,0,-8);
                IndustrialArt.Sign(building,lot.City==2?"СМЕНА":"СБОР",new Vector3(x,1.72f,z-.228f),.103f,new Color(.36f,.17f,.13f));
            }
            if(UrbanStyleVersion>=2 && lot.Style%4==0 && wall>4.1f)
                BuildWireFence(building,new Vector3(-side*(wall-1.42f),original.y,-depth-.54f));
            return UrbanStyleVersion>=2?corner:original;
        }

        void BuildWireFence(Transform parent,Vector3 at)
        {
            var fence=IndustrialArt.Group(parent,"Проволочное ограждение",at);
            var steel=art.Paint("#616058",.72f,0,Stock.Steel);
            FenceBlocker(fence,new Vector3(0,.66f,0),new Vector3(2.48f,1.32f,.048f));
            for(int s=-1;s<=1;s+=2)
                art.Box(fence,"Стойка забора",new Vector3(s*1.22f,.69f,0),new Vector3(.088f,1.38f,.085f),steel,true);
            for(int i=0;i<5;i++)
                art.Box(fence,"Проволока",new Vector3(0,.19f+i*.244f,0),new Vector3(2.42f,.024f,.024f),steel,true);
            for(int i=-4;i<=4;i++)
                art.Box(fence,"Проволока",new Vector3(i*.244f,.68f,0),new Vector3(.022f,1.13f,.022f),steel,true);
        }
    }

    internal sealed partial class SectorGame
    {
        int newspaperPage;
        bool newspaperFromJournal;
        static readonly string[] NewspaperTitles={"Последний поезд","Город без звонка","Свет в третьем окне"};
        static readonly string[] NewspaperBodies={
            "ВЕСТНИК СТАНЦИИ • 14 октября\n\nПоследний пассажирский состав уйдёт после второй сирены. Станционный мастер просит не оставлять багаж на перроне. На вопрос, куда возвращаться опоздавшим, диспетчер ответа не дал.\n\nНа полях карандашом: «Второй сирены так и не было. Я оставила фонарь у перехода».",
            "РАЙОННАЯ ГАЗЕТА • 17 октября\n\nВ школе на углу отменили звонки. Учительница написала расписание мелом у входа и осталась ждать родителей. Утром доску нашли вымытой. На последней странице журнала посещений все фамилии были зачёркнуты, кроме сторожа.",
            "ЛИСТОК ЭНЕРГЕТИКОВ • 20 октября\n\nБригада обещает подать питание по очереди, начиная с домов у дороги. Если проводка снова задымится, отключите рубильник на лестничной площадке.\n\nОт руки: «В третьем окне свет горел всю ночь. Дом отключён с понедельника»."
        };

        void OpenNewspaper(int issue)
        {
            newspaperPage=Mathf.Clamp(issue,0,NewspaperTitles.Length-1);
            newspaperFromJournal=panel==Panel.Journal;
            state.newspapers ??= new List<int>();
            if(!state.newspapers.Contains(newspaperPage))state.newspapers.Add(newspaperPage);
            Sound("page",.47f);
            Open(Panel.Newspaper);
        }

        void NewspaperScreen()
        {
            Frame("Городские газеты","НАЙДЕННЫЕ ВЫРЕЗКИ");
            Fill(new Rect(440,155,692,412),new Color(.14f,.16f,.12f));
            Label(468,175,631,41,NewspaperTitles[newspaperPage],header,Signal);
            Label(468,228,624,306,NewspaperBodies[newspaperPage],body,Ink);
            for(int i=0;i<state.newspapers.Count;i++)
            {
                int issue=state.newspapers[i];
                if(issue<0||issue>=NewspaperTitles.Length)continue;
                if(Button(118,164+i*48,296,42,NewspaperTitles[issue],issue==newspaperPage))newspaperPage=issue;
            }
            if(Button(118,568,221,47,"Закрыть [Esc]"))Open(newspaperFromJournal?Panel.Journal:(Panel?)null);
        }
    }
}
