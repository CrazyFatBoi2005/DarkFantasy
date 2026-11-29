Shader "DarkFantasy/Castle Window View"
{
    Properties
    {
        _BaseMap("Existing bridge backdrop",2D)="black"{}
        _BaseColor("Distant masonry",Color)=(.45,.5,.6,1)
        _SkyColor("Night beyond transparent backdrop",Color)=(.03,.045,.07,1)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;float4 _BaseColor;float4 _SkyColor;
            CBUFFER_END
            struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
            struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv*_BaseMap_ST.xy+_BaseMap_ST.zw;return o;}
            half4 Frag(V i):SV_Target{half4 backdrop=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);return half4(lerp(_SkyColor.rgb,backdrop.rgb*_BaseColor.rgb,backdrop.a),1);}
            ENDHLSL
        }
    }
}
