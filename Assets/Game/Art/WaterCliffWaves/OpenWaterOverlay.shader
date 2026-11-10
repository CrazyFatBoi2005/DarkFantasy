Shader "DarkFantasy/Open Water Overlay"
{
 Properties
 {
  _Masks("Seamless variation masks",2D)="gray" {}
  _FoamColor("Ash foam reflectance",Color)=(.72,.73,.67,1)
  _RippleColor("Ripple reflectance",Color)=(.27,.29,.29,1)
  _Opacity("Overlay opacity",Range(0,1))=.75
  _FoamAmount("Broken crest coverage",Range(0,1))=.8
  _RippleAmount("Fine ripple strength",Range(0,1))=.23
  _Scale("World pattern scale",Range(.2,3))=1
  _Speed("Motion speed",Range(0,2))=1
  _Warp("Crest irregularity",Range(0,4))=1.7
  _FadeStart("Distance fade start",Float)=140
  _FadeEnd("Distance fade end",Float)=330
  _CaptureTime("Capture time (-1 runtime)",Float)=-1
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30"}
  Pass
  {
   Tags {"LightMode"="UniversalForward"}
   Blend One OneMinusSrcAlpha
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Masks); SAMPLER(sampler_Masks);
   CBUFFER_START(UnityPerMaterial)
   half4 _FoamColor,_RippleColor;
   float _Opacity,_FoamAmount,_RippleAmount,_Scale,_Speed,_Warp,_FadeStart,_FadeEnd,_CaptureTime;
   CBUFFER_END
   float4 _DFWorldFogParams,_DFWorldFogColor;
   float _DFWorldFogActive;
   struct A {float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
   struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;float fog:TEXCOORD2;};
   V Vert(A i)
   {
    V o;o.world=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.world);
    o.uv=i.uv;o.fog=ComputeFogFactor(o.positionCS.z);return o;
   }
   half4 Frag(V i):SV_Target
   {
    float t=(_CaptureTime<0?_Time.y:_CaptureTime)*_Speed;
    float2 p=i.world.xz*_Scale;
    // Incommensurate world scales and drift rates avoid a short shared restart or a grid of stamps.
    half4 broad=SAMPLE_TEXTURE2D(_Masks,sampler_Masks,p*.0067+float2(t*.00031,-t*.00023));
    float2 warped=p+_Warp*(broad.rg-.5)*7;
    half4 a=SAMPLE_TEXTURE2D(_Masks,sampler_Masks,warped*float2(.027,.019)+float2(-t*.0023,t*.0007));
    float2 rotated=float2(warped.x*.81+warped.y*.59,-warped.x*.59+warped.y*.81);
    half4 b=SAMPLE_TEXTURE2D(_Masks,sampler_Masks,rotated*float2(.017,.031)+float2(t*.0011,-t*.0017)+.371);
    half4 fine=SAMPLE_TEXTURE2D(_Masks,sampler_Masks,p*float2(.109,.073)+float2(-t*.0041,t*.0029));
    float phase=warped.x*.59+warped.y*.11-t*.47+(a.r-.5)*3.1;
    float phaseB=warped.x*.37+warped.y*.055-t*.293+(b.g-.5)*4.3;
    float ridge=abs(sin(phase));
    float ridgeB=abs(sin(phaseB));
    float width=max(fwidth(phase)*.75,.025);
    // Short masks break each crest into local brush marks, rather than a second crossing wave grid.
    float patches=smoothstep(.45,.60,fine.b);
    float patchesB=smoothstep(.48,.64,fine.g);
    float strokeWidth=lerp(.055,.16,smoothstep(.33,.68,fine.r));
    float crest=(1-smoothstep(strokeWidth,strokeWidth+width,ridge))*smoothstep(.43,.65,a.g*.65+b.r*.35+broad.b*.1)*patches;
    crest+=(1-smoothstep(strokeWidth*.7,strokeWidth*.7+width,ridgeB))*smoothstep(.46,.67,b.b*.65+a.r*.35+broad.g*.1)*patchesB*.24;
    // Mip filtering and derivative-based widths soften distant lines instead of sparkling.
    float ripplePhase=p.x*2.9+p.y*.71-t*.83+fine.r*4;
    float rippleAA=max(fwidth(ripplePhase),.09);
    float ripples=(1-smoothstep(.12,.12+rippleAA,abs(sin(ripplePhase))))*smoothstep(.38,.7,fine.g)*.6;
    float foam=saturate(crest)*_FoamAmount;
    float ripple=ripples*_RippleAmount;
    float dist=distance(i.world,GetCameraPositionWS());
    float edge=smoothstep(0,8,i.uv.x)*smoothstep(0,10,i.uv.y)*(1-smoothstep(370,390,i.uv.y));
    float alpha=saturate(foam+ripple)*_Opacity*edge*(1-smoothstep(_FadeStart,max(_FadeStart+1,_FadeEnd),dist));
    clip(alpha-.002);
    half3 albedo=lerp(_RippleColor.rgb,_FoamColor.rgb,foam/max(.001,foam+ripple));
    Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
    half3 lit=albedo*(SampleSH(half3(0,1,0))*lerp(1.7,3.0,foam/max(.001,foam+ripple))+light.color*saturate(light.direction.y)*light.shadowAttenuation*light.distanceAttenuation);
    if(_DFWorldFogActive>.5 && _DFWorldFogParams.x>0)
    {
     float fog=smoothstep(_DFWorldFogParams.y,max(_DFWorldFogParams.y+.01,_DFWorldFogParams.z),dist)*_DFWorldFogParams.x;
     lit=lerp(lit,_DFWorldFogColor.rgb,saturate(fog));
    }
    else lit=MixFog(lit,i.fog);
    return half4(lit*alpha,alpha);
   }
   ENDHLSL
  }
 }
}
