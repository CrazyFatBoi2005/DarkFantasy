#ifndef DARK_FANTASY_FRANKS_CONVEYOR_PALETTE
#define DARK_FANTASY_FRANKS_CONVEYOR_PALETTE

#include "FranksConveyorInk.hlsl"

float ConveyorGrain(uint2 pixel, uint seed)
{
    uint hash = pixel.x * 1664525u + pixel.y * 1013904223u + seed;
    hash ^= hash >> 16;
    hash *= 2246822519u;
    hash ^= hash >> 13;
    return (hash & 65535u) / 65535.0;
}

float ConveyorSurface(float2 uv, out float3 position)
{
    float depth = SampleSceneDepth(uv);
    #if UNITY_REVERSED_Z
        float geometry = step(.00001, depth);
        depth = max(depth, .00001);
    #else
        float geometry = 1 - step(.99999, depth);
        depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, min(depth, .99999));
    #endif
    position = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
    return geometry;
}

float ConveyorGround(float2 uv)
{
    float3 position;
    float geometry = ConveyorSurface(uv, position);
    float3 normal = cross(ddx(position), ddy(position));
    float3 towardViewer = _WorldSpaceCameraPos - position;
    normal *= dot(normal, towardViewer) < 0 ? -1 : 1;
    float up = normal.y * rsqrt(max(dot(normal, normal), .00000001));
    float below = smoothstep(.15, .65, towardViewer.y);
    return geometry * smoothstep(.58, .88, up) * below;
}

float3 ConveyorConceptPalette(float3 linearColor, float2 uv, uint2 pixel)
{
    const float3 ink = float3(13, 13, 10) / 255.0;
    const float3 moss = float3(43, 50, 27) / 255.0;
    const float3 olive = float3(117, 124, 63) / 255.0;
    const float3 haze = float3(77, 81, 48) / 255.0;
    const float3 darkRust = float3(75, 26, 18) / 255.0;
    const float3 oxide = float3(164, 64, 39) / 255.0;
    const float3 yellow = float3(255, 215, 56) / 255.0;
    const float3 chalk = float3(250, 244, 225) / 255.0;

    float3 source = LinearToSRGB(linearColor);
    float luma = dot(source, float3(.2126, .7152, .0722));
    float peak = max(source.r, max(source.g, source.b));
    float chroma = peak - min(source.r, min(source.g, source.b));
    float3 position;
    float geometry = ConveyorSurface(uv, position);

    float2 surface = position.xz + position.y * float2(.58, .82);
    // Match the scale of printed flecks at arm's length and filter them before they become subpixel.
    float2 fleckUV = surface * 26.0;
    float footprint = max(fwidth(fleckUV.x), fwidth(fleckUV.y));
    float nearDetail = geometry * (1 - smoothstep(.65, 1.8, footprint));
    float stipple = (smoothstep(.34, .65, ConveyorInkNoise(fleckUV)) - .5) * nearDetail;
    float visibility = smoothstep(.024, .145, luma);
    float tone = saturate((luma - .035) * 2.45 + stipple * .23);
    float printedShadow = visibility * (1 - max(0, -stipple) * .23);
    float3 vegetation = lerp(ink, lerp(moss, olive, tone), printedShadow);
    float3 fog = lerp(ink, haze, smoothstep(.016, .49, luma));

    // Red is carried into the frame by the lit soil and plants, preserving their irregular outlines.
    float redChroma = source.r - max(source.g * 1.12, source.b) - max(0, source.g - source.b) * .22;
    float rust = smoothstep(.018, .105, redChroma) * smoothstep(.042, .18, luma);
    rust *= 1 - smoothstep(.31, .56, luma);
    float3 pigment = lerp(darkRust, oxide, saturate(tone + .16 + stipple * .22));
    float3 graded = lerp(lerp(fog, vegetation, geometry), pigment, rust * geometry);

    // The haze keeps an olive value. Yellow and the small chalk core belong to bright geometry.
    float lightLevel = max(luma, peak * .87);
    float chalkCore = smoothstep(.655, .784, luma) * (1 - smoothstep(.022, .14, chroma));
    float highlight = smoothstep(.44, .69, lightLevel) * max(geometry, chalkCore);
    graded = lerp(graded, lerp(yellow, chalk, chalkCore * .91), highlight);

    // Only the fine layer changes over time. Smoothly blend seeds to avoid hard flashes.
    float clock = _Time.y * 11;
    uint tick = (uint)floor(clock);
    float grain = lerp(ConveyorGrain(pixel, tick * 71453u),
        ConveyorGrain(pixel, (tick + 1u) * 71453u), smoothstep(0, 1, frac(clock))) - .5;
    float grainMask = smoothstep(.035, .19, luma) * (1 - highlight * .75);
    return SRGBToLinear(saturate(graded + grain * (.017 + .048 * geometry) * grainMask));
}

float3 FranksConveyorPalette(float3 linearColor, float2 uv, uint2 pixel, int mode)
{
    const float3 ink = float3(17, 17, 13) / 255.0;
    const float3 darkOlive = float3(51, 56, 26) / 255.0;
    const float3 olive = float3(135, 146, 68) / 255.0;
    const float3 darkRed = float3(101, 42, 37) / 255.0;
    const float3 red = float3(171, 82, 79) / 255.0;
    const float3 yellow = float3(255, 224, 47) / 255.0;

    // F6 uses the surface-ink recipe. The other studies share the original screen grade.
    // Columns: shadow threshold, midtone gain, red coverage, grain amplitude.
    const float4 looks[3] = {
        float4(.055, 1.06, .35, .085),
        float4(.058, 1.00, 1.0, .134),
        float4(.072,  .96, .70, .245)
    };
    float4 look = looks[clamp(mode - 2, 0, 2)];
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
