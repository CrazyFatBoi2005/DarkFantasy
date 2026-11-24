Shader "DarkFantasy/Hints/World Backlight"
{
    Properties
    {
        _GlowColor("Air glow", Color) = (0.12, 0.45, 0.92, 0.68)
        _Opacity("Hint opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+7" "RenderType"="Transparent" }
        Blend One One
        ColorMask RGB
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Soft edges on all sides keep each strip from reading as a panel.
                float along = 1 - smoothstep(0.53, 1, abs(input.uv.x * 2 - 1));
                float height = input.uv.y * 2 - 1;
                float air = exp2(-9 * height * height) * (1 - smoothstep(0.55, 1, abs(height)));
                float phase = input.uv.x * 9 - _Time.y * 0.8;
                float variance = 0.68 + 0.19 * sin(phase) + 0.13 * sin(phase * 1.73 + 2);
                return half4(_GlowColor.rgb * (_GlowColor.a * along * air * variance * _Opacity), 0);
            }
            ENDHLSL
        }
    }
}
