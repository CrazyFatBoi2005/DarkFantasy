# Cloth equipment UI — Full HD verification

**Canonical design target:16:9,1920×1080**, per the user's latest instruction. The [approved concept](approved-concept.png) is a generated reference. PNGs under1080/ are unedited Unity Game view captures from the real FranksConveyor solo host, shared Player and authored starting lantern. No generated player, item or location replaces game content. Only decorative cloth is generated: [asset/provenance and prompt](../../cloth-art.md).

## Current result

- Unity6000.5.10f1 DX11, native focused EditMode **63/63 passed** at23:35:09 local on2026-11-16. [XML](native-tests.xml), [summary](tests.txt).
- [Actual1920×1080 Play report](1080/play-report.txt): overview, held/empty head/torso/bracers/pants/amulet/hand focus, populated hand chooser, Back/reopen, drop displaced12m, source gaze, second player position1.2m away and solid wall0.65m ahead, actual E pickup/occlusion/occupied hand. Runtime errors0; all seven cells stay available. Overview body occupies58.67% of the full viewport; actor stays unmoved by inspection.
- Both-axis raster overscan places every portrait edge outside the screen. Actual RT aspect changes independently of logical framing, so zoom and center stay stable. No internal rectangle cuts the model; close-ups may naturally extend beyond the screen edge. Actual skull geometry remains inside its head focus.
- Real candidate inspection updates the right card separately from equipping/activation. Empty clothing categories grant no fake gear. The reserve slot remains unlabeled.
- The same PT Serif source is imported as a fixed48px custom glyph atlas for equipment, preserving the typeface while preventing dynamic atlas repacking. [Native font metadata](../../../../Assets/Game/Art/Fonts/Resources/Fonts/PTSerif-Equipment.ttf.meta). The description has an independent Canvas batch and explicit focus/alpha/raycast handling. Regression tests cover current glyph UVs after populated hand selection and both focus groups.
- [Source SHA256 comparison](source-match.json): authored UI code, cloth/font import metadata and unchanged shared Player match the physical proof copy.

The earlier56/57 attempt hit a WatcherMotionLab File.Replace IOException during test teardown; an unchanged-source rerun passed. Later intermediate glyph checks exposed raster-size assumptions and drove the fixed-atlas correction. The supplied XML is the final clean63-test run; failures were not accepted as a baseline. Earlier720 compatibility frames are preserved locally outside this final evidence pack and are not the design reference.

## Remaining draft limitation

Intermittent missing prefixes in right-card text remain reproducible in some head/torso frames. The fixed atlas, prewarm and isolated Canvas did not fully resolve this pre-existing rendering defect. Passing63 logic/geometry tests does not establish visual acceptance. The avatar crop correction is verified; text rendering needs a separate follow-up before ready/merge.

## Review frames

| State |1920×1080|
|---|---|
| Overview |[frame](1080/inventory-before-drop.png)|
| Real item list and description |[frame](1080/hand-list-inspected.png)|
| Torso without internal crop |[frame](1080/held-focus-torso.png)|
| Complete skull focus |[frame](1080/held-focus-head.png)|
| After drop |[frame](1080/inventory-after-drop.png)|
| Near wall |[frame](1080/inventory-near-wall.png)|
| Reopened |[frame](1080/inventory-reopened.png)|
| Actual pickup prompt |[frame](1080/pickup-prompt.png)|

## Reproduction and limits

In Edit Mode use output/gameplay-hud-live/request.txt commands tests, size-1080 and play-1080 with GameplayHudLiveReview loaded. size-1080 selects the user's fixed Full HD target; review restores the previous Game view selection and background-rendering value. Preserve output before another run. The physical proof copy was used; its bootstrap, machine cache/configuration and editor logs are not published.

This verifies the current equipment branch with actual local assets. It does not integrate later main, validate every location, or replace a live two-client ownership test. PR56 stays draft for integration/network review and human review of the implemented visual. The concept is approved; implementation artistic acceptance remains the user's review.

Readable labels, explicit selection and separate equipment actions follow [readability/feedback notes](../../../../notes/01_геймдизайн.md#игрок-и-обучение). Cloth and free space are the user's artistic choices.
