using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ConsoleFieldName="mobCommand";
        const int ConsoleFieldLimit=64;
        static readonly string[] ConsoleVerbs={
            "summon","despawn","players","tp","rt","map","streamdebug","creative","noclip","flyspeed","help","time","время","weather","spawn","mobs","items","give","arsenal","wildlife","ruins","руины",
            "саммон","призвать","убрать","креатив","ноуклип","погода","спавн","мобы","арсенал","помощь","справка"
        };
        static readonly string[] ConsoleToggles={"on","off","status"};
        static readonly string[] SummonEnglish={"car"},SummonRussian={"машину","машина","машины","машин","авто"};
        static readonly string[] DespawnEnglish={"cars","animals"},DespawnRussian={"животных","машины","машин","авто","машину","машина"};
        static readonly string[] VehicleEnglish={"jeep","pickup","rustcar"},VehicleRussian={"джип","пикап","внедорожник","пикап17"};
        static readonly string[] ConsoleTimes={"00:00","07:14","12:00","18:00","morning","noon","night"};
        static readonly string[] WeatherEnglish={"sun","cloudy","auto"},WeatherRussian={"ясно","пасмурно","авто"};

        readonly List<string> consoleCompletion=new List<string>();
        readonly HashSet<string> completionWords=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<string> ConsoleCompletionChoices=>consoleCompletion;
        string completionOriginal,completionApplied;
        int completionStart,completionEnd,completionCaret,completionIndex=-1,completionTabFrame=-2;
        bool completionNoMatch;
        int consoleTabCaret=-1;
        readonly List<string> completionEarlier=new List<string>(3);

        void ResetConsoleCompletion()
        {
            consoleTabCaret=-1;
            consoleCompletion.Clear();completionWords.Clear();completionEarlier.Clear();
            completionOriginal=completionApplied=null;completionIndex=-1;completionNoMatch=false;
        }

        static bool ConsoleCyrillic(string word)
        {
            foreach(char c in word)if(c>='\u0400'&&c<='\u052f')return true;
            return false;
        }
        static bool ConsoleSummonWord(string word)=>word=="summon"||(word=="саммон"||word=="самон")||word=="призвать";
        static bool ConsoleSpawnWord(string word)=>word=="spawn"||word=="спавн";
        static bool ConsoleToggleWord(string word)=>word=="streamdebug"||word=="creative"||word=="креатив";
        static bool ConsoleWeatherWord(string word)=>word=="weather"||word=="погода";
        static bool ConsoleTimeWord(string word)=>word=="time"||word=="время";

        // This is the same KeyDown route called by DrawConsole before the text edit control.
        // Tab cannot enter the command dispatcher and is ignored by other panels.
        bool RouteConsoleCompletionEvent(Event e,int cursor,int selection,int frame,out int nextCaret)
        {
            nextCaret=Mathf.Clamp(cursor,0,consoleInput.Length);
            if(!started||panel!=Panel.Console||e==null||
                (e.type!=EventType.KeyDown&&e.type!=EventType.KeyUp)||
                (e.keyCode!=KeyCode.Tab&&e.character!='\t'))return false;
            if(e.type==EventType.KeyDown&&completionTabFrame!=frame&&!e.alt&&!e.control&&!e.command){
                completionTabFrame=frame;
                nextCaret=CompleteConsoleToken(nextCaret,Mathf.Clamp(selection,0,consoleInput.Length),e.shift);
            }
            e.Use();
            return true;
        }

        int CompleteConsoleToken(int cursor,int selection,bool reverse)
        {
            if(consoleCompletion.Count>0 && completionApplied==consoleInput && completionCaret==cursor && selection==cursor){
                int n=consoleCompletion.Count;
                completionIndex=completionIndex<0?(reverse?n-1:0):(completionIndex+(reverse?n-1:1))%n;
                return InsertConsoleChoice();
            }

            ResetConsoleCompletion();
            string line=consoleInput;
            int first=cursor,last=cursor;
            while(first>0&&!char.IsWhiteSpace(line[first-1]))first--;
            while(last<line.Length&&!char.IsWhiteSpace(line[last]))last++;
            // A selection may narrow one token, but completing never replaces full hand-written arguments.
            if(selection<first||selection>last)return cursor;
            int prefixEnd=Math.Min(cursor,selection),suffixStart=Math.Max(cursor,selection);
            if(first<prefixEnd&&prefixEnd>line.Length)return cursor;
            string prefix=line.Substring(first,prefixEnd-first),suffix=line.Substring(suffixStart,last-suffixStart);
            int i=0;
            while(i<first){
                while(i<first&&char.IsWhiteSpace(line[i]))i++;
                int start=i;
                while(i<first&&!char.IsWhiteSpace(line[i]))i++;
                if(i>start)completionEarlier.Add(line.Substring(start,i-start).ToLowerInvariant());
            }

            void Offer(string word)
            {
                if(word.Length<prefix.Length+suffix.Length ||
                    line.Length-(last-first)+word.Length>ConsoleFieldLimit ||
                    !word.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||
                    !word.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))return;
                if(completionWords.Add(word))consoleCompletion.Add(word);
            }
            void OfferAll(string[] words){foreach(string word in words)Offer(word);}
            void Bilingual(string[] latin,string[] cyrillic,bool defaultRussian)
            {
                bool ru=ConsoleCyrillic(prefix)||ConsoleCyrillic(suffix)||(prefix.Length==0&&suffix.Length==0&&defaultRussian);
                OfferAll(ru?cyrillic:latin);
                if(prefix.Length>0||suffix.Length>0)OfferAll(ru?latin:cyrillic);
            }

            int slot=completionEarlier.Count;
            if(slot==0)OfferAll(ConsoleVerbs);
            else {
                string verb=completionEarlier[0];
                bool ru=ConsoleCyrillic(verb);
                if(slot==1){
                    if(ConsoleSummonWord(verb)){Bilingual(SummonEnglish,SummonRussian,ru);Bilingual(SummonAnimalEnglish,SummonAnimalRussian,ru);}
                    else if(ConsoleSpawnWord(verb))Bilingual(SummonEnglish,SummonRussian,ru);
                    else if(verb=="despawn"||verb=="убрать")Bilingual(DespawnEnglish,DespawnRussian,ru);
                    else if(verb=="map")Offer("reveal");
                    else if(ConsoleToggleWord(verb))OfferAll(ConsoleToggles);
                    else if(verb=="tp"||verb=="тп"){
                        foreach(var p in LanRoster)if(p.Id!=LanSelfId)Offer("#"+p.Id);
                        foreach(var d in GetRtDestinations())Offer(d.Id);
                    }else if(verb=="rt"){foreach(var d in GetRtDestinations())Offer(d.Id);}
                    else if(verb=="flyspeed")OfferAll(new[]{"15","40","70","100"});
                    else if(ConsoleWeatherWord(verb))Bilingual(WeatherEnglish,WeatherRussian,ru);
                    else if(ConsoleTimeWord(verb))OfferAll(ConsoleTimes);
                    else if(verb=="give")OfferAll(Supplies.Id);
                    else if(verb=="arsenal"||verb=="арсенал")OfferAll(ArsenalGroups);
                    else if(verb=="wildlife")OfferAll(FaunaTokens);
                    else if(verb=="ruins"||verb=="руины")OfferAll(new[]{"camp","house","farm","shelter","substation","car"});
                    if(ConsoleSpawnWord(verb)){
                        bool withScp=prefix.StartsWith("scp-",StringComparison.OrdinalIgnoreCase);
                        foreach(var code in SCPRegistryManager.ConsoleCodes(Profiles))Offer(withScp?"scp-"+code:code);
                    }
                } else if(slot==2&&(verb=="tp"||verb=="тп")&&completionEarlier[1]=="rt"){
                    foreach(var d in GetRtDestinations())Offer(prefix.StartsWith("rt_",StringComparison.OrdinalIgnoreCase)?d.Id:d.Id.Substring(3));
                } else if(slot==2&&(ConsoleSummonWord(verb)||ConsoleSpawnWord(verb))&&CarCommandTarget(completionEarlier[1])){
                    Bilingual(VehicleEnglish,VehicleRussian,ru);
                }
            }

            if(consoleCompletion.Count==0){completionNoMatch=true;return cursor;}
            completionStart=first;completionEnd=last;completionOriginal=line;
            if(slot==0&&string.IsNullOrWhiteSpace(line)){
                completionApplied=line;completionCaret=cursor;
                return cursor; // show possibilities first rather than inserting a command in an untouched prompt
            }
            completionIndex=reverse?consoleCompletion.Count-1:0;
            return InsertConsoleChoice();
        }

        int InsertConsoleChoice()
        {
            string word=consoleCompletion[completionIndex];
            int slot=completionEarlier.Count;
            bool next=slot==0&&(ConsoleSummonWord(word)||ConsoleSpawnWord(word)||ConsoleToggleWord(word)||ConsoleWeatherWord(word)||ConsoleTimeWord(word)||
                word=="despawn"||word=="убрать"||word=="give"||word=="arsenal"||word=="арсенал")||
                slot==1&&(ConsoleSummonWord(completionEarlier[0])||ConsoleSpawnWord(completionEarlier[0]))||
                slot==1&&completionEarlier[0]=="give";
            if(next&&consoleCompletion.Count==1&&completionEnd==completionOriginal.Length &&
                completionOriginal.Length-(completionEnd-completionStart)+word.Length<ConsoleFieldLimit)word+=" ";
            consoleInput=completionOriginal.Substring(0,completionStart)+word+completionOriginal.Substring(completionEnd);
            completionApplied=word.EndsWith(" ",StringComparison.Ordinal)?null:consoleInput;
            completionCaret=completionStart+word.Length;
            return completionCaret;
        }

        string ConsoleCompletionHint()
        {
            if(completionNoMatch)return "Нет совпадений. Введите help для списка команд.";
            if(consoleCompletion.Count==0)return "";
            var hint=new StringBuilder("Варианты: ");
            int start=completionIndex<0?0:Math.Max(0,completionIndex-3);
            int end=Math.Min(start+6,consoleCompletion.Count);
            if(start>0)hint.Append("… · ");
            for(int i=start;i<end;i++){
                if(i!=start)hint.Append(" · ");
                if(i==completionIndex)hint.Append("‹").Append(consoleCompletion[i]).Append("›");
                else hint.Append(consoleCompletion[i]);
            }
            if(end<consoleCompletion.Count)hint.Append(" · …");
            return hint.ToString();
        }

        // Unity may re-focus a single-line field on Tab and select all during its next
        // text-field pass. Consume both edges, then confirm the caret after that field draws.
        bool HandleConsoleTabEditor(Event e,TextEditor editor,int frame)
        {
            bool isDown=e.type==EventType.KeyDown;
            bool current=editor!=null&&editor.text==consoleInput;
            int cursor=current?editor.cursorIndex:consoleInput.Length;
            int anchor=current?editor.selectIndex:cursor;
            bool tab=(e.keyCode==KeyCode.Tab||e.character=='\t')&&(isDown||e.type==EventType.KeyUp);
            if(!tab){
                if(isDown||e.type==EventType.MouseDown||e.type==EventType.MouseDrag)consoleTabCaret=-1;
                return false;
            }
            // Only Tab interprets an IMGUI select-all as the caret at the end of the draft.
            // Ctrl+A followed by typing or an intentional mouse/keyboard selection stays native.
            if(cursor!=anchor&&Math.Min(cursor,anchor)==0&&Math.Max(cursor,anchor)==consoleInput.Length)
                cursor=anchor=consoleInput.Length;
            if(consoleTabCaret>=0&&completionTabFrame==frame)cursor=anchor=consoleTabCaret;
            if(!RouteConsoleCompletionEvent(e,cursor,anchor,frame,out int caret))return false;
            if(isDown){consoleTabCaret=caret;SetConsoleCaret(editor,caret);}
            return true;
        }

        void FinishConsoleTabCaret(TextEditor editor,bool repainted)
        {
            if(consoleTabCaret<0||editor==null)return;
            SetConsoleCaret(editor,consoleTabCaret);
            if(repainted)consoleTabCaret=-1;
        }

        TextEditor FocusedConsoleEditor()
        {
            int id=GUIUtility.keyboardControl;
            return id>0&&GUI.GetNameOfFocusedControl()==ConsoleFieldName?
                GUIUtility.GetStateObject(typeof(TextEditor),id) as TextEditor:null;
        }

        void SetConsoleCaret(TextEditor editor,int caret)
        {
            if(editor==null)return;
            editor.text=consoleInput;
            editor.cursorIndex=editor.selectIndex=Mathf.Clamp(caret,0,consoleInput.Length);
        }
    }
}
