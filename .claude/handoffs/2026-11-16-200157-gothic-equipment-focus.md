> Superseded by [Dark Cathedral checkpoint](2026-11-16-212101-dark-cathedral-portrait.md): user selected B; the live-rig pose override was replaced. Follow the newer validation and open visual issues.

# Handoff: Gothic inventory, slot focus and still presentation

## Session Metadata
- Updated: 2026-11-16 20:36 Asia/Qyzylorda.
- Project: C:/Users/zakor/.codex/worktrees/ui-publish/Dark fantasy.
- Branch: codex/equipment-ui; tested base787a8ad59.
- Continues from: [HUD and minimal inventory](2026-11-16-170405-gameplay-hud-model-and-pickup.md).

## Current State Summary
Implemented approved Gothic outer decoration, frontal inventory, anatomical slot camera and the user's later request to remove character twitching. Final native EditMode53 then54/54 passed; final actual FranksConveyor solo Play review passed at20:35 with782 rendered-pose samples, zero head/hips/hand position or angle drift, identical overview distance before/after drop, preserved gameplay gaze and runtime errors0. Final images/reports are copied and inspected. Source/evidence commit7a84c7f72 is pushed and draft PR56 title/body are updated with final screenshots and results. Verify Git/PR state before repeating publication. Do not merge automatically.

## Decisions Made
User chose more Gothic decoration, camera as proposed, then explicitly demanded a still standing character. Keep simple cells/captions, Gothic pointed character arch and outer tracery. Retain seven slots, blank reserve, actual meshes, compatible owned-item list and previous inspected-item card. Explicit slot confirmation focuses anatomy; Hover does not. Back/reopen restores overview. Bracers use actual usable forearm because a shot of both spread arms was too wide. Subdue/contain actual location between heading/footer. Preserve world palette C, gameplay input/physics/network/animation and8-fps character poses.

## Architecture Overview
EquipmentWindowView exposes CameraFocus independently of InspectedCell. PlayerEquipmentPanel forwards focus and actual slot-column gap; validated owner/camera availability replaces the hardcoded scene whitelist. EquipmentFocusFraming uses actual rig landmarks with missing-part fallback and unscaled exponential response. Existing wall clamp stays frontal.

WatcherClipAnimation caches the latest healthy settled standing pose after its character layer, without changing its gameplay animation clock. EquipmentPresentationPose holds one sample for inventory. Only render bones/mesh transforms participate; gameplay camera/UI are excluded even with an Animator on the actor root. It snapshots/restores exact live local position/rotation/scale around bounds sampling and the inventory camera. Installed skeleton parts and actual held attachment follow the frozen hand. A neutral current-pose fallback upgrades once if the standing sample was not ready.

EquipmentWorldView caches filtered body bounds in actor space. Reframe changes them only if body geometry changes, or if presentation revision changes. Dropping a prop does not resize/recenter the full-body view. No per-frame chasing animated bounds or live-mesh baking.

## Critical Files
- Assets/Game/Scripts/UI/EquipmentGothicGraphic.cs and EquipmentBackdropGraphic.cs — outer arch/tracery, vignette and heading/footer containment.
- Assets/Game/Scripts/UI/EquipmentFocusFraming.cs — anatomical regions and temporal response.
- Assets/Game/Scripts/UI/EquipmentPresentationPose.cs — still render-only pose and restoration.
- Assets/Game/Scripts/UI/EquipmentWorldView.cs, EquipmentWindowView.cs — actual camera/view and focus.
- Assets/Game/Scripts/Equipment/PlayerEquipmentPanel.cs — common player binding.
- Assets/Game/Scripts/Locomotion/HeadYawLook.cs — read-only neutral query, gaze algorithm unchanged.
- Assets/Game/Scripts/Locomotion/Clips/WatcherClipAnimation.cs — settled standing sample.
- Assets/Game/Editor/Tests/EquipmentFocusFramingTests.cs, EquipmentPresentationPoseTests.cs, EquipmentWindowViewTests.cs.
- Assets/Game/Editor/GameplayHudLiveReview.cs — fixed native requests and rendered-pose probe.
- docs/ui/evidence/2026-11-16-gothic/README.md — final54-test XML and unedited actual game captures.
- docs/superpowers/specs/2026-11-16-gothic-equipment-focus-design.md, ../plans/2026-11-16-gothic-equipment-focus.md.

## Work Completed
- User approved more Gothic decoration with specified camera. Required independent spec reviewer approved. writing-plans skill absent; concrete plan written directly; spec/plan commit81c8947cb.
- Added Gothic composition, focused camera, preserved old inspected card/all seven cells and source gameplay state.
- Removed jitter with still presentation and cached framing. Added regression for root-level Animator excluding camera/UI.
- Inspected final overview/head/forearm captures; preserved six body-region views and Back, drop and original HUD evidence.
- Updated GDD, decisions and UI guide. Map and other inventory mechanics untouched.

## Testing and Validation
Unity6000.5.10f1 DX11, physical verification copy. Final EditMode54/54 passed at20:34:13. Selected tests cover standing-pose freeze, nested restoration/scale, camera/UI exclusion, actor independence, rotated bounds, anatomy, temporal response, Back/reopen, retained card and existing HUD/camera/targeting/drop regressions.

Final Play report Review=2026-11-16T15:34:44Z: actual canonical Player and real starting lantern; distance5.36276m both before/after dropping and moving same prop12m; actual actor unmoved; six focus views/seven cells/Back; actual gameplay yaw/pitch/skull gaze retained;782 sampled render frames, maxPositionDrift0, maxAngle0, canonicalStanding=True; eligible E prompt, wall hides target, actual pickup; runtime errors0; PASS.

All13 changed/new C# files plus Player.prefab match verification SHA256. The shared prefab is unchanged in this increment; previous owner-bound HUD install retained. Images are unedited Game view captures. No generated gear, scene placements or fixture saved.

## Immediate Next Steps
1. Review current PR56 and user feedback before additional art changes.
2. Before ready/merge: live second client, narrow-screen visual check, later-main integration and affected checks.
3. Keep the unmerged checkout and unrelated local files. No automatic merge or cleanup.

## Environment State
Verification editor21752 at C:/Users/zakor/AppData/Local/Temp/df-hud-proof-20261116, worker20072. Primary editor3184 exited normally earlier. Last verification state EnteredEditMode at15:35:23Z. Verify fresh state before editing; never C# changes in Play. Two full editors maximum machine-wide.

Fixed requests output/gameplay-hud-live/request.txt: state/tests/play/install/stop. Refresh via output/ui-windows/live-validation/request.txt. Historical state tag minimal-hud-v2 is not a source-version proof. Native output is in verification copy. No Unity MCP tools; CUA timed out. Do not force-kill editors.

Copy has independent authored files; only immutable generated artifacts linked from closed cache. Do not ship verification-only GameplayHudProofBootstrap.cs. Voice disabled only for solo review; temporary background rendering restored on exit. No machine credentials/settings/logs/cache in Git.

## Important Context
PR56 https://github.com/CrazyFatBoi2005/DarkFantasy/pull/56 stays draft. Main fetched beyond tested787a8ad59 but not integrated during native verification. Herdr absent; existing branch reused. Keep worktree: PR unmerged and unrelated local files remain.

Preserve unrelated dirty FarmNetworkLantern prefab, ArcticSentinel/PolarBear/SubfloorMagic materials, fonts, package settings and pre-existing untracked output/ui-publish-check. Stage explicit UI C#/meta/docs/evidence only.

## Potential Gotchas
- Failed intermediate captures are not final evidence. Last review deletes stale play-report, timestamps itself and identifies configured Player asset. Final copied evidence is authoritative.
- Initial launch can release cursor/menu or lose view readiness; helper uses real menu close/cursor capture and normal window readiness retry, not fake HUD data or bypassed input/target rules.
- Screenshot runs end-of-frame; category switches delayed until capture completes.
- A broad transform freeze captured camera/UI; restricted to renderer bones and added regression. Standing cache must use settled latest idle, not a first pre-spawn sample. A live-mesh-bounds experiment was removed; cached filtered renderer bounds now pass exact drop stability.
- Source camera and real actor are not frozen. Only temporary visual transforms restore per camera; global8-fps behavior unchanged.
- Earlier force-stop command was rejected by policy and not bypassed. No force-kill.

## Deferred Items
Two-client, narrow screen, later-main integration and every-level Play not claimed. Additional UI art iterations may follow user feedback. No new map/equipment mechanics. Branch/worktree cleanup waits for verified merge and preservation of unrelated files.

## Superseding user feedback — detailed stone design first

The user subsequently reproduced a very distant character and broken head/arms in real gameplay screenshots. Do not treat the prior54 tests /782-frame fixture as proof those actual scenarios work. Camera scale, anatomical focus and pose restoration remain unresolved. The user rejected Gothic minimalism and explicitly requested detailed sculpted stone frames/patterns and a larger/brighter character frame. **Show design options, wait for selection, then implement.**

Two built-in image_gen proposals are preserved under output/ui-concepts/2026-11-16-stone-gothic/: A-stone-reliquary.png and B-dark-cathedral.png, with prompt metadata/README. They are concept images, not fixed Unity screenshots or replacement character/item assets. B is the suggested direction; neither selected yet. This design-only turn did not change C#/Assets, operate Unity, or push art to PR56. Current user instruction supersedes the previous completion claims/next steps above.

