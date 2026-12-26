using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Inject Unity's normalized keystroke forms; do not change the Windows input language,
        // take focus, or post keyboard events to any window on the user's computer.
        bool ConsoleCheckPress(KeyCode key,char glyph)
        {
            string str=glyph=='\0'?"":glyph.ToString();
            return HandleConsoleShortcut(true,true,(key==KeyCode.BackQuote || key==KeyCode.Tilde),str,Time.frameCount);
        }

        static Event ConsoleCheckEvent(KeyCode key,char glyph,EventType kind=EventType.KeyDown) =>
            new Event {type=kind,keyCode=key,character=glyph};

        void ConsoleCheckRelease()
        {
            HandleConsoleShortcut(true,false,false,"",Time.frameCount);
        }

        IEnumerator VerifyConsoleKeys()
        {
            const string tag="console keys: ";
            const string draft="creative status";
            string oldDraft=consoleInput, oldResult=consoleResult, oldHistory=lastCommand;
            try
            {
                var layoutInputs=new[]
                {
                    (KeyCode.BackQuote,'\0',EventModifiers.None,"physical backquote"),
                    (KeyCode.None,'`',EventModifiers.None,"English backquote character"),
                    (KeyCode.None,'~',EventModifiers.Shift,"English shifted tilde"),
                    (KeyCode.Tilde,'\0',EventModifiers.Shift,"physical tilde"),
                    (KeyCode.None,'ё',EventModifiers.None,"Russian ё"),
                    (KeyCode.None,'Ё',EventModifiers.Shift,"Russian Ё")
                };
                foreach(var k in layoutInputs)
                {
                    Open(null);
                    yield return null;
                    yield return null;
                    consoleInput="previous draft";
                    ConsoleCheckRelease();
                    bool opened=ConsoleCheckPress(k.Item1,k.Item2);
                    Check(opened && panel==Panel.Console && consoleInput=="" && Time.timeScale==0,
                        tag+k.Item4+" opens and leaves a blank command field");
                    consoleInput=draft;
                    var keyDown=ConsoleCheckEvent(k.Item1,k.Item2);keyDown.modifiers=k.Item3;
                    bool pure=ConsumeConsoleToggleEvent(keyDown) && keyDown.type==EventType.Used && consoleInput==draft;
                    Check(pure,tag+k.Item4+" is swallowed before the command field");
                    yield return null;
                    ConsoleCheckRelease();
                    bool closed=ConsoleCheckPress(k.Item1,k.Item2);
                    Check(closed && !panel.HasValue && Time.timeScale==1 &&
                        (consoleInput==draft || consoleInput=="") && lastCommand==oldHistory,
                        tag+k.Item4+" closes without typing or executing a command");
                }

                Open(null);
                yield return null;
                ConsoleCheckRelease();
                bool letterOutside=ConsoleCheckPress(KeyCode.X,'x');
                Check(!letterOutside && !panel.HasValue,tag+"unrelated keys cannot open the console");
                yield return null;
                ConsoleCheckRelease();
                ConsoleCheckPress(KeyCode.BackQuote,'\0');
                yield return null;
                ConsoleCheckRelease();
                consoleInput=draft;
                bool letterInside=ConsoleCheckPress(KeyCode.X,'x');
                bool quoteInside=ConsoleCheckPress(KeyCode.Quote,'\'');
                var ordinary=ConsoleCheckEvent(KeyCode.X,'x');
                Check(!letterInside && !quoteInside && !ConsumeConsoleToggleEvent(ordinary) &&
                    ordinary.type==EventType.KeyDown && panel==Panel.Console && consoleInput==draft,
                    tag+"ordinary text is not intercepted inside the console");
                bool escape=HandleConsoleEscape(true);
                Check(escape && !panel.HasValue && Time.timeScale==1 && lastCommand==oldHistory,
                    tag+"Escape closes the console without opening the pause menu or submitting text");

                yield return null;
                ConsoleCheckRelease();
                // Replay one chord at virtual consecutive frame numbers in a single coroutine tick.
                // Live Update must not inject a Windows focus loss or key release between synthetic reports.
                int simulated=Time.frameCount;
                int oldToggle=consoleToggleFrame,oldGuard=ignoreTranslatedKeyThrough;
                bool oldGlyph=consoleGlyphHeld,oldGuiGlyph=consoleGuiGlyphHeld;
                KeyCode oldGuiKey=consoleGuiGlyphKey;
                try
                {
                    bool first=HandleConsoleShortcut(true,true,true,"",simulated);
                    bool sameFrame=HandleConsoleShortcut(true,true,false,"`",simulated);
                    var duplicate=ConsoleCheckEvent(KeyCode.None,'`');
                    Check(first && !sameFrame && ConsumeConsoleToggleEvent(duplicate) && duplicate.type==EventType.Used &&
                        panel==Panel.Console && consoleInput=="",tag+"physical and character reports for one press cannot double-toggle or type a symbol");
                    HandleConsoleShortcut(true,false,false,"",simulated+1);
                    bool held=HandleConsoleShortcut(true,true,false,"`",simulated+1);
                    var delayed=ConsoleCheckEvent(KeyCode.None,'`');
                    bool delayedConsumed=RouteConsoleGuiEvent(delayed,true,simulated+1);
                    Check(!held && delayedConsumed && panel==Panel.Console && consoleInput=="",
                        tag+"a delayed translated event while the key is held does not toggle the console or enter text");
                    RouteConsoleGuiEvent(ConsoleCheckEvent(KeyCode.BackQuote,'`',EventType.KeyUp),true,simulated+2);
                    bool repress=HandleConsoleShortcut(true,true,false,"~",simulated+2);
                    Check(repress && !panel.HasValue,tag+"a new press after release toggles again");
                }
                finally
                {
                    consoleToggleFrame=oldToggle;ignoreTranslatedKeyThrough=oldGuard;
                    consoleGlyphHeld=oldGlyph;consoleGuiGlyphHeld=oldGuiGlyph;consoleGuiGlyphKey=oldGuiKey;
                }
                foreach(char glyph in "`~ёЁ")
                {
                    yield return null;
                    if(panel.HasValue)Open(null);
                    ConsoleCheckRelease();
                    var typed=ConsoleCheckEvent(KeyCode.None,glyph);
                    bool routed=RouteConsoleGuiEvent(typed,true,Time.frameCount);
                    Check(routed && typed.type==EventType.Used && panel==Panel.Console && consoleInput=="",
                        tag+"translated IMGUI key " + glyph + " opens without an ASCII polling report");
                    yield return null;
                    RouteConsoleGuiEvent(ConsoleCheckEvent(KeyCode.None,glyph,EventType.KeyUp),true,Time.frameCount);
                    Open(null);
                }
                yield return null;
                ConsoleCheckRelease();
                bool unfocused=HandleConsoleShortcut(false,true,true,"`",Time.frameCount);
                Check(!unfocused && !panel.HasValue,tag+"the console cannot open while the player is unfocused");
                yield return null;
                ConsoleCheckRelease();
                Open(Panel.Dossier);
                bool modal=ConsoleCheckPress(KeyCode.BackQuote,'\0');
                bool modalGui=RouteConsoleGuiEvent(ConsoleCheckEvent(KeyCode.None,'ё'),true,Time.frameCount);
                Check(!modal && !modalGui && panel==Panel.Dossier,tag+"neither physical nor translated console key bypasses the arrival dossier");
                Open(null);
                bool oldHidden=hudHidden;
                bool firstHud=ToggleHudShortcut(true,true);
                bool noConsole=panel==null && !ConsoleCheckPress(KeyCode.F1,'\0') &&
                    !ConsumeConsoleToggleEvent(ConsoleCheckEvent(KeyCode.F1,'\0'));
                bool secondHud=ToggleHudShortcut(true,true);
                Check(firstHud && secondHud && noConsole && hudHidden==oldHidden,
                    tag+"F1 toggles only HUD; grave/Ё remain console shortcuts");
                Check(!GameKeys.Allowed(KeyCode.F1),tag+"F1 remains reserved against binding conflicts");
            }
            finally
            {
                Open(null);
                ConsoleCheckRelease();
                consoleInput=oldDraft;consoleResult=oldResult;lastCommand=oldHistory;
            }
        }
    }
}
