# Handoff: DarkFantasy project publication

## Session Metadata
Date: 2026-11-15, Asia/Qyzylorda. Goal: read project chats, publish completed work as PRs and save existing work in separate branches. User explicitly authorized commit, push and PR creation; merging was not requested.

## Current State Summary
Reviewed the 12 other Codex chats belonging to this project, the actual worktrees and relevant handoff chains. Published two review-ready PRs, three drafts, and two additional storage branches. Earlier handoff statements that publication was unauthorized are superseded by the current request. No branches were force-pushed and no PR was merged. Original dirty workspaces remain intact.

## Work Completed
- PR 14: Frank static and diagnostic 8 fps walking scenes, codex/frank-walk-review, head 67d2d3b30, against main. GitHub mergeability clean. Source relocated onto main 3571068c while retaining current renderer and ProjectSettings.
- PR 13: raven model and flight lab, codex/necromancer-hints-art, head 221d92e5a, against procedural-locomotion. GitHub mergeability clean. The broader font/magic task remains unfinished.
- Draft PR 10: physical map reading and left-hand correction, codex/player-map, head 5f08b5bf7, against main. GitHub reported conflicts; integration and artistic review remain.
- Draft PR 12: equipment UI, codex/equipment-ui, head b3a1bffe5, against main. GitHub conflicts and current-main native verification remain. Added historical comparable layout evidence, explicitly labelled in PR.
- Draft PR 11: FMOD authoring setup and 43-track audition tool, codex/sound-design, head 79f7248a3, against main. Unity Integration is still missing; diagnostic event is not selected gameplay audio.
- Saved codex/revival-vfx-hold at b43a4b7: scoped source and existing media copied from the dirty main worktree. Final visible-skull pose verification remains pending; old clips are not final correction proof. No readiness PR opened.
- Saved codex/teacher-demo-media at ba7a21ba5: the completed teacher GIF/MP4 presentation and provenance disclosures.

## Architecture Overview
Publication only: separated task-owned assets, scripts, metadata, documentation and evidence. Excluded local configuration, credentials, Unity migration noise, raw capture caches and redundant download archives. The main source checkout and e767 main worktree retain original edits because other chats own them; do not reapply or delete these changes blindly.

## Critical Files
- docs/game-design/hold-action-ui.md: revival behavior and remaining verification.
- docs/team/tasks/nxvermind/revival-vfx-and-hold-ui.md: current task state and prior recordings.
- .claude/handoffs/2026-11-15-182748-revival-visible-skull-main.md: predecessor for unfinished pose.
- Other branch documents and exact source histories remain authoritative for their own tasks.

## Decisions Made
Publish technically complete lab work for team review; preserve incomplete integration as drafts or a storage branch. Do not mistake PR readiness for final artistic acceptance. Frank uses existing main renderer rather than copying older global rendering files. Herdr was not installed, so managed Codex worktrees were used. The first creation failed due to partial-clone missing blobs; the objects were fetched and replacement worktrees created successfully.

## Validation Performed
Fresh publication checks: scoped staged text diffs and credential-pattern scan; exact bank rebuild via build-banks.ps1 PASS; all 43 playlist URLs resolve to real local audio; Frank validate_walk.py and final_verify.py PASS on the new worktree. All required LFS uploads succeeded. Remote branch and PR states were checked.
Saved native evidence, not rerun during publication: map 28/28 plus build/offline/network; raven latest XML 13/13 with passed Play JSON at 13:37 UTC on November 15; Frank 5/5 and Play from November 14, static model previously 4/4; UI original 128/128 and adapted-source compilation; revival 34/34 before the final height adjustment. No new native Unity run or whole-project suite is claimed.

## Important Context
Never touch Dark fantasy.rar or private configuration. No new Meshy job or charge. The current request authorizes publication only, not automatic integration, merge or deployment. Preserve other chats and their Unity processes. The two temporary publication worktrees may be archived after final push; original worktrees must remain available.

## Pending Work
The publication request is complete after final remote verification and handoff push. Future feature work is outside this publication task: resolve map/UI integration, import official FMOD integration, finish/review revival pose and artistic acceptance.

## Immediate Next Steps
1. Review PRs 13 and 14 with the team; merge only when explicitly authorized.
2. Continue map and UI integration in their own branches, repeat relevant native checks, then mark their drafts ready.
3. Resume revival from its latest handoff using actual source and fresh logs, not the old media or stale process IDs.

## Blockers/Open Questions
No blocker to publication. Map/UI conflicts, missing FMOD Unity package and unfinished revival correction are documented feature limitations.

## Assumptions Made
Existing native evidence applies to the saved task assets; it does not prove compatibility with newly changed shared main code. No artistic approval was inferred from a request to publish.

## Potential Gotchas
Main continued changing during this session. Original local main is 76fe9c48 and is intentionally not pulled through dirty changes. Some completed source is duplicated in the original dirty checkout; publication does not authorize cleaning it. Unity serialized blank values can trigger whitespace warnings; native YAML was retained unchanged.

## Tools/Services Used
Git, Git LFS, GitHub REST/GraphQL via the existing credential helper, connected Codex chat history, bundled Python, installed FMOD Studio CLI. Credentials stayed in process memory and were never printed or saved.

## Active Processes
No Unity process was started or stopped for publication. No ongoing publication watcher is required.

## Environment Variables
No persistent environment changes were made.

## Related Resources
- https://github.com/CrazyFatBoi2005/DarkFantasy/pull/10
- https://github.com/CrazyFatBoi2005/DarkFantasy/pull/11
- https://github.com/CrazyFatBoi2005/DarkFantasy/pull/12
- https://github.com/CrazyFatBoi2005/DarkFantasy/pull/13
- https://github.com/CrazyFatBoi2005/DarkFantasy/pull/14
