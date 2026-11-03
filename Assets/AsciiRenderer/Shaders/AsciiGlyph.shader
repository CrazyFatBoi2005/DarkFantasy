Shader "Hidden/AsciiRenderer/Glyph"
{
    Properties
    {
        [HideInInspector] _MainTex("Graphics.Blit Source", 2D) = "white" {}
        _GlyphAtlas("Glyph Atlas", 2D) = "white" {}
        _EffectEnabled("Effect Enabled", Float) = 1
        _StyleStrength("ASCII Strength", Range(0,1)) = 1
        _ColdFogStrength("Cold Fog Strength", Range(0,1)) = 0
        _ColdFogStart("Cold Fog Start (m)", Float) = 2
        _ColdFogEnd("Cold Fog End (m)", Float) = 14
        _ColdFogColor("Cold Fog Color (post-processed)", Color) = (0.28,0.31,0.38,1)
        _Columns("Columns", Float) = 64
        _GlyphAspectRatio("Glyph Width / Height", Float) = 0.58
        _Gamma("Luminance Gamma", Float) = 0.65
        _LumaExposure("Luminance Exposure", Float) = 1.2
        _CharacterOffset("Character Offset", Float) = 0
        _MinimumGlyphIndex("Minimum Glyph Index", Float) = 1
        _LocalContrastStrength("Local Contrast Strength", Float) = 0.2
        _ColorGain("Color Gain", Float) = 2
        _ColorLift("Color Lift", Float) = 0.12
        _BackgroundColor("Background", Color) = (0.0235,0.0627,0.0941,1)
        _PreserveSourceColor("Preserve Source Color", Float) = 1
        _GlyphColor("Single Glyph Color", Color) = (0.88,0.95,0.90,1)
        _GlyphAlpha("Glyph Alpha", Float) = 1
        _BackgroundOpacity("Background Opacity", Float) = 1
        _BlackPoint("Black Point", Float) = 0
        _BlackKnee("Black Knee", Float) = 0.05
        _GlyphCount("Glyphs In Atlas", Float) = 10
        _RampCount("Ramp Glyphs", Float) = 10
        _EdgeSensitivity("Edge Sensitivity", Float) = 0
        _DepthFadeDistance("Depth Fade Distance", Float) = 0
        _DitherStrength("Dither Strength", Float) = 0
        _QuestionBase("First Question Glyph", Float) = 0
        _QuestionCount("Question Glyphs", Float) = 0
        _UnknownCellSizeOS("Unknown Pattern Tile Size (object space)", Float) = 0.25
        _UnknownPattern("Unknown Pattern", 2D) = "black" {}
        _UnknownColor("Unknown Glyph Color", Color) = (1,1,1,1)
        _UnknownDensity("Unknown Fill Density", Float) = 1
        _GlyphGutter("Atlas Gutter Fraction", Float) = 0
        [HideInInspector] _HeadImpact("Head Impact (strength, elapsed)", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "AsciiGlyph"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex AsciiVert
            #pragma fragment Frag
            #pragma multi_compile_local _ _SOURCE_MAIN_TEX
            #pragma multi_compile_local _ _ASCII_LOCAL_CONTRAST

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float _DFWorldFogActive;
            float4 _DFWorldFogParams;
            float4 _DFWorldFogColor;
            TEXTURE2D(_GlyphAtlas);
            SAMPLER(sampler_GlyphAtlas);
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            struct AsciiAttributes
            {
                float4 positionOS : POSITION;
                float2 texcoord : TEXCOORD0;
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings AsciiVert(AsciiAttributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                #if defined(_SOURCE_MAIN_TEX)
                    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                    output.texcoord = input.texcoord;
                    #if UNITY_UV_STARTS_AT_TOP
                        if (_MainTex_TexelSize.y < 0.0)
                            output.texcoord.y = 1.0 - output.texcoord.y;
                    #endif
                #else
                    output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                    output.texcoord = DYNAMIC_SCALING_APPLY_SCALEBIAS(
                        GetFullScreenTriangleTexCoord(input.vertexID));
                #endif

                return output;
            }

            CBUFFER_START(UnityPerMaterial)
                float4 _GlyphAtlas_TexelSize;
                float4 _BackgroundColor;
                float4 _GlyphColor;
                float _EffectEnabled;
                float _StyleStrength;
                float _ColdFogStrength;
                float _ColdFogStart;
                float _ColdFogEnd;
                float4 _ColdFogColor;
                float _Columns;
                float _GlyphAspectRatio;
                float _Gamma;
                float _LumaExposure;
                float _CharacterOffset;
                float _MinimumGlyphIndex;
                float _LocalContrastStrength;
                float _ColorGain;
                float _ColorLift;
                float _PreserveSourceColor;
                float _GlyphAlpha;
                float _BackgroundOpacity;
                float _BlackPoint;
                float _BlackKnee;
                float _GlyphCount;
                float _RampCount;
                float _EdgeSensitivity;
                float _DepthFadeDistance;
                float _DitherStrength;
                float _QuestionBase;
                float _QuestionCount;
                float _UnknownCellSizeOS;
                float4 _UnknownColor;
                float _UnknownDensity;
                float _GlyphGutter;
                float4 _HeadImpact;
            CBUFFER_END

            // Written by UnknownMaskFeature: alpha flags an object nobody has identified, rg carry
            // the surface coordinate the '?' pattern is laid out in.
            TEXTURE2D(_UnknownMask);
            SAMPLER(sampler_UnknownMask);
            TEXTURE2D(_UnknownPattern);
            SAMPLER(sampler_UnknownPattern);

            // Stable per-cell hash. Deliberately time invariant: the same cell must get the same
            // offset every frame, otherwise the dither becomes the flicker of artefact A3.
            float CellHash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float SceneEyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            float Saturation(float3 rgb)
            {
                float high = max(rgb.r, max(rgb.g, rgb.b));
                float low = min(rgb.r, min(rgb.g, rgb.b));
                return high - low;
            }

            half4 SampleSource(float2 sourceUV)
            {
                #if defined(_SOURCE_MAIN_TEX)
                    return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, sourceUV, 0.0);
                #else
                    return SAMPLE_TEXTURE2D_X_LOD(
                        _BlitTexture, sampler_LinearClamp, sourceUV, _BlitMipLevel);
                #endif
            }

            float SourceLuminance(float3 rgb)
            {
                return dot(max(rgb, 0.0), float3(0.2126, 0.7152, 0.0722));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float glyphCount = max(_GlyphCount, 1.0);
                float rampCount = clamp(_RampCount, 1.0, glyphCount);
                float2 sourceUV = input.texcoord;

                // Keep the missing-dependency path safe: one source sample and no atlas access.
                if (_EffectEnabled < 0.5)
                    return SampleSource(sourceUV);

                #if defined(_SOURCE_MAIN_TEX)
                    // Graphics.Blit does not guarantee that _ScaledScreenParams matches the
                    // destination RenderTexture. Input and output dimensions are identical in
                    // AsciiImageProcessor, so the bound source texel size is canonical here.
                    float2 targetSize = max(_MainTex_TexelSize.zw, 1.0);
                #else
                    float2 targetSize = max(_ScaledScreenParams.xy, 1.0);
                #endif
                float2 destinationUV = input.positionCS.xy / targetSize;
                float impactBrightness = 1.0;
                // Uniform zero bypass keeps the normal renderer identical. Displace both source
                // cells and glyph coverage in this pass: tears split the whole image, not an overlay.
                if (_HeadImpact.x > 0.0)
                {
                    float tick = floor(_HeadImpact.y * 13.0);
                    float band = floor(destinationUV.y * 23.0);
                    float hash = CellHash(float2(band, tick));
                    float tear = step(0.64, hash);
                    float shift = (hash - 0.5) * 0.13 * tear * _HeadImpact.x;
                    destinationUV.x = saturate(destinationUV.x + shift);
                    float dimBand = step(0.88, CellHash(float2(band + 19.0, tick)));
                    float flicker = CellHash(float2(tick, 7.0));
                    impactBrightness = 1.0 - _HeadImpact.x * (0.12 + 0.20 * flicker + 0.27 * dimBand);
                }
                float rows = max(1.0, round(
                    _Columns * (targetSize.y / targetSize.x) * _GlyphAspectRatio));
                float2 grid = float2(_Columns, rows);
                float2 cell = floor(destinationUV * grid);
                float2 centerDestinationUV = (cell + 0.5) / grid;

                // Move transformed source UV to the canonical cell center. Derivatives preserve
                // render-target flips and dynamic-resolution transforms supplied by the blit path.
                float2 centerPixel = centerDestinationUV * targetSize;
                float2 pixelOffset = centerPixel - input.positionCS.xy;
                float2 centerSourceUV = sourceUV
                    + ddx(sourceUV) * pixelOffset.x
                    + ddy(sourceUV) * pixelOffset.y;

                // Fast variant uses one source fetch. The local-contrast variant adds four
                // cardinal cell-center fetches without changing the pure-ASCII composite.
                half4 source = SampleSource(centerSourceUV);

                float luminance = SourceLuminance(source.rgb);
                float contrastLuminance = luminance;
                #if defined(_ASCII_LOCAL_CONTRAST)
                    float2 sourceStepX = ddx(sourceUV) * (targetSize.x / grid.x);
                    float2 sourceStepY = ddy(sourceUV) * (targetSize.y / grid.y);
                    float l1 = SourceLuminance(SampleSource(centerSourceUV + sourceStepX).rgb);
                    float l2 = SourceLuminance(SampleSource(centerSourceUV - sourceStepX).rgb);
                    float l3 = SourceLuminance(SampleSource(centerSourceUV + sourceStepY).rgb);
                    float l4 = SourceLuminance(SampleSource(centerSourceUV - sourceStepY).rgb);
                    float localMin = min(luminance, min(min(l1, l2), min(l3, l4)));
                    float localMax = max(luminance, max(max(l1, l2), max(l3, l4)));
                    float localNormalized = saturate(
                        (luminance - localMin) / (localMax - localMin + 0.05));
                    contrastLuminance = lerp(
                        luminance,
                        localNormalized,
                        saturate(_LocalContrastStrength));
                #endif

                // Black point rescales the tonal range so shadows fall to a real zero instead of
                // dithering; the knee keeps the cutoff from turning into a hard banding edge.
                float blackPoint = saturate(_BlackPoint);
                float blackKnee = max(_BlackKnee, 1e-4);
                float shadowGate = smoothstep(blackPoint, blackPoint + blackKnee, contrastLuminance);
                float toneInput = saturate(
                    (contrastLuminance - blackPoint) / max(1e-4, 1.0 - blackPoint));

                float mapped = pow(
                    max(saturate(toneInput * _LumaExposure), 1e-5),
                    max(_Gamma, 0.05));

                float2 cellStepX = ddx(sourceUV) * (targetSize.x / grid.x);
                float2 cellStepY = ddy(sourceUV) * (targetSize.y / grid.y);

                // A6: with distance the alphabet shrinks and the tone drops, so depth reads as
                // depth instead of every spire arriving at the same density.
                float eyeDepth = SceneEyeDepth(centerSourceUV);
                float depthFade = _DepthFadeDistance > 0.0
                    ? saturate(eyeDepth / _DepthFadeDistance)
                    : 0.0;
                mapped *= lerp(1.0, 0.55, depthFade);
                float topRampIndex = max(lerp(rampCount - 1.0, 2.0, depthFade), 1.0);

                // A14: edges live in normals and depth, not in luminance. Where the cell straddles
                // one, the ramp glyph is replaced by a stroke aligned with the edge.
                bool isEdge = false;
                float directionalIndex = 0.0;
                if (_EdgeSensitivity > 0.0 && rampCount < glyphCount)
                {
                    float3 normalCenter = SampleSceneNormals(centerSourceUV);
                    float depthLeft = SceneEyeDepth(centerSourceUV - cellStepX);
                    float depthRight = SceneEyeDepth(centerSourceUV + cellStepX);
                    float depthDown = SceneEyeDepth(centerSourceUV - cellStepY);
                    float depthUp = SceneEyeDepth(centerSourceUV + cellStepY);

                    float3 normalLeft = SampleSceneNormals(centerSourceUV - cellStepX);
                    float3 normalRight = SampleSceneNormals(centerSourceUV + cellStepX);
                    float3 normalDown = SampleSceneNormals(centerSourceUV - cellStepY);
                    float3 normalUp = SampleSceneNormals(centerSourceUV + cellStepY);

                    // A flat floor seen at a grazing angle has a huge *first* depth difference,
                    // so using it lit up every cell of the ground plane. Curvature (the second
                    // difference) is ~0 on any flat surface and spikes only at a real silhouette.
                    float invDepth = 1.0 / max(eyeDepth, 0.01);
                    float curvatureX = abs(depthRight + depthLeft - (2.0 * eyeDepth)) * invDepth;
                    float curvatureY = abs(depthUp + depthDown - (2.0 * eyeDepth)) * invDepth;
                    float normalBreakX = 1.0 - saturate(dot(normalRight, normalLeft));
                    float normalBreakY = 1.0 - saturate(dot(normalUp, normalDown));

                    // Sign comes from the first difference, magnitude from the break itself.
                    float gradientX = (curvatureX + normalBreakX) * sign(depthRight - depthLeft + 1e-6);
                    float gradientY = (curvatureY + normalBreakY) * sign(depthUp - depthDown + 1e-6);

                    float edge = length(float2(gradientX, gradientY));
                    float threshold = lerp(0.6, 0.05, saturate(_EdgeSensitivity));
                    if (edge > threshold)
                    {
                        // The stroke follows the edge, which is perpendicular to the gradient.
                        float tangent = atan2(gradientY, gradientX) + 1.5707963;
                        float sector = fmod(tangent + 6.2831853, 3.1415927) / 0.7853981;
                        float bin = fmod(floor(sector + 0.5), 4.0);
                        // 0 -> horizontal, 1 -> slash, 2 -> vertical, 3 -> backslash
                        directionalIndex = bin == 0.0 ? 2.0 : (bin == 1.0 ? 1.0 : (bin == 2.0 ? 0.0 : 3.0));
                        isEdge = true;
                    }
                }

                // A1: a stable per-cell offset breaks banding on grazing surfaces. It is muted on
                // edge cells — noise there is exactly what eats the silhouettes.
                float dither = isEdge ? 0.0 : (CellHash(cell) - 0.5) * _DitherStrength;

                float rawGlyphIndex = floor((mapped + dither) * rampCount + _CharacterOffset);
                float glyphIndex = clamp(
                    max(rawGlyphIndex, round(_MinimumGlyphIndex)),
                    0.0,
                    topRampIndex);

                if (isEdge)
                {
                    glyphIndex = rampCount + directionalIndex;
                }

                // Unknown objects: five taps decide the cell by majority, ties go to "known" so the
                // silhouette does not grow a ragged halo of '?'.
                bool useCoarseCell = false;
                float unknownInk = 0.0;
                if (_QuestionCount > 0.5)
                {
                    // Sampled and differentiated outside the per-pixel branch below: derivatives
                    // taken inside divergent control flow are undefined, which silently killed the
                    // adaptive cell size.
                    float2 maskSurfaceUV = SAMPLE_TEXTURE2D(
                        _UnknownMask, sampler_PointClamp, sourceUV).rg;

                    // Derivatives must be taken here, in uniform control flow, and handed to the
                    // pattern sample explicitly: inside the per-pixel branch below they would be
                    // undefined, and the hardware could not pick a mip level.
                    float2 patternUV = maskSurfaceUV / max(_UnknownCellSizeOS, 1e-4);
                    float2 patternDDX = ddx(patternUV);
                    float2 patternDDY = ddy(patternUV);


                    // Five taps decide only the flag; alpha carries it, rgb carries the position.
                    float maskSum =
                        SAMPLE_TEXTURE2D(_UnknownMask, sampler_PointClamp, centerSourceUV).a
                        + SAMPLE_TEXTURE2D(_UnknownMask, sampler_PointClamp, centerSourceUV + cellStepX * 0.35).a
                        + SAMPLE_TEXTURE2D(_UnknownMask, sampler_PointClamp, centerSourceUV - cellStepX * 0.35).a
                        + SAMPLE_TEXTURE2D(_UnknownMask, sampler_PointClamp, centerSourceUV + cellStepY * 0.35).a
                        + SAMPLE_TEXTURE2D(_UnknownMask, sampler_PointClamp, centerSourceUV - cellStepY * 0.35).a;

                    if (maskSum > 2.5)
                    {
                        useCoarseCell = true;
                        isEdge = false;

                        // Object space, not screen space: a screen lattice lets the marks slide
                        // across the object as the camera moves. Object space rides along with the
                        // prop, so it survives both movement and rotation.
                        //
                        // The checkerboard itself lives in a tiling texture rather than an analytic
                        // lattice. Any analytic cell must pick a discrete size, and crossing a size
                        // step re-tiles every mark in front of the player; mipmaps blend between
                        // scales continuously instead, so walking up to an object stays quiet.
                        unknownInk = SAMPLE_TEXTURE2D_GRAD(
                            _UnknownPattern, sampler_UnknownPattern,
                            patternUV, patternDDX, patternDDY).r;
                    }
                }

                float2 localUV = frac(destinationUV * grid);
                // Inset by the atlas gutter so bilinear taps at a cell edge land on empty padding
                // instead of the neighbouring glyph.
                float gutter = saturate(_GlyphGutter);
                float2 tileMin = float2((glyphIndex + gutter) / glyphCount, gutter);
                float2 tileMax = float2((glyphIndex + 1.0 - gutter) / glyphCount, 1.0 - gutter);

                // Cells smaller than the 20x20 glyph tile cannot be resolved by a single tap:
                // one point lands either on a stroke or in a gap, which reads as harsh dither.
                // A rotated 2x2 pattern integrates coverage instead, so tone stays continuous.
                const float2 tapStep = float2(0.25, 0.25);
                float glyphMask;
                if (useCoarseCell)
                {
                    // The pattern texture already resolved the mark, including its mip level.
                    glyphMask = unknownInk;
                }
                else
                {
                glyphMask =
                    SAMPLE_TEXTURE2D(_GlyphAtlas, sampler_GlyphAtlas,
                        lerp(tileMin, tileMax, saturate(localUV + float2(-tapStep.x, -tapStep.y) * 0.5))).r
                    + SAMPLE_TEXTURE2D(_GlyphAtlas, sampler_GlyphAtlas,
                        lerp(tileMin, tileMax, saturate(localUV + float2(tapStep.x, -tapStep.y) * 0.5))).r
                    + SAMPLE_TEXTURE2D(_GlyphAtlas, sampler_GlyphAtlas,
                        lerp(tileMin, tileMax, saturate(localUV + float2(-tapStep.x, tapStep.y) * 0.5))).r
                    + SAMPLE_TEXTURE2D(_GlyphAtlas, sampler_GlyphAtlas,
                        lerp(tileMin, tileMax, saturate(localUV + float2(tapStep.x, tapStep.y) * 0.5))).r;
                glyphMask *= 0.25;
                }

                // A7: chroma takes the most saturated sample in the cell instead of the average.
                // A small bright magic source must not grey out exactly when it matters.
                float3 chroma = source.rgb;
                float bestSaturation = Saturation(chroma);
                float3 candidates[4] = {
                    SampleSource(centerSourceUV + cellStepX * 0.35).rgb,
                    SampleSource(centerSourceUV - cellStepX * 0.35).rgb,
                    SampleSource(centerSourceUV + cellStepY * 0.35).rgb,
                    SampleSource(centerSourceUV - cellStepY * 0.35).rgb
                };
                for (int tap = 0; tap < 4; tap++)
                {
                    float candidateSaturation = Saturation(candidates[tap]);
                    if (candidateSaturation > bestSaturation)
                    {
                        bestSaturation = candidateSaturation;
                        chroma = candidates[tap];
                    }
                }

                float3 preserved = max(0.0, chroma * _ColorGain + _ColorLift);
                float3 glyphRgb = lerp(
                    _GlyphColor.rgb,
                    preserved,
                    saturate(_PreserveSourceColor));

                // '?' is information, not shading. It ignores albedo and lighting entirely, so an
                // unknown object reads the same in shadow, in torchlight and against any material.
                if (useCoarseCell)
                {
                    glyphRgb = _UnknownColor.rgb;
                }
                // Per-glyph alpha: coverage drives both the composite and the output alpha, so
                // the cell gaps can keep the scene underneath instead of a flat background slab.
                // Unknown cells also bypass the black point: a hint that disappears in shadow is
                // not a hint.
                float unknownGate = useCoarseCell ? 1.0 : shadowGate;
                float coverage = saturate(glyphMask * saturate(_GlyphAlpha) * unknownGate);
                float backgroundOpacity = saturate(_BackgroundOpacity);
                float3 backdrop = lerp(source.rgb, _BackgroundColor.rgb, backgroundOpacity);
                float3 composite = lerp(backdrop, glyphRgb, coverage);
                float alpha = max(coverage, backgroundOpacity * _BackgroundColor.a);
                // Unknown hints conceal identity, so never blend the original albedo through them.
                float strength = useCoarseCell ? 1.0 : saturate(_StyleStrength);
                float2 detailUV = sourceUV + ddx(sourceUV) * (destinationUV.x * targetSize.x - input.positionCS.x);
                float3 styled = lerp(SampleSource(detailUV).rgb, composite, strength);
                // Fog follows per-pixel scene depth rather than glyph-cell depth, preserving silhouettes.
                // The transformed UV keeps scene detail, fog and head-impact tears aligned.
                if (_DFWorldFogActive > .5)
                {
                    float rawDepth = SampleSceneDepth(detailUV);
                    #if !UNITY_REVERSED_Z
                        rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                    #endif
                    float d = distance(ComputeWorldSpacePosition(detailUV, rawDepth, UNITY_MATRIX_I_VP), _WorldSpaceCameraPos);
                    float fog = smoothstep(_DFWorldFogParams.y, max(_DFWorldFogParams.y+.01,_DFWorldFogParams.z),d)*_DFWorldFogParams.x;
                    // Fog is already in the source. Fade generated glyph contrast, not
                    // transparent emission: a nearby ember must survive even over sky depth.
                    styled = useCoarseCell ? lerp(styled,_DFWorldFogColor.rgb,fog)
                        : lerp(styled,SampleSource(detailUV).rgb,fog);
                }
                if (_ColdFogStrength > 0.0)
                {
                    float fogDepth = SceneEyeDepth(detailUV);
                    float fog = smoothstep(_ColdFogStart, max(_ColdFogStart + 0.01, _ColdFogEnd), fogDepth);
                    // Distant geometry and sky converge to the same atmosphere color.
                    // Unknown bodies/marks also attenuate, without revealing original albedo.
                    styled = lerp(styled, _ColdFogColor.rgb, fog * saturate(_ColdFogStrength));
                }
                return half4(styled * impactBrightness, lerp(1.0, alpha, strength));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
