# Handoff: UHPA requirements and proposed specification

## Session Metadata
- Created: 2026-11-05, Asia/Qyzylorda
- Project: D:/Users/McLay/DarkFantasy
- Branch: codex/project-snapshot-2026-11-05
- HEAD: 3d7c302
- Scope: requirements discovery and documentation only; UHPA implementation has not started.

## Handoff Chain
- New module discussion, not a continuation of the physical-carry task selected automatically by the scaffold.
- Earlier onboarding context: .claude/handoffs/2026-11-05-human-readable-onboarding.md.
- Supersedes: none.

## Current State Summary
The user completed an interactive UHPA questionnaire and asked to accept all answers in one batch and prepare a reviewable specification and staged development plan. Both documents were written and independently reviewed. The user then explicitly approved the proposals and requested detailed tasks for stages 1–3. Fifteen detailed tasks are now written across a plan index and three stage plans. Implementation has not started; wait for the user to review/authorize execution of the detailed plan.

## Important Context
The user is new to Unity and C# and wants clear Russian explanations and human-readable files. They prefer one interactive form with a final bulk submission, not individual question messages. The questionnaire initially sent individual answers; a conversation visualization fixed this and delivered all 20 answers together. Three earlier answers were prefilled. Canonical responses are now in docs/game-design/uhpa/questionnaire-answers.json.

Hivemind is explicitly disabled. Do not use its rules, memory or goals. Do not commit, push, merge or deploy based on acceptance of design alone. The user's last unrelated model screenshot was explicitly identified as belonging to another chat; do not diagnose it or let it change UHPA requirements.

## Architecture Overview
Proposed portable Unity core describes anatomy, body capabilities, support planning and pose solving. Unity binding, editor/MCP authoring and DarkFantasy adapters have separate responsibilities. Ordinary controller movement is kinematic; injury causes real physics ragdoll followed by a compatible recovery transition. Each state has one authority over body root and bones. Core reports capabilities and required free hands; gameplay performs item drops and applies rules. AI calibrates through Codex/MCP at development time only, without changing source models. Runtime never calls AI.

## Decisions Made
Accepted by the user:
- Fully procedural ground locomotion; clips allowed for complex actions.
- Normal humanoids with different rigs/proportions, limb availability flags retaining bones, combined arm/leg loss; one leg loss means crawling.
- Losing all four limbs is not part of this game.
- Physical fall and recovery after injury are mandatory; ordinary jump/air animation remains deferred.
- Automatic item drops when hands are needed for support; simple foot/palm contacts and self-body avoidance.
- Slopes, stairs, small drops and translating/rotating nonsteep platforms.
- Neutral stable first reference; same body first/third person and NPC; camera stays stable with separate optional sway.
- Portable core plus DarkFantasy adapters. All local item/throw/twohand/ragdoll/equipment/stats/stealth/look integrations are required.
- Offline lab first; actual network integration later. Future important states/contacts agree, secondary sway may differ.
- Four players plus approximately fifty NPC; distance/visibility simplification allowed. Reference platform is current Windows PC.

Proposals subsequently approved by the user as the basis for detailed planning:
- New portable core with selective reuse of validated old low-level math.
- Automatic valid mode selection with explicit game requests; injury gait table is an initial prototype proposal.
- 60 FPS initial whole-game target; detailed budget and simultaneous ragdoll capacity established by early measurements.
- Three independent test skeletons; GloomSprout and zombie-rigged exist, third fixture is not selected.
- Roadmap stages 0–12; no implementation authorization yet.
- Detailed stage-1–3 task interfaces and file layout are now written for review, not implemented.

## Work Completed
- Saved all 20 questionnaire answers and updated machine-readable requirements and session glossary.
- Wrote docs/superpowers/specs/2026-11-05-uhpa-design.md, a human-readable draft with accepted requirements, proposed architecture, limits, data flow, AI workflow, limb states, physics ownership, item handshake, camera, performance and acceptance criteria.
- Wrote docs/game-design/uhpa/development-roadmap.md, with early calibration and damage/recovery feasibility before broad integration, ongoing profiling, offline acceptance and separate network rollout.
- Updated docs/game-design/README.md, GDD.md and decisions.md to link canonical documents and distinguish accepted requirements from unapproved architecture.
- Read project game-design-theory, brainstorming and session-handoff versions from origin/procedural-locomotion because those skill files are absent from this branch/local installed paths. Used repository documentation conventions and write-page writing guidance; no cloud Page was created.
- A research subagent supplied primary-source references. A separate specification reviewer returned Approved with no serious contradictions or planning-blocking omissions. This is agent review, not user approval.

- Prepared docs/superpowers/plans/2026-11-05-uhpa-stages-1-3.md and separate stage-1-lab, stage-2-calibration and stage-3-damage-prototype plans. They contain 15 tasks, planned files/interfaces, test assertions, dependencies and acceptance gates.
- Located no installed writing-plans skill; read the official upstream obra/superpowers skill and used its planning guidance. Self-review was performed without spawning a reviewer. Fixed initial Runtime assembly presence, package/Playground dependency boundary, nonblocking probe behavior and runtime quality-limits ownership.
- Verified all local document links/anchors, JSON and 15 task headings. No game code or scene changes were made for detailed planning.

## Critical Files
| File | Purpose |
| --- | --- |
| docs/superpowers/specs/2026-11-05-uhpa-design.md | User-approved specification |
| docs/superpowers/plans/2026-11-05-uhpa-stages-1-3.md | Detailed plan index, 15 tasks and stage-plan links |
| docs/game-design/uhpa/development-roadmap.md | Proposed stages and exit criteria |
| docs/game-design/uhpa/questionnaire-answers.json | All 20 user answers |
| docs/game-design/uhpa-requirements.json | Accepted requirements and explicit pending proposals |
| docs/session-glossary.json | UHPA definition |
| Assets/Game/Scenes/Tests/UniversalProcedureAnimationTest.unity | Existing base platform; UHPA is not implemented there |
| Assets/Game/Editor/UniversalProcedureAnimationTestSetup.cs | Earlier scene preparation tool, not UHPA runtime |
| Assets/Game/Scripts/Locomotion/ProceduralRig.cs | Existing hybrid system; not the new universal module |

## Validation Performed
Read both draft documents, checked their relationship to the questionnaire, and obtained independent specification review: Approved. System inspection reported Ryzen 5 7500F, RTX 5070 and 31.6 GiB physical RAM, rounded to 32 GB in prose. No UHPA performance result exists. Runtime tests were not run for this documentation task. The earlier scene preparation had five passing camera/crawl tests; do not reuse that as UHPA validation.

## Workspace Differences
The workspace already contains earlier onboarding files, new test-scene scaffolding, resource-name fixes, and modified game scenes, material and package settings. Some game scene changes appeared during the user's own editor work; authorship is not established. Preserve all of them. This planning task changed documentation and added planning support scripts only, not Assets, Packages or ProjectSettings. No commits or pushes were made.

## Immediate Next Steps
1. Deliver the detailed plan index and obtain review/execution method; the approved planning request did not start implementation.
2. After explicit execution authorization, start task 1.1, preserve pre-existing changes, and determine the third independent rig during 1.2. No new runtime files exist yet.
3. Follow the detailed task dependencies and per-task checks; close no universal-calibration or injury gate on two rigs or a partial fall-only demonstration. Preserve questionnaire answers and approved spec.

## Open Questions
- User review of detailed tasks and choice to begin execution. Architecture, initial mode policy, FPS target and high-level stages are already approved.
- Third independent humanoid fixture and its permitted use.
- Results of the early partial-body physical recovery prototype, especially one arm with no legs or one leg with no arms.
- Numeric acceptance tolerances and simultaneous physics-fall budget after initial profiling.

## Deferred Items
Actual two-client networking follows offline delivery. Additional/unusual limbs, quadrupeds, flight, swimming/climbing, normal jumps and expressive air movement are later extensions. All-four-limb loss is outside game scope. Source model repair is excluded from AI authoring authority.

## Environment State
Unity 6000.5.10f1 was installed earlier at D:/Apps/Unity/6000.5.10f1/Editor/Unity.exe. The local MCP endpoint previously worked at http://127.0.0.1:8080/mcp; no live connection assertion was made during this document task. Helper client D:/Users/McLay/unity_mcp_client.py was used earlier. No UI automation was performed in this task. Planning support scripts copied from the project's remote skill version live under output/uhpa-planning-tools/session-handoff. Recheck live editor state before later changes.

## Assumptions Made
The draft proposes Unity 6000.5.10f1 as the first verified runtime, not cross-version compatibility. A supported humanoid needs a deformable skeleton and weights. Generic rig mapping should work through explicit anatomy profiles; no automatic support for every arbitrary hierarchy is promised. The approved motion table remains a prototype hypothesis for difficult injury combinations; performance targets are not measured results. Technical details of the new detailed plan are ready for review.
