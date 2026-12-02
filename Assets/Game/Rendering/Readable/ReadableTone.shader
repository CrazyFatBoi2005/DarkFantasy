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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "AshenNightPalette.hlsl"
            #include "FranksConveyorPalette.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Exposure, _Saturation, _HighlightStart, _HighlightCeiling;
            CBUFFER_END
            float _DFWorldPixelGrain, _DFWallStudyPalette, _DFWarmLightPreservation;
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
                if (ConveyorUsesConceptInk())
                    return half4(ConveyorConceptPalette(color, input.texcoord, (uint2)input.positionCS.xy), source.a);
                if (_DFConveyorPaletteMode > 0)
                    return half4(FranksConveyorPalette(color, input.texcoord, (uint2)input.positionCS.xy, (int)_DFConveyorPaletteMode), source.a);
                if (_DFWallStudyPalette > 0) color=lerp(color,AshenNightPalette(color,_DFWarmLightPreservation),_DFWallStudyPalette);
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
