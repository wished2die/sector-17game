#ifndef SECTOR17_HDRP_SURFACES_INCLUDED
#define SECTOR17_HDRP_SURFACES_INCLUDED
// Surface appearance only. Inputs come from Shader Graph's interpolated UV1 bind coordinates,
// UV0 on panes, and the original vertex pigments. The pipeline owns lighting, shadows & exposure.
float S17DHash(float3 p){p=frac(p*float3(.1031,.11369,.13787));p+=dot(p,p.yzx+19.19);return frac((p.x+p.y)*p.z);}
float S17G(float3 p){float3 c=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(lerp(S17DHash(c),S17DHash(c+float3(1,0,0)),f.x),lerp(S17DHash(c+float3(0,1,0)),S17DHash(c+float3(1,1,0)),f.x),f.y),lerp(lerp(S17DHash(c+float3(0,0,1)),S17DHash(c+float3(1,0,1)),f.x),lerp(S17DHash(c+float3(0,1,1)),S17DHash(c+1),f.x),f.y),f.z);}
void S17Hand_float(float4 Bind,float4 Pigment,float4 Tint,float Mode,out float3 Base,out float Gloss,out float3 Glow,out float Opacity){
  float2 uv=Bind.xz+Bind.y*float2(.54,.91);float coarse=S17G(float3(uv*94,1.4));float fine=S17G(float3(uv*442+coarse*.56,3.8));
  float soil=smoothstep(.57,.84,coarse*.56+fine*.44),fold=saturate((1-Pigment.g)*3.2);
  float3 flesh=Tint.rgb*max(.001,Pigment.rgb)*(1+.095*(fine-.5)-.12*soil-.13*fold);
  Base=flesh*lerp(float3(1,.982,.969),float3(.81,.727,.67),soil*(.53+.47*fold));Gloss=lerp(.29,.50,Mode)+.045*(1-soil);Glow=0;Opacity=1;
}
void S17096_float(float4 Bind,float4 Pigment,float4 Tint,float Mode,out float3 Base,out float Gloss,out float3 Glow,out float Opacity){
  float3 p=Bind.xyz;float m=S17G(p*float3(17,11,15)+3.27),f=S17G(p*float3(54,24,44)+2.9*m),pore=S17G(p*190);
  float vein=(1-smoothstep(.008,.066,abs(f-.46)))*smoothstep(.40,.74,m);
  float3 pigment=Pigment.rgb*Tint.rgb;float flesh=smoothstep(.30,.66,pigment.r)*(1-smoothstep(.80,.91,pigment.b));
  float3 marked=pigment*(.92+(m-.5)*.35+(pore-.5)*.145)*lerp(float3(.85,.89,.98),float3(1,.97,.88),m)-vein*float3(.095,.071,.036);
  float2 orb=(float2(abs(p.x),p.y)-float2(.044,2.246))*float2(23,29);float bruise=saturate(1-dot(orb,orb)*.52)*smoothstep(.049,.084,p.z);
  float tear=saturate(1-abs(abs(p.x)-.048+.009*(f-.5))*155)*saturate((p.y-2.147)*16)*saturate((2.25-p.y)*55)*smoothstep(.051,.094,p.z);
  float moist=1-Pigment.a;marked*=1-float3(.24,.41,.38)*bruise-float3(.25,.32,.27)*tear;
  Base=lerp(lerp(pigment*.80,max(.012,marked),flesh),pigment,moist);Gloss=lerp(.24,.69,moist);Glow=moist*pow(saturate(pigment.g),5)*float3(.085,.094,.1);Opacity=1;
}
void S17Lab_float(float4 Bind,float4 Pigment,float4 Tint,float Mode,out float3 Base,out float Gloss,out float3 Glow,out float Opacity){
  float radius=length(Bind.xy-.5);float ph=radius*49-_Time.y*1.8;
#if defined(SHADER_STAGE_RAY_TRACING)
  // Closest-hit SM6.3 has no derivatives. Averaging the high-frequency ring
  // to a stable half-amplitude reduces stochastic aliasing in reflections.
  float rings=.5*saturate(1-radius*1.85)*Mode;
#else
  float rings=(.5+.5*cos(ph))*(1-smoothstep(.56,2.4,fwidth(ph)))*saturate(1-radius*1.85)*Mode;
#endif
  Base=Tint.rgb*(.82+.13*rings);Gloss=.955-.075*rings;Glow=Tint.rgb*rings*.025;Opacity=saturate(Tint.a+.04*rings);
}
void S17Transit_float(float4 Bind,float4 Pigment,float4 Tint,float Mode,out float3 Base,out float Gloss,out float3 Glow,out float Opacity){
  float2 edge=min(Bind.xy,1-Bind.xy);float gasket=1-smoothstep(.014,.075,min(edge.x,edge.y));Base=lerp(Tint.rgb,float3(.24,.22,.18),gasket*.18);Gloss=.965-.14*gasket;Glow=0;Opacity=saturate(Tint.a+.045*gasket);
}
void S17Ember_float(float4 Bind,float4 Pigment,float4 Tint,float Mode,out float3 Base,out float Gloss,out float3 Glow,out float Opacity){
  // Leave dark impact polygons dark; a warm bright painted flare can bloom in HDR.
  float3 v=Pigment.rgb*Tint.rgb;float flare=smoothstep(.76,1,max(max(v.r,v.g),v.b))*smoothstep(.17,.55,v.g);Base=v;Glow=v*flare*1.6;Gloss=0;Opacity=saturate(Pigment.a*Tint.a);
}
#define S17_HALF_WRAPPER(NAME) void NAME##_half(half4 Bind,half4 Pigment,half4 Tint,half Mode,out half3 Base,out half Gloss,out half3 Glow,out half Opacity){float3 a,e;float s,o;NAME##_float(Bind,Pigment,Tint,Mode,a,s,e,o);Base=(half3)a;Gloss=(half)s;Glow=(half3)e;Opacity=(half)o;}
S17_HALF_WRAPPER(S17Hand)
S17_HALF_WRAPPER(S17096)
S17_HALF_WRAPPER(S17Lab)
S17_HALF_WRAPPER(S17Transit)
S17_HALF_WRAPPER(S17Ember)
#endif
