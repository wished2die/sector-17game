using System;
using UnityEngine;

namespace Sector17
{
    // Scene-tool and runtime reference for the same outdoor, clear-weather look.
    public static class RustMorningLight
    {
        public const float DayFraction = (7f * 60f + 14f) / 1440f;
        public const float SunPitch = 14f, SunYaw = 58f, SunLux = 90000f;
        public const float DaylightEV = 13f, MorningEV = 11.25f;
        public const float Ambient = .65f, LegacyFogDensity = .01f;
        public const float FogMeanFreePath = 130f, FogHeight = 85f, FogDepth = 190f;
        public static Color SunColor => new Color32(255,230,194,255);
        public static Color HazeColor => new Color32(157,169,181,255);
        // HDRP already samples the physical horizon; lightly tint that result instead of replacing it.
        public static Color HazeSkyTint => Color.Lerp(Color.white,HazeColor,.32f);
        internal static readonly bool Preview = Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-morning0714") >= 0;

        // A broad peak around 07:14; normal weather and the existing twilight/night take over smoothly.
        internal static float Weight(float t)
        {
            float a = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.16f,DayFraction,t));
            float b = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(DayFraction,.46f,t));
            return a * (1f-b);
        }
        internal static float SolarPitch(float t, float previousPitch)
        {
            if(t >= .425f) return previousPitch;
            if(t <= DayFraction) return Mathf.Lerp(6f,SunPitch,Mathf.InverseLerp(.085f,DayFraction,t));
            return Mathf.Lerp(SunPitch,43f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(DayFraction,.425f,t)));
        }
    }
}
