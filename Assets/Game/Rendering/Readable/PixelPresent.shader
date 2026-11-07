Shader "Hidden/DarkFantasy/PixelPresent"
{
    Properties { [PerRendererData] _MainTex ("World", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            float4 _MainTex_TexelSize;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(float4 p:POSITION, float2 uv:TEXCOORD0)
            {
                V v; v.pos=TransformObjectToHClip(p.xyz); v.uv=uv; return v;
            }
            half4 Frag(V v):SV_Target
            {
                float2 texel=v.uv*_MainTex_TexelSize.zw;
                float2 footprint=max(fwidth(texel),.00001);
                // Only mix neighbours if a display pixel actually crosses their boundary.
                float2 samplePos=floor(texel-.5)+.5;
                float2 phase=frac(texel-.5);
                float2 offset=saturate((phase-.5)/footprint+.5);
                return half4(SAMPLE_TEXTURE2D(_MainTex,sampler_LinearClamp,(samplePos+offset)/_MainTex_TexelSize.zw).rgb,1);
            }
            ENDHLSL
        }
    }
}
