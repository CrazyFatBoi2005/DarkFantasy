Shader "DarkFantasy/Meadow Shared Wind"
{
 Properties
 {
  _BaseColor("Ash green",Color)=(.26,.30,.23,1)
  [NoScaleOffset] _GrassSilhouette("Grass silhouette",2D)="white"{}
  _UseCards("Use cutout cards",Float)=0
  [NoScaleOffset] _ConveyorBladeAlbedo("Conveyor oxide blade albedo",2D)="white"{}
  _UseConveyorBladeAlbedo("Paint tall Conveyor blades",Float)=0
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Cull Off
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  #include "../../Rendering/Readable/FranksConveyorInk.hlsl"
  TEXTURE2D(_GrassSilhouette); SAMPLER(sampler_GrassSilhouette);
  TEXTURE2D(_ConveyorBladeAlbedo); SAMPLER(sampler_ConveyorBladeAlbedo);
  CBUFFER_START(UnityPerMaterial)
  half4 _BaseColor;
  float _UseCards;
  float _UseConveyorBladeAlbedo;
  CBUFFER_END
  float4 _DFWindField,_DFWindGust,_DFWindDetail;
  struct A { float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 root:TEXCOORD0;float2 silhouette:TEXCOORD1;half4 color:COLOR; };
  struct V { float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;float h:TEXCOORD2;float fog:TEXCOORD3;float2 silhouette:TEXCOORD4;float3 paintPosition:TEXCOORD5;half4 color:COLOR; };
  V Vert(A i)
  {
   V o;float3 p=TransformObjectToWorld(i.positionOS.xyz);float h=saturate((p.y-i.root.x)/max(.05,i.root.y));
   o.paintPosition=float3(p.xz,i.root.y);
   #if !defined(DF_WIND_BYPASS)
   float time=_DFWindGust.w>=0?_DFWindGust.w:_Time.y;float travel=dot(p.xz,_DFWindField.xy)*_DFWindGust.z;
   float primary=.5+.5*sin(time*_DFWindGust.x-travel);float pressure=.15+.85*lerp(.5,primary,_DFWindGust.y);
   float bend=h*h*i.root.y*(.10+.35*pressure*_DFWindField.z)*_DFWindField.w;
   float flutter=sin(time*5.5+dot(p.xz,float2(1.3,1.7)))*.025*h*_DFWindField.z*_DFWindField.w;
   p.xz+=_DFWindField.xy*bend+float2(-_DFWindField.y,_DFWindField.x)*flutter;p.y-=.08*bend;
   #endif
   o.silhouette=i.silhouette;o.color=i.color;o.world=p;o.positionCS=TransformWorldToHClip(p);o.normal=TransformObjectToWorldNormal(i.normalOS);o.h=h;o.fog=ComputeFogFactor(o.positionCS.z);return o;
  }
  void ClipGrass(V i)
  {
   if(_UseCards>.5)clip(SAMPLE_TEXTURE2D(_GrassSilhouette,sampler_GrassSilhouette,i.silhouette).a-.45);
  }
  half4 Frag(V i):SV_Target
  {
   ClipGrass(i);
   InputData d=(InputData)0;d.positionWS=i.world;d.normalWS=normalize(i.normal);d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);d.shadowCoord=TransformWorldToShadowCoord(i.world);d.bakedGI=SampleSH(d.normalWS);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);d.shadowMask=1;
   SurfaceData s=(SurfaceData)0;float variation=.86+.14*sin(i.world.x*1.7+i.world.z*.9);s.albedo=_BaseColor.rgb*i.color.rgb*variation*lerp(.70,1.0,i.h);s.alpha=1;s.occlusion=1;s.smoothness=.08;s.normalTS=float3(0,0,1);
   bool conceptMeadow = ConveyorUsesConceptInk();
   if (conceptMeadow && _UseCards > .5 && _UseConveyorBladeAlbedo > .5)
   {
    // Card UV0 stores the actual tuft height in metres. Keep low growth and blade roots green.
    float tall = smoothstep(.29, .415, i.paintPosition.z);
    float upper = smoothstep(.16, .64, i.h);
    float patch = smoothstep(.19, .62, ConveyorInkNoise(i.paintPosition.xy * .79 + 23.2));
    float coverage = saturate(tall * upper * patch * 1.24);
    float2 bladeUV = float2(frac(i.silhouette.x * 4), i.h);
    half3 painted = SAMPLE_TEXTURE2D(_ConveyorBladeAlbedo, sampler_ConveyorBladeAlbedo, bladeUV).rgb;
    s.albedo = lerp(s.albedo, painted * variation, coverage);
   }
   half4 color = UniversalFragmentPBR(d, s);
   if (conceptMeadow)
    color.rgb *= .82 / (1 + max(color.r, max(color.g, color.b)) * .38);
   color.rgb = MixFog(color.rgb, i.fog);
   return color;
  }
  half Depth(V i):SV_Target{ClipGrass(i);return i.positionCS.z;}
  // Use the identical deformed blade positions in all passes. Shadow bias and
  // clamping follow the installed URP ShadowCasterPass, including point lights.
  float3 _LightDirection, _LightPosition;
  V ShadowVert(A i)
  {
   V o=Vert(i);
   #if _CASTING_PUNCTUAL_LIGHT_SHADOW
   float3 lightDirectionWS=normalize(_LightPosition-o.world);
   #else
   float3 lightDirectionWS=_LightDirection;
   #endif
   o.positionCS=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.world,normalize(o.normal),lightDirectionWS)));
   return o;
  }
  half4 ShadowFrag(V i):SV_Target{ClipGrass(i);return 0;}
  ENDHLSL
  Pass
  {
   Name "ForwardLit" Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma multi_compile _ DF_WIND_BYPASS
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #pragma multi_compile_fog
   ENDHLSL
  }
  Pass
  {
   Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"} ZWrite On ZTest LEqual ColorMask 0
   HLSLPROGRAM
   #pragma vertex ShadowVert
   #pragma multi_compile _ DF_WIND_BYPASS
   #pragma fragment ShadowFrag
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   ENDHLSL
  }
  Pass
  {
   Name "DepthOnly" Tags {"LightMode"="DepthOnly"} ZWrite On ColorMask R
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma multi_compile _ DF_WIND_BYPASS
   #pragma fragment Depth
   ENDHLSL
  }
 }
}
