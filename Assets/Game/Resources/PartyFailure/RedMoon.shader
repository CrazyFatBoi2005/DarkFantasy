Shader "DarkFantasy/PartyFailure/RedMoon"
{
    Properties
    {
        _MainTex ("Input", 2D) = "white" {}
        _Chamber ("Drowned hall", 2D) = "black" {}
        _Iris ("Iris and pupil", 2D) = "black" {}
        _Sclera ("Veined sclera", 2D) = "black" {}
        _Lids ("Closed eyelids", 2D) = "black" {}
        _Elapsed ("Elapsed", Float) = 0
        _Aspect ("Aspect", Float) = 1.77778
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Cull Off ZWrite On ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _Iris, _Lids, _Sclera, _Chamber;
            float _Elapsed, _Aspect, _Dive;

            float EyeOpening(float t)
            {
                // Tension, release, then a small settling movement of the upper lid.
                return .12 * smoothstep(.54, 1.13, t) + .80 * smoothstep(1.13, 2.22, t)
                    + .08 * smoothstep(2.47, 3.26, t) - .07 * smoothstep(3.32, 3.75, t);
            }

            float3 Globe(float2 p, float t)
            {
                float fixation = smoothstep(3.42, 3.78, t);
                float2 gaze = lerp(float2(-.12, .025), float2(0, 0), fixation);
                float2 q = (p - gaze) / .43;
                float r = length(q);
                // Deform the entire painted iris continuously about the same pupil centre.
                float dilation = .17 * smoothstep(1.17, 2.1, t) - .11 * fixation;
                float2 irisUV = float2(.484, .516) + .47 * q * (1 - dilation * saturate(1 - r));
                float3 iris = tex2D(_Iris, saturate(irisUV)).rgb;
                float sideLight = saturate(1 - dot(p * float2(.86, 1.4), p * float2(.86, 1.4)));
                float2 tissueUV = .5 + (p - gaze * .25) * float2(.49, .79);
                float3 sclera = tex2D(_Sclera, saturate(tissueUV)).rgb
                    * float3(.64, .48, .51) * (.14 + .79 * sideLight * sideLight);
                float3 globe = lerp(iris * 1.5, sclera, smoothstep(.90, 1.035, r));
                // A narrow corneal reflection stays on the surface when the iris shifts underneath.
                float2 glint = (p - float2(-.145,.137)) * float2(65, 140);
                globe += float3(.28,.18,.14) * exp(-dot(glint, glint));
                return globe;
            }

            float ThreadEnds(float2 p, float t)
            {
                // Two tethers attached at the canthi. A break travels outward as the lid pulls free.
                float x = abs(p.x);
                float along = x - .92;
                float release = smoothstep(1.13, 1.89, t);
                float trail = along - release * 1.1;
                float height = .03 + along * (.09 + .13 * sign(p.x))
                    + .07 * sin(along * 16 - release * 6) * release;
                return exp(-abs(p.y - height) * 310) * smoothstep(0, .035, trail)
                    * exp(-max(along, 0) * 3.6) * (1 - release);
            }

            half4 Frag(v2f_img i) : SV_Target
            {
                float t = _Elapsed;
                float dive = _Dive;
                // Breathing and the arrival of the swell move only the cinematic framing.
                float exhale = smoothstep(1.75, 2.22, t) * (1 - smoothstep(2.64, 3.36, t));
                float pressure = .0015 * exhale + .0034 * sin(3.14159 * dive) * dive;
                float2 tremor = pressure * float2(sin(t*19.3) + .36*sin(t*31), cos(t*17.1));
                float2 screen = (i.uv - float2(.5,.54)) * float2(_Aspect,1);
                screen += tremor;
                float2 p = screen * lerp(1, .025, dive * dive) / lerp(.43,.54,smoothstep(.5,4,t));
                float2 hallUV = .5 + (screen + float2(0,.04)) * lerp(.99,.48,dive)
                    / float2(max(1.778, _Aspect), max(1, _Aspect / 1.778));
                float3 hall = tex2D(_Chamber, saturate(hallUV)).rgb;
                float arch = pow(saturate(1 - p.x * p.x), 1.13);
                float seam = -.022 + .029 * p.x * p.x + .009 * p.x;
                float y = p.y - seam;
                float opening = EyeOpening(t);
                float top = (.49 - .043 * p.x) * arch * opening;
                float bottom = -(.34 + .023 * p.x) * arch * opening;
                float inside = min(top - y, y - bottom);
                float aa = max(fwidth(y), .001);
                float aperture = smoothstep(-aa, aa, inside) * (1 - smoothstep(.988, 1, abs(p.x)));

                // Inverse warp from the moving wet margin back onto the painted closed lid.
                float edge = y > 0 ? top : bottom;
                float restY = y - edge * exp(-max(0, abs(y) - abs(edge)) * 1.7);
                float2 lidUV = float2(.5, .486) + float2(.395 * p.x, .592 * restY);
                float3 lids = tex2D(_Lids, saturate(lidUV)).rgb * .94;
                float wetRim = exp(-abs(inside) * 300) * arch * opening;
                float3 globe = Globe(p, t) * (.48 + .52 * smoothstep(0, .16, top - y));
                float3 color = lerp(lids, globe, aperture);
                color += float3(.27, .075, .06) * wetRim;
                color += float3(.36, .055, .034) * ThreadEnds(p, t);
                float reveal = smoothstep(.50,.90,t);
                float socket = smoothstep(.83, 1.36, length(p * float2(.91, 1.42)));
                color += hall * socket * 1.20;
                return half4(color * reveal * (1 - smoothstep(7.04,7.29,t)), 1);
            }
            ENDHLSL
        }
    }
}
