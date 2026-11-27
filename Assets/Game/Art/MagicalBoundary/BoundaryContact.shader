Shader "DarkFantasy/Magical Boundary Contact"
{
    Properties
    {
        _Tint("Contact tint", Color) = (0.26, 0.38, 0.49, 1)
        _Radius("Contact radius (m)", Float) = 0.48
        _Opacity("Peak opacity", Range(0, 1)) = 0.105
        [PerRendererData] _Contact("Contact position and strength", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _Contact;
            float _Radius;
            half _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = distance(input.positionWS, _Contact.xyz) / max(.01, _Radius);
                half edge = 1.0h - smoothstep(.02, 1.0, radius);
                float3 surface = input.positionWS;
                float warp = sin(surface.x * 4.4 + surface.z * 5.8 - _Time.y * 1.6);
                half ripple = .5h + .5h * sin(radius * 17.0 - _Time.y * 4.0 + warp * .65);
                half alpha = edge * lerp(.13h, 1.0h, ripple * ripple) * _Opacity * _Contact.w;
                return half4(MixFog(_Tint.rgb, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
