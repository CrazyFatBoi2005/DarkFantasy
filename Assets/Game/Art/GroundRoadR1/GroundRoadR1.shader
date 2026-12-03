Shader "DarkFantasy/Ground Road R1"
{
 Properties {
  _BaseMap("Authored compacted soil",2D)="white"{}
  _LitterMap("Authored conifer litter",2D)="white"{}
  [NoScaleOffset] _ConveyorPackedEarth("F6 painted soil albedo",2D)="white"{}
  _UseConveyorPackedEarth("Use F6 painted soil",Float)=0
  [NoScaleOffset] _ConveyorForestFloor("F6 forest floor albedo",2D)="white"{}
  _UseConveyorForestFloor("Use F6 forest floor",Float)=0
  _Tint("Local surface tint",Color)=(1,1,1,1)
  _LegacyGroundMap("Existing forecourt macro",2D)="white"{}
  _LegacyRoadColor("Existing path boundary",Color)=(.34,.29,.21,1)
  _LegacySoilColor("Existing soil boundary",Color)=(.22,.25,.17,1)
  _MetersPerTile("Soil metres per repeat",Float)=2.5
  _LitterMeters("Litter metres per repeat",Float)=2
  [HideInInspector] _PathMask("Baked route mask",2D)="black"{}
  [HideInInspector] _PathMaskBounds("Route mask world bounds",Vector)=(0,0,1,1)
  [HideInInspector] _PathMaskEnabled("Use route mask",Float)=0
  _StoneMode("Individual landing stone",Float)=0
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass {
   Tags {"LightMode"="UniversalForward"} ZWrite On Cull Back
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "../../Rendering/Readable/FranksConveyorInk.hlsl"
   TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);TEXTURE2D(_LitterMap);SAMPLER(sampler_LitterMap);TEXTURE2D(_LegacyGroundMap);SAMPLER(sampler_LegacyGroundMap);
   TEXTURE2D(_PathMask);SAMPLER(sampler_PathMask);
   TEXTURE2D(_ConveyorPackedEarth);
   TEXTURE2D(_ConveyorForestFloor);
   SAMPLER(sampler_repeat_trilinear_aniso8);
   CBUFFER_START(UnityPerMaterial)
   float4 _PathMaskBounds;float _PathMaskEnabled;
   float4 _Tint,_LegacyRoadColor,_LegacySoilColor;float _MetersPerTile,_LitterMeters,_StoneMode,_UseConveyorPackedEarth,_UseConveyorForestFloor;
   CBUFFER_END
   struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 road:TEXCOORD0;float2 foot:TEXCOORD1;};
   struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;float2 road:TEXCOORD2;float2 foot:TEXCOORD3;};
   V Vert(A i){V o;o.world=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(i.normalOS);o.road=i.road;o.foot=i.foot;return o;}
   float Hash(float2 p){p=frac(p*float2(123.34,456.21));p+=dot(p,p+45.32);return frac(p.x*p.y);}
   float Noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(a),Hash(a+float2(1,0)),f.x),lerp(Hash(a+float2(0,1)),Hash(a+1),f.x),f.y);}
   half3 SampleConceptSoil(float2 uv)
   {
    // Keep the soil detail at a grazing angle and retain the base texture on unpainted materials.
    UNITY_BRANCH
    if (_UseConveyorPackedEarth > .5)
     return SAMPLE_TEXTURE2D(_ConveyorPackedEarth, sampler_repeat_trilinear_aniso8, uv).rgb;
    return SAMPLE_TEXTURE2D(_BaseMap, sampler_repeat_trilinear_aniso8, uv).rgb;
   }
   half3 SampleConceptLitter(float2 uv)
   {
    UNITY_BRANCH
    if (_UseConveyorForestFloor > .5)
     return SAMPLE_TEXTURE2D(_ConveyorForestFloor, sampler_repeat_trilinear_aniso8, uv).rgb;
    return SAMPLE_TEXTURE2D(_LitterMap, sampler_TrilinearRepeat, uv).rgb;
   }
   half4 Frag(V i):SV_Target {
    float authoredCoverage = -1;
    float rutStrength = 1;
    if (_PathMaskEnabled > .5)
    {
     float2 maskUV=(i.world.xz-_PathMaskBounds.xy)/max(_PathMaskBounds.zw,float2(.001,.001));
     float inside=step(0,maskUV.x)*step(0,maskUV.y)*step(maskUV.x,1)*step(maskUV.y,1);
     float4 route=SAMPLE_TEXTURE2D(_PathMask,sampler_PathMask,saturate(maskUV));
     i.road=route.rg; i.foot=float2(1000,0);
     rutStrength=1-saturate(-route.b)*inside;
     authoredCoverage=route.a*inside;
    }
    bool conceptGround = ConveyorUsesConceptInk() && _StoneMode < .5;
    float2 uv = i.world.xz / max(.1, _MetersPerTile);
    float2 uvB = float2(-uv.y, uv.x) * .83 + float2(.37, .61);
    float2 lu = i.world.xz / max(.1, _LitterMeters);
    float2 luB = float2(lu.y, -lu.x) * .91 + .43;
    float blend = smoothstep(.25, .75, Noise(i.world.xz * .11));
    half3 soilA, soilB, litterA, litterB;
    if (conceptGround)
    {
     soilA = SampleConceptSoil(uv);
     soilB = SampleConceptSoil(uvB);
     litterA = SampleConceptLitter(lu);
     litterB = SampleConceptLitter(luB);
    }
    else
    {
     soilA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
     soilB = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvB).rgb;
     litterA = SAMPLE_TEXTURE2D(_LitterMap, sampler_LitterMap, lu).rgb;
     litterB = SAMPLE_TEXTURE2D(_LitterMap, sampler_LitterMap, luB).rgb;
    }
    half3 soil = lerp(soilA, soilB, blend * .35);
    // Preserve authored medium-scale clods through mip reduction; no extra light is introduced.
    soil = max(soil * 1.38 - half3(.025, .025, .025), 0);
    half3 litter = lerp(litterA, litterB, blend * .45);
    float fringe=(Noise(i.world.xz*2.1)-.5)*.5+(Noise(i.world.xz*.51)-.5)*.4;
    float mainRoad=1-smoothstep(i.foot.y-.7,i.foot.y+.45,abs(i.road.x)+fringe);
    float footRoad=1-smoothstep(.5,1.05,abs(i.foot.x)+fringe*.5);
    if(authoredCoverage>=0){mainRoad=authoredCoverage;footRoad=0;}
    float travelled=max(mainRoad,footRoad);
    float wobble=.055*sin(i.road.y*.72)+.03*sin(i.road.y*1.71);
    float variableWidth=.84+.25*Noise(float2(i.road.y*.7+3,i.road.x+17));
    float brokenEdge=(Noise(i.world.xz*8)-.5)*.065;
    float trackDistance=max(0,abs(abs(i.road.x-wobble)-1.55)+brokenEdge)/variableWidth;
    float rut=(1-smoothstep(.14,.30,trackDistance))*rutStrength;
    float dryBank=(1-smoothstep(.025,.13,abs(trackDistance-.34)))*mainRoad*rutStrength;
    float pocketNoise=Noise(float2(i.road.y*1.23,i.road.x*3.9))+Noise(i.world.xz*4.5)*.18;
    float damp=rut*smoothstep(.60,.79,pocketNoise)*mainRoad;
    half3 albedo=lerp(litter,soil,travelled);
    float clods=smoothstep(.48,.72,Noise(i.world.xz*9.3));
    float compression=rut*mainRoad*(.64+.25*Noise(float2(i.road.y*.8,i.road.x))+.11*(1-clods));
    albedo*=lerp(1,.58,compression);
    albedo=lerp(albedo,albedo*half3(.64,.74,.82)+half3(.012,.014,.016),damp);
    albedo+=soil*clods*rut*.11;
    albedo*=1+dryBank*.22;
    if(_StoneMode>.5){float grain=dot(soil,half3(.3,.5,.2));albedo=lerp(half3(.21,.225,.215),half3(.43,.45,.42),saturate(grain*3));damp=0;}
    float3 n=normalize(i.normal);Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
    // Reduce the jump at the canopy shadow edge with a small diffuse return from the existing sun.
    half attenuation = conceptGround ? .09 + light.shadowAttenuation * .74 : light.shadowAttenuation;
    half3 illumination = SampleSH(n) + light.color * saturate(dot(n, light.direction)) * attenuation;
    half localDiffuse = conceptGround ? .44 : 1;
    #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    InputData inputData=(InputData)0;inputData.positionWS=i.world;inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);lightIndex++){
     CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
     Light extra=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
     illumination+=localDiffuse*extra.color*extra.distanceAttenuation*extra.shadowAttenuation*saturate(dot(n,extra.direction));
    }
    #endif
    uint count=GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
     Light extra=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
     illumination+=localDiffuse*extra.color*extra.distanceAttenuation*extra.shadowAttenuation*saturate(dot(n,extra.direction));
    LIGHT_LOOP_END
    #endif
    float3 view=SafeNormalize(GetWorldSpaceViewDir(i.world));float3 halfway=SafeNormalize(view+light.direction);
    float wetHighlight=pow(saturate(dot(n,halfway)),32)*damp*.24*light.shadowAttenuation;
    half3 wetSky=SampleSH(reflect(-view,n))*damp*.055;
    half3 lit = albedo * _Tint.rgb * illumination + (wetHighlight * light.color + wetSky) * localDiffuse;
    if (conceptGround)
    {
     // Keep the authored soil and litter values without letting lantern colour read as oxide.
     half value = dot(lit, half3(.2126, .7152, .0722));
     lit = lerp(lit, value * half3(.96, 1.025, .94), .85);
    }
    return half4(lit, 1);
   }
   ENDHLSL
  }
  // The low-resolution gameplay target can request a depth prepass.
  // Ground must contribute there so world fog uses its surface distance, not the sky behind it.
  Pass {
   Name "DepthOnly"
   Tags { "LightMode"="DepthOnly" }
   ZWrite On ColorMask R Cull Back
   HLSLPROGRAM
   #pragma vertex DepthVert
   #pragma fragment DepthFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct DepthInput { float4 positionOS:POSITION; };
   struct DepthOutput { float4 positionCS:SV_POSITION; };
   DepthOutput DepthVert(DepthInput v){DepthOutput o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);return o;}
   half DepthFrag(DepthOutput i):SV_Target{return i.positionCS.z;}
   ENDHLSL
  }

 }
}
