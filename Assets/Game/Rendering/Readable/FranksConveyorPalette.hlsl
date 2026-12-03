#ifndef DARK_FANTASY_FRANKS_CONVEYOR_PALETTE
#define DARK_FANTASY_FRANKS_CONVEYOR_PALETTE

#include "FranksConveyorInk.hlsl"

float4 _DFWorldFogParams;
float _DFWorldFogExterior;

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

float3 ConveyorConceptPalette(float3 linearColor, float2 uv)
{
    const float3 ink = float3(11, 11, 8) / 255.0;
    const float3 moss = float3(35, 39, 22) / 255.0;
    const float3 olive = float3(99, 103, 51) / 255.0;
    const float3 skyTone = float3(53, 63, 65) / 255.0;
    const float3 horizonTone = float3(43, 51, 50) / 255.0;
    const float3 lamplight = float3(245, 222, 173) / 255.0;
    const float3 signalLight = float3(194, 214, 208) / 255.0;
    const float3 chalk = float3(250, 244, 225) / 255.0;

    float3 source = LinearToSRGB(linearColor);
    float luma = dot(source, float3(.2126, .7152, .0722));
    float peak = max(source.r, max(source.g, source.b));
    float chroma = peak - min(source.r, min(source.g, source.b));
    float3 position;
    float geometry = ConveyorSurface(uv, position);

    float3 normal = cross(ddx(position), ddy(position));
    float upward = abs(normal.y) * rsqrt(max(dot(normal, normal), .00000001));
    float floorSurface = smoothstep(.52, .85, upward) * smoothstep(.24, .9, _WorldSpaceCameraPos.y - position.y);
    float roadLight = floorSurface * smoothstep(.086, .22, luma) * (1 - smoothstep(.33, .55, luma));
    float visibility = smoothstep(.021, .17, luma);
    float tone = saturate((luma - .028) * 2.20 + roadLight * .197);
    float uprightShade = lerp(.63, .76, smoothstep(.24, .46, luma));
    float surfaceShade = visibility * lerp(uprightShade, 1, floorSurface);
    float3 vegetation = lerp(ink, lerp(moss, olive, tone), surfaceShade);
    float3 sky = lerp(ink, skyTone, smoothstep(.02, .57, luma));
    // The sky and distant terrain converge on the same colour as the exterior fog builds.
    float3 view = position - _WorldSpaceCameraPos;
    float distanceToCamera = length(view);
    float elevation = abs(view.y) / max(distanceToCamera, .001);
    float hazeStrength = saturate(_DFWorldFogParams.x * 1.12) * _DFWorldFogExterior;
    float hazeStart = max(34, lerp(_DFWorldFogParams.y, _DFWorldFogParams.z, .18));
    float hazeEnd = max(hazeStart + 40, _DFWorldFogParams.z);
    float terrainHaze = smoothstep(hazeStart, hazeEnd, distanceToCamera) * hazeStrength;
    sky = lerp(sky, horizonTone, (1 - smoothstep(.015, .33, elevation)) * hazeStrength);

    // Red follows the chroma of pigmented surfaces, preserving the irregular outlines of painted blades.
    float redChroma = source.r - max(source.g * 1.06, source.b) - max(0, source.g - source.b) * .33;
    float oxideBias = max(0, redChroma);
    // Spread the hue transition farther in illuminated areas, where a jump in chroma is most visible.
    float chromaSoftness = lerp(.036, .215, smoothstep(.10, .27, luma));
    float rust = oxideBias / (oxideBias + chromaSoftness);
    rust *= smoothstep(.02, .103, luma) * (1 - smoothstep(.20, .46, luma));
    float3 graded = lerp(sky, vegetation, geometry);
    // Continuous hue blend at approximately equal display luminance.
    float oxideValue = dot(graded, float3(.2126, .7152, .0722));
    float shelteredRust = (1 - smoothstep(.11, .22, luma)) * smoothstep(.028, .115, oxideBias);
    float3 pigment = oxideValue * float3(2.66, .60, .30);
    graded = lerp(graded, pigment, saturate(rust + shelteredRust * .16) * geometry);
    graded = lerp(graded, horizonTone, terrainHaze * geometry);

    // Emissives keep their colour separation while the depthless sky stays cool.
    float warmSource = smoothstep(.08, .23, source.r - source.b) *
        smoothstep(.04, .16, source.g - source.b) * smoothstep(.30, .57, luma);
    float lightLevel = max(luma, peak * .87) + warmSource * .035;
    float chalkCore = smoothstep(.701, .782, luma) * (1 - smoothstep(.022, .14, chroma));
    float highlight = smoothstep(.535, .735, lightLevel) * geometry;
    float coolSignal = smoothstep(.066, .185, source.b - max(source.r, source.g)) *
        smoothstep(.16, .35, luma) * geometry * .59;
    graded = lerp(graded, lerp(lamplight, chalk, chalkCore * .86), highlight);
    graded = lerp(graded, signalLight, coolSignal);

    return SRGBToLinear(saturate(graded));
}

float3 FranksConveyorPalette(float3 linearColor, float2 uv, uint2 pixel, int mode)
{
    const float3 ink = float3(17, 17, 13) / 255.0;
    const float3 darkOlive = float3(51, 56, 26) / 255.0;
    const float3 olive = float3(135, 146, 68) / 255.0;
    const float3 darkRed = float3(101, 42, 37) / 255.0;
    const float3 red = float3(171, 82, 79) / 255.0;
    const float3 yellow = float3(255, 224, 47) / 255.0;

    // F6 uses ConveyorConceptPalette. The other studies share the original screen grade.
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
