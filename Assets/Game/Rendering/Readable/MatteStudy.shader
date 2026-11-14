Shader "DarkFantasy/Readable/Matte Study"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Mineral ("Surface midtone", Color) = (.42,.38,.36,1)
        _Patina ("Wear colour", Color) = (.23,.28,.25,1)
        _Mode ("0 ash, 1 ceramic, 2 timber", Float) = 0
        _PlasterStudy ("Wall study: worn plaster", Range(0,1)) = 0
        _MetalResponse ("Broad metal reflection", Range(0,1)) = 0
        _SkinWrap ("Warm diffuse transition", Range(0,1)) = 0
        _Relief ("Mortar relief (metres)", Range(0,.02)) = .009
        _Surface ("0 textured figure, 1 masonry", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Face culling", Float) = 2
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Cull [_Cull]
            Name "Matte"
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ReadableLighting.hlsl"
            #include "ReadablePsx.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _Mineral, _Patina;
            float _Mode, _Surface, _PlasterStudy, _MetalResponse, _SkinWrap, _Relief, _Cull;
            CBUFFER_END
            struct V {float4 clip:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;float3 os:TEXCOORD3; float4 affineOS:TEXCOORD4; float2 affineUV:TEXCOORD5; float weight:TEXCOORD6;};
            V Vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0)
            {
                V o; o.ws=TransformObjectToWorld(p.xyz);o.clip=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(n);o.uv=TRANSFORM_TEX(uv,_BaseMap);
                float3 scale=float3(length(TransformObjectToWorldDir(float3(1,0,0),false)),length(TransformObjectToWorldDir(float3(0,1,0),false)),length(TransformObjectToWorldDir(float3(0,0,1),false)));
                o.os=p.xyz*scale; o.weight=PsxWeight(); o.clip=PsxClip(o.clip,o.ws,o.weight);
                o.affineOS=float4(o.os*o.clip.w,o.clip.w);o.affineUV=o.uv*o.clip.w;return o;
            }
            float hash(float2 p){float3 v=frac(p.xyx*.1031);v+=dot(v,v.yzx+33.33);return frac((v.x+v.y)*v.z);}
            float noise2(float2 p){float2 c=floor(p),u=frac(p);u=u*u*(3-2*u);return lerp(lerp(hash(c),hash(c+float2(1,0)),u.x),lerp(hash(c+float2(0,1)),hash(c+1),u.x),u.y);}
            float4 surface(float2 uv, bool allowInlay)
            {
                float2 grid=uv;
                bool ceramic=_Mode>.5 && _Mode<1.5 && _Surface>1.5;
                // The patterned tile caps the slab. Exposed edges are cut stone.
                if(ceramic && !allowInlay){
                    // Split stone: irregular fracture beds, with chipped facets between them.
                    float broad=noise2(uv*2.3);
                    float bed=uv.y*7.0+1.25*broad+.23*noise2(uv*8);
                    float edge=abs(frac(bed+.5)-.5);
                    float aa=max(fwidth(bed),.015);
                    float split=(1-smoothstep(.018,.075+aa*.5,edge))*(1-smoothstep(.15,.52,aa));
                    float fleck=noise2(uv*float2(9,14));
                    float chip=smoothstep(.34,.65,fleck);
                    float wear=.46*broad+.54*chip;
                    float3 stone=lerp(_Mineral.rgb,_Patina.rgb,.32);
                    return float4(stone*(.50+.61*wear)*(1-.48*split),1.5*wear-.9*split);
                }
                bool inlay=ceramic;
                bool plank=_Mode>1.5 && _Surface>1.5;
                if(!inlay && !plank) grid/=float2(.92,.47);
                else if(inlay) grid=float2(uv.x+uv.y,uv.y-uv.x)*1.12;
                else grid/=float2(1.55,.25);
                // The bond offset jumps at each course; it is not part of a pixel's footprint.
                float2 width=max(fwidth(grid),.0001);
                if(!inlay && !plank) grid.x+=.5*fmod(abs(floor(grid.y)),2);
                else if(plank) grid.x+=hash(float2(floor(grid.y),0))*.8;
                float2 f=frac(grid),cell=floor(grid);
                float2 e=min(f,1-f);
                float2 inside=smoothstep(.012-width*.4,.025+width*.4,e);
                float joint=1-min(inside.x,inside.y);
                float cloud=noise2(uv*2.8)*.65+noise2(uv*7.4)*.35;
                float tone=.18+.36*hash(cell)+.29*cloud;
                float3 c=lerp(_Mineral.rgb,_Patina.rgb,tone);
                if(inlay){
                    float band=min(e.x,e.y); float w=max(width.x,width.y);
                    float border=1-smoothstep(.011,.014+w,abs(band-.095));
                    float diamond=1-smoothstep(.012,.015+w,abs(abs(f.x-.5)+abs(f.y-.5)-.18));
                    c=lerp(c,_Patina.rgb*1.35,(border+diamond*step(.68,hash(cell)))*.44);
                }
                if(plank){
                    float phase=(uv.y*20+noise2(float2(uv.x*1.6,uv.y*6))*2)*3.14;
                    float grain=.5+.5*cos(phase)*(1-smoothstep(.6,3.14,fwidth(phase)));
                    c*=lerp(.78,1.12,grain);
                }
                if (_PlasterStudy > 0)
                {
                    float patch = noise2(uv*2.1 + noise2(uv*4.7)*.24)*.68
                                + noise2(uv*8.4)*.24 + noise2(uv*21.0)*.08;
                    float lime = smoothstep(.39,.58,patch);
                    c *= lerp(1, lerp(.57,1.33,lime),_PlasterStudy*(1-joint));
                }
                float ledge=(1-smoothstep(.022,.055+width.y,e.y))*(1-joint);
                float resolved=1-smoothstep(.08,.30,max(width.x,width.y));
                return float4(c*(.77+.30*cloud+.17*ledge)*(1-.58*joint),
                    ((1-joint)+.32*cloud)*resolved);
            }
            half4 Frag(V i):SV_Target
            {
                float3 n=normalize(i.n);
                // Double-sided imported figures can contain reverse-wound sheets.
                // Light the visible side instead of turning those sheets into black gaps.
                if (_Cull < .5 && dot(n,GetWorldSpaceNormalizeViewDir(i.ws)) < 0) n=-n;
                float3 albedo;
                // Divide interpolated attribute*w by interpolated w for screen-linear mapping.
                float invW=rcp(max(i.affineOS.w,.001));
                float blend=i.weight*_DFPsxParams.z;
                i.os+=clamp(i.affineOS.xyz*invW-i.os,-.11,.11)*blend;
                i.uv+=clamp(i.affineUV*invW-i.uv,-.013,.013)*blend;
                if(_Surface>.5){
                    float3 w=pow(abs(n),6);w/=max(dot(w,1),.0001);
                    float4 sampleValue=surface(i.os.zy,false)*w.x+surface(i.os.xz,n.y>.5)*w.y+surface(i.os.xy,false)*w.z;
                    albedo=sampleValue.rgb;
                    // Perturb lighting only; the surface pattern never changes coordinates.
                    float h=sampleValue.a*_Relief;
                    float3 px=ddx(i.ws),py=ddy(i.ws),rx=cross(py,n),ry=cross(n,px);
                    float det=dot(px,rx);
                    float3 grad=(rx*ddx(h)+ry*ddy(h))*sign(det)/max(abs(det),1e-8);
                    n=normalize(n-grad*min(1,.45/max(length(grad),.001)));
                }else{
                    float3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                    float l=dot(tex,float3(.21,.72,.07));
                    albedo=lerp(l.xxx,tex,_Mode<.5?.62:(_Mode<1.5?.85:.75));
                    albedo*=lerp(float3(.78,.87,1.0),float3(1.10,.99,.83),smoothstep(.06,.55,l));
                }
                float3 glint;
                float3 lit=DFMaterialLight(i.ws,n,i.clip,_SkinWrap,_MetalResponse,glint);
                // Cool half-tones give form to matte surfaces, confined to the local pool of light.
                float energy=dot(lit,float3(.21,.72,.07));
                float halfTone=1-smoothstep(.15,.76,energy);
                lit*=lerp(1.0.xxx,float3(.76,.87,1.08),halfTone*.72);
                return half4(albedo*lit+glint*lerp(float3(.10,.076,.055),albedo,.40),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Cull [_Cull]
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ReadablePsx.hlsl"
            float4 DepthVert(float4 p:POSITION):SV_POSITION
            {
                float3 ws=TransformObjectToWorld(p.xyz);
                return PsxClip(TransformWorldToHClip(ws),ws,PsxWeight());
            }
            half4 DepthFrag():SV_Target {return 0;}
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
