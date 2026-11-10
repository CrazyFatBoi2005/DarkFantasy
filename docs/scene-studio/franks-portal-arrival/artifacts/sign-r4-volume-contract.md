# R4 sign volume handoff — source candidate

Owner: VFX specialist `/root/independent_judge`. Unity operator: arrival_integrator. Art acceptance pending native captures. No portal changes.

## Files and entry point

- `Assets/Game/Art/Wayfinding/MagicSignVolumeR4.shader`
- `Assets/Game/Editor/Wayfinding/MagicalSignVolumeR4Builder.cs`
- Call `DarkFantasy.EditorTools.MagicalSignVolumeR4Builder.Build(heading)` once on the newly built sign heading. Creates one visual child, no collider, no prefab/scene writes. Caller handles old effect removal and prefab integration.
- Generated shared assets: `Assets/Game/Art/Wayfinding/MagicSignSpatialNoiseR4.asset`, `MagicSignVolumeR4.mat`. Noise deterministic seed48317,32³ RGBA32, repeat/trilinear; no paid generation.

## Geometry and layout

Heading local+X aims at the actual waypoint. Child box scale must remain5.4×2.4×1.2: shader uses these canonical dimensions. Scale parent uniformly to resize the sign. Proxy itself is never shaded as a solid surface; backfaces bound a raymarch through3D density.

Contour: tail x=-2.35; shaft shoulder x=+1.4; tip x=+2.5. Shaft y±.72, arrowhead y±1.0. Density fades through z=.31..50. Text safe region width3.25×height.85, center x=-.25,y=0. Front glyph center z=-.20, back+.20, extrusion depth.10; text therefore resides inside the effect, not on a billboard outside it. Density around lettering reduced to38%.

## Snapshot parameters

Defaults in shader: cloud(.055,.15,.27), ridges(.13,.32,.5), contour(.22,.65,1.05); optical density4.5; contour radiance1.35;32 depth samples, range16–64. `_CaptureTime=-1` uses live time; nonnegative deterministic seconds for captures. Set back to-1 on final material. Colors are local shader properties, not a new global palette or exposure. Native palette C result remains unapproved until viewed.

Perspective and orthographic rays supported. Premultiplied alpha, transparent queue-10, ZWriteOff/CullFront/ZTestAlways. Opaque-depth termination enabled by `_UseSceneDepth=1`.

## Required integration checks

1. Camera must actually supply `_CameraDepthTexture`; request URP depth on the relevant camera, do not change global palette/exposure. A missing depth texture invalidates occlusion evidence with ZTestAlways.
2. Actual mesh glyph shader should be opaque/depth-writing with a compatible DepthOnly pass; test whichever depth-copy/prepass mode the actual camera uses. Raymarch terminates at opaque glyphs while rendering soft mist in front of them. Transparent glyph shader does not satisfy this contract.
3. Render an opaque test wall in front of half the sign: hidden part must disappear, not glow through. Then place geometry intersecting the cloud depth: front portion of cloud remains, back portion occludes. Check both perspective and orthographic.
4. In native224 and close oblique captures, check inside-letter readability, one clear tip, real thickness/parallax, no visible cube boundary, no metallic solid rim. Toggle cloud temporarily only for diagnostic glyph-depth comparison, then restore.
5. Record moving camera and independently advancing time for8seconds. A frame or geometry count does not prove shimmer/flow quality. Texture samples and ray steps need actual profiling; no performance claim yet.
6. Check ShaderUtil errors and front/back views. Root reviews combined sign independently; specialist must not independently approve own effect.

Known scope limits: opaque scene-depth occlusion only (transparent objects are not depth participants); no sound supplied; no in-game/target-device benchmark performed. The optical contour may need art tuning toward irregular wisps after the first native render. No further changes until that evidence arrives.

## Correction 1 after native preview

First native image showed uniform neon pipe and flat low-contrast interior. Replaced straight contour with40 sampled curved points (rounded tail and concave swept shoulders), thin noisy strands plus sparse external wisps, and sharper folded density. Strand breakup stays coherent through depth so integration does not average all gaps away. New local properties applied explicitly by helper: cloud(.025,.060,.105),ridge(.13,.27,.39),contour(.20,.45,.65),density5.2,strength.85. Bounds/glyph contract unchanged. Pending new native review; not accepted automatically.

## Correction 2 — final targeted art pass

Native correction1 demonstrated spatial cloud/wisps and opaque blocker occlusion, but dim contour, veiled letters and edge-view marching bands remained. Set64 samples, static per-pixel stratification, halved depth-direction cloud frequency, and sample-footprint-aware strand width (conserved integrated density). Added intermittent thin filament radiance(.42,.68,.85)×2.4 confined to existing strands/gaps; no global bloom/exposure. Central lettering cloud reduced to16% to preserve face/bevel contrast. Helper applies parameters on rebuild. Native final review/video pending. Integrator reports PC pipeline already requires depth; no speculative camera-mutating helper added. Mobile pipeline depth not established by that report.
