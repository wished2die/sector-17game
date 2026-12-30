using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Session switch only: never serialize this with an expedition.
        bool creativeMode;
        string consoleInput = "", lastCommand = "";
        string consoleResult = "Введите команду и нажмите Enter. Стрелка вверх повторяет последнюю команду.";
        // SCPRegistryManager owns the local test creature catalog.


        void DrawConsole()
        {
            Fill(new Rect(92,72,1096,340),new Color(.025f,.04f,.045f,.98f));
            Fill(new Rect(92,72,1096,3),Signal);
            Label(120,92,1020,38,"СЕКТОР 17   /   КОНСОЛЬ ИСПЫТАНИЙ",header);
            Label(120,144,400,26,"noclip   ·   creative   ·   time   ·   help",small,Ink);
            Label(540,144,621,26,"[Tab] Дополнить  ·  [Enter] Выполнить  ·  [Ё / ` / Esc] Закрыть",small,Ink);
            Label(120,180,1020,145,consoleResult,body);
            var e=Event.current;
            if(e.type==EventType.KeyDown && HandleConsoleEscape(e.keyCode==KeyCode.Escape))
            {
                e.Use();
                return;
            }
            var editor=FocusedConsoleEditor();
            if(!ConsumeConsoleToggleEvent(e) && !HandleConsoleTabEditor(e,editor,Time.frameCount) && e.type==EventType.KeyDown)
            {
                if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)
                {
                    SubmitConsoleCommand();
                    SetConsoleCaret(editor,consoleInput.Length);
                    e.Use();
                }
                else if(e.keyCode==KeyCode.UpArrow)
                {
                    ResetConsoleCompletion();
                    consoleInput=lastCommand;
                    SetConsoleCaret(editor,consoleInput.Length);
                    e.Use();
                }
            }
            Label(120,340,36,36,">",header,Signal);
            GUI.SetNextControlName(ConsoleFieldName);
            string previous=consoleInput;
            consoleInput=GUI.TextField(new Rect(155,340,996,40),consoleInput,ConsoleFieldLimit,field);
            if(previous!=consoleInput)ResetConsoleCompletion();
            if(GUI.GetNameOfFocusedControl()!=ConsoleFieldName)GUI.FocusControl(ConsoleFieldName);
            if(consoleTabCaret>=0)FinishConsoleTabCaret(FocusedConsoleEditor(),e.type==EventType.Repaint);
            var hint=ConsoleCompletionHint();
            if(hint.Length>0)Label(155,383,1011,24,hint,small);
        }

        void SubmitConsoleCommand()
        {
            ResetConsoleCompletion();
            if (string.IsNullOrWhiteSpace(consoleInput)) return;
            lastCommand = consoleInput.Trim();
            consoleResult = RunCommand(lastCommand);
            consoleInput = "";
        }

        string CreativeCommand(string[] args)
        {
            if (args.Length == 2 && (args[1] == "on" || args[1] == "off"))
                creativeMode = args[1] == "on";
            else if (!(args.Length == 1 || (args.Length == 2 && args[1] == "status")))
                return "Используйте creative on, creative off или creative status.";
            return creativeMode
                ? "Креатив: ON   ·   Рецепты и чертежи не расходуют материалы.\nВыдача: give hatchet или give stone 10. Все коды: items.\nЗдоровье, допуски и сохранение работают как обычно."
                : "Креатив: OFF   ·   Обычная стоимость рецептов и чертежей.";
        }

        string GiveCommand(string[] args)
        {
            if (!creativeMode) return "Предметы выдаются только в креативе. Введите creative on.";
            int count = 1;
            if (args.Length < 2 || args.Length > 3 || (args.Length == 3 &&
                (!int.TryParse(args[2],out count) || count < 1 || count > 999)))
                return "Используйте give <код> [1–999]. Пример: give hatchet.";
            int slot = Supplies.Slot(args[1]);
            if (slot < 0) return "Неизвестный предмет. Все коды: items.";
            if (state.pack[slot] > int.MaxValue - count) return "Достигнут предел размера стопки.";
            int granted=Receive(Supplies.Id[slot],count);
            SyncPackSlots();
            if(granted<=0)return "Не выдано: нет места или достигнут предел для этого предмета.";
            return "Выдано: " + Supplies.Name[slot] + " ×" + granted + ". В рюкзаке и на поясе всего: " + state.pack[slot];
        }

        string TimeCommand(string[] args)
        {
            if(!LegacyDayCycle)return "Время суток отключено. Постоянные сумерки.";
            const string usage="time HH:MM — 00:00–23:59; morning, noon или night. Без аргументов — текущее время.";
            if(!started||world==null||state==null)return "Сначала откройте мир.";
            if(args.Length==1)return "Текущее время: "+ClockLabel()+".\n"+usage;
            if(args.Length!=2)return usage;
            int minutes;
            switch(args[1]){
                case "morning": minutes=7*60+14;break;
                case "noon": minutes=12*60;break;
                case "night": minutes=0;break;
                default:
                    string text=args[1];
                    if(text.Length!=5||text[2]!=':'||text[0]<'0'||text[0]>'9'||text[1]<'0'||text[1]>'9'||
                        text[3]<'0'||text[3]>'9'||text[4]<'0'||text[4]>'9')return usage;
                    int hour=(text[0]-'0')*10+text[1]-'0',minute=(text[3]-'0')*10+text[4]-'0';
                    if(hour>=24||minute>=60)return usage;
                    minutes=hour*60+minute;break;
            }
            if(lanGuestWorld||(lan!=null&&!lan.Hosting))return "Время может изменить только хозяин мира.";
            if(!creativeMode)return "Смена времени отключена. Введите creative on.";
            bool wasNight=Night;
            // Seeking the current shift is not elapsed gameplay: do not advance the shift counter,
            // replay its scripted anomaly, consume resources, or overwrite the save.
            clock=ShiftLength*(minutes/1440f);
            if(wasNight!=Night)relayDown=Night;
            lastNight=Night;
            UpdateAmbience();
            if(LanIsHost)lan.PublishHostClock(clock,state.shifts);
            return "Время изменено: "+ClockLabel()+". Номер смены сохранён.";
        }

        string RunCommand(string line)
        {
            var args = line.ToLowerInvariant().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            const string help = "mimic on/off/status — добровольная имитация голоса SCP-939.\nmap reveal — снять туман войны на своей карте (creative on, одиночная игра или хозяин).\nstreamdebug on/off/status - диагностика визуального стриминга.\nplayers — участники. tp <имя или #ID> — к игроку (хозяин: creative on).\nrt [фильтр] [страница] — список крупных построек. tp rt_<id> или tp rt <id> — к постройке.\nspawn <номер> [количество] — вызвать от 1 до 20 существ. Пример: spawn 049-2 3\nmobs — список номеров. despawn — убрать тестовых существ в текущей локации.\ncreative on / off / status — бесплатный крафт и установка приборов.\nnoclip — переключить полёт. flyspeed <1–100> — скорость в м/с.\nitems / arsenal — списки предметов. give <код> [1–999] — выдача в креативе.\nsummon car [jeep|pickup|rustcar] — вызвать машину. despawn cars — убрать тестовые машины.\ntime - постоянные сумерки; смена времени отключена.\nweather sun / cloudy / auto — ясно, пасмурно или смена погоды.\nsummon <животное> - вызвать перед собой; summon и пробел, затем Tab для перебора. despawn animals - убрать только тестовых животных.\nwildlife [roe|deer|boar|wolf|fox|hare|sheep|ram|pig|cow|goat|chicken|rooster|hen] - показать животное или место обитания на карте.\nruins [camp|house|farm|shelter|substation|car] — метка ближайших развалин или сломанной машины.";
            if (args.Length == 0) return help;
            switch (args[0])
            {
                case "help": case "помощь": case "справка": return help;
                case "mimic": return VoiceMimicCommand(args);
                case "streamdebug": return StreamDebugCommand(args);
                case "map": return SurveyMapCommand(args);
                case "rt": return RtListCommand(args);
                case "players": case "игроки": return TpList();
                case "tp": case "тп": return TpCommand(args);
                case "summon": case "саммон": case "призвать": case "самон": return SummonWorldCommand(args);
                case "creative": case "креатив": return CreativeCommand(args);
                case "noclip": case "ноуклип": return NoclipCommand(args);
                case "no": return args.Length==2&&args[1]=="clip"?SetNoclip(!noclipActive):help;
                case "flyspeed": return FlySpeedCommand(args);
                case "time": case "время": return TimeCommand(args);
                case "weather": case "погода":
                    if(args.Length!=2)return "weather sun / cloudy / auto";
                    switch(args[1])
                    {
                        case "sun": case "ясно": weatherOverride=1;break;
                        case "cloudy": case "пасмурно": weatherOverride=0;break;
                        case "auto": case "авто": weatherOverride=-1;break;
                        default:return "weather sun / cloudy / auto";
                    }
                    UpdateAmbience();
                    return weatherOverride<0?"Естественная смена погоды.":weatherOverride==1?
                        "Ясная погода. Ночью солнце остаётся за горизонтом.":"Пасмурная погода.";
                case "wildlife": return WildlifeCommand(args);
                case "ruins": case "руины": return WildernessCommand(args);
                case "give": return GiveCommand(args);
                case "arsenal": case "арсенал": return ArsenalCommand(args);
                case "items": return "Коды обычных предметов:\n" + string.Join("   ",Supplies.Id,0,Math.Min(18,Supplies.Id.Length)) + "\nОружие и боезапас: arsenal.";
                case "mobs": case "мобы":
                    var ids = new SortedSet<string>(SCPRegistryManager.ConsoleCodes(Profiles),StringComparer.Ordinal);
                    return string.Join("   ",ids);
                case "despawn": case "убрать":
                    if(args.Length>1 && (args[1]=="animals"||args[1]=="животные"||args[1]=="животных"))return RemoveTestAnimals(args);
                    if(args.Length>1 && CarCommandTarget(args[1]))
                        return args.Length==2?ClearSummonedCarCommand():"Используйте despawn cars.";
                    int removed = SCPRegistryManager.RemoveTestActors(Encounter);
                    return "Удалено тестовых существ — " + removed;
                case "spawn": case "спавн":
                    if(args.Length>1 && CarCommandTarget(args[1]))return SummonCarCommand(args);
                    int count = 1;
                    if (args.Length < 2 || args.Length > 3 ||
                        (args.Length == 3 && (!int.TryParse(args[2],out count) || !SCPRegistryManager.ValidCount(count)))) return help;
                    if(!SCPRegistryManager.TryResolve(Profiles,args[1],out var selected))return "Неизвестный номер. Введите mobs для списка.";
                    string code=selected.Code;
                    int made=SCPRegistryManager.SpawnTestGroup(Encounter,PlayerPosition,pawn.forward,selected,count);
                    return "SCP-" + code + "   ·   Создано " + made + " из " + count +
                        (made < count ? ". Не хватает места или достигнут лимит в 60 тестовых существ." : "");
                default: return help;
            }
        }


    }
}
