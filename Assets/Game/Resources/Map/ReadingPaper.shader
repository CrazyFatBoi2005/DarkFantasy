Shader "DarkFantasy/Map/ReadingPaper"
{
    Properties
    {
        _Plan ("Plan", 2D) = "black" {}
        _Fog ("Unexplored mask", 2D) = "white" {}
        _Paper ("Paper", Color) = (.74,.73,.66,1)
        _Ink ("Charcoal", Color) = (.14,.12,.10,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_Plan); SAMPLER(sampler_Plan);
            TEXTURE2D(_Fog); SAMPLER(sampler_Fog);
            CBUFFER_START(UnityPerMaterial)
                float4 _Paper, _Ink;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output; output.positionCS=TransformObjectToHClip(input.positionOS.xyz); output.uv=input.uv; return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv=input.uv;
                float grain=frac(sin(dot(floor(uv*600),float2(12.9898,78.233)))*43758.5453);
                float edge=min(min(uv.x,1-uv.x),min(uv.y,1-uv.y));
                clip(edge-(grain*.002));
                float known=1-SAMPLE_TEXTURE2D(_Fog,sampler_Fog,uv).a;
                float plan=SAMPLE_TEXTURE2D(_Plan,sampler_Plan,uv).r;
                #ifndef UNITY_COLORSPACE_GAMMA
                plan=LinearToSRGB(float3(plan,plan,plan)).r;
                #endif
                float ink=smoothstep(.35,.7,plan)*known*(.72+.28*grain);
                float crease=1-smoothstep(.001,.007,min(abs(uv.x-.5),abs(uv.y-.5)));
                float3 paper=_Paper.rgb*(.92+.08*grain)*(1-.10*crease)*(1-.12*exp(-edge*80));
                return half4(lerp(paper,_Ink.rgb,ink),1);
            }
            ENDHLSL
        }
    }
}
