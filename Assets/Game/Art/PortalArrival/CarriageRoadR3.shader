Shader "DarkFantasy/Portal Carriage Road R3" {
 Properties { _Color("Earth",Color)=(.34,.29,.21,1) }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"} Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 float4 _Color;
 struct A{float4 p:POSITION;}; struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;};
 V vert(A a){V o;o.w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.w);return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float noise(float2 p){float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);}
 half4 frag(V i):SV_Target{
 float2 p=i.w.xz;float n=noise(p*.9),large=noise(p*.23);float edge=3.05+.32*noise(float2(p.y*1.7,0));clip(edge-abs(p.x)+.18*n);
 float wander=.075*sin(p.y*.73);float width=.13+.11*noise(float2(p.y*1.1,4));float rut=exp(-pow((abs(p.x-wander)-1.55)/width,2))*(.25+.75*smoothstep(.25,.68,noise(float2(p.y*1.8,9))));float shoulder=smoothstep(1.7,3.25,abs(p.x));
 float3 col=lerp(_Color.rgb,float3(.27,.28,.22),.3+.35*large)*(.65+.65*n);col=lerp(col,col*.6,rut*(.6+.3*large));col=lerp(col,float3(.24,.25,.16),shoulder*.7);
 Light l=GetMainLight(TransformWorldToShadowCoord(i.w));float lighting=.35+.65*saturate(l.direction.y)*l.shadowAttenuation;
 return half4(col*(.5+lighting*.5)*l.color,1);
 }
 ENDHLSL
 } }
}
