Shader "S26/WaterFloor"
{
    Properties
    {
        _WaterTexture ("Water Texture", 2D) = "white" {}
        _WaterColor ("Water Color", Color) = (0.25, 1, 0.5, 1)
        _BaseColor ("Base Color", Color) = (0.02, 0.06, 0.05, 1)
        _Tiling ("Tiling", Float) = 0.35
        _FlowDirection ("Flow Direction", Vector) = (0, 0.1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_WaterTexture); SAMPLER(sampler_WaterTexture);
            CBUFFER_START(UnityPerMaterial)
                float4 _WaterTexture_ST;
                float4 _WaterColor;
                float4 _BaseColor;
                float _Tiling;
                float4 _FlowDirection;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // S24 흐르는 물: 위치 → UV, Time × FlowDirection → Offset
                float2 uv = i.positionWS.xz * _Tiling;
                float2 offset = _Time.y * _FlowDirection.xy;
                half a = SAMPLE_TEXTURE2D(_WaterTexture, sampler_WaterTexture, uv + offset).r;
                half b = SAMPLE_TEXTURE2D(_WaterTexture, sampler_WaterTexture, uv * 1.3 - offset * 0.7).r;
                half water = a * b * 1.6;
                return half4(_BaseColor.rgb + water * _WaterColor.rgb, 1);
            }
            ENDHLSL
        }
    }
}
