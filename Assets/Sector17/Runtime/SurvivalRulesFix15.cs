using System;

namespace Sector17
{
    // Pure gameplay math, unit-tested without starting Unity.
    internal static class SurvivalRulesFix15
    {
        internal const float FireTickSeconds=.8f,FireTickDamage=5f;
        internal static float WriteVital(float current,float requested,bool creative)=>creative?current:requested;
        internal static float FallDamage(float impactSquared,float gravity)
        {
            if(!(impactSquared>0)||!(gravity>0)||float.IsNaN(impactSquared)||float.IsInfinity(impactSquared))return 0;
            float excess=Math.Max(0,impactSquared/(2*gravity)-3f);
            // Less pain on intermediate drops, increasingly harsh beyond 7.2m.
            return Math.Min(excess,4f)*8.25f+Math.Max(0,excess-4f)*11f;
        }
        // Capsule-to-approximate hot flame capsule, not the four-metre heat/rest radius.
        // Authored flame centre sits at the firepit's actual ground position.
        internal static bool FlameContact(float dx,float dz,float pawnLow,float pawnHigh,float pawnRadius,float fireBase)
        {
            const float flameRadius=.26f;
            float radius=Math.Max(0,pawnRadius);
            float bottom=pawnLow+radius, top=Math.Max(bottom,pawnHigh-radius);
            float fireLow=fireBase+.24f,fireHigh=fireBase+.62f;
            float gap=Math.Max(0,Math.Max(fireLow-top,bottom-fireHigh));
            float max=radius+flameRadius;
            return dx*dx+dz*dz+gap*gap<=max*max;
        }
        internal static float RawMushroomPoison(float roll,bool creative,bool cooked)
            =>!creative&&!cooked&&roll>=0&&roll<.22f?10f:0f;
    }
}
