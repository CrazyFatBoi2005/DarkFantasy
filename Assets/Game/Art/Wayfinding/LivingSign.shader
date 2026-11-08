Shader "DarkFantasy/Living Wayfinding"
{
 Properties {
  _Color("Magic blue", Color)=(.12,.32,.67,1)
  _Glow("Emission",Range(0,3))=1.65
  _Opacity("Opacity",Range(0,1))=.7
  _Speed("Flow speed",Range(0,2))=.3
  [HideInInspector] _CaptureTime("Capture time",Float)=-1
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Blend SrcAlpha OneMinusSrcAlpha
  ZWrite Off Cull Off
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A {float4 positionOS:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR;};
   struct V {float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR;};
   CBUFFER_START(UnityPerMaterial)
   float4 _Color; float _Glow, _Opacity, _Speed, _CaptureTime;
   CBUFFER_END
   float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float noise(float2 p){float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);}
   float fbm(float2 p){return noise(p)*.57+noise(p*2.03+7.4)*.28+noise(p*4.1+13.1)*.15;}
   V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;o.color=a.color;return o;}
   half4 frag(V i):SV_Target {
    float t=(_CaptureTime>=0?_CaptureTime:_Time.y)*_Speed;
    float x=i.uv.x,y=(i.uv.y-.5)*2, phase=i.color.r*7;
    float2 flow=float2(x*4.4-t*.28,y*2.2+phase);
    float n=fbm(flow+float2(fbm(flow+3.7),fbm(flow-2.4))*.95);
    // Unequal tail and long converging head, rather than a symmetrical ellipse.
    float env=(.48+.52*smoothstep(.02,.28,x))*(1-smoothstep(.63,.985,x));
    float2 curlDelta=float2((x-.39)*3,y-.12);
    float twist=2.1*exp(-dot(curlDelta,curlDelta)*3.3)*sin(t*.3+phase+1);
    float curledY=sin(twist)*curlDelta.x+cos(twist)*curlDelta.y+.12;
    float warp=(n-.5)*.48*env;
    float folds=0, halo=0;
    for(int k=0;k<4;k++) {
     float f=k;
     float bend=sin(x*(5.2+f*.65)-t*(.5+f*.11)+f*2.3+phase)*.16;
     float center=env*((f-1.5)*.28+bend)+warp;
     float width=(.12+.055*sin(x*7+t*.4+f+phase))*max(.12,env);
     float d=(curledY-center)/max(.015,width);
     float grainValue=fbm(flow*float2(2.2,3.1)+f*3.9);
     float broken=smoothstep(.22,.69,grainValue);
     float sheet=exp(-d*d*1.5)*(.22+.78*broken);
     // A folded lit lip and a diffuse interior give volume without wire contours.
     float lip=exp(-pow((d-.44)*3.1,2))*.4*broken;
     folds+=sheet*.46+lip*.65;
     halo+=exp(-d*d*.19)*.065*broken;
    }
    float ends=smoothstep(.02,.19,x+(n-.5)*.12)*(1-smoothstep(.965,1,x));
    float textPocket=1-.35*exp(-y*y/.06)*(1-smoothstep(.7,.86,x));
    float tailDissolve=smoothstep(.12,.28,x);
    float alpha=saturate(folds+halo)*ends*_Opacity*i.color.a*textPocket*tailDissolve*.60;
    float luminance=.52+folds*1.3+n*.35;
    float3 col=_Color.rgb*(luminance+_Glow*.65);
    col+=float3(.18,.34,.49)*pow(saturate(folds-.25),2)*_Glow;
    return half4(col,alpha);
   }
   ENDHLSL
  }
 }
}
