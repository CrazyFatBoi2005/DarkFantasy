Shader "Hidden/DarkFantasy/ReadableTone"
{
    Properties
    {
        _Exposure("Exposure multiplier", Range(0.25,2)) = 1
        _Saturation("Saturation", Range(0,1.2)) = 0.9
        _HighlightStart("Highlight shoulder start", Range(0.1,0.95)) = 0.28
        _HighlightCeiling("Highlight ceiling (linear)", Range(0.3,1)) = 0.78
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Exposure, _Saturation, _HighlightStart, _HighlightCeiling;
            CBUFFER_END
            float _DFWorldPixelGrain, _DFWallStudyPalette, _DFWarmLightPreservation;
            float3 WallPalette(float3 linearColor)
            {
                float3 c=LinearToSRGB(linearColor);
                float l=dot(c,float3(.2126,.7152,.0722));
                const float3 stops[8] = {
                    float3(5,6,9),float3(18,21,29),float3(44,45,53),float3(66,67,72),
                    float3(89,91,89),float3(133,134,126),float3(189,186,169),float3(241,230,204)};
                const float knots[8]={0,.045,.166,.256,.315,.50,.73,1};
                // Preserve the nonzero shadow endpoint of the approved Ashen Night palette.
                float3 ramp=stops[0];
                [unroll] for(int k=0;k<7;k++){
                    float t=saturate((l-knots[k])/(knots[k+1]-knots[k]));
                    // Keep the palette hues but retain gradients in a light pool.
                    ramp+=(stops[k+1]-stops[k])*lerp(t,smoothstep(.18,.82,t),.40);
                }
                // Carry part of the lantern hue through the posterised stone response.
                float warm=smoothstep(.015,.12,c.r-c.b)*smoothstep(.005,.06,c.g-c.b);
                float chroma=lerp(.50,.95,saturate(_DFWarmLightPreservation)*warm);
                return SRGBToLinear(saturate(ramp/255.0+chroma*(c-l)));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
                float3 color = max(source.rgb * _Exposure, 0);
                float luminance = dot(color, float3(.2126,.7152,.0722));
                color = lerp(luminance.xxx, color, _Saturation);
                // Continuous highlight compression: no frame-dependent exposure or quantisation.
                float peak = max(color.r, max(color.g, color.b));
                float start = clamp(_HighlightStart, .1, .95);
                float excess = max(0, peak - start);
                float headroom = max(.01, _HighlightCeiling - start);
                float mapped = start + excess / (1 + excess / headroom);
                if (peak > start) color *= mapped / max(peak, .0001);
                if (_DFWallStudyPalette > 0) color=lerp(color,WallPalette(color),_DFWallStudyPalette);
                if (_DFWorldPixelGrain > 0)
                {
                    uint2 p = (uint2)input.positionCS.xy;
                    uint h = p.x * 1664525u + p.y * 1013904223u;
                    h ^= h >> 16; h *= 2246822519u; h ^= h >> 13;
                    float noise = ((h & 65535u) / 65535.0 * 2 - 1) * (_DFWorldPixelGrain / 255.);
                    float3 srgb = LinearToSRGB(color);
                    color = SRGBToLinear(max(0, srgb + noise * smoothstep(0,.04,max(srgb.r,max(srgb.g,srgb.b)))));
                }
                return half4(color, source.a);
            }
            ENDHLSL
        }
    }
}
