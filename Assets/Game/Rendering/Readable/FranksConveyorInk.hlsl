#ifndef DARK_FANTASY_FRANKS_CONVEYOR_INK
#define DARK_FANTASY_FRANKS_CONVEYOR_INK

float _DFConveyorPaletteMode;

bool ConveyorUsesConceptInk()
{
    return _DFConveyorPaletteMode == 2;
}

float ConveyorGrain(uint2 pixel, uint seed)
{
    uint hash = pixel.x * 1664525u + pixel.y * 1013904223u + seed;
    hash ^= hash >> 16;
    hash *= 2246822519u;
    hash ^= hash >> 13;
    return (hash & 65535u) / 65535.0;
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

#endif
