Shader "DarkFantasy/Hints/World Threads"
{
    Properties
    {
        _LineColor("Dark thread", Color) = (0.025, 0.075, 0.13, 0.96)
        _GlowColor("Blue backlight", Color) = (0.25, 0.54, 0.76, 0.85)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8" "RenderType"="Transparent" }
        Blend One OneMinusSrcAlpha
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
                float4 _LineColor, _GlowColor;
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
                float across = abs(input.uv.y * 2 - 1);
                float core = 1 - smoothstep(0.06, 0.23, across);
                float glow = 1 - smoothstep(0.06, 1, across);
                float phase = dot(input.positionWS, float3(4, 5, 3)) - _Time.y * 2.6;
                float glint = pow(saturate(sin(phase)), 10) * 0.2;
                float light = glow * glow * (_GlowColor.a + glint);
                float thread = _LineColor.a * core;
                float3 color = lerp(_GlowColor.rgb * light, _LineColor.rgb, thread);
                float alpha = light * (1 - thread) + thread;
                return half4(color * input.color.a, alpha * input.color.a);
            }
            ENDHLSL
        }
    }
}
