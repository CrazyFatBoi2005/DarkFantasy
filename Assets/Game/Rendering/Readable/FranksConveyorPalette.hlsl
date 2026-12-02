#ifndef DARK_FANTASY_FRANKS_CONVEYOR_PALETTE
#define DARK_FANTASY_FRANKS_CONVEYOR_PALETTE

float ConveyorGrain(uint2 pixel, uint seed)
{
    uint hash = pixel.x * 1664525u + pixel.y * 1013904223u + seed;
    hash ^= hash >> 16;
    hash *= 2246822519u;
    hash ^= hash >> 13;
    return (hash & 65535u) / 65535.0;
}

float ConveyorGround(float2 uv)
{
    float depth = SampleSceneDepth(uv);
    #if UNITY_REVERSED_Z
        float geometry = step(.00001, depth);
        depth = max(depth, .00001);
    #else
        float geometry = 1 - step(.99999, depth);
        depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, min(depth, .99999));
    #endif
    float3 position = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
    float3 normal = cross(ddx(position), ddy(position));
    float3 towardViewer = _WorldSpaceCameraPos - position;
    normal *= dot(normal, towardViewer) < 0 ? -1 : 1;
    float up = normal.y * rsqrt(max(dot(normal, normal), .00000001));
    float below = smoothstep(.15, .65, towardViewer.y);
    return geometry * smoothstep(.58, .88, up) * below;
}

float3 FranksConveyorPalette(float3 linearColor, float2 uv, uint2 pixel, int mode)
{
    const float3 ink = float3(17, 17, 13) / 255.0;
    const float3 darkOlive = float3(51, 56, 26) / 255.0;
    const float3 olive = float3(135, 146, 68) / 255.0;
    const float3 darkRed = float3(101, 42, 37) / 255.0;
    const float3 red = float3(171, 82, 79) / 255.0;
    const float3 yellow = float3(255, 224, 47) / 255.0;

    // F5/F6/F7/F8: olive, deep shadows, red trail, print grain.
    // Columns: shadow threshold, midtone gain, red coverage, grain amplitude.
    const float4 looks[4] = {
        float4(.055, 1.06, .35, .085),
        float4(.102,  .78, .29, .106),
        float4(.058, 1.00, 1.0, .134),
        float4(.072,  .96, .70, .245)
    };
    float4 look = looks[clamp(mode - 1, 0, 3)];
    float3 source = LinearToSRGB(linearColor);
    float luma = dot(source, float3(.2126, .7152, .0722));
    float peak = max(source.r, max(source.g, source.b));
    float ground = mode >= 3 ? ConveyorGround(uv) : 0;
    float shadow = smoothstep(look.x, look.x + .135, luma);
    shadow = max(shadow, ground * smoothstep(.028, .14, luma) * .85);
    float grain = (ConveyorGrain(pixel, 0u) * 2 - 1) * look.w;
    float tone = saturate((luma - look.x) * 2.4 * look.y + grain * shadow);

    // The larger red fields also follow upward-facing geometry below the camera.
    // This keeps the accent on the trail when looking up or down.
    float warm = min(source.r - source.g, source.r - source.b);
    float materialInk = smoothstep(.006, .060, warm) * look.z;
    float groundInk = ground * saturate((look.z - .30) * 1.55);
    float redness = saturate(max(materialInk, groundInk) * shadow * 1.22);
    float redInk = step(1 - redness, ConveyorGrain(pixel, 71453u)) * step(.001, redness);
    float3 midtone = lerp(lerp(darkOlive, olive, tone), lerp(darkRed, red, tone), redInk);
    float3 graded = lerp(ink, midtone, saturate(shadow * (.46 + tone * .66) + grain * shadow));

    // Retain muted haze and put the full yellow at the level of white light and hard highlights.
    float warmLight = smoothstep(.055, .22, source.r - source.b) *
        smoothstep(.025, .14, source.g - source.b);
    float lightLevel = max(luma, peak * .88) + warmLight * .12;
    float highlight = smoothstep(.44, .64, lightLevel);
    return SRGBToLinear(lerp(graded, yellow, highlight));
}

#endif
