Shader "Hidden/AsciiRenderer/ColdFogDiffusion"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ColdFogDiffusion"
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_UnknownMask);
            // Per-camera globals: strength, near, far, radius in fixed-canvas pixels.
            float4 _DFColdFogParams;
            float4 _DFColdFogImpact;
            float Hash(float2 p) {return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float Depth(float2 uv) {return LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);}
            half4 Frag(Varyings input):SV_Target
            {
                float2 uv=input.texcoord;
                half4 center=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
                if(_DFColdFogParams.x<=0 || _DFColdFogParams.w<=0) return center;
                float2 depthUV=uv;
                if(_DFColdFogImpact.x>0)
                {
                    float tick=floor(_DFColdFogImpact.y*13.0);
                    float band=floor(input.positionCS.y/_ScaledScreenParams.y*23.0);
                    float h=Hash(float2(band,tick));
                    float shift=(h-.5)*.13*step(.64,h)*_DFColdFogImpact.x;
                    float x=saturate(input.positionCS.x/_ScaledScreenParams.x+shift);
                    depthUV += ddx(uv)*(x*_ScaledScreenParams.x-input.positionCS.x);
                }
                float depth=Depth(depthUV);
                if(depth>=_ProjectionParams.z*.999) return center;
                if(SAMPLE_TEXTURE2D(_UnknownMask,sampler_PointClamp,depthUV).a>.5) return center;
                float fog=smoothstep(_DFColdFogParams.y,max(_DFColdFogParams.y+.01,_DFColdFogParams.z),depth)*_DFColdFogParams.x;
                if(fog<.01) return center;
                float2 stepUV=(1.0/max(_ScaledScreenParams.xy,1.0))*(_DFColdFogParams.w*fog);
                const float2 offsets[8]={float2(1,0),float2(-1,0),float2(0,1),float2(0,-1),float2(.707,.707),float2(-.707,.707),float2(.707,-.707),float2(-.707,-.707)};
                float3 total=center.rgb*2; float weight=2;
                [unroll] for(int i=0;i<8;i++)
                {
                    float2 offset=offsets[i]*stepUV;
                    float2 sampleDepthUV=depthUV+offset;
                    float neighborDepth=Depth(sampleDepthUV);
                    // Fade distant outlines inward without smearing foreground objects or hints.
                    float accept=step(depth-max(.3,depth*.04),neighborDepth);
                    accept*=1-step(.5,SAMPLE_TEXTURE2D(_UnknownMask,sampler_PointClamp,sampleDepthUV).a);
                    total+=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv+offset,0).rgb*accept;
                    weight+=accept;
                }
                return half4(lerp(center.rgb,total/weight,fog),center.a);
            }
            ENDHLSL
        }
    }
}
