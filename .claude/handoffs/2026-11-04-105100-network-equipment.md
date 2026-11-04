# Handoff: Network equipment and cached characteristics

## Current State Summary
Requested foundation implemented and integrated into the live project. State/visual separation, cached stats, authoritative NGO equipment, session restoration, real NetPlayer and real art validated. NetworkEquipmentLab is open outside Play. Implementation lives uncommitted in Herdr branch codex/network-equipment, with selected files copied into main for live Unity validation. Main now reports procedural-locomotion because other work continued; do not change its branch or blanket stage its files.

## Work Completed
- Pure EquipmentDefinition/EquipmentState, stable catalog IDs and content fingerprint; separate EquipmentVisuals adapter.
- PlayerCharacteristics reads cached gameplay state; warmed 10,000 Get/Check iterations allocate zero managed bytes.
- NetworkEquipment owner intents/server snapshot, possession validation, rate limits, catalog handshake, pickup and check targets, owner-only full roll and public natural roll events.
- EquipmentSessionStore restores respawn/scene state within session; disconnect cleanup. Versioned JSON codec without invented account/disk persistence.
- NetPlayer configured by NetworkEquipmentSetup; Tab panel, F interaction, strength-to-throw adapter and class departure gate. Real Gloom Sprout, hat, boots, belt retained.
- Concurrent accessory task's 11 slots/v2 snapshot reconciled. Fixed remaining seven-slot visual loop and upgrade restored snapshots to current version.

## Decisions Made
Six direct modifiers without manual progression, fixed typed slots, no stitching/free placement. Strength mapping +10% per point bounded 0.1–3 remains provisional. Existing effect combination rules preserved. Host owns equipment/check outcomes; physical thrown props remain local. Current compact ownership supports 64 unique definitions and one possession per definition; no instance inventory implied.

## Important Context
Worktree: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-network-equipment. Main contains extensive unrelated dirty changes and newer concurrent commits. Preserve them. Worktree snapshot of shared NetPlayer/build settings/default prefab list includes inherited live changes; review these before any commit/merge. No task commit was created. Latest source sync and assets are in both locations. Do not rerun initial installer after authoring a larger catalog: it currently replaces lists with six migration examples.

## Critical Files
- Assets/Game/Scripts/Equipment/EquipmentState.cs — arrays and cached rules.
- Assets/Game/Scripts/Equipment/NetworkEquipment.cs — authority, RPCs and checks.
- Assets/Game/Scripts/Equipment/EquipmentVisuals.cs — visual projection only.
- Assets/Game/Editor/NetworkEquipmentSetup.cs — migration and player integration.
- Assets/Game/Editor/Tests/EquipmentMechanicsTests.cs — 25 core cases.
- Assets/Game/Editor/Tests/NetworkEquipmentTests.cs — host plus two clients.
- docs/game-design/network-equipment.md — current system/authoring/limits.
- docs/validation/2026-11-04-network-equipment.md — exact validation evidence.

## Validation
Combined scoped run 9628135285054e399b4120828634d8fa had 81/82 pass; only new extended-slot test setup failed because it read catalog hash before initialization. Corrected setup, final core rerun e19ae4d662b948a3b944f377e08c45e0 passed 25/25. Other 57 cases including actual UnityTransport host+2clients passed combined run. Not claiming a single 82/82 run. Network tests cover owner rejection, unowned items, late join, private roll, pickup once, reach, respawn and disconnect cleanup. Actual NetPlayer host smoke: class/grant/equip true, strength1.3, real hat instance, view error null. Console had zero errors. Screenshot inspected; external camera temporarily lifted first-person head hiding, then restored. No edits persisted from capture.

## Pending Work
Requested implementation complete within documented scope. Broader release hardening is separate: cross-machine builds, adverse-network tests, persistent account saves, physical prop authority, larger inventory schema, production UI polish and playtest tuning. No blocker for current foundation.

## Immediate Next Steps
1. Read canonical network-equipment document and validation report before extending items.
2. Preserve new accessory slots and existing stable IDs; add gameplay definition and separate appearance mapping for each authored model.
3. Before release, run separate-build multiplayer and tune strength/effects with playtests; review inherited shared asset diffs before committing.

## Potential Gotchas
Main and worktree are distinct; Unity runs main. A concurrent task changed slots while tests ran. Scope refresh all to import new scripts; script-only refresh missed files. Primary deferred Unity MCP has no instance, but existing HTTP MCP at localhost8080/mcp works. Session can expire and requires initialize. Test status sometimes contains result null; inspect generated TestResults.xml. Do not interrupt someone else's tests. UI/spawning still allocate; zero-allocation claim is only warm Get/Check. Head scale zero on local owner is intentional first-person hiding, not missing hat.

## Related Resources
Continues equipment work from .claude/handoffs/2026-11-04-015701-fixed-equipment-lab.md. Accessory expansion is documented in .claude/handoffs/2026-11-04-023536-class-accessory-slots.md. Plan/spec under docs/superpowers use 2026-11-04-network-equipment filename. Evidence under output/network-equipment.
