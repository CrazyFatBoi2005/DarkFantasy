Shader "DarkFantasy/Portal Dense Curtain R3"
{
    Properties
    {
        _DeepColor("Deep cloud", Color) = (0.032,0.051,0.078,1)
        _CloudColor("Cloud body", Color) = (0.105,0.175,0.255,1)
        _MistColor("Cloud ridges", Color) = (0.22,0.32,0.43,1)
        _Width("Opening width (m)", Float) = 4.8
        _Height("Opening height (m)", Float) = 5.55
        _SpringHeight("Arch spring height (m)", Float) = 3.15
        _Depth("Virtual cloud depth (m)", Range(0.1,2)) = 1.15
        _Density("Cloud density", Range(1,8)) = 3.6
        _Speed("Drift speed", Range(0,0.3)) = 0.055
        _CloudScale("Cloud scale", Range(0.2,3)) = 1.05
        _PreviewTime("Capture time (-1 uses engine time)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "DenseCurtain"
            Tags { "LightMode"="UniversalForward" }
            Blend Off
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _DeepColor, _CloudColor, _MistColor;
            float _Width, _Height, _SpringHeight, _Depth, _Density, _Speed, _CloudScale, _PreviewTime;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float Hash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f*f*(3.0-2.0*f);
                return lerp(lerp(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),
                                 lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x),f.y),
                            lerp(lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x),
                                 lerp(Hash(i+float3(0,1,1)),Hash(i+float3(1,1,1)),f.x),f.y),f.z);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = float2((i.uv.x-0.5)*_Width, i.uv.y*_Height);
                float radius = _Width*0.5;
                // Elliptical arch permits the stone author to change height independently.
                float2 arch = float2(p.x/radius, (p.y-_SpringHeight)/max(0.01,_Height-_SpringHeight));
                clip(p.y > _SpringHeight ? 1.0-dot(arch,arch) : radius-abs(p.x));
                float t = (_PreviewTime >= 0 ? _PreviewTime : _Time.y) * _Speed;
                // Orthonormal world basis: depth is in metres, not distorted by quad scale.
                float3 right = normalize(TransformObjectToWorldDir(float3(1,0,0)));
                float3 up = normalize(TransformObjectToWorldDir(float3(0,1,0)));
                float3 normal = normalize(cross(right,up));
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 slope = float2(dot(view,right),dot(view,up))/max(0.35,abs(dot(view,normal)));
                float side = dot(view,normal) < 0 ? -1.0 : 1.0;
                float3 color = 0;
                float transmittance = 1;
                // Eight depth samples through a procedural density field, with opaque backing.
                // Not a transparent plane: background transmission is always zero.
                [unroll] for(int k=0;k<8;k++)
                {
                    float depth = (k+0.5)*(_Depth/8.0);
                    float2 samplePosition = p-slope*depth;
                    // Long diagonal folds, warped by broad eddies rather than regular sine wires.
                    float2 flow = float2(samplePosition.x*0.82+samplePosition.y*0.57,
                                         -samplePosition.x*0.57+samplePosition.y*0.82);
                    float3 macro = float3(samplePosition*0.63,side*depth*0.7);
                    macro += float3(t*0.17,-t*0.3,t*0.11);
                    float warp = Noise(macro+float3(2.3,7.1,1.8));
                    float3 q = float3(flow.x*0.63-t*0.65,
                                      flow.y*2.65+warp*2.3-t*0.18,
                                      side*depth*1.35)*_CloudScale;
                    float broad = Noise(q);
                    float detail = Noise(q*float3(1.9,1.65,1.4)+float3(4.1,1.7,9.3));
                    // Sharper crests with quieter troughs preserve painted folds at 224 lines.
                    float cloud = saturate((broad*0.72+detail*0.28-0.5)*1.35+0.5);
                    float density = smoothstep(0.24,0.78,cloud);
                    float alpha = 1.0-exp(-density*_Density*(_Depth/8.0));
                    float crest = smoothstep(0.48,0.76,cloud);
                    float3 layer = lerp(_DeepColor.rgb,_CloudColor.rgb,smoothstep(0.2,0.62,cloud));
                    layer = lerp(layer,_MistColor.rgb,crest*0.78);
                    layer *= lerp(1.0,0.64,depth/max(0.01,_Depth));
                    color += transmittance*alpha*layer;
                    transmittance *= 1.0-alpha;
                }
                color += transmittance*_DeepColor.rgb;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
