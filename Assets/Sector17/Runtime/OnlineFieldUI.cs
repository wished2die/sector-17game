using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        enum CoopPage { Choose, Local, Online, Friends }
        enum FriendsTab { Friends, Inbound, Outbound }
        CoopPage coopPage, friendsBack=CoopPage.Online;
        FriendsTab friendsTab;
        string onlineNickInput="",onlineNickSeen="",onlineFriendInput="",onlineRoomInput="",removeFriendId="",onlineHint="";
        float onlineHintUntil,onlineNextRefresh;
        Vector2 onlineFriendScroll;

        void BlurCoopField(){if(Event.current!=null)GUI.FocusControl(null);}
        void BeginCoopMenu(Panel back){
            lanBack=back;lanUiError=onlineHint="";
            coopPage=OnlineActive?CoopPage.Online:LanActive?CoopPage.Local:CoopPage.Choose;
            if(coopPage==CoopPage.Local && started)lanLocalAddresses=LanAddresses();
            BlurCoopField();Open(Panel.Lan);
        }
        void CloseCoopMenu(){
            Open(started ? (lanBack==Panel.Main?Panel.Settings:lanBack) : (lanBack==Panel.Settings?Panel.Settings:Panel.Main));
        }
        void CoopNavigate(CoopPage target){
            if(target==CoopPage.Friends){friendsBack=coopPage;removeFriendId="";onlineFriendScroll=Vector2.zero;}
            coopPage=target;onlineHint="";lanUiError="";BlurCoopField();
            if(target==CoopPage.Local && started)lanLocalAddresses=LanAddresses();
            if(target==CoopPage.Online || target==CoopPage.Friends){
                if(string.IsNullOrEmpty(onlineNickInput))onlineNickInput=LanPlain(OnlineNick,24);
                onlineNextRefresh=Time.unscaledTime+15f;
                if(!OnlineBusy)OnlineRefresh();
            }
        }
        void CoopBack(){
            BlurCoopField();
            if(coopPage==CoopPage.Friends){CoopNavigate(friendsBack);return;}
            if(coopPage!=CoopPage.Choose){
                if(coopPage==CoopPage.Local && LanConnecting && !OnlineActive)LanStop();
                CoopNavigate(CoopPage.Choose);return;
            }
            CloseCoopMenu();
        }
        bool CoopDispatch(){
            if(coopPage==CoopPage.Local)return false;
            if(coopPage==CoopPage.Choose)DrawCoopChoice();
            else if(coopPage==CoopPage.Online)DrawOnlineRoom();
            else DrawOnlineFriends();
            return true;
        }

        static string UiCode(string raw,int limit){
            if(string.IsNullOrWhiteSpace(raw))return "";
            string s=raw.Trim().ToUpperInvariant();if(s.Length>limit)return "";
            foreach(char c in s)if(!((c>='A'&&c<='Z')||(c>='0'&&c<='9')))return "";
            return s;
        }
        static bool FriendCodeValid(string raw)=>UiCode(raw,10).Length==10;
        // Room IDs are opaque public base64url strings, not friend codes; case is significant.
        static string UiRoomCode(string raw){
            string s=(raw??"").Trim();if(s.Length!=20)return "";
            foreach(char c in s)if(!((c>='A'&&c<='Z')||(c>='a'&&c<='z')||(c>='0'&&c<='9')||c=='-'||c=='_'))return "";
            return s;
        }
        static string OnlineStatusForDisplay(string raw){
            // First-party status is meant for people, never show diagnostic URLs, credential headers or raw JSON.
            if(string.IsNullOrWhiteSpace(raw))return "";
            foreach(var term in new[]{"bearer ","authorization","token","password","secret","http://","https://","{","://"})
                if(raw.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)return "Сервис недоступен. Проверьте соединение и повторите попытку.";
            return LanPlain(raw,144);
        }
        void OnlineNote(string message){onlineHint=message;onlineHintUntil=Time.unscaledTime+3f;}
        bool CoopButton(float x,float y,float w,float h,string title,bool enabled,bool primary=false){
            var old=GUI.enabled;GUI.enabled=old&&enabled;
            bool clicked=Button(x,y,w,h,title,primary&&enabled);GUI.enabled=old;
            return enabled&&clicked;
        }
        void DrawOnlineStatus(float y){
            string status=OnlineBusy?"Связываемся с сервером…":Time.unscaledTime<onlineHintUntil&&!string.IsNullOrEmpty(onlineHint)?onlineHint:
                !string.IsNullOrWhiteSpace(OnlineStatus)?OnlineStatusForDisplay(OnlineStatus):
                OnlineReady?"Профиль готов.":"Профиль недоступен. Локальная сеть работает без сервера.";
            Label(122,y,1029,35,status,small,OnlineBusy?Parchment:Signal);
        }
        void DrawCoopChoice(){
            Frame(started?"Как открыть мир?":"Совместная игра","СЕКТОР 17   /   ДО 5 ИГРОКОВ");
            Label(121,156,1005,53,started?"Сохранение остаётся на вашем ПК. Выберите, кто сможет присоединиться.":"Выберите способ подключения к экспедиции.",body,Ink);
            if(CoopButton(121,231,336,62,"По локальной сети",!OnlineActive))CoopNavigate(CoopPage.Local);
            Label(487,234,620,64,"Игроки в одной сети Wi-Fi или Ethernet подключаются по локальному IPv4.",body,Muted);
            if(CoopButton(121,321,336,62,"Через интернет",!LanActive||OnlineActive,true))CoopNavigate(CoopPage.Online);
            Label(487,323,620,68,"Друзья подключаются через сервер игры. Хозяину не нужно открывать порты.",body,Muted);
            if(Button(121,414,336,52,"Друзья и заявки"))CoopNavigate(CoopPage.Friends);
            Label(487,418,624,52,"Обменивайтесь кодами дружбы и входите в комнаты друзей.",body,Muted);
            if(started && LanActive)Label(122,503,1007,35,(OnlineActive?"Интернет-комната":"Локальный мир")+" работает   ·   "+LanRoster.Count+" / 5",small,Moss);
            if(Button(121,583,323,42,"Назад"))CloseCoopMenu();
        }
        void OnlineProfileFields(float y){
            var nickOnServer=LanPlain(OnlineNick,24);
            if(nickOnServer!=onlineNickSeen){
                if(onlineNickInput==onlineNickSeen || string.IsNullOrEmpty(onlineNickInput))onlineNickInput=nickOnServer;
                onlineNickSeen=nickOnServer;
            }
            Label(121,y,507,25,"Видимое имя",small,Muted);
            bool enabled=GUI.enabled;GUI.enabled=enabled&&!OnlineBusy;
            GUI.SetNextControlName("sector17-online-nick");onlineNickInput=GUI.TextField(new Rect(121,y+29,326,40),onlineNickInput,24,field);
            GUI.enabled=enabled;
            string nick=LanPlain(onlineNickInput,24);
            if(CoopButton(460,y+29,230,40,OnlineReady?"Сохранить имя":"Создать профиль",
                !OnlineBusy && nick.Length>=2 && (!OnlineReady||nick!=OnlineNick),!OnlineReady)){
                BlurCoopField();onlineNickInput=nick;OnlineRegister(nick);
            }
            string id=UiCode(OnlineSelfId,10);
            Label(720,y,405,25,"Мой код дружбы",small,Muted);
            Label(721,y+34,230,32,FriendCodeValid(id)?id:"Пока нет кода",text,Ink);
            if(CoopButton(963,y+29,180,40,"Копировать",FriendCodeValid(id))){
                GUIUtility.systemCopyBuffer=id;OnlineNote("Код дружбы скопирован.");
            }
        }
        void OnlineFooter(bool friendsPage){
            DrawOnlineStatus(531);
            if(Button(121,587,168,41,"Назад"))CoopBack();
            if(CoopButton(308,587,216,41,"Обновить",!OnlineBusy)){BlurCoopField();OnlineRefresh();onlineNextRefresh=Time.unscaledTime+15f;}
            if(!friendsPage && Button(545,587,237,41,"Друзья и заявки"))CoopNavigate(CoopPage.Friends);
            if(!friendsPage && started && LanActive && Button(817,587,327,41,"В экспедицию",true))Open(null);
        }
        void DrawOnlineRoom(){
            Frame("Игра через интернет","КОМНАТЫ   /   СЕРВЕР ИГРЫ");
            OnlineProfileFields(147);
            Fill(new Rect(122,241,1020,1),Edge);
            bool different=LanActive&&!OnlineActive;
            if(different){
                Label(121,273,1020,69,"Сейчас открыт мир по LAN. Закройте локальную сессию перед переходом на сервер.",body,Signal);
            }else if(OnlineActive){
                string room=UiRoomCode(OnlineRoom);
                Label(121,263,1005,43,(LanIsHost?"Ваш мир открыт через сервер":"Вы в интернет-комнате")+"    ·    "+LanRoster.Count+" / 5",header,Moss);
                Label(121,315,570,40,"Код комнаты: "+(room.Length>0?room:"назначается…"),text,Ink);
                if(CoopButton(698,312,258,41,"Копировать код",room.Length>0)){GUIUtility.systemCopyBuffer=room;OnlineNote("Код комнаты скопирован.");}
                Label(122,373,980,53,"Только добавленные друзья могут войти. Хозяин должен оставаться в игре: его выход закроет комнату.",body,Muted);
                if(CoopButton(122,451,341,43,LanIsHost?"Закрыть интернет-комнату":"Выйти из комнаты",!OnlineBusy))OnlineStop();
            }else if(started){
                Label(121,267,990,38,"Впустить друзей в этот мир",header,Ink);
                Label(122,326,992,80,"Сервер соединяет участников, но мир работает на вашем ПК. Можно пригласить до четырёх друзей. Сохранение не загружается на сервер.",body,Muted);
                if(CoopButton(121,438,355,49,"Открыть интернет-комнату",OnlineReady&&!OnlineBusy,true)){BlurCoopField();OnlineHost();}
            }else{
                Label(121,258,990,39,"Войти в комнату друга",header,Ink);
                Label(122,317,446,26,"Код комнаты (не код дружбы)",small,Muted);
                bool old=GUI.enabled;GUI.enabled=old&&!OnlineBusy;
                GUI.SetNextControlName("sector17-online-room");onlineRoomInput=GUI.TextField(new Rect(121,350,333,45),onlineRoomInput,32,field);
                GUI.enabled=old;string code=UiRoomCode(onlineRoomInput);
                if(CoopButton(471,350,229,45,"Присоединиться",OnlineReady&&!OnlineBusy&&code.Length>0,true)){BlurCoopField();OnlineJoin(code);}
                Label(122,426,1000,77,"Здесь вводят код комнаты хозяина. Если вы ещё не друзья, сначала обменяйтесь кодами дружбы. Свою комнату можно открыть из личного мира.",body,Muted);
            }
            OnlineFooter(false);
        }
        void DrawOnlineFriends(){
            Frame("Друзья и заявки","ПРОФИЛЬ   /   ИНТЕРНЕТ");
            OnlineProfileFields(141);
            Label(121,229,466,21,"Код другого игрока",small,Muted);
            bool old=GUI.enabled;GUI.enabled=old&&!OnlineBusy;GUI.SetNextControlName("sector17-friend-code");onlineFriendInput=GUI.TextField(new Rect(121,253,300,37),onlineFriendInput,10,field);GUI.enabled=old;
            string id=UiCode(onlineFriendInput,10);
            if(CoopButton(437,253,256,37,"Отправить заявку",OnlineReady&&!OnlineBusy&&FriendCodeValid(id)&&id!=OnlineSelfId)){
                BlurCoopField();OnlineRequest(id);
            }
            var fr=OnlineFriends;var inbound=OnlineInbound;var outbound=OnlineOutbound;
            string[] names={"Друзья · "+(fr?.Length??0),"Входящие · "+(inbound?.Length??0),"Исходящие · "+(outbound?.Length??0)};
            for(int i=0;i<3;i++)if(Button(121+236*i,312,223,36,names[i],(int)friendsTab==i)){
                friendsTab=(FriendsTab)i;onlineFriendScroll=Vector2.zero;removeFriendId="";BlurCoopField();
            }
            var rows=friendsTab==FriendsTab.Friends?fr:friendsTab==FriendsTab.Inbound?inbound:outbound;
            int n=rows?.Length??0;
            if(n==0)Label(123,383,982,78,!OnlineReady?"Сначала создайте профиль или восстановите соединение с сервером.":
                friendsTab==FriendsTab.Friends?"Пока нет друзей. Введите код игрока выше, чтобы отправить первую заявку.":
                friendsTab==FriendsTab.Inbound?"Новых заявок нет.":"Вы пока не отправляли заявок.",body,Muted);
            else{
                onlineFriendScroll=GUI.BeginScrollView(new Rect(121,359,1023,157),onlineFriendScroll,new Rect(0,0,1000,Mathf.Max(157,52*n)),false,false);
                int start=Mathf.Max(0,Mathf.FloorToInt(onlineFriendScroll.y/52)-1),end=Mathf.Min(n,start+6);
                for(int i=start;i<end;i++){
                    var row=rows[i];if(object.ReferenceEquals(row,null))continue;float y=i*52;string rid=UiCode(row.id,10),room=UiRoomCode(row.room);
                    Label(4,y+1,331,25,LanPlain(row.nick,24),text,Ink);
                    Label(4,y+27,331,22,rid,small,Muted);
                    if(friendsTab==FriendsTab.Friends){
                        Label(340,y+12,208,27,!row.online?"Не в сети":room.Length>0?"В комнате":"В сети",small,row.online?Moss:Muted);
                        if(removeFriendId==rid){
                            if(CoopButton(560,y+6,211,37,"Точно удалить?",!OnlineBusy)){OnlineRemove(rid);removeFriendId="";}
                            if(Button(786,y+6,170,37,"Отмена"))removeFriendId="";
                        }else{
                            if(CoopButton(560,y+6,211,37,"Войти в комнату",!started&&OnlineReady&&!OnlineBusy&&row.online&&room.Length>0)){BlurCoopField();OnlineJoin(room);}
                            if(CoopButton(786,y+6,170,37,"Удалить",!OnlineBusy&&FriendCodeValid(rid)))removeFriendId=rid;
                        }
                    }else if(friendsTab==FriendsTab.Inbound){
                        if(CoopButton(560,y+6,211,37,"Принять",!OnlineBusy&&FriendCodeValid(rid),true))OnlineAccept(rid);
                        if(CoopButton(786,y+6,170,37,"Отклонить",!OnlineBusy&&FriendCodeValid(rid)))OnlineDecline(rid);
                    }else Label(340,y+12,560,27,"Ожидает ответа",small,Muted);
                }
                GUI.EndScrollView();
            }
            if(Event.current.type==EventType.Repaint && OnlineReady && !OnlineBusy && Time.unscaledTime>=onlineNextRefresh){
                onlineNextRefresh=Time.unscaledTime+15f;OnlineRefresh();
            }
            OnlineFooter(true);
        }
        internal static bool OnlineUiChecks(){
            return FriendCodeValid(" ab123cd456 ") && !FriendCodeValid("AB12<CD456") &&
                !FriendCodeValid("ABCD") && UiRoomCode(" aZb9_R23-7Lm0Nb6P80x ")=="aZb9_R23-7Lm0Nb6P80x" &&
                UiRoomCode("AB\nCD")=="" && UiRoomCode("ABCD")=="" && UiCode(new string('A',33),32)=="" &&
                OnlineStatusForDisplay("Нет соединения")=="Нет соединения" &&
                !OnlineStatusForDisplay("Authorization: Bearer test-value").Contains("test-value");
        }
    }
}
