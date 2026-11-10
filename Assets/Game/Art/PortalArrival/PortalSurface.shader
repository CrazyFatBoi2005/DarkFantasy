Shader "DarkFantasy/Portal Arrival Surface" {
 Properties { _Color("Network blue",Color)=(.12,.29,.55,.65) }
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 Pass {HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 p:POSITION;float2 uv:TEXCOORD0;};struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
 CBUFFER_START(UnityPerMaterial)
 float4 _Color;
 CBUFFER_END
 V vert(A a){V o;o.p=TransformObjectToHClip(a.p.xyz);o.uv=a.uv;return o;}
 half4 frag(V i):SV_Target{float2 p=float2((i.uv.x-.5)*4.8,i.uv.y*5.55);float d=p.y<3.15?abs(p.x)-2.4:length(float2(p.x,p.y-3.15))-2.4;clip(-d);float t=_Time.y*.18;float waves=sin(p.x*4+sin(p.y*3-t)*1.2+t)+sin(p.y*5+t*2+p.x);float rim=exp(d*12);return half4(_Color.rgb*(.65+waves*.1+rim*.8),_Color.a*(.65+waves*.08)+rim*.15);}
 ENDHLSL}
 }
}
