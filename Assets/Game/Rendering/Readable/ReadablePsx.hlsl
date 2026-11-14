#ifndef DF_READABLE_PSX
#define DF_READABLE_PSX
float4 _DFPsxParams;
float _DFPsxTime;
uint _DFPsxUnknownBit;
float PsxWeight()
{
    // The question pass and any uncovered source material must share the same silhouette.
    return _DFPsxParams.x>0 && (GetMeshRenderingLayer() & _DFPsxUnknownBit)==0 ? 1 : 0;
}
float4 PsxClip(float4 clip,float3 world,float weight)
{
    if(weight==0 || clip.w<=.05) return clip;
    float2 grid=.5*_DFPsxParams.x*float2(_ScaledScreenParams.x/_ScaledScreenParams.y,1);
    float2 p=clip.xy/clip.w*grid;
    // Short straight nudges with a resting interval; independent XY waves trace an ellipse.
    float beat=_DFPsxTime*3.2;
    float t=frac(beat);
    float pulse=smoothstep(.06,.34,t)*(1-smoothstep(.44,.88,t));
    float level=frac((floor(beat)+1)*.618034);
    float direction=level<.5 ? -1 : 1;
    float spatial=.75+.25*sin(dot(world,float3(.83,.42,.63)));
    float2 nudge=float2(direction*(.65+.35*level)*spatial*pulse,0);
    float2 snapped=floor(p+.5)-p;
    clip.xy+=(snapped*_DFPsxParams.y+nudge*_DFPsxParams.w)/grid*clip.w*smoothstep(.05,.3,clip.w);
    return clip;
}
#endif
