# Handoff: Head-impact gameplay and elevated throws

## Current State Summary
Approved feature slice implements natural animated get-up, local tinnitus/screen glitch, physical one-click cannon test in DarkFantasy_Test, and manual throw pitch +15 degrees. Recovery, feedback and repeated physical cannon shots have passed acceptance and integration checks.

## Important Context
Continue in the Herdr feature worktree codex/head-impact-gameplay until integration. Preserve all unrelated main-checkout edits, especially PortalFloor, Packages/ProjectSettings and game design class documents. User approved head-follow smoothed camera, three seconds down and approximately three seconds animated rise. Future automatic cannon fire based on radius and visibility is accepted future design; current scope is one clicked physical shot at local head.

## Decisions Made
Existing stand-up clips one and two are used, third excluded for excessive root drift. Clip two idle tail trimmed. Preserve world bone/camera poses before moving character root; fixed bone lengths, sample-based floor support includes large skull. Recheck capsule clearance and finish camera smoothing before control handoff. Camera-scoped ASCII material uniforms implement whole-view horizontal tears and flicker with no extra full-screen target. Quiet synthetic ringing obeys listener mute/pause. Only successful local head knockdowns trigger feedback. Manual throw pitch changes velocity only; camera-relative origin and preview/release agreement remain intact.

## Architecture Overview
ZombieRagdoll owns state/control restore; ZombieRecovery owns Playables and get-up placement/camera. ZombieImpactReceiver triggers HeadImpactFeedback only after accepted knockdown. AsciiRuntimeController scopes existing-pass shader uniforms to one camera. StoneCannon uses HeldItem.Release and real collision, bounded pool and obstacle checks. HeadImpactGameplaySetup builds/wires the scene idempotently.

## Work Completed
Three implementation agents delivered recovery, feedback and cannon. Astra-configured independent reviewer approved design and reviewed code/captures; required clearance recheck and smoothed handoff fixes were applied by recovery owner. Main observed cannon failure: first collision can be its own barrel at spawn, disarming before head contact. Physical yaw-to-target and a larger muzzle gap plus spawn/relocation fixes address this without ignoring own colliders. Runtime target selection prefers the actual local main view. Test probe records the first real collision, preventing this from being mistaken for a ballistic miss.

## Critical Files
- Assets/Game/Scripts/Locomotion/ZombieRecovery.cs
- Assets/Game/Scripts/Locomotion/ZombieRagdoll.cs
- Assets/Game/Scripts/Feedback/HeadImpactFeedback.cs
- Assets/Game/Scripts/Items/StoneCannon.cs
- Assets/Game/Scripts/Items/ItemHands.cs
- Assets/Game/Editor/HeadImpactGameplaySetup.cs
- Assets/Game/Editor/Tests/StoneCannonSceneTests.cs
- docs/game-design/head-impact-gameplay.md
- docs/stone-knockdown.md

## Validation
Fresh GPU run /tmp/head-impact-gpu.xml:42/42 passed, including animated scene recovery, bone lengths, feedback normal/hit/recovered restoration and elevated throws. Source clips and actual external/first-person frame series in Library/RecoveryValidation; shader samples in Library/HeadImpactValidation. Reviewer accepted prototype motion and glitch appearance, with sparse-frame limits. Earlier focused batch73 passed/2 failed/1 graphics skip; EditMode fixture cleanup corrected and passed GPU rerun. Full GPU suite77/78 passed before final cannon guard fixes; final affected cannon GPU run11/11 passed, including two real head hit/recovery cycles and complete FX cleanup. Latest outcomes cover 79 distinct passing tests. Independent Astra-configured reviewer accepted visuals and final cannon logic. No audio audition or two-client multiplayer test claimed.

## Immediate Next Steps
1. Restart Play in DarkFantasy_Test, Esc releases cursor, test button fires at own head; keep still for repeatable hit.
2. Playtest movement feel and tune get-up/camera/effect durations if needed.
3. Implement future radius/visibility automatic cannon behavior in a separately scoped task.

## Potential Gotchas
Only root runs Unity batch against the shared worktree. Unity-generated package/settings changes are incidental and excluded from feature commit. Source imported model has .926m internal offset, hence recovery grounding. Existing OnGUI utility panels remain readable outside world postprocess. Held stones must never be reclaimed by cannon pool.

## Related Resources
Continues from .claude/handoffs/2026-11-02-182219-stone-knockdown-complete.md. Approved specification and implementation plan are in docs/superpowers/specs/2026-11-02-head-impact-gameplay.md and docs/superpowers/plans/2026-11-02-head-impact-gameplay.md.
