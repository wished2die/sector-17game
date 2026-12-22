using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator WaitForDisplayMode(FullScreenMode mode,float timeout=2.4f)
        {
            float end=Time.realtimeSinceStartup+timeout;
            // Windows applies SetResolution at the end of the current render frame.
            yield return null;
            while(Screen.fullScreenMode!=mode && Time.realtimeSinceStartup<end)yield return null;
        }

        IEnumerator VerifyBorderlessMode()
        {
            const string tag="window mode: ";
            var oldPanel=panel;
            var oldGame=displayMode;
            var oldNative=Screen.fullScreenMode;
            var oldWindow=displayWindowSize;
            int oldSwitch=displaySwitchFrame;
            bool oldChosen=displayChosen;
            var oldSize=new Vector2Int(Screen.width,Screen.height);
            string key="s17.playercheck.display."+Guid.NewGuid().ToString("N");

            try
            {
                var desktop=new Vector2Int(1920,1080);
                var work=new Vector2Int(1920,1040);
                var wanted=new Vector2Int(1152,648);
                var actualBorderless=DisplayModeSettings.Target(GameDisplayMode.Borderless,wanted,desktop,work);
                var actualWindow=DisplayModeSettings.Target(GameDisplayMode.Windowed,wanted,desktop,work);
                var fitted=DisplayModeSettings.Target(GameDisplayMode.Windowed,desktop*2,desktop,work);
                Check(DisplayModeSettings.UnityMode(GameDisplayMode.Borderless)==FullScreenMode.FullScreenWindow &&
                    DisplayModeSettings.UnityMode(GameDisplayMode.Windowed)==FullScreenMode.Windowed &&
                    DisplayModeSettings.UnityMode(GameDisplayMode.Exclusive)==FullScreenMode.ExclusiveFullScreen &&
                    actualBorderless==desktop && actualWindow==wanted &&
                    fitted.x>0 && fitted.x<=work.x && fitted.y>0 && fitted.y<=work.y,
                    tag+"borderless uses the monitor size, returning windows fit the work area, legacy exclusive mode remains distinct");

                bool defaults=DisplayModeSettings.Read(key,GameDisplayMode.Windowed)==GameDisplayMode.Windowed;
                DisplayModeSettings.Write(key,GameDisplayMode.Borderless);
                PlayerPrefs.Save();
                bool savedBorderless=DisplayModeSettings.Read(key,GameDisplayMode.Windowed)==GameDisplayMode.Borderless;
                DisplayModeSettings.Write(key,GameDisplayMode.Windowed);
                PlayerPrefs.Save();
                bool savedWindowed=DisplayModeSettings.Read(key,GameDisplayMode.Borderless)==GameDisplayMode.Windowed;
                PlayerPrefs.SetInt(key,777);
                Check(defaults && savedBorderless && savedWindowed &&
                    DisplayModeSettings.Read(key,GameDisplayMode.Exclusive)==GameDisplayMode.Exclusive,
                    tag+"real settings serialization round-trips both modes and treats unknown values as the caller's fallback");

                Open(Panel.Settings);
                ChangeDisplayMode(GameDisplayMode.Windowed,false);
                yield return WaitForDisplayMode(FullScreenMode.Windowed);
                Vector2Int initialWindow=new Vector2Int(Screen.width,Screen.height);
                bool initial=Screen.fullScreenMode==FullScreenMode.Windowed && initialWindow.x>0 && initialWindow.y>0;
                ChangeDisplayMode(GameDisplayMode.Borderless,false);
                yield return WaitForDisplayMode(FullScreenMode.FullScreenWindow);
                Check(initial && displayMode==GameDisplayMode.Borderless && Screen.fullScreenMode==FullScreenMode.FullScreenWindow &&
                    Screen.fullScreen && panel==Panel.Settings,
                    tag+"actual Windows player switches from a normal window to fullscreen without borders, keeping Settings open");
                noticeUntil=0;
                yield return CaptureFrame("borderless-settings");

                ChangeDisplayMode(GameDisplayMode.Windowed,false);
                yield return WaitForDisplayMode(FullScreenMode.Windowed);
                float settle=Time.realtimeSinceStartup+.85f;
                while((Screen.width!=initialWindow.x || Screen.height!=initialWindow.y) && Time.realtimeSinceStartup<settle)yield return null;
                Check(displayMode==GameDisplayMode.Windowed && Screen.fullScreenMode==FullScreenMode.Windowed && !Screen.fullScreen &&
                    Screen.width==initialWindow.x && Screen.height==initialWindow.y && panel==Panel.Settings,
                    tag+"switching back restores the exact former window size and does not change the active panel");
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                displayMode=oldGame;
                displayWindowSize=oldWindow;
                displaySwitchFrame=oldSwitch;
                displayChosen=oldChosen;
                Screen.SetResolution(oldSize.x,oldSize.y,oldNative);
                Open(oldPanel);
            }
            yield return WaitForDisplayMode(oldNative);
        }
    }
}
