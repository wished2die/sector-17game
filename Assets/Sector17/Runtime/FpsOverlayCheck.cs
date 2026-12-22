using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyFpsOverlay()
        {
            const string tag="FPS overlay: ";
            const float sixty=1f/60,thirty=1f/30;
            bool oldVisible=fpsVisible;
            var oldPanel=panel;
            string oldDraft=consoleInput,oldLast=lastCommand;
            try
            {
                Check(!fpsVisible,tag+"hidden by default at the start of the expedition");
                FpsFrame(true,sixty);
                Check(fpsVisible && panel==oldPanel && Time.timeScale==1,tag+"the F3 route opens only the FPS overlay");
                for(int i=0;i<180;i++)FpsFrame(false,sixty);
                Check(fpsVisible && Mathf.Abs(fpsDisplayed-60)<=2,tag+"stable 60 FPS is measured without repeated toggling");
                FpsFrame(false,1f/15);
                Check(fpsDisplayed>=40,tag+"one slow frame does not replace the smoothed reading");

                Open(Panel.Pause);
                for(int i=0;i<160;i++)FpsFrame(false,thirty);
                Check(fpsVisible && panel==Panel.Pause && Time.timeScale==0 && Mathf.Abs(fpsDisplayed-30)<=2,
                    tag+"supplied unscaled frame times still update the measurement with gameplay paused");
                fpsDisplayed=0;
                yield return new WaitForSecondsRealtime(.85f);
                Check(fpsDisplayed>0 && fpsVisible && panel==Panel.Pause && Time.timeScale==0,
                    tag+"actual Windows-player frames update the badge while Unity's gameplay clock is stopped");
                FpsFrame(true,thirty);
                Check(!fpsVisible && panel==Panel.Pause && Time.timeScale==0,
                    tag+"F3 hides the badge without closing the pause menu or resuming play");

                Open(Panel.Console);
                consoleInput="creative status";
                FpsFrame(true,sixty);
                Check(fpsVisible && panel==Panel.Console && Time.timeScale==0 &&
                    consoleInput=="creative status" && lastCommand==oldLast,
                    tag+"F3 in the console does not touch the text, execute a command or change panels");
                Open(null);
                for(int i=0;i<120;i++)FpsFrame(false,sixty);
                yield return CaptureFrame("sketch-fps");
                FpsFrame(true,sixty);
                Check(!fpsVisible && !panel.HasValue,tag+"second F3 hides the visible badge without opening a new panel");
            }
            finally
            {
                if(fpsVisible!=oldVisible)FpsFrame(true,sixty);
                Open(oldPanel);
                consoleInput=oldDraft;lastCommand=oldLast;
            }
        }
    }
}
