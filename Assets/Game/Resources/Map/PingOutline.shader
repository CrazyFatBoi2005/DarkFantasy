Shader "DarkFantasy/Map/PingOutline"
{
    Properties
    {
        _Tint ("Player tint", Color) = (0.12,0.72,0.76,1)
        _Center ("Mesh center", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+29" "RenderType"="Transparent" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _Center;
            CBUFFER_END
            float4 Vert(float3 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(position);
                float3 radial = world - TransformObjectToWorld(_Center.xyz);
                float3 direction = dot(radial,radial) > .000001 ? normalize(radial) : TransformObjectToWorldNormal(normal);
                return TransformWorldToHClip(world + direction * .035);
            }
            half4 Frag() : SV_Target { return _Tint; }
            ENDHLSL
        }
    }
}
