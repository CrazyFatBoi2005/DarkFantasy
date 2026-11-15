Shader "DarkFantasy/Map/ArcanePing"
{
    Properties
    {
        _Tint ("Player tint", Color) = (0.12,0.72,0.76,1)
        _Effect ("Opacity, age, wave phase, is wave", Vector) = (1,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float4 _Effect;
            CBUFFER_END
            Output Vert(Input input)
            {
                Output output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Output input) : SV_Target
            {
                float2 p = input.uv * 2 - 1;
                float age = _Effect.y;
                float power;
                float core;
                if (_Effect.w > .5)
                {
                    float phase = saturate(_Effect.z);
                    float r = length(p);
                    float radius = lerp(.04,.85,1-(1-phase)*(1-phase));
                    float front = abs(r-radius);
                    float aa = max(fwidth(r),.002);
                    float crest = 1-smoothstep(.006,.016+aa,front);
                    float halo = exp2(-front*49);
                    float echo = exp2(-abs(r-max(0,radius-.065))*78)*smoothstep(.08,.22,radius);
                    float fade = smoothstep(0,.06,phase)*(1-smoothstep(.64,1,phase));
                    power = (crest*.38+halo*.24+echo*.15)*fade;
                    core = crest*.24;
                }
                else
                {
                    float y = input.uv.y;
                    float drift = sin(y*19-age*6)*.035 + sin(y*43-age*9)*.016;
                    float x = abs(p.x - drift*y);
                    float taper = lerp(1.35,.65,y);
                    float edge = 1 - smoothstep(.7,1,abs(p.x));
                    float plume = exp2(-x*8/taper);
                    float filament = exp2(-x*29/taper);
                    float streams = .72 + .18*sin(y*37-age*9) + .1*sin(y*81-age*14);
                    float crown = 1 - smoothstep(.34,1,y);
                    float foot = exp2(-y*27)*exp2(-abs(p.x)*5);
                    power = ((plume*.42 + filament*.5*streams)*crown*edge + foot*.28)*smoothstep(0,.018,y);
                    core = filament*.28;
                }
                half3 tint = lerp(_Tint.rgb,half3(1,.96,.86),saturate(core));
                return half4(tint,saturate(power*_Effect.x));
            }
            ENDHLSL
        }
    }
}
