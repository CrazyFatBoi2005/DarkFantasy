# Handoff: Player research and 50 concept proposals

## Session Metadata
- Created: 2026-11-05
- Project: /Users/1nternetdirector/Unity/DarkFantasy
- Branch: procedural-locomotion (existing checkout; no new branch or commit)
- Session duration: approximately one hour

## Handoff Chain
- Continues from: [player/render redirection](2026-11-05-200336-player-render-redirection.md).
- Supersedes: predecessor's pending visual research and concept-production steps only.

## Current State Summary

The user requested deeper visually supported research and 50 new player concepts, initially specifying GPT Image 2.6. They explicitly accepted the latest model available in Codex. Built-in image generation produced 54 images, yielding 50 final proposals Z01–Z50. Research covers eight social/physical games plus Dark Souls and Bloodborne. Offline gallery, comparison, scoring/export, five contact sheets and evidence videos are ready. No concept is selected; no 3D generation or Unity modifications were performed by this task.

## Codebase Understanding

## Architecture Overview
This is an art/research delivery under design/concepts/player-redesign. Runtime character, teeth, wardrobe, held items, locomotion and renderer remain integration constraints. The old ASCII requirement is superseded by the accepted visual redirection; preserve the renderer as an option. Existing Gloom Sprout is not approved as the new production base.

## Critical Files
| File | Purpose | Relevance |
|---|---|---|
| design/concepts/player-redesign/review/index.html | Offline interactive gallery | Start team review here |
| design/concepts/player-redesign/research/research.md | Sourced research | Facts, observations and proposals separated |
| design/concepts/player-redesign/candidates/manifest.json | Fifty candidates with metadata and exact active prompts | Canonical image versions |
| design/concepts/player-redesign/review/qa.md | Visual findings per candidate | Limitations and changes |
| design/concepts/player-redesign/review/evidence.html | Eight trailer players and proportion chart | Visual support |
| docs/game-design/player-model-redesign-plan.md | Task scope and delivery links | Next phases |

## Key Patterns Discovered
A strict shared prompt gave coherent presentation but compressed body diversity. Stronger anatomy directions improved Z13, Z21 and Z32. Z44 needed correction of an unintended temple hole. Source footage supports visible behavior, not skeletal or network implementation claims.

## Work Completed

## Tasks Finished
- [x] Read design context, latest relevant handoff and mandatory design skills.
- [x] Research eight games using official Steam media, developer sources, SteamDB/SteamCharts snapshots; distinguish sales, free claims and player counts.
- [x] Inspect screenshots and eight trailer storyboards; record visual references and approximate proportion annotations.
- [x] Generate and individually view 50 final full-body/face/hand cards; four replacement generations; preserve originals.
- [x] Create five contact sheets and compare all candidates.
- [x] Build offline gallery with five scoring criteria, decision/comment, local persistence and JSON/CSV export.
- [x] Validate gallery in headless Chrome: all 50 images, zoom, comparison, filter, persistence, both exports, video metadata, no JS errors.
- [x] Update task document and README. Remove a verified identical duplicated block from the task document.

## Files Modified
| File | Changes | Rationale |
|---|---|---|
| design/concepts/player-redesign/ | New research, media, candidates, review, contact sheets | Requested deliverable |
| docs/game-design/README.md | Added delivery links | Durable index |
| docs/game-design/player-model-redesign-plan.md | Progress links; identical duplication removed | Accurate task status |
| .claude/handoffs/2026-11-05-210543-player-research-50-concepts.md | New handoff | Continuity |

## Decisions Made
| Decision | Options Considered | Rationale |
|---|---|---|
| Use available Codex image generator | Exact version versus available model | Explicit user clarification; tool does not expose model ID |
| Keep all 50 as proposals | Choose winner automatically | User's plan requires team choice |
| Separate observations from algorithms | Infer rig from video | Footage does not prove implementation |
| Use v2 for Z13/Z21/Z32/Z44 | Keep first versions | Stronger silhouettes; repair head artifact |

## Pending Work

## Immediate Next Steps
1. Let the team review gallery and export independent ratings; record chosen ID only after their decision.
2. Prepare agreed front/side/back and clarify teeth/hand/neck anatomy for chosen candidate.
3. Test a proportional blockout with actual camera, held lights, heavy carry, crawling and current animation before production 3D.

## Blockers/Open Questions
- Final concept, mouth mechanism and acceptable proportion changes are unselected.
- Input latency, network interpolation and other games' exact rigs were not measured or established.
- No actual model was tested for topology, retargeting, wardrobe fit or in-game darkness.

## Deferred Items
3D production, asset replacement and renderer work require the later selected design. Team votes are absent; the gallery contains no fabricated votes.

## Context for Resuming Agent

## Important Context
Preserve unrelated dirty workspace changes (many Assets and ProjectSettings files predated this task). Do not attribute them to this work or revert them. No commits or branches were made. Any branch work must use Herdr. The user wants action without repeated confirmation; current deliverable scope was research and 50 concepts. Four rejected/superseded v1 files remain beside finals; use manifest.image, not a glob of all PNGs, to count candidates.

## Assumptions Made
- Neutral common costume/lighting makes anatomical comparisons easier.
- Social readability and toothless base are maintained project constraints.
- Proportion chart is a screen-space estimate; hats excluded, poses and perspective vary.

## Potential Gotchas
- research/build_candidates.py is an INITIAL scaffold and resets metadata; do not rerun over final manifest.
- review/build_review.py safely rebuilds gallery from manifest; contact-sheets/build_sheets.py builds sheets.
- Some slim families remain similar; qa.md states this. Do not advertise fifty completely independent silhouette archetypes.
- Images have opaque backgrounds. Gallery light/dark surround is not an in-game silhouette test.
- Generated hand detail can be mirrored; not an orthographic modeling guarantee.
- Local research video copies omit audio. Do not claim voice amplitude synchronization was observed.
- Exact model version is unknown, not verified as GPT Image 2.6.
- Original prompt numerical ratios are requests, not actual asset measurements.

## Environment State

## Tools/Services Used
Built-in image generator; web search; Steam API; ffmpeg; Pillow; temporary isolated Python tools for Markdown and Playwright. Images saved in project; generator originals also remain in Codex generated_images.

## Active Processes
No image generation, browser test or local server remains running from this task.

## Environment Variables
No new environment variables or credentials required.

## Related Resources
- design/concepts/player-redesign/review/verification.json
- design/concepts/player-redesign/research/art-brief.md
- design/concepts/player-redesign/contact-sheets/index.html
- docs/game-design/render-rebuild-yapyap.md
