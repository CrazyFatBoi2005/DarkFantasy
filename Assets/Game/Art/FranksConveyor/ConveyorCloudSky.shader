Shader "DarkFantasy/Conveyor Cloud Sky"
{
    Properties
    {
        _SkyTint("Sky tint",Color)=(.48,.56,.65,1)
        _GroundColor("Horizon",Color)=(.32,.37,.42,1)
        _Exposure("Exposure",Float)=.7
        _AtmosphereThickness("Atmosphere",Float)=.65
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes {float4 positionOS:POSITION;};
            struct Varyings {float4 positionCS:SV_POSITION;float3 ray:TEXCOORD0;};
            float4 _SkyTint,_GroundColor;float _Exposure;
            Varyings vert(Attributes v){Varyings o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.ray=v.positionOS.xyz;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            float fbm(float2 p){float v=0,a=.5;for(int i=0;i<5;i++){v+=noise(p)*a;p=p*2.03+13.7;a*=.5;}return v;}
            half4 frag(Varyings i):SV_Target
            {
                float3 d=normalize(i.ray);float h=saturate(d.y);
                float3 sky=lerp(_GroundColor.rgb,_SkyTint.rgb,pow(h,.45));
                float2 uv=d.xz/(max(d.y,.08)+.22)*2.8+float2(_Time.y*.003,_Time.y*.001);
                float n=fbm(uv);float cover=smoothstep(.36,.64,n)*smoothstep(0,.16,h);
                float lit=fbm(uv+float2(.11,.16));
                float3 cloud=lerp(_GroundColor.rgb*.72,_SkyTint.rgb*1.5,saturate(lit*1.5));
                sky=lerp(sky,cloud,cover*.9);
                return half4(sky*_Exposure,1);
            }
            ENDHLSL
        }
    }
}
