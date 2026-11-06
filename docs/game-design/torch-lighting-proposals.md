# Torch visibility — render proposals (2026-11-04)

Status: proposals for user selection. No gameplay lighting values, scene geometry or prefab settings changed by the study.

## Verified baseline

Actual DarkFantasy_Test handheld Torch_Light is point intensity1.6,range6m,no shadows,color(1,.62,.28), at about0.62m height. Current eye height1.67m; held source is slightly behind the eye in the sampled rest pose. Four fixed courtyard torches each use9.5/range20. This establishes a weak and low handheld source relative to existing environment lights; not proof of every visibility complaint. Current PC path is ForwardPlus; the asset's per-object count4 does not establish a Forward per-object culling problem here.

Goal: readable nearby floor, obstacles and creatures roughly3–8m away while preserving cold fog, distant concealment, warm torch identity and approved ASCII B. This is a tuning target, not an accepted balance distance. Extra visibility should come from useful lighting, not global exposure or clearing all fog around the player.

## Actual Unity preview renders

Files: output/lighting-studies/2026-11-04/. Same temporary corridor, cloned material/pose of current Gloom Sprout, camera1920×1080, current ASCII settings, identical fog2–14m/.98, ambient and exposure. Actors at4.8m and10.5m. Existing scene lights temporarily disabled only during these isolated comparison renders, then restored. The corridor is illustrative and not a saved level; not a capture of the full courtyard's existing fixed-light overlap. No post-capture exposure/brightness adjustment.

| Variant | Settings | Trade-off |
|---|---|---|
| Current | One point1.6/range6, original orange | Baseline |
| A | One point6/range12, softer warm tint, no shadows | Low expected cost among improvements; greater coverage still shades more pixels than the baseline |
| B | Point4/range9 + broad120° spot6/range14, no shadows | More forward readability; two dynamic lights per torch, may feel more directional |
| C | A with hard real-time point shadows | Some extra occlusion/shape, small visual difference in this specific ASCII/fog view; higher shadow cost |

Contact sheet comparison.jpg; identical enlarged character crops character-detail.jpg; full PNGs and capture.txt. Source light height/position is identical in all variants. C/A mean byte image difference about0.038/255 in this sample; that is only image difference, not a perceptual or performance score. No FPS/GPU timing was measured.

## Proposed improvement plan

1. Select A or B visually; expose intensity/range/tint as one consistent torch recipe and preserve the selected profile through item prefab/builder updates. Keep fog and ASCII tuning fixed during this first pass.
2. Check hand/torch pose: place the physical flame in a useful forward/upward position while maintaining agreement between visible item and light. Do not silently move only the light far away from the flame. Validate standing, crouching, moving, looking down and a dropped/thrown torch. This positional change is not rendered in the present comparisons.
3. Retain cool low background fill and warm local readability. Keep flicker subtle, avoid fluctuating visibility or blowing nearby surfaces/glyphs to white. For static authored levels, consider baked environment lighting plus appropriate dynamic-character lighting; procedural levels need a separate strategy.
4. Validate one player and four visible torches. A keeps one no-shadow light per torch, B adds a second. Avoid enabling omnidirectional real-time shadows on every player by default; optionally budget one nearby shadowed source after profiling. Do not cull a torch merely because its flame is outside the frame: its light may illuminate visible geometry.
5. Measure GPU/frame cost in a development player at the accepted fixed canvas, checking overlapping illumination, shadow maps and draw calls before setting quality tiers. No numerical speedup is promised from these previews.

Tentative recommendation: A is the first budget-friendly candidate; B if forward readability is worth the additional light. C alone is poor value for this particular look based on the modest difference in the study. The user has not selected a variant yet.

## Technical references

- [Unity shadow mapping](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/shadows/shadow-realtime/shadow-mapping): a shadowed point source captures six directions; this does not mean the whole frame becomes six times slower.
- [Unity Forward/Forward+](https://docs.unity.com/en-us/engine/6000.5/manual/render-pipelines/universal-render-pipeline/introduction/urp-concepts/rendering-paths/forward-rendering-paths): Forward+ ignores the per-object additional-light limit.

## Revised direction after user feedback: darkness, not bright haze

User rejected the day-like blue-grey fog backdrop and readable unlit distant silhouettes; A/C also looked effectively identical. Accepted direction is genuine darkness revealed locally by a torch. Previous suggestion to keep fog color/ambient fixed is superseded for the next proposals. Numerical preset remains unapproved.

New actual Unity previews: output/lighting-studies/darkness-2026-11-04/. Same corridor, camera and characters; dark sky/void and near-black fog replace bright haze, ambient SH is reduced, ASCII colorLift.001/blackPoint.012 stop lifting unlit surfaces. Three subtle background levels captured with identical one-point torch6/range10/no shadows; dark-2 is shown as the main preview with a before/after sheet. No extra source, volumetric effect or shadow pass. Raw rendered brightness was not adjusted in image composition. Three small ambient variations are not offered as strongly distinct looks.

All transient lights, meshes and materials cleaned; original ambient mode/colors/probe and source lights restored, source ASCII material reapplied, no gameplay scene/prefab changes saved. User still needs to assess the proposed dark-2 balance.

## Short bright pool in a closed room

User found the dark preview dim yet reaching too far; requested fog and an enclosed room. New proposal output/lighting-studies/enclosed-short-2026-11-04/short-bright.png uses a fully enclosed room (ceiling and four walls), one point intensity10/range4.5/no shadows, very low ambient, dark distance fog strength1/color(.045,.052,.065)/start2.5/end8/softness10. Near actor moved to2.8m and far actor7.5m to demonstrate the lit/unlit zones; therefore not a pixel-matched before/after with the previous4.8m/10.5m study. Also captured a wider6/range6 alternative and torch-off reference in the same closed room. No post-render brightness adjustment. Preview only: no production tuning saved; original scene was KostopravAccessoriesDemo and its lights, ambient fields/SH and original fullscreen material binding were restored after temporary-study cleanup.

## Selected visual direction

User accepted the short-bright closed-room preview: «да, так будто лучше, реально темно». Use short-bright.png as the lighting reference for dark enclosed spaces: bright local warm illumination, short reach, genuinely dark unlit surroundings and dark fog concealing distance. This is selection of the visual proposal, not approval of an already integrated lighting feature. Preview numbers (point10/range4.5, fog2.5–8m) are initial tuning hypotheses; do not assume all outdoor/hub scenes should inherit them unchanged. Production scene/prefab settings remain unchanged pending implementation.
