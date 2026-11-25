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
        HLSLINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;

        // Ordered 4x4 screen-space thresholds in the baked artwork, before any labels.
        float3 Dither(float3 color, float2 position)
        {
            uint2 pixel = (uint2)position;
            uint2 low = pixel & 1u;
            uint2 high = (pixel >> 1u) & 1u;
            uint bayer = 4u * (2u * (low.x ^ low.y) + low.y) + 2u * (high.x ^ high.y) + high.y;
            return floor(saturate(color) * 28.0 + (bayer + .5) / 16.0) / 28.0;
        }
        ENDHLSL
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Frag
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
                result=Dither(result,input.pos.xy);
                #ifndef UNITY_COLORSPACE_GAMMA
                result=GammaToLinearSpace(result);
                #endif
                return half4(result,alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Frag
            half4 Frag(v2f_img input) : SV_Target
            {
                half4 source = tex2D(_MainTex, input.uv);
                #ifndef UNITY_COLORSPACE_GAMMA
                source.rgb = LinearToGammaSpace(source.rgb);
                #endif
                source.rgb = Dither(source.rgb, input.pos.xy);
                #ifndef UNITY_COLORSPACE_GAMMA
                source.rgb = GammaToLinearSpace(source.rgb);
                #endif
                return source;
            }
            ENDHLSL
        }
    }
}
