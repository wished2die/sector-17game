using System;
namespace Sector17
{
    /// <summary>Authored metre-scale extents, verified from the 5 FBX delivery files. All offsets are rail chainage, not detached world positions.</summary>
    internal static class RailConsistGeometry
    {
        // Layout11 is a stock geometry compatibility marker, not a terrain rewrite.
        internal const int Layout=11;
        internal const float DieselRear=9.95f,DieselFront=9.95f,FlatRear=5.926f,FlatFront=5.926f,
            TankRear=6.35f,TankFront=6.35f,CoachRear=9.78f,CoachFront=9.86f,WorkRear=3.439f,WorkFront=4.038f;
        const float CouplingGap=.88f;
        internal const float FlatOffset=DieselRear+FlatFront+CouplingGap,
            TankOffset=FlatOffset+FlatRear+TankFront+CouplingGap,
            CoachOffset=TankOffset+TankRear+CoachFront+CouplingGap,
            WorkOffset=DieselRear-WorkRear;
        internal static float Offset(int train,int car)=>car switch{0=>(train&1)==0?0:WorkOffset,1=>FlatOffset,2=>TankOffset,_=>CoachOffset};
        internal static float HalfLength(int train,int car)=>car switch{0=>(train&1)==0?DieselRear:(WorkRear+WorkFront)*.5f,1=>FlatRear,2=>TankRear,_=>(CoachRear+CoachFront)*.5f};
        internal static float BogieHalf(int train,int car)=>car switch{0=>(train&1)==0?6.0f:2.1f,1=>3.7f,2=>4.35f,_=>6.25f};
        internal const float TotalSpan=DieselFront+CoachOffset+CoachRear;
        internal const float MinimumLeadGap=TotalSpan+8f;
        internal const float BrakeLeadGap=TotalSpan+22f;
    }
}
