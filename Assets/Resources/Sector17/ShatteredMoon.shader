Shader "Hidden/Sector17/ShatteredMoon"
{
    Properties
    {
        _LunarAlbedo("NASA lunar albedo", 2D) = "gray" {}
        _LunarRelief("NASA LOLA relief", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/SpaceTransforms.hlsl"
        TEXTURE2D(_LunarAlbedo); SAMPLER(sampler_LunarAlbedo);
        TEXTURE2D(_LunarRelief); SAMPLER(sampler_LunarRelief);
        float4 _S17MoonState; // darkness, weather clarity, opacity, energy gain
        float _S17MoonPhase;
        float _S17MoonOrbit;
        float _S17MoonLoopPhase;
        float _S17MoonNightTone; // 1 production; 0 only for isolated 0.106 tone A/B
        float4 CelestialClip(float3 positionOS)
        {
            float4 clip=TransformObjectToHClip(positionOS);
            // Retain genuine relative mesh depth, within the extreme far end of the
            // camera depth range. All ordinary terrain/structure depth takes priority.
            // No distant scene geometry or alternate projection is created.
            float nearPart=saturate((23.75-clip.w)/17.3);
            #if defined(UNITY_REVERSED_Z)
                clip.z=clip.w*(2e-9+nearPart*7e-9);
            #else
                clip.z=clip.w*(1.0-(3e-7+nearPart*7e-7));
            #endif
            return clip;
        }
        // Exact per-piece orbit pivots. A zero ID leaves every main lunar vertex fixed.
        float3 RotateOrbit(float3 v,float3 axis,float angle){float sn,cs;sincos(angle,sn,cs);return v*cs+cross(axis,v)*sn+axis*dot(axis,v)*(1-cs);}
        struct RockIn { float3 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float4 orbital:TEXCOORD1; };
        struct RockVary { float4 positionCS:SV_POSITION; float3 local:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; };
        RockVary RockVert(RockIn v)
        {
            RockVary o;
            float3 position=v.pos, normal=v.normal;
            if(v.orbital.w>.5){
                float id=v.orbital.w;
                float3 ax=normalize(float3(.11+.19*sin(id*1.73),.16+.26*cos(id*.83),1));
                float speed=1+step(.72,frac(id*.618033988)); // 1500 or 750 sec closed orbit, 10x slower
                float angle=_S17MoonOrbit*6.28318530718*speed;
                float3 spin=normalize(float3(.48+.32*cos(id*1.1),.6+.24*sin(id*.74),.3));
                float roll=_S17MoonOrbit*6.28318530718*(3+floor(frac(id*.381966)*4));
                float3 pivot=v.orbital.xyz;
                position=RotateOrbit(pivot+RotateOrbit(v.pos-pivot,spin,roll),ax,angle);
                normal=RotateOrbit(RotateOrbit(v.normal,spin,roll),ax,angle);
            }
            o.positionCS=CelestialClip(position);
            o.local=v.pos; // material remains attached to moving debris, no swimming
            o.normal=normal;
            o.uv=v.uv;
            return o;
        }
        float LightRock(float3 normal)
        {
            float3 key=normalize(float3(.65,.61,-.48));
            float3 silverRim=normalize(float3(.58,.42,.70));
            return .18+.88*saturate(dot(normal,key))+.32*saturate(dot(normal,silverRim));
        }
        float DeepNightTone(){return smoothstep(.22,.80,_S17MoonState.x);}
        float3 DisplayStone(float3 source,float illumination)
        {
            // The color target is already pre-exposed when this presentation-only
            // pass runs. These are bounded display-radiance values, not world lux.
            float dark=_S17MoonState.x;
            float3 stone=source*float3(.83,.94,1.12)*illumination*lerp(2.35,3.05,dark);
            // Highlight compression, not a pure white cap. The blue-gray regolith
            // remains a pale silhouette through daytime scattering.
            stone=stone/(1+.24*stone);
            float3 haze=float3(.19,.28,.45);
            float3 bounded=min(lerp(stone,haze,(1-dark)*.26+(1-_S17MoonState.y)*.09),float3(.87,.93,1.01));
            // Apply after the original highlight rolloff so existing crater and
            // fracture contrast survives. Both the base rock AND post-cloud
            // recovery use this exact tone. Fade to untouched 0.105 daylight/
            // early dawn; this is only baked-display radiance, not exposure/lux.
            // A modest further stone-only reduction at true night, not the current.
            // Legacy A/B holds the 0.106 tone with the same physical cloud ordering.
            float3 nightTone=lerp(float3(.210,.230,.255),float3(.1596,.1748,.1938),_S17MoonNightTone);
            return bounded*lerp(float3(1,1,1),nightTone,DeepNightTone());
        }
        float4 LunarFrag(RockVary v):SV_Target
        {
            float3 normal=normalize(v.normal);
            float3 relief=SAMPLE_TEXTURE2D(_LunarRelief,sampler_LunarRelief,v.uv).xyz*2-1;
            float3 east=normalize(float3(-normal.z,0,normal.x)+float3(1e-5,0,0));
            float3 north=normalize(cross(east,normal));
            float3 shaded=normalize(normal*max(.35,relief.z)+.48*relief.x*east+.48*relief.y*north);
            float3 rgb=SAMPLE_TEXTURE2D(_LunarAlbedo,sampler_LunarAlbedo,v.uv).rgb;
            return float4(DisplayStone(rgb,LightRock(shaded)),_S17MoonState.z);
        }
        float hash(float3 a)
        {
            a=frac(a*.1031);a+=dot(a,a.yzx+33.33);return frac((a.x+a.y)*a.z);
        }
        float noise(float3 v)
        {
            float3 a=floor(v);float3 f=frac(v);f=f*f*(3-2*f);
            return lerp(lerp(lerp(hash(a),hash(a+float3(1,0,0)),f.x),
              lerp(hash(a+float3(0,1,0)),hash(a+float3(1,1,0)),f.x),f.y),
              lerp(lerp(hash(a+float3(0,0,1)),hash(a+float3(1,0,1)),f.x),
              lerp(hash(a+float3(0,1,1)),hash(a+float3(1,1,1)),f.x),f.y),f.z);
        }
        float4 WallFrag(RockVary v):SV_Target
        {
            float n=noise(v.local*9.7)*.75+.25*noise(v.local*26);
            float layer=.5+.5*sin(v.local.z*19+v.local.y*4.5+v.local.x*3.8+n*5.1);
            float variation=saturate(n*.73+layer*.27);
            float3 rock=lerp(float3(.018,.021,.029),float3(.15,.16,.185),variation*variation);
            float light=LightRock(normalize(v.normal))+.16;
            return float4(DisplayStone(rock,light),_S17MoonState.z);
        }
        bool ExternalRole(float role){return (role>4.5&&role<6.5)||role>7.5;}
        struct EnergyIn { float3 pos:POSITION; float4 pulse:TEXCOORD0; float3 d1:TEXCOORD1; float3 d2:TEXCOORD2; float3 d3:TEXCOORD3; };
        struct EnergyVary { float4 positionCS:SV_POSITION; float4 pulse:TEXCOORD0; };
        EnergyVary EnergyVert(EnergyIn v)
        {
            float q=frac(ExternalRole(v.pulse.w)?_S17MoonLoopPhase:_S17MoonPhase)*4.0;
            float t=frac(q);t=t*t*(3-2*t);
            float3 delta;
            if(q<1)delta=lerp(float3(0,0,0),v.d1,t);
            else if(q<2)delta=lerp(v.d1,v.d2,t);
            else if(q<3)delta=lerp(v.d2,v.d3,t);
            else delta=lerp(v.d3,float3(0,0,0),t);
            // Real shape changes of external strands, with fixed ends. The 10 s
            // continuous GPU curve deforms front and outside magnetic loops.
            if(ExternalRole(v.pulse.w))delta*=1+.65*sin(3.14159265359*v.pulse.x);
            EnergyVary o;
            o.positionCS=CelestialClip(v.pos+delta);o.pulse=v.pulse;
            return o;
        }
        float4 EnergyFrag(EnergyVary v):SV_Target
        {
            float u=v.pulse.x,role=v.pulse.w;
            bool external=ExternalRole(role);
            float slowPhase=external?_S17MoonLoopPhase:_S17MoonPhase;
            float age=u-slowPhase*v.pulse.z+v.pulse.y;
            float wave=.5+.5*cos(age*6.28318530718);
            float head=pow(saturate(wave),3.2);
            float second=pow(saturate(.5+.5*cos((2*age+.36)*6.28318530718)),4.0);
            float pulse=saturate(head+.19*second);
            float3 violet=float3(.29,.023,.82);
            float3 hot=lerp(violet,float3(.92,.74,1),pulse);
            float3 rgb;
            if(role<.5)rgb=lerp(float3(.35,.069,.78),float3(.51,.21,.92),pulse)*(.27+.18*pulse);
            else if(role<1.5)rgb=violet*(.11+.10*pulse);
            else if(role<2.5)rgb=hot*(.42+1.24*pulse);
            else if(role<3.5)rgb=hot*(.10+.59*pulse);
            else if(role<4.5)rgb=hot*(.075+.43*pulse)*(.36+.64*wave);
            else if(role<5.5)rgb=hot*(.19+.78*pulse);
            else if(role<6.5)rgb=hot*(.075+.38*pulse);
            else if(role<7.5)rgb=violet*(.014+.031*pulse); // compact ion mist only at the gap anchors
            else rgb=violet*(.035+.19*pulse);
            // A deterministic minority of closed FRONT/OUTER strands actually grow
            // from their first fixed surface point to their return point, linger,
            // then disappear progressively. Other external strands stay glowing.
            // Smooth feathered moving heads/tails are true arc-length/tube UV masks,
            // not whole-strand on/off flashing. The gap cores and surface veins
            // never select this branch or stop glowing.
            if(external&&frac(v.pulse.y*7.179+role*.137)<.42){
                float life=frac(_S17MoonLoopPhase+frac(v.pulse.y*1.351+role*.17));
                float reveal=smoothstep(.022,.52,life);
                float release=smoothstep(.69,.975,life);
                float leadingMask=1-smoothstep(reveal-.052,reveal+.052,u);
                float tail=smoothstep(release-.052,release+.052,u);
                float envelope=smoothstep(0,.045,life)*(1-smoothstep(.945,1,life));
                rgb*=leadingMask*tail*envelope;
            }
            // Additive pre-exposed radiance, no accumulated energy when the sky isn't in view.
            // Leave genuine violet plasma emission at its approved 0.105 level.
            // Its darkened stone backdrop makes currents much more prominent;
            // the regolith itself has no emissive energy contribution.
            return float4(rgb*_S17MoonState.w,0);
        }
        struct GlowIn {float3 pos:POSITION;float2 uv:TEXCOORD0;};
        struct GlowVary {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
        GlowVary GlowVert(GlowIn v){GlowVary o;o.positionCS=CelestialClip(v.pos);o.uv=v.uv*2-1;return o;}
        float4 GlowFrag(GlowVary v):SV_Target{
            // A broad, soft optical scattering field, drawn BEFORE the solid pieces
            // and before real cloud/fog composition. No hard disc, edge or halo ring.
            float2 q=v.uv*float2(1,.97);float r=length(q);
            float spread=exp(-4.7*r*r)*(1-smoothstep(.72,1.0,r));
            float uneven=.78+.22*saturate(.6+q.x*.44-q.y*.32+.12*sin(5*q.x+3*q.y));
            float night=pow(saturate(_S17MoonState.x),1.7);
            float3 violet=float3(.13,.035,.23)*spread*uneven*night*_S17MoonState.w*lerp(1,.70,DeepNightTone());
            return float4(violet,0);
        }
        // Clear only the depth written by this Moon, after real internal rock /
        // plasma depth sorting is complete. Native HDRP cloud raymarch/upscale
        // must see the exact infinite sky depth, not a finite camera-far object.
        struct LunarDepthResetVary {float4 positionCS:SV_POSITION;};
        LunarDepthResetVary LunarDepthResetVert(uint vid:SV_VertexID)
        {
            LunarDepthResetVary o;
            o.positionCS=float4(vid==1?3.:-1.,vid==2?3.:-1.,UNITY_RAW_FAR_CLIP_VALUE,1.);
            return o;
        }
        float4 LunarDepthResetFrag(LunarDepthResetVary v):SV_Target{return float4(0,0,0,0);}
        ENDHLSL
        Pass
        {
            Name "Cratered lunar rock" Cull Back ZWrite On ZTest LEqual
            // HDRP UserStencilUsage.UserBit1 is reserved for this local lunar pass.
            Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp Always Pass Replace }
            Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex RockVert
            #pragma fragment LunarFrag
            ENDHLSL
        }
        Pass
        {
            Name "Exposed fracture strata" Cull Back ZWrite On ZTest LEqual
            // HDRP UserStencilUsage.UserBit1 is reserved for this local lunar pass.
            Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp Always Pass Replace }
            Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex RockVert
            #pragma fragment WallFrag
            ENDHLSL
        }
        Pass
        {
            Name "Three-dimensional cyclic lightning" Cull Off ZWrite Off ZTest LEqual
            Blend One One ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EnergyVert
            #pragma fragment EnergyFrag
            ENDHLSL
        }
        Pass
        {
            Name "Soft violet atmospheric scattering" Cull Off ZWrite Off ZTest LEqual
            Blend One One ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GlowVert
            #pragma fragment GlowFrag
            ENDHLSL
        }
        Pass
        {
            Name "Restore native infinite sky depth only on lunar stencil"
            Cull Off ZTest Always ZWrite On ColorMask 0
            // Match only the user bit written by the two actual depth-tested
            // lunar solids. Clear that bit immediately, leaving all HDRP bits.
            // No foreground, no cloud, no camera color read and no depth of
            // ordinary world geometry are touched.
            Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp Equal Pass Zero }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LunarDepthResetVert
            #pragma fragment LunarDepthResetFrag
            ENDHLSL
        }
    }
    Fallback Off
}
