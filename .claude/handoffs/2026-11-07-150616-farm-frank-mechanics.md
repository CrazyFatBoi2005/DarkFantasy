# Handoff: Farm Frank design and mechanic briefs

## Current State Summary
Design discussion only. User requested separate Markdown briefs to distribute to other sessions and test independently, then integrate in this chat. Created eight technical briefs plus level design and index. No runtime code or scene changes.

## Important Context
Continues from [farm sheep design](2026-11-04-124227-farm-sheep-design.md). Current decisions supersede compact cave concept: forest spawn, winding path, large house, walled rear animal courtyard. Target 15 minutes comfort and 5 tension, untested. Canonical decisions in docs/game-design/farm/level-design.md. User has not answered whether Frank can wake before sheep reveal. Child and elven wife left alive; do not imply their remains are in kitchen.

## Decisions Made
Frank formerly killed strange creatures including skeletons. Optional letter and nursery convey family history. Tool room contains bone crusher (function undecided) and disassembly artifact. Skull is player core, detached third-person hopping, reassembly, wrong-body indication and crossed control requested. User explicitly confirmed package 04 mapping: own camera follows own skull on the other body; own WASD drives original body carrying partner skull. Separate packages allow independent laboratory testing without simultaneous main-scene edits.

## Work Completed
Created docs/game-design/farm/README.md and level-design.md plus 01 through 08 packages. Appended references to design README, GDD, decisions and old farm-sheep-quest. Preserved prior modifications. Earlier GPT Image concept is in chat and rejected for small scale; do not implement it.

## Critical Files
- docs/game-design/farm/README.md — assignment index and integration boundaries.
- docs/game-design/farm/level-design.md — accepted narrative/layout and open questions.
- docs/game-design/farm/03-body-parts.md — assembly and skull behavior.
- docs/game-design/farm/04-cross-body-control.md — confirmed crossed-control mapping.

## Validation Performed
Documentation creation and local link checks only; no Unity compilation, runtime or multiplayer tests. Briefs explicitly distinguish requirements from proposals and uninspected API concepts. Handoff validator run at completion; report actual result in chat.

## Workspace Differences
Existing Watcher scripts/assets/tests/scene, design README and numerous untracked outputs are unrelated. Only farm folder, appended design references and this handoff belong to current writing work. No branches, commits or pushes created. No code inspected or changed.

## Blockers and Open Questions
No blocker to documentation. Crossed-control mapping is confirmed. Still resolve locomotion coordinate frame, partial swaps, missing limbs, early waking and no-microphone policy. No subsystem is claimed implemented.

## Immediate Next Steps
1. Crossed-control example confirmed and package 04 updated; next clarify movement coordinate frame when needed.
2. Continue house puzzles and 15-minute comfortable exploration design.
3. User distributes packages to sessions; each inspects actual code, creates Herdr workspace and isolated test scene, reports integration interfaces.
4. Integrate approved components in this chat; preserve all unrelated work.
