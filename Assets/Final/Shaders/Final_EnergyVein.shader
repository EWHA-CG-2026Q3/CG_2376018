// 기말 셰이더 ③ 에너지 빛줄기 (벽을 타고 포털로 흐르는 빛)
// - Spline Extrude 메시의 UV.y = 경로 시작점부터의 거리(m) 를 이용해,
//   빛 덩어리(pulse)가 경로 끝(포털) 쪽으로 흘러가게 함
// - 바탕은 은은하게 빛나는 관, 그 위로 밝은 펄스가 지나감. 끝으로 갈수록 조금씩 더 밝아짐(에너지가 모임)
// - 빛 계산: 주광 + 동굴 점광들(Forward+ 루프)에 대한 Half-Lambert 확산광으로 관 표면 명암을 넣고,
//   프레넬로 가장자리를 밝혀 둥근 관처럼 보이게 함. 발광은 HDR 이라 Bloom 으로 번짐
Shader "CG/Final_EnergyVein"
{
    Properties
    {
        _BaseColor ("Tube Color", Color) = (0.12, 0.1, 0.25, 1)
        [HDR] _GlowColor ("Glow Color", Color) = (0.5, 0.35, 1.6, 1)
        [HDR] _PulseColor ("Pulse Color", Color) = (1.2, 1.6, 3.5, 1)
        _PulseSpacing ("Pulse Spacing (m)", Float) = 3
        _PulseLength ("Pulse Length (m)", Float) = 0.6
        _PulseSpeed ("Pulse Speed (m/s)", Float) = 2.2
        _TotalLength ("Total Length (m)", Float) = 40
        _EndBoost ("Brighter Toward End", Range(0, 3)) = 1.2
        _RimPower ("Rim Power", Range(0.5, 6)) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "VeinForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _GlowColor, _PulseColor;
                float _PulseSpacing, _PulseLength, _PulseSpeed, _TotalLength, _EndBoost, _RimPower;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                return o;
            }

            float HalfLambert(float3 N, float3 L) { float d = dot(N, L) * 0.5 + 0.5; return d * d; }

            float4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetCameraPositionWS() - i.positionWS);

                // 표면 명암: 모든 빛에 대해 Half-Lambert
                Light mainLight = GetMainLight();
                float3 lit = _BaseColor.rgb * HalfLambert(N, mainLight.direction) * mainLight.color * 0.3;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    lit += _BaseColor.rgb * HalfLambert(N, l.direction) * l.color * l.distanceAttenuation;
                LIGHT_LOOP_END
            #endif

                // 흐르는 펄스: 거리 s 를 시간만큼 뒤로 밀면 펄스가 앞(끝)으로 이동
                float s = i.uv.y;
                float phase = frac((s - _Time.y * _PulseSpeed) / _PulseSpacing);      // 0~1, 펄스 하나 안에서의 위치
                float pulse = smoothstep(_PulseLength / _PulseSpacing, 0, phase);      // 앞쪽은 날카롭고 뒤로 꼬리가 짧게
                pulse *= pulse;

                float toEnd = saturate(s / max(_TotalLength, 0.01));                   // 끝(포털)에 가까울수록 1
                float boost = 1 + _EndBoost * toEnd;
                float rim = pow(1 - saturate(dot(N, V)), _RimPower);

                float3 glow = _GlowColor.rgb * (0.35 + 0.65 * rim) * boost;
                float3 color = lit + glow + _PulseColor.rgb * pulse * boost;
                return float4(color, 1);
            }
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
