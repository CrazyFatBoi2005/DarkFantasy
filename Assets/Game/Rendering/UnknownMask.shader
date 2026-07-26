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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // The ASCII pass quantises '?' cells in object space so the marks stay glued to the
                // surface instead of sliding across it, so the mask carries the position itself.
                // Scaled to world units: a raw object-space position would stretch the lattice on
                // non-uniformly scaled props (the monolith is 2x8x2) while still riding the object.
                float3 objectScale = float3(
                    length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20)),
                    length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21)),
                    length(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22)));
                output.positionOS = input.positionOS.xyz * objectScale;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(input.positionOS, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
