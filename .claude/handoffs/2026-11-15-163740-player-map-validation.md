# Handoff: карта B/A и пинг B — проверка кандидата

## Session Metadata
- Updated: 2026-11-15, Asia/Qyzylorda.
- Project: C:/Users/zakor/.codex/worktrees/player-map/Dark fantasy
- Branch: codex/player-map, base ec69eb03, tracks origin/codex/player-map.
- Work is uncommitted. Commit, push and merge are not authorized.

## Handoff Chain
Continues from [2026-11-14-212934-player-map-presentation.md](2026-11-14-212934-player-map-presentation.md). This file supersedes its process state, next steps and pending design choices. The predecessor retains the initial main/task reading, spec approval and import history.

## Left-hand correction completed —15 November
The user requested fixing the LEFT hand after viewing the candidate. Current source puts the left wrist at the supporting edge (-.54,-.30 of sheet size, -.022m below), aligns its anatomical palm normal with the paper and its fingers inward along the plane. PaperRotation fixes a reversed +X axis which previously crossed the hands; printed UV north is kept oriented to the reader. Fresh first-person/F10/remote frames show the hand below the paper and no crossed wrists. Unique current GIFs are under docs/team/tasks/nxvermind/media/player-map-polish/left-hand-fix; left-hand-before.gif preserves the baseline. User artistic acceptance remains pending.

Final28/28 target tests, Windows build and all offline/network probes passed. The first attempt hit the fixture's3s cold-start deadline at progress0.01679; its logs are retained in ignored history/left-hand-cold-start-test. The fixture now runs in background and gives30s for the first rendered frame, while pure motion tests still enforce0.65s. A subsequent27/27 take exposed the reversed paper axis visually and was not published. Current28/28 includes the axis regression and actual-wrist ordering assertion. All settings noise was removed and original Packages hashes verified again. No task process is active.

## Current State Summary
The user approved physical reading, B screen/A folded sheet and a screen appearing after unfolding at about 0.65 s, with immediate control on close/damage. On15 November the user selected B Focus after real A/B/C ping GIFs. It is now the default; A/C remain in the lab. This is acceptance of a ping choice, not acceptance of the finished feature. Artistic acceptance of the remaining presentation is still pending.

The final run passed28/28 targeted EditMode tests, Windows Development build and every offline/network state probe. Its real visible footage verified the atlas, isolated unknown floor, first-person hands/paper without head clipping, full skeleton in F10, immediate damage cancellation and the FULL Watcher for both remote observers. The remote camera ownership defect is fixed and covered by an inactive-camera integration regression. Fresh user-facing GIFs/PNGs and the result matrix are in the task docs. Dependencies were restored byte-for-byte and known Unity settings migrations removed. No task process remains active. The candidate is ready for human artistic review; task status stays doing until that review.

## Architecture Overview
PlayerMapView owns logical openness, input/cursor, held-item visibility and delayed screen readiness. MapReadingMotion is the reversible timer. MapReadingPresentation overlays two-arm IK/head inclination on the real Watcher rig and builds four panels. MapSession replicates an atomic reading record with author, floor and revision on its existing NetworkBehaviour. MapPaperSurface shares per-floor materials/fog. MapScreenArt restores RenderTexture.active and GL.sRGBWrite after offscreen conversion. MapReadingBodyMask retains the real rig's arm triangles for the owner; observers keep the original body. A same-bones shadow renderer preserves the body shadow, while the separate rigid skull/jaw use ShadowsOnly during owner reading. Assets/importers, palette and world lighting are unchanged.

## Critical Files
- Assets/Game/Scripts/Map/MapReadingPresentation.cs — pose, ownership, framing and per-axis camera restoration.
- Assets/Game/Scripts/Map/MapReadingBodyMask.cs — runtime owner mask and reversible rigid-head/shadow handling.
- Assets/Game/Scripts/Map/PlayerMapView.cs — B screen, B ping default and immediate logical close.
- Assets/Game/Scripts/Map/MapPresentationProbe.cs — explicit development-only captured scenarios; normal play is untouched.
- Assets/Game/Editor/Map/MapPresentationValidation.cs — duplicate scene, build-list registration and isolated Windows build.
- Assets/Game/Editor/Tests/PlayerMapIntegrationTests.cs — saved scene fixture, real masks, inactive-camera regression, grip, interruption and held-item fixture.
- docs/game-design/player-map-presentation-review.md — choice matrix, evidence and actual verification.
- docs/team/tasks/nxvermind/media/player-map-polish — selected native capture GIFs/PNGs.
- output/player-map/polish/run-validation.ps1 — local orchestration, restores dependencies in finally; ignored machine-specific helper.

## Key Patterns Discovered
Graphics.Blit from IMGUI must restore its render target, otherwise the cached plan contains the UI. Camera restoration compares axes independently because movement writes height. Capture grip error at the end of LateUpdate, before pose removal. Watcher has a skinned body plus separate rigid Floating_Skull/Jaw meshes; the FBX is already readable, so no importer edit is needed. Camera.enabled does not prove that a remote camera GameObject is active. Do not derive network ownership solely from that flag.

## Work Completed
- Main AGENTS/task and context read; scope/design discussed and spec approved before implementation.
- Separate worktree reused on codex/player-map. Herdr was absent; fallback was reported. Missing LFS content was fetched.
- Runtime, shaders, editor tools, meaningful tests and canonical design/task documentation implemented.
- Presentation scene created via Unity API with new GUID e6248bd8167ac0945994222fe24aa697; original GUID507837c02bb314c37a5cf36d2547e066 preserved.
- Original lab scene/prefab changes caused by the old fixture were restored; the test uses the saved presentation copy.
- Actual visible captures replaced black batch captures. UI render-target leak, first-person clipping, stale ping echo and camera restoration fixed and verified in the completed run.
- User selected ping B; remote ownership fix passed both the regression and fresh visible network capture.

## Files Modified
Intentional: Map runtime/editor/tests and their metas, paper/night shaders, copied presentation scene/meta, one EditorBuildSettings scene entry, .gitignore for raw validation output, design/spec/plan/task/review docs, selected media and handoffs. Known auto-generated shared settings noise was restored to HEAD after Unity exited; its patch is retained locally in ignored output. Original manifest/lock hashes match the saved originals. Only the intentional presentation scene entry remains in ProjectSettings.

## Decisions Made
- B screen/A physical sheet are the accepted starting direction. Ping B Focus is the accepted symbol choice.
- 0.18 lift +0.30 unfold +0.17 settle = about0.65 s; close0.35 s is decorative. Pose/size values remain tuning hypotheses.
- Close returns input immediately. Damage removes pose/framing immediately; a new ping interrupts folding.
- World pillar/wave/outline, author colour, controls and ping mechanics are preserved.
- Palette C remains unchanged. No global grading, exposure or ASCII renderer edits.

## Pending Work
## Immediate Next Steps
1. Show the first-person and side GIFs from the task media directory for human artistic review; B ping choice is resolved.
2. If the user requests tuning, preserve accepted sequence/controls, change only the relevant pose/art values and repeat appropriate verification.
3. If the user accepts the completed feature, read/apply feature-review-and-fix automatically per AGENTS. Ping/concept approval alone did not trigger that workflow.
4. Do not commit/push/merge without authorization. Main-scene integration remains out of scope.

## Blockers/Open Questions
- Artistic acceptance of B/A and pose is pending. No technical validation blocker remains.
- User confirmed desktop unlocked and no Unity package error modal; do not ask those again.

## Deferred Items
No main-scene integration, disassembled-skeleton coordinates, full heavy-item multiplayer integration or common skull-colour source. The held-item test uses a seeded fixture; it is not a full torch/heavy-item playtest.

## Important Context
Preserve original checkout C:/Users/zakor/Documents/ChatGPT/Dark fantasy and other tasks' Unity instances. Never stop a PID solely from an old log: PID reuse was observed. Check executable/project ownership. Never touch Dark fantasy.rar. Use this current authorized worktree only.

Temporary refs to24 local packages of the SAME versions avoid resolver stalls. Exact original manifest/lock are under output/player-map/polish/dependency-backup with .original suffix; local snapshots have .local.json suffix. Pipeline finally restores both; verify byte equality. Do not publish local package paths.

## Assumptions Made
Purely technical ownership/camera fixes preserve accepted behavior. The controlled floor0 route exposes NPC/interactions, while upper floor stays unknown. These are reproducible lab scenarios, not a claim of manual player traversal.

## Potential Gotchas
- Scenes in Build must include the presentation copy; NGO otherwise tries a batch DisplayDialog and breaks the fixture.
- Unity AI relay startup is suppressed only for explicit batch --map-validation via the package's test-bootstrap API. Strict LogAssert stays enabled.
- Do not edit assets in a playing editor; no worktree editor is kept open during source changes.
- Normal visible standalone windows are required for captures; batch standalone returned all-black PNGs even with valid network state.
- Archive existing capture directories before reruns to avoid stale high-index frames.
- DefaultVolumeProfile, PC_RPAsset prefilters, UniversalRenderPipelineGlobalSettings, GraphicsSettings, ProjectSettings and ProBuilder/Vivox automatic changes were restored. The intentional EditorBuildSettings scene entry remains. Any new editor run may regenerate migration noise.

## Tools/Services Used
Unity6000.5.10f1. Unity MCP unavailable; Unity API invoked through isolated editor processes. CUA inventory repeatedly timed out, completion_summary was sent, no app inputs performed. The earlier restricted sandbox could hang; current permissions are full access with approval never. Use exec WITHOUT sandbox_permissions. No automatic approval rejection occurred. Bundled Python/Pillow encode unchanged captured PNGs as GIFs; no fabricated frames.

## Active Processes
None owned by this task. Pipeline session12195 completed successfully and restored packages in finally. All prior session/PID references are stale; always verify current process ownership.

## Environment Variables
Only PYTHONUTF8 was used as a task-specific environment variable. No credentials or private client configuration stored.

## Validation
Final28/28 targeted EditMode passed (13:04:08–13:04:15 UTC15 November); Windows build passed; no error CS/Shader error in current test/build logs. Offline logicalImmediate/screen/ready/damage true, grip0.000000674m,82/82 frames visible. Host ready/cancel pass, grip0.000000477m; client and late reading/page/cancel pass,2/2 visible frames each. Surface/object ping pass with remote gesture angles61.2/72.1 degrees. Pipeline completed at18:11:42 local. Viewed first-person unfolding, F10 open/close and remote reading PNGs for the hand fix. Native current GIFs contain12 first-person and18 side frames. Original manifest/lock hashes match; known settings migrations restored; git diff --check passed. Full-project suite was not run. Artistic acceptance remains pending.

## Related Resources
- docs/team/tasks/nxvermind/player-map-polish.md
- docs/superpowers/specs/2026-11-14-player-map-presentation-design.md
- docs/superpowers/plans/2026-11-14-player-map-presentation.md
- docs/game-design/player-map-presentation-review.md
- docs/game-design/player-map-runtime.md
- output/player-map/polish/build.log
- output/player-map/polish/pipeline.txt
