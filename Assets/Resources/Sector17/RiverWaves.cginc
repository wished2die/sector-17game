// Short wind ripples carried by two slower swells. Same slope for sky glints and DXR.
float2 RiverSlope(float2 p, float t)
{
    float a=dot(p,float2(.78,.32))-.34*t;
    float b=dot(p,float2(-.21,1.3))+.42*t;
    float2 q=p+float2(sin(a),cos(b))*.37;
    float chop=sin(dot(q,float2(1.7,4.1))+.91*t+sin(2.4*a));
    float crossWind=sin(dot(q,float2(-6.3,1.82))+1.64*t+cos(b));
    float2 fine=float2(cos(q.y*13+2.6*t+chop),sin(q.x*10.6-1.94*t+crossWind));
    return float2(sin(a)+.4*chop+.6*crossWind,cos(b)+.83*chop-.22*crossWind)*.033+fine*.009;
}
