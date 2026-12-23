// Short wind ripples carried by two slower swells. Same slope for sky glints and DXR.
float2 RiverSlope(float2 p, float t)
{
    float a=dot(p,float2(.78,.32))-.34*t;
    float b=dot(p,float2(-.21,1.3))+.42*t;
    float2 q=p+float2(sin(a),cos(b))*.37;
    float chop=sin(dot(q,float2(1.7,4.1))+.91*t+sin(2.4*a));
    float crossWind=sin(dot(q,float2(-6.3,1.82))+1.64*t+cos(b));
    float2 fine=float2(cos(q.y*13+2.6*t+chop),sin(q.x*10.6-1.94*t+crossWind));
    float2 capillary=sin(float2(dot(q,float2(17.2,-28.3)),dot(q,float2(32.4,11.3)))+fine*1.48+t*float2(3.2,-4.6));
    return float2(sin(a)+.4*chop+.6*crossWind,cos(b)+.83*chop-.22*crossWind)*.041+fine*.014+capillary*.008;
}

// Shared by the real water surface and the coarse continuation of the lake.
half3 OpenWater(float3 delta,float2 wave,float3 sky,float3 sunDir,float3 sunColor)
{
    float3 v=normalize(delta);
    float3 n=normalize(float3(wave.x,1,wave.y));
    float3 reflected=reflect(-v,n);
    half rim=pow(1-saturate(dot(n,v)),3);
    half light=pow(saturate(dot(reflected,sunDir)),94);
    half3 cloud=lerp(sky*.73,sky*half3(.60,.87,1.08),smoothstep(.0,.48,reflected.y));
    return cloud*(.27+.36*rim)+half3(.028,.092,.114)*saturate(sky.g*1.6)+light*sunColor*.51;
}
