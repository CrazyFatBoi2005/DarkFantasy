Shader "DarkFantasy/Magic Glyph R4"
{
    Properties
    {
        _BaseMap("Surface texture", 2D) = "white" {}
        _BaseColor("Ashen blue stone", Color) = (0.48,0.61,0.72,1)
        _VeinColor("Pale fractured veins", Color) = (0.68,0.82,0.90,1)
        _VeinStrength("Vein strength", Range(0,1)) = 0.35
        _EmissionColor("Contained magical light", Color) = (0.035,0.075,0.11,1)
        _ShimmerStrength("Slow magical flow", Range(0,1)) = 0.14
        _Roughness("Roughness", Range(0,1)) = 0.8
        _CaptureTime("Capture time (-1 = runtime)", Float) = -1
        _FrontHemisphereOnly("Hide mirrored rear sculpture", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _VeinColor, _EmissionColor;
            float _VeinStrength, _ShimmerStrength, _Roughness, _CaptureTime, _FrontHemisphereOnly;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
        Varyings Vert(Attributes input)
        {
            Varyings output; UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = position.positionCS; output.positionWS = position.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap); return output;
        }
        void ClipRearHemisphere(Varyings input)
        {
            float3 viewWS = unity_OrthoParams.w > .5 ? UNITY_MATRIX_V[2].xyz : _WorldSpaceCameraPos - input.positionWS;
            float3 viewOS = mul((float3x3)GetWorldToObjectMatrix(), viewWS);
            if (_FrontHemisphereOnly > .5) clip(-viewOS.z);
        }
        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34,456.21)); p += dot(p,p + 45.32); return frac(p.x * p.y);
        }
        float Noise(float2 p)
        {
            float2 cell = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash21(cell),Hash21(cell + float2(1,0)),f.x),
                        lerp(Hash21(cell + float2(0,1)),Hash21(cell + 1),f.x),f.y);
        }
        float Fbm(float2 p)
        {
            return Noise(p) * .57 + Noise(p * 2.07 + 13.1) * .29 + Noise(p * 4.13 - 5.7) * .14;
        }
        ENDHLSL
        Pass
        {
            Name "GlyphForward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ClipRearHemisphere(input);
                float t = _CaptureTime >= 0 ? _CaptureTime : _Time.y;
                float2 p = input.uv * float2(9,7);
                float mottling = Fbm(p);
                float2 warped = p + float2(Fbm(p * .53 + 4), Fbm(p * .61 - 8)) * 2.8;
                float stoneVein = pow(saturate(1 - abs(sin(warped.x * 2.8 + warped.y * 1.6))), 6);
                float chips = smoothstep(.56,.75,Noise(p * 2.6 + 18));
                float flow = smoothstep(.38,.7,Fbm(warped * .63 + float2(-t * .085,t * .045)));
                half3 source = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                half3 surface = source * _BaseColor.rgb * lerp(.58,1.08,mottling);
                surface = lerp(surface,_VeinColor.rgb * source,stoneVein * _VeinStrength);
                surface += _BaseColor.rgb * chips * .07;
                float3 normal = normalize(input.normalWS);
                float3 view = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                Light mainLight = GetMainLight();
                float diffuse = saturate(dot(normal,mainLight.direction));
                // Keep rough mineral faces readable in dim scenes without an outline-sized bloom rim.
                half3 illumination = half3(.78,.82,.88) + mainLight.color * (.30 * diffuse);
                float3 halfDirection = SafeNormalize(mainLight.direction + view);
                float highlight = pow(saturate(dot(normal,halfDirection)),lerp(48,9,_Roughness));
                half3 color = surface * illumination + highlight * (1 - _Roughness) * .12 * mainLight.color;
                color += _EmissionColor.rgb * (.45 + flow * _ShimmerStrength * 2.5 + stoneVein * .3);
                return half4(color,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ZTest LEqual Cull Back ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            half4 DepthFrag(Varyings input) : SV_Target { ClipRearHemisphere(input); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
