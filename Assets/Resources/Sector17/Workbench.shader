Shader "Sector17/Workbench" {
Properties {
    _Color ("Finish tint", Color) = (1,1,1,1)
}
SubShader {
    Tags { "RenderType"="Opaque" }
    LOD 180
    CGPROGRAM
    #pragma surface surf BlinnPhong addshadow fullforwardshadows vertex:vert
    #pragma target 3.0
    fixed4 _Color;
    struct Input { float2 grainUV; float2 finish; fixed4 pigment; };
    void vert(inout appdata_full v, out Input o) {
        UNITY_INITIALIZE_OUTPUT(Input,o);
        o.grainUV = v.texcoord.xy; o.finish=v.texcoord1.xy; o.pigment=v.color;
    }
    float h(float2 p){float3 q=frac(p.xyx*float3(.1031,.1030,.0973)); q+=dot(q,q.yzx+33.33); return frac((q.x+q.y)*q.z);}
    float n(float2 p){float2 a=floor(p),b=frac(p);b=b*b*(3.-2.*b);return lerp(lerp(h(a),h(a+float2(1,0)),b.x),lerp(h(a+float2(0,1)),h(a+1),b.x),b.y);}
    void surf(Input i, inout SurfaceOutput o) {
        float2 uv=i.grainUV, q=uv+float2(i.finish.y*.19,i.finish.y*.41);
        float k=i.finish.x; float3 c=i.pigment.rgb*_Color.rgb;
        float coarse=n(q*float2(4,8)), gloss=.19;
        if(k<1.5) {
            float warp=(n(q*float2(2.2,5.))-.5)*.032;
            float2 g=float2(q.x,q.y+warp);
            float fibre=n(g*float2(11.,280.)), streak=n(g*float2(3.1,65.));
            float band=(g.y*167.+2.*n(g*float2(3,19)));
            if(k>.5) band=length(uv*float2(1.0,1.15)+float2(.055,.078))*260.;
            float ring=.5+.5*cos(band);ring=ring*ring*ring;
            float aa=saturate(1.-fwidth(band)*.30);
            c*=.81+.22*coarse+.19*streak+.10*fibre-.10*ring*aa;
            c=lerp(c,float3(.34,.31,.248),.11*smoothstep(.55,.88,coarse*.52+streak*.48)); gloss=.038;
        } else if(k<3.5) {
            float pits=n(q*80.); float d=smoothstep(.53,.82,n(q*16.)*.62+pits*.38);
            c*=.83+.18*pits+.14*coarse; c=lerp(c,float3(.256,.138,.074),d*(k<2.5?.6:.36)); gloss=.19+(1.-d)*.23;
        } else if(k<4.5) {
            float weave=.5+.25*sin(q.x*1460.)+.25*sin(q.y*1460.); float aa=saturate(1.-max(fwidth(q.x),fwidth(q.y))*220.);
            c*=.87+.16*coarse+.09*weave*aa; gloss=.026;
        } else { c*=.92+.10*coarse; gloss=.20; }
        o.Albedo=c; o.Gloss=gloss; o.Specular=.20; o.Alpha=1;
    }
    ENDCG
}
Fallback "Diffuse"
}