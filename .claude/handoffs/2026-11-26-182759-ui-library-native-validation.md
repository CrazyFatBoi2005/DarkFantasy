# UI prefab library — final review handoff

Updated: 2026-11-26 21:10 Asia/Qyzylorda. Branch: `zak/ui-prefab-library`. Continues [initial handoff](2026-11-26-155909-ui-prefab-library-start.md).

## Current State Summary
The UI migration and curated evidence are published in [PR116](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/116), open for review against main. Implementation commit51edea2d0 was pushed with36 LFS objects. Native source is clean of temporary capture drivers. Latest graphics checks passed7/7 after cleanup. The user reviews and merges; nothing was merged. See the audit for exact coverage and remaining native gaps; do not claim a complete campaign playthrough.

## Important Context
Use only `C:/Users/zakor/.codex/worktrees/ui-prefab-library/Dark fantasy`. Original and e767 checkouts have unrelated work and were not touched. Branch base and remote main were refreshed and remained3ff3089e1. All UI prefabs, meshes, catalog references and scenes were authored through native Unity APIs; no handwritten YAML. No subagents were authorized. Character poses remain8fps; no game/render/input/physics cap was introduced.

## Architecture Overview
223 actual shared UI prefab sources/variants live under `Assets/Game/Resources/UI/Library/`, with a native gallery. Existing controllers bind data through UiPrefabLibrary, UiLayout and UiOverlaySurface. Atlas textures and controls share Canvas draw order. Dialogue keeps one speech timeline across Line/Voting and result/ChosenLine; all voters are still required. The seven orb previews contain approved browser mesh data, with a native catalog reference and visual-only cache. No gameplay scripts are instantiated for thumbnails.

## Critical Files
- `docs/ui/prefab-library-audit.md` — inventory, corrections, validation and limits.
- `docs/ui/shared-library.md`, `docs/ui/prefab-standard.md` — actual sources and consumers.
- `docs/ui/evidence/2026-11-26-prefab-library/README.md` — before/after PNGs, two MP4s with game audio, timings and sanitized test summaries.
- `docs/game-design/ui-dialogue-pacing-review.md` and `docs/game-design/group-dialogue-runtime.md` — direction, implementation and hypotheses.
- `Assets/Game/Editor/Tests/InspectionRenderingTests.cs` — actual GPU pixels, title/section layout and live keycaps.

## Files Modified
The work includes shared-source adapters, dialogue pacing and synchronous host Solo revision correction, menu label/input geometry and remapped submit, all-Canvas Atlas, inspection layout and nested wrappers, current bindings, F2 UI and channel-presence handling, seven shop models and confirmation/receipt behavior. Native generated assets, targeted regressions, documentation and curated media are included. Import/test settings noise is excluded. The task card stays doing pending the user's review.

## Decisions Made
Preserve terminal menu identity, accepted HUD, cloth equipment, physical note/impression and illustrated Atlas. First confirm reveals, later confirms the answer. Do not answer for a slow reader. Display one group result with its speaker. Overlap result display and spoken answer instead of two serial holds. Keep prices, effects, vote authority, weights and reward delivery. The1.2-second short-answer minimum remains a playtest hypothesis; user art acceptance is open.

## Validation Performed
- Graphics suite303/305, then both corrected cases2/2. Later focused runs15/15,12/12,16/16 and inspection sections2/2. Final after removing capture helpers7/7, no skips. Counts overlap; do not add them as unique tests.
- Complete Windows review builds succeeded with eight inherited missing ASCII-prefab messages in HubScene/Lobby/Maze/PortalFloor. Owning missing GUID was checked; no automatic known-failure allowance and no zero-error full-project claim. Final focused inspection build succeeded with zero errors.
- Real Windows host/client completed matching Solo, unanimity and disagreement. Exactly two voters, eight-second second-reader wait, pause does not vote, hold cancel cancels both, reduced motion and720RU. Final voice panels Connected. Mic muted normally for game-only audio and restored.
- Fresh Farm two-peer run completed Frank from ordinary E through closing rules, terminal phase6. Earlier client-exit diagnostic is not counted as completion.
- Native Main/Play/class/settings/controls/remap, gallery, equipment, both Atlas floor controls, empty hands, seven shop models/rotate/zoom/no budget/one Enter/focused Cancel/Escape/real receipt/owned/720RU, item rotation/live remap and door-issued note through R at720p.
- Native lower-floor map at manifest desk shows fog boundary, player and station label. Native wipe art and full subtitle shown. These are visual checks, not a complete network failure/checkpoint test.

## Remaining Verification Gaps
Manifest editor aimed activation was not completed. Fresh fog after a normal lift trip, extreme physical-mouse pan edges and a final targeted pickup-palm frame remain native gaps. Overlay UV clipping and pickup/empty-hand states have automated coverage. Online Relay joining and a full two-peer failure/checkpoint cycle were not rerun. The task explicitly asks to record gaps. Be candid in the PR and preserve human review.

## Immediate Next Steps
The user reviews PR116 and performs the remaining manual acceptance listed in the audit. Keep follow-up work on the same branch and PR. Do not merge without an explicit new instruction. No additional implementation change is pending from a confirmed failing test. Acceptance of the finished feature triggers the project's feature-review-and-fix workflow; it has not been triggered yet.

## Assumptions Made
Native playtest fixtures accelerate positioning. Shop review bypasses corridor checks and grants200 Favor; purchases still use production server RPCs and receipt, showing150 after a50-cost item. Lower-floor shift fixture marks the flock delivered and starts the batch; it is not a flock/tutorial playthrough. The lab seal is authored box geometry, not a white fallback. Do not replace its art to make a diagnostic screenshot prettier.

## Potential Gotchas
Use git -c core.fsmonitor=false. Python's default here is CP1251: always use explicit UTF-8. Raw recordings, players, tooling and logs remain under ignored output/ui-prefab-library. The after MP4 is26.45s, H2641080p/AAC stereo48k, non-silent. Capture intervals vary and an Editor build ran alongside it, limiting performance comparisons. Never copy stale next-source/migration/activation scripts over actual Assets. No CodeGraph/Herdr or successful CUA review is claimed.

## Cleanup and Environment
All standalone players are being closed. Native tests exited. Five temporary drivers and their metas were moved out of Assets to ignored verification-source: UiPrefabReview, UiPrefabSessionBridge, UiReviewShaderStripper, UiNativePeerProbe, UiReviewAudioCapture. Keep permanent GroupDialogueLabBillboard. The unconditional test shader stripper must stay excluded. Scoped source/rendering/ProjectSettings noise was restored. Shelf.fbx shows a stat/LFS flag with no content diff; do not stage it. Seven equipment previewModel references and OrbShopPreview assets are intentional. Native asset serialization adds empty description fields with trailing spaces; do not hand-edit YAML to silence that. C# and docs whitespace checks are clean.
