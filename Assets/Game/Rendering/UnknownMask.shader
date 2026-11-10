Shader "Hidden/DarkFantasy/UnknownMask"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "UnknownMask"
            // Depth comes from the scene, so anything behind a wall stays out of the mask.
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // The concealment pass quantises '?' cells in object space so the marks stay glued to the
                // surface instead of sliding across it, so the mask carries the position itself.
                // Scaled to world units: a raw object-space position would stretch the lattice on
                // non-uniformly scaled props (the monolith is 2x8x2) while still riding the object.
                float3 objectScale = float3(
                    length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20)),
                    length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21)),
                    length(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22)));
                output.positionOS = input.positionOS.xyz * objectScale;
                output.normalOS = input.normalOS;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // The triplanar decision belongs here, where the real vertex normal is available.
                // Deriving it in the fullscreen pass from ddx/ddy of a point-sampled position was noisy
                // enough to flip the axis inside a single cell, which broke the checkerboard.
                float3 position = input.positionOS;
                float3 normal = normalize(input.normalOS);
                float3 absNormal = abs(normal);

                float2 surfaceUV;
                // The horizontal axis follows the normal's sign so the glyph reads left-to-right
                // from whichever side the face is seen. Getting the sign backwards mirrors every
                // '?' on half the faces.
                if (absNormal.x >= absNormal.y && absNormal.x >= absNormal.z)
                {
                    surfaceUV = float2(position.z * sign(normal.x), position.y);
                }
                else if (absNormal.y >= absNormal.z)
                {
                    // Horizontal faces: the sign belongs on the axis that runs across the viewer,
                    // not along it. Putting it on Z mirrored every mark on floors and slabs.
                    surfaceUV = float2(position.x * sign(normal.y), position.z);
                }
                else
                {
                    surfaceUV = float2(position.x * -sign(normal.z), position.y);
                }

                return float4(surfaceUV, 0.0, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
