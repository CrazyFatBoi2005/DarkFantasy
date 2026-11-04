Shader "DarkFantasy/Animated Photographic Billboard"
{
 Properties
 {
  [MainTexture] _BaseMap("Photographic frames",2D)="white"{}
  [HDR] _Tint("Tint",Color)=(1,1,1,1)
  _Colorization("Colour replacement",Range(0,1))=0
  _Intensity("Emission",Float)=1
  _Visibility("Visibility",Float)=1
  _AlphaThreshold("Remove transparent specks",Range(0,.5))=.12
  _Grid("Columns Rows FPS Loop",Vector)=(4,4,12,1)
  _Shape("Width Height BasePivot Interpolate",Vector)=(.1,.15,.08,1)
  _DistanceFog("Own fog start/end",Vector)=(3,8,0,0)
  _StartedAt("Animation start",Float)=0
 }
 SubShader
 {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Tags {"LightMode"="UniversalForward"}
   Blend SrcAlpha One
   ZWrite Off ZTest LEqual Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _Grid,_Shape,_DistanceFog,_Tint;
    float _StartedAt,_Intensity,_Visibility,_AlphaThreshold,_Colorization;
   CBUFFER_END
   struct Attributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float3 positionWS:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   Varyings Vert(Attributes v)
   {
    Varyings o=(Varyings)0;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 origin=TransformObjectToWorld(float3(0,0,0));
    float scaleX=length(TransformObjectToWorldDir(float3(1,0,0),false));
    float scaleY=length(TransformObjectToWorldDir(float3(0,1,0),false));
    // Camera-facing 2D imagery keeps a physical world position; depth tests use that position.
    float3 right=UNITY_MATRIX_I_V._m00_m10_m20;
    float3 up=UNITY_MATRIX_I_V._m01_m11_m21;
    o.positionWS=origin+right*((v.uv.x-.5)*_Shape.x*scaleX)+up*((v.uv.y-_Shape.z)*_Shape.y*scaleY);
    o.positionCS=TransformWorldToHClip(o.positionWS);o.uv=v.uv;return o;
   }
   half4 Frame(float2 uv,float frame)
   {
    float columns=max(1,_Grid.x),rows=max(1,_Grid.y);
    float2 cell=float2(fmod(frame,columns),rows-1-floor(frame/columns));
    float2 sampleUV=(cell+clamp(uv,.006,.994))/float2(columns,rows);
    half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,sampleUV);
    c.a=saturate((c.a-_AlphaThreshold)/max(.001,1-_AlphaThreshold));
    return c;
   }
   half4 Frag(Varyings i):SV_Target
   {
    float count=max(1,_Grid.x*_Grid.y),phase=max(0,(_Time.y-_StartedAt)*_Grid.z);
    phase=_Grid.w>.5?fmod(phase,count):min(phase,count-1);
    float first=floor(phase),next=_Grid.w>.5?fmod(first+1,count):min(first+1,count-1);
    half4 a=Frame(i.uv,first),b=Frame(i.uv,next);
    // Interpolate premultiplied colour to avoid dark edges between photographic frames.
    float blend=frac(phase)*_Shape.w;half alpha=lerp(a.a,b.a,blend);
    half3 rgb=lerp(a.rgb*a.a,b.rgb*b.a,blend)/max(alpha,.001);
    float luminance=dot(rgb,float3(.2126,.7152,.0722));
    float tintPeak=max(.001,max(_Tint.r,max(_Tint.g,_Tint.b)));
    float3 hue=_Tint.rgb/tintPeak;
    float3 recoloured=luminance*lerp(hue,1,smoothstep(.65,1,luminance))*tintPeak;
    rgb=lerp(rgb,recoloured,_Colorization)*_Intensity;
    float ownFog=1-smoothstep(_DistanceFog.x,max(_DistanceFog.x+.01,_DistanceFog.y),distance(i.positionWS,_WorldSpaceCameraPos));
    return half4(rgb,alpha*saturate(_Visibility)*ownFog*_Tint.a);
   }
   ENDHLSL
  }
 }
}
