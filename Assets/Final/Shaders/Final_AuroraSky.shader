// 기말 셰이더 ④ 오로라 하늘 (Skybox)
Shader "CG/Final_AuroraSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.015, 0.02, 0.06, 1)
        _HorizonColor ("Horizon Color", Color) = (0.16, 0.08, 0.26, 1)
        _GroundColor ("Below Horizon", Color) = (0.03, 0.025, 0.05, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(0.5, 8)) = 2.5

        [Header(Aurora)]
        [HDR] _AuroraLow ("Aurora Bottom Color", Color) = (0.1, 1.4, 1.1, 1)
        [HDR] _AuroraHigh ("Aurora Top Color", Color) = (1.1, 0.3, 1.6, 1)
        _AuroraIntensity ("Aurora Intensity", Range(0, 4)) = 1.3
        _AuroraScale ("Aurora Scale", Range(0.1, 3)) = 0.6
        _AuroraSpeed ("Aurora Speed", Range(0, 1)) = 0.05
        _AuroraHeight ("Aurora Height (dir.y)", Range(0, 1)) = 0.25

        [Header(Stars)]
        _StarDensity ("Star Density", Range(0, 0.2)) = 0.04
        _StarBrightness ("Star Brightness", Range(0, 4)) = 1.4
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor, _HorizonColor, _GroundColor; float _HorizonSharpness;
                float4 _AuroraLow, _AuroraHigh; float _AuroraIntensity, _AuroraScale, _AuroraSpeed, _AuroraHeight;
                float _StarDensity, _StarBrightness;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS);
                o.dir = i.positionOS;
                return o;
            }

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm(float2 p) { float v = 0, a = 0.5; for (int k = 0; k < 4; k++) { v += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; } return v; }

            float4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;

                // 하늘 그라데이션
                float up = saturate(h);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 1.0 / _HorizonSharpness));
                if (h < 0) sky = lerp(_HorizonColor.rgb * 0.6, _GroundColor.rgb, saturate(-h * 6));

                // 오로라: 머리 위 평면으로 투영한 좌표에서 커튼 모양 노이즈
                float3 aurora = 0;
                if (h > 0.02)
                {
                    float2 p = d.xz / (h + 0.12) * _AuroraScale;
                    float t = _Time.y * _AuroraSpeed;
                    // 커튼 줄기: x 방향으로 물결치는 띠를 노이즈로 휘게 함
                    float warp = Fbm(p * 0.7 + float2(t, -t * 0.6)) * 3.0;
                    float band = abs(sin(p.x * 1.6 + warp + t * 2.0));
                    float curtain = pow(1 - band, 6);   // 가는 빛의 띠
                    curtain *= Fbm(p * 2.5 + float2(-t * 1.5, t)) * 1.6;   // 띠 안의 밝기 얼룩
                    // 높이 범위
                    float heightMask = smoothstep(0.02, _AuroraHeight, h) * (1 - smoothstep(_AuroraHeight + 0.15, 0.95, h));
                    float3 col = lerp(_AuroraLow.rgb, _AuroraHigh.rgb, saturate((h - 0.05) / 0.6 + warp * 0.15));
                    aurora = col * curtain * heightMask * _AuroraIntensity;
                }

                // 별: 방향을 격자로 나눠 일부 칸에만 작은 별
                float3 stars = 0;
                if (h > 0.05)
                {
                    float2 g = float2(atan2(d.z, d.x), asin(h)) * 120;
                    float2 cell = floor(g), f = frac(g) - 0.5;
                    float r = Hash21(cell);
                    if (r < _StarDensity)
                    {
                        float2 offset = float2(Hash21(cell + 3.1), Hash21(cell + 7.7)) - 0.5;
                        float s = smoothstep(0.12, 0.0, length(f - offset * 0.6));
                        float twinkle = 0.6 + 0.4 * sin(_Time.y * (1.5 + r * 30) + r * 100);
                        stars = s * twinkle * _StarBrightness * smoothstep(0.05, 0.3, h) * (1 - saturate(length(aurora)));
                    }
                }

                return float4(sky + aurora + stars, 1);
            }
            ENDHLSL
        }
    }
}
