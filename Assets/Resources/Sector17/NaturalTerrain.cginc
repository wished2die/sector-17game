#ifndef SECTOR17_NATURAL_TERRAIN_INCLUDED
#define SECTOR17_NATURAL_TERRAIN_INCLUDED
half _NaturalTerrain;
// Match the low-frequency tint of close collision tiles and far panorama rings.
// Bare rock is linked to slope, not just world height. Grass and peat remain on flats.
half3 NaturalSlopeColor(half3 ground,half3 worldNormal,float elevation)
{
    if(_NaturalTerrain<.5)return ground;
    half up=saturate(normalize(worldNormal).y);
    half talus=smoothstep(.065,.25,1-up);
    half scree=smoothstep(.24,.50,1-up);
    half luma=dot(ground,half3(.24,.57,.19));
    half3 slate=lerp(luma*half3(1.05,1.005,.90)+.023,
                     luma*half3(.80,.86,.89)+.018,scree);
    half snow=1-.74*smoothstep(405,590,elevation);
    return lerp(ground,slate,talus*snow*.93);
}
#endif
