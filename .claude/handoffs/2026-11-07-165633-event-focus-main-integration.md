# Handoff: Event focus integrated into main project

## Session Metadata
- Date: 2026-11-07
- Project: /Users/1nternetdirector/Unity/DarkFantasy
- Current branch: procedural-locomotion
- Source checkout: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-event-focus

## Current State Summary
User explicitly requested moving event focus and configurable dialogue steps with the guide into the main project. Transfer completed. Selected tests pass 120/120 in the main Unity editor. No commit, push or branch merge was performed; source Herdr checkout remains available.

## Important Context
Canonical integration guide is now [event-focus.md](../../docs/game-design/event-focus.md), tagged EVENT_FOCUS_INTEGRATION. AGENTS.md, design index and original farm brief point to the local guide. Do not treat source-worktree-only status in older handoffs as current. User previously approved normal braking, physics/carry preservation, latest-event replacement, retained gaze, and Mike Klubnika reference; then asked for configurable sound and dialogue/event steps.

## Work Completed
Transferred EventFocus runtime folder with Unity metas, EventFocusLab scene and setup menu, three focus test files and prior validation artifacts. Applied only feature patches to nine existing gameplay readers/NetPlayer. Added local guide routing while preserving unrelated document edits. Existing scenes/prefabs/settings were not overwritten. RecoveryLookTests now feeds deterministic delta to the same recovery input integrator instead of relying on Mouse.current switching correctly in a live editor.

## Critical Files
- [Guide](../../docs/game-design/event-focus.md) — all API wiring and limitations.
- [Source](../../Assets/Game/Scripts/EventFocus/EventFocusSource.cs) — recipients, authority, deadline and completion.
- [Player](../../Assets/Game/Scripts/EventFocus/EventFocusPlayer.cs) — camera rotation, cue and input ownership.
- [Sequence](../../Assets/Game/Scripts/EventFocus/EventFocusSequence.cs) — step sound/events and token-based dialogue completion.
- [Lab](../../Assets/Game/Scenes/Tests/EventFocusLab.unity) — isolated verification scene.
- [Results](../../output/event-focus/main-integration-tests.xml) — 120/120 final tests.

## Decisions Made
Integration authorized directly by user, so copied validated feature changes into main without committing or merging unrelated work. No automatic farm events, house lights or AI wiring. Dialogue UI/audio replication remains a separate adapter; server executes the sequence. Source timeout now cancels the full sequence. Source branch retained because no merge/push cleanup condition is met.

## Validation Performed
Feature patch passed git apply --check. Compilation in main editor has no error CS entries. First selected run: 119/120, recovery test reported appliedMouse=(0,0); fixed test input dependency, not gameplay. Final Unity XML: 120/120 Passed, 2026-11-07 11:57:52Z to 11:58:03Z. Includes focus runtime carry/braking/gaze, sequence lifecycle, recovery, throws, inspection, stealth and equipment. MCP job polling became stale across domain reload, but persisted XML confirms full completion. Editor state confirms not playing and active ReadablePixelLab after tests. Pre-existing console contained Vivox timeouts, graphics memoryless-depth messages and patrol glide diagnostics before transfer; these are not claimed fixed.

## Workspace Differences
Before transfer the main checkout had substantial uncommitted Watcher, HeldItem/ItemCarryPose/ZombieHeadCamera, noise, scenes, prefabs, project settings, design and output changes. SHA-256 comparison confirmed all pre-existing modified tracked files unchanged except the intentionally updated AGENTS.md/design index/decisions. The original farm brief received only an appended local-guide link. Whole-repo diff whitespace warnings originate in existing modified scenes; feature-scoped diff check passes. No scene changes saved by the tests.

## Blockers and Open Questions
No blocker to using the transferred components. True two-client focus delivery, replicated dialogue/audio and detached-skull mode remain unverified/unimplemented as described in the guide. Custom audio requires listening with selected clips.

## Immediate Next Steps
1. In the main editor use Dark Fantasy > Event Focus > Open Lab; F5/F6 focus, F7 end, F8 independent lock.
2. For authored events add EventFocusSource and EventFocusSequence; follow EVENT_FOCUS_INTEGRATION for signal tokens and timeout tuning.
3. Connect farm events only when requested; maintain separate ownership for lighting and AI.
4. If asked to publish, review and commit only the intended changes; preserve unrelated workspace work.
