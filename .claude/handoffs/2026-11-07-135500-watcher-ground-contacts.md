# Handoff: Watcher ground contacts and smoother pelvis

## Session Metadata
- Created: 2026-11-07
- Project: /Users/1nternetdirector/Unity/DarkFantasy
- Branch: procedural-locomotion

## Handoff Chain
Continues from: .claude/handoffs/2026-11-07-132629-watcher-unity-gait-lab.md

## Current State Summary
User asked to push all existing work, provide Misha a skeleton brief, then fix sinking feet and vertical shaking. Checkpoint f7d70e3d includes existing Watcher integration, gait lab, preserved user profile, docs and source work. Checkpoint and fix commit 3fed2127 were pushed successfully. Follow-up audit and terrain fixes below are now local uncommitted work.

## Architecture Overview
WatcherStyleMotionSource wraps UHPA without changing generic gait mathematics. WatcherGroundProbe is a main-thread scene-physics adapter shared by the laboratory and gameplay adapter. It samples each planted/landing contact and applies clearance at four calibrated sole points. The support-height ceiling considers both feet continuously, with 0.12 second smoothing and small continuous bob instead of switching bob amplitude at touchdown.

## Critical Files
- Assets/Game/Scripts/Locomotion/WatcherGroundProbe.cs — ignores own colliders and triggers, raycasts surfaces, four-point clearance.
- Assets/Game/Editor/WatcherFootCalibration.cs — idempotent menu calibrating foot support offsets from weighted mesh bounds via Unity APIs.
- Assets/Game/Art/Watcher/WatcherAnatomy.asset — calibrated sole offsets and landmarks.
- Assets/Game/Scripts/Locomotion/WatcherStyleMotionSource.cs — contact integration and continuous pelvis correction.
- Assets/Game/Scripts/Locomotion/WatcherGaitLab.cs and WatcherUhpaLocomotion.cs — configure probe mask and ray lengths in Inspector.
- Assets/Game/Editor/Tests/WatcherGroundContactTests.cs — physical sampling and saved gait clearance regressions.
- docs/uhpa/watcher-testing-brief.md — concise Russian brief for Misha with model, scenes, integration limitations.

## Work Completed
- Checkpoint committed before corrections; LFS push initiated.
- Real floor sampling enabled for each foot, calibrated soles no longer mistake ankle origins for ground contact.
- Removed single/double-support height discontinuity and smoothed pelvis.
- All 8 gait/style/contact EditMode tests passed (job 2283bc5de2744269bc6c33c4a7d22d35).
- Actual skinned foot vertices sampled for 7 seconds in lab: minimum 0.00356646 m over flat floor, 4887 samples. Evidence output/watcher-gait-scene/ground-contact.png, local raw CSV in Library/WatcherGround.csv.
- No compiler errors. Existing Metal memoryless depth load/store messages occur during captures.

## Decisions Made
Preserve saved WatcherGait.asset byte-for-byte; fix contact geometry and support transition rather than overwrite authored character. Keep physics integration project-side, not in generic UHPA jobs. Do not claim arbitrary terrain or moving platforms validated.

## Pending Work
## Immediate Next Steps
1. User can test new slope/stair buttons and heel/toe roll controls in WatcherGaitLab.
2. Have user/Misha evaluate gait on slopes, stairs, turns and changing speeds.
3. If desired, extend support testing to moving platforms and missing-ground edges.
### Deferred Items
UHPA remains limited to healthy grounded empty-handed locomotion. Items, crawl, jumping and ragdoll still use legacy fallback. Voice is not connected; separate jaw exposes SetMouthOpen.

## Important Context
Do not reset user's saved gait. Original zombie remains inactive in ReadablePixelLab. Concurrent changes appeared in DarkFantasy_Test.unity, docs/game-design/README.md and skeleton-voice-debuff-proposal.md during this task; do not revert or fold them into the gait fix without inspection. Intermediate output folders and nested design-site repository are local and excluded from checkpoint.

## Potential Gotchas
SkinnedMeshRenderer has scale 100. BakeMesh default output already includes this scale: validate world vertices using renderer position + rotation * vertex, not TransformPoint (would double scale). EditMode tests can restore DarkFantasy_Test scene; explicitly open WatcherGaitLab before live validation. Never overwrite dirty scene. Lab currently stopped in edit mode.

## Tools/Services Used
Unity 6000.5.10f1, localhost MCP via /tmp/df-pal-http.py and /tmp/df-unity-tool.py. Previous pushes completed; no push pending. No new branches created. No sensitive values recorded.

## Related Resources
- docs/game-design/watcher-playable.md
- docs/uhpa/watcher-testing-brief.md


## Follow-up: integration audit and terrain lab
User requested audit of unused UHPA functionality, slope/stair testing, and less foot pause after a step. Canonical report: docs/uhpa/watcher-integration-audit.md. UHPA has both a job-based GaitCycle path (active) and a managed HumanoidLocomotionDriver path (inactive); never enable two bone writers. Calibrated pivots already auto-connect through UHPAGaitMotionSource. Platform transport, common batched queries, held-hand masking and damage/recovery/crawl adapters remain disconnected. Do not claim they were implemented.

Changed existing roll settings through WatcherGaitStyle: HeelRollEnd=.35, ToeRollStart=.55, exposed in lab. Old fields preserved; missing new fields normalize to defaults. This shortens static stance without changing cadence. Regression compares actual foot output before/after and preserves identical phase.

Lab now has runtime-only 15-degree slope and 15-cm steps, traversed both directions. Root follows sampled height for an animation test, not a player-controller test. Steps exposed toe-volume/riser penetration; WatcherGroundProbe now uses package FootClearance.MinimumHeight on the whole sole for each detected plane, with corner/volume probes. Conservative lift can overclear an edge: full obstacle trajectory planning remains open. Up to 36 raycasts per pose, batch integration remains optimization work.

Latest actual mesh sampling: 12 seconds per terrain, after startup slope 430 samples min 3.84 mm, stairs 427 samples min 4.00 mm, no negative gaps. Screenshot output/watcher-gait-scene/terrain-2.png; raw CSV Library/WatcherTerrain.csv. Console clear before final tests. Unrelated scene/design edits unchanged. Final test job 1e672fc5e15248ea8872e97bcf623126.

Final test job passed 10/10. Guarded lab height smoothing at dt=0 to keep Pause from producing a non-finite velocity. Handoff validator score 96.


## Follow-up: direct support handoff
User still perceived step-pause-step. Changed only authored WatcherGait contact from .54997724 to .5 via Unity API (new heel/toe fields also serialized at existing normalized .35/.55). Generic UHPA unchanged. Direct support exchange removes double-support waiting at steady walk. Added 30/60/120 Hz regressions ensuring exactly one planted foot during steady travel and both feet after stopping. Video output/watcher-gait-scene/continuous-walk.mp4 captures actual graph, 150 frames with 1/30 second stepping. Other gait shape settings preserved.

Validation: 13/13 Watcher style/contact tests passed (job 86cdf82bf5c5423fac53f84d34c55ee0), including direct support handoff at 30/60/120 Hz and stopping. Lab playback restored for user.


## Latest: knee extension and palms
User reported knee shooting straight and palms forward. WatcherStyleMotionSource now reserves 1% leg extension and limits knee extension to style.kneeExtensionSpeed, default 300 deg/s, by a pelvis-height ceiling preserving foot anchors. Profile and lab expose this control. Compatible PalmOrientation overload accepts explicit palm normal; Watcher bind pose palms are medial, unlike generic palm-down heuristic. Actual graph bone verification: knee max 300.0073 deg/s (before 780.6), medial palm dot min .9902/.9904. 29/29 tests passed, job f2f0ffac6d6e4890ac9176480ac605b3. Video output/watcher-gait-scene/soft-knees-inward-palms.mp4. Changes remain local; no additional push requested.


## Latest correction: smooth torso rise and first-person lab

Supersedes the previous knee-through-pelvis limiter and terrain metrics. User observed frozen/downward torso after stair smoothing. Removed the two knee-rate pelvis constraints: they ratcheted hip height down at high FPS. WatcherStyleMotionSource now softens only airborne foot extension, releases toward touchdown, and smooths world-space pelvis height under the physical reach ceiling. kneeExtensionSpeed is now a soft target, NOT a hard global 300 deg/s guarantee. Added regression at 60/1000 Hz preventing progressive crouch; all 33 Watcher/contact/UHPA arm tests passed, job 48851f1a1c6e44129f0677889a3c5a69.

WatcherGaitLab adds first-person view with own skull hidden only from its camera, RMB look, independent vertical eye smoothing. Stair root follows height with .16-second response; endpoint turn blends over .8 sec. GroundProbe anticipates swing surfaces and smooths release, max 68 foot rays plus support samples. User WatcherGait.asset preserved byte-for-byte against /tmp/watcher-user-style-nov7.asset; do not reset new authored settings (stride1.25, heel .251, toe .929, etc.).

Verified: body stays upright on 1000 Hz simulation; fixed60 stair hip jumps max3.3cm vs baseline13.9cm. Realtime camera height spans1.55–2.49m over stairs, maxsampledelta1.05cm (~17ms). Stairs skinnedfoot gap >=4mm over458 samples. Remaining issue: slope turnaround near top can penetrate4.3cm (449 samples), unlike earlier profile results; investigate the turning foot IK/edge, do not claim all terrain solved. Canonical details docs/uhpa/watcher-integration-audit.md. Raw measurements Library/WatcherCamera.csv, WatcherTerrain.csv, WatcherJerk.csv. Lab currently playing stairs in first-person; no new commit/push. Concurrent scene/design changes remain untouched.


## Latest: slope-edge contact fixed

User requested fixing remaining edge penetration and paired first/third-person stair videos. Root cause reproduced on second slope traversal: Conform returned when centre ray missed beyond ledge, ignoring heel still over ramp. Removed centre-ray early return; complete envelope now determines clearance. No pelvis/camera/profile changes. Added HeelStillClearsLedgeWhenCentreRayHasNoSurface. 34/34 tests passed, job31711ccaa4c24227b35dbb0b6dac1e9d. Actual skinned-foot verification across2700 frames at60Hz (45sec) gives minimum+3.688mm; previously failed atframe1067. The slope issue noted above is resolved for this route. Paired stair footage uses actual lab LateUpdate/camera at30fps, 420frames, in output/watcher-gait-scene/stairs-fp-frames and stairs-tp-frames. Capture restores Time.captureFramerate and deletes temporary comparison camera on completion. No commit/push requested.

Video deliverables: output/watcher-gait-scene/stairs-first-person.mp4 and stairs-third-person.mp4, 14 seconds each, 960×720 at30fps. First-person looks down48 degrees so descending steps remain visible. No video stabilization; shared simulation timestamps. Capture frame directories are intermediate local output.


## Latest: gameplay camera and stair support

User requested lab smoothness in game. Shared WatcherStyleMotionSource already drives game torso; added grounded world-height filter to ZombieHeadCamera for Watcher only, Inspector groundedHeightResponse=.18. GroundedCameraHeight struct (same file) carries airborne root displacement immediately, resets on teleport/enable, wall clamp runs last. No horizontal/yaw smoothing added. Tests GroundedCameraHeightTests cover30/60/144Hz steps, jump and teleport.

ReadablePixelLab now has Watcher_StairCheck six15cm steps atx4.5,z0..4.8. Scene Player groundSnapDistance raised from.08 to.18: previously descending15cm steps dropped grounded state and repeatedly switched to legacy. Real mover autopilot with empty hands now168samples up/down, zero lost UHPA ownership; maxcamera sampledelta2.4cm vsroot7.5cm. PlayerStepMotionTests validate15cm support,50cm drop and jump no snap.29/29 targeted tests passed job9adcad4424a84c929046efdd87e7f83a. Unity closed after tests (confirmed process exit/log); final attempt to enter Play returned no_unity_session. Changes and scene were saved before exit. On reopen use ReadablePixelLab, staircase straight ahead from spawn; drop held item to exercise UHPA. Items/crawl/jump/ragdoll still legacy; do not claim UHPA holding items. Saved gait byte-for-byte unchanged. Scene edits via Unity API, unrelated DarkFantasy_Test changes untouched. No commit/push requested.


## Latest: gameplay carry with UHPA

Supersedes previous item restriction. Grounded Watcher now stays in UHPA while holding items or throwing. Carry/throw masks reserve occupied arms; free arm remains in gait cadence. Crawl/jump/ragdoll fallback unchanged. Item-specific wrist offsets and optional eye-height stabilization added to HeldItem and ItemCarryPose, using real arm IK without changing bone lengths or a separate view model. ReadablePixelLab has lower/outward torch pose and raised lantern-ring pose; gaze pitch limit60. User gait profile preserved byte-for-byte.

Verified 33/33 EditMode tests, job727386d5b5894421a8b03ebd90a73b48. Real gameplay stairs up/smooth180-turn/down: torch116 and lantern115 samples after entry blend, no lost UHPA ownership. Screenshots output/watcher-gait-scene/game-carry-0.png and game-carry-1.png show right-side items with centre unobstructed, partially cropped at edge. No full look-angle or two-handed visual guarantee. Centre-coverage telemetry uses untransformed billboard geometry and is invalid; do not quote it. Manual teleport during an active gait can leave stale planted feet: test setup toggled adapter after teleport; production teleport reset remains a separate issue.

Unity currently ReadablePixelLab in Play, lantern held, autopilot disabled and player control restored. Scene and code saved; no commit/push. Unrelated workspace edits preserved. Canonical implementation summary docs/uhpa/watcher-integration-audit.md.
