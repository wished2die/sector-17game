using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Action IDs are their default physical keys, not localized letters. Bindings live outside world saves.
    internal static class GameKeys
    {
        internal readonly struct Row
        {
            internal readonly KeyCode Id; internal readonly string Name;
            internal Row(KeyCode id,string name){Id=id;Name=name;}
        }
        internal static readonly Row[] Rows={
            new Row(KeyCode.F,"Взаимодействовать / подобрать"),new Row(KeyCode.G,"Взаимодействие (запасная)"),
            new Row(KeyCode.E,"Фонарь / SCP-714 в руке"),new Row(KeyCode.Tab,"Открыть / закрыть рюкзак"),
            new Row(KeyCode.W,"Вперёд / газ"),new Row(KeyCode.S,"Назад / задний ход"),
            new Row(KeyCode.A,"Налево"),new Row(KeyCode.D,"Направо"),new Row(KeyCode.Space,"Прыжок / тормоз"),
            new Row(KeyCode.LeftShift,"Бег / модификатор"),new Row(KeyCode.LeftControl,"Присесть"),new Row(KeyCode.C,"Присесть (запасная)"),
            new Row(KeyCode.Y,"Перекат"),new Row(KeyCode.R,"Перезарядить / рывок"),new Row(KeyCode.Z,"Способность происхождения"),
            new Row(KeyCode.H,"Импульс / переложить предмет"),new Row(KeyCode.B,"Моргнуть"),new Row(KeyCode.X,"Применить предмет"),
            new Row(KeyCode.Q,"Постройка / выбросить из рюкзака"),new Row(KeyCode.K,"Планшет"),new Row(KeyCode.J,"Навыки"),
            new Row(KeyCode.M,"Здоровье"),new Row(KeyCode.L,"Журнал"),new Row(KeyCode.N,"Карта"),new Row(KeyCode.U,"Радио машины"),
            new Row(KeyCode.T,"Чат / личные записи"),new Row(KeyCode.I,"Сканер"),
            new Row(KeyCode.V,"Говорить (удерживать)"),new Row(KeyCode.F8,"Выключить / включить голос"),new Row(KeyCode.F3,"Счётчик FPS")
        };
        const string Pref="s17.controls.keyboard.v1";
        static KeyCode[] keys;
        static readonly Dictionary<KeyCode,int> index=BuildIndex();
        static Dictionary<KeyCode,int> BuildIndex(){var d=new Dictionary<KeyCode,int>();for(int i=0;i<Rows.Length;i++)d.Add(Rows[i].Id,i);return d;}
        static KeyCode Canonical(KeyCode code)=>code==KeyCode.RightShift?KeyCode.LeftShift:code==KeyCode.RightControl?KeyCode.LeftControl:code;
        internal static bool Allowed(KeyCode key)
        {
            key=Canonical(key);return (key>=KeyCode.A && key<=KeyCode.Z) || (key>=KeyCode.F2 && key<=KeyCode.F12) ||
                key==KeyCode.Tab || key==KeyCode.Space || key==KeyCode.LeftShift || key==KeyCode.LeftControl ||
                key==KeyCode.UpArrow||key==KeyCode.DownArrow||key==KeyCode.LeftArrow||key==KeyCode.RightArrow ||
                key==KeyCode.Home||key==KeyCode.End||key==KeyCode.PageUp||key==KeyCode.PageDown||
                key==KeyCode.Insert||key==KeyCode.Delete||key==KeyCode.Minus||key==KeyCode.Equals||key==KeyCode.Comma||
                key==KeyCode.Period||key==KeyCode.Slash||key==KeyCode.Semicolon||key==KeyCode.Quote||key==KeyCode.LeftBracket||
                key==KeyCode.RightBracket||key==KeyCode.Backslash;
        }
        internal static KeyCode[] Defaults(){var d=new KeyCode[Rows.Length];for(int i=0;i<d.Length;i++)d[i]=Rows[i].Id;return d;}
        internal static string Encode(KeyCode[] set){var s=new string[set.Length];for(int i=0;i<s.Length;i++)s[i]=((int)set[i]).ToString();return string.Join(",",s);}
        internal static KeyCode[] Decode(string raw){
            var d=Defaults();if(string.IsNullOrEmpty(raw))return d;var p=raw.Split(',');if(p.Length!=d.Length)return d;
            var parsed=new KeyCode[d.Length];var used=new HashSet<KeyCode>();
            for(int i=0;i<p.Length;i++){
                if(!int.TryParse(p[i],out int n))return d;var k=Canonical((KeyCode)n);
                if(!Allowed(k)||!used.Add(k))return d;parsed[i]=k;
            }return parsed;
        }
        static KeyCode[] Current=>keys??(keys=Decode(PlayerPrefs.GetString(Pref,"")));
        internal static bool Assign(KeyCode[] set,int row,KeyCode physical,out string message){
            var k=Canonical(physical);
            if(row<0||row>=Rows.Length||!Allowed(k)){message="Эта клавиша зарезервирована. Выберите другую.";return false;}
            int other=Array.IndexOf(set,k);
            if(other>=0 && other!=row){message="Клавиша занята: "+Rows[other].Name+". Выберите другую.";return false;}
            set[row]=k;message="Сохранено: "+Rows[row].Name+" → "+Show(k);return true;
        }
        internal static bool Save(int row,KeyCode k,out string message){if(!Assign(Current,row,k,out message))return false;
            PlayerPrefs.SetString(Pref,Encode(Current));PlayerPrefs.Save();return true;}
        internal static void Reset(){keys=Defaults();PlayerPrefs.DeleteKey(Pref);PlayerPrefs.Save();}
        internal static KeyCode Physical(KeyCode id)=>index.TryGetValue(Canonical(id),out int i)?Current[i]:id;
        internal static string Label(KeyCode id)=>Show(Physical(id));
        // Cache by physical key, not action: rebinding always resolves Physical(id) first.
        static readonly Dictionary<KeyCode,string> labels=new Dictionary<KeyCode,string>(64);
        static string Show(KeyCode k)
        {
            if(!labels.TryGetValue(k,out string value)){value=FormatLabel(k);labels.Add(k,value);}
            return value;
        }
        static string FormatLabel(KeyCode k)=>k==KeyCode.LeftShift?"Shift":k==KeyCode.LeftControl?"Ctrl":k==KeyCode.Space?"Пробел":k==KeyCode.UpArrow?"↑":k==KeyCode.DownArrow?"↓":k==KeyCode.LeftArrow?"←":k==KeyCode.RightArrow?"→":k.ToString();
        static KeyCode Alt(KeyCode k)=>k==KeyCode.LeftShift?KeyCode.RightShift:k==KeyCode.LeftControl?KeyCode.RightControl:KeyCode.None;
        internal static bool Held(KeyCode id){var k=Physical(id);var a=Alt(k);return Input.GetKey(k)||(a!=KeyCode.None&&Input.GetKey(a));}
        internal static bool Down(KeyCode id){var k=Physical(id);var a=Alt(k);return Input.GetKeyDown(k)||(a!=KeyCode.None&&Input.GetKeyDown(a));}
        internal static bool Matches(KeyCode id,Event e){
            return MatchesPhysical(Physical(id),e);
        }
        internal static bool MatchesPhysical(KeyCode k,Event e){
            if(e==null)return false;if(Canonical(e.keyCode)==Canonical(k))return true;
            if(e.keyCode!=KeyCode.None||k<KeyCode.A||k>KeyCode.Z)return false;
            const string latin="qwertyuiopasdfghjklzxcvbnm",rus="йцукенгшщзфывапролдячсмить";
            char c=char.ToLowerInvariant(e.character);int p=rus.IndexOf(c);
            if(p>=0)c=latin[p];return (int)c==(int)k;
        }
    }
}
