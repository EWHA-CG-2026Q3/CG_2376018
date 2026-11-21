// 기말 셰이더 ① 수정(Crystal)
// 빛 계산을 직접 작성:
//  - 주광 + 동굴의 점광들(Forward+ 클러스터 루프)을 모두 반복하며
//    · Wrap 확산광: 빛이 수정 안으로 살짝 스며들어 어두운 면도 완전히 검지 않게
//    · Blinn-Phong 반사광: N·H 의 거듭제곱
//    · 투과광: 빛이 수정 뒤에서 비칠 때(V·-L) 반대편이 밝아지는 효과
//  - 프레넬: 비스듬히 보이는 가장자리일수록 테두리 색이 강해지고 무지개빛(iridescence)이 돎
//  - 발광이 시간에 따라 숨 쉬듯 밝아졌다 어두워짐
//  - (포털용) UV.x 를 따라 빛줄기가 흐르는 효과
Shader "CG/Final_Crystal"
{
    Properties
    {
        [Header(Color)]
        _DeepColor ("Deep Color (정면에서 보이는 속 색)", Color) = (0.25, 0.1, 0.55, 1)
        _BaseColor ("Base Color (비스듬히 보이는 색)", Color) = (0.7, 0.5, 1, 1)
        _Ambient ("Ambient", Color) = (0.12, 0.1, 0.2, 1)

        [Header(Lighting)]
        _Wrap ("Wrap Diffuse", Range(0, 1)) = 0.5
        _Shininess ("Shininess", Range(4, 512)) = 96
        _SpecStrength ("Specular Strength", Range(0, 4)) = 1.5
        _Translucency ("Translucency", Range(0, 3)) = 0.8

        [Header(Fresnel)]
        [HDR] _RimColor ("Rim Color", Color) = (0.8, 0.7, 1.6, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _Iridescence ("Iridescence", Range(0, 1)) = 0.35

        [Header(Emission)]
        [HDR] _EmissionColor ("Emission", Color) = (0.6, 0.3, 1.2, 1)
        _PulseSpeed ("Pulse Speed", Range(0, 6)) = 1.5
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.35

        [Header(UV Flow  portal ring)]
        [HDR] _FlowColor ("Flow Color", Color) = (0.6, 1.2, 2, 1)
        _FlowStrength ("Flow Strength", Range(0, 3)) = 0
        _FlowSpeed ("Flow Speed", Range(-3, 3)) = 0.6
        _FlowSharpness ("Flow Sharpness", Range(1, 64)) = 12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _DeepColor, _BaseColor, _Ambient;
            float  _Wrap, _Shininess, _SpecStrength, _Translucency;
            float4 _RimColor; float _RimPower, _Iridescence;
            float4 _EmissionColor; float _PulseSpeed, _PulseAmount;
            float4 _FlowColor; float _FlowStrength, _FlowSpeed, _FlowSharpness;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "CrystalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            // 빛 하나에 대한 수정의 반응 (확산 + 반사 + 투과). 주광과 점광이 같은 함수를 씀
            void ShadeLight(Light light, float3 N, float3 V, float3 surface, inout float3 diffuseSum, inout float3 specSum)
            {
                float3 L = light.direction;
                float3 radiance = light.color * light.distanceAttenuation * light.shadowAttenuation;

                float NdotL = dot(N, L);
                float wrapped = saturate((NdotL + _Wrap) / (1 + _Wrap));          // Wrap 확산광
                diffuseSum += surface * wrapped * radiance;

                float3 H = normalize(L + V);                                        // Blinn-Phong 반쪽 벡터
                float spec = pow(saturate(dot(N, H)), _Shininess) * _SpecStrength;
                specSum += spec * radiance;

                float back = pow(saturate(dot(V, -L)), 4) * _Translucency;          // 빛이 수정 뒤에서 비칠 때
                specSum += back * surface * radiance;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);
                float NdotV = saturate(dot(N, V));
                float fresnel = pow(1 - NdotV, _RimPower);

                // 정면은 깊은 속 색, 가장자리로 갈수록 밝은 색
                float3 surface = lerp(_DeepColor.rgb, _BaseColor.rgb, pow(1 - NdotV, 1.5));

                float3 diffuseSum = 0, specSum = 0;

                // ① 주광 (그림자 포함)
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                ShadeLight(GetMainLight(shadowCoord), N, V, surface, diffuseSum, specSum);

                // ② 추가 광원들: 동굴의 보라/청록 점광 — Forward+ 클러스터 루프
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;                 // LIGHT_LOOP_BEGIN 매크로가 쓰는 변수
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                    ShadeLight(light, N, V, surface, diffuseSum, specSum);
                LIGHT_LOOP_END
            #endif

                // ③ 프레넬 테두리 + 무지개빛: N·V 와 시간으로 색상환을 돌림
                float3 rainbow = 0.5 + 0.5 * cos(6.2832 * (NdotV * 1.5 + _Time.y * 0.05 + float3(0, 0.33, 0.67)));
                float3 rim = fresnel * (_RimColor.rgb + rainbow * _Iridescence);

                // ④ 숨 쉬는 발광 (높이마다 위상이 달라 아래→위로 물결치듯)
                float pulse = 1 + _PulseAmount * sin(_Time.y * _PulseSpeed + input.positionWS.y * 2);
                float3 emission = _EmissionColor.rgb * pulse;

                // ⑤ UV.x 를 따라 흐르는 빛줄기 (포털 고리용, Flow Strength 0이면 꺼짐)
                float band = pow(0.5 + 0.5 * cos(6.2832 * (input.uv.x - _Time.y * _FlowSpeed)), _FlowSharpness);
                float3 flow = band * _FlowColor.rgb * _FlowStrength;

                float3 color = surface * _Ambient.rgb + diffuseSum + specSum + rim + emission + flow;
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
