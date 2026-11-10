Shader "DarkFantasy/Magic Sign Bounded Volume R4"
{
 Properties
 {
  _NoiseTex("Spatial cloud noise",3D)="white"{}
  _CloudColor("Deep blue cloud",Color)=(.025,.060,.105,1)
  _RidgeColor("Fold blue",Color)=(.13,.27,.39,1)
  _ContourColor("Luminous magical contour",Color)=(.20,.45,.65,1)
  _Density("Cloud optical density",Range(.1,12))=5.2
  _ContourStrength("Contour radiance",Range(0,4))=0.85
  _Steps("Depth samples",Range(16,64))=64
  _FilamentColor("Intermittent ash-blue filaments",Color)=(.42,.68,.85,1)
  _FilamentStrength("Thin filament radiance",Range(0,5))=2.4
  [Toggle] _UseSceneDepth("Clip against opaque scene/glyph depth",Float)=1
  [HideInInspector] _CaptureTime("Capture time (-1 live)",Float)=-1
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent"}
  Pass
  {
   Name "BoundedCloud"
   Blend One OneMinusSrcAlpha
   ZWrite Off
   Cull Front
   ZTest Always
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   TEXTURE3D(_NoiseTex); SAMPLER(sampler_NoiseTex);
   CBUFFER_START(UnityPerMaterial)
   float4 _CloudColor,_RidgeColor,_ContourColor,_FilamentColor;
   float _Density,_ContourStrength,_Steps,_CaptureTime,_UseSceneDepth,_FilamentStrength;
   CBUFFER_END
   struct A {float4 positionOS:POSITION;};
   struct V {float4 positionCS:SV_POSITION;float3 positionOS:TEXCOORD0;};
   V Vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.positionOS=a.positionOS.xyz;return o;}
   float Noise(float3 p){return SAMPLE_TEXTURE3D_LOD(_NoiseTex,sampler_NoiseTex,p,0).r;}
   float SegmentDistance(float2 p,float2 a,float2 b)
   {float2 v=b-a;float2 q=p-a-v*saturate(dot(p-a,v)/dot(v,v));return dot(q,q);}
   float ArrowDistance(float2 p)
   {
    // Curved tail and concave swept shoulders; sampled quadratic contours.
    const float2 points[40]={float2(-2.10000,0.00000),float2(-2.25000,0.40750),float2(-2.25000,0.68000),float2(-2.10000,0.81750),float2(-1.80000,0.82000),float2(-1.51250,0.76437),float2(-1.15000,0.71750),float2(-0.71250,0.67938),float2(-0.20000,0.65000),float2(0.16563,0.64063),float2(0.51250,0.65250),float2(0.84062,0.68563),float2(1.15000,0.74000),float2(1.23750,0.83250),float2(1.25000,0.92000),float2(1.18750,1.00250),float2(1.05000,1.08000),float2(1.42188,0.87000),float2(1.78750,0.62000),float2(2.14688,0.33000),float2(2.50000,0.00000),float2(2.14687,-0.33000),float2(1.78750,-0.62000),float2(1.42188,-0.87000),float2(1.05000,-1.08000),float2(1.18750,-1.00250),float2(1.25000,-0.92000),float2(1.23750,-0.83250),float2(1.15000,-0.74000),float2(0.84063,-0.68563),float2(0.51250,-0.65250),float2(0.16563,-0.64062),float2(-0.20000,-0.65000),float2(-0.71250,-0.67938),float2(-1.15000,-0.71750),float2(-1.51250,-0.76438),float2(-1.80000,-0.82000),float2(-2.10000,-0.81750),float2(-2.25000,-0.68000),float2(-2.25000,-0.40750)};
    float d=10;float crossings=0;
    [loop]for(int j=0;j<40;j++)
    {
     float2 a=points[j],b=points[(j+1)%40];d=min(d,SegmentDistance(p,a,b));
     if((a.y>p.y)!=(b.y>p.y))
     {if(p.x < (b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)crossings=1-crossings;}
    }
    return sqrt(d)*(crossings>.5?-1:1);
   }
   half4 Frag(V i):SV_Target
   {
    float3 origin=TransformWorldToObject(GetCameraPositionWS());
    float3 ray=normalize(i.positionOS-origin);
    if(unity_OrthoParams.w>.5)
    {
     ray=normalize(mul((float3x3)GetWorldToObjectMatrix(),-UNITY_MATRIX_V[2].xyz));
     // Parallel rays retain the per-pixel lateral origin of an orthographic view.
     origin=i.positionOS+ray*dot(origin-i.positionOS,ray);
    }
    // Finite slab intersection against actual box proxy: no infinite billboard projection.
    float3 safeRay=ray;
    safeRay.x=abs(ray.x)<1e-5?(ray.x<0?-1e-5:1e-5):ray.x;
    safeRay.y=abs(ray.y)<1e-5?(ray.y<0?-1e-5:1e-5):ray.y;
    safeRay.z=abs(ray.z)<1e-5?(ray.z<0?-1e-5:1e-5):ray.z;
    float3 t0=(-.5-origin)/safeRay,t1=(.5-origin)/safeRay;
    float3 nearT=min(t0,t1),farT=max(t0,t1);
    float entry=max(0,max(nearT.x,max(nearT.y,nearT.z)));
    float leave=min(farT.x,min(farT.y,farT.z));
    if(_UseSceneDepth>.5)
    {
     float2 screenUV=GetNormalizedScreenSpaceUV(i.positionCS);
     float depth=SampleSceneDepth(screenUV);
     #if !UNITY_REVERSED_Z
     depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
     #endif
     float3 opaqueWS=ComputeWorldSpacePosition(screenUV,depth,UNITY_MATRIX_I_VP);
     float3 opaqueOS=TransformWorldToObject(opaqueWS);
     leave=min(leave,dot(opaqueOS-origin,ray));
    }
    if(leave<=entry)discard;
    int steps=(int)clamp(_Steps,16,64);
    float stepSize=(leave-entry)/steps;
    float3 dimensions=float3(5.4,2.4,1.2);
    float worldStep=length(ray*dimensions)*stepSize;
    float time=(_CaptureTime>=0?_CaptureTime:_Time.y);
    float3 radiance=0;float transmittance=1;
    // Stable per-pixel stratification breaks coherent marching bands without time flicker.
    float jitter=frac(52.9829189*frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715))));
    float sampleOffset=.25+jitter*.5;
    float strandWidthA=max(.018,worldStep*.55);
    float strandWidthB=max(.024,worldStep*.55);
    [loop]for(int k=0;k<64;k++)
    {
     if(k>=steps||transmittance<.015)break;
     float3 p=(origin+ray*(entry+(k+sampleOffset)*stepSize))*dimensions;
     float3 drift=float3(-time*.014,time*.007,time*.009);
     float warp=Noise(p*.105+drift+float3(.13,.37,.61));
     float3 field=float3(p.x*.105,p.y*.26+warp*.15,p.z*.19)+drift;
     float fine=Noise(field*2.53+float3(.31,.17,.71));
     float cloud=Noise(field)*.55+fine*.45;
     float folded=saturate((cloud-.32)*2.45);
     float d=ArrowDistance(p.xy+float2(warp-.5,fine-.5)*.065);
     float depthMask=1-smoothstep(.36,.54,abs(p.z));
     float core=(1-smoothstep(-.13,.02,d))*depthMask;
     float folds=folded*folded;
     float letterArea=(1-smoothstep(1.58,1.80,abs(p.x+.25)))*(1-smoothstep(.42,.62,abs(p.y)));
     float cloudDensity=core*(.035+folds*1.15)*_Density*lerp(1,.16,letterArea);
     // Separate thin turbulent strands through the volume; never a uniform luminous pipe.
     float3 strandField=p*float3(.25,.38,.12)+float3(-time*.019,time*.012,time*.013);
     float strandNoise=Noise(strandField);
     float breakup=Noise(float3(p.x*.43,p.y*.57,p.z*.035)+float3(.17-time*.018,.41+time*.01,.63));
     float offset=(strandNoise-.5)*.23;
     float strandA=exp(-pow((d-offset)/strandWidthA,2))*(.018/strandWidthA);
     float strandB=exp(-pow((d+offset*.7+.065)/strandWidthB,2))*(.024/strandWidthB);
     float gaps=smoothstep(.32,.68,breakup);
     float wisps=exp(-pow((d-offset*1.7-.065)/.07,2))*smoothstep(.56,.78,fine)*.45;
     float shellDensity=((strandA+strandB*.5)*(.08+gaps*1.5)+wisps)*depthMask*2.4;
     float density=cloudDensity+shellDensity;
     float alpha=1-exp(-density*worldStep);
     float3 cloudLight=lerp(_CloudColor.rgb,_RidgeColor.rgb,saturate(folds));
     float3 light=(cloudDensity*cloudLight+shellDensity*_ContourColor.rgb*_ContourStrength)/max(.001,density);
     float filament=(strandA+strandB*.35)*gaps*gaps*depthMask;
     radiance+=transmittance*(alpha*light+filament*_FilamentColor.rgb*_FilamentStrength*worldStep);
     transmittance*=1-alpha;
    }
    return half4(radiance,1-transmittance);
   }
   ENDHLSL
  }
 }
 Fallback Off
}
