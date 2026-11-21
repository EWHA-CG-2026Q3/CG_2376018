// Final 셰이더들이 같이 쓰는 그림자/깊이 패스용 정점 함수.
// - ShadowCaster: 이 물체가 그림자를 드리우게 함 (빛 방향으로 살짝 밀어 그림자 여드름 방지)
// - DepthOnly   : 깊이 텍스처에 기록 → Depth of Field 같은 후처리가 이 물체의 거리를 알 수 있음
#ifndef FINAL_SHADOW_DEPTH_PASSES_INCLUDED
#define FINAL_SHADOW_DEPTH_PASSES_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;   // URP가 그림자 그릴 때 넣어 주는 값 (방향광)
float3 _LightPosition;    // (점광/스포트광)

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

// DepthNormals: 깊이 + 화면 공간 normal 텍스처에 기록.
// Forward+ 에서 SSAO 가 켜져 있으면 URP 는 깊이 텍스처를 이 패스로 만든다.
// → 이 패스가 없으면 Decal(Screen Space)·SSAO·DoF 가 이 물체 표면을 알 수 없음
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
