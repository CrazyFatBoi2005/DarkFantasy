Shader "DarkFantasy/Map/NightPlan"
{
    Properties
    {
        _MainTex ("Plan", 2D) = "black" {}
        _Fog ("Exploration", 2D) = "black" {}
        _LandBackdrop ("Land backdrop", Float) = 0
    }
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
            sampler2D _Fog;
            float _LandBackdrop;
            half4 Frag(v2f_img input) : SV_Target
            {
                float value=tex2D(_MainTex,input.uv).r;
                #ifndef UNITY_COLORSPACE_GAMMA
                value=LinearToGammaSpace(float3(value,value,value)).r;
                #endif
                float route=smoothstep(.40,.55,value);
                float3 result=lerp(float3(.25,.17,.12),float3(.88,.74,.49),route);
                float alpha=smoothstep(.20,.26,value) * (.50 + route*.42);
                alpha=lerp(alpha,smoothstep(.37,.45,value),_LandBackdrop);
                alpha*=1-tex2D(_Fog,input.uv).a;
                #ifndef UNITY_COLORSPACE_GAMMA
                result=GammaToLinearSpace(result);
                #endif
                return half4(result,alpha);
            }
            ENDHLSL
        }
    }
}
