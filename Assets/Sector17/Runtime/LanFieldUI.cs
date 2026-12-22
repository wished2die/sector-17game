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
            internal string At,Label,Body;internal int Sender;internal float Received;
        }
        static readonly Color[] LanInks={new Color(.98f,.77f,.41f),new Color(.56f,.90f,.78f),new Color(.56f,.80f,.99f),new Color(.94f,.67f,.83f),new Color(.76f,.81f,.99f)};
        readonly List<FieldLine> lanLines=new List<FieldLine>(LanChatHistory);
        string lanAddress="",lanPortInput="27817",lanLocalAddresses="",lanUiError="",lanDraft="";
        Panel lanBack=Panel.Main;
        bool lanChatOpen,lanHadSession,lanAutoScroll,lanOpeningKey;
        float lanHoldFrom=-1;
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
            lanChatOpen=lanHadSession=lanOpeningKey=false;lanDraft="";lanHoldFrom=-1;
            lanLines.Clear();lanScroll=Vector2.zero;lanAutoScroll=true;
        }
        void ExitLanPanel()
        {
            CoopBack();
        }
        void CloseLanEditor()
        {
            if(!lanChatOpen)return;
            lanChatOpen=lanOpeningKey=false;lanInputFrame=Time.frameCount;lanHoldFrom=-1;lanDraft="";
            SetCursor();
        }
        void TrySendLanDraft()
        {
            string value=LanPlain(lanDraft,LanChatLimit);
            if(value.Length>0 && !LanSendText(value)){Notice("Сообщение не отправлено. Проверьте подключение или попробуйте ещё раз.");return;}
            CloseLanEditor();
        }
        // Called before other gameplay hotkeys; keep network and voice ticking even while typing.
        bool PollLanUiInput()
        {
            if(lanHadSession && !LanActive){bool was=lanChatOpen;ClearLanChat();if(was){lanInputFrame=Time.frameCount;SetCursor();}}
            lanHadSession=LanActive;
            if(RouteMenuEscape(Input.GetKeyDown(KeyCode.Escape)) || RouteInventoryClose(GameKeys.Down(KeyCode.Tab)))return true;
            if(panel==Panel.Lan){
                if(Input.GetKeyDown(KeyCode.Escape)){lanInputFrame=Time.frameCount;ExitLanPanel();}
                return true;
            }
            if(!started||!LanActive||panel.HasValue){if(lanChatOpen)CloseLanEditor();return lanInputFrame==Time.frameCount;}
            if(lanChatOpen){
                if(!Application.isFocused||Input.GetKeyDown(KeyCode.Escape)){CloseLanEditor();return true;}
                if(!GameKeys.Held(KeyCode.T)){lanOpeningKey=false;lanHoldFrom=-1;}
                else if(!lanOpeningKey){
                    if(lanHoldFrom<0)lanHoldFrom=Time.unscaledTime;
                    if(Time.unscaledTime-lanHoldFrom>=.45f)CloseLanEditor();
                }
                return true;
            }
            if(Application.isFocused && (GameKeys.Down(KeyCode.T)) && lanInputFrame!=Time.frameCount){
                lanChatOpen=lanOpeningKey=lanAutoScroll=true;lanInputFrame=Time.frameCount;lanDraft="";lanHoldFrom=-1;
                ResetStrike();holding=null;interactionTime=0;Running=false;SetCursor();return true;
            }
            return lanInputFrame==Time.frameCount;
        }

        partial void OnLanChat(int senderId,string label,string text)
        {
            string bodyText=LanPlain(text,LanChatLimit);if(bodyText.Length==0)return;
            string who=LanPlain(label,32);if(who.Length==0)who="Участник";
            if(lanLines.Count==LanChatHistory)lanLines.RemoveAt(0);
            lanLines.Add(new FieldLine{Sender=senderId,Label=who,Body=bodyText,At=DateTime.Now.ToString("HH:mm"),Received=Time.unscaledTime});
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
                    Label(122,267,782,33,"Порт ведущего",small);lanPortInput=GUI.TextField(new Rect(123,303,165,44),lanPortInput,5,field);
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
                lanPortInput=GUI.TextField(new Rect(675,308,169,46),lanPortInput,5,field);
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
            if(started&&LanActive)Label(328,604,814,27,$"[{GameKeys.Label(KeyCode.T)}] Чат   [{GameKeys.Label(KeyCode.V)}] Говорить   [{GameKeys.Label(KeyCode.F8)}] Звук   •   "+LanPlain(LanVoiceStatus,66),small,Muted);
        }

        void DrawLanChat()
        {
            DrawNoiseMaskOverlay();
            if(!LanActive||!started)return;
            if(lanMessageStyle==null){lanMessageStyle=new GUIStyle(small){wordWrap=true,richText=false,clipping=TextClipping.Clip};lanTagStyle=new GUIStyle(small){richText=false};}
            var e=Event.current;
            if(lanChatOpen && e.type==EventType.KeyDown){
                if(lanOpeningKey && GameKeys.Matches(KeyCode.T,e)){e.Use();return;}
                if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter){TrySendLanDraft();e.Use();return;}
                if(e.keyCode==KeyCode.Escape){CloseLanEditor();e.Use();return;}
            }
            float x=14-uiPadX/uiScale, baseY=605+uiPadY/uiScale;
            const float w=446;
            if(!lanChatOpen){
                int first=lanLines.Count;
                while(first>0&&lanLines.Count-first<2&&Time.unscaledTime-lanLines[first-1].Received<7)first--;
                float h=26+(lanLines.Count-first)*26;
                Fill(new Rect(x,baseY-h,w,h),new Color(.023f,.047f,.045f,.84f));
                string mic=LanVoiceTransmitting?"МИКРОФОН: ЭФИР":LanVoiceMuted?"ЗВУК ВЫКЛ":$"[{GameKeys.Label(KeyCode.V)}] ГОЛОС";
                Label(x+9,baseY-h+3,w-16,23,(OnlineActive?"ОНЛАЙН ":"LAN ")+LanRoster.Count+$"/5   [{GameKeys.Label(KeyCode.T)}] ЧАТ   "+mic,lanTagStyle,LanVoiceTransmitting?Signal:Moss);
                for(int i=first;i<lanLines.Count;i++){
                    var row=lanLines[i];Label(x+9,baseY-h+26+(i-first)*26,w-16,24,row.Label+": "+row.Body,lanTagStyle,Ink);
                }
                return;
            }
            const float hOpen=274;float top=baseY-hOpen;
            Fill(new Rect(x,top,w,hOpen),new Color(.02f,.045f,.048f,.97f));
            Fill(new Rect(x,top,3,hOpen),Moss);
            Label(x+11,top+7,w-22,25,"СВЯЗЬ ОТРЯДА   /   "+LanRoster.Count+" ИГРОКОВ",lanTagStyle,Moss);
            const float contentW=w-44, viewportH=152;
            float total=4;foreach(var row in lanLines)total+=23+Mathf.Max(21,lanMessageStyle.CalcHeight(new GUIContent(row.Body),contentW))+4;
            if(lanAutoScroll){lanScroll.y=Mathf.Max(0,total-viewportH);lanAutoScroll=false;}
            lanScroll=GUI.BeginScrollView(new Rect(x+10,top+38,w-20,viewportH),lanScroll,new Rect(0,0,contentW,Mathf.Max(viewportH,total)),false,false);
            float y=2;
            foreach(var row in lanLines){
                Label(1,y,contentW,22,row.At+"   "+row.Label,lanTagStyle,LanInks[(row.Sender&int.MaxValue)%LanInks.Length]);y+=23;
                float lh=Mathf.Max(21,lanMessageStyle.CalcHeight(new GUIContent(row.Body),contentW));
                Label(1,y,contentW,lh,row.Body,lanMessageStyle,Ink);y+=lh+4;
            }
            GUI.EndScrollView();
            GUI.SetNextControlName(LanChatField);
            lanDraft=GUI.TextField(new Rect(x+11,top+196,w-22,40),lanDraft,LanChatLimit,field);
            if(GUI.GetNameOfFocusedControl()!=LanChatField)GUI.FocusControl(LanChatField);
            Label(x+12,top+243,w-22,22,"Enter: отправить   Esc/удержать T: закрыть",lanTagStyle,Muted);
        }
    }
}
