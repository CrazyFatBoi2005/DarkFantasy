# Handoff: oscillating throw and collision trajectory complete

## Session Metadata
- Created: 2026-11-01 19:41:39 Asia/Almaty
- Primary project: /Users/1nternetdirector/Unity/DarkFantasy
- Implementation workspace: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-throw-trajectory
- Branches: procedural-locomotion (user checkout), codex/throw-trajectory (Herdr workspace)
- Session duration: approximately 30 minutes for the throw implementation and verification.

## Recent Commits
- User checkout: 7a974b0 (approved spec), 4ef8c80 (implementation).
- Herdr workspace equivalents: a58dc40, e520685.
- Previous feature: 781d66f (item hand cursor), 3d6521f (cursor validation).

## Handoff Chain

Fresh handoff; no predecessor. Includes the already completed hand-cursor context relevant to throwing.

## Current State Summary

**Latest approved November 2 change — camera origin and 12 m/s:** The user explicitly approved moving both the trajectory start and real COM launch point to just below/right of the active local camera and raising base speed to 12 m/s. This supersedes previous notes about retaining hand-space origin/base speed 6. ItemHands now constructs one camera-relative ThrowLaunch, with offset (0.18, -0.12, 0.45) metres and near-plane/radius clearance. ThrowTrajectory shares reused buffers for eye fit, sweep-to-origin and final fit; nearby walls shorten the offset, blocked/saturated queries keep the item held. Release revalidates then moves actual COM to the safe point after collision/dynamic restoration. Tap placement remains at the hand. Test scene and NetPlayer prefab now author speed 12; normalised sine and hero multiplier remain unchanged. The new accepted design is docs/game-design/camera-throw-origin.md. Validation: 43 focused tests plus one Metal graphics test passed; the warmed origin-query/trajectory check allocates 0 managed bytes across 100 calls. Diagnostic image is copied into output/camera-throw-origin/ in the primary checkout. Preserve concurrent user edits to GDD.md, decisions.md and location-direction-proposals.md as well as PortalFloor/settings/packages.

**Latest November 2 release-physics fix:** The user still observed downward throws and a lamp passing below the floor. Two concrete regressions were reproduced: ParkPhysics authors starting-held props with all colliders disabled, but the new collider-mask cache kept them disabled forever; and body.worldCenterOfMass was stale relative to the animated hand with auto-sync off (2.236 m error in the regression). HeldItem now recognises the all-disabled kinematic parked state, restores its colliders, computes COM from current Transform and local COM, and commits Rigidbody position/rotation before making it dynamic. All 39 focused tests pass, including an isolated physical simulation that starts a parked body below the floor, carries it at an elevated moving hand, throws upward, and verifies it lands above the floor. Both new unit regressions failed before the fix. The first suite run was interrupted by Unity changing player settings/compiling on Play entry; the subsequent stable run passed all tests. Base power and waveform are unchanged. Preserve the user's PortalFloor.unity and settings/package changes.

**November 2 camera-aim correction:** The user corrected their initial diagnostic reply: the trajectory did not rotate with the view; this is not a request to increase power. A provisional speed increase was committed only in a Herdr workspace and reverted there before integration. Production base speed remains 6 m/s. ItemHands now selects the active local MainCamera, falls back to the authored Lens, and reads a centre viewport ray for throw direction rather than a potentially stale saved camera transform. The hand cursor/reach also use the same view. A regression with a stale downward-pointing Lens and a moving active local camera failed before the change and passes for upward/level/downward views afterward; all 36 focused item/throw tests passed. Other players' MainCameras are excluded by hierarchy. This reproduces and fixes the stale-camera case; the user's interactive symptom still needs in-scene confirmation after refresh. Preserve the user's PortalFloor.unity edits.

The user approved holding E to preview, releasing to throw, normalised sinusoidal power, hero-strength-dependent maximum power, and world-space rendering through the existing ASCII pipeline. These features are implemented and integrated into the user's checkout. Thirty-five focused item/throw tests passed; a separate Metal GPU rendering test also passed. The user-facing final report remains to be sent after saving this context. No further implementation is required for the approved slice. Open difficulty/balance questions require playtesting, not more unrequested code.

## Codebase Understanding

## Architecture Overview

ItemHands owns keyboard state and local ownership gating remains in NetPlayer. Rig and head camera update at orders 100 and 150; ItemHands now resolves release at LateUpdate order 175. HeldItem caches physical shape information, supplies ThrowLaunch and applies release velocity. ThrowTrajectory reuses point/query buffers and returns the first conservative contact. ThrowPreview owns two LineRenderers sharing one Resources material. The existing ASCII fullscreen pass processes them like other scene geometry. HeroStats is only a strength input, not a progression implementation.

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| Assets/Game/Scripts/Items/ItemHands.cs | Input, target and charge lifecycle | Main interaction entry |
| Assets/Game/Scripts/Items/HeldItem.cs | Grip/release and physics description | Actual launch and temporary owner collision exclusion |
| Assets/Game/Scripts/Items/ThrowMath.cs | Waveform and physics integration | Shared numerical rules |
| Assets/Game/Scripts/Items/ThrowTrajectory.cs | Bounded sphere-sweep prediction | Collision forecast |
| Assets/Game/Scripts/Items/ThrowPreview.cs | World-space rendering | Two reused renderers |
| Assets/Game/Scripts/Characters/HeroStats.cs | Strength multiplier | Future stat/perk extension point |
| Assets/Game/Editor/Tests/ThrowTests.cs | Behaviour/allocation tests | Main regression coverage |
| Assets/Game/Editor/Tests/ThrowPhysicsTests.cs | Local physics-scene simulation | Validates integration against PhysX |
| Assets/Game/Editor/Tests/ThrowRenderTests.cs | Actual URP/ASCII and occlusion test | Requires graphics device |

## Key Patterns Discovered

- Use Herdr for any branch/worktree creation. Do not branch directly in the primary checkout.
- No CodeGraph index was present; no indexing was performed.
- Instantiating the approved ASCII renderer prefab preserves the accepted visual settings. Do not replace it with controller defaults.
- Input uses Keyboard.current rather than generated InputActions.
- A Rigidbody supplies gravity/damping; initial speed is a velocity in metres/second and is independent of mass, matching the existing implementation.

## Work Completed

## Tasks Finished

- [x] Shared hand-cursor/pickup target eligibility from the prior task.
- [x] Sinusoidal charge, E hold/release, existing tap placement and empty-hand pickup.
- [x] Safe cancellation on menu/focus/pause/disable/item change.
- [x] Conservative first-impact path and surface-normal marker with bounded work and no hot-path managed allocations.
- [x] Strength multiplier and inspector tuning fields.
- [x] Temporary owner collision suppression and speculative CCD on release.
- [x] Shader/resource inclusion and actual common-renderer verification.
- [x] Integration into primary checkout without staging unrelated settings/package changes.
- [x] Design index, accepted excerpt, decisions and separate open questions documented.

## Files Modified

Implementation files are listed in commit 4ef8c80; the accepted spec is in 7a974b0. Runtime changes are limited to items, the minimal hero-strength component, and preview rendering resources. Tests and design/usage documents accompany them.

Unrelated workspace differences must be preserved. The primary checkout already had modified Packages/manifest.json, Packages/packages-lock.json and ProjectSettings/ProjectVersion.txt; it also has untracked .codex/, AGENTS.md, ProjectSettings/ProjectAuditorSettings.asset and output/. AGENTS.md appeared during this work and was read; it was not authored or staged here. In the Herdr test workspace, Unity additionally touched ProjectSettings/ProjectSettings.asset and other settings during automated testing; these are not feature changes and must not be integrated.

## Decisions Made

| Decision | Options considered | Rationale |
|----------|--------------------|-----------|
| Normalise (sin(x)+1) by 2 | Literal 0–2 vs requested 0–1 | Explicitly approved requested range |
| Base power × hero strength | Full progression vs small stat input | Approved scope, no invented perk rules |
| World-space line/contact ring | Overlay vs shared scene rendering | User requires common rendering and occlusion |
| Conservative sphere | Exact arbitrary-shape physics clone vs bounded forecast | Technical first version, predictable bounded cost |
| Current geometry and first impact only | Predict moving obstacles/bounces/spin | Keeps the approved slice focused |

## Pending Work

## Immediate Next Steps

1. Report the approved camera-origin implementation and speed 12 m/s after integration. Have the user restart Play Mode, then playtest visible arc and nearby-wall behaviour; do not revert to the earlier hand-origin design.
2. If the user wants tuning, playtest cycle timing and long-item contact feedback using docs/throw-trajectory.md. Do not reimplement the completed slice.
3. For a later character system task, recover the full earlier GDD before defining progression or perk formulae.

## Blockers/Open Questions

No implementation blocker remains. The main Mac became locked during the final editor check; do not bypass the lock. Automated compilation, PhysX comparison and real Metal rendering already succeeded in the dedicated workspace. Live gameplay feel in the user's scene has not been playtested.

## Deferred Items

Progression/perks/hero roster, moving-obstacle prediction, rebound/spin prediction and balance validation are outside this slice. Current held-item networking remains unchanged.

## Context for Resuming Agent

## Important Context

The user dislikes repeated confirmations. Their approval covers the described implementation, normalisation, strength multiplier and technical rendering. New AGENTS.md requires game-design-theory for design work and session-handoff for continuity. Both were read when those new rules appeared. Durable design knowledge is now in docs/game-design/. All numeric defaults are explicitly marked provisional; passing tests does not validate difficulty or balance.

## Assumptions Made

- Existing characters without authored stats use strength multiplier 1.
- Default waveform starts at minimum, peaks at 0.8 seconds and repeats every 1.6 seconds.
- Typical project fixed timestep is 0.02 s; the predictor reads the actual setting.
- Forecast treats obstacles as stationary at their current poses and uses an enclosing sphere.

## Potential Gotchas

- Holding E at the waveform minimum can produce a zero-speed drop even after a long hold; this is intentional.
- A long item may show earlier contact than its exact collider because of the conservative bound.
- Normalised power is recalculated at release, while preview is throttled to at most 30 Hz.
- The material is referenced via Resources to keep the custom shader in player builds.
- Diagnostics placed in Temp disappear when Unity exits; graphics tests now save to Library/ThrowValidation instead.
- Do not commit Unity's incidental package/project-settings changes from either workspace.

## Environment State

## Tools/Services Used

Unity 6000.5.10f1 installed at /Applications/Unity/Hub/Editor/6000.5.10f1. Tests ran in the Herdr workspace. UnityMCP reported no connected editor instances; direct Unity batch tests were used. Graphics validation used Metal without -nographics. No environment variables or credentials were added.

## Active Processes

Automated test Unity processes completed. The primary Unity editor was open earlier; the Mac is now locked, so its current interactive state was not inspected further. The registered Herdr worktree remains available and has not been pushed or removed.

## Environment Variables

No task-specific environment variables were set.

## Validation Performed

- 35 focused tests passed, including the existing item-target and held-item-math tests.
- Isolated Play Mode PhysicsScene simulation agreed with the numerical gravity/damping integration within 0.02 m and 0.02 m/s over 50 steps.
- 100 warmed trajectory traces allocated 0 managed bytes on the calling thread.
- One separate Metal graphics test passed: line and marker remain visible through the common ASCII pass and are completely occluded by a foreground wall.
- git diff --check passed.
- Screenshots copied into the primary checkout under output/throw-trajectory/. The ASCII frame was visually inspected: pale green curved line with orange first-contact marker.

## Related Resources

- docs/game-design/README.md
- docs/game-design/GDD.md
- docs/game-design/decisions.md
- docs/game-design/open-questions.md
- docs/throw-trajectory.md
- docs/superpowers/specs/2026-11-01-throw-trajectory-design.md
- docs/superpowers/plans/2026-11-01-throw-trajectory.md
