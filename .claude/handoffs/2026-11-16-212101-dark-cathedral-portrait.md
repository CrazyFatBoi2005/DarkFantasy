# Handoff: Dark Cathedral equipment and isolated real-player portrait

## Session Metadata
- Created: 2026-11-16 21:21, Asia/Qyzylorda.
- Project: C:/Users/zakor/.codex/worktrees/ui-publish/Dark fantasy
- Branch: codex/equipment-ui. Spec commit fb3858cbd; implementation/evidence commit677185b66 pushed. Draft PR56 title/body updated and its remote head verified at677185b663646dd5d17ac6e6e912088c0e6bfda9.

## Handoff Chain
Continues from and supersedes [.claude/handoffs/2026-11-16-200157-gothic-equipment-focus.md](2026-11-16-200157-gothic-equipment-focus.md). The user reproduced broken head/arms and a tiny character after its controlled54/54 result; do not treat that old report as acceptance.

## Current State Summary
B is implemented as an in-game checkpoint with detailed stone frames and a real-player isolated portrait. Final native53/53 passed at21:22:45; actual solo FranksConveyor review at16:23:36Z passed566 samples with zero source/replica drift and runtime errors0, including drop and a second actor position near a wall. Images/report/XML are in docs/ui/evidence/2026-11-16-cathedral. User's latest steering: match the UI art to the setting's low-poly/PSX renderer, show current result now, continue styling later, and remember the PR. Do not make more C# or art changes before showing this checkpoint. Intermittent UI clipping in hand/pants/wall captures remains explicitly open; keep PR draft.

## Work Completed
- Generated A/B concept previews; user explicitly chose B. Its art/spec reviewer approved the concrete implementation contract.
- Four original RGBA assets: slot, side panel, pointed character arch and outer facade. They contain no generated items, text or character. Canonical assets are under Assets/Game/Art/UI/AshenEquipment/Resources/UI/Cathedral with native-imported metadata.
- Larger1120×630 layout, native Cyrillic labels, stone frames, seven cells and the complete group shift during compatible-item browsing. Empty reserve stays blank.
- EquipmentCharacterPreview copies real render meshes/materials/bones, installed owned parts and the actual held item; no gameplay components, colliders, Animator or network object. Lighting/camera are separately owned. Replica/lights are active only during a synchronous draw; the portrait texture is reused after focus settles.
- WatcherClipAnimation transfers settled standing data to mapped destination bones only. Deleted the previous live-transform pose override. Restored copied head scale, external skull attachment and held grip. Game clocks, actual gaze and8-fps pose cadence unchanged.
- Fixed Watcher importer×100 double scale: BakeMesh(false) geometry is placed with unit world scale, matching existing revival approach. Fit uses drawn triangle indices, excluding unused modular-part vertices; bounds are explicit mesh-to-world even while inactive.
- Preview camera has an independent transparent viewport, frozen geometry and smooth anatomical focus; walls/drops cannot move it. Real dim location uses a level backdrop camera without changing the gameplay eye.
- Native focused tests cover actual model pixels, source pose/visibility restoration, visual-only composition, imported scale and unused vertices, bounds/framing, UI selection/filtering/shift, hand HUD and pickup.

## Critical Files
- Assets/Game/Scripts/UI/EquipmentCharacterPreview.cs — isolated copied/baked visual data and portrait rendering.
- Assets/Game/Scripts/UI/EquipmentWorldView.cs — actual location capture, portrait lifetime and availability, source eye ownership.
- Assets/Game/Scripts/UI/EquipmentWindowView.cs — stone layout, real image/text UI, seven cells and browsing.
- Assets/Game/Scripts/Equipment/PlayerEquipmentPanel.cs — binds both textures.
- Assets/Game/Scripts/Locomotion/Clips/WatcherClipAnimation.cs — CopyStandingPresentation; never rewrite source bones for UI.
- Assets/Game/Editor/EquipmentCathedralArt.cs — idempotent native sprite import/borders.
- Assets/Game/Editor/GameplayHudLiveReview.cs — fixed-file native tests and real FranksConveyor solo-host review.
- Assets/Game/Editor/Tests/EquipmentPresentationPoseTests.cs — name retained historically; now tests isolated replica/import scale.
- docs/ui/window-system.md and docs/superpowers/specs/2026-11-16-dark-cathedral-implementation.md — current behavior and contract.

## Decisions Made
User selected detailed charcoal stone Gothic architecture, pale carved edges and a substantial arch rather than simple line decoration. Preserve real game models, palette C, seven slots, empty reserve and retained right card. Inspection/equipping stay separate; no invented clothing or class picker. The isolated replica is an implementation choice needed to stop breaking live gameplay bones, not a new character asset.

## Validation
Final EditMode run53/53 passed at21:22:45. Final actual Play report at16:23:36Z passed: real lantern thumbnail/pickup/E prompt/occlusion, both held and empty six-category closeups, all7 cells, Back, preserved source gaze and actor position;566 render samples, max position/angle drift0, canonical standing=True, runtime errors0. Overview size0.9936089 before vs0.9996254 after real drop displaced12m. Inspected actual Watcher overview/head/forearm images; head and arms are naturally posed and the scale is correct. The final repeat also verified an actual1.2m displacement and wall.65m ahead, then restored the actor/wall. Some captures show UI clipping: keep it open despite logic-test success.

## Immediate Next Steps
1. Publication is complete:677185b66 pushed; draft PR56 has current53-test/566-sample results, actual screenshot links, next PSX art pass and known intermittent UI clipping. Do not merge. Verify current state before any later publication.
2. Current actual overview/head images are ready for the final reply; an overview was already shown in commentary. Current art is detailed stone, not yet the requested PSX styling. Preserve all imperfect evidence and state the open issue.
3. Next work: revise stone frame artwork toward larger low-poly facets/coarse textures while retaining Gothic B architecture; investigate intermittent UI clipping during manual portrait rendering. Re-check the real game states afterward. No new generation or implementation is requested before the current showing.

## Environment State
Only verification editor PID21752 plus asset worker20072 were active; verify fresh state before C# changes. Proof project C:/Users/zakor/AppData/Local/Temp/df-hud-proof-20261116, Unity6000.5.10f1. Native fixed files output/gameplay-hud-live/request.txt accept state/tests/play/stop; refresh via output/ui-windows/live-validation/request.txt=refresh. Check timestamps, not stale tests.txt/status.txt. Editor-retry.log contains old compile failures and repeated resolved entitlement404 noise; inspect only current segment. No Unity MCP tools. CUA inventory was unreliable; native harness needs no manual clicks. At most2 full editors; never edit scripts in live Play Mode. Do not use batch mode against this open project.

No environment variables or credentials are needed for runtime. GitHub REST credentials must remain in process memory and never be printed.

## Important Context / Gotchas
The actual Watcher uses separate floating skull and external installed-arm renderers plus importer scale100. Baking output then applying scale100 again explodes geometry. Part meshes retain unused vertices; do not fit their full vertex array. Preserve native metadata and import via Unity APIs, never manual prefab/scene YAML. Preview roots must stay inactive outside manual rendering so they cannot leak into ordinary world/item cameras. Shared Player prefab is canonical; no scene-specific player implementation.

## Workspace Preservation
Unrelated dirty FarmNetworkLantern prefab, ArcticSentinel/PolarBear/SubfloorMagic materials, FarmFont/SignFont/TMP fallback, ProBuilder/Vivox settings and generated outputs were preserved. Do not stage them with UI. No new worktree; Herdr was absent historically. Newer main is not merged into this feature; no claim of latest-main validation. PR56 remains draft for integration, two-client and broader screen/scene checks.

## Related Resources
- https://github.com/CrazyFatBoi2005/DarkFantasy/pull/56
- output/ui-concepts/2026-11-16-stone-gothic/B-dark-cathedral.png and README.md — approved concept, not an in-game screenshot.
- output/ui-concepts/2026-11-16-stone-gothic/production-frame-prompts.json — asset generation provenance.
- docs/game-design/color-palette.md — palette C unchanged.
- notes/01_геймдизайн.md — readability/feedback basis; rich frames surround readable contents.
