#ifndef SECTOR17_WOODWIND
#define SECTOR17_WOODWIND
// World-space fronts cross tile edges continuously. The faster crosswind
// catches individual sprays while trunks respond mostly to the long wave.
inline float2 FieldWind(float2 xz, float flutter)
{
    float t = _Time.y;
    float front = sin(dot(xz, float2(.23,.105)) - t*1.52);
    float eddy = sin(dot(xz, float2(.71,-.51)) - t*2.88);
    float gust = (.34 + .68*front) + flutter*.38*eddy;
    return float2(gust-.14*eddy, .41*gust+.25*eddy);
}
#endif
