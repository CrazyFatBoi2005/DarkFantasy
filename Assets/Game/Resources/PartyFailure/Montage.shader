Shader "Hidden/DarkFantasy/PartyFailure"
{
    Properties { _MainTex ("Raven", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma target 3.5
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Elapsed, _Aspect;
            float4 _Eyes[3];

            float2 Seed(float2 cell)
            {
                float3 h = frac(float3(cell.x, cell.y, cell.x) * float3(.1031,.1030,.0973));
                h += dot(h, h.yzx + 33.33);
                return cell + .15 + .7 * frac((h.xx + h.yz) * h.zy);
            }

            float BlackFragment(float2 p, float progress)
            {
                float2 cell = floor(p);
                float inside = 0;
                [loop] for (int y = -2; y <= 2; y++)
                [loop] for (int x = -2; x <= 2; x++)
                {
                    float2 id = cell + float2(x, y);
                    float2 seed = Seed(id);
                    float distanceFromCenter = length(seed);
                    float time = saturate((progress - distanceFromCenter * .026) * 1.3);
                    float2 direction = (seed + .001) / max(distanceFromCenter, .4);
                    float2 drift = float2(frac(seed.y * 4) - .5, frac(seed.x * 8) - .5);
                    float2 shift = (direction * 1.35 + drift) * time + direction * 14 * pow(time, 4);
                    float2 q = (p - seed - shift) / max(.05, 1 - time * .92);
                    float edge = 10;
                    [loop] for (int b = -1; b <= 1; b++)
                    [loop] for (int a = -1; a <= 1; a++)
                    {
                        if (a == 0 && b == 0) continue;
                        float2 other = Seed(id + float2(a, b)) - seed;
                        edge = min(edge, length(other) * .5 - dot(q, normalize(other)));
                    }
                    inside = max(inside, smoothstep(-.025, .025, edge));
                }
                return inside;
            }

            float Glow(float2 p, float2 eye, float size)
            {
                return exp(-dot(p-eye,p-eye) / (size*size));
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = (float2(i.uv.x, 1-i.uv.y) - .5) * float2(_Aspect,1);
                float2 uv = float2(p.x * _MainTex_TexelSize.w / _MainTex_TexelSize.z, p.y) + .5;
                float3 raven = tex2D(_MainTex, float2(uv.x, 1-uv.y)).rgb *
                    (1-smoothstep(.48,.5,abs(uv.x - .5)));
                float vignette = 1 - smoothstep(.26, .88, length(p));
                raven *= vignette * (1 - smoothstep(7.8,8.8,_Elapsed));

                float orbit = smoothstep(7.65, 9, _Elapsed);
                float angle = orbit * orbit * 8.5;
                float2x2 rotate = float2x2(cos(angle), -sin(angle), sin(angle), cos(angle));
                float2 q = mul(rotate, p);
                float r = lerp(1,.51,orbit);
                float3 ember = float3(.75,.045,.025);
                float eyes = Glow(q,_Eyes[0].xy*r,.028)
                    + Glow(q,_Eyes[1].xy*r,.028) + Glow(q,_Eyes[2].xy*r,.03);
                raven += ember * eyes * smoothstep(7.55, 8.0, _Elapsed) * (1-smoothstep(8.57,8.99,_Elapsed));

                float ringDistance = (length(p) - .15) / .015;
                float ring = exp(-ringDistance * ringDistance);
                float streak = .55 + .45 * sin(atan2(p.y,p.x) * 3 - (_Elapsed - 8.5) * 14);
                raven += ember * (ring * streak + .19 * Glow(p,0,.18)) * smoothstep(8.4,9,_Elapsed);

                if (_Elapsed < 2)
                    raven *= smoothstep(.58,1.84,_Elapsed) *
                        (1 - BlackFragment(p * 9, saturate((_Elapsed - .5) / 1.47)));
                return fixed4(raven, 1-smoothstep(9,12,_Elapsed));
            }
            ENDCG
        }
    }
}
