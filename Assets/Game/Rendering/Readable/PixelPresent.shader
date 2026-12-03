Shader "Hidden/DarkFantasy/PixelPresent"
{
    Properties { [PerRendererData] _MainTex ("World", 2D) = "black" {}
        [HideInInspector] _WorldDither ("World dither", Vector) = (0,40,0,0)
        [HideInInspector] _HeadImpact ("Head impact", Vector) = (0,0,0,0)
        [HideInInspector] _ConveyorScreenGrain ("Conveyor screen grain", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "FranksConveyorInk.hlsl"
            TEXTURE2D(_MainTex);
            float4 _WorldDither;
            float4 _MainTex_TexelSize;
            float4 _HeadImpact;
            float _ConveyorScreenGrain;
            float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(float4 p:POSITION, float2 uv:TEXCOORD0)
            {
                V v; v.pos=TransformObjectToHClip(p.xyz); v.uv=uv; return v;
            }
            half4 Frag(V v):SV_Target
            {
                float brightness = 1;
                if (_HeadImpact.x > 0)
                {
                    float tick = floor(_HeadImpact.y * 13);
                    float band = floor(v.uv.y * 23);
                    float h = Hash(float2(band, tick));
                    v.uv.x = saturate(v.uv.x + (h - .5) * .13 * step(.64, h) * _HeadImpact.x);
                    brightness = 1 - _HeadImpact.x * (.12 + .20 * Hash(float2(tick,7)) + .27 * step(.88,Hash(float2(band+19,tick))));
                }
                float2 texel=v.uv*_MainTex_TexelSize.zw;
                float2 footprint=max(fwidth(texel),.00001);
                // Only mix neighbours if a display pixel actually crosses their boundary.
                float2 samplePos=floor(texel-.5)+.5;
                float2 phase=frac(texel-.5);
                float2 offset=saturate((phase-.5)/footprint+.5);
                float3 rgb = SAMPLE_TEXTURE2D(_MainTex,sampler_LinearClamp,(samplePos+offset)/_MainTex_TexelSize.zw).rgb * brightness;
                if (_WorldDither.x > 0)
                {
                    float3 srgb = LinearToSRGB(max(rgb,0));
                    float y = dot(srgb,float3(.2126,.7152,.0722));
                    // Anchor the ordered pattern to world render pixels, independent of display scale.
                    uint2 p = (uint2)floor(texel);
                    uint2 a = p & 1u, b = (p >> 1u) & 1u;
                    float threshold = ((float)((((a.x ^ a.y) * 2u + a.y) * 4u) + ((b.x ^ b.y) * 2u + b.y)) + .5) / 16.;
                    float steps = max(8.,_WorldDither.y);
                    float stepped = floor(y * steps + lerp(.5,threshold,.8)) / steps;
                    float delta = (stepped - y) * smoothstep(.012,.10,y) * _WorldDither.x;
                    rgb = SRGBToLinear(max(srgb + delta,0));
                }
                if (_ConveyorScreenGrain > 0)
                {
                    // Use final raster coordinates so the upscaler never magnifies the grain.
                    float clock = _Time.y * 11;
                    uint tick = (uint)floor(clock);
                    uint2 pixel = (uint2)v.pos.xy;
                    float grain = lerp(ConveyorGrain(pixel, tick * 71453u),
                        ConveyorGrain(pixel, (tick + 1u) * 71453u), smoothstep(0, 1, frac(clock))) - .5;
                    float3 srgb = LinearToSRGB(max(rgb, 0));
                    float y = dot(srgb, float3(.2126, .7152, .0722));
                    float visibility = smoothstep(.055, .16, y) * (1 - smoothstep(.55, .83, y) * .82);
                    rgb = SRGBToLinear(saturate(srgb + grain * _ConveyorScreenGrain * visibility));
                }
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
