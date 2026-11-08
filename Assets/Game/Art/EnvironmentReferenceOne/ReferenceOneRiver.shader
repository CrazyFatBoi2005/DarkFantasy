Shader "DarkFantasy/Reference One River"
{
 Properties { _DeepColor("Deep river",Color)=(.12,.17,.19,1) _SkyColor("Overcast reflection",Color)=(.36,.40,.41,1) _WaveSpeed("Cycle speed",Float)=.12 _CaptureTime("Capture time (-1 runtime)",Float)=-1 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass { Tags {"LightMode"="UniversalForward"} Cull Off ZWrite On
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _DeepColor,_SkyColor;float _WaveSpeed,_CaptureTime;
 CBUFFER_END
 struct A{float4 positionOS:POSITION;};struct V{float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;};
 V Vert(A i){V o;o.world=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.world);return o;}
 half4 Frag(V i):SV_Target
 {
 float time=(_CaptureTime<0?_Time.y:_CaptureTime)*_WaveSpeed;
 float2 p=i.world.xz;
 float a=sin(p.x*.56+p.y*.12+time*6.283185),b=sin(p.y*.87-p.x*.21-time*12.56637),c=sin(p.y*.24+p.x*.32+time*6.283185);
 float3 n=normalize(float3(a*.13+b*.045,1,c*.1));float3 view=GetWorldSpaceNormalizeViewDir(i.world);
 Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
 float fresnel=pow(1-saturate(dot(n,view)),3);
 half3 base=lerp(_DeepColor.rgb,_SkyColor.rgb,.25+fresnel*.5);
 // Broad broken bands remain legible from the thirty-metre overlook at 224 lines.
 float crests=smoothstep(.34,.62,a*.35+b*.18+c*.25);
 float bands=smoothstep(.72,.94,sin(p.y*.42+p.x*.16+time*6.283185+c*.65));
 float broken=smoothstep(-.4,.65,sin(p.x*.18-p.y*.06-time*6.283185));
 base=lerp(base,_SkyColor.rgb,crests*.38+bands*broken*.27);
 half3 colour=base*(SampleSH(n)+light.color*saturate(dot(n,light.direction))*light.shadowAttenuation*light.distanceAttenuation);
 return half4(colour,1);
 }
 ENDHLSL
 }
 }
}
