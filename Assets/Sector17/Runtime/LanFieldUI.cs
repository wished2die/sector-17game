using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const int LanUiDefaultPort=27817, LanChatLimit=180, LanChatHistory=64;
        const string LanChatField="sector17-field-chat";
        struct FieldLine
        {
            internal string At,Label,Body,Header,Preview;internal int Sender;internal float Received;internal bool Local;
        }
        static readonly Color[] LanInks={new Color(.98f,.77f,.41f),new Color(.56f,.90f,.78f),new Color(.56f,.80f,.99f),new Color(.94f,.67f,.83f),new Color(.76f,.81f,.99f)};
        readonly List<FieldLine> lanLines=new List<FieldLine>(LanChatHistory);
        readonly float[] lanRowHeights=new float[LanChatHistory];
        readonly GUIContent lanMeasureContent=new GUIContent();
        string lanAddress="",lanPortInput="27817",lanLocalAddresses="",lanUiError="",lanDraft="";
        Panel lanBack=Panel.Main;
        bool lanChatOpen,lanHadSession,lanAutoScroll,lanOpeningKey,lanOtherTextFocus;
        LanSession lanComposeSession;
        int lanInputFrame=-1;
        Vector2 lanScroll;
        GUIStyle lanMessageStyle,lanTagStyle;
        internal bool LanTyping=>lanChatOpen || panel==Panel.Lan || lanInputFrame==Time.frameCount;

        // Both received network data and pasted local text must stay single-line IMGUI text, never markup.
        static string LanPlain(string raw,int limit)
        {
            if(string.IsNullOrEmpty(raw)||limit<1)return "";
            var b=new StringBuilder(Math.Min(raw.Length,limit));bool space=false;
            for(int i=0;i<raw.Length && b.Length<limit;i++){
                char c=raw[i];if(char.IsWhiteSpace(c)){space=b.Length>0;continue;}
                if(char.IsControl(c)||char.GetUnicodeCategory(c)==UnicodeCategory.Format)continue;
                int width=1;
                if(char.IsSurrogate(c)){
                    if(!char.IsHighSurrogate(c)||i+1>=raw.Length||!char.IsLowSurrogate(raw[i+1]))continue;
                    width=2;
                }
                if(b.Length+width+(space?1:0)>limit)break;
                if(space){b.Append(' ');space=false;}
                b.Append(c=='<'?'‹':c=='>'?'›':c);
                if(width==2)b.Append(raw[++i]);
            }
            return b.ToString();
        }

        static bool LanEndpoint(string address,string portText,out string ip,out int port)
        {
            ip="";port=0;
            if(!int.TryParse((portText??"").Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out port)||port<1024||port>65535)return false;
            string[] parts=(address??"").Trim().Split('.');
            if(parts.Length!=4)return false;
            var bytes=new byte[4];
            for(int i=0;i<4;i++)if(parts[i].Length<1||parts[i].Length>3||
                (parts[i].Length>1&&parts[i][0]=='0')||
                !byte.TryParse(parts[i],NumberStyles.None,CultureInfo.InvariantCulture,out bytes[i]))return false;
            var parsed=new IPAddress(bytes);if(!LanSession.Local(parsed))return false;
            ip=parsed.ToString();return true;
        }

        static string LanAddresses()
        {
            var list=new List<string>();
            try{
                foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
                    if(nic.NetworkInterfaceType==NetworkInterfaceType.Loopback || nic.OperationalStatus!=OperationalStatus.Up)continue;
                    try{
                        foreach(var entry in nic.GetIPProperties().UnicastAddresses){
                            var address=entry.Address;
                            if(address.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(address) || !LanSession.Local(address))continue;
                            string value=address.ToString();if(!list.Contains(value))list.Add(value);
                        }
                    }catch(NetworkInformationException){}
                }
            }catch(Exception){}
            return list.Count==0?"IPv4 не определён · см. свойства сети Windows":string.Join("   /   ",list.ToArray());
        }

        void OpenLanPanel(Panel back)
        {
            BeginCoopMenu(back);
        }
        void ClearLanChat()
        {
            lanChatOpen=lanHadSession=lanOpeningKey=lanOtherTextFocus=false;lanDraft="";lanComposeSession=null;
            lanLines.Clear();lanScroll=Vector2.zero;lanAutoScroll=true;
        }
        void ExitLanPanel()
        {
            CoopBack();
        }
        void CloseLanEditor()
        {
            if(!lanChatOpen)return;
            lanChatOpen=lanOpeningKey=lanOtherTextFocus=false;lanInputFrame=Time.frameCount;lanComposeSession=null;lanDraft="";
            SetCursor();
        }
        void TrySendLanDraft()
        {
            if(!lanChatOpen || !started)return;
            // Do not turn a private note into a network message when the player opens a room mid-draft.
            if(lanComposeSession!=(LanActive?lan:null)){CloseLanEditor();Notice("Режим связи изменился. Черновик не отправлен.");return;}
            string value=LanPlain(lanDraft,LanChatLimit);
            if(value.Length>0){
                if(!LanActive)AppendFieldLine(0,"Вы · локально",value,true);
                else if(!LanSendText(value)){Notice("Сообщение не отправлено. Проверьте подключение или попробуйте ещё раз.");return;}
            }
            CloseLanEditor();
        }
        // Called before other gameplay hotkeys; keep network and voice ticking even while typing.
        bool PollLanUiInput()
        {
            if(lanHadSession!=LanActive){
                lanHadSession=LanActive;
                lanLines.RemoveAll(x=>x.Local==LanActive);
                if(lanChatOpen && lanComposeSession!=(LanActive?lan:null))CloseLanEditor();
            }
            if(RouteMenuEscape(Input.GetKeyDown(KeyCode.Escape)))return true;
            if(lanChatOpen){
                if(!Application.isFocused || !started){CloseLanEditor();return true;}
                if(!GameKeys.Held(KeyCode.T))lanOpeningKey=false;
                return true; // Never send typing or Tab to the panel or the player's controls underneath.
            }
            if(RouteInventoryClose(GameKeys.Down(KeyCode.Tab)))return true;
            if(Application.isFocused && GameKeys.Down(KeyCode.T) && TryOpenSessionChat())return true;
            return panel==Panel.Lan || lanInputFrame==Time.frameCount;
        }

        bool TryOpenSessionChat(bool viaButton=false)
        {
            if(!started || lanChatOpen || !viaButton && (lanInputFrame==Time.frameCount || lanOtherTextFocus ||
                panel==Panel.Console || (panel==Panel.Settings && bindingMenu && bindingCapture>=0)))return false;
            if(viaButton && bindingCapture>=0)bindingCapture=-1;
            lanComposeSession=LanActive?lan:null;lanChatOpen=lanAutoScroll=true;lanOpeningKey=!viaButton;
            lanInputFrame=Time.frameCount;lanDraft="";
            CancelPackDrag();ResetStrike();holding=null;interactionTime=0;Running=false;SetCursor();return true;
        }

        // A text field already being edited keeps its letters. The button still opens the chat.
        void MenuChatShortcut(){
            if(!started)return;
            string f=GUI.GetNameOfFocusedControl();
            lanOtherTextFocus=f=="s17-archive-search" || f=="s17-lan-port" || f=="lan-host" ||
                f==ConsoleFieldName || f=="sector17-online-nick" || f=="sector17-online-room" || f=="sector17-friend-code";
            if(Button(1060,3,118,22,$"[{GameKeys.Label(KeyCode.T)}] Чат"))TryOpenSessionChat(true);
        }
        partial void OnLanChat(int senderId,string label,string text)=>AppendFieldLine(senderId,label,text,false);
        void AppendFieldLine(int senderId,string label,string text,bool local)
        {
            string bodyText=LanPlain(text,LanChatLimit);if(bodyText.Length==0)return;
            if(!local)Remember939Signal(senderId,bodyText);
            string who=LanPlain(label,32);if(who.Length==0)who="Участник";
            if(lanLines.Count==LanChatHistory)lanLines.RemoveAt(0);
            string at=DateTime.Now.ToString("HH:mm");
            lanLines.Add(new FieldLine{Sender=senderId,Label=who,Body=bodyText,Local=local,At=at,
                Header=at+"   "+who,Preview=who+": "+bodyText,Received=Time.unscaledTime});
            lanAutoScroll=true;
        }

        void DrawLanPanel()
        {
            if(CoopDispatch())return;
            Frame(started?"Локальная сеть":"Присоединиться по LAN","ЭКСПЕДИЦИЯ   /   ДО 5 ИГРОКОВ");
            Label(120,151,1020,28,"Одна локальная сеть • ведущий занимает одно из пяти мест • у каждого своё происхождение.",small);
            if(started){
                if(LanActive){
                    Label(120,199,1015,35,(LanIsHost?"Мир открыт для локальной сети":"Вы в локальной экспедиции")+"   ·   "+LanRoster.Count+" / 5",header,Moss);
                    if(LanIsHost)Label(121,242,1036,32,lanLocalAddresses+"   ·   порт "+LanPort,small,Ink);
                    else Label(121,242,1036,32,"Ведущий: "+lanAddress+"   ·   порт "+LanPort,small,Ink);
                    for(int i=0;i<LanRoster.Count && i<5;i++){
                        var peer=LanRoster[i];
                        string role=ValidRole(peer.Origin)?RoleName(peer.Origin):"назначается";
                        Label(123,288+i*37,966,31,LanPlain(peer.Label,32)+(peer.Id==LanSelfId?"  (вы)":"")+"    /    "+role+
                            (LanVoiceHears(peer.Id)?"    •    говорит":""),text,Ink);
                    }
                    if(Button(121,481,306,39,LanIsHost?"Закрыть мир для LAN":"Покинуть LAN")){
                        bool host=LanIsHost;LanStop();ClearLanChat();if(host && started)Time.timeScale=0;return;
                    }
                    if(Button(449,481,423,39,LanVoiceMuted?$"Снять заглушение голоса [{GameKeys.Label(KeyCode.F8)}]":$"Заглушить голос [{GameKeys.Label(KeyCode.F8)}]"))ToggleLanVoiceMute();
                } else {
                    Label(121,207,878,43,"Открыть текущую экспедицию для друзей",header);
                    Label(122,267,782,33,"Порт ведущего",small);GUI.SetNextControlName("s17-lan-port");lanPortInput=GUI.TextField(new Rect(123,303,165,44),lanPortInput,5,field);
                    Label(315,311,767,34,"Ваш IPv4: "+lanLocalAddresses,small);
                    if(Button(121,379,365,48,"Открыть мир по локальной сети",true)){
                        if(!LanEndpoint("127.0.0.1",lanPortInput,out _,out int port))lanUiError="Введите порт от 1024 до 65535.";
                        else{lanUiError="";ClearLanChat();if(LanHost(port))Time.timeScale=1;}
                    }
                    Label(122,450,970,63,"Сообщите друзьям IPv4 и порт. Снаружи вашей сети подключение не требуется; переадресацию портов на роутере включать не нужно.",body,Muted);
                }
            } else {
                Label(121,211,978,39,"Подключение к миру ведущего",header);
                Label(121,275,495,28,"IPv4 ведущего",small);Label(675,275,155,28,"Порт",small);
                bool enabled=GUI.enabled;GUI.enabled=enabled&&!LanConnecting;
                GUI.SetNextControlName("lan-host");lanAddress=GUI.TextField(new Rect(121,308,527,46),lanAddress,15,field);
                GUI.SetNextControlName("s17-lan-port");lanPortInput=GUI.TextField(new Rect(675,308,169,46),lanPortInput,5,field);
                if(Button(121,383,335,48,"Подключиться",true)){
                    if(!LanEndpoint(lanAddress,lanPortInput,out var ip,out int port))lanUiError="Нужны локальный IPv4 (например 192.168.1.25) и порт от 1024 до 65535.";
                    else {lanUiError="";ClearLanChat();LanJoin(ip,port);}
                }
                GUI.enabled=enabled;
                if(LanConnecting && Button(473,383,231,48,"Отменить соединение")){LanStop();lanUiError="Соединение отменено.";}
                Label(122,459,966,66,"Адрес и порт показаны у ведущего в Настройки → Локальная сеть. Сервер назначает свободное происхождение при входе.",body,Muted);
            }
            string status=!string.IsNullOrEmpty(lanUiError)?lanUiError:LanStatus;
            if(!string.IsNullOrEmpty(status))Label(122,529,1032,52,LanPlain(status,150),body,Signal);
            if(Button(121,595,187,40,"Назад"))ExitLanPanel();
            if(started&&LanActive)Label(328,604,814,27,$"[{GameKeys.Label(KeyCode.T)}] Чат   {VoiceHudLabel}   [{GameKeys.Label(KeyCode.F8)}] Звук",small,Muted);
        }

        void DrawLanChat()
        {
            if(!started || (!lanChatOpen && Event.current.type!=EventType.Repaint))return;
            if(lanMessageStyle==null){lanMessageStyle=new GUIStyle(small){wordWrap=true,richText=false,clipping=TextClipping.Clip};lanTagStyle=new GUIStyle(small){richText=false};}
            var e=Event.current;
            if(lanChatOpen && e.type==EventType.KeyDown){
                if(lanOpeningKey && GameKeys.Matches(KeyCode.T,e)){e.Use();return;}
                if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter){TrySendLanDraft();e.Use();return;}
                if(e.keyCode==KeyCode.Escape){RouteMenuEscape(true);e.Use();return;}
            }
            float x=14-uiPadX/uiScale, baseY=605+uiPadY/uiScale;
            const float w=446;
            if(!lanChatOpen){
                int first=lanLines.Count;
                while(first>0&&lanLines.Count-first<2&&Time.unscaledTime-lanLines[first-1].Received<7)first--;
                float h=26+(lanLines.Count-first)*26;
                RustPanel(new Rect(x,baseY-h,w,h),new Color32(22,24,26,225),Edge,.04f);
                string channel=!LanActive?"ЛОКАЛЬНО":(OnlineActive?"ОНЛАЙН ":"LAN ")+LanRoster.Count+"/5";
                Label(x+9,baseY-h+3,w-16,23,channel+$"   [{GameKeys.Label(KeyCode.T)}] ЧАТ   "+VoiceHudLabel,lanTagStyle,LanVoiceTransmitting?Signal:Ink);
                for(int i=first;i<lanLines.Count;i++){
                    var row=lanLines[i];Label(x+9,baseY-h+26+(i-first)*26,w-16,24,row.Preview,lanTagStyle,Ink);
                }
                return;
            }
            const float hOpen=274;float top=baseY-hOpen;
            RustPanel(new Rect(x,top,w,hOpen),new Color32(22,24,26,247),Edge,.08f);
            Fill(new Rect(x,top,3,hOpen),RustAccent);
            Label(x+11,top+7,w-22,25,LanActive?"СВЯЗЬ ОТРЯДА   /   "+LanRoster.Count+" ИГРОКОВ":"ЛОКАЛЬНЫЕ ЗАПИСИ   /   ВИДНЫ ТОЛЬКО ВАМ",lanTagStyle,Moss);
            const float contentW=w-44, viewportH=152;
            // Measure once per message per GUI pass: the scroll extent and row placement must agree.
            float total=4;
            for(int i=0;i<lanLines.Count;i++){
                lanMeasureContent.text=lanLines[i].Body;
                float lh=Mathf.Max(21,lanMessageStyle.CalcHeight(lanMeasureContent,contentW));
                lanRowHeights[i]=lh; total+=23+lh+4;
            }
            if(lanAutoScroll){lanScroll.y=Mathf.Max(0,total-viewportH);lanAutoScroll=false;}
            lanScroll=GUI.BeginScrollView(new Rect(x+10,top+38,w-20,viewportH),lanScroll,new Rect(0,0,contentW,Mathf.Max(viewportH,total)),false,false);
            float y=2;
            for(int i=0;i<lanLines.Count;i++){
                var row=lanLines[i];
                Label(1,y,contentW,22,row.Header,lanTagStyle,LanInks[(row.Sender&int.MaxValue)%LanInks.Length]);y+=23;
                float lh=lanRowHeights[i];
                Label(1,y,contentW,lh,row.Body,lanMessageStyle,Ink);y+=lh+4;
            }
            GUI.EndScrollView();
            GUI.SetNextControlName(LanChatField);
            lanDraft=GUI.TextField(new Rect(x+11,top+196,w-22,40),lanDraft,LanChatLimit,field);
            if(GUI.GetNameOfFocusedControl()!=LanChatField)GUI.FocusControl(LanChatField);
            Label(x+12,top+243,w-22,22,LanActive?"Enter: отправить   Esc: закрыть":"Enter: записать для себя   Esc: закрыть",lanTagStyle,Muted);
        }
    }
}
