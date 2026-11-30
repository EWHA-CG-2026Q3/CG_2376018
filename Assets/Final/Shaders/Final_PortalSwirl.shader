// 기말 셰이더 ⑤ 포털 안쪽 소용돌이 (Unlit, Additive)
Shader "CG/Final_PortalSwirl"
{
    Properties
    {
        [HDR] _InnerColor ("Inner Color", Color) = (0.45, 0.12, 1.2, 1)
        [HDR] _OuterColor ("Outer Color", Color) = (0.3, 0.9, 1.8, 1)
        _Twist ("Twist", Range(0, 12)) = 5
        _Arms ("Arms", Range(1, 8)) = 3
        _Speed ("Speed", Range(-3, 3)) = 0.5
        _Intensity ("Intensity", Range(0, 3)) = 1
        _EdgeSoft ("Edge Softness", Range(0.01, 0.4)) = 0.15
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "Swirl"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _InnerColor, _OuterColor;
                float _Twist, _Arms, _Speed, _Intensity, _EdgeSoft;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv - 0.5;
                float r = length(p) * 2;              // 가운데 0, 가장자리 1
                float ang = atan2(p.y, p.x);

                // 안쪽으로 갈수록 각도를 더 많이 비틀고, 시간에 따라 돌림
                float swirl = ang + _Twist * (1 - r) - _Time.y * _Speed;
                float arms = pow(0.5 + 0.5 * cos(swirl * _Arms), 3);
                float n = Noise(float2(swirl * 1.7, r * 7 - _Time.y * 0.9));
                float band = arms * (0.35 + 0.9 * n);
                float core = exp(-r * r * 10);

                float mask = 1 - smoothstep(1 - _EdgeSoft, 1, r);
                float3 col = lerp(_InnerColor.rgb, _OuterColor.rgb, saturate(r)) * (band * (0.3 + r) + core * 1.2);
                return float4(col * mask * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
