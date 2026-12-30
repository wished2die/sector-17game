// Pigment is stored in sRGB bytes in CH_Briar_v2; HDRP consumes scene-linear albedo.
#ifndef SECTOR17_BRIAR_PIGMENT_INCLUDED
#define SECTOR17_BRIAR_PIGMENT_INCLUDED
void BriarPigment_float(float4 Bind, float4 Pigment, float4 Tint, float Mode,
    out float3 Base, out float Gloss, out float3 Glow, out float Opacity)
{
    float3 c = saturate(Pigment.rgb);
    Base = lerp(c / 12.92, pow((c + 0.055) / 1.055, 2.4), step(0.04045, c));
    Gloss = saturate(1.0 - Mode);
    // Blender's portrait studio uses a diffuse emissive fill. In gameplay this is
    // real flesh and foliage, lit by the world (not a billboard glowing through darkness).
    Glow = 0;
    Opacity = 1;
}
#endif
