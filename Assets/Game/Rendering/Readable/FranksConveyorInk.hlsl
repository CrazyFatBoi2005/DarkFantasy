#ifndef DARK_FANTASY_FRANKS_CONVEYOR_INK
#define DARK_FANTASY_FRANKS_CONVEYOR_INK

float _DFConveyorPaletteMode;

bool ConveyorUsesConceptInk()
{
    return _DFConveyorPaletteMode == 2;
}

float ConveyorInkHash(float2 cell)
{
    float3 p = frac(cell.xyx * .1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float ConveyorInkNoise(float2 uv)
{
    float2 cell = floor(uv);
    float2 t = smoothstep(0, 1, frac(uv));
    float lower = lerp(ConveyorInkHash(cell), ConveyorInkHash(cell + float2(1, 0)), t.x);
    float upper = lerp(ConveyorInkHash(cell + float2(0, 1)), ConveyorInkHash(cell + 1), t.x);
    return lerp(lower, upper, t.y);
}

float ConveyorPigmentCoverage(float2 surface, float amount)
{
    // Break the pigment at two scales and filter the smaller marks as they recede.
    float patch = ConveyorInkNoise(surface * 2.8 + 13.3);
    float2 detailUV = surface * 12;
    float detail = ConveyorInkNoise(detailUV);
    detail = lerp(detail, .5, smoothstep(.55, 1.65, max(fwidth(detailUV.x), fwidth(detailUV.y))));
    float pigment = patch * .36 + detail * .64;
    return amount * smoothstep(.22, .78, pigment);
}

half3 ConveyorRustTint(half3 diffuse)
{
    // Shift reflectance toward oxide at roughly the same luminance so the pigment reads in the existing light.
    half value = dot(diffuse, half3(.2126, .7152, .0722));
    return value * half3(3.85, .24, .15);
}

#endif
