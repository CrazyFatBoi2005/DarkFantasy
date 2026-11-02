Shader "Hidden/DarkFantasy/PortraitCapture"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CompareFunction)] _DepthTest ("Depth test", Float) = 4
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite On
            ZTest [_DepthTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4x4 _PortraitVP;
                float4x4 _PortraitObject;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float2 uv:TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = mul(_PortraitVP, mul(_PortraitObject, input.positionOS));
                output.normalWS = normalize(mul((float3x3)_PortraitObject, input.normalOS));
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(albedo.a - 0.15);
                float key = saturate(dot(normalize(input.normalWS), normalize(float3(-0.6,0.7,-1))));
                float rim = pow(1 - abs(normalize(input.normalWS).z), 2) * 0.15;
                return half4(albedo.rgb * (0.65 + key * 1.6) + rim, 1);
            }
            ENDHLSL
        }
    }
}
