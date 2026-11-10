#ifndef DF_VEGETATION_WIND_INCLUDED
#define DF_VEGETATION_WIND_INCLUDED
float4 _DFWindAnchor; // xyz whole-plant world root, w height
float _CaptureTime;
float4 _DFWindParams; // crown amplitude, flutter, stable phase, enabled
float4 _DFWindResponse; // authored crown lean metres, stiffness exponent, flutter rate, reserved
float4 _DFWindField; // shared direction XZ, strength, controller enabled
float4 _DFWindGust; // speed, amount, spatial scale, capture time (-1 live)
float4 _DFWindDetail; // near and far detail distances
float DFWindDetailWeight()
{
    float distanceToPlant=distance(GetCameraPositionWS(),_DFWindAnchor.xyz);
    return 1-smoothstep(_DFWindDetail.x,max(_DFWindDetail.x+1,_DFWindDetail.y),distanceToPlant);
}
float3 DFWindOffset(float3 world)
{
#if defined(DF_WIND_BYPASS)
    return 0;
#else
    float h=saturate((world.y-_DFWindAnchor.y)/max(.05,_DFWindAnchor.w));
    float weight=pow(h,max(1,_DFWindResponse.y));
    float time=_CaptureTime>=0?_CaptureTime:(_DFWindGust.w>=0?_DFWindGust.w:_Time.y);
    float2 direction=_DFWindField.xy;
    float2 across=float2(-direction.y,direction.x);
    float travel=dot(_DFWindAnchor.xz,direction)*_DFWindGust.z;
    float primary=.5+.5*sin(time*_DFWindGust.x-travel+_DFWindParams.z*.16);
    float secondary=sin(time*_DFWindGust.x*.61-travel*.73+_DFWindParams.z);
    float pressure=.15+.85*lerp(.5,primary,_DFWindGust.y);
    float bend=weight*(_DFWindResponse.x+_DFWindParams.x*pressure*_DFWindField.z);
    float crossBend=weight*_DFWindParams.x*.085*secondary*_DFWindField.z;
    float flutter=0;
    float detail=DFWindDetailWeight();
    [branch] if(detail>.001)
    {
        flutter=sin(time*_DFWindResponse.z+dot(world,float3(1.3,.8,1.7))+_DFWindParams.z)
            *sin(time*_DFWindResponse.z*.47+world.y*1.6)*_DFWindParams.y*weight*detail*_DFWindField.z;
    }
    float2 horizontal=direction*bend+across*(crossBend+flutter);
    // Small downward arc conveys crown weight. Height mask anchors every root vertex exactly.
    float drop=-.08*weight*abs(bend);
    return float3(horizontal.x,drop,horizontal.y)*_DFWindParams.w*_DFWindField.w;
#endif
}
float3 DFWindPosition(float3 position)
{
    float3 world=TransformObjectToWorld(position);
    return TransformWorldToObject(world+DFWindOffset(world));
}
float3 DFWindNormal(float3 normal,float3 position)
{
#if defined(DF_WIND_BYPASS)
    return normal;
#else
    // Distant plants retain the broad silhouette animation without three extra wind evaluations.
    [branch] if(DFWindDetailWeight()<.001)return normal;
    float3 world=TransformObjectToWorld(position);
    float3 n=TransformObjectToWorldNormal(normal);
    float3 derivative=(DFWindOffset(world+float3(0,.025,0))-DFWindOffset(world-float3(0,.025,0)))/.05;
    n.y-=dot(n,derivative);
    return TransformWorldToObjectNormal(normalize(n));
#endif
}
#endif
