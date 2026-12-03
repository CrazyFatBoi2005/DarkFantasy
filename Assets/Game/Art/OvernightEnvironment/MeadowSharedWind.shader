Shader "DarkFantasy/Meadow Shared Wind"
{
 Properties
 {
  _BaseColor("Ash green",Color)=(.26,.30,.23,1)
  [NoScaleOffset] _GrassSilhouette("Grass silhouette",2D)="white"{}
  _UseCards("Use cutout cards",Float)=0
  [NoScaleOffset] _ConveyorBladeAlbedo("Conveyor blade albedo and silhouette",2D)="white"{}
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
  half3 ClipGrass(V i, out half coverage)
  {
   coverage = 0;
   if (_UseCards <= .5)
    return 0;

   bool conceptCards = ConveyorUsesConceptInk() && _UseConveyorBladeAlbedo > .5;
   // Vertex alpha below .5 reserves the added verge cards for F6 and varies their pigment.
   bool accentTuft = _UseConveyorBladeAlbedo > .5 && i.color.a < .5;
   if (accentTuft && !conceptCards)
    clip(-1);

   half alpha = SAMPLE_TEXTURE2D(_GrassSilhouette, sampler_GrassSilhouette, i.silhouette).a;
   half4 paintedBlade = 0;
   if (conceptCards)
   {
    // UV0 provides the tuft's height in metres. The pre-wind position keeps the pigment on the leaves.
    float tall = smoothstep(.29, .41, i.paintPosition.z);
    float patch = smoothstep(.14, .55, ConveyorInkNoise(i.paintPosition.xy * .79 + 23.2));
    float fullTuft = tall * (accentTuft ? lerp(1.0, .68, i.color.a * 2) : patch);
    float tile = i.silhouette.x * 4;
    float bladeU = lerp(frac(tile), 1 - frac(tile), fmod(floor(tile), 2));
    paintedBlade = SAMPLE_TEXTURE2D(_ConveyorBladeAlbedo, sampler_ConveyorBladeAlbedo, float2(bladeU, i.h));

    // Extra stems fill out the upper silhouettes in the same patches that carry red.
    float upper = smoothstep(.14, .62, i.h);
    float density = smoothstep(.27, .76, fullTuft) * smoothstep(.17, .35, i.h);
    alpha = max(alpha, paintedBlade.a * density);
    coverage = saturate(fullTuft * upper * 1.32);
   }
   clip(alpha - .45);
   return paintedBlade.rgb;
  }

  half4 Frag(V i):SV_Target
  {
   half coverage;
   half3 painted = ClipGrass(i, coverage);
   InputData d=(InputData)0;d.positionWS=i.world;d.normalWS=normalize(i.normal);d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);d.shadowCoord=TransformWorldToShadowCoord(i.world);d.bakedGI=SampleSH(d.normalWS);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);d.shadowMask=1;
   SurfaceData s=(SurfaceData)0;float variation=.86+.14*sin(i.world.x*1.7+i.world.z*.9);s.albedo=_BaseColor.rgb*i.color.rgb*variation*lerp(.70,1.0,i.h);s.alpha=1;s.occlusion=1;s.smoothness=.08;s.normalTS=float3(0,0,1);
   s.albedo = lerp(s.albedo, painted * variation, coverage);
   half4 color = UniversalFragmentPBR(d, s);
   if (ConveyorUsesConceptInk())
   {
    half lightLevel = dot(color.rgb, half3(.2126, .7152, .0722));
    // A small fill keeps fully painted stems legible under the canopy.
    color.rgb += painted * (.022 * coverage * (1 - smoothstep(.035, .14, lightLevel)));
    color.rgb *= .82 / (1 + max(color.r, max(color.g, color.b)) * .38);
   }
   color.rgb = MixFog(color.rgb, i.fog);
   return color;
  }
  half Depth(V i):SV_Target{half coverage;ClipGrass(i,coverage);return i.positionCS.z;}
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
  half4 ShadowFrag(V i):SV_Target{half coverage;ClipGrass(i,coverage);return 0;}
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
