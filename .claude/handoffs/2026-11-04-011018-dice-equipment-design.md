# Handoff: Dice and equipment design discussion

## Current State Summary
User requests recovering dice design, removing old stat progression, discussing class/equipment characteristics and implementing a base item with composable rules in a new reusable experimental scene. Research complete; implementation has not started. Present a concrete proposed model and resolve the characteristic roster before implementation.

## Important Context
Apply game-design-theory and brainstorming. Both read this chat. Brainstorming explicitly requires presenting design and obtaining approval before code. Current request asks to discuss again; it does not approve a concrete replacement design. No CodeGraph directory. RTK.md absent. Main checkout branch procedural-locomotion has extensive unrelated changes; preserve them. Herdr mandatory for any branch work.

## Decisions Made
User rejects old stat allocation/progression as tedious; wants loot and item interactions instead. Class and equipped items should affect characteristics; loot may modify dice. New scene will remain an item/mechanics workshop. Exact stat roster, stacking, natural rolls, slot limits, class numbers and persistence are unresolved. Do not assume ability unlocks or all XP rewards cancelled merely because stat progression is removed.

## Work Completed
Recovered original dice rules from design/14-stats-and-rolls.md, item understanding from design/16-items-and-understanding.md, core motivation from design/20-core-mechanic.md and task design/tasks/C4-d20-checks.md. Read class handoff, checked staleness, verified current code. Updated accepted GDD and decisions with explicit user direction; annotated superseded stat-growth sections in original documents. No code, scenes, branches or commits created.

## Critical Files
- design/14-stats-and-rolls.md — six original stats, d20, natural 1/20, obsolete progression.
- design/16-items-and-understanding.md — personal knowledge, wrong use, learning by demonstration.
- design/20-core-mechanic.md — unreliable knowledge, superseded XP-to-stat reward.
- docs/game-design/GDD.md — accepted newer class and progression direction.
- docs/game-design/decisions.md — dated decision recorded.
- docs/game-design/class-system-proposal.md — composition proposal, not implemented.
- Assets/Game/Scripts/Characters/HeroStats.cs — only strength multiplier.
- Assets/Game/Scripts/Items/HeldItem.cs — physical grip/holding, no item-effect foundation.
- Assets/Game/Scripts/Items/ItemHands.cs — consumes strength multiplier for launch speed.

## Validation Performed
Read docs and searched runtime C# for dice/class/stat implementations. No full dice or class-characteristic implementation found. No compilation, Unity playtests or automated tests run because no runtime changes. Prior handoff checker reports FRESH but verify actual workspace rather than relying on its zero-change report.

## Immediate Next Steps
1. Discuss the proposed base + class + equipment model and whether six original stats remain.
2. Agree dice resolution, natural versus modified results, stacking and equipment activation.
3. Prepare reviewable implementation specification, following brainstorming approval and review workflow.
4. Create/reopen Herdr worktree and implement stats, item definitions/instances/effects, dice and reusable experiment scene after design approval.

## Blockers and Open Questions
No technical blocker found. Design needs user input: keep six stats or simplify; current proposal should distinguish fixed class identity from equipment combinations. Old documents show roll and threshold publicly, which may let players infer truth despite private information: explicitly discuss before codifying. Exact class abilities and numbers remain proposals.

## Workspace Differences
Pre-existing tracked edits include PortalFloor, SkinnedWardrobeDemo, HeldItem, package files, ProBuilder settings, ProjectVersion and design docs. Many untracked assets/output/handoffs exist. This turn only appended GDD/decisions, annotated design/14 and design/20, and created this handoff. Preserve all other work.

## Related Resources
Class context: .claude/handoffs/2026-11-02-175931-class-system-concepts.md (fully read); prior throw context is referenced there, not needed to alter throw behavior this turn. Existing codex/class-system worktree mentioned by old handoff must be verified before reuse.
