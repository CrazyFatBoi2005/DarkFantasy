Shader "Dark Fantasy/Farm Raven Portal Transition"
{
    Properties
    {
        [HideInInspector] _Age ("Seconds from transition", Float) = 0
        [HideInInspector] _Departing ("Departure", Float) = 0
        [HideInInspector] _Feather ("Feather geometry", Float) = 0
        [HideInInspector] _SrcBlend ("Source blend", Int) = 5
        [HideInInspector] _DstBlend ("Destination blend", Int) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend [_SrcBlend] [_DstBlend]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Age;
                float _Departing;
                float _Feather;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.uv = input.uv * 2 - 1;
                output.color = input.color;
                if (_Feather > .5)
                {
                    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                }
                else
                {
                    float3 centerVS = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                    // Bring the cloud just ahead of the raven while keeping it occluded by the world.
                    centerVS += float3(input.positionOS.xy * float2(.86, .67), .14);
                    output.positionCS = mul(UNITY_MATRIX_P, float4(centerVS, 1));
                }
                return output;
            }

            float Lobe(float2 p, float2 center, float2 radius)
            {
                float2 d = (p - center) / radius;
                return max(0, exp2(-3.1 * dot(d, d)) - .13);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Feather > .5) return half4(input.color.rgb, 1);

                float t = max(0, _Age);
                float gather = smoothstep(-.23, 0, _Age);
                float envelope = gather * exp(-3.5 * t) * (1 - smoothstep(.59, .8, t));
                float expand = 1 - exp(-8 * t);
                float2 p = input.uv;
                p.x -= t * lerp(.23, -.16, _Departing);
                p.y -= t * .35;
                p.x += .055 * sin(p.y * 17 + p.x * 10 - t * 12);
                p.y += .065 * sin(p.x * 14 + p.y * 10 + t * 10);
                float reach = .78 + expand * .52 + _Departing * (1 - gather) * .4;
                float2 radius = float2(.28, .29) + expand * .10;

                float mass = Lobe(p, float2(-.40,.03) * reach, radius * float2(1.0,.75));
                mass += Lobe(p, float2(-.21,.22) * reach, radius * float2(1.13,.88));
                mass += Lobe(p, float2(.01,.02), radius * float2(1.48,.92));
                mass += Lobe(p, float2(.31,-.10) * reach, radius * float2(1.29,.95));
                mass += Lobe(p, float2(.30,.20) * reach, radius * float2(.74,1.0));
                mass += Lobe(p, float2(-.11,-.23) * reach, radius * float2(.91,.84));

                float pattern = .77 + .17 * sin(p.x * 31 + sin(p.y * 17 + t * 8) + t * 9);
                float blue = smoothstep(.04, .66, mass) * (1 - smoothstep(.65, 1.75, mass)) * pattern;
                half3 smoke = lerp(half3(.009,.014,.025), half3(.028,.076,.188), blue);
                float opacity = saturate(mass * 1.4) * envelope * .91;

                float sparks = 0;
                if (_Age >= 0 && t < .18)
                {
                    [unroll] for (int i = 0; i < 6; i++)
                    {
                        float angle = i * 1.047 + .32 * sin(i * 2.9) + .29 + _Departing * .4;
                        float2 direction = float2(cos(angle), sin(angle));
                        float2 position = direction * (.12 + .053 * (i % 3) + t * (1.22 + .17 * i));
                        float2 offset = input.uv - position;
                        float along = dot(offset, direction);
                        float across = dot(offset, float2(-direction.y,direction.x));
                        sparks += exp2(-3800 * across * across - 560 * along * along);
                    }
                    sparks *= (1 - smoothstep(.025, .18, t)) * (1 - smoothstep(.42, .75, length(input.uv)));
                }
                half3 red = half3(.63,.082,.11);
                return half4(lerp(smoke, red, saturate(sparks)), saturate(opacity + sparks * .82));
            }
            ENDHLSL
        }
    }
}
