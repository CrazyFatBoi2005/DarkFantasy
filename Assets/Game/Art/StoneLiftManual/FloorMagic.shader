Shader "DarkFantasy/Farm/Lift Floor Magic"
{
    Properties
    {
        _MagicPower ("Travel charge", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _MagicPower;
            CBUFFER_END
            struct Input { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Output Vert(Input i)
            {
                float t = _Time.y;
                i.positionOS.y *= lerp(0.46, 1.0, _MagicPower);
                i.positionOS.xz += i.positionOS.xz * (sin(i.uv.x * 38.0 - t * 1.7 + i.uv.y * 5.0) * i.uv.y * 0.045);
                Output o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float a = i.uv.x * TWO_PI, h = i.uv.y, t = _Time.y;
                float roll = sin(a * 3.0 + t * 0.9 - h * 6.0);
                float streak = sin(a * 9.0 - t * 1.4 + h * 8.0 + roll);
                float eddies = sin(a * 17.0 + t * 0.45 - h * 13.0 + streak);
                float density = smoothstep(0.38, 0.91, 0.5 + 0.28 * roll + 0.19 * streak + 0.12 * eddies);
                float fade = smoothstep(0.0, 0.07, h) * (1.0 - smoothstep(0.14, 1.0, h));
                float core = 1.0 - smoothstep(0.06, 0.62, h);
                half3 color = lerp(half3(0.09, 0.19, 0.32), half3(0.23, 0.47, 0.72), core);
                return half4(MixFog(color * lerp(1.0, 1.42, _MagicPower), i.fog),
                    density * fade * lerp(0.31, 0.65, _MagicPower));
            }
            ENDHLSL
        }
    }
}
