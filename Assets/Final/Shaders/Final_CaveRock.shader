// 기말 셰이더 ② 동굴 바위 / 벽 / 바닥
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

        [Header(Maps)]
        _BaseMap ("Base Map", 2D) = "white" {}
        _MapBrightness ("Base Map Brightness", Range(1, 16)) = 1
        [Normal] _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        _OcclusionMap ("Occlusion Map", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 1
        [Toggle] _WorldUV ("World UV (UV 없는 벽용)", Float) = 0
        _WorldScale ("World UV Scale", Range(0.02, 1)) = 0.2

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

        [Header(Rim Light)]
        [HDR] _RimColor ("Rim Color", Color) = (0.35, 0.25, 0.7, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _VariationColor;
            float  _NoiseScale, _StrataScale, _StrataStrength;
            float4 _BaseMap_ST; float _MapBrightness, _NormalStrength, _OcclusionStrength, _WorldUV, _WorldScale;
            float  _Wrap; float4 _AmbientTop, _AmbientBottom; float _SpecStrength, _Shininess;
            float4 _GlowPosition, _GlowColor; float _GlowRange;
            float4 _RimColor; float _RimPower;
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

            TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);    SAMPLER(sampler_NormalMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS  = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            float3 MapNormal(float2 uv, float3 N, float4 T)
            {
                float3 n = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv), _NormalStrength);
                float3 t = T.xyz - N * dot(N, T.xyz);
                t = dot(t, t) > 1e-8 ? normalize(t) : normalize(cross(N, float3(0.1, 1, 0.2)));
                float3 b = cross(N, t) * T.w;
                return normalize(n.x * t + n.y * b + n.z * N);
            }

            // 법선이 가장 많이 향한 축의 평면으로 월드 좌표를 투영
            void WorldProject(float3 P, float3 N, out float2 uv, out float4 T)
            {
                float3 a = abs(N);
                if (a.y >= a.x && a.y >= a.z) { uv = P.xz; T = float4(1, 0, 0, 1); }
                else if (a.x >= a.z)          { uv = P.zy; T = float4(0, 0, 1, 1); }
                else                          { uv = P.xy; T = float4(1, 0, 0, 1); }
                uv *= _WorldScale;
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

            // 빛 하나에 대한 바위의 반응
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
                float3 Ng = normalize(input.normalWS);
                float2 uv = input.uv;
                float4 T = input.tangentWS;
                if (_WorldUV > 0.5 || any(isnan(T)) || dot(T.xyz, T.xyz) < 1e-6) WorldProject(P, Ng, uv, T);   // 탄젠트가 없거나 깨진 메시도 월드 투영
                float3 N = MapNormal(uv, Ng, T);
                float3 V = normalize(GetCameraPositionWS() - P);

                // 바위 색: 노이즈 두 겹 + 높이에 따른 지층 줄무늬
                float n = ValueNoise(P * _NoiseScale) * 0.65 + ValueNoise(P * _NoiseScale * 3.1) * 0.35;
                float strata = 0.5 + 0.5 * sin(P.y * _StrataScale + n * 4);
                float3 albedo = lerp(_VariationColor.rgb, _BaseColor.rgb, n);
                albedo *= 1 - _StrataStrength * strata;
                albedo *= saturate(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _MapBrightness);
                float ao = lerp(1, SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv).r, _OcclusionStrength);

                // 반구 주변광 (틈새는 AO만큼 어둡게)
                float3 color = albedo * lerp(_AmbientBottom.rgb, _AmbientTop.rgb, N.y * 0.5 + 0.5) * ao;

                // 주광
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(P));
                color += ShadeLight(mainLight.direction, mainLight.color * mainLight.distanceAttenuation * mainLight.shadowAttenuation, N, V, albedo);

                // 동굴 점광들 (Forward+ 클러스터 루프)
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

                // 수정 반사광: 셰이더 안에서 직접 계산하는 점광
                float3 toGlow = _GlowPosition.xyz - P;
                float dist = length(toGlow);
                float atten = saturate(1 - dist / _GlowRange);
                atten *= atten;
                color += ShadeLight(toGlow / max(dist, 1e-4), _GlowColor.rgb * atten, N, V, albedo);

                // 테두리 빛(림 라이트): 화면에서 비스듬히 보이는 가장자리일수록 밝게
                float rim = pow(1 - saturate(dot(N, V)), _RimPower);
                color += _RimColor.rgb * rim;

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
