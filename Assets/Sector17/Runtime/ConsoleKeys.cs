using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ConsoleGlyphs = "`~ёЁ";
        int consoleToggleFrame = -1;
        int ignoreTranslatedKeyThrough = -1;
        bool consoleGlyphHeld, consoleGuiGlyphHeld;
        KeyCode consoleGuiGlyphKey;

        static bool ConsoleGlyph(char character) => ConsoleGlyphs.IndexOf(character) >= 0;
        static bool ConsoleEventKey(KeyCode key) => key == KeyCode.F1 || key == KeyCode.BackQuote || key == KeyCode.Tilde;

        // A physical key edge and the translated character may both arrive for one stroke.
        // Consume one toggle across those reports; autorepeated characters wait for release.
        bool HandleConsoleShortcut(bool focused, bool anyHeld, bool f1Down, bool graveDown, string characters, int frame)
        {
            if (!focused)
            {
                consoleGlyphHeld = consoleGuiGlyphHeld = false;
                ignoreTranslatedKeyThrough = -1;
                return false;
            }
            if (!anyHeld) consoleGlyphHeld = false;
            bool translated = false;
            if (characters != null)
                for (int i = 0; i < characters.Length; i++)
                    if (ConsoleGlyph(characters[i])) { translated = true; break; }
            bool freshGlyph = translated && !consoleGlyphHeld && frame > ignoreTranslatedKeyThrough;
            if (graveDown) ignoreTranslatedKeyThrough = frame + 1;
            if (translated || graveDown) consoleGlyphHeld = anyHeld;
            if ((!f1Down && !graveDown && !freshGlyph) || !started || consoleToggleFrame == frame) return false;
            if (panel == Panel.Console) Open(null);
            else if (!panel.HasValue)
            {
                consoleInput = "";
                Open(Panel.Console);
            }
            else return false;
            consoleToggleFrame = frame;
            return true;
        }

        bool PollConsoleShortcut() => HandleConsoleShortcut(Application.isFocused, Input.anyKey,
            Input.GetKeyDown(KeyCode.F1), Input.GetKeyDown(KeyCode.BackQuote) || Input.GetKeyDown(KeyCode.Tilde),
            Input.inputString, Time.frameCount);

        bool HandleConsoleEscape(bool pressed)
        {
            if (!pressed || panel != Panel.Console) return false;
            Open(null);
            return true;
        }

        void ObserveConsoleKeyRelease(Event e)
        {
            if (e.type != EventType.KeyUp) return;
            if (e.keyCode == KeyCode.BackQuote || e.keyCode == KeyCode.Tilde || ConsoleGlyph(e.character) ||
                (consoleGuiGlyphHeld && e.keyCode == consoleGuiGlyphKey))
            {
                consoleGlyphHeld = consoleGuiGlyphHeld = false;
                ignoreTranslatedKeyThrough = -1;
            }
        }

        bool RouteConsoleGuiEvent(Event e, bool focused, int frame)
        {
            ObserveConsoleKeyRelease(e);
            // Legacy Input.inputString may omit non-ASCII. IMGUI still receives the translated key.
            if (!focused || !started || (panel.HasValue && panel != Panel.Console) ||
                e.type != EventType.KeyDown || !ConsoleGlyph(e.character)) return false;
            if (!consoleGuiGlyphHeld)
            {
                consoleGuiGlyphHeld = true;
                consoleGuiGlyphKey = e.keyCode;
                HandleConsoleShortcut(true, true, false, false, e.character.ToString(), frame);
            }
            e.Use();
            return true;
        }

        bool ConsumeConsoleToggleEvent(Event e)
        {
            ObserveConsoleKeyRelease(e);
            if ((e.type != EventType.KeyDown && e.type != EventType.KeyUp) ||
                (!ConsoleEventKey(e.keyCode) && !ConsoleGlyph(e.character))) return false;
            e.Use();
            return true;
        }
    }
}