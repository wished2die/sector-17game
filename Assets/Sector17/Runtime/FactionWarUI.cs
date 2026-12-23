using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool factionBoard;
        int factionBoardTab,factionObjectPage,pinnedWarBase=-1,cachedWarBase=-1;
        FactionId cachedWarOwner;string cachedWarLabel;
        readonly Rect[] warMarkerRect=new Rect[4];
        readonly Vector2[] warMarkerPoint=new Vector2[4];
        readonly bool[] warMarkerBeyond=new bool[4];
        readonly int[] warMarkerId=new int[4];
        static readonly string[] WarBadges={"Ф","Г","Х","Д"}, WarShort={"Фонд","ГОК","Хаос","Длань"};
        static readonly Color32[] WarInks={
            new Color32(145,201,246,255),new Color32(232,155,126,255),
            new Color32(232,194,109,255),new Color32(119,204,154,255)};
        static readonly string[] WarGoals={
            "Находит аномалии и доставляет их на содержание.",
            "Уничтожает подтверждённо опасные аномалии.",
            "Забирает опасные SCP и эвакуирует класс D.",
            "Освобождает разумных и безопасных аномалий."};
        static string WarBadge(FactionId f)=>(uint)f<4?WarBadges[(int)f]:"?";
        static Color WarInk(FactionId f)=>(uint)f<4?(Color)WarInks[(int)f]:Color.gray;
        static FactionBaseState WarBase(FactionWarSave w,int id){
            if(w?.bases==null)return null;
            foreach(var b in w.bases)if(b!=null && b.id==id)return b;return null;
        }
        static FactionSquadState WarSquad(FactionWarSave w,int id){
            if(w?.squads==null)return null;
            foreach(var s in w.squads)if(s!=null && s.id==id)return s;return null;
        }
        static string WarBaseName(FactionBaseState b)=>"База "+(b.id+1)+" · "+FactionWar.Name(b.owner);
        static string WarDistance(float m)=>m<1000?Mathf.RoundToInt(m)+" м":(m/1000f).ToString("0.0")+" км";
        // Only pin a base that exists in this world's authoritative state. Its label follows ownership.
        bool TryFactionPinLabel(out string label){
            label=null;if(!pinned||pinnedWarBase<0)return false;
            var b=WarBase(state?.factionWar,pinnedWarBase);
            if(b==null || (b.position-FlatPoint(landmark)).sqrMagnitude>.12f)return false;
            if(cachedWarBase!=b.id||cachedWarOwner!=b.owner||cachedWarLabel==null){cachedWarBase=b.id;cachedWarOwner=b.owner;cachedWarLabel=WarBaseName(b);}
            label=cachedWarLabel;return true;
        }
        bool TryPinWarBase(int id){
            var b=WarBase(state?.factionWar,id);
            if(b==null||world==null)return false;
            if(world.Sketch!=null)SetAtlasPin(b.position,WarBaseName(b),SiteKind.None);
            else{landmark=new Vector3(b.position.x,world.Height(b.position.x,b.position.y),b.position.y);tracked=SiteKind.None;pinned=true;Sound("relay",.27f);}
            pinnedWarBase=id;return true;
        }
        static string WarEventAt(FactionWarSave w,int offset){
            if(w?.events==null||w.events.Length==0||offset<0||offset>=w.events.Length||offset>=w.revision)return null;
            return w.events[(w.revision-1-offset)%w.events.Length];
        }
        static string WarObjectLabel(FactionObjectState o)=>o.isDClass?"Класс D · №"+(o.id+1):"SCP-"+o.code;
        static string WarObjectStatus(FactionObjectStatus status){
            switch(status){
                case FactionObjectStatus.Wild:return "На свободе";
                case FactionObjectStatus.Carried:return "В пути с отрядом";
                case FactionObjectStatus.Held:return "На базе";
                case FactionObjectStatus.Destroyed:return "Уничтожен";
                case FactionObjectStatus.Freed:return "Освобождён";
                case FactionObjectStatus.Evacuated:return "Эвакуирован";
                default:return "Нет сведений";
            }
        }
        static string WarClass(FactionObjectState o){
            if(o.isDClass)return "Человек";
            bool dangerous=FactionWar.Dangerous(o.code);
            if(o.sentient)return dangerous?"Разумная · опасная":"Разумная";
            return dangerous?"Опасная":FactionWar.Protected(o)?"Безопасная":"Аномалия";
        }
        static string WarAction(FactionWarSave w,FactionId side){
            FactionSquadState best=null;int rank=-1;
            foreach(var s in w.squads){
                if(s==null||s.side!=side||s.hp<=0)continue;
                int r=s.order==FactionOrder.PursuePlayer?5:s.order==FactionOrder.Raid?4:s.order==FactionOrder.Return?3:s.order==FactionOrder.Hunt?2:s.order==FactionOrder.Patrol?1:0;
                if(r>rank){rank=r;best=s;}
            }
            if(best==null||rank<=0)return "Нет активных отрядов";
            switch(best.order){
                case FactionOrder.PursuePlayer:return "Отряд преследует игрока";
                case FactionOrder.Raid:return "Отряд штурмует базу "+(best.target+1);
                case FactionOrder.Return:return "Отряд возвращается на базу";
                case FactionOrder.Hunt:
                    foreach(var o in w.anomalies)if(o!=null&&o.id==best.target)return "Отряд ищет: "+WarObjectLabel(o);
                    return "Отряд ищет аномалию";
                default:return "Отряд патрулирует Зону";
            }
        }
        static string WarObjectWho(FactionWarSave w,FactionObjectState o){
            if(o.status==FactionObjectStatus.Held){var b=WarBase(w,o.baseId);return b!=null?WarBaseName(b):"База не установлена";}
            if(o.status==FactionObjectStatus.Carried){var s=WarSquad(w,o.carrier);return s!=null?FactionWar.Name(s.side):"Отряд не установлен";}
            if(o.status==FactionObjectStatus.Freed)return "Длань Змея";
            if(o.status==FactionObjectStatus.Destroyed)return "ГОК";
            if(o.status==FactionObjectStatus.Evacuated)return "Повстанцы Хаоса";
            return "—";
        }

        // Even a base beyond the visible map gets an edge marker, not a false position.
        // Nudge overlapping badges and connect them back to their actual anchor.
        int LayoutWarMarkers(bool atlas){
            var w=state?.factionWar;if(w?.bases==null)return 0;
            bool survey=atlas && world!=null && world.WorldLayoutVersion>=4 && atlasSpots!=null;
            int n=0;var safe=new Rect(MapBox.x+19,MapBox.y+15,MapBox.width-38,MapBox.height-30);
            foreach(var b in w.bases){
                if(b==null||n==warMarkerRect.Length)continue;
                Vector2 p=atlas?AtlasGui(b.position):Plot(new Vector3(b.position.x,0,b.position.y));
                Vector2 d=p-safe.center;
                bool beyond=!safe.Contains(p);
                if(beyond){
                    float t=Mathf.Min(safe.width*.5f/Mathf.Max(.001f,Mathf.Abs(d.x)),safe.height*.5f/Mathf.Max(.001f,Mathf.Abs(d.y)));
                    p=safe.center+d*Mathf.Min(1,t);
                }
                Rect badge=default;
                for(int k=0;k<8;k++){
                    int row=k==0?0:((k+1)/2)*(k%2==1?-1:1);
                    var center=new Vector2(p.x,Mathf.Clamp(p.y+row*23,safe.yMin,safe.yMax));
                    badge=new Rect(center.x-16,center.y-10,32,20);
                    bool clash=false;for(int j=0;j<n;j++)if(badge.Overlaps(warMarkerRect[j])){clash=true;break;}
                    // HQ clicks are handled before the chart. Yield space on the new map
                    // so a nearby compound can be selected independently of the HQ.
                    if(!clash && survey)foreach(var spot in atlasSpots){
                        if(spot.ShortName==null)continue;var at=AtlasGui(spot.P);
                        if(badge.Overlaps(new Rect(at.x-11,at.y-11,22,22))){clash=true;break;}
                    }
                    if(!clash)break;
                }
                warMarkerRect[n]=badge;warMarkerPoint[n]=p;warMarkerBeyond[n]=beyond;warMarkerId[n]=b.id;n++;
            }
            return n;
        }
        void WarMapPointer(bool atlas){
            var e=Event.current;if(e.type!=EventType.MouseDown||e.button!=0||!MapBox.Contains(e.mousePosition))return;
            int n=LayoutWarMarkers(atlas);
            for(int i=n-1;i>=0;i--)if(warMarkerRect[i].Contains(e.mousePosition)&&TryPinWarBase(warMarkerId[i])){e.Use();return;}
        }
        void DrawWarBaseMarkers(bool atlas){
            if(Event.current.type!=EventType.Repaint)return;
            var w=state?.factionWar;int n=LayoutWarMarkers(atlas),hover=-1;
            for(int i=0;i<n;i++){
                var b=WarBase(w,warMarkerId[i]);if(b==null)continue;var r=warMarkerRect[i];var c=WarInk(b.owner);
                if((r.center-warMarkerPoint[i]).sqrMagnitude>4){Segment(warMarkerPoint[i],r.center,1.4f,c);Fill(new Rect(warMarkerPoint[i].x-2,warMarkerPoint[i].y-2,4,4),c);}
                Fill(r,c);Fill(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),Dark);
                Fill(new Rect(r.x+2,r.y+2,3,r.height-4),c);
                Label(r.x+3,r.y-4,r.width-3,26,WarBadge(b.owner)+(b.id+1),centered,c);
                if(warMarkerBeyond[i]){var dir=(warMarkerPoint[i]-MapBox.center).normalized;Segment(r.center+dir*11,r.center+dir*17,2,c);}
                if(r.Contains(Event.current.mousePosition))hover=i;
            }
            if(hover<0)return;
            var h=WarBase(w,warMarkerId[hover]);if(h==null)return;
            var p=warMarkerRect[hover];
            float x=Mathf.Clamp(p.center.x-115,MapBox.x+3,MapBox.xMax-263);
            float y=p.yMin>MapBox.y+43?p.yMin-42:p.yMax+2;
            Fill(new Rect(x,y,260,40),Dark);Fill(new Rect(x,y,2,40),WarInk(h.owner));
            Label(x+7,y-1,249,21,WarBaseName(h),small,WarInk(h.owner));
            Label(x+7,y+16,250,22,warMarkerBeyond[hover]?"За краем карты · ЛКМ: маршрут":"ЛКМ: поставить маршрут",small,Ink);
        }

        void MapScreen(){
            if(factionBoard){FactionWarSummaryScreen();return;}
            if(!(location==Location.Laboratory && interior!=null && labPlan))WarMapPointer(world.Sketch!=null);
            TerrainMapScreen();
            if(Button(627,82,218,40,"Сводка фракций")){factionBoard=true;factionBoardTab=0;factionObjectPage=0;}
        }
        void FactionWarSummaryScreen(){
            Frame("Война фракций","ПОЛЕВАЯ РАЗВЕДКА");
            if(Button(625,82,220,40,"Назад на карту")){factionBoard=false;return;}
            if(Button(119,158,177,36,"Фракции и базы",factionBoardTab==0))factionBoardTab=0;
            if(Button(304,158,184,36,"Аномалии и класс D",factionBoardTab==1))factionBoardTab=1;
            if(Button(496,158,148,36,"Хроника",factionBoardTab==2))factionBoardTab=2;
            var w=state?.factionWar;
            if(w?.bases==null||w.squads==null||w.anomalies==null){
                Label(126,242,990,48,"Сводка пока не получена.",text,Ink);
                Label(126,289,950,58,"Когда появятся данные мира, здесь будут видны фракции, их базы и обнаруженные объекты.",body,Muted);
            }else if(factionBoardTab==0)WarSidePage(w);
            else if(factionBoardTab==1)WarObjectsPage(w);
            else WarHistoryPage(w);
            if(Button(986,582,163,36,$"Закрыть [{GameKeys.Label(KeyCode.N)}]"))Open(null);
        }
        void WarSidePage(FactionWarSave w){
            Label(120,204,482,28,"СТОРОНЫ И ИХ ЦЕЛИ",small,Signal);
            Label(680,204,472,28,"БАЗЫ  /  ТЕКУЩИЙ ВЛАДЕЛЕЦ",small,Signal);
            int owners=0;
            for(int i=0;i<4;i++){
                float y=237+76*i;var id=(FactionId)i;Color c=WarInk(id);
                bool down=w.defeated!=null&&i<w.defeated.Length&&w.defeated[i];
                int nb=0,live=0;foreach(var b in w.bases)if(b!=null&&b.owner==id)nb++;
                foreach(var s in w.squads)if(s!=null&&s.side==id&&s.hp>0)live++;
                if(!down)owners++;
                Fill(new Rect(119,y,529,69),new Color(.060f,.094f,.095f));Fill(new Rect(119,y,4,69),c);
                Label(129,y+3,267,24,WarBadge(id)+"   "+FactionWar.Name(id),text,c);
                bool ally=w.recruits!=null&&w.recruits.Length==8&&FactionWar.Ally(w,id,state.role);
                Label(389,y+4,252,23,down?"Выбыла":((ally?"Союзник · ":"")+"Баз: "+nb+" · Отрядов: "+live),small,down?Signal:Ink);
                Label(129,y+24,514,24,WarGoals[i],small,Ink);
                Label(129,y+44,514,24,down?"Больше не участвует в войне":WarAction(w,id),small,Muted);
            }
            int bi=0;
            foreach(var b in w.bases){
                if(b==null||bi>=4)continue;float y=237+bi++*76;Color c=WarInk(b.owner);
                Fill(new Rect(676,y,474,69),new Color(.055f,.079f,.082f));Fill(new Rect(676,y,4,69),c);
                Label(685,y+2,302,26,WarBaseName(b),text,c);
                string origin=b.creator==b.owner?"Своя база":"Изначально: "+((uint)b.creator<4?WarShort[(int)b.creator]:"?");
                Label(685,y+31,309,27,origin+" · "+Mathf.RoundToInt(Mathf.Clamp(b.integrity,0,100))+"% защиты",small,Ink);
                if(Button(990,y+13,150,38,WarDistance(Vector2.Distance(FlatPoint(ExteriorPoint),b.position))+" →")){
                    if(TryPinWarBase(b.id)){
                        if(world.Sketch!=null)SetAtlasView(b.position,AtlasInitialScale(1));
                        factionBoard=false;labPlan=false;
                    }
                    return;
                }
            }
            Label(121,551,1032,25,"На карте буква обозначает владельца, цифра — базу. Знак у края показывает направление.",small,Ink);
            Label(121,584,826,29,"В игре: "+owners+"/4 фракций   ·   Эвакуаций: "+w.evacuations+"   ·   Кнопка с расстоянием ставит маршрут.",small,Muted);
        }
        void WarObjectsPage(FactionWarSave w){
            int count=w.anomalies.Length;const int perPage=6;
            int pages=Math.Max(1,(count+perPage-1)/perPage);
            factionObjectPage=Mathf.Clamp(factionObjectPage,0,pages-1);
            Label(122,204,220,27,"ОБЪЕКТ",small,Signal);Label(359,204,187,27,"КАТЕГОРИЯ",small,Signal);
            Label(570,204,220,27,"СТАТУС",small,Signal);Label(831,204,310,27,"КТО / ГДЕ",small,Signal);
            for(int i=0,idx=factionObjectPage*perPage;i<perPage&&idx+i<count;i++){
                var o=w.anomalies[idx+i];if(o==null)continue;float y=240+47*i;
                Fill(new Rect(119,y,1030,41),i%2==0?new Color(.062f,.090f,.091f):new Color(.046f,.068f,.070f));
                Label(126,y+7,221,26,WarObjectLabel(o),text,Ink);Label(359,y+7,195,26,WarClass(o),small,Ink);
                Label(570,y+7,229,26,WarObjectStatus(o.status),text,Ink);Label(831,y+7,308,26,WarObjectWho(w,o),small,Ink);
            }
            if(count==0)Label(126,252,840,35,"Разведка ещё не обнаружила объектов.",text,Ink);
            Label(122,539,301,28,"Всего: "+count+"   ·   Страница "+(factionObjectPage+1)+"/"+pages,small,Muted);
            if(factionObjectPage>0&&Button(818,530,155,35,"Назад"))factionObjectPage--;
            if(factionObjectPage+1<pages&&Button(983,530,163,35,"Далее"))factionObjectPage++;
        }
        GUIStyle warEventStyle;
        void WarHistoryPage(FactionWarSave w){
            if(warEventStyle==null)warEventStyle=new GUIStyle(small){wordWrap=true,fontSize=16,clipping=TextClipping.Clip};
            Label(121,205,840,27,"ПОСЛЕДНИЕ СОБЫТИЯ   /   СНАЧАЛА НОВЫЕ",small,Signal);
            int shown=0;for(int i=0;i<6;i++){
                string e=WarEventAt(w,i);if(string.IsNullOrEmpty(e))continue;float y=241+50*shown++;
                Fill(new Rect(119,y,1029,44),i==0?new Color(.088f,.131f,.118f):new Color(.055f,.078f,.080f));
                Label(132,y+7,69,27,"№"+(w.revision-i),small,i==0?Signal:Muted);
                Label(213,y+2,928,40,e,warEventStyle,Ink);
            }
            if(shown==0)Label(123,245,960,34,"Пока ничего не произошло.",text,Ink);
        }
    }
}
