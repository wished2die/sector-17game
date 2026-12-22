Shader "Sector17/Industrial"
{
    Properties
    {
        _Color ("Paint", Color) = (1,1,1,1)
        [HideInInspector] _NaturalTerrain ("Natural terrain",Float) = 0
        _Stock ("Surface", Float) = 0
        _StockMap ("Surface mask", 2D) = "gray" {}
        _Wear ("Wear", Range(0,1)) = .45
        _Glow ("Emission", Range(0,3)) = 0
        _TintByVertex ("Vertex color", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 180
        CGPROGRAM
        #pragma surface surf BlinnPhong addshadow fullforwardshadows vertex:vert finalcolor:blendRelief nolightmap
        #pragma target 3.5
        #pragma multi_compile_local __ ZONE_WIND ZONE_RELIEF
        #include "Lighting.cginc"
        #include "Woodwind.cginc"
        #include "NaturalTerrain.cginc"
        fixed4 _Color;
        sampler2D _StockMap;
        half _Wear, _Glow, _TintByVertex, _Stock;

        struct Input
        {
            float3 worldPos; float3 worldNormal; fixed4 tint; half2 profile;
            #ifdef ZONE_WIND
            float3 atRest;
            #endif
            #ifdef ZONE_RELIEF
            float4 landscape;
            #endif
        };
        void blendRelief(Input i, SurfaceOutput s, inout fixed4 c)
        {
            #if defined(ZONE_RELIEF) && defined(UNITY_PASS_FORWARDBASE)
            c.rgb=lerp(c.rgb,i.landscape.rgb,i.landscape.a);
            #endif
        }
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.tint = v.color;
            #if defined(ZONE_RELIEF) && defined(UNITY_PASS_FORWARDBASE)
            // Match Vista shading before the first streamed tile can end.
            float3 worldVertex=mul(unity_ObjectToWorld,v.vertex).xyz;
            float sun=saturate(dot(UnityObjectToWorldNormal(v.normal),_WorldSpaceLightPos0.xyz));
            float3 exposed=NaturalSlopeColor(v.color.rgb, UnityObjectToWorldNormal(v.normal), worldVertex.y);
            o.landscape.rgb=exposed*(UNITY_LIGHTMODEL_AMBIENT.rgb+_LightColor0.rgb*(.074+.89*sun));
            o.landscape.a=smoothstep(51,94,distance(worldVertex,_WorldSpaceCameraPos));
            #endif
            #ifdef ZONE_WIND
            // Same deformation in the depth, shadow and lighting passes.
            o.atRest=mul(unity_ObjectToWorld,v.vertex).xyz;
            float2 drift=FieldWind(o.atRest.xz,.38)*(.335*v.color.a);
            v.vertex.xyz+=mul((float3x3)unity_WorldToObject,float3(drift.x,0,drift.y));
            #endif
            o.profile = v.texcoord2.xy;
            // Plate seams belong on walls, never on a moving buckle or a visor.
            float3x3 axis=(float3x3)unity_ObjectToWorld;
            float scale2=dot(axis[0],axis[0])+dot(axis[1],axis[1])+dot(axis[2],axis[2]);
            if((scale2<.87 && _TintByVertex<.5) || (_TintByVertex>.5 && _Stock>6.5)) o.profile.x=1;
        }
        void surf(Input i, inout SurfaceOutput o)
        {
            float3 local=mul(unity_WorldToObject,float4(i.worldPos,1)).xyz;
            float3 p=lerp(i.worldPos,local,i.profile.x)+.013;
            #ifdef ZONE_WIND
            p=i.atRest+.013;
            #endif
            float3 normal=normalize(i.worldNormal);
            float3 n=abs(lerp(normal,normalize(mul(normal,(float3x3)unity_ObjectToWorld)),i.profile.x));
            float2 plane=n.y>=max(n.x,n.z)?p.xz:n.x>=n.z?p.zy:p.xy;
            float4 mask=tex2D(_StockMap,plane*.57);
            float4 fine=tex2D(_StockMap,plane*2.39+mask.r*.034);
            float4 broad=tex2D(_StockMap,plane*.139);
            float blot=mask.r*.66+broad.r*.34;
            float streak=mask.g;
            float pits=mask.b*.62+fine.b*.38;
            float edge=i.profile.y;
            float3 paint=_Color.rgb*lerp(1,i.tint.rgb,_TintByVertex);
            float3 pigment=paint;
            float gloss=.038;
            float power=.14;
            float grazing=1-saturate(dot(normal,normalize(_WorldSpaceCameraPos-i.worldPos)));
            float rim=grazing*grazing*grazing;
            float soil=lerp(.72,1.26,blot)*lerp(.83,1.18,fine.r);
            float grunge=saturate(blot*.75+streak*.32+pits*.22-.24);
            float grain=(fine.a-.5)*.11+(pits-.5)*.18;
            if(_Stock<1.5)
            {
                float masonry=step(.5,_Stock);
                float weather=(1-_TintByVertex)*(1-i.profile.x)*saturate(1-_Glow*1.6);
                float2 cell=frac(plane/(n.y>.71?float2(1.42,1.42):float2(1.56,1.08)));
                float2 seam=min(cell,1-cell);
                float jointDist=min(seam.x,seam.y);
                float joint=1-smoothstep(.002,.011,jointDist);
                float border=1-smoothstep(.001,.006,abs(jointDist-.015));
                float stud=length(seam-float2(.045,.044));
                float bolt=(1-smoothstep(.009,.021,stud))*(1-masonry);
                float corrosion=smoothstep(.47,.78,grunge+joint*.18+edge*.11)*_Wear;
                float3 oxide=lerp(float3(.105,.066,.048),float3(.43,.227,.113),streak);
                float3 grime=lerp(oxide,paint*float3(.48,.47,.42),masonry);
                pigment*=1-_Wear*(.50*grunge)+grain*(.62+masonry)+(.48-blot)*.21;
                pigment=lerp(pigment,grime,corrosion*(.45+.40*weather));
                pigment*=1-(.64*joint+.43*bolt)*weather;
                pigment+=float3(.115,.108,.096)*(border+.55*step(stud,.008)*(1-masonry))*weather;
                float chip=smoothstep(.23,.64,mask.g*.7+mask.b*.3);
                pigment+=float3(.234,.217,.18)*edge*(.23+.72*chip)*(1-.65*masonry);
                gloss=lerp(.195,.034,grunge)*(1-.87*corrosion)+.21*edge*chip;
                gloss*=1-.8*masonry;
                power=lerp(.24,.09,masonry);
            }
            else if(_Stock<3.5)
            {
                // Cotton warp and weft lose contrast as a stitch falls below a pixel.
                float2 uv=plane*float2(86,114);
                float weave=sin(uv.x*6.283)*cos(uv.y*6.283);
                float fade=1-saturate(max(fwidth(uv.x),fwidth(uv.y))*1.6);
                float cotton=1-step(2.5,_Stock);
                pigment*=1-.35*_Wear*grunge+grain+.12*weave*fade*cotton+.17*edge;
                pigment+=rim*float3(.088,.077,.064)*cotton;
                gloss=lerp(.105,.026,cotton);
                power=.085;
            }
            else if(_Stock<4.5)
            {
                float ring=plane.x*37+mask.r*2.4+broad.r*4;
                float annual=sin(ring*6.283)*(1-saturate(fwidth(ring)*1.6));
                pigment*=.58+.52*streak+.22*fine.g+.078*annual+grain+.13*edge;
                pigment*=lerp(float3(.66,.59,.56),float3(1.11,1.08,1.03),blot);
                gloss=.047;
            }
            else if(_Stock<5.5)
            {
                float upward=smoothstep(.57,.98,normal.y);
                float damp=smoothstep(.52,.72,broad.r*.71+mask.r*.29)*upward;
                float aggregate=(mask.a-.5)*.27+(fine.a-.5)*.22;
                pigment*=soil*(.96+grain+aggregate*upward-.24*damp);
                pigment*=lerp(float3(1.04,.98,.89),float3(.86,.95,1.03),blot);
                #ifdef ZONE_RELIEF
                if(_NaturalTerrain>.5){
                    // Fractional layers only on steep faces; mipmapped mask and derivative
                    // fade keep the bedding detail from shimmering across distant ridges.
                    half face=smoothstep(.072,.245,1-saturate(normal.y));
                    float layer=(i.worldPos.y*.31+dot(i.worldPos.xz,float2(.031,-.018)))+broad.r*.65;
                    float band=cos(6.28318*layer)*(1-saturate(fwidth(layer)*2));
                    pigment=NaturalSlopeColor(pigment,normal,i.worldPos.y)*(1+face*(band*.075+.11*(fine.a-.5)));
                    damp*=1-.76*face;
                }
                #endif
                gloss=.022+.21*damp;
                power=.22;
            }
            else
            {
                float hide=step(6.5,_Stock);
                pigment*=1-.21*grunge*_Wear+.14*edge+grain*hide;
                gloss=lerp(.48,.078,hide);
                power=lerp(.43,.10,hide);
            }
            o.Albedo=pigment*(1-.12*i.profile.x);
            o.Gloss=gloss;
            o.Specular=power;
            o.Emission=paint*_Glow;
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
