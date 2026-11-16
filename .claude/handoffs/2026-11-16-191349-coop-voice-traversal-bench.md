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
- The Unity test runner and updated scene were not run: two editor instances from other workspaces were in use when final checks were ready. No matching after screenshots, two-client gameplay, or live microphone result was asserted.
- Ran the Tasks board suite and verified that the live board parser returns the new card under nxvermind with todo status. The team copy will see it after PR #51 is merged and the board checkout is updated.

## Immediate Next Steps
1. With a free Unity slot, run the two relevant fixtures normally. In the shared player setup, verify on two clients as host and as guest: start and stop crawl, mantle a ledge, sit, turn to each limit, stand. Record comparable before/after views for the PR.
2. In the real farm session, verify near/far voice and left/right direction, microphone mute, self echo, leaving/rejoining and two concurrent rooms. Do not claim live results from unit checks.
3. Keep the gameplay PR in draft until the visual evidence is attached and verified. After authorized merge, verify both PRs on origin/main and inspect both worktrees before Herdr cleanup. Workspaces wCC and wCE remain while the PRs are open; wCE also has local board dependencies. Do not discard any other work.
