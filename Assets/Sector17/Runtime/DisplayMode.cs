using System;
using UnityEngine;

namespace Sector17
{
    internal enum GameDisplayMode { Windowed=0,Borderless=1,Exclusive=2 }

    internal static class DisplayModeSettings
    {
        internal const string ModeKey="s17.displayMode";
        internal const string WidthKey="s17.windowWidth",HeightKey="s17.windowHeight";

        internal static GameDisplayMode Read(string key,GameDisplayMode fallback)
        {
            int value=PlayerPrefs.GetInt(key,(int)fallback);
            return value>=0&&value<=2?(GameDisplayMode)value:fallback;
        }
        internal static void Write(string key,GameDisplayMode mode)=>PlayerPrefs.SetInt(key,(int)mode);

        internal static FullScreenMode UnityMode(GameDisplayMode mode)
        {
            switch(mode){
                case GameDisplayMode.Exclusive:return FullScreenMode.ExclusiveFullScreen;
                case GameDisplayMode.Borderless:return FullScreenMode.FullScreenWindow;
                default:return FullScreenMode.Windowed;
            }
        }
        internal static GameDisplayMode FromUnity(FullScreenMode mode)
        {
            switch(mode){
                case FullScreenMode.ExclusiveFullScreen:return GameDisplayMode.Exclusive;
                case FullScreenMode.FullScreenWindow:return GameDisplayMode.Borderless;
                default:return GameDisplayMode.Windowed;
            }
        }

        internal static Vector2Int Target(GameDisplayMode mode,Vector2Int window,Vector2Int desktop,Vector2Int workArea)
        {
            var native=new Vector2Int(Mathf.Max(1,desktop.x),Mathf.Max(1,desktop.y));
            if(mode!=GameDisplayMode.Windowed)return native;
            int maxW=Mathf.Max(1,(workArea.x>0?Mathf.Min(workArea.x,native.x):native.x)-34);
            int maxH=Mathf.Max(1,(workArea.y>0?Mathf.Min(workArea.y,native.y):native.y)-47);
            float w=window.x>0?window.x:1600,h=window.y>0?window.y:900;
            float scale=Mathf.Min(1,Mathf.Min(maxW/w,maxH/h));
            return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(w*scale),Mathf.Min(640,maxW),maxW),
                Mathf.Clamp(Mathf.RoundToInt(h*scale),Mathf.Min(360,maxH),maxH));
        }

        internal static bool LaunchOverridesDisplay(string[] args)
        {
            foreach(var arg in args){
                string flag=arg.Split('=')[0];
                if(string.Equals(flag,"-sector17-check",StringComparison.OrdinalIgnoreCase)||
                   string.Equals(flag,"-screen-fullscreen",StringComparison.OrdinalIgnoreCase)||
                   string.Equals(flag,"-screen-width",StringComparison.OrdinalIgnoreCase)||
                   string.Equals(flag,"-screen-height",StringComparison.OrdinalIgnoreCase)||
                   string.Equals(flag,"-window-mode",StringComparison.OrdinalIgnoreCase)||
                   string.Equals(flag,"-popupwindow",StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }

    internal sealed partial class SectorGame
    {
        GameDisplayMode displayMode;
        Vector2Int displayWindowSize;
        int displaySwitchFrame=-4;
        bool displayChosen;

        void LoadDisplayMode()
        {
            var current=DisplayModeSettings.FromUnity(Screen.fullScreenMode);
            displayMode=current;
            displayWindowSize=new Vector2Int(PlayerPrefs.GetInt(DisplayModeSettings.WidthKey,1600),
                PlayerPrefs.GetInt(DisplayModeSettings.HeightKey,900));
            // No custom preference existed before this setting; respect the Unity/player default.
            // Explicit launcher resolution switches and automated checks retain their requested window.
            if(Application.isEditor||DisplayModeSettings.LaunchOverridesDisplay(Environment.GetCommandLineArgs())||
                !PlayerPrefs.HasKey(DisplayModeSettings.ModeKey))return;
            var saved=DisplayModeSettings.Read(DisplayModeSettings.ModeKey,current);
            displayChosen=true;
            SetNativeDisplayMode(saved);
        }

        void ChangeDisplayMode(GameDisplayMode requested,bool persist=true)
        {
            if((int)requested<0||(int)requested>2)return;
            if(requested!=displayMode||DisplayModeSettings.UnityMode(requested)!=Screen.fullScreenMode){
                RememberDisplayWindow();
                SetNativeDisplayMode(requested);
            }
            if(persist){
                displayChosen=true;
                RememberDisplayPreferences();
                PlayerPrefs.Save();
            }
        }

        void SetNativeDisplayMode(GameDisplayMode requested)
        {
            displayMode=requested;
            displaySwitchFrame=Time.frameCount;
            if(Application.isEditor)return;

            var display=Screen.mainWindowDisplayInfo;
            var native=Screen.currentResolution;
            var desktop=new Vector2Int(display.width>0?display.width:Mathf.Max(1,native.width),
                display.height>0?display.height:Mathf.Max(1,native.height));
            var area=new Vector2Int(display.workArea.width,display.workArea.height);
            var target=DisplayModeSettings.Target(requested,displayWindowSize,desktop,area);
            // SetResolution applies mode and size together at the end of the player frame.
            Screen.SetResolution(target.x,target.y,DisplayModeSettings.UnityMode(requested));
        }

        void RememberDisplayWindow()
        {
            if(Screen.fullScreenMode==FullScreenMode.Windowed && Screen.width>=320 && Screen.height>=200 &&
                Time.frameCount-displaySwitchFrame>=2)
                displayWindowSize=new Vector2Int(Screen.width,Screen.height);
        }

        void RememberDisplayPreferences()
        {
            // Merely opening/saving ordinary settings must not create a display preference,
            // or persist command-line/test dimensions in place of the user-selected mode.
            if(!displayChosen)return;
            RememberDisplayWindow();
            DisplayModeSettings.Write(DisplayModeSettings.ModeKey,displayMode);
            PlayerPrefs.SetInt(DisplayModeSettings.WidthKey,displayWindowSize.x);
            PlayerPrefs.SetInt(DisplayModeSettings.HeightKey,displayWindowSize.y);
        }

        void DrawDisplayModeControls()
        {
            Label(122,477,282,32,"Режим экрана");
            if(Button(426,471,166,43,"В окне",displayMode==GameDisplayMode.Windowed))
                ChangeDisplayMode(GameDisplayMode.Windowed);
            if(Button(603,471,169,43,"Без рамок",displayMode==GameDisplayMode.Borderless))
                ChangeDisplayMode(GameDisplayMode.Borderless);
            if(Button(783,471,230,43,"Полный экран",displayMode==GameDisplayMode.Exclusive))
                ChangeDisplayMode(GameDisplayMode.Exclusive);
            Label(428,518,625,27,Screen.width+" × "+Screen.height+
                (displayMode==GameDisplayMode.Borderless?" · на весь монитор без рамки":""),small);
        }
    }
}
