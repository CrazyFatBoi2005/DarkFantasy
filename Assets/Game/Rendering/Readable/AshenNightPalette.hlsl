#ifndef DARK_FANTASY_ASHEN_NIGHT_PALETTE
#define DARK_FANTASY_ASHEN_NIGHT_PALETTE

float3 AshenNightPalette(float3 linearColor, float warmLightPreservation)
{
    float3 color = LinearToSRGB(linearColor);
    float luma = dot(color, float3(.2126, .7152, .0722));
    const float3 stops[8] = {
        float3(5,6,9), float3(18,21,29), float3(44,45,53), float3(66,67,72),
        float3(89,91,89), float3(133,134,126), float3(189,186,169), float3(241,230,204)};
    const float knots[8] = {0, .045, .166, .256, .315, .50, .73, 1};
    float3 ramp = stops[0];
    [unroll] for (int k = 0; k < 7; k++)
    {
        float t = saturate((luma - knots[k]) / (knots[k + 1] - knots[k]));
        ramp += (stops[k + 1] - stops[k]) * lerp(t, smoothstep(.18, .82, t), .40);
    }
    float warm = smoothstep(.015, .12, color.r - color.b) * smoothstep(.005, .06, color.g - color.b);
    float chroma = lerp(.50, .95, saturate(warmLightPreservation) * warm);
    return SRGBToLinear(saturate(ramp / 255.0 + chroma * (color - luma)));
}

#endif
