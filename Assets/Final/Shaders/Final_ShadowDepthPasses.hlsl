// 그림자/깊이 패스 공통
#ifndef FINAL_SHADOW_DEPTH_PASSES_INCLUDED
#define FINAL_SHADOW_DEPTH_PASSES_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;   // (점광/스포트광)

struct ShadowAttributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
struct ShadowVaryings   { float4 positionCS : SV_POSITION; };

ShadowVaryings ShadowVert(ShadowAttributes input)
{
    ShadowVaryings o;
    float3 posWS = TransformObjectToWorld(input.positionOS);
    float3 nWS   = TransformObjectToWorldNormal(input.normalOS);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDir = normalize(_LightPosition - posWS);
#else
    float3 lightDir = _LightDirection;
#endif
    float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
#if UNITY_REVERSED_Z
    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
#else
    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
#endif
    o.positionCS = cs;
    return o;
}

ShadowVaryings DepthVert(ShadowAttributes input)
{
    ShadowVaryings o;
    o.positionCS = TransformObjectToHClip(input.positionOS);
    return o;
}

half4 EmptyFrag(ShadowVaryings input) : SV_Target { return 0; }

// DepthNormals
struct NormalsVaryings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

NormalsVaryings DepthNormalsVert(ShadowAttributes input)
{
    NormalsVaryings o;
    o.positionCS = TransformObjectToHClip(input.positionOS);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return o;
}

half4 DepthNormalsFrag(NormalsVaryings input) : SV_Target
{
    return half4(NormalizeNormalPerPixel(input.normalWS), 0);
}

#endif
