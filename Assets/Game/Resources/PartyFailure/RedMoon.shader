Shader "DarkFantasy/PartyFailure/RedMoon"
{
    Properties
    {
        _MainTex ("Input", 2D) = "white" {}
        _Elapsed ("Elapsed", Float) = 0
        _Aspect ("Aspect", Float) = 1.77778
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float _Elapsed, _Aspect;

            float Grain(float2 p)
            {
                return frac(sin(dot(p, float2(41.63, 289.37))) * 14435.37);
            }

            half4 Frag(v2f_img i) : SV_Target
            {
                // Keep the grain anchored to the surface while the camera approaches.
                float t = _Elapsed;
                float dive = smoothstep(5.65, 7.25, t);
                float radius = .22 + .055 * smoothstep(.55, 3.5, t) + .80 * dive * dive;
                float2 p = (floor(i.uv * float2(_Aspect, 1) * 480) / 480
                    - float2(.5 * _Aspect, .54)) / radius;
                float r = length(p);
                float angle = atan2(p.y, p.x);
                float edge = abs(r - 1);
                float grain = Grain(floor(p * 96));
                float rim = exp(-edge * 95) + .18 * exp(-edge * 13);
                float disc = 1 - smoothstep(.98, 1, r);

                // Stretched fibres unravel from the limb and fly out one after another.
                float sector = floor((angle + 3.141593) * 3.1831);
                float seed = Grain(float2(sector, 7));
                float release = smoothstep(1.15 + .60 * seed, 1.75 + .60 * seed, t);
                float threadAngle = frac((angle + 3.141593) * 3.1831)
                    - (.32 + .3 * seed + .085 * sin(r * 5 + seed * 8 + t) * release);
                float threads = exp(-abs(threadAngle) * 85 * max(.7, r))
                    * smoothstep(.96 + 3 * release, 1.02 + 3 * release, r)
                    * exp(-max(0, r - 1) * 1.2) * (1 - release);
                float shock = .28 * exp(-abs(r - 1 - max(0, t - 1.15) * 2.2) * 39)
                    * smoothstep(1.15, 1.24, t) * (1 - smoothstep(1.24, 2.25, t));

                // The eclipsing shadow lifts, then the iris turns toward the viewer.
                float eclipse = smoothstep(.72, .98, length(p - float2(-.09 - .74 * smoothstep(.5, 2.6, t), .12)));
                float veins = .5 + .5 * sin(41 * angle + 2 * sin(11 * angle + r * 8) + 13 * r);
                float surface = .17 + .09 * sin(12 * p.x + 4 * sin(6 * p.y)) + .12 * grain;
                float awake = smoothstep(2.7, 4.3, t);
                float2 gaze = p - float2(.22 * (1 - awake), .025);
                float pupil = length(gaze / float2(.035 + .19 * awake + .30 * dive, .72));
                float aperture = smoothstep(.93, 1.01, pupil);
                float iris = lerp(surface * (.28 + .72 * eclipse), (.33 + .26 * veins + .13 * grain) * aperture, awake);
                float limb = rim * (.70 + .25 * cos(angle + .7 * t));
                float visible = smoothstep(.50, .83, t) * (1 - smoothstep(6.65, 7.29, t));
                return half4(float3(.83, .091, .076) * visible * (limb + disc * iris + threads * .82 + shock), 1);
            }
            ENDHLSL
        }
    }
}
