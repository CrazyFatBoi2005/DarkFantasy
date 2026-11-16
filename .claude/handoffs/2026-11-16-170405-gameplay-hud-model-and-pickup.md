# Handoff: real-item HUD and minimal inventory

## Session Metadata
- Updated: 2026-11-16 19:33 Asia/Qyzylorda.
- Project: C:/Users/zakor/.codex/worktrees/ui-publish/Dark fantasy.
- Branch: codex/equipment-ui; implementation base 787a8ad59.
- Continues from: [UI publication](2026-11-14-ui-publication.md).

## Current State Summary
Implemented the requested actual-game-model HUD thumbnail and eligible E — Взять prompt. Later user steering also requested minimal inventory decoration and stable player framing after a drop. All three changes now have real FranksConveyor Play captures. Fresh selected native EditMode tests passed43/43 and the solo Play review passed with zero collected runtime errors. Source/evidence commit4cfbfb7ae is pushed. [Draft PR56](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/56) targets main. Do not merge automatically.

## Decisions Made
Remove inventory rails, diamonds, connectors, double frames and ornate corners. Retain thin rectangular slots, attached captions, actual game meshes, seven visible cells and the unlabeled blank second hand. Exclude held/dropped props from character bounds and include installed external skeleton visuals by owner. Preserve gameplay eye camera, actor position, body scale, physical carry, palette C and 8-fps character poses. Other inventory/map work remains later roadmap work.

## Architecture Overview
Continue GameplayHudModel/Presenter/View. ItemHands supplies the actual held object, eligible target and binding: no duplicate raycast or pickup. EquipmentItemPreviewCache renders meshes/materials only, retaining one current HUD thumbnail. Unknown identities retain privacy. GameplayInputGate hides HUD and releases legacy-label ownership. The canonical Player prefab receives an explicitly owner-bound nested HUD through PrefabUtility. Farm objectives hide while routed windows are open.

## Critical Files
- Assets/Game/Scripts/UI/Gameplay/GameplayHudPresenter.cs, GameplayHudModel.cs, GameplayHudView.cs.
- Assets/Game/Scripts/UI/EquipmentWindowView.cs and EquipmentWorldView.cs.
- Assets/Game/Editor/GameplayHudBuilder.cs and GameplayHudLiveReview.cs.
- Assets/Game/Editor/Tests/GameplayHudTests.cs and EquipmentWorldViewTests.cs.
- docs/ui/evidence/2026-11-16/README.md — canonical screenshots, XML and Play report.
- docs/ui/gameplay-hud.md, window-system.md and ui-roadmap-2026-11-16.md.

## Work Completed
- Initially fetched and fast-forwarded the UI branch to main787a8ad59 with runtime LFS assets available. Earlier UI PR12 is already merged; this is a new incremental PR.
- Implemented model slot, eligible pickup palm/prompt, bounded preview lifetime, privacy and input-gate handling.
- Removed legacy class/help overlap and unsupported R-inspection hint when the skeleton router owns R.
- Idempotently installed HUD on shared Player using native prefab APIs. Existing scene references include FranksConveyor, FranksFarm, Lobby, Maze, PortalFloor and test labs. No scene-specific HUD is authored.
- Removed inventory ornament geometry. Fixed cached detached/held-item bounds and added two geometry regressions.
- Captured minimalist inventory before/after drop, actual HUD, legacy label and pickup. Verified occlusion and actual pickup.

## Testing and Validation
Unity6000.5.10f1 DX11. A physical verification copy at C:/Users/zakor/AppData/Local/Temp/df-hud-proof-20261116 ran43/43 EditMode tests and successful solo loopback FranksConveyor Play. SHA256 matches primary for all11 changed C# files and Player.prefab. Final review helper was copied back after primary editor exited normally.

Evidence: docs/ui/evidence/2026-11-16/. Camera distance5.294m before /4.738m after dropping and moving the same lantern12m; actor unmoved, thumbnail visible, eligible E prompt, wall removes target, pickup succeeds, runtime errors0. Images visually inspected. Blank Player= report line is prefab lookup on a runtime-spawned clone; NetworkConfig uses canonical Player.

Limits: no second-client run, narrow-screen visual check or comparable current old-ornate inventory capture. Inventory pair verifies drop stability, not old/new decorative style. Keep PR draft until required evidence/integration checks complete. Historical14/17/128 counts do not validate this iteration.

## Immediate Next Steps
1. For PR readiness capture comparable old/new inventory, test two clients and narrow screen, integrate later main changes and rerun affected checks.
2. Continue remaining inventory/map stages only when requested; current implementation/screenshots are published in PR56.
3. Keep this checkout: PR remains unmerged and unrelated local files need preservation. Cleanup is blocked by those conditions, not forgotten.

## Environment State
- Primary Unity PID3184 exited normally around19:29. Never force-kill editors.
- Verification PID21752 last reports EnteredEditMode at2026-11-16T14:30:37Z. PID20072 is its import worker. Verify current ownership before acting; at most two full editors machine-wide.
- Fixed native request: output/gameplay-hud-live/request.txt. Commands state, install, tests, play, stop. State is timestamped; stale status/DLL timestamps are not proof of loaded state. Never edit C# in Play.
- Start verification editor normally, not with -executeMethod: earlier startup Search initialization threw. GameplayHudProofBootstrap.cs exists ONLY in temporary copy and caps import workers at1; do not ship.
- Copy has independent authored Assets/Packages/ProjectSettings. Only immutable generated artifact blobs hardlinked from closed cache; mutable databases/packages physically copied. Never copy live databases.
- Python: C:/Users/zakor/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe.

## Important Context
Herdr absent; existing checkout/branch reused. Latest fetch19:33 advanced origin/main beyond tested787a8ad59 base. Inspect remote diff before integration. Preserve unrelated dirty materials, fonts, FarmNetworkLantern prefab import data, package settings and pre-existing output/ui-publish-check. Stage explicit UI source/docs/evidence/Player changes only.

## Potential Gotchas
- CUA/computer-use calls timed out. Native helpers worked; no mouse-control success claimed.
- Force-stop plus request-cleanup command was rejected by automatic policy, generic blocked-by-policy reason. It did not execute or get bypassed. Subsequent user Stop and normal native stop were used.
- Solo review disables cloud voice only for this test. Background rendering temporarily enabled and restored on exit.
- Screenshot capture is end-of-frame; hold each state until following stage. Retry equipment opening during transient startup blocking, without bypassing locks.
- Successful pickup fixture uses solid collider bounds and places actual dropped lantern near real eye on ground. Earlier first-renderer aim timed out. Production reach/eligibility unchanged.
- No credentials, caches, logs or temporary scene fixtures in Git.

## Deferred Items
Remaining inventory polish/map legend follow roadmap. No test clothing, amulets or stones granted. No new game mechanics. Branch/worktree cleanup waits for verified merge and preservation of remaining local files.
