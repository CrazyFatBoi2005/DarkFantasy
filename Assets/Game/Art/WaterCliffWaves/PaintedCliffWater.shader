Shader "DarkFantasy/Painted Cliff Water"
{
 Properties
 {
  _WaveHeight("Wave relief",Range(0,2))=1.35
  _Period("Seconds per swell",Range(3,15))=7
  _Foam("Foam strength",Range(0,1))=.95
  _CaptureTime("Capture time (-1 runtime)",Float)=-1
  _Spray("Layer (0 wash, 1 spray, 2 ships)",Float)=0
  _Paint("Coastal brush atlas",2D)="black" {}
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20"}
  Pass
  {
   Tags {"LightMode"="UniversalForward"}
   Blend One OneMinusSrcAlpha
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _WaveHeight,_Period,_Foam,_CaptureTime,_Spray;
   CBUFFER_END
   TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
   float4 _DFWorldFogParams,_DFWorldFogColor;
   float _DFWorldFogActive;

   struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float2 data:TEXCOORD1; };
   struct V { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; float2 data:TEXCOORD2; };
   float Seconds() { return _CaptureTime < 0 ? _Time.y : _CaptureTime; }
   float LocalClock(float z)
   {
    return Seconds()/max(3,_Period)+sin(z*.044)*.17+sin(z*.102)*.06;
   }
   float SwellCenter(float phase) { return 14.6-17.5*phase; }
   float ShipCycle(float offset) { return frac(Seconds()/88+offset); }
   float ShipGate(float phase) { return smoothstep(.04,.105,phase)*(1-smoothstep(.215,.29,phase)); }
   float2 Tile(float2 uv,float row)
   {
    return float2(uv.x,(252.5-row*64-(1-saturate(uv.y))*57)/256);
   }
   half4 Brush(float s,float d,float row)
   {
    // Blend alternate offsets so the strip never exposes its repeated tile boundaries.
    float t=frac(s);
    float u=frac(s+.5);
    half4 a=SAMPLE_TEXTURE2D_LOD(_Paint,sampler_Paint,Tile(float2(t,d),row),.8);
    half4 b=SAMPLE_TEXTURE2D_LOD(_Paint,sampler_Paint,Tile(float2(u,d*.96+.02),row),.8);
    return lerp(b,a,smoothstep(0,.24,t)*(1-smoothstep(.76,1,t)));
   }
   V Vert(A i)
   {
    V o;
    o.world=TransformObjectToWorld(i.positionOS.xyz);
    o.uv=i.uv;
    o.data=i.data;
    if(_Spray>1.5)
    {
     float phase=ShipCycle(i.data.x);
     o.world.z+=saturate((phase-.04)/.25)*27*i.data.y;
     o.world.y+=sin(Seconds()*.45+i.data.x*5)*.13;
    }
    else if(_Spray<.5)
    {
     float phase=frac(LocalClock(i.uv.y));
     float envelope=smoothstep(0,.13,phase)*(1-smoothstep(.76,.94,phase));
     o.world.y+=saturate(1-abs(i.uv.x-SwellCenter(phase))*.29)*envelope*_WaveHeight*.33;
    }
    o.positionCS=TransformWorldToHClip(o.world);
    return o;
   }
   half3 ApplyWorldFog(half3 rgb,float3 world)
   {
    if(_DFWorldFogActive>.5 && _DFWorldFogParams.x>0)
    {
     float fog=smoothstep(_DFWorldFogParams.y,max(_DFWorldFogParams.y+.01,_DFWorldFogParams.z),
       distance(world,GetCameraPositionWS()))*_DFWorldFogParams.x;
     rgb=lerp(rgb,_DFWorldFogColor.rgb,saturate(fog));
    }
    return rgb;
   }
   half4 Frag(V i):SV_Target
   {
    half4 paint;
    if(_Spray>1.5)
    {
     float phase=ShipCycle(i.data.x);
     half4 ship=SAMPLE_TEXTURE2D_LOD(_Paint,sampler_Paint,Tile(i.uv,3),1);
     half alpha=ship.a*ShipGate(phase)*.76;
     return half4(ApplyWorldFog(ship.rgb,i.world)*alpha,alpha);
    }
    if(_Spray>.5)
    {
     float age=frac(LocalClock(i.data.x)-.80+i.data.y*.047);
     float burst=smoothstep(0,.035,age)*(1-smoothstep(.09,.24,age));
     float expansion=lerp(.76,1.25,saturate(age/.20));
     float2 uv=float2((i.uv.x-.5)/expansion+.5,i.uv.y/expansion-age*.55);
     paint=SAMPLE_TEXTURE2D_LOD(_Paint,sampler_Paint,Tile(uv,2),.8);
     paint.a*=burst*step(0,uv.y);
    }
    else
    {
     float d=i.uv.x;
     float phase=frac(LocalClock(i.uv.y));
     float age=frac(LocalClock(i.uv.y)-.83);
     float s=i.uv.y*.046+sin(i.uv.y*.028)*.16;
     float along=i.uv.y;
     float scallop=sin(along*.43+phase*2.4)*.63+sin(along*.91-phase*3.2)*.26;
     float crest=saturate((SwellCenter(phase)+scallop-d)/4.8+.5);
     half4 front=Brush(s,crest,0);
     // Foam covers separate sections of the same swell. The darker wet body links the sections.
     float pockets=.55*sin(along*.79+sin(along*.19)*1.6)+.45*sin(along*.29-1.4);
     float breaking=smoothstep(-.31,.22,pockets+smoothstep(.46,.8,phase)*.22);
     front.a*=smoothstep(0,.12,phase)*(1-smoothstep(.85,.98,phase))*lerp(.09,1,breaking);
     front.rgb*=lerp(.48,.94,breaking);

     // The wash begins against the rock at impact, then broadens as it thins seaward.
     // Center the painted swatch explicitly; its bright region lives around texture y=.5.
     float spread=smoothstep(0,.48,age);
     float washCenter=.55+spread*3.65+sin(along*.52+age*3.4)*(.18+.50*spread);
     float washWidth=lerp(2.7,6.1,spread);
     float washOffset=(d-washCenter)/washWidth;
     float impact=smoothstep(0,.035,age)*(1-smoothstep(.22,.73,age));
     half4 back=Brush(-s+.29+age*.10,washOffset+.5,1);
     back.a*=impact*lerp(.45,.93,spread)*lerp(.32,.94,1-breaking);
     float wet=impact*(1-smoothstep(.12,.58,abs(washOffset)))*.28;
     half3 washRgb=back.rgb*back.a+half3(.33,.39,.40)*wet*(1-back.a);
     half washAlpha=back.a+wet*(1-back.a);
     paint.a=front.a+washAlpha*(1-front.a);
     paint.rgb=(front.rgb*front.a+washRgb*(1-front.a))/max(.001,paint.a);
     paint.a*=1-smoothstep(12,14,d);
    }
    half alpha=paint.a*_Foam;
    // Most pixels in the shore strip are between strokes. Avoid shadow sampling there.
    clip(alpha-.006);
    Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
    float scatter=lerp(1.6,3.1,saturate(paint.r*1.4));
    half3 sky=SampleSH(float3(0,1,0))*scatter;
    half3 sun=light.color*saturate(light.direction.y)*light.shadowAttenuation*light.distanceAttenuation;
    return half4(ApplyWorldFog(paint.rgb*(sky+sun),i.world)*alpha,alpha);
   }
   ENDHLSL
  }
 }
}
