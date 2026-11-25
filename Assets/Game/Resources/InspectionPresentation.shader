Shader "Hidden/DarkFantasy/InspectionPresentation"
{
    Properties { _MainTex ("Source", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "../Rendering/Readable/AshenNightPalette.hlsl"

        TEXTURE2D(_MainTex);
        float4 _MainTex_TexelSize;
        float4 _BlurDirection;
        float4 _SubjectCenter;

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.uv = input.uv;
            return output;
        }
        half4 Sample(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_LinearClamp, uv); }
        half4 Blur(Varyings input) : SV_Target
        {
            float2 stepUV = abs(_MainTex_TexelSize.xy) * _BlurDirection.xy;
            float2 uv = input.uv;
            half3 color = Sample(uv).rgb * .227027;
            color += (Sample(uv + stepUV * 1.384615).rgb + Sample(uv - stepUV * 1.384615).rgb) * .316216;
            color += (Sample(uv + stepUV * 3.230769).rgb + Sample(uv - stepUV * 3.230769).rgb) * .070270;
            return half4(color, 1);
        }
        half4 FinishBackdrop(Varyings input) : SV_Target
        {
            float2 uv = input.uv;
            half3 color = Sample(uv).rgb;
            float2 edge = uv * 2 - 1;
            float vignette = smoothstep(.20, 2.0, dot(edge, edge));
            float aspect = _MainTex_TexelSize.z / _MainTex_TexelSize.w;
            float distanceFromItem = length((uv - _SubjectCenter.xy) * float2(aspect, 1));
            float surround = 1 - smoothstep(.25, .84, distanceFromItem);
            float peak = max(color.r, max(color.g, color.b));
            color *= (.25 - .17 * vignette) * lerp(.84, .54, surround) / (1 + .65 * peak);
            #ifndef UNITY_COLORSPACE_GAMMA
            // The final texture is sampled by a screen-space overlay canvas.
            color = LinearToSRGB(color);
            #endif
            return half4(color, 1);
        }
        half4 Grade(Varyings input) : SV_Target
        {
            half4 source = Sample(input.uv);
            float3 color = max(source.rgb, 0);
            #ifdef UNITY_COLORSPACE_GAMMA
            color = SRGBToLinear(color);
            #endif
            color = lerp(color, AshenNightPalette(color, 1), .70);
            float3 srgb = LinearToSRGB(color);
            uint2 pixel = (uint2)input.positionCS.xy;
            uint2 low = pixel & 1u;
            uint2 high = (pixel >> 1u) & 1u;
            uint bayer = 4u * (2u * (low.x ^ low.y) + low.y) + 2u * (high.x ^ high.y) + high.y;
            srgb = floor(saturate(srgb) * 40 + (bayer + .5) / 16) / 40;
            return half4(srgb, source.a);
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Blur
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Grade
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FinishBackdrop
            ENDHLSL
        }
    }
}
