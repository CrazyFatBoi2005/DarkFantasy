Shader "Hidden/DarkFantasy/RavenAura"
{
    Properties { _CrackMap("Crack mask", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        struct MeshInput { float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct MeshOutput { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; };
        TEXTURE2D_X(_RavenAuraScene);
        TEXTURE2D_X(_RavenAuraMask);
        TEXTURE2D(_CrackMap);
        SAMPLER(sampler_CrackMap);
        float4 _EyeStart, _EyeSide, _EyeForward, _Thread; // width, seed, black strand, stepped time

        MeshOutput Vert(MeshInput v)
        {
            MeshOutput o;
            o.world = TransformObjectToWorld(v.position);
            o.position = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.uv = v.uv;
            return o;
        }

        float Noise(float n) { return frac(sin(n * 78.233) * 43758.5453) - .5; }
        float3 ThreadPoint(float t)
        {
            float jitter = Noise(t * 19 + _Thread.y + _Thread.w * 2);
            return _EyeStart.xyz + _EyeSide.xyz * (.078 * sin(2.8 * t) + jitter * .043 * t)
                - _EyeForward.xyz * (.15 * t) - float3(0, .15 * t * t + jitter * .024 * t, 0);
        }
        MeshOutput ThreadVert(MeshInput v)
        {
            MeshOutput o = (MeshOutput)0;
            float t = v.uv.x;
            float3 knot = ThreadPoint(t);
            float3 tangent = ThreadPoint(t + .142857) - ThreadPoint(t - .142857);
            float3 crossView = cross(GetCameraPositionWS() - knot, tangent);
            o.world = knot + crossView * rsqrt(max(dot(crossView, crossView), 1e-8)) * ((v.uv.y - .5) * _Thread.x);
            o.position = TransformWorldToHClip(o.world);
            o.uv = v.uv;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Lit bird mask"
            ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(MeshOutput i) : SV_Target { return 1; }
            ENDHLSL
        }

        Pass
        {
            Name "Cracked inversion shell"
            ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float _EnvelopeOpacity;
            half4 Frag(MeshOutput i) : SV_Target
            {
                uint2 pixel = uint2(i.position.xy);
                float3 scene = LOAD_TEXTURE2D_X(_RavenAuraScene, pixel).rgb;
                float bird = LOAD_TEXTURE2D_X(_RavenAuraMask, pixel).r;
                // Invert displayed sRGB, preserving the already lit feather colour through the bird matte.
                #if defined(UNITY_COLORSPACE_GAMMA)
                    float3 negative = 1 - saturate(scene);
                #else
                    float3 negative = SRGBToLinear(1 - LinearToSRGB(saturate(scene)));
                #endif
                float3 n = normalize(i.normal);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float face = abs(dot(n, view));
                float aa = clamp(fwidth(face) * .5, .008, .035);
                float inner = smoothstep(.22 - aa, .22 + aa, face);
                float crack = SAMPLE_TEXTURE2D_BIAS(_CrackMap, sampler_CrackMap, i.uv, -.8).r;
                // The sheen and fractures belong to the front of the shell, even over the lit feathers.
                float3 reflection = normalize(view + float3(-.48, .58, 0));
                float sheen = .035 * smoothstep(.87, .985, dot(n, reflection));
                float3 through = lerp(negative, scene, bird * (1 - sheen));
                float3 shell = through * inner * (1 - .84 * smoothstep(.22, .64, crack));
                return half4(lerp(scene, shell, _EnvelopeOpacity), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Red eye glints and sparks"
            Cull Off ZWrite Off ZTest LEqual Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(MeshOutput i) : SV_Target
            {
                float r = length(i.uv * 2 - 1);
                float a = exp(-r * r * 5) * (1 - smoothstep(.65, 1, r)) * .62;
                return half4(a, a * .018, a * .026, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Broken red and black eye threads"
            Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex ThreadVert
            #pragma fragment Frag
            half4 Frag(MeshOutput i) : SV_Target
            {
                float edge = abs(2 * i.uv.y - 1);
                float a = (1 - smoothstep(.48, .97, edge)) * (1 - smoothstep(.62, 1, i.uv.x));
                float3 color = lerp(float3(.25,.006,.035), float3(.87,.025,.059), 1-smoothstep(.13,.75,edge));
                return half4(lerp(color, float3(.006,.004,.007), _Thread.z), a * .92);
            }
            ENDHLSL
        }
    }
}
