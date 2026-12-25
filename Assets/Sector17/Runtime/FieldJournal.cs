using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        int journalPage;
        Vector2 journalScroll;
        string codeBuffer = "";
        int AccessLevel => Array.FindAll(state.clearance, value => value).Length;

        string Objective()
        {
            if(ExpandedScpActive)return ExpandedScpObjective();
            if(StorageDepotActive)return StorageDepotObjective();
            if(location==Location.Dungeon) return "Ищите резерв в дальних отсеках. Номера над дверями помогают найти дорогу назад к выходному шлюзу.";
            if (location==Location.Retail) return "Осмотрите торговый зал и подсобку. Через входную дверь можно вернуться на улицу.";
            if (state.submittedTape) return "Дело D-617 закрыто. Собирайте образцы и пополняйте архив Сектора.";
            if (state.notes.Contains(10)) return "Доставьте кассету к зелёному терминалу поста. Отметьте пост на планшете.";
            if (AccessLevel == 0)
            {
                if (tapes.Count > 0) return $"Прочитайте запись у зелёного терминала справа в коридоре B1. Удерживайте {GameKeys.Label(KeyCode.F)}.";
                return Indoor ? $"В первой комнате слева на B1 найдите камеру под потолком. Удерживайте {GameKeys.Label(KeyCode.F)}." :
                    $"Идите к лаборатории по указателю вверху. У входа нажмите {GameKeys.Label(KeyCode.F)}.";
            }
            if (location == Location.Vault)
                return "Откройте грузовой шлюз и найдите запись D-617 за ним. Код хранит техник B1.";
            if (location == Location.Wing) return "Воспользуйтесь грузовым лифтом прямо у входа на B2. Он ведёт к шлюзу B3.";
            if (AccessLevel < 3 && !state.notes.Contains(6))
                return "Поднимитесь по лестнице в конце коридора B1 на 4-й этаж. Стикер техника лежит на столе в комнате 13.";
            return "На 4-м этаже B1 пройдите через архив к лифту. Спуститесь на B2, затем на B3.";
        }

        string FieldGuide() => Objective() + "\n\n" +
            "Задание   /   Разыщите кассету пропавшего D-617 в грузовом отсеке B3. Доставьте её на пост Сектора 17 и сохраните отчёт.\n\n" +
            $"B1   /   В каждом отделе слева есть камера с красной лампой, напротив неё — терминал. Удерживайте {GameKeys.Label(KeyCode.F)} или {GameKeys.Label(KeyCode.G)}, пока шкала не заполнится. Перезапустите сеть на щите у входа, если нет питания.\n\n" +
            $"B2   /   Лифт находится за хранилищем протоколов. Одного допуска достаточно. Сканер [{GameKeys.Label(KeyCode.I)}] помогает распознать объекты. Не смотрите на лицо SCP-096 и следите за морганием рядом с SCP-173.\n\n" +
            (known.Contains("939")?$"SCP-939   /   Не отвечайте на голоса. Присядьте и укройтесь за стеной. При укусе используйте бинт. Досье в планшете [{GameKeys.Label(KeyCode.K)}].\n\n":"") +
            $"B3   /   Грузовой шлюз откроется по коду техника или трём допускам. Изнутри нажмите зелёную кнопку. Через планшет [{GameKeys.Label(KeyCode.K)}] можно вернуться на предыдущий этаж.\n\n" +
            "Пост   /   Сдавайте образцы через зелёный терминал. Это сохранит прогресс для вашего сида. После гибели вы потеряете всё, что нашли после последнего сохранения.\n\n" +
            $"Управление   /   {GameKeys.Label(KeyCode.LeftShift)} — бег, {GameKeys.Label(KeyCode.LeftControl)} — присесть, {GameKeys.Label(KeyCode.Space)} — прыжок. {GameKeys.Label(KeyCode.E)} — включить или выключить фонарь в руке, ЛКМ — удар, {GameKeys.Label(KeyCode.Y)} — перекат, в LAN удерживайте {GameKeys.Label(KeyCode.V)} для голосовой связи, {GameKeys.Label(KeyCode.B)} — моргнуть. {GameKeys.Label(KeyCode.R)} — рывок, {GameKeys.Label(KeyCode.H)} — импульс после обучения. {GameKeys.Label(KeyCode.Tab)} — рюкзак, {GameKeys.Label(KeyCode.X)} — применить, {GameKeys.Label(KeyCode.Q)} — установить прибор, {GameKeys.Label(KeyCode.J)} — навыки, {GameKeys.Label(KeyCode.M)} — здоровье.";

        void JournalScreen()
        {
            Frame("Полевой журнал", "ДЕЛО D-617   /   " + state.notes.Count + " ИЗ " + catalog.notes.Length);
            for (int i = 0; i <= catalog.notes.Length; i++)
            {
                bool unlocked = i == 0 || state.notes.Contains(i - 1);
                string name = i == 0 ? "Задача и памятка" : (i <= 8 ? "B1" : i == 9 ? "B2" : "B3") +
                    "   " + (unlocked ? catalog.notes[i - 1] : "Запись не найдена");
                GUI.enabled = unlocked;
                if (Button(119, 161 + 33 * i, 336, 30, name, journalPage == i))
                {
                    journalPage = i;
                    journalScroll = Vector2.zero;
                }
                GUI.enabled = true;
            }
            Fill(new Rect(478, 161, 673, 393), new Color(.115f,.146f,.134f));
            Fill(new Rect(478, 161, 3, 393), Signal);
            Label(500, 177, 627, 47, journalPage == 0 ? "Маршрут экспедиции" : catalog.notes[journalPage - 1], header);
            Fill(new Rect(502, 229, 617, 1), Edge);
            string content = journalPage == 0 ? FieldGuide() : catalog.logs[journalPage - 1];
            float height = Mathf.Max(275, body.CalcHeight(new GUIContent(content), 598) + 10);
            journalScroll = GUI.BeginScrollView(new Rect(501, 246, 627, 287), journalScroll, new Rect(0, 0, 600, height));
            Label(0, 0, 598, height, content, body);
            GUI.EndScrollView();
            if (Button(119, 567, 164, 49, $"Закрыть [{GameKeys.Label(KeyCode.L)}]")) Open(null);
            if (Button(291, 567, 164, 49, $"Планшет [{GameKeys.Label(KeyCode.K)}]")) Open(Panel.Tablet);
            if (state.newspapers?.Count>0 && Button(854,567,266,45,"Найденные газеты"))OpenNewspaper(state.newspapers[0]);
            if (journalPage == 11)
            {
                if (Button(478, 567, 285, 49, "Прослушать кассету", true)) Sound("cry");
            }
            else Label(478, 580, 665, 27, "Отделов с допуском   " + AccessLevel + "/4     ·     Досье в планшете   " + known.Count, small);
        }

        void KeypadScreen()
        {
            Frame("Грузовой шлюз", "B3    /    КОНТРОЛЬ ДОСТУПА");
            Label(119, 181, 460, 45, "Подтвердите доступ", header);
            Label(120, 241, 507, 113, "Введите четыре цифры кода. При ошибке включится тревога. После открытия шлюза у вас будет 12 секунд на проход.", body);
            bool card = AccessLevel >= 3;
            Label(120, 376, 507, 45, "Допуски отделов    " + AccessLevel + " из 4", text, card ? Moss : Signal);
            GUI.enabled = card;
            if (Button(120, 426, 401, 48, card ? "Использовать допуски" : "Требуются допуски трёх отделов")) SubmitAccess(true);
            GUI.enabled = true;
            if (state.notes.Contains(6))
                Label(120, 498, 517, 36, "Стикер техника    /    " + catalog.logs[6].Split('\n')[0], small, Moss);
            if (Button(119, 567, 206, 49, "Отменить [Esc]")) Open(null);
            Fill(new Rect(715, 178, 369, 86), Edge);
            for (int i = 0; i < 4; i++)
                Label(763 + 77 * i, 199, 61, 43, i < codeBuffer.Length ? codeBuffer[i].ToString() : "_", header, Signal);
            for (int i = 0; i < 12; i++)
            {
                string key = i == 9 ? "Стереть" : i == 11 ? "Ввод" : ((i + 1) % 11).ToString();
                if (Button(715 + 126 * (i % 3), 280 + 78 * (i / 3), 117, 68, key, i == 11))
                    CodeKey(i == 9 ? -1 : i == 11 ? 10 : (i + 1) % 11);
            }
            if (Event.current.type != EventType.KeyDown || panel != Panel.Keypad) return;
            KeyCode code = Event.current.keyCode;
            if (code >= KeyCode.Alpha0 && code <= KeyCode.Alpha9) CodeKey(code - KeyCode.Alpha0);
            else if (code >= KeyCode.Keypad0 && code <= KeyCode.Keypad9) CodeKey(code - KeyCode.Keypad0);
            else if (code == KeyCode.Backspace) CodeKey(-1);
            else if (code == KeyCode.Return || code == KeyCode.KeypadEnter) CodeKey(10);
            else return;
            Event.current.Use();
        }

        void CodeKey(int input)
        {
            if (input == 10) SubmitAccess(false);
            else if (input < 0)
            {
                if (codeBuffer.Length > 0){codeBuffer = codeBuffer.Substring(0, codeBuffer.Length - 1);RustKeySound(RustAudioCue.CodeBeep);}
            }
            else if (codeBuffer.Length < 4){codeBuffer += input.ToString();RustKeySound(RustAudioCue.CodeBeep);}
        }

        void SubmitAccess(bool card)
        {
            if (panel != Panel.Keypad || location != Location.Vault || interior.Alarm) return;
            if (card && AccessLevel < 3) return;
            if (!card && codeBuffer.Length != 4) { Notice("Введите все четыре цифры"); return; }
            bool pass = card || codeBuffer == catalog.logs[6].Split('\n')[0].Trim();
            interior.UnlockVault(pass);
            codeBuffer = "";
            Open(null);
            if(card)Sound(pass ? "relay" : "cry");else RustKeySound(pass?RustAudioCue.CodeSuccess:RustAudioCue.CodeDenied);
            Notice(pass ? "Шлюз открыт на 12 секунд" : "Неверный код · блокировка на 8 секунд");
        }

        void DebriefScreen()
        {
            Frame("Дело D-617", "ОТЧЁТ ПРИНЯТ    /    ПОСТ 17");
            Label(119, 187, 936, 50, "Кассета передана в архив", header, Signal);
            Label(120, 256, 825, 94, "Диспетчер сверил время на плёнке с журналом дежурной смены. В момент записи D-617 находился в комнате допросов. Кто тогда прошёл через шлюз?", body);
            Label(120, 387, 903, 35, "Записи   " + state.notes.Count + "/11      Досье   " + known.Count + "/" + catalog.entries.Length +
                "      Допуски   " + AccessLevel + "/4      Образцы   " + state.secured, text, Moss);
            Label(120, 479, 958, 42, "Контрольная точка записана. Можно вернуться в Зону за оставшимися материалами.", body);
            if (Button(119, 567, 298, 49, "Продолжить экспедицию", true)) Open(null);
            if (Button(429, 567, 230, 49, "Главное меню")) BackToTitle();
        }
    }
}
