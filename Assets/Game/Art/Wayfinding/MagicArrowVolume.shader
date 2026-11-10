Shader "DarkFantasy/Magic Arrow Volume"
{
 Properties {
  _Color("Magic body",Color)=(.055,.18,.36,1)
  [HideInInspector] _CaptureTime("Capture time",Float)=-1
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent"}
  Blend SrcAlpha OneMinusSrcAlpha
  ZWrite Off Cull Back
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
   struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;float3 normalWS:TEXCOORD1;float3 local:TEXCOORD2;float2 uv:TEXCOORD3;};
   CBUFFER_START(UnityPerMaterial)
   float4 _Color;float _CaptureTime;
   CBUFFER_END
   float hash(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
   float noise(float3 p){float3 a=floor(p),b=frac(p);b=b*b*(3-2*b);
    return lerp(lerp(lerp(hash(a),hash(a+float3(1,0,0)),b.x),lerp(hash(a+float3(0,1,0)),hash(a+float3(1,1,0)),b.x),b.y),
    lerp(lerp(hash(a+float3(0,0,1)),hash(a+float3(1,0,1)),b.x),lerp(hash(a+float3(0,1,1)),hash(a+1),b.x),b.y),b.z);}
   V vert(A a){V o;float t=(_CaptureTime>=0?_CaptureTime:_Time.y);
    float amplitude=.018*sin(a.uv.x*3.14159);
    a.positionOS.xyz+=a.normalOS*amplitude*sin(a.positionOS.x*4-t*.8+a.positionOS.y*3);
    o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.positionWS=TransformObjectToWorld(a.positionOS.xyz);
    o.normalWS=TransformObjectToWorldNormal(a.normalOS);o.local=a.positionOS.xyz;o.uv=a.uv;return o;}
   half4 frag(V i):SV_Target {
    float t=(_CaptureTime>=0?_CaptureTime:_Time.y)*.22;
    float3 p=i.local*float3(1.4,3,3)+float3(-t,t*.24,0);
    float n=noise(p+noise(p*1.7)*.6)*.7+noise(p*2.1+4)*.3;
    float rim=pow(1-saturate(abs(dot(normalize(i.normalWS),normalize(GetWorldSpaceViewDir(i.positionWS))))),1.5);
    float top=saturate(dot(normalize(i.normalWS),normalize(float3(-.2,.8,-.5))))*.16;
    float3 color=_Color.rgb*(.62+n*.65+top+rim*.45);
    float flow=smoothstep(.60,.85,n)*.3;
    color+=float3(.07,.19,.30)*flow;
    return half4(color,.78+n*.16-rim*.17);
   }
   ENDHLSL
  }
 }
}
