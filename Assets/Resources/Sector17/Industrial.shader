Shader "Sector17/Industrial"
{
    Properties
    {
        _Color ("Paint", Color) = (1,1,1,1)
        [HideInInspector] _NaturalTerrain ("Natural terrain",Float) = 0
        _Stock ("Surface", Float) = 0
        _StockMap ("Surface mask", 2D) = "gray" {}
        [HideInInspector] _Finish ("Pigment",2D)="gray" {}
        [HideInInspector] _FinishN ("Surface relief",2D)="bump" {}
        [HideInInspector] _Balance ("Balance",Vector)=(2,2,2,1)
        [HideInInspector] _Character ("Detail",Vector)=(0,0,0,0)
        [HideInInspector] _Forest ("Forest",2D)="gray" {}
        [HideInInspector] _ForestN ("Forest relief",2D)="bump" {}
        [HideInInspector] _Gravel ("Gravel",2D)="gray" {}
        [HideInInspector] _GravelN ("Gravel relief",2D)="bump" {}
        [HideInInspector] _Cliff ("Cliff",2D)="gray" {}
        [HideInInspector] _CliffN ("Cliff relief",2D)="bump" {}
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
        sampler2D _Finish,_FinishN;
        float4 _Balance,_Character;
        #ifdef ZONE_RELIEF
        sampler2D _Forest,_ForestN,_Cliff,_CliffN,_Gravel,_GravelN;
        #endif
        half _Wear, _Glow, _TintByVertex, _Stock;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
            fixed4 tint; half2 profile;
            #ifdef ZONE_WIND
            float3 atRest;
            #endif
            #ifdef ZONE_RELIEF
            float4 landscape;
            float2 habitat;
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
            // Procedural geometry has no imported UV tangents. Define a stable basis,
            // then project the world/object space relief back into that basis below.
            float3 anchor=abs(v.normal.y)<.94?float3(0,1,0):float3(0,0,1);
            v.tangent=float4(normalize(cross(anchor,v.normal)+float3(1e-7,0,0)),1);
            #if defined(ZONE_RELIEF)
            o.habitat=v.texcoord1.xy;
            #endif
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
            float3 normal=normalize(WorldNormalVector(i,float3(0,0,1)));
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
            if(_Stock<1.5 || _Stock>7.5)
            {
                float masonry=step(.5,_Stock);
                float weather=(1-_TintByVertex)*(1-i.profile.x)*saturate(1-_Glow*1.6);
                float2 cell=frac(plane/(n.y>.71?float2(1.42,1.42):float2(1.56,1.08)));
                float2 seam=min(cell,1-cell);
                float jointDist=min(seam.x,seam.y);
                float fadeJoint=1-smoothstep(.012,.065,max(fwidth(plane.x),fwidth(plane.y)));
                if(_Stock>7.5)fadeJoint=0;
                float joint=(1-smoothstep(.002,.011,jointDist))*fadeJoint;
                float border=(1-smoothstep(.001,.006,abs(jointDist-.015)))*fadeJoint;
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
            float range=length(_WorldSpaceCameraPos-i.worldPos);
            float amount=(1-smoothstep(29,91,range))*(1-saturate(_Glow*1.25));
            float2 uv=plane*_Balance.w;
            float2 ripple=tex2D(_FinishN,uv).rg*2-1;
            float3 scan=tex2D(_Finish,uv).rgb*_Balance.xyz;
            #if defined(ZONE_RELIEF)
                // Biome values use the same interpolated field as grass and tree placement.
                float2 forestUV=float2(.78*p.x+.63*p.z,-.63*p.x+.78*p.z)*.284;
                float2 stoneUV=plane*.157;
                float2 gritUV=plane*.394;
                float3 litter=tex2D(_Forest,forestUV).rgb*float3(2.406,2.833,3.806);
                float3 scree=tex2D(_Gravel,gritUV).rgb*float3(2.429,3.750,6.892);
                float3 rock=tex2D(_Cliff,stoneUV).rgb*float3(1.947,2.429,3.188);
                float2 leafN=tex2D(_ForestN,forestUV).xy*2-1;
                leafN=mul(float2x2(.78,-.63,.63,.78),leafN);
                float2 gritN=tex2D(_GravelN,gritUV).xy*2-1;
                float2 stoneN=tex2D(_CliffN,stoneUV).xy*2-1;
                float patch=broad.r-.5+(mask.r-.5)*.51;
                float woods=smoothstep(.17,.55,i.habitat.x+patch*.82);
                float loose=smoothstep(.25,.68,i.habitat.y+patch*.94+.20*abs(mask.g-.5));
                float crags=smoothstep(.058,.252,1-normal.y+.051*patch+smoothstep(80,270,p.y)*.18);
                float3 earth=lerp(scan,litter,woods);
                earth=lerp(earth,scree,loose);
                scan=lerp(earth,rock,crags);
                ripple=lerp(lerp(lerp(ripple,leafN,woods),gritN,loose),stoneN,crags);
                pigment*=lerp(float3(1.03,1.04,.94),float3(1.09,.92,.79),woods*.62);
                pigment*=1+.15*patch;
            #elif defined(ZONE_WIND)
                // Bark stays attached to the rest pose. Green leaves pick up back light.
                float foliage=saturate((paint.g-paint.r)*6+.12);
                float back=pow(saturate(dot(normalize(i.worldPos-_WorldSpaceCameraPos),_WorldSpaceLightPos0.xyz)),3);
                pigment*=1+foliage*(.13*normal.y+.24*back);
                amount*=lerp(.87,.41,foliage);
                gloss*=.31;
            #endif
            float value=dot(scan,float3(.34,.52,.14));
            float3 patina=lerp(value.xxx,scan,.44);
            pigment*=lerp(1,clamp(1+(patina-1)*_Character.x,.39,1.72),amount);
            float rust=saturate((scan.r-scan.g)*1.8+.28)*_Character.z*amount*_Wear;
            pigment=lerp(pigment,float3(.38,.178,.076)*value,.77*rust);
            gloss*=clamp(1+(value-1)*amount*.58-rust*.78,.25,1.36);
            float3 relief=n.y>=max(n.x,n.z)?float3(ripple.x,0,ripple.y):
                n.x>=n.z?float3(0,ripple.y,ripple.x):float3(ripple,0);
            float3 localSlope=mul((float3x3)unity_ObjectToWorld,relief);
            localSlope*=length(relief)*rsqrt(dot(localSlope,localSlope)+1e-8);
            relief=lerp(relief,localSlope,i.profile.x)*(_Character.y*amount);
            float3 tangent=WorldNormalVector(i,float3(1,0,0));
            float3 bitangent=WorldNormalVector(i,float3(0,1,0));
            o.Normal=normalize(float3(dot(relief,tangent),dot(relief,bitangent),1));
            o.Albedo=pigment*(1-.12*i.profile.x);
            o.Gloss=gloss;
            o.Specular=power;
            o.Emission=paint*_Glow;
            if(_Stock>8.5){
                // Opaque sky reflection on the surviving panes. The broken bays stay open.
                float3 view=normalize(i.worldPos-_WorldSpaceCameraPos);
                float3 mirrored=reflect(view,normal);
                float sky=smoothstep(-.075,.32,mirrored.y+.08*(blot-.5));
                float clarity=saturate(.91-.30*grunge+grain);
                o.Albedo=paint*(.40+.25*blot);
                o.Normal=float3(0,0,1);
                o.Specular=.62;o.Gloss=.53*clarity;
                o.Emission=unity_FogColor.rgb*half3(.66,.83,.94)*(.092+.24*sky+.21*rim)*clarity;
            }
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
