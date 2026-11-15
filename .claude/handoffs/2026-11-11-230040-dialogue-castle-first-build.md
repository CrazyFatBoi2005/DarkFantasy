# Handoff: [TASK_TITLE - replace this]

## Session Metadata
- Created: 2026-11-11 23:00:40
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/feature-dialogue-castle
- Branch: feature/dialogue-castle
- Session duration: [estimate how long you worked]

### Recent Commits (for context)
  - 9bee1339 docs: import game design notes and require referencing them
  - 54de8f4e Record integrated Unity validation and preserve visual reference
  - beedbc18 Integrate November 8 farm, interface, polymorph and cross-body work
  - 8a9f3d18 Preserve accepted gameplay, art direction and scene studio work from November 8
  - b22d20ab Add grip workshop and stabilize Watcher carry and stair locomotion

## Handoff Chain

- **Continues from**: [2026-11-09-001330-ui-complete-context.md](./2026-11-09-001330-ui-complete-context.md)
  - Previous title: Complete DarkFantasy UI context and final delivery task
- **Supersedes**: [list any older handoffs this replaces, or "None"]

> Review the previous handoff for full context before filling this one.

## Current State Summary

First build of two systems on branch feature/dialogue-castle (worktree from origin/main): Solo/Group dialogues with weighted wheel and the Charisma amulet, and the castle tutorial (currency, necromancer orb shop, sortie rollback). Code compiles in Unity 6000.5.10f1 batch mode; 1140 of 1142 EditMode tests pass (2 ArtifactInputTests fail on cursor capture in headless mode, not checked against base). The tutorial and the group dialogue are installed and saved into PortalFloor; GroupDialogueLab scene is built. Nothing was played: no Play Mode, no multiplayer run, no visual check. Nothing is committed.

## Codebase Understanding

## Architecture Overview

Each system is a pure, unit-tested core plus a thin server-authoritative Netcode shell. Dialogue: Assets/Game/Scripts/Dialogue/Group (DialogueDirector scene NetworkObject, DialogueSource per conversation). Castle: Assets/Game/Scripts/Castle (CastleSessionRuntime lives on the NetworkManager object and survives scene loads; CastleTutorialController lives in the hub). Shared contract: Equipment/CharismaRule.cs (item id 7, Neck slot, vote weight 2). Glue: Castle/CastleTutorialDialogue.cs completes the tutorial dialogue stage when the DialogueSource reports Completed.

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| docs/game-design/dialogue-castle-decisions.md | User decisions of 2026-11-11 | Binding answers to the specs' open questions |
| docs/game-design/group-dialogue-runtime.md | Dialogue implementation notes | API, lab, unverified parts |
| docs/game-design/castle-tutorial-runtime.md | Castle implementation notes | API, tunables, unverified parts |
| Assets/Game/Editor/Castle/CastleHubInstall.cs | One-shot hub install | Re-runs builder + wiring and saves PortalFloor |
| Assets/Game/Scripts/Net/PortalSessionFlow.cs | Departure hooks, ReturnToHub | Only shared session file changed (plus LobbyState.ReopenForRetry) |

### Key Patterns Discovered

No asmdefs: one assembly. Batch-mode verification: Unity -batchmode -runTests -testPlatform EditMode; a full run rewrites files under output/, Wayfinding fonts and ProjectSettings.asset — revert them afterwards. Library for a new worktree can be APFS-cloned from the main checkout (cp -cR).

## Work Completed

### Tasks Finished

- [x] Decisions recorded, specs copied into docs/game-design
- [x] Group/Solo dialogue core, network adapter, UI, lab scene, Charisma item
- [x] Castle wallet, rewards, shop, team checkpoint/rollback, voluntary return vote, tutorial triggers, orb
- [x] Tutorial + dialogue installed into PortalFloor (saved)
- [x] Compile and EditMode tests in batch mode

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| docs/game-design/README.md | Index entry for the new docs | Discoverability |
| Assets/Game/Scripts/Net/LobbyState.cs | Added ReopenForRetry() | Second departure after a rollback |
| Assets/Game/Data/Equipment/EquipmentCatalog.asset | Appended Charisma amulet (id 7) | Vote weight item |
| ProjectSettings/EditorBuildSettings.asset | Added GroupDialogueLab scene | Lab builder registers it |
| Assets/Game/Scripts/Net/PortalSessionFlow.cs | Castle departure hooks, ReturnToHub() | Checkpoint capture and rollback return |
| Assets/Game/Scripts/Dialogue/DialogueGraph.cs | Optional graph mode and choice effect | Group dialogues, backward compatible |
| Assets/Game/Scenes/Game/PortalFloor.unity | Castle tutorial, dialogue source and director added | User chose to embed in the hub |

## Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| Disconnect/death in Group | Immediate cancel for all | User choice |
| Speaker of winning line | Owner of winning sector | User choice |
| Sortie failure | Team down or unanimous voluntary return | User choice |
| First item | Bought with path currency | User choice |
| Hub | Tutorial embedded in PortalFloor | User chose the hub; PortalFloor is the runtime hub scene |

## Pending Work

## Immediate Next Steps

1. User manual check: open Assets/Game/Scenes/Tests/GroupDialogueLab.unity, press Play, Host, walk to the NPC and press F; then repeat with two or more clients to see voting, the wheel and Charisma weight.
   Then start a session through Lobby and walk the castle tutorial in PortalFloor: corridor steps, meeting-hall dialogue, orb purchase, gated exit, F9 rollback after departure.
2. Fix what the playtest finds (orb pull-in visuals, uGUI over ASCII renderer, corridor placement are the least certain)
3. Decide whether NetworkEquipmentSetup.Install should include the Charisma amulet (it rebuilds the catalog from six hard-coded items)

### Blockers/Open Questions

- [ ] No death system: team-down is a server call / F9 debug key
- [ ] Sortie success does not yet return to hub or commit loot (open spec question)
- [ ] Per-player answer conditions in Group dialogues not implemented

### Deferred Items

- Network race/late-join tests, checkpoint persistence across server restart, consumables rollback (no consumable system) — out of first build

## Context for Resuming Agent

## Important Context

Nothing has been run in Play Mode, so treat every runtime behaviour as unverified until the user plays it.

The work lives in the herdr worktree /Users/mike/.herdr/worktrees/Dark Fantasy/feature-dialogue-castle on branch feature/dialogue-castle and is uncommitted; do not commit or merge without the user's request.

User decisions are in docs/game-design/dialogue-castle-decisions.md; everything else in the two specs remains a proposal.

 All claims of working behaviour rest on EditMode core tests only. Catalog fingerprint changed (7th item), so old saved equipment snapshots are rejected. unityMCP was not connected in this session; Unity was driven through batch mode. The user's main checkout stays on procedural-locomotion; all work is in the herdr worktree.

## Assumptions Made

- Team roster = connected Netcode clients
- Prices/rewards (50 starter, 90 Charisma, 80 main path, 80 secret) and wheel timings are playtest hypotheses
- Tutorial dialogue text is placeholder, not approved

## Potential Gotchas

- Throw-hit tutorial step is client-reported (stones are local props)
- EditorBuildSettings now contains GroupDialogueLab
- F9/F10/F11 are debug keys for team-down and return vote

## Environment State

### Tools/Services Used

- Unity 6000.5.10f1 batch mode; herdr worktree feature-dialogue-castle

### Active Processes

- None

### Environment Variables

- None

## Related Resources

- docs/game-design/dialogue-system-spec.md
- docs/game-design/castle-tutorial-spec.md
- output/dialogue-castle/editmode-all.xml

---

**Security Reminder**: Before finalizing, run `validate_handoff.py` to check for accidental secret exposure.
