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
        // One inclined celestial orbit. Monotone, tangent-matched timing keeps the art-directed
        // dawn, the 07:14 reference and the existing shift/night schedule without angle jumps.
        const float NoonPitch=43f, Dawn=.16f, Dusk=.765f, Tau=2f*Mathf.PI;
        static readonly float TiltSin=Mathf.Sin(NoonPitch*Mathf.Deg2Rad);
        static readonly float TiltCos=Mathf.Cos(NoonPitch*Mathf.Deg2Rad);
        static readonly float MorningPhase=.25f+Mathf.Asin(Mathf.Sin(SunPitch*Mathf.Deg2Rad)/TiltSin)/Tau;
        static readonly float MorningHour=(MorningPhase-.5f)*Tau;
        static readonly Quaternion OrbitHeading=Quaternion.Euler(0,SunYaw-
            Mathf.Atan2(Mathf.Sin(MorningHour),Mathf.Cos(MorningHour)*TiltCos)*Mathf.Rad2Deg,0);

        static float Segment(float t,float t0,float t1,float p0,float p1,float slope0,float slope1)
        {
            float span=t1-t0, u=(t-t0)/span, u2=u*u, u3=u2*u;
            return p0+(p1-p0)*(3f*u2-2f*u3)+span*((u3-2f*u2+u)*slope0+(u3-u2)*slope1);
        }

        internal const float SunriseFraction = Dawn;
        public const float MoonReferenceTime=(20f*60f+25f)/1440f;
        public const float MoonReferencePitch=20f;

        /// <summary>Independent vertical lunar arc. No singular up-vector at zenith:
        /// the quaternion makes one smooth turn with matching tangents across midnight.
        /// Weather may dim the moon but cannot move it or reset its direction.</summary>
        internal static Quaternion MoonRotation(float t)
        {
            t=Mathf.Repeat(t,1f);
            float pitch=t<Dawn?Segment(t,0,Dawn,90,180,500,125):
                t<Dusk?Segment(t,Dawn,Dusk,180,360,125,120):
                t<MoonReferenceTime?Segment(t,Dusk,MoonReferenceTime,0,MoonReferencePitch,120,345):
                Segment(t,MoonReferenceTime,1,MoonReferencePitch,90,345,500);
            return OrbitHeading*Quaternion.Euler(0,-90,0)*Quaternion.AngleAxis(pitch,Vector3.right);
        }

        /// <summary>Unit vector along sunlight rays, including continuous travel below the horizon.</summary>
        internal static Vector3 SolarRay(float t)
        {
            t=Mathf.Repeat(t,1f);
            float phase=t<Dawn?Segment(t,0,Dawn,0,.25f,1.26f,.64f):
                t<DayFraction?Segment(t,Dawn,DayFraction,.25f,MorningPhase,.64f,.58f):
                t<.5f?Segment(t,DayFraction,.5f,MorningPhase,.5f,.58f,.95f):
                t<Dusk?Segment(t,.5f,Dusk,.5f,.75f,.95f,1f):
                Segment(t,Dusk,1f,.75f,1f,1f,1.26f);
            float h=(phase-.5f)*Tau, c=Mathf.Cos(h);
            return OrbitHeading*new Vector3(Mathf.Sin(h),-c*TiltSin,c*TiltCos);
        }
    }
}
