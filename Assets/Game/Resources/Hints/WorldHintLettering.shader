Shader "DarkFantasy/Hints/World Lettering"
{
    Properties
    {
        _MainTex("Font atlas", 2D) = "white" {}
        _FaceColor("Dark fill", Color) = (0.015, 0.031, 0.056, 0.98)
        _OutlineColor("Blue thread", Color) = (0.35, 0.61, 0.79, 0.94)
        _GlowColor("Backlight", Color) = (0.14, 0.47, 0.83, 0.78)
        _OutlineWidth("Contour thickness", Range(0.02, 0.2)) = 0.085
        _GlowOuter("Backlight reach", Range(0.1, 0.45)) = 0.36
        _OutlineSoftness("TMP outline softness", Float) = 0
        _GlowOffset("TMP glow offset", Float) = 0
        _GlowInner("TMP glow inner", Float) = 0
        _GlowPower("TMP glow power", Float) = 1
        _FaceDilate("TMP face dilate", Float) = 0
        _GradientScale("TMP gradient scale", Float) = 13
        _TextureWidth("TMP atlas width", Float) = 1024
        _TextureHeight("TMP atlas height", Float) = 1024
        _WeightNormal("TMP normal weight", Float) = 0
        _WeightBold("TMP bold weight", Float) = 0.5
        _ScaleRatioA("TMP scale ratio A", Float) = 1
        _ScaleRatioB("TMP scale ratio B", Float) = 1
        _ScaleRatioC("TMP scale ratio C", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ GLOW_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _FaceColor, _OutlineColor, _GlowColor;
                float _OutlineWidth, _GlowOuter;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distance = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a - 0.5;
                float footprint = fwidth(distance);
                float antialias = clamp(footprint * 0.50, 0.004, 0.15);
                // When a stroke is close to one render pixel, two separate outlines obscure the letter.
                // Ease toward one clean blue silhouette while leaving the close face dark.
                float small = smoothstep(0.10, 0.30, footprint);
                float width = max(_OutlineWidth, antialias * 0.55);
                float face = smoothstep(-antialias, antialias, distance + small * 0.04) * _FaceColor.a;
                float contour = (1 - smoothstep(width - antialias, width + antialias, abs(distance))) * _OutlineColor.a * (1 - small * 0.65);
                float glow = 1 - smoothstep(0, _GlowOuter, max(0, -distance));
                glow *= glow * _GlowColor.a * (1 - small * 0.55);
                float phase = dot(input.positionWS, float3(7, 11, 5)) - _Time.y * 1.6;
                float gate = smoothstep(0.36, 0.88, sin(input.positionWS.x * 18 - input.positionWS.y * 7 + 1));
                float spark = pow(saturate(sin(phase)), 14) * gate;
                // The existing rich-text key tint also flags the few glyphs that should catch more light.
                float key = smoothstep(0.10, 0.19, input.color.r - input.color.g);
                float contrast = lerp(0.60, 1.0, saturate(input.color.r));
                float3 light = lerp(_OutlineColor.rgb * contrast, float3(0.57, 0.90, 1), 0.26 * key);
                float3 edgeLight = light + float3(0.45, 0.72, 0.94) * spark * 0.66;

                float3 color = _GlowColor.rgb * glow;
                float3 bodyColor = lerp(_FaceColor.rgb, light * 0.90, small);
                color = lerp(color, bodyColor, face);
                color = lerp(color, edgeLight, contour);
                float alpha = 1 - (1 - glow) * (1 - face) * (1 - contour);
                return half4(color * input.color.a, alpha * input.color.a);
            }
            ENDHLSL
        }
    }
}
