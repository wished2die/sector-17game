using System;

namespace Sector17
{
    /// <summary>
    /// The 560-unit clock is a legacy time-of-day coordinate, NOT elapsed real seconds.
    /// Keep save files, LAN packets, HUD, the solar path and console seeks in that coordinate.
    /// The host advances a separate double-precision active simulation clock: each of the
    /// existing daytime and night segments takes exactly 20 real minutes.
    /// </summary>
    internal sealed class WorldDayClock
    {
        internal const float LegacyUnits=560f;
        internal const float Dawn=LegacyUnits*RustMorningLight.SunriseFraction;
        internal const float Dusk=LegacyUnits*.73f;
        internal const double HalfSeconds=20.0*60.0, CycleSeconds=2*HalfSeconds;
        const double DaySpan=(double)Dusk-Dawn, NightSpan=LegacyUnits-DaySpan;
        const double CommonSlope=LegacyUnits*.5;
        const double SeamEpsilon=1e-8; // < a real microsecond; resolve numerical roundoff only
        // Real phase measured from dawn. Midnight occurs partway through the night.
        static readonly double Midnight=HalfSeconds+HalfSeconds*Inverse(LegacyUnits-Dusk,NightSpan);
        double seconds=Midnight, units=0;
        internal float LegacyClock=>Math.Min((float)units,559.99994f);
        internal bool IsNight=>units<Dawn||units>=Dusk;

        // Smooth both phase boundaries with matching positive speed, instead of abruptly
        // changing the rate when morning/night lighting and relay transitions occur.
        static double Arc(double q,double span)
            =>CommonSlope*q+(span-CommonSlope)*q*q*(3-2*q);

        static double Inverse(double arc,double span)
        {
            if(arc<=0)return 0;
            if(arc>=span)return 1;
            double q=arc/span;
            for(int i=0;i<6;i++)
            {
                double d=CommonSlope+(span-CommonSlope)*6*q*(1-q);
                q=Math.Min(1,Math.Max(0,q-(Arc(q,span)-arc)/d));
            }
            return q;
        }

        internal void Seek(float value)
        {
            // Every save, console and snapshot write remains in the exact original units.
            // Rebase the private elapsed clock only when the authoritative time is assigned.
            double v=value;
            if(double.IsNaN(v)||double.IsInfinity(v))v=0;
            if(v<0||v>=LegacyUnits)v=v-LegacyUnits*Math.Floor(v/LegacyUnits);
            units=v;
            if(v>=Dawn&&v<Dusk)seconds=HalfSeconds*Inverse(v-Dawn,DaySpan);
            else seconds=v==0?Midnight:HalfSeconds+HalfSeconds*Inverse(v>=Dusk?v-Dusk:v+LegacyUnits-Dusk,NightSpan);
        }

        internal int Advance(double delta)
        {
            if(delta<=0||double.IsNaN(delta)||double.IsInfinity(delta))return 0;
            double end=seconds+delta;
            // Shift/calendar increases at midnight, not at dawn, and never during Seek.
            double wraps=Math.Floor((end-Midnight+SeamEpsilon)/CycleSeconds)-Math.Floor((seconds-Midnight+SeamEpsilon)/CycleSeconds);
            seconds=end%CycleSeconds;
            if(Math.Abs(seconds-Midnight)<SeamEpsilon)seconds=Midnight;
            else if(Math.Abs(seconds-HalfSeconds)<SeamEpsilon)seconds=HalfSeconds;
            else if(seconds<SeamEpsilon||CycleSeconds-seconds<SeamEpsilon)seconds=0;
            if(seconds<HalfSeconds)
                units=Dawn+Arc(seconds/HalfSeconds,DaySpan);
            else
            {
                units=Dusk+Arc((seconds-HalfSeconds)/HalfSeconds,NightSpan);
                if(seconds>=Midnight)units=Math.Max(0,units-LegacyUnits);
            }
            return (int)Math.Min(int.MaxValue,Math.Max(0,wraps));
        }
    }
}
