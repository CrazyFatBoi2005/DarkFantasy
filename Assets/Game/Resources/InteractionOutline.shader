Shader "Hidden/DarkFantasy/Interaction Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        TEXTURE2D(_DFInteractionOutlineMask);
        float4 _OutlineSize;
        float4 _OutlineOptions; // style, look, focus age
        float4 _OutlineHeight;  // minimum world Y and inverse target height

        struct MaskVaryings
        {
            float4 position : SV_POSITION;
            float2 depthHeight : TEXCOORD0;
        };

        MaskVaryings MaskVertex(float3 position : POSITION)
        {
            MaskVaryings output;
            float3 world = TransformObjectToWorld(position);
            output.position = TransformWorldToHClip(world);
            output.depthHeight = float2(-TransformWorldToView(world).z, world.y);
            return output;
        }

        half4 MaskFragment(MaskVaryings input) : SV_Target
        {
            return half4(1, input.depthHeight, 0);
        }

        float4 FullscreenVertex(uint vertex : SV_VertexID) : SV_POSITION
        {
            return GetFullScreenTriangleVertexPosition(vertex);
        }

        half3 At(int2 pixel)
        {
            pixel = clamp(pixel, 0, int2(_OutlineSize.xy) - 1);
            return LOAD_TEXTURE2D(_DFInteractionOutlineMask, pixel).rgb;
        }

        bool VisibleNeighbor(int2 pixel, int radius, float sceneDepth, out half worldY)
        {
            worldY = 0;
            for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                if (x * x + y * y > radius * radius + 1) continue;
                half3 sample = At(pixel + int2(x, y));
                if (sample.x > .5 && sample.y <= sceneDepth + .018)
                {
                    worldY = sample.z;
                    return true;
                }
            }
            return false;
        }

        half3 Tint(float look)
        {
            if (look == 1) return half3(1, .46, .14);
            if (look == 2) return half3(.28, .62, .95);
            if (look == 3) return half3(.74, .84, .96);
            return half3(.88, .80, .64);
        }

        half InnerEdge(int2 pixel)
        {
            half inner = 1;
            half wider = 1;
            for (int axis = 0; axis < 2; axis++)
            {
                int2 direction = axis == 0 ? int2(1, 0) : int2(0, 1);
                inner = min(inner, min(At(pixel - direction).x, At(pixel + direction).x));
                wider = min(wider, min(At(pixel - direction * 2).x, At(pixel + direction * 2).x));
            }
            return (1 - inner) * .49 + inner * (1 - wider) * .19;
        }

        half4 OutlineFragment(float4 position : SV_POSITION) : SV_Target
        {
            int2 pixel = int2(position.xy);
            half3 center = At(pixel);
            float style = _OutlineOptions.x;
            float look = _OutlineOptions.y;
            float age = _OutlineOptions.z;
            half3 tint = Tint(look);
            half alpha = 0;
            half height = center.z;

            if (center.x > .5)
            {
                if (style == 0) alpha = InnerEdge(pixel);
                if (look == 1) alpha = max(alpha * 1.28, .105);
            }
            else if (style == 1)
            {
                float depth = LinearEyeDepth(LoadSceneDepth(uint2(pixel)), _ZBufferParams);
                if (VisibleNeighbor(pixel, 1, depth, height)) alpha = .93;
                else if (VisibleNeighbor(pixel, 3, depth, height)) return half4(.005, .006, .009, .94);
            }

            if (look == 2)
            {
                float relativeHeight = saturate((height - _OutlineHeight.x) * _OutlineHeight.y);
                float progress = saturate(age / .62);
                float band = (1 - smoothstep(.04, .24, abs(relativeHeight - progress))) * (1 - smoothstep(.75, 1, progress));
                alpha *= 1.16 + band * .65;
                tint = lerp(tint, half3(.74, .92, 1), band * .52);
            }
            if (look == 3) alpha *= 1.2 + .64 * (1 - smoothstep(.05, .45, age));

            return half4(tint, saturate(alpha));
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
            Name "Interaction contour"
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
    }
}
