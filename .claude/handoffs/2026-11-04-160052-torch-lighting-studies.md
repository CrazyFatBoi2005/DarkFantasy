# Handoff: torch lighting proposals and actual render comparisons

## Session Metadata
- Date:2026-11-04. Project:/Users/1nternetdirector/Unity/DarkFantasy.
- Request: plan visibility improvements, show multiple render examples and identify cheaper options. No implementation variant selected yet.
- Continues fog context from [route fog](2026-11-04-021719-route-fog.md); other chats have substantial concurrent character/equipment/scene edits.

## Current State Summary
Prepared three visual lighting proposals plus current baseline in actual Unity renders. All share an isolated temporary corridor, materials, current ASCII settings, camera and fixed fog. Produced contact sheet, enlarged character crops, full PNGs and capture metadata. Production light/prefab/scene tuning was not saved or changed. User still needs to select an approach.

## Important Context
User wants more useful torch visibility without losing the approved cold-fog/ASCII look, and cares about optimization. Render examples are controlled proposals, not captures of the actual courtyard's total lighting. Existing world lights were temporarily disabled during the comparison, then restored. Do not silently apply the preview numbers to every light, change fog density/exposure, or treat this request as an approved final lighting implementation. Current project has many unrelated dirty and untracked files; preserve them. No commit/push/merge performed.

## Verified Facts
Handheld Torch_Light: point intensity1.6,range6,no shadows,color(1,.62,.28),light height about.62m versus eye1.67m. At sampled rest pose the source is slightly behind the eye. Fixed courtyard torches:9.5/range20. Current PC renderer is ForwardPlus; asset per-object setting4 is not a Forward per-object-limit defect in this path. Additional-light shadows supported. Baked character meshes came from the actual GloomSprout_Preview at its current pose.

## Work Completed
- A: one point6/range12, less saturated warm tint,no shadows.
- B: point4/range9 plus broad120-degree spot6/range14,no shadows.
- C: A with hard point shadows.
- Baseline: current1.6/range6; also captured torch-off reference.
- Identical camera1920×1080, current ASCII B settings, fog2–14m/.98, ambient, exposure, props and source position. Character distances4.8m/10.5m. Source light height/position retained across every option.
- All temporary geometry/materials/baked meshes/controllers cleaned up in finally. Verified zero temporary study roots and original Moonlight1.8 and handheld1.6/range6 enabled state restored.
- Existing unrelated Unity audio-reset/AI NoSubscription console errors were present before capture; no new study C# or shader error was observed.

## Critical Files
- docs/game-design/torch-lighting-proposals.md — proposals, plan, exact settings, limitations and official sources.
- output/lighting-studies/2026-11-04/comparison.jpg — current/A/B/C grid.
- output/lighting-studies/2026-11-04/character-detail.jpg — identical enlarged character crop.
- output/lighting-studies/2026-11-04/index.html — gallery.
- output/lighting-studies/2026-11-04/capture.txt — capture setup.
- Assets/Game/Editor/TorchItemSetup.cs — current handheld-light recipe (unchanged).
- Assets/Game/Editor/ColdFogLighting.cs — accepted environment recipe (unchanged).

## Decisions and Proposals
No new accepted lighting decision. Tentative recommendation A for low expected cost; B if forward readability justifies an extra light. C gives only modest difference in this particular ASCII/fog image and adds point-shadow cost. Point shadows capture six directions according to official Unity docs; do not translate that into a six-times frame-cost claim. No GPU/FPS benchmark or numerical speedup measured.

Proposed stages: choose visual preset; align physical torch/hand pose with useful flame placement; keep fog/ASCII fixed while tuning near readability; subtle flicker without brightness pumping; budget local/remote shadows and far-light influence for four-player overlap; development-player GPU measurements before quality tiers. Stationary baked lighting is a separate candidate for authored static levels, not a blanket solution for procedural scenes. Never cull a light based only on whether its flame is inside the camera frame.

## Validation
Visually inspected all full PNGs; baseline versus A clearly changes face/crate visibility, B adds forward lighting, C has small shadow-region changes. Actual C/A mean byte image difference about.038/255; not a perceptual or performance metric. No exposure adjustments to contact sheets/crops. Scene and gameplay lighting remain unchanged. No tests/build needed for this temporary render-only study; no implementation change is claimed.

## Immediate Next Steps
1. Show comparison and close crops inline, explain A/B/C expected costs and staged plan.
2. User selects a variant or requests another visual balance.
3. Only then implement approved lighting adjustments, preserve current fog, check real scene/hand pose and four-player lighting budget.

## Blockers/Open Questions
No tooling blocker. Visual selection and acceptable forward-fill directionality remain undecided. GPU costs unmeasured. Physical pose correction is proposed but not included in these renders.

## Environment State
Live Unity MCP mcp__unityMCP works. Editor was not playing, active DarkFantasy_Test. Captures used transient world geometry at offset9000 to avoid other scene content and did not save the scene. Existing source ASCII material binding reapplied after cleanup. No new running background process or credentials stored.

## User correction and darkness previews

User rejected bright day-like fog and readable unlit silhouettes, rather than asking only for stronger torch light. New requirement: darkness locally revealed by the torch. Preview output/lighting-studies/darkness-2026-11-04/dark-2.png and before-after.jpg show dark void/fog, very low ambient and lower ASCII lift (same240/45%); one point6/range10/no shadows. Near actor4.8m remains warm-lit; actor10.5m nearly disappears. Small ambient alternatives dark-1/dark-3 also captured but differences are subtle, not a meaningful three-way choice. Numeric profile not approved. Live study restored original ambient fields/SH, lights and source ASCII binding; no gameplay assets saved. Next: show before/after and full dark preview; user assesses before implementation.

## Current pending preview: short bright torch and dark fog indoors

User: dark version is closer but the torch feels dim while reaching too far; requested fog and a closed room. Created actual Unity renders in output/lighting-studies/enclosed-short-2026-11-04/ with ceiling/four walls, dark distance fog2.5–8m/strength1 and a stronger short point10/range4.5/no shadows. Near actor2.8m/far7.5m, so not a pixel-matched comparison to older scene actor distances. Main preview short-bright.png; wider comparison softer-wide.png and torch-off.png; exact setup in capture.txt. Temporary study in active KostopravAccessoriesDemo used prefab ASCII references because no scene ASCII component existed; original feature.passMaterial and all lights/ambient restored. No production changes or numeric approval. Next: user assesses this concentrated light pool before implementation.

## Selected direction

User accepted the latest short-bright indoor preview as genuinely dark. Preserve this visual target for future integration: bright warm short torch pool and dark fog/background, no readable distant unlit silhouettes. This was approval of a render proposal, not an implemented feature; no automatic post-implementation review is triggered yet. No code or scene lighting integration performed. Numeric values remain initial tuning hypotheses; do not apply to every outdoor/hub scene without checking scope.
