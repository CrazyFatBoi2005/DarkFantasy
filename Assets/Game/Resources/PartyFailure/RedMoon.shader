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
                float2 p = (i.uv - float2(.5, .53)) * float2(_Aspect, 1);
                float r = length(p);
                const float radius = .245;
                float fromEdge = abs(r - radius);
                float antialias = max(fwidth(r), .0005);
                float disc = 1 - smoothstep(radius - antialias, radius + antialias, r);
                float rim = 1 - smoothstep(.0007, .0018 + antialias, fromEdge);
                float haze = exp(-fromEdge * 46) * .08;
                float noise = Grain(floor(p * 320));
                float marbling = .5 + .25 * sin(67 * p.x + 106 * p.y + 2 * sin(21 * p.y))
                    + .25 * sin(133 * p.x - 41 * p.y);
                float visibility = smoothstep(.55, 2.6, _Elapsed) * (1 - smoothstep(7.3, 9, _Elapsed));
                float3 moon = float3(.52, .034, .032);
                float surface = disc * (.055 + marbling * .065 + noise * .025);
                return half4(moon * visibility * (surface + haze + rim * .88), 1);
            }
            ENDHLSL
        }
    }
}
