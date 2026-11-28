Shader "DarkFantasy/Castle Portal Destination"
{
    Properties { _BaseMap("Destination snapshot",2D)="black"{} _BaseColor("Subdued destination",Color)=(.72,.8,.95,.35) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; float4 _BaseColor;
            CBUFFER_END
            struct A { float4 positionOS:POSITION;float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0; };
            V Vert(A a) { V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;return o; }
            half4 Frag(V i):SV_Target
            {
                float edge=saturate((.52-length((i.uv-.5)*float2(1,1.05)))*4);
                half3 image=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*_BaseMap_ST.xy+_BaseMap_ST.zw).rgb;
                return half4(image*_BaseColor.rgb,_BaseColor.a*edge);
            }
            ENDHLSL
        }
    }
}
