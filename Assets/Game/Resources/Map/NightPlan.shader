Shader "DarkFantasy/Map/NightPlan"
{
    Properties
    {
        _MainTex ("Plan", 2D) = "black" {}
        _Fog ("Exploration", 2D) = "black" {}
        _LandBackdrop ("Land backdrop", Float) = 0
        _Illustrated ("Finished artwork", Float) = 0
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
            float _Illustrated;
            half4 Frag(v2f_img input) : SV_Target
            {
                half4 source=tex2D(_MainTex,input.uv);
                float visibility=1-tex2D(_Fog,input.uv).a;
                if (_Illustrated > .5)
                {
                    #ifndef UNITY_COLORSPACE_GAMMA
                    // Preserve the source tones through the GUI display conversion.
                    source.rgb=float3(GammaToLinearSpaceExact(source.r),GammaToLinearSpaceExact(source.g),
                        GammaToLinearSpaceExact(source.b));
                    #endif
                    return half4(source.rgb,source.a*visibility);
                }
                float value=source.r;
                #ifndef UNITY_COLORSPACE_GAMMA
                value=LinearToGammaSpace(float3(value,value,value)).r;
                #endif
                float route=smoothstep(.40,.55,value);
                float3 result=lerp(float3(.25,.17,.12),float3(.88,.74,.49),route);
                float alpha=smoothstep(.20,.26,value) * (.50 + route*.42);
                alpha=lerp(alpha,smoothstep(.37,.45,value),_LandBackdrop);
                alpha*=visibility;
                #ifndef UNITY_COLORSPACE_GAMMA
                result=GammaToLinearSpace(result);
                #endif
                return half4(result,alpha);
            }
            ENDHLSL
        }
    }
}
