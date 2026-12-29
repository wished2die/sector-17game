using System;

namespace Sector17
{
    // Private to HDRP's volumetric cloud radiance. Never raises world irradiance, fog,
    // a directional light's power or the camera exposure; never enables disabled clouds.
    internal static class NightCloudReadability
    {
        internal const float SettleSeconds=2.5f, FadeSeconds=1.5f;
        internal const float ClearProbe=.28f, CloudierProbe=.36f;
        internal const float TintRed=.10f, TintGreen=.045f; // HDRP subtracts 0.75*tint from scattering
        static float Smooth(float x)
        {
            x=Math.Min(1f,Math.Max(0f,x));return x*x*(3f-2f*x);
        }
        internal static float Weight(bool outside,bool nativeClouds,float darkness,float settledSeconds)
        {
            if(!outside||!nativeClouds||darkness<=.94f||settledSeconds<=0f)return 0f;
            return Smooth((darkness-.94f)/.06f)*Smooth(settledSeconds/FadeSeconds);
        }
        internal static float Ambient(float oldGain,float weight,float clear)
        {
            if(weight<=0f)return oldGain; // daytime and safety paths exact
            clear=Math.Min(1f,Math.Max(0f,clear));
            float floor=(CloudierProbe+(ClearProbe-CloudierProbe)*clear)*weight;
            return Math.Max(oldGain,floor);
        }
    }
}
