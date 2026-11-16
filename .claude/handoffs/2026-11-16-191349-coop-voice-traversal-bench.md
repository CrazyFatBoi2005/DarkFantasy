# Handoff: co-op traversal, bench and proximity voice

## Session Metadata
- Date: 2026-11-16, Asia/Almaty.
- Base: origin/main at d09c61de; Herdr branch codex/coop-voice-traversal-bench, workspace wCC.
- Continues from [the farm player playtest](2026-11-16-144911-farm-player-playtest-regressions.md).

## Current State Summary
The shared player now publishes crawl intent and a timed ledge-climb plan for observers. The Watcher clip layer yields to the existing procedural bench pose and the seated camera yaw stops at 55 degrees either side. Gameplay voice uses one positional Vivox channel per session without filters or echo. The manual, offline microphone test stops when networking starts. FMOD was explicitly deferred by the user because they do not have the plugin; Zak's queued Tasks card is in [PR #51](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/51).

## Important Context
FranksConveyor points to Assets/Game/Prefabs/Player.prefab on the current main; no prefab or scene overrides are needed for these shared component changes. This worktree alone was edited. The user's original checkout and other Herdr workspaces were left intact. The first Unity import generated unrelated asset re-saves in this worktree; they are excluded from the feature commits and must be considered before cleanup.

## Critical Files
- [NetPlayer](../../Assets/Game/Scripts/Net/NetPlayer.cs) and [remote movement source](../../Assets/Game/Scripts/Net/RemoteLocomotionSource.cs): owner state, observer clock and server-generated voice room.
- [Watcher animation arbitration](../../Assets/Game/Scripts/Locomotion/Clips/WatcherClipAnimation.cs), [UHPA host](../../Assets/Game/Scripts/Locomotion/WatcherUhpaLocomotion.cs), and [seated view](../../Assets/Game/Scripts/Locomotion/PlayerBodyMover.cs).
- [Voice playback](../../Assets/Game/Scripts/Voice/VivoxVoiceService.cs) and [voice design record](../../design/25-voice-chat.wip.md).

## Decisions Made
- Do not stream bones or simulate remote input. Use the existing procedural animation for remote crawl and ledge climbing. The separate running vault path has not been changed.
- Preserve the existing bench interaction and sit pose; stop the upright animation from overwriting it. The seated yaw value is a starting point for playtest.
- Vivox handles spatial playback until the explicit FMOD follow-up. Use its built-in distance settings for now. No package dependency was added.

## Validation Performed
- Compiled the updated runtime and editor C# assemblies against Unity 6000.5.10f1 references using Unity's compiler. Executed the two relevant NUnit methods outside the editor: remote mantle clock and seated pose priority; both passed.
- Captured matched Play Mode screenshots on Frank’s farm using the actual shared prefab. Two independent NGO peers ran over loopback in one Editor; the guest entered crawl and the host replica's crawl weight changed from 0.00 on the base revision to 1.00 on the PR. The bench pair uses the host's player and the existing bench pose. On the same 120° yaw request, the measured seated gaze changed from 120° to 55°.
- [PR #53](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/53) embeds the crawl, bench and view comparisons. The capture-only harness was removed after restoring the PR sources. Live microphone verification remains pending. The focused capsule exclusion test passed in the Unity Play Mode runner.
- Ran the Tasks board suite and verified that the live board parser returns the new card under nxvermind with todo status. The team copy will see it after PR #51 is merged and the board checkout is updated.

## Posture follow-up
The user rejected the first after screenshots: one crawl shin went vertical, the seated elbows flared back, and the bench was oversized. The crawl comparison reproduced an 80° shin rise on the nearby observer while the owner kept both shins level. Excluding the overlapping peer's colliders removed the rise. The production Watcher terrain queries now ignore player capsules; the same loopback run with no hand exclusions read 0°/0° on both peers. This does not change the knee solver or the ability to clear real steps.

The shared seated pose uses the existing arm solver to put the free wrists forward onto the thighs. The farm bench is 1.72 m wide, 0.45 m deep and roughly 0.50 m above the floor (0.47 m above the seating anchor); geometry and collider agree. The owner sat and stood successfully with the resized bench. Keep the worn wood and stone unchanged. See revised crawl and bench stills in the PR; the view-limit pair was captured before the geometry resize.

The user then requested the wider, slightly cocky seated stance. The shared procedural pose now spreads the ankles and angles the knees and toes outward. The matched farm capture measured feet 0.251 → 0.565 m and knees 0.185 → 0.377 m apart, with unchanged ankle heights. Sitting and standing again passed in the host fixture. This stance-only follow-up did not repeat the two-peer test.

The mantle evidence uses two loopback peers in the regular farm scene, with a temporary ledge that was never saved. At phases 0.40 and 0.44 the same host observer was captured before and after consuming the already-received plan. Only the second frame shows the climb pose; the guest made it on top. The user explicitly authorized merging PR #53 and launching the regular farm from main.

## Immediate Next Steps
1. Check a joined player sitting and standing via the replicated farm bench during the next live co-op session.
2. In the real farm session, verify near/far voice and left/right direction, microphone mute, self echo, leaving/rejoining and two concurrent rooms. Do not claim live results from unit checks.
3. Verify the authorized gameplay merge on origin/main and inspect workspace wCC before cleanup. Preserve editor-generated local changes and files if cleanup is blocked. The Tasks card workspace wCE is separate; do not merge it or discard its dependencies as part of the gameplay request.
