using System;
using TMPro;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        float rustLifeBegan=-1,rustLifeSeconds=-1;
        string rustFatalCause;
        TextMeshProUGUI rustPinOutput; UnityEngine.UI.Image rustPinLamp;
        string rustPinShown;
        /// <summary>Starts a session clock only after Begin actually succeeds.</summary>
        internal void RustStartLife(){rustLifeBegan=Time.time;rustLifeSeconds=-1;rustFatalCause=null;}
        internal void RustFreezeLife(){if(rustLifeSeconds<0&&rustLifeBegan>=0)rustLifeSeconds=Mathf.Max(0,Time.time-rustLifeBegan);}
        /// <summary>Pass only a lethal source proven by the damage caller; never guess from the last nearby mob.</summary>
        internal void RustMarkFatal(string cause){if(state!=null&&health<=0&&!string.IsNullOrWhiteSpace(cause))rustFatalCause=cause;}
        void RustDeath()
        {
            RustFreezeLife();RustFoundation("Lost","Вы погибли","ЭКСПЕДИЦИЯ   /   СВЯЗЬ ПОТЕРЯНА","skull");
            RustBlock("Death.Rule",new Rect(132,219,5,157),RustRed);
            RustWord("Death.Cause.Label",new Rect(158,213,800,33),"ПРИЧИНА",15,RustAsh,true);
            RustWord("Death.Cause",new Rect(156,244,964,51),string.IsNullOrEmpty(rustFatalCause)?"Причина не установлена":rustFatalCause,30,RustPale,true);
            string duration="Нет данных";if(rustLifeSeconds>=0){var span=TimeSpan.FromSeconds(rustLifeSeconds);duration=((int)span.TotalHours).ToString("00")+":"+span.Minutes.ToString("00")+":"+span.Seconds.ToString("00");}
            RustWord("Death.Time",new Rect(158,312,870,48),"Время в этой экспедиции:   "+duration,21,RustPale);
            RustWord("Death.Checkpoint",new Rect(132,414,990,62),lanGuestWorld?"Возвращение доступно по правилам сетевого мира.":"Оператор вышлет команду из последней контрольной точки на базе.",18,RustAsh);
            RustButton(new Rect(132,511,412,60),"Respawn","Возродиться на базе",()=>{if(state!=null&&panel==Panel.Lost)Begin(state.seed,state.role,respawn:true);},true,state!=null);
            RustButton(new Rect(562,511,270,60),"Main","Главное меню",BackToTitle);
        }
        void RustLock()
        {
            RustFoundation("Keypad","Грузовой шлюз","B3   /   КОНТРОЛЬ ДОСТУПА","lock");
            RustWord("Keypad.Prompt",new Rect(134,213,500,49),"Введите код доступа",28,RustPale,true);
            RustWord("Keypad.Rules",new Rect(135,275,463,84),"Четыре цифры. Неверный код включает тревогу. После открытия у вас 12 секунд на проход.",18,RustAsh);
            bool card=state!=null&&AccessLevel>=3;
            RustButton(new Rect(135,387,454,48),"Card",card?"Использовать допуски":"Требуются допуски трёх отделов",()=>SubmitAccess(true),false,card);
            if(state!=null&&state.notes.Contains(6))RustWord("Keypad.Note",new Rect(135,448,462,44),"Стикер техника: "+catalog.logs[6].Split('\n')[0],19,RustPale);
            RustButton(new Rect(135,552,256,51),"Back","Отменить [Esc]",()=>Open(null));
            RustBlock("Display",new Rect(671,192,438,71),new Color(.066f,.078f,.070f,1));
            rustPinLamp=RustBlock("LED",new Rect(689,223,10,10),RustAsh);
            rustPinOutput=RustWord("PIN",new Rect(671,193,438,68),"",32,RustPale,true,true);rustPinShown=null;RustRefreshPin();
            for(int j=0;j<12;j++){int key=j==9?-2:j==11?10:(j+1)%11;RustButton(new Rect(671+(j%3)*149,279+(j/3)*75,139,62),"Key."+j,key==-2?"C":key==10?"ВВОД":key.ToString(),()=>RustPressKey(key),key==10);}
        }
        void RustRefreshPin()
        {
            var s=codeBuffer??"";if(s==rustPinShown)return;rustPinShown=s;
            if(rustPinLamp)rustPinLamp.color=s.Length==4?new Color32(183,153,76,255):new Color32(95,107,94,255);
            if(rustPinOutput)rustPinOutput.text=string.Join("      ",Array.ConvertAll(new[]{0,1,2,3},i=>i<s.Length?s[i].ToString():"_"));
        }
        void RustPressKey(int n)
        {
            if(n==-2){if(!string.IsNullOrEmpty(codeBuffer)){codeBuffer="";RustKeySound(RustAudioCue.CodeBeep);}}
            else if(n!=10||interior!=null)CodeKey(n);
            RustRefreshPin();
        }
        void RustLockInput(Event e)
        {
            RustRefreshPin();if(e.type!=EventType.KeyDown)return;
            KeyCode k=e.keyCode;int n;
            if(k>=KeyCode.Alpha0&&k<=KeyCode.Alpha9)n=k-KeyCode.Alpha0;
            else if(k>=KeyCode.Keypad0&&k<=KeyCode.Keypad9)n=k-KeyCode.Keypad0;
            else if(k==KeyCode.Backspace)n=-1;
            else if(k==KeyCode.Delete)n=-2;
            else if(k==KeyCode.Return||k==KeyCode.KeypadEnter)n=10;
            else return;
            e.Use();RustPressKey(n);
        }
    }
}
