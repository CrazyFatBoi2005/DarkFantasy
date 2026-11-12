Shader "DarkFantasy/Reference One River"
{
 Properties { _DeepColor("Deep river",Color)=(.12,.17,.19,1) _SkyColor("Overcast reflection",Color)=(.36,.40,.41,1) _SurfaceDetail("Base stroke contrast",Range(0,1))=1 _WaveSpeed("Cycle speed",Float)=.12 _CaptureTime("Capture time (-1 runtime)",Float)=-1 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass { Tags {"LightMode"="UniversalForward"} Cull Off ZWrite On
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _DeepColor,_SkyColor;float _WaveSpeed,_CaptureTime,_SurfaceDetail;
 CBUFFER_END
 struct A{float4 positionOS:POSITION;};struct V{float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;};
 V Vert(A i){V o;o.world=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.world);return o;}
 float SurfaceStroke(float phase,float width,float footprint)
 {
  float dist=abs(frac(phase+.5)-.5);
  float feather=min(.095,max(.025,footprint*.52));
  return (1-smoothstep(max(0,width-feather),width+feather,dist))*
         (1-smoothstep(.16,.40,footprint));
 }
 half4 Frag(V i):SV_Target
 {
 float time=(_CaptureTime<0?_Time.y:_CaptureTime)*_WaveSpeed;
 float2 p=i.world.xz;
 float3 n=float3(0,1,0);
 float3 view=GetWorldSpaceNormalizeViewDir(i.world);
 Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
 float fresnel=pow(1-saturate(view.y),3);
 half3 base=lerp(_DeepColor.rgb,_SkyColor.rgb,.25+fresnel*.50);

 // Two planar stroke fields cross gently. Per-row changes break the strokes into
 // finite marks and avoid long, equally spaced stripes under the valley haze.
 float swell=dot(p,float2(.091,.016))+time*.83+sin(p.y*.32+p.x*.05)*.046;
 float ripple=dot(p,float2(.154,-.033))+time*1.17+sin(p.y*.53-p.x*.07)*.058;
 float swellWidth=fwidth(swell);
 float rippleWidth=fwidth(ripple);
 float swellBreak=smoothstep(-.26,.52,sin(p.y*.46+p.x*.12+floor(swell+.5)*1.89));
 float rippleBreak=smoothstep(.02,.69,sin(p.y*.65-p.x*.20+floor(ripple+.5)*2.23));
 float back=SurfaceStroke(swell-.18,.11,swellWidth)*swellBreak;
 float crest=SurfaceStroke(swell,.092,swellWidth)*swellBreak;
 float echo=SurfaceStroke(ripple,.068,rippleWidth)*rippleBreak;
 base=lerp(base,_DeepColor.rgb,back*.22*_SurfaceDetail);
 base=lerp(base,_SkyColor.rgb,saturate(crest*.55+echo*.24)*_SurfaceDetail);

 // The scene fog still handles distance and scattering. Keep the water material opaque
 // so it contributes the same depth as the original river surface.
 half3 colour=base*(SampleSH(n)+light.color*saturate(dot(n,light.direction))*light.shadowAttenuation*light.distanceAttenuation);
 return half4(colour,1);
 }
 ENDHLSL
 }
 }
}
