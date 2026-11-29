# Handoff: UI library repeat review

## Current State Summary
The user requested completion of the four remaining checks and a new PR containing the complete feature, inline screenshots and game-audio video. All four native follow-up checks passed. [PR117](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/117) is open and ready for review, containing the complete feature and15 embedded images. The user reviews and merges; nothing was merged by the agent. This is not feature acceptance.

## Handoff Chain
Continues [prior UI validation](2026-11-26-182759-ui-library-native-validation.md), whose implementation, earlier two-peer checks and recordings remain valid. Its open-PR/main assumptions are superseded here.

## Important Context
Use C:/Users/zakor/.codex/worktrees/ui-prefab-library/Dark fantasy explicitly. Original/e767 checkouts have unrelated changes and remain untouched. The user accidentally merged PR116. Merge5028baf98 was reverted by59be3044b, and the remote main tree was verified identical to pre-merge3ff3089e1. Original zak/ui-prefab-library stays at626b988c5. New codex/ui-prefab-library-review is based on the revert and reapplies the complete original feature again; feature commit0ff8ad889 includes the full original implementation plus follow-up checks and media. No force push or history rewrite of main. Herdr and CodeGraph are unavailable. No subagents used.

## Architecture Overview
The223 shared native UI prefab sources/variants, typography, gallery, dialogue/wheel pacing, seven shop models, inspection and all-Canvas Atlas are unchanged from the prior feature. No production defect was confirmed in this follow-up. Review-media storage, documentation and HUD test preparation changed; production runtime behavior is unchanged. The scoped .gitattributes exception makes this evidence directory ordinary Git binaries; PR images use authenticated repository-relative blob links instead of absolute media.githubusercontent.com URLs.

## Critical Files
- docs/ui/evidence/2026-11-26-prefab-library/README.md — native before/after, media, fixtures and limits.
- docs/ui/evidence/2026-11-26-prefab-library/remaining-checks.json — sanitized assertions for all four checks and16 map boundary combinations.
- docs/ui/evidence/2026-11-26-prefab-library/test-results.json — original failures and reruns, overlapping counts.
- docs/ui/prefab-library-audit.md — migration and validation coverage.
- docs/team/tasks/nxvermind/ui-prefab-library.md — task/branch/review link.

## Files Modified
Complete UI feature is reapplied on top of reverted main. Follow-up adds thirteen native frames, manifest/fog/pickup/edge assertion summaries, evidence-directory LFS exceptions and continuity docs. Production scripts and prefabs retain the exact previous implementation. GameplayHudTests now isolates the scene, waits for compilation and actual Play initialization, and respects the domain-reload setting. Temporary verification sources are archived outside Assets.

## Decisions Made
Preserve accepted art, layout roles, gameplay authority, prices, rewards and8fps character poses. Do not cap rendering, camera, input or physics. Keep1.2s spoken-answer minimum as an unaccepted playtest hypothesis. Publish one new PR after the user explicitly authorized replacement of merged/reverted116; do not merge it.

## Validation Performed
- Manifest: actual aimed Clerk focus; active-shift fixture; arrows change Owlbear/Pen1 to Sheep/Pen2; production E rejects invalid manifest and permits correction;720p F10 remap appears in both prompts.
- Fresh fog: new disposable campaign configured before MapSession initialization; zero lower-floor circles before trip, one12m circle near lift after ordinary aimed E production lift request. Cabin transport observed moving and landed, contains player,100 health. Flock checkpoint marked Delivered only to unlock lift; no rewards or full flock playthrough.
- Pickup: real ItemHands target, shared palm replaces plus, ordinary E picks up Ring lantern, palm clears and held section appears.
- Atlas: actual controller GUI events after matrix projection, no center/zoom assignments. All four clamped corners at1x/8x on both floors pass, seven controls remain inside viewport, labels fit; remapped pan and720p checked. Native illustration also captured cropped against both display edges. Physical OS dragging unavailable.
- Focused Farm review builds v1/v2/v3 succeeded with zero errors. Temporary compute-variant stripper was used only for these review builds; not a full release-build claim and never included in the PR.
- Latest clean-source run:41/42 passed, no skips. The HUD Play Mode test encountered an IOException in unrelated WatcherMotionLab.Close replacing its Library status file. Serial reruns exposed fixture timing before runtime Awake. After fixing initialization and matching the domain-reload setting, the final targeted rerun passed1/1. All failed attempts are preserved, no log suppression.
- Existing26.45s H2641080p/AAC stereo48k game-audio clip rechecked: mean-33.9dBFS, peak-16.6dBFS. No replacement music. Earlier native two-peer dialogue and Farm checks are documented by the predecessor and evidence README.

## Immediate Next Steps
1. The user reviews PR117, including inline before/after, the four requested checks and the audible video. Do not merge without a new explicit instruction.
2. Address concrete review findings on codex/ui-prefab-library-review in the same PR. Finished-feature approval would trigger feature-review-and-fix; no acceptance has occurred.
3. After the user merges, fetch and verify integration before worktree cleanup. Keep the checkout, original branch and ignored verification archives until then.

## Assumptions Made
Positioning and aim are temporary native verification fixtures. Input, focus, pickup, manifest rejection and lift server route use production code. Boundary tests inject Unity GUI events into the controller; they do not prove physical desktop input. No new design approval.

## Potential Gotchas
git -c core.fsmonitor=false; Python UTF-8 explicitly. Browser CUA timed out, and native desktop access stopped because it could not confidently verify the browser URL; no more desktop input was attempted. Relative GitHub image syntax is documented for private repositories; source/API checks cannot establish visual browser acceptance. Video is linked with a screenshot poster because the Markdown sanitizer removes raw video tags. API verified15 rendered image tags on github.com and exact remote/local byte hashes for all15 PNGs and both MP4s; pr-media-check.json records this without credentials. Online Relay and a complete two-peer death/checkpoint cycle remain outside this follow-up verification.

## Cleanup and Environment
The native players are closed. All task-owned test editors exited; verify machine-wide roots before another editor launch. Maximum two editor roots machine-wide. Five temporary sources and metas moved to ignored output/ui-prefab-library/verification-source/followup-review: UiNativePeerProbe, UiReviewAudioCapture, UiRemainingChecks, UiRemainingBuild and UiReviewShaderStripper. Original archives preserved. Build/test-owned settings noise is excluded and restored after the final test. No recursive deletion or remote branch removal. Do not archive this checkout before human review and merge.
