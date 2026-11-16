Shader "DarkFantasy/Head Binding Threads"
{
 Properties { _Tint("Tint",Color)=(.12,.72,.76,1) _Glow("Glow",Float)=1.15 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "RenderType"="Transparent"}
 Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 struct A{float4 position:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
 struct V{float4 position:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint,_HeadBoundsMin,_HeadBoundsMax;
 float _Glow,_VisualTime,_Dissolve,_Seed,_Reach,_ParticleMode,_Scatter;
 CBUFFER_END
 V vert(A i){V o;o.position=TransformObjectToHClip(i.position.xyz);o.uv=i.uv;o.color=i.color;return o;}
 half4 frag(V i):SV_Target{
 float raw=SampleSceneDepth(i.position.xy/_ScaledScreenParams.xy);
 #if !UNITY_REVERSED_Z
 raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
 #endif
 float3 opaque=ComputeWorldSpacePosition(i.position.xy/_ScaledScreenParams.xy,raw,UNITY_MATRIX_I_VP);
 // Attached strands use real depth occlusion: a silhouette-wide veto cuts their contact off.
 // Free motes still stay off the face; strand geometry terminates inside the cranium.
 if(_ParticleMode>.5&&all(opaque>=_HeadBoundsMin.xyz-.001)&&all(opaque<=_HeadBoundsMax.xyz+.001))return 0;
 if(_ParticleMode>.5){
  float2 q=i.uv*2-1;float r=dot(q,q);
  float alpha=(exp(-r*18)*.9+exp(-r*4)*.2)*saturate(1-r)*i.color.a;
  return half4(i.color.rgb*alpha*_Glow,alpha);
 }
 float edge=abs(i.uv.y*2-1);
 float core=exp(-edge*edge*22);
 float veil=pow(saturate(1-edge),2)*.24;
 float flow=.9+.1*sin(i.uv.x*21-_VisualTime*3+_Seed);
 float fragments=.5+.3*sin(i.uv.x*47+_Seed)+.2*sin(i.uv.x*89-_VisualTime);
 float dissolve=smoothstep(_Dissolve-.1,_Dissolve+.18,fragments)*(1-_Dissolve);
 float tips=smoothstep(0,.025,i.uv.x)*lerp(1,smoothstep(1,.7,i.uv.x),_Reach);
 float scattering=lerp(1,.12+.65*smoothstep(.25,.65,fragments),_Scatter)*lerp(1,.35,_Scatter);
 float alpha=saturate((core*.75+veil)*flow*dissolve*tips*scattering*_Tint.a);
 // Continuous black-to-selected-color gradient, without neighbouring hue accents.
 float level=pow(saturate(.5+.5*sin(i.uv.x*7-_VisualTime*.8+_Seed*.025)),1.25);
 float sparkle=pow(saturate(.5+.5*sin(i.uv.x*37-_VisualTime*3.2+_Seed)),40);
 sparkle*=smoothstep(.88,1,.5+.5*sin(_VisualTime*.9+_Seed))*core;
 float3 color=lerp(_Tint.rgb*level,float3(1,1,1),sparkle);
 return half4(color*alpha*_Glow*1.65,alpha);
 }
 ENDHLSL
 }
 }
}
