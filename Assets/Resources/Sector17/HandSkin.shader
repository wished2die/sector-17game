Shader "Sector17/HumanSkin"
{
    Properties { _Color("Skin tone",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf BlinnPhong vertex:vert fullforwardshadows nolightmap
        fixed4 _Color;
        struct Input { fixed4 tint; float3 worldPos; half3 worldNormal; float3 bind; };
        void vert(inout appdata_full v,out Input o)
        { UNITY_INITIALIZE_OUTPUT(Input,o);o.tint=v.color;o.bind=v.texcoord1.xyz; }
        float grit(float2 p){
            float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
            q+=dot(q,q.yzx+33.33);
            return frac((q.x+q.y)*q.z);
        }
        float marks(float2 p){
            float2 f=frac(p),k=floor(p);f=f*f*(3-2*f);
            return lerp(lerp(grit(k),grit(k+float2(1,0)),f.x),
                        lerp(grit(k+float2(0,1)),grit(k+1),f.x),f.y);
        }
        void surf(Input i,inout SurfaceOutput o)
        {
            fixed3 pigment=_Color.rgb*i.tint.rgb;
            // Bind-pose coordinates keep the wear on the moving knuckles.
            float2 uv=i.bind.xz+i.bind.y*float2(.54,.91);
            half coarse=marks(uv*94);
            half fine=marks(uv*442+coarse*.56);
            half soil=smoothstep(.57,.84,coarse*.56+fine*.44);
            half fold=saturate((1-i.tint.g)*3.2);
            pigment*=1+.095*(fine-.5)-.12*soil-.13*fold;
            pigment*=lerp(half3(1,.982,.969),half3(.81,.727,.67),soil*(.53+.47*fold));
            half facing=saturate(dot(normalize(_WorldSpaceCameraPos-i.worldPos),normalize(i.worldNormal)));
            half scatter=(1-facing)*(1-facing);
            o.Albedo=pigment*.84;
            o.Emission=pigment*(.078+scatter*half3(.116,.065,.044));
            o.Gloss=.092; o.Specular=.12; o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
