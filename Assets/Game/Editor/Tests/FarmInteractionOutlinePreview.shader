Shader "Hidden/DarkFantasy/Editor Interaction Outline Preview"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        TEXTURE2D(_DFInteractionPreviewMask);
        float4 _PreviewSize;
        float _PreviewMode;

        struct MaskVaryings
        {
            float4 position : SV_POSITION;
            float depth : TEXCOORD0;
        };

        MaskVaryings MaskVertex(float3 position : POSITION)
        {
            MaskVaryings output;
            float3 world = TransformObjectToWorld(position);
            output.position = TransformWorldToHClip(world);
            output.depth = -TransformWorldToView(world).z;
            return output;
        }

        half2 MaskFragment(MaskVaryings input) : SV_Target
        {
            return half2(1, input.depth);
        }

        float4 FullscreenVertex(uint vertex : SV_VertexID) : SV_POSITION
        {
            return GetFullScreenTriangleVertexPosition(vertex);
        }

        half2 At(int2 pixel)
        {
            pixel = clamp(pixel, 0, int2(_PreviewSize.xy) - 1);
            return LOAD_TEXTURE2D(_DFInteractionPreviewMask, pixel).rg;
        }

        bool NeighborVisible(int2 pixel, int radius, float sceneDepth)
        {
            for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                if (x * x + y * y > radius * radius + 1) continue;
                float2 sample = At(pixel + int2(x, y));
                if (sample.x > .5 && sample.y <= sceneDepth + .018) return true;
            }
            return false;
        }

        half FilteredCoverage(int2 pixel)
        {
            half weight = 0;
            for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
                weight += At(pixel + int2(x, y)).x * (3 - abs(x)) * (3 - abs(y));
            return step(.52, weight / 81);
        }

        half4 OutlineFragment(float4 position : SV_POSITION) : SV_Target
        {
            int2 pixel = int2(position.xy);
            half center = At(pixel).x;
            half3 bone = half3(.88, .80, .64);
            float depth = LinearEyeDepth(LoadSceneDepth(uint2(pixel)), _ZBufferParams);

            if (_PreviewMode == 2)
            {
                if (center < .5) return 0;
                half nearEdge = 1;
                half widerEdge = 1;
                for (int axis = 0; axis < 2; axis++)
                {
                    int2 direction = axis == 0 ? int2(1, 0) : int2(0, 1);
                    nearEdge = min(nearEdge, min(At(pixel - direction).x, At(pixel + direction).x));
                    widerEdge = min(widerEdge, min(At(pixel - direction * 2).x, At(pixel + direction * 2).x));
                }
                return half4(bone, (1 - nearEdge) * .49 + nearEdge * (1 - widerEdge) * .19);
            }

            if (_PreviewMode == 5)
            {
                half inside = FilteredCoverage(pixel);
                half nearby = max(max(FilteredCoverage(pixel + int2(1, 0)), FilteredCoverage(pixel - int2(1, 0))),
                                  max(FilteredCoverage(pixel + int2(0, 1)), FilteredCoverage(pixel - int2(0, 1))));
                return half4(bone, (1 - inside) * nearby * (NeighborVisible(pixel, 2, depth) ? .93 : 0.0));
            }

            if (center > .5) return 0;
            if (NeighborVisible(pixel, 1, depth)) return half4(bone, .93);
            if (_PreviewMode == 4 && NeighborVisible(pixel, 3, depth))
                return half4(.005, .006, .009, .94);
            return 0;
        }

        half4 FillFragment(float4 position : SV_POSITION) : SV_Target
        {
            half coverage = At(int2(position.xy)).x;
            return half4(half3(.20, .18, .14) * coverage, 0);
        }
        ENDHLSL

        Pass
        {
            Name "Visible target mask"
            ZTest LEqual
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MaskVertex
            #pragma fragment MaskFragment
            ENDHLSL
        }
        Pass
        {
            Name "Outline"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FullscreenVertex
            #pragma fragment OutlineFragment
            ENDHLSL
        }
        Pass
        {
            Name "Surface tint"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend DstColor One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FullscreenVertex
            #pragma fragment FillFragment
            ENDHLSL
        }
    }
}
