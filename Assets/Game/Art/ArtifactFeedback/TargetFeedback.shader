Shader "DarkFantasy/Artifact Target Feedback"
{
 Properties{_Color("Colour",Color)=(1,1,1,1) _Width("Width in pixels",Float)=1 _Cull("Cull",Float)=1}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent"}
  Pass
  {
   Offset -1, -1
   Cull [_Cull] ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A{float4 vertex:POSITION;float3 normal:NORMAL;};struct V{float4 position:SV_POSITION;};float4 _Color;float _Width;
   V vert(A v){V o;float3 w=TransformObjectToWorld(v.vertex.xyz);o.position=TransformWorldToHClip(w);float3 n=TransformObjectToWorldNormal(v.normal);float4 p=TransformWorldToHClip(w+n);float2 direction=p.xy/max(.001,p.w)-o.position.xy/max(.001,o.position.w);direction/=max(length(direction),.001);o.position.xy+=direction*(_Width*2/_ScreenParams.xy)*o.position.w;return o;}
   half4 frag(V i):SV_Target{return _Color;}
   ENDHLSL
  }
 }
}
