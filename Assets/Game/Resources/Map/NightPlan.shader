Shader "DarkFantasy/Map/NightPlan"
{
    Properties
    {
        _MainTex ("Plan", 2D) = "black" {}
        _DryBrush ("Dry brush pigment", 2D) = "gray" {}
        _Fog ("Exploration", 2D) = "black" {}
        _LocalPlan ("Replacement artwork", 2D) = "black" {}
        _LocalPlanUv ("Replacement bounds", Vector) = (0, 0, 0, 0)
        _LandBackdrop ("Land backdrop", Float) = 0
        _Illustrated ("Finished artwork", Float) = 0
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
            sampler2D _LocalPlan;
            float4 _LocalPlanUv;
            float _LandBackdrop;
            float _Illustrated;
            sampler2D _DryBrush;
            float4 _MainTex_TexelSize;

            float3 DisplayColor(float3 rgb)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                return LinearToGammaSpace(rgb);
                #else
                return rgb;
                #endif
            }

            float Luma(float3 rgb) { return dot(rgb, float3(.299, .587, .114)); }

            half4 SamplePlan(float2 uv)
            {
                if (all(_LocalPlanUv.zw > 0))
                {
                    float2 local = (uv - _LocalPlanUv.xy) / _LocalPlanUv.zw;
                    if (all(local >= 0) && all(local < 1)) return tex2D(_LocalPlan, local);
                }
                return tex2D(_MainTex, uv);
            }

            float NeighbourValue(float2 uv)
            {
                return Luma(DisplayColor(SamplePlan(uv).rgb));
            }

            float3 DryBrush(float2 uv, float3 original)
            {
                float value = Luma(original);
                float2 stepUV = abs(_MainTex_TexelSize.xy) * 2.5;
                float left = NeighbourValue(uv - float2(stepUV.x, 0));
                float right = NeighbourValue(uv + float2(stepUV.x, 0));
                float up = NeighbourValue(uv + float2(0, stepUV.y));
                float down = NeighbourValue(uv - float2(0, stepUV.y));
                float across = right - left;
                float along = up - down;
                float vertical = smoothstep(-.025, .07, abs(across) - abs(along));
                float water = smoothstep(.012, .07, original.b - original.r);
                float2 pixel = uv * _MainTex_TexelSize.zw;

                // The water receives long loaded strokes. Across stone, shorter strokes
                // turn along the dominant architectural edge, leaving thresholds in place.
                float2 flow = pixel / float2(274, 172);
                flow.y += .13 * sin(flow.x * 2.9 + flow.y) + .21 * flow.x;
                float3 wash = DisplayColor(tex2D(_DryBrush, flow).rgb);
                float2 stone = pixel / 128;
                float3 horizontal = DisplayColor(tex2D(_DryBrush, stone + float2(.22, .41)).rgb);
                float3 upright = DisplayColor(tex2D(_DryBrush, float2(stone.y, -stone.x) + .63).rgb);
                float3 paint = lerp(lerp(horizontal, upright, vertical), wash, water);
                float load = Luma(paint);
                float3 shadow = lerp(float3(.182, .165, .142), float3(.072, .135, .155), water);
                float3 light = lerp(float3(.88, .82, .70), float3(.55, .66, .67), water);
                // Let the loaded brush carry pigment along the contour without closing thin gaps.
                float pickup = lerp((left + right) * .5, (up + down) * .5, vertical);
                value += clamp(pickup - value, -.065, .065) * .65;
                float tone = saturate(value * 1.18 + (load - .30) * .73);
                float3 result = lerp(shadow, light, tone);
                // Retain mineral pigment differences within each stroke, including its dry tips.
                return saturate(result + (paint - load) * .65 + (original - value) * .24);
            }

            half4 Frag(v2f_img input) : SV_Target
            {
                half4 source=SamplePlan(input.uv);
                float visibility=1-tex2D(_Fog,input.uv).a;
                if (_Illustrated > .5)
                {
                    float coverage = source.a * visibility;
                    if (coverage <= 0) return half4(0, 0, 0, 0);
                    source.rgb = DryBrush(input.uv, DisplayColor(source.rgb));
                    #ifndef UNITY_COLORSPACE_GAMMA
                    source.rgb = GammaToLinearSpace(source.rgb);
                    // Preserve the source tones through the GUI display conversion.
                    source.rgb=float3(GammaToLinearSpaceExact(source.r),GammaToLinearSpaceExact(source.g),
                        GammaToLinearSpaceExact(source.b));
                    #endif
                    return half4(source.rgb, coverage);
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
