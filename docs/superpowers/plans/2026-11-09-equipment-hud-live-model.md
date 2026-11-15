# Equipment HUD 2+4+1 Implementation Plan

> For agentic workers: execute with subagent-driven-development for independent source areas; primary agent integrates and reviews. No commits, no new worktree, preserve unrelated workspace changes.

**Goal:** Implement the approved equipment HUD with seven cells and a live render of the existing bare NetPlayer/GloomSprout. No sample clothing, stone, amulet or generated mockup in game.

**Architecture:** uGUI view consumes a presentation projection of authoritative equipment and the local ItemHands source. Retain stable legacy enum IDs; append future bracers/pants/amulet fields with explicit snapshot-version support. The live camera renders the actual local actor and scene through a point-filtered RenderTexture and restores owned visibility state on close. Future item art is independent optional metadata (sprite/model), never fabricated gameplay data.

**Tech Stack:** Unity 6000.5.10f1, uGUI, URP, NGO, C#, NUnit.

## Source boundaries and tasks

- [x] Schema: extend EquipmentRules/EquipmentSnapshot with Bracers, Pants, Amulet at appended IDs; v1/v2 read defaults zero, v3 serializes new fields. Add native tests for round-trip and server validation. Do not delete legacy slots or create item assets.
- [x] Live view: review EquipmentWorldView/EquipmentCameraMath, HeadSelfHide/FogController leases; fix lifecycle, frame fit and failure cleanup; native capture test must enter PlayMode. Use actual existing player; no character clone or art backdrop.
- [x] Hand foundation: add safe two-position local hand loadout over ItemHands; preserve throw/drop behavior, reserve must not remain visually active, cleanup cannot lose a stored world item. No starting items. Add focused native tests.
- [x] View: replace 11-cell view with hand primary/reserve, Head/Torso/Bracers/Pants and Amulet; selection independent of mutation. Empty labels, genuine stats and descriptions; hide actions with no owned content. Add optional future sprite/model render metadata without changing catalog gameplay hash.
- [x] Integration: PlayerEquipmentPanel reads new view projection, watches live held-item changes, opens real camera on hub focus. Preserve existing class-before-hub flow and resolve previously noted host edge. No class picker in inventory.
- [x] Verification: compile runtime then editor using existing Unity Roslyn response copies with explicitly appended files; pure tests through .NET/NUnit harness. Attempt native Unity EditMode/PlayMode with the matching editor, save output/logs. Inspect a real capture if available; never replace it with the concept.
- [x] Review spec then correctness/performance, update canonical docs and handoff with exact checks and remaining limits.

## Required checks

`EquipmentWindowViewTests`: exactly seven cells; empty slots are selectable, mutation disabled; real texture callbacks survive focus changes.
`EquipmentSnapshot` tests: old enum IDs unchanged; v1/v2 clear only unsupported appended fields; new fields participate in equality/validation and round-trip.
`EquipmentWorldViewTests`: source eye remains ownership-valid; head and mask restored; fog observes player position; on close no owned camera/RT remains; actual game actor bounds fit and no actor cloning.
`HandLoadout` tests: swapping inactive/active preserves objects and restores visibility; drop/throw clears correct position; disable/despawn cleanup cannot leave reserved object invisible.

No hardcoded test inventory, no asset YAML edits, no merge/push, no generated character imagery in runtime.

## Execution result — updated 2026-11-10
All source tasks and native validation completed. Unity Personal activated through installed Hub; Unity 6000.5.10f1 import/compile and GPU Play Mode work. Final native equipment/window/schema/hand/camera suites: 114/114 PASS, 0 failed; previously 29/29 pure NUnit checks passed. Fixed the confirmed reserve-parent deactivation bug by storing inactive objects under a separate temporary scene root. Fixed PT Serif stat-row clipping found in the real screenshot; regression checks all six labels/values produce glyph geometry.

Real Lobby → loopback host with pre-entry class → PortalFloor → equipment capture saved in output/ui-windows/live-validation/equipment-live-game.png, with equipment-live-state.json and native-tests.xml alongside. NetPlayer(Clone)/GloomSprout is rendered in the actual hub; seven visible cells; owned clothing/amulet count0. Existing prefab torch appears in the hand. No sample gear, scene/prefab YAML edits, commit or push. AI/Vivox editor service errors remain separate from passing HUD tests. Exact evidence and repeat route: docs/ui/window-system.md.