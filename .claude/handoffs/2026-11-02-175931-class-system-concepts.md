# Handoff: class system design and four visual concepts

## Current State Summary

User requests beginning OOP player classes, class assignment, and zombie costume renders for Tripo. Prepared a reviewed proposal and four image_gen concepts, awaiting user review before implementation under brainstorming skill. No runtime code changed, no tests run, no branch created or commits made.

## Important Context

Maximum four players. No character levels. User wants linear story, repeatable failed missions with varying orders/loot and class-specific alternative solutions. Avoid permanent delegated chores. Kostoprav replaces Alchemist player class, without changing the alchemist NPC. Accepted rolling detached head / walking item-handling body with control switching. Headless perception is immediate B&W boundaries regardless of light, deliberately difficult to navigate; do not soften into usable night vision. Other ability details and class selection policies remain proposals.

## Decisions Made

Accepted design is in docs/game-design/GDD.md and docs/game-design/decisions.md. Proposed foundation in docs/game-design/class-system-proposal.md uses composition: definitions, catalog, network class component, ability lifecycle and modular visual component. Proposes pre-session choice, duplicates allowed, host validation, ready reset on change, class lock and blocking joins after start. These selection policies await approval.

## Work Completed

Read relevant game-design-theory, brainstorming, imagegen and session-handoff skills. Read previous throw handoff and current design docs. Inspected NetPlayer, LobbyState, LobbyProtocol, HeroStats, HeadSelfHide and model setup. Read-only code inspection found StartGame does not enforce readiness; Relay defaults to four, direct admission must also be checked. Current PlayerRole Survivor/Monster must stay separate from class identity.

Generated costume concepts from a software-rendered base GLB reference, preserving large head and thin limbs. Saved four separate full-body PNGs under output/class-concepts/ plus prompts.json. Built-in image_gen used. Blender MCP unavailable; no Blender edits or Tripo generation. Original game mesh unchanged.

## Critical Files

- docs/game-design/class-system-proposal.md — reviewed draft, pending user approval.
- docs/game-design/GDD.md — accepted decisions, including Kostoprav perception.
- docs/game-design/README.md — updated index.
- output/class-concepts/strongman-v1.png
- output/class-concepts/mage-v1.png
- output/class-concepts/rogue-v1.png
- output/class-concepts/kostoprav-v1.png
- output/class-concepts/base-zombie-reference.png
- output/class-concepts/prompts.json
- Assets/Game/Scripts/Net/NetPlayer.cs
- Assets/Game/Scripts/Net/LobbyState.cs
- Assets/Game/Scripts/Net/LobbyProtocol.cs
- Assets/Game/Scripts/Characters/HeroStats.cs
- Assets/Game/Scripts/Locomotion/HeadSelfHide.cs
- Assets/Game/Art/Models/zombie-rigged.fbx

## Validation Performed

Concept images visually inspected for full-body framing, neutral background and differentiated costume overlays. Separate spec-review agent approved draft and requested three acceptance checks, now added: unready/unselected start denial, join rejection on both connection paths during mission, simultaneous selection/start consistency. No Unity compilation, multiplayer tests or Tripo imports performed. References alone do not guarantee modular mesh generation or rig compatibility.

## Immediate Next Steps

1. Present four linked PNGs and proposed first implementation slice to user; obtain design approval required by brainstorming before runtime code.
2. On approval read writing-plans and create implementation plan. Use Herdr for branch/worktree creation and do all branch work there.
3. Implement class foundation and lobby assignment first; abilities remain separate follow-up slices. Test host/client lifecycle and scene changes.
4. Refine approved costume images if needed; generated models require rig/accessory fitting before integration.

## Blockers and Open Questions

No technical blocker to foundation design. Pending approval of selection scenario and costume direction. Clarify later ability availability versus equipment, loss/reassembly of head, input mapping, retries/persistence and reconnect policy. Do not present proposed selection rules as accepted.

## Workspace Differences

Current primary checkout branch procedural-locomotion. Pre-existing modifications: PortalFloor.unity, Packages manifest and lock, ProjectVersion, GDD and decisions; untracked .codex, AGENTS.md, ProjectAuditor settings, location proposal and output. Preserve all. This session appended accepted design notes, added class proposal/index entry, generated output/class-concepts, and this handoff. No CodeGraph directory present. RTK.md referenced in instructions is absent in repository root.

## Related Resources

Previous handoff .claude/handoffs/2026-11-01-194139-throw-trajectory-complete.md contains throw context, reviewed as slightly stale. No throw implementation work requested this turn. No credentials stored.

## Correction after user review

User correctly flagged missing eyes on all v1 concepts. Local reference render omitted the eyes and this propagated into generated images; earlier visual verification was insufficient. Corrected all four with built-in image_gen, inspected visible eyes and saved sibling *-v2.png files in output/class-concepts/. Use v2 for Tripo; v1 is superseded. No approval of architecture or costume direction has been received yet.

## User rejected invented eyes; use canonical model reference

Latest user explicitly requires current in-game zombie. v1 and v2 are rejected, not usable references. Verified NetPlayer references zombie-rigged.fbx and Zombie.mat uses zombie-psx-albedo.png. Correctly UV-rasterized original zombie-psx.glb with that texture into output/class-concepts/current-zombie/front.png, three-quarter.png, back.png. Actual face has one large oval eye and one smaller round eye, not sleepy symmetrical eyes. Unity MCP has no editor instance; these are external asset renders, not Unity screenshots. New costume edits use front.png directly and preserve original face/textures. Output names are current-zombie/*-v3.png. A Herdr worktree codex/class-system was created at /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-class-system for subsequent implementation but no branch files have been edited. No runtime code or models changed.

## Latest visual iteration: v4

User says v3 is better, asks for modest differences beyond clothes plus individual pairs of boots on both feet. Four v4 edits generated with built-in image_gen from v3 and visually inspected: Strongman broader and square-jawed with heavy boots, Mage narrower tired face with curved-toe boots, Rogue lean with mischievous expression and lace-up boots, Kostoprav rounder with forehead stitching and patchwork boots. All have two shod feet. Saved output/class-concepts/current-zombie/{strongman,mage,rogue,kostoprav}-v4.png plus exact prompts-v4.json. These remain concept proposals pending review, no mesh or gameplay changes.
