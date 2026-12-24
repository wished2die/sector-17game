// Preserve native HDRP Lit shading (UV sampling, cutout, normals, mask, detail, lighting).
// Wrap only the native raster vertex modification; RT remains unchanged (survey renderers are RT-Off).
#ifndef SECTOR17_SURVEY_WIND_DATA_INCLUDED
#define SECTOR17_SURVEY_WIND_DATA_INCLUDED
#if !defined(SHADER_STAGE_RAY_TRACING)
    #define ApplyVertexModification Sector17SurveyNativeVertexModification
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"
    #undef ApplyVertexModification

    // Normally zero. The isolated QA camera sets/restores this only to prove two precise phases.
    float _Sector17SurveyWindProbeActive;
    float _Sector17SurveyWindProbeTime;

    void ApplyVertexModification(AttributesMesh input, float3 normalWS, inout float3 positionRWS, float3 timeParameters)
    {
        Sector17SurveyNativeVertexModification(input, normalWS, positionRWS, timeParameters);
        #if defined(ATTRIBUTES_NEED_COLOR)
            float2 xz=GetAbsolutePositionWS(positionRWS).xz;
            float t=(_Sector17SurveyWindProbeActive>0.5)?_Sector17SurveyWindProbeTime:timeParameters.x;
            float front=sin(dot(xz,float2(.23,.105))-t*1.52);
            float eddy=sin(dot(xz,float2(.71,-.51))-t*2.88);
            float gust=.34+.68*front+.38*.38*eddy;
            positionRWS.xz+=float2(gust-.14*eddy,.41*gust+.25*eddy)*(.335*input.color.a);
        #endif
    }
#else
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"
#endif
#endif
