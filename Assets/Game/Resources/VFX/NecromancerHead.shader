Shader "DarkFantasy/Necromancer Head Volume"
{
 Properties {_Tint("Tint",Color)=(.18,.68,.85,1) _Density("Density",Range(.1,3))=.85 _Glow("Glow",Range(0,4))=1.3 _Speed("Flow",Range(0,2))=.45 _Haze("Background mist",Range(0,.1))=.025 _CaptureTime("Capture time",Float)=-1}
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Blend One OneMinusSrcAlpha ZWrite Off Cull Back
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.5
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 struct A{float4 vertex:POSITION;};struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;};
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint;float4 _HeadBoundsMin,_HeadBoundsMax;float _Density,_Glow,_Speed,_CaptureTime,_HeadCeiling,_Haze;
 CBUFFER_END
 V vert(A i){V o;o.world=TransformObjectToWorld(i.vertex.xyz);o.pos=TransformWorldToHClip(o.world);return o;}
 float hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
 float noise(float3 p){float3 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(lerp(hash(a),hash(a+float3(1,0,0)),f.x),lerp(hash(a+float3(0,1,0)),hash(a+float3(1,1,0)),f.x),f.y),lerp(lerp(hash(a+float3(0,0,1)),hash(a+float3(1,0,1)),f.x),lerp(hash(a+float3(0,1,1)),hash(a+1),f.x),f.y),f.z);}
 half4 frag(V i):SV_Target {
 float3 origin=TransformWorldToObject(GetCameraPositionWS());float3 dir=normalize(TransformWorldToObject(i.world)-origin);
 if(unity_OrthoParams.w>0){dir=normalize(TransformWorldToObjectDir(-UNITY_MATRIX_V[2].xyz));origin=TransformWorldToObject(i.world)-dir*2;}
 float3 safeDir=dir+step(abs(dir),.00001)*.00001;
 float3 a=(-.5-origin)/safeDir,b=(.5-origin)/safeDir;
 float3 lo=min(a,b),hi=max(a,b);float enter=max(0,max(lo.x,max(lo.y,lo.z))),leave=min(hi.x,min(hi.y,hi.z));
 if(leave<=enter)discard;
 // Folded emissive membranes in a sparse volume, rather than a filled smoke blob.
 int samples=_Density>0?96:16;
 float stepSize=(leave-enter)/samples;float t=(_CaptureTime<0?_Time.y:_CaptureTime)*_Speed;
 float alpha=0;float3 light=0;
 float rawDepth=SampleSceneDepth(i.pos.xy/_ScaledScreenParams.xy);
 // Protect the actual opaque head silhouette even when the camera looks upward.
 float reconstructionDepth=rawDepth;
 #if !UNITY_REVERSED_Z
 reconstructionDepth=lerp(UNITY_NEAR_CLIP_VALUE,1,reconstructionDepth);
 #endif
 float3 opaqueWorld=ComputeWorldSpacePosition(i.pos.xy/_ScaledScreenParams.xy,reconstructionDepth,UNITY_MATRIX_I_VP);
 if(all(opaqueWorld>=_HeadBoundsMin.xyz-.003)&&all(opaqueWorld<=_HeadBoundsMax.xyz+.003))return 0;
 float depth=LinearEyeDepth(rawDepth,_ZBufferParams);
 if(unity_OrthoParams.w>0){
 #if UNITY_REVERSED_Z
 rawDepth=1-rawDepth;
 #endif
 depth=lerp(_ProjectionParams.y,_ProjectionParams.z,rawDepth);
 }
 for(int s=0;s<samples;s++){
  float3 p=origin+dir*(enter+(s+.5)*stepSize);
  float3 world=TransformObjectToWorld(p);
  float separation=depth+TransformWorldToView(world).z;
  if(separation<=0)break;
  // Independent rising plumes: empty space between paths, not a stretched common sheet.
  float u=p.y+.5;
  float3 adv=p*float3(9,4,9)+float3(t*.12,-t*.7,t*.17);
  float3 warp=float3(noise(adv),noise(adv+13.7),noise(adv+27.3))-.5;
  float fine=noise(adv*2.15+warp*1.7);
  float filaments=noise(p*float3(48,17,48)+float3(0,-t*1.5,0)+warp*3);
  float mass=0;
  float central=0;
  for(int stream=0;stream<(_Density>0?7:0);stream++){
   float k=stream;
   float phase=k*2.399;
   float branch=step(2.5,k);
   float reach=branch*(.20+.055*sin(k*3.1));
   float curl=u*4.8+phase+t*(.2+k*.025);
   float excursion=.15+u*.85;
   float2 axis=float2(cos(phase),sin(phase));
   float2 tangent=float2(-axis.y,axis.x);
   float2 path=axis*reach*excursion+tangent*branch*sin(curl)*.06;
   path+=float2(sin(u*5.5+t*.35+phase),cos(u*6-t*.24+phase))*lerp(.075,.035,branch);
   float2 d=p.xz-path-warp.xz*(.085+branch*.035);
   float spread=lerp(.032,.022,branch)*( .8+.35*sin(u*9+phase-t*.6));
   float r=length(d)/spread;
   float footprint=max(.06,abs(dot(d,dir.xz))/max(.0001,length(d)*spread)*stepSize*1.4);
   float shell=(smoothstep(-.6,.6,r-.65+footprint)-smoothstep(-.6,.6,r-.65-footprint))*.4/footprint;
   float profile=shell*.75+exp(-r*r)*.2;
   float localNoise=noise(adv*1.6+float3(k*7.1,0,k*3.7));
   float folds=smoothstep(.32,.68,localNoise*.65+fine*.35);
   float along=smoothstep(.06,.25,u)*smoothstep(1,.72+branch*.16,u);
   along*=smoothstep(0,.025,_HeadCeiling+branch*.055-world.y);
   float breakup=lerp(1,smoothstep(.20,.53,noise(float3(u*5-t*.32,k*4.7,1))),branch);
   float filamentMask=smoothstep(.29,.70,filaments*.65+fine*.35);
   float plume=profile*along*(.015+folds*(.35+filamentMask*.65)*2.2)*breakup;
   mass+=plume*lerp(.65,.30,branch);
   central+=plume*(1-branch);
  }
  float edge=smoothstep(.5,.44,max(abs(p.x),abs(p.z)));
  float density=mass*edge*_Density*saturate(separation*70);
  float opacity=1-exp(-density*stepSize*9);
  float hot=saturate(central*.6)*fine;
  float3 hue=lerp(_Tint.rgb,_Tint.rgb*.7+float3(.2,.3,.28),hot*.4);
  light+=(1-alpha)*opacity*hue*(1.2+hot*.65)*_Glow;
  alpha+=(1-alpha)*opacity;
  // A separate, deliberately faint veil; it must not fill in the stream silhouettes.
  float hazeShape=exp(-dot(p.xz,p.xz)*18)*smoothstep(.02,.22,u)*smoothstep(1,.72,u);
  hazeShape*=smoothstep(0,.025,_HeadCeiling-world.y)*edge*saturate(separation*70);
  float hazeField=hazeShape*(.35+noise(adv*.55)*.65);
  // Two still fainter, offset layers drift independently; the main streams stay unchanged.
  float hazeEnvelope=smoothstep(.02,.22,u)*smoothstep(1,.72,u);
  hazeEnvelope*=smoothstep(0,.025,_HeadCeiling-world.y)*edge*saturate(separation*70);
  float2 offsetA=p.xz-float2(-.07,.10);
  float2 offsetB=p.xz-float2(.09,-.09);
  hazeField+=hazeEnvelope*.20*exp(-dot(offsetA,offsetA)*24)*(.25+noise(adv*.42+float3(4.7,t*.18,1.3))*.75);
  hazeField+=hazeEnvelope*.20*exp(-dot(offsetB,offsetB)*21)*(.25+noise(adv*.67+float3(-2.1,-t*.11,7.2))*.75);
  float hazeSample=hazeField*_Haze*stepSize;
  light+=(1-alpha)*hazeSample*_Tint.rgb*.65;
  alpha+=(1-alpha)*hazeSample*.3;
 }
 return half4(light,alpha);
 }
 ENDHLSL
 }
 }
}
