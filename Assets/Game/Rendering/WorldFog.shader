Shader "Hidden/DarkFantasy/WorldFog"
{
    Properties { _LocalLightFog ("Fog visibility follows local light", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "WorldFog"
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _DFWorldFogParams;
            float4 _DFWorldFogColor;
            float _DFWorldFogActive, _LocalLightFog, _DFWorldFogExterior;
            float DistanceAt(float2 uv)
            {
                float depth=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                return distance(ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP),_WorldSpaceCameraPos);
            }
            half4 Frag(Varyings input):SV_Target
            {
                float2 uv=input.texcoord;
                half4 center=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
                if(_DFWorldFogActive<.5 || _DFWorldFogParams.x<=0) return center;
                float d=DistanceAt(uv);
                float fog=smoothstep(_DFWorldFogParams.y,max(_DFWorldFogParams.y+.01,_DFWorldFogParams.z),d)*_DFWorldFogParams.x;
                float3 total=center.rgb*2;float weight=2;
                float radius=max(0,_DFWorldFogParams.w*fog);
                // For local light, keep the eight bilinear footprints contiguous.
                // Widely spaced taps copy a distant flame into eight detached sparks.
                if (_LocalLightFog > .5 && _DFWorldFogExterior < .5) radius=radius/(1+radius);
                float2 stepUV=radius*_BlitTexture_TexelSize.xy;
                const float2 offsets[8]={float2(1,0),float2(-1,0),float2(0,1),float2(0,-1),float2(.707,.707),float2(-.707,.707),float2(.707,-.707),float2(-.707,-.707)};
                [unroll] for(int i=0;i<8;i++)
                {
                    float2 neighbor=uv+offsets[i]*stepUV;
                    float accept=step(d-max(.3,d*.04),DistanceAt(neighbor));
                    total+=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,neighbor,0).rgb*accept;weight+=accept;
                }
                float3 scattered=lerp(lerp(center.rgb,total/weight,fog),_DFWorldFogColor.rgb,fog);
                // Indoor fog loses contrast in the light without painting dark surfaces back in.
                if (_LocalLightFog > .5 && _DFWorldFogExterior < .5)
                    {
                    // At full indoor density the medium still transmits some local light.
                    // Illuminate the haze with the surface signal, never a constant backdrop.
                    float3 pool=lerp(center.rgb,total/weight,.55*fog);
                    float energy=dot(pool,float3(.2126,.7152,.0722));
                    float3 hazeTint=_DFWorldFogColor.rgb/max(.001,dot(_DFWorldFogColor.rgb,float3(.2126,.7152,.0722)));
                    scattered=lerp(center.rgb,pool*.20+energy*hazeTint*.12,fog);
                    scattered=lerp(center.rgb,scattered,smoothstep(0,.001,max(center.r,max(center.g,center.b))));
                }
                return half4(scattered,center.a);
            }
            ENDHLSL
        }
    }
}
