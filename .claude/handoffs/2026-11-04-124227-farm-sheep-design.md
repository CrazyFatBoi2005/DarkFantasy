# Handoff: Farm sheep quest design

## Current State Summary
User requested four separate MD work packages and subagents, reviewed by root: item inspection with personal thoughts; sheep visual concept using zombie-accessories; farm quest with 50 identical sheep; necromancer door dispensing personal quest drawings. Documentation and two concept images completed and reviewed by root; no runtime implementation in this task.

## Important Context
Accepted: one target among 50 identical sheep. Holding correct sheep and succeeding Charisma reveals human eyes. Intelligence changes inspection text, not sheep check. Quest drawing has a copy per player; rotation and translucent thought panel on right. User supplied eye reference, preserved in output/sheep-concept/human-eyes-reference.png. Main checkout has extensive unrelated modifications; do not revert. No branches or commits created. Herdr mandatory if implementation branch starts. No CodeGraph directory. RTK.md absent.

## Decisions Made
Preserve user requirements separately from proposals. Sheep colour, exact layout, repeat attempts, reveal persistence/shared visibility and campaign position remain unapproved. Recommend small authored farm loop and shared persistent reveal, but no final approval. Brainstorming requires concrete design approval before code; zombie-accessories requires concept approval before 3D and a specified paid budget. User requested actual concept, which is authorized; no paid Meshy task authorized.

## Work Completed
Recovered archive in preceding conversation. Created farm-sheep-quest.md and delegated other three exclusive documents. Appended accepted requirements to GDD, decisions and index. Corrected obsolete claim in GDD that archive is unavailable. Saved reference image. Reviewed inspection document: verified author states source reading only and correctly separates Intelligence from Charisma. Concept images saved as output/sheep-concept/sheep-master-v1.png and sheep-eye-reveal-study-v1.png. Parent visually inspected both: readable complete sheep and distinct human-eye change; eyes are more realistic than body and remain an art approval point.

## Critical Files
- docs/game-design/farm-sheep-quest.md — accepted quest requirements and proposed loop.
- docs/game-design/item-inspection-thoughts.md — inspection design.
- docs/game-design/necromancer-quest-door.md — door and copy issuance design.
- docs/game-design/sheep-art-animation.md — concept and animation brief.
- docs/game-design/GDD.md — latest accepted excerpt.
- docs/game-design/decisions.md — dated user decision.
- output/sheep-concept/human-eyes-reference.png — original user reference.

## Validation Performed
Read relevant design and prior dice/equipment handoff, checked staleness but current docs already supersede old implementation status. Parent reviewed inspection spec. No Unity compile, runtime test, animation or multiplayer test performed: docs/concept only. Parent reviewed all four docs and resolved Intelligence snapshot and late-join wording, explicitly separated world eye checks from preview, and flagged whether reveal is required for hand-in as a proposal.

## Immediate Next Steps
1. Review concrete design and two concept images with user; parent review already completed.
2. Present concrete design and concept for user review, explicitly noting animation/3D not yet built.
3. Resolve retry policy and reveal visibility/persistence before implementing farm interaction.
4. After design approval, create implementation plan and Herdr checkout; implement inspection then personal drawing issuance, sheep model/rig and farm slice.

## Blockers and Open Questions
No technical blocker in documentation. Exact colour, sheep carrying pose, animation timings, roll threshold/retry and quest completion delivery remain proposals. Avoid infinite random retries from UI reopening and avoid impossible solo success. A sheep model/rig does not exist from this request yet; do not claim an animated asset.

## Workspace Differences
Only documentation and output/sheep-concept artifacts belong to this request. Existing dirty scenes, scripts, packages, equipment files, character work and rendering work are unrelated and preserved. Agents edit exclusive docs/output, not shared code.
