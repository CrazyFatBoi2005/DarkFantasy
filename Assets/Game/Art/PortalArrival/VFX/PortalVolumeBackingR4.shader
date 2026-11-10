Shader "DarkFantasy/Portal Opaque Backing R4"
{
 Properties{_Color("Deep opaque cloud interior",Color)=(.018,.031,.048,1)}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  CBUFFER_START(UnityPerMaterial)
  float4 _Color;
  CBUFFER_END
  struct A{float4 positionOS:POSITION;};
  struct V{float4 positionCS:SV_POSITION;};
  V Vert(A i){V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);return o;}
  ENDHLSL
  Pass
  {
   Tags{"LightMode"="UniversalForward"} ZWrite On Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   half4 Frag(V i):SV_Target{return half4(_Color.rgb,1);}
   ENDHLSL
  }
  Pass
  {
   Tags{"LightMode"="DepthOnly"} ZWrite On Cull Off ColorMask 0
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   half4 Frag(V i):SV_Target{return 0;}
   ENDHLSL
  }
 }
}
