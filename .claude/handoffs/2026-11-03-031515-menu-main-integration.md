# Handoff: Integrate terminal menu into the main DarkFantasy project

## Session Metadata
- Date: 2026-11-03, Asia/Almaty
- Branch: codex/merge-adaptive-menu; target procedural-locomotion
- Main checkout: /Users/1nternetdirector/Unity/DarkFantasy
- Continues from: [menu history](2026-11-02-152506-zombie-menu-portrait.md)

## Current State Summary
The user found the old menu because Unity was opened on procedural-locomotion rather than the menu worktree. They explicitly requested merging the updated menu into the main project. Integration starts at 0c5ea27 and merges codex/adaptive-pc-menu (627cc21). Code merged automatically; three design-document add/add conflicts were resolved by retaining the main committed item design and adding the approved menu/hub implementation. The actual main checkout has richer uncommitted design documents; these must be retained during final transfer, along with the manually placed PortalFloor preview body and HeldItem edits.

## Important Context
All local tracked changes and the untracked AGENTS.md were backed up to /tmp/darkfantasy-menu-merge-backup, with a hash manifest. Do not drop or overwrite unrelated main changes. Original main branch has 25 local commits before integration. Preserve its current AGENTS.md, which carries newer user instructions, instead of replacing it with the older menu branch guide. Branch work uses Herdr. Main Unity was idle in WardrobeDemo when checked through computer-use.

## Work Completed
- Merged terminal/menu art, adaptive RU/EN, streamer mode, physical PortalFloor gathering and Escape session menu with the newer locomotion, item and wardrobe code.
- Preserved newer HeadSelfHide/PlayerZombieMover/NetPlayer logic through automatic merge.
- NetPlayer now hides a scene-placed non-player preview body in a live PortalFloor session. This preserves standalone scene preview but prevents duplicate bodies/cameras in network play.
- Ran AdaptiveMenuSmoke on the combined scene including the user's local preview body: PASS, 72 language/size captures, physical walking, portal cancellation/start, Maze, shutdown and rehost.
- Full EditMode: 320 total, 314 passed, 4 failed, 2 skipped. Three AsciiRuntimeController failures are known exact Color/material snapshot issues (the main material also has _HeadImpact); the fourth StoneCannonSceneTests failure was reproduced separately on unchanged 0c5ea27 in codex/character-wardrobe, before menu integration. No additional merge-specific failures.

## Critical Files
- Assets/Game/Scripts/Net/NetPlayer.cs — ignore standalone preview bodies during hub sessions.
- Assets/Game/Scripts/UI/AdaptiveMainMenu.cs — approved terminal UI and session menu.
- Assets/Game/Scripts/Net/PortalSessionFlow.cs — NGO scene lifecycle and disconnect/rehost.
- Assets/Game/Scenes/Lobby.unity — start here for the actual menu.
- Assets/Game/Scenes/PortalFloor.unity — preserve local preview placement while adding session components.
- docs/ui/adaptive-menu.md — menu implementation history and limitations.
- output/menu-review/merged-editmode.xml — integrated test report.

## Decisions Made
Use the existing procedural-locomotion branch as the user's main project branch, not an unrelated Git main branch. Merge code in a Herdr integration worktree, then fast-forward the main checkout and restore the user's scoped local overlay. Do not rebuild the tuned player prefab or reset local item/design work. The new menu remains on Lobby; WardrobeDemo is a separate demo scene.

## Final Integration Outcome
Merge c49b749 was fast-forwarded into the main procedural-locomotion checkout. The original scoped local overlay was restored and hash/content-checked: HeldItem unchanged, all three design documents retain their original content plus the menu section, local PortalFloor preview body remains, and the current AGENTS.md is preserved. The live main Unity window was switched from WardrobeDemo to Lobby, Play was started, and the actual terminal main page and illustrated HOST/JOIN page were visibly confirmed through computer-use. Main Unity is left running on HOST/JOIN for the user to test.

## Immediate Next Steps
1. User can test the updated HOST/JOIN page already running in the main Unity window. Continue from the main checkout, not the old isolated menu editor.
2. Continue game UI work from the main project, using a new Herdr worktree for branch edits. Start Lobby for the menu; WardrobeDemo remains an independent demo.
3. Final HUD, campaign/NPC hub content and coursework export/video remain outstanding.

## Blockers/Open Questions
No merge blocker. Four existing baseline test failures remain and are outside this integration. Relay/Vivox were not retested; local session smoke uses Direct and disables voice. Campaign content, final HUD and coursework export/video remain pending.

## Environment State
Unity 6000.5.10f1 is installed; project metadata remains 6000.5.4f1. Use --burst-disable-compilation in batch. Main and menu editors are separate processes; check Play state before modifying scripts. Tests can regenerate package/version/physics settings and motion screenshots; restore only changes generated by this work in the integration worktree. Never restore unrelated main files.

## Publication and Preservation
procedural-locomotion was successfully pushed to origin (through e13e9ea before this final documentation update). The scoped temporary stash was removed only after restoring/verifying its contents; independent backups remain in /tmp/darkfantasy-menu-merge-backup. Temporary integration worktree cleanup follows this final context commit. Main local edits remain uncommitted exactly as intended. Handoff validator scored 92/100 with no secret findings.
