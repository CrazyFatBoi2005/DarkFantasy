Shader "DarkFantasy/Ash Particle"
{
    Properties { _Flash ("Flash", Float) = 0  _FlashTint ("Flash Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Flash;
            half4 _FlashTint;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2 - 1;
                if (_Flash > .5)
                {
                    return half4(_FlashTint.rgb, _FlashTint.a);
                }
                float grainA = 1 - smoothstep(.15, .32, length((p - float2(-.35,-.15)) * float2(1,1.4)));
                float grainB = 1 - smoothstep(.11, .26, length((p - float2(.35,.23)) * float2(1,1.35)));
                float grainC = 1 - smoothstep(.07, .18, length(p - float2(.30,-.35)));
                float coverage = max(max(grainA, grainB), grainC);
                float isDust = 1 - smoothstep(.23, .34, input.color.a);
                float opacity = lerp(.88, .47, isDust) * saturate(input.color.a / lerp(.68, .25, isDust));
                return half4(input.color.rgb * .83, opacity * coverage);
            }
            ENDHLSL
        }
    }
}
