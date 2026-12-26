using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool fpsVisible;
        int fpsDisplayed, fpsWindowFrames;
        double fpsWindowSeconds;
        string fpsText="FPS  —";

        void FpsFrame(bool togglePressed,float frameSeconds)
        {
            StreamMaintenanceTick(frameSeconds);
            if(togglePressed)fpsVisible=!fpsVisible;
            if(float.IsNaN(frameSeconds) || float.IsInfinity(frameSeconds) || frameSeconds<=0)return;
            fpsWindowSeconds+=frameSeconds;
            fpsWindowFrames++;
            if(fpsWindowSeconds<.5)return;

            int measured=Mathf.RoundToInt((float)(fpsWindowFrames/fpsWindowSeconds));
            if(measured!=fpsDisplayed || fpsText=="FPS  —"){
                fpsDisplayed=measured;
                fpsText=measured>9999?"FPS  9999+":"FPS  "+measured;
            }
            fpsWindowSeconds=0;
            fpsWindowFrames=0;
        }

        void DrawFpsBadge()
        {
            if(hudHidden)return;
            DrawVoiceBadge();
            DrawStreamDebug();
            if(!fpsVisible || Event.current.type!=EventType.Repaint)return;
            float right=1280f+uiPadX/uiScale;
            float top=-uiPadY/uiScale;
            // Keep the live badge below the role and temporary effects at the right HUD edge.
            var badge=new Rect(right-116,top+(panel.HasValue?12:174),104,24);
            Fill(badge,new Color(.035f,.055f,.05f,.90f));
            Fill(new Rect(badge.x,badge.y,2,badge.height),Moss);
            Label(badge.x+9,badge.y,badge.width-15,badge.height,fpsText,small,Ink);
        }
    }
}
