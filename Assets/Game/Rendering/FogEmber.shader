Shader "DarkFantasy/Fog Ember"
{
    Properties
    {
        [MainTexture] _BaseMap("Particle shape",2D)="white"{}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;half4 _BaseColor;
            CBUFFER_END
            float4 _DFWorldFogParams;float _DFWorldFogActive;
            struct Attributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float3 positionWS:TEXCOORD1;half4 color:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
            Varyings Vert(Attributes input)
            {
                Varyings o=(Varyings)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS=TransformObjectToWorld(input.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);
                o.uv=TRANSFORM_TEX(input.uv,_BaseMap);o.color=input.color*_BaseColor;return o;
            }
            half4 Frag(Varyings input):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv)*input.color;
                float fog=smoothstep(_DFWorldFogParams.y,max(_DFWorldFogParams.y+.01,_DFWorldFogParams.z),distance(input.positionWS,_WorldSpaceCameraPos));
                // Additive emission attenuates; adding fog color would brighten every billboard.
                c.rgb*=1-fog*_DFWorldFogParams.x*_DFWorldFogActive;return c;
            }
            ENDHLSL
        }
    }
}
