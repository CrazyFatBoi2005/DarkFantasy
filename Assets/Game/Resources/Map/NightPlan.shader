Shader "DarkFantasy/Map/NightPlan"
{
    Properties
    {
        _MainTex ("Plan", 2D) = "black" {}
        _PaperGrain ("Drawing paper", 2D) = "gray" {}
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
            sampler2D _PaperGrain;
            float4 _MainTex_TexelSize;

            float DisplayValue(float3 rgb)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb = LinearToGammaSpace(rgb);
                #endif
                return dot(rgb, float3(.299, .587, .114));
            }

            // Two broken sets of strokes run through the existing forms. Both the
            // paper tooth and the line spacing are measured in illustration texels.
            float GrainHash(float2 cell)
            {
                float3 p = frac(cell.xyx * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // Offset each row independently and lift the pencil at either end.
            float PencilStroke(float2 pixel, float2 axis, float drift)
            {
                float2 across = float2(-axis.y, axis.x);
                float row = dot(pixel, across) / 4.6 + drift;
                float along = dot(pixel, axis) / 18.0 + GrainHash(floor(row).xx);
                float2 cell = floor(float2(along, row));
                float pressure = GrainHash(cell);
                float t = frac(along) - .5;
                float centre = .5 + .34 * (pressure - .5) + t * (GrainHash(cell + 3.7) - .5);
                float taper = 1.0 - smoothstep(.12, .26 + .2 * pressure, abs(t));
                return taper * pressure * (1.0 - smoothstep(.035, .24, abs(frac(row) - centre)));
            }

            float3 Charcoal(float2 uv, float value)
            {
                float2 pixel = uv * _MainTex_TexelSize.zw;
                float tooth = DisplayValue(tex2D(_PaperGrain, pixel / 79.0).rgb);
                float pressure = DisplayValue(tex2D(_PaperGrain, pixel / 271.0 + .37).rgb);
                float drift = (pressure - .64) * 14.0 + .22 * sin(pixel.x * .029 + pixel.y * .013);
                float mainStroke = PencilStroke(pixel, float2(.80, -.60), drift);
                float crossStroke = PencilStroke(pixel + 11.0, float2(.48, .877), drift * .7);

                float2 stepUV = _MainTex_TexelSize.xy * 1.6;
                float neighbour = .5 * (DisplayValue(tex2D(_MainTex, uv + float2(stepUV.x, 0)).rgb)
                                     + DisplayValue(tex2D(_MainTex, uv + float2(0, stepUV.y)).rgb));
                float relief = clamp(value - neighbour, -.14, .14);
                float grain = (tooth - .63) * .52 + (pressure - .63) * .25
                            + (GrainHash(floor(pixel)) - .5) * .025;
                float dark = 1.0 - smoothstep(.15, .63, value);
                float hatch = (mainStroke + .25 * crossStroke * dark) * smoothstep(.56, .70, tooth);
                float pigment = saturate(.05 + value * .97 + relief * .72 + grain - hatch * (.070 + .11 * dark));

                // One graphite-to-chalk ramp keeps stone, soil and water on the same sheet.
                return lerp(float3(.11, .118, .121), float3(.89, .865, .80), pigment);
            }

            half4 Frag(v2f_img input) : SV_Target
            {
                half4 source=tex2D(_MainTex,input.uv);
                float visibility=1-tex2D(_Fog,input.uv).a;
                if (_Illustrated > .5)
                {
                    float coverage = source.a * visibility;
                    if (coverage <= 0) return half4(0, 0, 0, 0);
                    source.rgb = Charcoal(input.uv, DisplayValue(source.rgb));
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
                #ifndef UNITY_COLORSPACE_GAMMA
                result=GammaToLinearSpace(result);
                #endif
                return half4(result,alpha);
            }
            ENDHLSL
        }
    }
}
