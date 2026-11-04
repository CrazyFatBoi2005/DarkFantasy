# Handoff: stealth and head-driven NPC vision

## Session Metadata
Project /Users/1nternetdirector/Unity/DarkFantasy; main checkout procedural-locomotion. No commit/push. Existing Herdr worktree codex/player-steps-and-held-feedback retains source copies. Large unrelated dirty workspace preserved.

## Handoff Chain
Continues from [two-hand carry](2026-11-04-214216-two-hand-carry.md). Current task supersedes old next steps. Canonical design: [stealth](../../docs/game-design/stealth.md) (repository docs/game-design/stealth.md).

## Current State Summary
User requested stealth: Strongman penalty, Rogue bonus, repeated d20 checks, suspicion meter 5s fill/10s decay, disadvantage starting sneak in sight, always-on head-driven honest vision. Confirmed invisibility only to NPC, not other players. Implemented local prototype and saved standalone StealthLab. Full gameplay left to user as requested; no network completion claim.

## Architecture Overview
StealthTarget registers players and supplies slow-walk intent, actual velocity gating and five body samples. Existing Dexterity/equipment arithmetic reused with separate ClassDefinition stealthModifier. EquipmentState.Check gained optional situational modifier/disadvantage. PlayerZombieMover reads cached target and scales walking speed. NpcVision polls20Hz, checks angular/range bounds and nonalloc physics from calibrated head. DetectionMemory is per observer-target. DebugView reuses ThrowPreview lines10Hz and diagnostic HUD. HeadSweep F7 test utility actually turns head before sensing. LabControls F6 class cycling.

## Critical Files
- Assets/Game/Scripts/Stealth/DetectionMemory.cs: state, timings, last known and pure math.
- Assets/Game/Scripts/Stealth/NpcVision.cs: actual head sight and per-target memory.
- Assets/Game/Scripts/Stealth/StealthTarget.cs: input and stat integration.
- Assets/Game/Scripts/Stealth/StealthDebugView.cs: clipped cone slices and HUD.
- Assets/Game/Scripts/Stealth/StealthHeadSweep.cs: diagnostic head rotation.
- Assets/Game/Scripts/Stealth/StealthLabControls.cs: class controls.
- Assets/Game/Editor/StealthLabSetup.cs: idempotent lab builder.
- Assets/Game/Editor/Tests/StealthTests.cs: 8 tests.
- Assets/Game/Scenes/Tests/StealthLab.unity: ready lab, original main scene preserved.
- docs/game-design/stealth.md: accepted requirements, provisional formulas, controls and limitations.

## Work Completed
Local prototype, two guards, three covers, one moving player copied from existing Gloom Sprout setup. Class assets Strongman/Rogue now -2/+2 separate stealth bonuses. No material generation or third-party assets. Reviewed design and core with stealth_design_review agent; fixed eye embedded in wall, deferred event dispatch to avoid registry modification, explicitly named neutral-head calibration. Relevant files mirrored to existing Herdr checkout without overwriting its unrelated files.

## Files Modified
New Stealth folder, StealthLabSetup, StealthTests, StealthLab scene, docs/stealth and README. Existing ClassDefinition, EquipmentState, PlayerZombieMover and Strongman/Rogue assets have narrow edits. Existing item/throw/lighting changes by other work are not ours.

## Validation
Job fee2197b171d4cdabf40701b0350f82b:33/33 passed (StealthTests+EquipmentMechanicsTests). Final eye-inside-wall fix verified by direct invocation of compiled8tests, all8pass. Repeat runner e48f6e37b27f4e3faaa10f7a086bce71 refused initialization because external work re-entered Play. Do not claim that job passed. Read-only scene check: one active MainCamera, PlayerZombieMover enabled, class null/items0, two head forward axes aligned root. output/stealth/lab.png rendered and visually inspected through common ASCII pipeline. Full gameplay and networking not tested.

## Decisions Made
Hidden means unrecognized, not invisible renderer. Successful check lasts2–3s, failed result sustains evidence; success during suspicion decays gradually. Detected latch prevents rolls until meter0 after lost LOS. Running immediately invalidates concealment. Brief peeks/toggles never postpone deadline. LastKnown only changes with evidence. Neutral baseline5/10; shared stat rate preserves half-speed decay and means higher stealth also slows forgetting; documented provisional tradeoff. Ctrl slow walk45%, no capsule shrink/crouch animation. No lighting/hearing/AI chase in scope.

## Important Context
Lower-case unityMCP works. Main editor actively manipulated by other work: recurring Play transitions and tests not owned here. Stopped Play once to save independent lab; user/other thread restarted. Do not repeatedly stop it. Prior transient ItemCarryPose/ViewRotation compiler errors were concurrent item changes and resolved without touching their files. Do not run tests/capture while another test job running. Preview inspection save attempt in Play rejected cleanly; saved lab already neutral, no needed mutation. No changes to main scene saved by this task.

## Potential Gotchas
Lab source camera/characters copied from saved DarkFantasy_Test, not current Play state. NPC sensing server-gated, but remote sneak intent and meter replication absent: local prototype only. ConfigureNeutralHead assumes neutral authoring pose. Visual cone uses sampled clipped boundaries rather than exact occlusion mesh. All solid collider layers block, triggers ignored; empty rendering-only geometry does not. No per-frame world search. Runtime registry reset for disabled domain reload.

## Pending Work
User plays lab; tune numbers based on feedback. Future separate tasks: crouched animation, hearing/light modifiers, search/chase, full network intent and state replication.

## Immediate Next Steps
1. Open Assets/Game/Scenes/Tests/StealthLab.unity or Dark Fantasy/Stealth/Open Stealth Lab.
2. WASD/mouse, Ctrl sneak, F6 class, F7 head sweep, F3 diagnostics; compare full wall and partial cover with two guards.
3. On user acceptance run automatic in-scope feature review per AGENTS, without duplicating already completed validation unless code changes.

## Blockers
None for local lab. No production multiplayer claim.
