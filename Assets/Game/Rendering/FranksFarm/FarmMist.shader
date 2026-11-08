Shader "Hidden/DarkFantasy/FarmMist"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _DFWorldFogParams, _DFWorldFogColor;
            float _DFWorldFogActive;
            half4 Frag(Varyings input):SV_Target
            {
                float2 uv=input.texcoord;
                half4 source=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv);
                if(_DFWorldFogActive<.5)return source;
                float depth=SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                bool sky=depth<.00001;
                #else
                bool sky=depth>.99999;
                depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 world=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                float3 ray=world-_WorldSpaceCameraPos;
                float d=length(ray);
                // Exterior mist must not light the unlit rooms through a constant full-screen tint.
                float insideX=(1-smoothstep(21.5,22.5,abs(_WorldSpaceCameraPos.x)));
                float insideZ=smoothstep(-.3,.8,_WorldSpaceCameraPos.z)*(1-smoothstep(23.5,24.5,_WorldSpaceCameraPos.z));
                float surfaceInside=(abs(world.x)<22.5 && world.z>-.3 && world.z<24.5)?1:0;
                float outside=1-insideX*insideZ*surfaceInside;
                float fog=smoothstep(_DFWorldFogParams.y,_DFWorldFogParams.z,d)*_DFWorldFogParams.x;
                float low=exp(-max(0,world.y)*.38);
                float drift=.5+.5*sin(world.x*.11+world.z*.07+_Time.y*.06);
                fog=saturate(fog+low*drift*.15*smoothstep(3,25,d));
                // Fade photographed terrain into the horizon but retain the upper sky and moon.
                if(sky)fog=lerp(.03,.78,pow(saturate(1-abs(normalize(ray).y)*4),3));
                return half4(lerp(source.rgb,_DFWorldFogColor.rgb,fog*outside),source.a);
            }
            ENDHLSL
        }
    }
}
