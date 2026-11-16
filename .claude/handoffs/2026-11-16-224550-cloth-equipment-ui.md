# Handoff: Approved cloth equipment UI and portrait crop correction

## Session Metadata
- Created: 2026-11-16 22:45; updated 23:11 local.
- Project: C:/Users/zakor/.codex/worktrees/ui-publish/Dark fantasy
- Branch: codex/equipment-ui
- Continues from: 2026-11-16-200157-gothic-equipment-focus.md. Current user instructions supersede older stone/arch next steps.

## Current State Summary
User approved the cloth/open-right-description concept and explicitly requested implementation and PR publication. Implemented cloth columns/title, wide readable owned-item drawer, minimal whole-paperdoll shift, real frozen character/item rendering, stable overview and actual skull bounds. User then observed avatar cropping during item selection. Corrected portrait raster in both axes to extend past the actual screen; projection/center compensation preserves overview and anatomical zoom. This full-screen crop correction passed61 focused tests and actual1080 Play review. Final font-atlas prewarm is compiling/testing now; publication is still pending. Latest user asked timing; stated an estimate5–10 minutes at23:10, not a guarantee.

## Important Context
- Approved reference: docs/ui/evidence/2026-11-16-cloth/approved-concept.png. Exactly4 clothing cells left,3 equipment cells right; empty reserve unlabeled. Open right card, no cloth there, no arch or heavy stone, no long header/footer rules.
- Keep actual shared Player, game meshes/materials, actual location, palette C and global8-fps pose cadence. No fake items, class picker or live-rig writes. Inspection and authoritative equip/hand activation remain separate.
- Anatomical zoom remains. Raster edges must leave through actual screen edges, not cut model mid-screen. The whole body is not promised in a close-up.
- No Unity MCP available. Native editor helper fixed-file requests are reliable. Never sync C# into proof during Play. Existing checkout reused; Herdr unavailable. No additional implementation agents permitted; read-only spec reviewer was required and approved.
- PR56 is existing OPEN DRAFT: https://github.com/CrazyFatBoi2005/DarkFantasy/pull/56 . Explicit user permission covers commit/push/update. Do not merge. Later-main/live-two-client integration remains open.

## Architecture Overview
EquipmentWindowView builds native legacy UI and cloth sprite. EquipmentHudLayout.PortraitViewport derives overscan from the full logical screen and paperdoll axis. PlayerEquipmentPanel supplies actual viewport size to EquipmentWorldView. EquipmentCharacterPreview resizes only its owned RT/aspect, retains copied standing geometry, and fits against logical portrait aspect so a wider raster never changes zoom. Real source pose remains unchanged. Unscaled camera smoothing remains. Texture changes force a redraw without rebuilding the replica.

## Critical Files
- Assets/Game/Scripts/UI/EquipmentWindowView.cs — cloth/open layout, list rows, safe-edge heading/help, font prewarm.
- Assets/Game/Scripts/UI/EquipmentHudLayout.cs —7-cell mapping, minimal drawer shift and full-screen overscan.
- Assets/Game/Scripts/UI/EquipmentCharacterPreview.cs — actual frozen geometry, whole-skull bounds, owned RT/aspect changes.
- Assets/Game/Scripts/UI/EquipmentWorldView.cs and Assets/Game/Scripts/Equipment/PlayerEquipmentPanel.cs — viewport binding/capture ownership.
- Assets/Game/Editor/GameplayHudLiveReview.cs — native tests/farm review; fixed-resolution commands, crop/pose checks, glyph diagnostics. Accepts an already-open equipment window without bypassing game gates.
- Assets/Game/Editor/EquipmentClothArt.cs — native point-filtered transparent9-slice import.
- docs/superpowers/specs/2026-11-16-cloth-equipment-implementation.md — approved contract/crop correction, read-only reviewer Approved.
- docs/ui/evidence/2026-11-16-cloth/README.md — CURRENTLY STALE counts/images until final runs copied.

## Work Completed
- Approved concept/spec/plan recorded. Commit896d761a contains initial spec/plan; implementation remains staged/unstaged, uncommitted at this checkpoint.
- Cloth backing generated with built-in image_gen, genuine alpha, copied to Assets/Game/Art/UI/AshenEquipment/Resources/UI/Cloth/Backing.png; native metadata copied from proof. Prompt/provenance in docs/ui/cloth-art.md.
- Earlier final visual reviews at1920x1080 and1280x720 passed with57 tests, but user then identified body crop. Those preserved screenshots are superseded for final evidence.
- Full both-axis overscan version passed61/61 at23:04:39, then actual1080 review at18:06:04Z with758 pose samples, zero drift/runtime errors; overview occupancy58.67%. Current raw output is this newer run.
- Found intermittent missing stat glyph prefixes after category changes. Native diagnostic shows256x256 dynamic atlas, full text mesh vertices, no inherited rect clipping. Added glyph prewarm following existing CastleUiFont pattern, before build/scale changes, plus current-UV regression test. This last change is NOT verified yet.

## Testing and Validation
Focused runner selects10 classes covering HUD/targeting/preview/UI/camera/framing/pose. Last clean result61/61 predates font prewarm/new UV test. Expected new total62. Prior unrelated WatcherMotionLab File.Replace teardown IOException failed one run; unchanged-source rerun passed. Do not count it as an accepted known-failure baseline. A review startup encountered equipment already open; helper now treats it as ready, preserving normal ownership/input rules.

## Immediate Next Steps
1. Wait for current native tests; inspect any failure, especially CategoryChangesKeepStatGlyphUvsCurrent. Do not trust stale tests.txt timestamps. Confirm zero new compile errors.
2. Run play-1080 and play-720. Inspect whole torso/hand, all six focuses, overview/drop/wall/Back/reopen and stat glyphs. Preserve each run before next overwrites output. UI glyph diagnostics are ui-glyphs-*.txt. Must fix confirmed defects before claiming completion.
3. Replace BOTH canonical evidence folders/XML/source hashes and update README/UI guide counts, actual camera sizes/samples/limits. Recompute source-match including WorldView and PlayerEquipmentPanel.
4. Fill final publication status, validate handoff, stage explicit own files (WorldView, PlayerEquipmentPanel, modified pose tests and spec were added AFTER original staged list). Exclude unrelated dirty art/settings. Commit, push codex/equipment-ui and update draft PR56 body/title; verify remote head. Show final native overview/selection images and PR link.

## Environment State
Proof editor21752: C:/Users/zakor/AppData/Local/Temp/df-hud-proof-20261116, Unity6000.5.10f1 DX11. Worker20072 is not a full editor. Primary editor closed. No force kills. Proof-only bootstrap is not shipped.
Requests: proof/output/gameplay-hud-live/request.txt = state/tests/play/play-1080/play-720/stop. Refresh: proof/output/ui-windows/live-validation/request.txt = refresh. Native log output/gameplay-hud-live/Editor-retry.log. Request state first and verify timestamp/Edit Mode before copying scripts. Current font prewarm source/tests were synced around23:09; tests command queued at23:10. Use login:false for shell calls to avoid occasional slow profile startup.

## Potential Gotchas
- A late uncompiled SetAsLastSibling line was removed again. Current source should match the tested compiled runtime; no title/footer overlap is seen in actual composition. Do not resurrect that line merely from prior notes.
- Current dynamic font prewarm requests Cyrillic/ASCII at logical and actual scaled/ceil point sizes. New UV test compares current glyph corners to mesh. Diagnose if it fails rather than suppressing errors.
- Native .meta files contain Unity-generated trailing spaces; keep them native. Use scoped diff checks excluding meta rather than altering scene/prefab YAML.
- Existing staged evidence is OLD; git add explicit final replacements after current verification.

## Deferred Items
Later-main integration, live second client, all locations/ultrawide/mobile safe areas and human artistic acceptance of implementation. No automatic merge or worktree cleanup.

## Workspace Differences
Preserve/exclude unrelated FarmNetworkLantern prefab, ArcticSentinel/PolarBear/SubfloorMagic materials, wayfinding/TMP fonts and package settings. Preserve untracked concept/output directories. No credentials, caches, machine configs, editor logs or proof bootstrap in Git.

## Update23:20
Full both-axis avatar correction passed native1080 with no internal model cuts. Font prewarm/UV checks passed62/62 but native masked hand list still intermittently lost stat prefixes. Isolated right details into its own non-pixel-perfect Canvas to split masked/unmasked batches. That version passed62/62 at23:19:41. Added explicit details CanvasGroup focus handling (overrideSorting stops parent raycast traversal) and a focus regression, expected63 tests; synced and refreshing now. Native screenshots and PR remain pending, canonical evidence still old. Latest63-source must be tested before final review/publication.

## Final implementation checkpoint — 2026-11-16 23:44

Implementation and Full HD verification are finished for this publication checkpoint. Native tests **63/63 passed** at23:35:09. Actual1920×1080 review started18:39:52Z and completed with runtime errors0,599 source-pose samples and zero drift/angle change. Overview occupancy58.67%; real drop/12m displacement, all six held/empty focuses, all7 cells, Back/reopen, gameplay gaze, near-wall/player displacement and real pickup passed. Raster extends beyond all four screen edges, so the model no longer hits an internal crop rectangle. Fixed1920×1080 was selected before review and restored on exit. Latest user explicitly said to finish publication.

The same PT Serif source now has a fixed48px custom-glyph import at Assets/Game/Art/Fonts/Resources/Fonts/PTSerif-Equipment.ttf, native metadata copied from proof. All17 authored source/asset/hash comparisons match. Canonical evidence has21 Full HD frames, fresh XML/report and the approved reference; old720 compatibility evidence is preserved locally under output, excluded from publication.

**Important unresolved limitation:** some right-card prefixes still disappear in head/torso frames despite static glyph atlas and independent Canvas. It is pre-existing, explicitly reproduced/documented, and NOT claimed fixed by63 tests. Do not resume speculative font/canvas changes under the pretext that they are nearly finished. Current user accepted finishing publication after this limitation was stated. PR stays draft; human visual review, later-main and live-two-client validation remain.

Immediate next actions at this checkpoint: commit/push the scoped files and update existing draft PR56. Record the verified remote head after publication. Do not merge or remove worktree. Earlier pending-test/720 instructions above are superseded.

## Verified publication

Implementation commit e82c533cbb8a1a9eecd674c2cf533c0df12934c9 was pushed successfully (23 LFS objects,17MB). GitHub API verified PR56 OPEN/DRAFT at that exact head with the updated cloth UI title/body and explicit text-rendering limitation. No merge. Publication goal for this checkpoint is complete; next work is user review and the separately documented renderer/integration follow-up.
