using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Sector17
{
    [Serializable]internal sealed class OnlinePerson{public string id="",nick="",room="";public bool online=false;}
    internal sealed partial class SectorGame
    {
        [Serializable]sealed class ApiReply{public string id="",nick="",room="",ticket="",error="";public OnlinePerson[] friends=null,incoming=null,outgoing=null;}
        [Serializable]sealed class Registration{public string nick,token;}
        [Serializable]sealed class FriendArg{public string id;}
        [Serializable]sealed class RoomArg{public string room;}
        static readonly OnlinePerson[] Nobody=Array.Empty<OnlinePerson>();
        ApiReply onlineState=new ApiReply();OnlineTransport onlineDial;
        string onlineKey="",onlineMessage="",onlineRoom="",onlineTestKey="";
        bool onlineBooted,onlinePending,onlineAuthed;
        int onlineGeneration,onlineOpening;float onlineNext,onlineDeadline;
        internal bool OnlineReady=>onlineAuthed;
        internal bool OnlineBusy=>onlinePending||onlineOpening!=0;
        internal bool OnlineActive=>onlineRoom.Length>0&&LanActive;
        internal string OnlineRoom=>onlineRoom;
        internal string OnlineStatus=>onlineMessage;
        internal string OnlineSelfId=>onlineState.id??"";
        internal string OnlineNick=>onlineState.nick??"";
        internal OnlinePerson[] OnlineFriends=>onlineState.friends??Nobody;
        internal OnlinePerson[] OnlineInbound=>onlineState.incoming??Nobody;
        internal OnlinePerson[] OnlineOutbound=>onlineState.outgoing??Nobody;
        static bool OnlineId(string s){
            if(s==null||s.Length!=10)return false;foreach(char c in s)if(!(c>='A'&&c<='Z'||c>='0'&&c<='9'))return false;return true;
        }
        static string ApiMessage(string e,long code){
            if(code==401)return "Сервер не принял профиль. Проверьте подключение и повторите вход.";
            if(code==403)return "В эту комнату могут войти только друзья её создателя.";
            if(code==404)return "Игрок или комната не найдены.";
            if(code==409)return "Действие недоступно: комната заполнена или состояние уже изменилось.";
            if(code==429)return "Слишком много запросов. Попробуйте чуть позже.";
            if(code==400)return "Проверьте код игрока и позывной.";
            return "Сервер недоступен. Локальная игра работает независимо.";
        }
        void OnlineBoot(){
            if(onlineBooted)return;onlineBooted=true;
            if(verifying||Application.isBatchMode||Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-check")>=0)return;
            try{if(OnlineIdentity.Exists)onlineKey=OnlineIdentity.Read(false);}
            catch(Exception){onlineMessage="Не удалось прочитать профиль Windows. Прежний профиль не изменён.";}
        }
        bool Key(bool create){
            OnlineBoot();if(onlineKey.Length>0)return true;
            if(onlineTestKey.Length>0){onlineKey=onlineTestKey;return true;}
            if(verifying||Application.isBatchMode)return false;
            try{onlineKey=OnlineIdentity.Read(create);return onlineKey.Length>0;}
            catch(Exception){onlineMessage="Не удалось открыть ключ сетевого профиля Windows.";return false;}
        }
        void RequestOnline(string path,string json,bool bear,Action<ApiReply> done,Action failed=null){
            if(onlinePending){failed?.Invoke();return;}onlinePending=true;StartCoroutine(OnlineHttp(path,json,bear,done,failed));
        }
        IEnumerator OnlineHttp(string path,string json,bool bear,Action<ApiReply> done,Action failed){
            using(var req=new UnityWebRequest(OnlineTransport.Base+path,json==null?"GET":"POST")){
                req.downloadHandler=new DownloadHandlerBuffer();req.redirectLimit=0;req.timeout=10;
                if(json!=null){req.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));req.SetRequestHeader("Content-Type","application/json");}
                if(bear)req.SetRequestHeader("Authorization","Bearer "+onlineKey);
                // Standard system certificate validation. Do not follow redirects with credentials.
                var call=req.SendWebRequest();
                while(!call.isDone){if(req.downloadedBytes>128*1024){req.Abort();break;}yield return null;}
                ApiReply reply=null;
                if(req.downloadedBytes<=128*1024&&req.downloadedBytes>0)try{reply=JsonUtility.FromJson<ApiReply>(req.downloadHandler.text);}catch(ArgumentException){}
                onlinePending=false;
                if(req.result!=UnityWebRequest.Result.Success||reply==null){if(verifying)Debug.Log("Sector17 online HTTP status "+req.responseCode+" phase "+path);onlineMessage=ApiMessage(reply?.error,req.responseCode);onlineNext=Time.unscaledTime+20;failed?.Invoke();yield break;}
                done?.Invoke(reply);
            }
        }
        internal void OnlineRegister(string nick){
            if(OnlineBusy||!Key(true))return;nick=LanSession.Clean(nick??"");
            if(nick.Length<2||nick.Length>24){onlineMessage="Позывной: от 2 до 24 символов.";return;}
            RequestOnline("/register",JsonUtility.ToJson(new Registration{nick=nick,token=onlineKey}),false,r=>{
                if(!OnlineId(r.id)){onlineMessage="Сервер не вернул профиль.";return;}
                onlineState.id=r.id;onlineState.nick=r.nick;onlineAuthed=true;onlineMessage="Профиль сохранён.";OnlineRefresh();});
        }
        internal void OnlineRefresh(){
            if(OnlineBusy||!Key(false))return;onlineNext=Time.unscaledTime+18;
            RequestOnline("/state",null,true,r=>{
                if(!OnlineId(r.id)){onlineMessage="Недоступны данные профиля.";return;}
                onlineState=r;onlineAuthed=true;
                if(onlineMessage==""||onlineMessage.StartsWith("Сервер недоступен",StringComparison.Ordinal))onlineMessage="Связь с сервером установлена.";});
        }
        void FriendAction(string op,string id){
            if(OnlineBusy||!OnlineReady)return;id=(id??"").Trim().ToUpperInvariant();
            if(!OnlineId(id)||id==OnlineSelfId){onlineMessage="Нужен десятизначный код другого игрока.";return;}
            RequestOnline("/friends/"+op,JsonUtility.ToJson(new FriendArg{id=id}),true,r=>{onlineMessage="Список друзей обновлён.";OnlineRefresh();});
        }
        internal void OnlineRequest(string id)=>FriendAction("request",id);
        internal void OnlineAccept(string id)=>FriendAction("accept",id);
        internal void OnlineDecline(string id)=>FriendAction("decline",id);
        internal void OnlineRemove(string id)=>FriendAction("remove",id);
        internal void OnlineHost(){OpenOnline(true,"");}
        internal void OnlineJoin(string room){OpenOnline(false,room);}
        void OpenOnline(bool host,string room){
            if(OnlineBusy||!OnlineReady||lan!=null)return;
            if(host&&(!started||world==null||state==null||!ValidRole(state.role))||!host&&started){onlineMessage="Создатель открывает свой мир, а друзья входят из главного меню.";return;}
            if(!host&&(String.IsNullOrEmpty(room)||room.Length>96)){onlineMessage="Мир друга закрыт.";return;}
            int generation=++onlineGeneration;onlineOpening=host?1:2;onlineMessage="Соединение с сервером…";
            RequestOnline(host?"/rooms":"/rooms/join",host?"{}":JsonUtility.ToJson(new RoomArg{room=room}),true,r=>{
                if(generation!=onlineGeneration)return;
                if(String.IsNullOrEmpty(r.room)||r.room.Length>96||String.IsNullOrEmpty(r.ticket)||r.ticket.Length>512){ClearOnlineRoom();onlineMessage="Сервер не выдал доступ к комнате.";return;}
                onlineRoom=r.room;onlineDeadline=Time.unscaledTime+15;
                try{onlineDial=new OnlineTransport(r.ticket);SetLanBackground();}
                catch(Exception){ClearOnlineRoom();onlineMessage="Не удалось установить защищённое соединение.";}
            },()=>{if(generation==onlineGeneration)ClearOnlineRoom();});
        }
        internal void OnlineStop(){if(onlineRoom.Length>0&&lan!=null)LanStop();else {ClearOnlineRoom();if(lanBackgroundSet&&lan==null){Application.runInBackground=lanWasBackground;lanBackgroundSet=false;}}}
        void ClearOnlineRoom(){onlineGeneration++;onlineRoom="";onlineOpening=0;onlineDial?.Dispose();onlineDial=null;}
        void TickOnline(){
            OnlineBoot();
            if(onlineOpening!=0&&onlineDial!=null){
                if(onlineDial.Closed||Time.unscaledTime>=onlineDeadline){if(verifying)Debug.Log("Sector17 online WSS: "+onlineDial.Failure);OnlineStop();onlineMessage="Сервер не открыл защищённое соединение.";return;}
                if(onlineDial.Open){
                    int mode=onlineOpening;var relay=onlineDial;onlineDial=null;onlineOpening=0;
                    bool ok=false;
                    if(mode==1&&started){ok=StartWorldHost(27817,relay);}
                    else if(mode==2&&!started&&lan==null){
                        string endpoint="online:"+onlineRoom;if(endpoint!=lastEndpoint)joinTicket="";
                        var s=NewLan();s.Nick=OnlineNick;if(s.JoinRelay(relay,joinTicket)){lastEndpoint=endpoint;lan=s;lanStatus=s.Status;lanApplied.Clear();ok=true;}else s.Dispose();
                    }
                    if(!ok){relay.Dispose();OnlineStop();onlineMessage="Не удалось открыть сетевой мир.";return;}
                    onlineMessage=mode==1?"Мир открыт для друзей через сервер.":"Вход в мир друга…";
                }
            }
            if(!OnlineBusy&&onlineKey.Length>0&&Time.unscaledTime>=onlineNext)OnlineRefresh();
        }
    }
}
