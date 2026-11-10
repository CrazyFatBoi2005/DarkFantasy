Shader "DarkFantasy/Magic Inscription"
{
 Properties {
  _MainTex("Font Atlas",2D)="white"{}
  _FaceColor("Face",Color)=(.4,.65,1,1)
  _OutlineColor("Separation",Color)=(.01,.025,.06,1)
  _OutlineWidth("Outline",Range(0,.2))=.025
  _OutlineSoftness("Edge softness",Float)=0
  _GlowOffset("Glow offset",Float)=0
  _GlowOuter("Halo extent",Range(0,.45))=.23
  _GlowInner("Inner glow",Float)=.03
  _GlowPower("Halo power",Float)=.65
  _ScaleRatioB("Ratio B",Float)=1
  _FaceDilate("Weight",Range(-.1,.1))=.015
  _GlowColor("Halo",Color)=(.12,.32,.8,.6)
  _GradientScale("Gradient scale",Float)=15
  _TextureWidth("Atlas width",Float)=1024
  _TextureHeight("Atlas height",Float)=1024
  _WeightNormal("Normal weight",Float)=0
  _WeightBold("Bold weight",Float)=.5
  _ScaleRatioA("Ratio A",Float)=1
  _ScaleX("Scale X",Float)=1
  _ScaleY("Scale Y",Float)=1
  _CullMode("Cull",Float)=2
 }
 SubShader {
  Tags {"Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull [_CullMode]
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
   float4 _FaceColor,_OutlineColor,_GlowColor;float _FaceDilate,_OutlineWidth,_GlowOuter;
   CBUFFER_END
   struct A {float4 positionOS:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
   struct V {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
   V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;o.color=a.color;return o;}
   half4 frag(V i):SV_Target {
    float d=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
    float edge=.5-_FaceDilate,aa=max(.008,fwidth(d)*.65);
    float face=smoothstep(edge-aa,edge+aa,d);
    float outline=smoothstep(edge-_OutlineWidth-aa,edge-_OutlineWidth+aa,d);
    float halo=smoothstep(max(.15,edge-_GlowOuter),edge,d)*.32*_GlowColor.a;
    float alpha=max(outline,halo)*i.color.a;
    float3 col=lerp(_GlowColor.rgb,_OutlineColor.rgb,outline);
    col=lerp(col,_FaceColor.rgb,face);
    return half4(col,alpha);
   }
   ENDHLSL
  }
 }
}
