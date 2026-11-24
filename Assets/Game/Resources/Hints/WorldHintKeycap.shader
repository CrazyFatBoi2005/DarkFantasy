Shader "DarkFantasy/Hints/World Keycap"
{
    Properties { _Opacity("Hint opacity", Range(0, 1)) = 1 }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+9" "RenderType"="Transparent" }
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
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 size : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float aspect : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.aspect = input.size.x;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 size = float2(input.aspect, 1);
                const float radius = .14;
                float2 corner = abs((input.uv - .5) * size) - (size * .5 - .035 - radius);
                float shape = length(max(corner, 0)) + min(max(corner.x, corner.y), 0) - radius;
                float aa = max(.008, fwidth(shape) * .5);
                float alpha = (1 - smoothstep(-aa, aa, shape)) * _Opacity;
                float edge = smoothstep(-.083 - aa, -.083 + aa, shape);
                float bevel = smoothstep(.15, .9, input.uv.y);
                float3 face = lerp(float3(.018, .031, .056), float3(.035, .064, .101), bevel);
                float3 rim = lerp(float3(.20, .34, .49), float3(.36, .56, .70), bevel);
                return half4(lerp(face, rim, edge) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
