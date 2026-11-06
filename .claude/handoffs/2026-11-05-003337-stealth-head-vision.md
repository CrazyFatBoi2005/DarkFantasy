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

## Follow-up: sneaking animation and three-mode mannequin
User asked to prepare sneaking animation and let mannequin sneak-walk-run, leaving visual review to them. ProceduralRig now layers a0.3s blend: hips lower22% leg length before legIK, stride85%, footlift65%, sway45%, chest lean12deg with head compensation, soft bent arms. Existing HybridLocomotionPose restores base every frame; item arm layers remain later in order. SneakHipHeight limits lowering relative to higher foot and unequal thigh/shin lengths. Suppression/recovery clears blend. Player reads StealthTarget intent; PlatformPatrol exposes Sneaking. Capsule size unchanged.
PlatformPatrol.ResolveGait cycles complete passes0sneak/1walk/2run, retains90deg turns; all4facings×3gaits over12passes. Existing DarkFantasy_Test mannequin gets new behavior through code. StealthLab saved with copied Stealth_Gait_Mannequin lane x=-6,z=-4..4; demo throwing disabled only on lab copy. StealthLabSetup updated for future new builds. SavePreviewScene attempt rejected; actual save used ordinary additive scene, preserved main unsaved state. No prolonged Play test or frame-by-frame visual acceptance performed. SneakGaitTests cover12pass coverage and safe lowering.

Animation verification: job48050841f5a54f6a851f2d6633525f00 completed109 checks:107passed,0failed,2 previously ignored slope tests. No C# errors. No claim of full visual/terrain validation.

## Follow-up: quadruped crawl and occupied hands
User replaced crouch-walk with all-fours crawl and explicitly specified: one-hand item remains held, crawl slower using free hand; two-hand item blocks crawl with icon and local audio alert. This supersedes the earlier suggested crouch fallback. Added CrawlHands helper: opposite-foot-triggered palm plant/swing, nonalloc ground rays ignoring actor, two-bone armIK and palm basis. ProceduralRig now hips72deg+chest18deg forward, head compensates80deg, lower hips50% leglength safely; solve palms after arm clearance. Right hand skipped when carrying. StealthTarget.CanCrawl and CrawlSpeedFactor enforce2hands blocked,1hand65% normal crawl speed; existing mover reads adjusted multiplier. PlatformPatrol same slowdown and POLZET label. New CrawlBlockedFeedback draws two-hand icon+Russian text and synthesized quiet two-note alert, once per attempt with cooldown. No auto-drop.
StealthLab pickup enabled, stone+heavy crate near spawn; mannequin startingItem cleared and held child removed, so it demonstrates both palms. Builder updated equivalently. Main DarkFantasy_Test Player gained StealthTarget. Geometry capsule remains standing height; under-obstacle traversal not implemented. Legacy sneakLowering/sneakTorsoLean fields remain serialized but crawl fields now own the pose.
Validation a02c88da176444cbbb7c7bf77c226408:109passed,0failed,2existingignored slope tests. Brief real Play checks: one-hand left palm~.04m while right held stone; empty-hands crawlWeight1, hip~.243m, both hands~.032m. output/stealth/crawl.png and crawl-free-hands.png inspected. Second earlier free-hands capture caught a walk pass and was overwritten with confirmed crawl frame. Editor left StealthLab outsidePlay. Audio generated but not auditioned by agent; full game feel left to user.

## Follow-up: physical crawl capsule and standing clearance
User requested low collision and no standing beneath roofs. New CrawlCapsule auto-added by StealthTarget.Awake, order-40 after intent(-50), before mover. Caches serialized original height/center; shortens to60% (min2radius), keeps bottomfixed. Full-size OverlapCapsuleNonAlloc checks clearance, excludes own colliders/triggers/ignored collision pairs; floor contact excluded by bottom sphere offset. Saturation blocks expansion. Ctrl release under roof holds low capsule, effective SneakRequested, speed, pose and shows overhead-blocked HUD. Exiting roof restores standing and existing poseblend. Jump suppressed while low; visualcrawl stays on when droppingoffedge iflow. ItemHands denies2hand pickup whilelow with explanatorytext, to prevent occupied-hands conflict.
Tests b587e877de1b42699a2b1e3073962167:19/19 passed (CrawlCapsuleTests,SneakGaitTests,StealthTests,TwoHandCarryTests). Actual physics tests cover floor, roof edge, dynamic blocker move away, trigger exclusion, bottom-preserving height. No extended gameplay playtest. StealthLab has saved crawl tunnel x=-3,z=-3.8, length3.5; roof clearance1.148m versus standingcapsule1.747m. Builder updated. Scene left outsidePlay. Current class applies to local player targets; patrol mannequin collider not resized, networking remains deferred.


## Follow-up: crawl head, camera walls and mannequin capsule
Supersedes earlier capsule/head/camera notes. PlatformPatrol now adds CrawlCapsule and drives it from WantsToCrawl; low height is50% of standing (minimum diameter), bottom fixed, standing clearance retained. ZombieHeadCamera uses CameraWallClamp from an anchor inside the physical capsule, near-plane-sized sphere sweep and endpoint overlap check; removed forced minimum forward boom. Actual cloned-player wall reproduction: wall nearface .06m, camera depth .469m before / .010m after. ProceduralRig smooths crawl head orientation in root space and compensates posture during transitions. Same manual300-step rig probe: max angular step6.575deg before /0 after; editor dt .293s, not FPS benchmark; body-relative translation remains .035m. Final transition compensation patch compiled but was not visually playtested.
Validation: no compilation errors. Three focused test methods invoked directly through execute_code passed (wall sweep, low camera anchor, patrol capsule bounds above crawling body). NUnit async job4e42679f1aaf4f10905539616c456a84 failed to initialize, not a test failure. Collider.Raycast on edit-mode CharacterController returned false even standing; regression therefore explicitly tests bounds intersection, not projectile simulation. Full gameplay feel and thrown-stone check left to user. No commits. Relevant new files CameraWallClamp.cs and CameraWallTests.cs; changed ZombieHeadCamera, ProceduralRig, PlatformPatrol, Stealth/CrawlCapsule, CrawlCapsuleTests. Other threads edit shared checkout/editor; preserve their work. First lost-reference hypothesis was withdrawn because sampling occurred outsidePlay.
