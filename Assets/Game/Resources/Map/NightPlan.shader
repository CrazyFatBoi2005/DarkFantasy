Shader "DarkFantasy/Map/NightPlan"
{
    Properties { _MainTex ("Plan", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 Frag(v2f_img input) : SV_Target
            {
                float value=tex2D(_MainTex,input.uv).r;
                #ifndef UNITY_COLORSPACE_GAMMA
                value=LinearToGammaSpace(float3(value,value,value)).r;
                #endif
                float wall=smoothstep(.30,.70,value);
                float3 background=float3(.0745,.0863,.1137);
                float3 ink=float3(.741,.729,.663);
                float3 result=lerp(background,ink,wall);
                #ifndef UNITY_COLORSPACE_GAMMA
                result=GammaToLinearSpace(result);
                #endif
                return half4(result,1);
            }
            ENDHLSL
        }
    }
}
