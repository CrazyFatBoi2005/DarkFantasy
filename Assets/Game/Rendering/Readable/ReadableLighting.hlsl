#ifndef DF_READABLE_LIGHTING
#define DF_READABLE_LIGHTING
int _DFSpillCount;
float4 _DFSpillPos[24], _DFSpillPower[24], _DFSpillNormal[24];
float3 DFSpill(float3 ws,float3 n)
{
    float3 sum=0;
    [loop] for(int k=0;k<_DFSpillCount;k++){
        float3 delta=ws-_DFSpillPos[k].xyz, axis=_DFSpillNormal[k].xyz;
        float range=saturate(1-dot(delta,delta)*_DFSpillPos[k].w*_DFSpillPos[k].w);
        float plane=smoothstep(-.08,.08,dot(delta,axis));
        float3 toPatch=axis*.75-delta;
        float receive=saturate(.28+.72*dot(n,SafeNormalize(toPatch)));
        sum+=_DFSpillPower[k].rgb*(range*range*plane*receive);
    }
    return sum;
}
// Match URP's clustered / per-object index mapping. Spot lights have a nonzero cone scale.
bool DFIsPoint(uint loopIndex)
{
    #if USE_CLUSTER_LIGHT_LOOP
        int index=loopIndex;
    #else
        int index=GetPerObjectLightIndex(loopIndex);
    #endif
    #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
        return _AdditionalLightsBuffer[index].position.w>0 && _AdditionalLightsBuffer[index].attenuation.z==0;
    #else
        return _AdditionalLightsPosition[index].w>0 && _AdditionalLightsAttenuation[index].z==0;
    #endif
}
float3 DFReceive(Light l,float3 n,bool local,bool isPoint)
{
    float nd=dot(n,l.direction);
    float wrap=smoothstep(-.28,.93,nd);
    float a=max(0,l.distanceAttenuation);
    float3 power=l.color*a*(local ? 1 : l.shadowAttenuation);
    float peak=max(power.r,max(power.g,power.b));
    // A softer shoulder leaves headroom for a lantern held close to stone.
    // The extra gain only affects the local light pool, never unlit surfaces.
    float gain=local ? 1.65/(1+peak*2.1) : 1/(1+peak*.72);
    // Point lights retain a wide penumbra without bleaching the nearest stone.
    if(isPoint){
        // Preserve the working area near the flame; soften overlapping distant pools.
        float nearField=smoothstep(.025,.15,a);
        gain=(2.15/(1+peak*7.5))*lerp(.32,1.0,nearField);
    }
    return power*(gain*wrap*(local ? l.shadowAttenuation : 1));
}
// Evaluate finishes against each incident light, including shadow and distance.
float3 DFMaterialReceive(Light l,float3 n,float3 v,float skin,float metal,bool local,bool isPoint,inout float3 glint)
{
    float3 diffuse=DFReceive(l,n,local,isPoint);
    float nd=dot(n,l.direction);
    float turn=1-smoothstep(.0,.72,nd);
    diffuse*=lerp(1.0.xxx,float3(1.15,.90,.79),skin*turn);
    if(metal>0){
        float3 h=SafeNormalize(l.direction+v);
        float band=smoothstep(.66,.97,saturate(dot(n,h)));
        glint+=diffuse*band*metal;
    }
    return diffuse;
}
float3 DFSurfaceLight(float3 ws,float3 n,float4 pixel)
{
    InputData inputData=(InputData)0;
    inputData.positionWS=ws;
    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(pixel);
    float3 lit=DFReceive(GetMainLight(TransformWorldToShadowCoord(ws)),n,false,false);
    uint count=GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        lit+=DFReceive(GetAdditionalLight(lightIndex,ws,half4(1,1,1,1)),n,true,DFIsPoint(lightIndex));
    LIGHT_LOOP_END
    return lit+DFSpill(ws,n);
}
float3 DFMaterialLight(float3 ws,float3 n,float4 pixel,float skin,float metal,out float3 glint)
{
    InputData inputData=(InputData)0;
    inputData.positionWS=ws;
    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(pixel);
    glint=0;
    float3 v=GetWorldSpaceNormalizeViewDir(ws);
    float3 lit=DFMaterialReceive(GetMainLight(TransformWorldToShadowCoord(ws)),n,v,skin,metal,false,false,glint);
    uint count=GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        lit+=DFMaterialReceive(GetAdditionalLight(lightIndex,ws,half4(1,1,1,1)),n,v,skin,metal,true,DFIsPoint(lightIndex),glint);
    LIGHT_LOOP_END
    return lit+DFSpill(ws,n);
}
#endif
