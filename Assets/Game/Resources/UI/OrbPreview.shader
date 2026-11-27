Shader "DarkFantasy/UI/OrbPreview"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; half4 color:COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);o.color=v.color;return o;
            }
            half4 Frag(Varyings v):SV_Target
            {
                // The approved browser preview uses this two-sided face light and six-byte colour steps.
                float light=.71+.49*abs(dot(normalize(v.normalWS),float3(-.46,.75,-.48)));
                float3 srgb=floor(saturate(v.color.rgb*light)*255/6+.5)*6/255;
                return half4(SRGBToLinear(srgb),1);
            }
            ENDHLSL
        }
    }
}
