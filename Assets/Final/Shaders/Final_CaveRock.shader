// 기말 셰이더 ② 동굴 바위 / 벽 / 바닥
// 중간 때 "주변 바위와 벽이 너무 어둡다"는 문제를 빛 계산으로 해결:
//  - 주광 + 동굴의 모든 점광을 반복하며 Wrap(Half-Lambert 계열) 확산광 → 빛을 등진 면도 검게 죽지 않음
//  - 반구 주변광: 위를 향한 면과 아래를 향한 면에 다른 주변광 색
//  - 수정 반사광(직접 만든 가짜 점광): 중앙 수정은 발광 재질이라 실제로 주변을 비추지 못하므로,
//    수정 위치·색·범위를 받아 셰이더 안에서 거리 감쇠와 확산광을 직접 계산해 바위에 보랏빛을 입힘
//  - 텍스처 없이 월드 좌표 노이즈 + 지층 줄무늬로 바위 색에 변화를 줌
Shader "CG/Final_CaveRock"
{
    Properties
    {
        [Header(Albedo)]
        _BaseColor ("Base Color", Color) = (0.27, 0.26, 0.36, 1)
        _VariationColor ("Variation Color", Color) = (0.18, 0.16, 0.26, 1)
        _NoiseScale ("Noise Scale", Range(0.05, 4)) = 0.8
        _StrataScale ("Strata Scale", Range(0, 12)) = 3
        _StrataStrength ("Strata Strength", Range(0, 1)) = 0.25

        [Header(Lighting)]
        _Wrap ("Wrap Diffuse", Range(0, 1)) = 0.6
        _AmbientTop ("Ambient (위를 향한 면)", Color) = (0.16, 0.15, 0.26, 1)
        _AmbientBottom ("Ambient (아래를 향한 면)", Color) = (0.05, 0.05, 0.09, 1)
        _SpecStrength ("Specular Strength", Range(0, 1)) = 0.08
        _Shininess ("Shininess", Range(2, 128)) = 16

        [Header(Crystal Bounce Light)]
        _GlowPosition ("Crystal Position (World)", Vector) = (0.5, 3, 0.5, 0)
        [HDR] _GlowColor ("Crystal Glow Color", Color) = (0.9, 0.5, 1.6, 1)
        _GlowRange ("Crystal Glow Range", Range(0.5, 30)) = 9
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _VariationColor;
            float  _NoiseScale, _StrataScale, _StrataStrength;
            float  _Wrap; float4 _AmbientTop, _AmbientBottom; float _SpecStrength, _Shininess;
            float4 _GlowPosition, _GlowColor; float _GlowRange;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "RockForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            // 3D 값 노이즈: 격자 꼭짓점마다 해시로 난수를 만들고 부드럽게 보간
            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float ValueNoise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                float3 u = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i + float3(0,0,0)), Hash(i + float3(1,0,0)), u.x),
                                 lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), u.x), u.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), u.x),
                                 lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), u.x), u.y), u.z);
            }

            // 빛 하나에 대한 바위의 반응: Wrap 확산 + 약한 Blinn-Phong
            float3 ShadeLight(float3 L, float3 radiance, float3 N, float3 V, float3 albedo)
            {
                float wrapped = saturate((dot(N, L) + _Wrap) / (1 + _Wrap));
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), _Shininess) * _SpecStrength;
                return (albedo * wrapped + spec) * radiance;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 P = input.positionWS;
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - P);

                // 바위 색: 노이즈 두 겹 + 높이에 따른 지층 줄무늬
                float n = ValueNoise(P * _NoiseScale) * 0.65 + ValueNoise(P * _NoiseScale * 3.1) * 0.35;
                float strata = 0.5 + 0.5 * sin(P.y * _StrataScale + n * 4);
                float3 albedo = lerp(_VariationColor.rgb, _BaseColor.rgb, n);
                albedo *= 1 - _StrataStrength * strata;

                // 반구 주변광
                float3 color = albedo * lerp(_AmbientBottom.rgb, _AmbientTop.rgb, N.y * 0.5 + 0.5);

                // ① 주광
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(P));
                color += ShadeLight(mainLight.direction, mainLight.color * mainLight.distanceAttenuation * mainLight.shadowAttenuation, N, V, albedo);

                // ② 동굴 점광들 (Forward+ 클러스터 루프)
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = P;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, P, half4(1, 1, 1, 1));
                    color += ShadeLight(light.direction, light.color * light.distanceAttenuation * light.shadowAttenuation, N, V, albedo);
                LIGHT_LOOP_END
            #endif

                // ③ 수정 반사광: 셰이더 안에서 직접 계산하는 점광
                float3 toGlow = _GlowPosition.xyz - P;
                float dist = length(toGlow);
                float atten = saturate(1 - dist / _GlowRange);
                atten *= atten;                                     // 가까울수록 급격히 밝아지게 (제곱 감쇠)
                color += ShadeLight(toGlow / max(dist, 1e-4), _GlowColor.rgb * atten, N, V, albedo);

                return float4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment EmptyFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Final_ShadowDepthPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment EmptyFrag
            #include "Final_ShadowDepthPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #include "Final_ShadowDepthPasses.hlsl"
            ENDHLSL
        }
    }
}
