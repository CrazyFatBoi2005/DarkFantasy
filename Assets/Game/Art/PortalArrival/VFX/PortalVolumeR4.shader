Shader "DarkFantasy/Portal Bounded Cloud R4"
{
 Properties
 {
  _NoiseTex("Spatial density",3D)="white"{}
  _Width("Clear width",Float)=5.2
  _Height("Clear height",Float)=5.1
  _SpringHeight("Arch spring",Float)=3.1
  _Depth("Physical cloud depth",Float)=1.4
  _CloudColor("Muted cloud blue",Color)=(.035,.075,.12,1)
  _RidgeColor("Ash-blue folds",Color)=(.15,.28,.40,1)
  _CoreColor("Local luminous cores",Color)=(.42,.65,.82,1)
  _GlowStrength("Localized inner radiance",Float)=2.4
  _Density("Optical density",Float)=5.5
  _CaptureTime("Capture time (-1 live)",Float)=-1
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-15"}
  Pass
  {
   Blend One OneMinusSrcAlpha ZWrite Off Cull Front ZTest LEqual
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   TEXTURE3D(_NoiseTex);SAMPLER(sampler_NoiseTex);
   CBUFFER_START(UnityPerMaterial)
   float _Width,_Height,_SpringHeight,_Depth,_Density,_CaptureTime,_GlowStrength;
   float4 _CloudColor,_RidgeColor,_CoreColor;
   CBUFFER_END
   struct A{float4 positionOS:POSITION;};
   struct V{float4 positionCS:SV_POSITION;float3 positionOS:TEXCOORD0;};
   V Vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.positionOS=a.positionOS.xyz;return o;}
   float Noise(float3 p){return SAMPLE_TEXTURE3D_LOD(_NoiseTex,sampler_NoiseTex,p,0).r;}
   float Aperture(float3 p)
   {
    float2 q=float2(p.x/(_Width*.5),(p.y-_SpringHeight)/max(.01,_Height-_SpringHeight));
    return p.y>=0 && p.y<=_Height && abs(p.x)<=_Width*.5 && (p.y<=_SpringHeight || dot(q,q)<=1) ? 1:0;
   }
   struct FragmentOutput{half4 color:SV_Target;float depth:SV_Depth;};
   FragmentOutput Frag(V i)
   {
    float3 cameraOS=TransformWorldToObject(GetCameraPositionWS());
    float3 origin=cameraOS,ray=normalize(i.positionOS-origin);
    if(unity_OrthoParams.w>.5)
    {
     ray=normalize(mul((float3x3)GetWorldToObjectMatrix(),-UNITY_MATRIX_V[2].xyz));
     origin=i.positionOS+ray*dot(cameraOS-i.positionOS,ray);
    }
    float3 safeRay=ray;
    safeRay.x=abs(ray.x)<1e-5?(ray.x<0?-1e-5:1e-5):ray.x;
    safeRay.y=abs(ray.y)<1e-5?(ray.y<0?-1e-5:1e-5):ray.y;
    safeRay.z=abs(ray.z)<1e-5?(ray.z<0?-1e-5:1e-5):ray.z;
    float3 t0=(float3(-_Width*.5,0,-_Depth*.5)-origin)/safeRay;
    float3 t1=(float3(_Width*.5,_Height,_Depth*.5)-origin)/safeRay;
    float3 nearT=min(t0,t1),farT=max(t0,t1);
    float entry=max(0,max(nearT.x,max(nearT.y,nearT.z)));
    float leave=min(farT.x,min(farT.y,farT.z));
    float2 screenUV=GetNormalizedScreenSpaceUV(i.positionCS);
    float sceneDepth=SampleSceneDepth(screenUV);
    #if !UNITY_REVERSED_Z
    sceneDepth=lerp(UNITY_NEAR_CLIP_VALUE,1,sceneDepth);
    #endif
    float3 opaqueOS=TransformWorldToObject(ComputeWorldSpacePosition(screenUV,sceneDepth,UNITY_MATRIX_I_VP));
    leave=min(leave,dot(opaqueOS-origin,ray));
    if(leave<=entry)discard;
    float stepSize=(leave-entry)/64;
    // Preserve the approved optical appearance when fitting a shallower stone throat.
    // Ray bounds and opaque intersections stay in physical object-space metres.
    float depthScale=1.4/max(_Depth,.01);
    float opticalStep=stepSize*depthScale;
    float jitter=frac(52.9829189*frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715))));
    float time=(_CaptureTime>=0?_CaptureTime:_Time.y);
    float3 color=0;float transmittance=1;
    [loop]for(int k=0;k<64;k++)
    {
     if(transmittance<.015)break;
     float3 p=origin+ray*(entry+(k+.25+jitter*.5)*stepSize);
     float mask=Aperture(p);
     p.z*=depthScale;
     float3 macro=p*float3(.067,.075,.10)+float3(time*.004,-time*.006,time*.005);
     float warp=Noise(macro+float3(.17,.51,.73));
     // Broad spatially varying curl; no screen-space projection or diagonal scroll.
     float angle=(warp-.5)*2.6+time*.045;
     float sn,cs;sincos(angle,sn,cs);
     float2 centered=p.xy-float2(0,_Height*.53);
     float2 curl=float2(cs*centered.x-sn*centered.y,sn*centered.x+cs*centered.y);
     float3 field=float3(curl*.10,p.z*.14)+float3(warp*.13,-time*.008,time*.005);
     float broad=Noise(field);
     float fine=Noise(field*2.07+float3(.31,.67,.13));
     float cloud=saturate((broad*.68+fine*.32-.27)*1.85);
     float density=mask*(.12+cloud*cloud)*_Density;
     float edge=pow(saturate(1-abs(fine-.55)*5.5),3)*smoothstep(.35,.70,broad);
     // Narrow luminous crests, not the entire filled cloud lobe.
     float core=pow(saturate(1-abs(fine-.57)*12),4)*smoothstep(.55,.75,broad);
     float quietMass=Noise(p*float3(.022,.026,.045)+float3(.15-time*.002,.37,.58));
     float massTone=lerp(.75,1,smoothstep(.25,.75,quietMass));
     float3 light=lerp(_CloudColor.rgb,_RidgeColor.rgb,cloud*cloud);
     light+=_RidgeColor.rgb*edge*.28;
     light*=massTone;
     float alpha=1-exp(-density*opticalStep);
     color+=transmittance*(alpha*light+mask*core*_CoreColor.rgb*_GlowStrength*opticalStep);
     transmittance*=1-alpha;
    }
    FragmentOutput output;output.color=half4(color,1-transmittance);
    // Guard with the ACTIVE opaque depth attachment too. Backface proxy depth is behind
    // the central backing, so test the ray-entry depth rather than proxy exit depth.
    float4 entryClip=TransformWorldToHClip(TransformObjectToWorld(origin+ray*entry));
    output.depth=entryClip.z/entryClip.w;
    #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES) || defined(SHADER_API_GLES3)
    output.depth=output.depth*.5+.5;
    #endif
    return output;
   }
   ENDHLSL
  }
 }
 Fallback Off
}
