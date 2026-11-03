# Handoff: fixed equipment and item mechanics lab

## Current State Summary
Implemented approved fixed typed equipment, six class modifiers and reusable ItemMechanicsLab. User explicitly deferred free placement and same-type item stitching; their ideas are documented, not implemented. Code authored in Herdr branch codex/item-mechanics-lab and selectively integrated into the open main project for Unity validation. Lab scene is open outside Play Mode.

## Important Context
User wants item interactions instead of manual stat progression. Six stats stored directly as modifiers. Class values are provisional. Gloves/boots remain individually sided pieces, matching existing wardrobe. No production lobby/network assignment, inventory, persistence, crafting or physical throw retuning in this slice. Current HeroStats remains untouched; new PlayerCharacteristics is used by lab players.

## Decisions Made
Fixed slot/type compatibility: head/headwear, torso/garment, left/right hands/gloves, left/right feet/footwear, waist/belt. body/chest aliases share torso occupancy; authored SlotId still selects visual socket. Existing definitions infer missing type only for known slots. One item per slot; transactional visual replacement precedes stat recalculation. Effects are shared stateless definitions; player class and equipped items are local state. Additive and context-specific bonuses; advantage/disadvantage cancellation implemented as provisional prototype rules. No automatic truth outcomes for natural 1/20 yet.

## Work Completed
Read game-design-theory, brainstorming, writing-plans, unity-scripting, unity-editor-ops, setup and session-handoff skills. Spec review agent approved specification. Added ClassDefinition, characteristic values, EquipmentEffect, DiceCheck, PlayerCharacteristics and lab UI. Extended existing WardrobeItem/CharacterWardrobe. Added scene/data builder, 4 class assets, 8 item assets/prefabs, 3 effects, two mannequins and 7 sockets per player. Updated one legacy test fixture from arbitrary foot slot to left-foot. Preserved unrelated changes.

## Critical Files
- docs/game-design/item-mechanics-lab.md — usage, rules and limits.
- docs/game-design/equipment-experiments-deferred.md — user ideas deferred.
- docs/superpowers/specs/2026-11-04-item-mechanics-lab.md — reviewed scope.
- Assets/Game/Scripts/Equipment/PlayerCharacteristics.cs — recomputed per-player stats/checks.
- Assets/Game/Scripts/Equipment/EquipmentRules.cs — fixed types/slots.
- Assets/Game/Scripts/Wardrobe/CharacterWardrobe.cs — sole equipment authority.
- Assets/Game/Scripts/Wardrobe/WardrobeItem.cs — visual definition plus stat/effect data.
- Assets/Game/Editor/ItemMechanicsLabSetup.cs — idempotent asset/scene builder.
- Assets/Game/Scenes/Tests/ItemMechanicsLab.unity — reusable scene.
- Assets/Game/Editor/Tests/EquipmentMechanicsTests.cs — rules and lifecycle coverage.

## Validation Performed
Unity 6000.5.10f1 compilation succeeded. Focused EquipmentMechanicsTests + WardrobeTests: 32/32 Passed, job f0e7a791c8524111bec68c88b5895047. Expanded 37-test run had one failure in SkinnedWardrobeTests.ActualShirtFollowsWalkingAndPhysicalRagdoll from GlideBlackBox movement diagnostic; analogous error existed in baseline console before edits. Do not claim entire project passes. Play Mode confirmed 2 players isolated, advantage total 24, cancellation total 12, removal of hat stats. Screenshot inspected; fixed stale GUI pixels with full-screen backdrop camera and scaled lab UI. Builder rerun preserves all 47 data/scene files byte-for-byte. Metal reports memoryless depth load/store on exiting Play; no new C# errors or mechanic exceptions found. No multiplayer validation performed.

## Immediate Next Steps
1. User opens already selected ItemMechanicsLab and presses Play to experiment with classes and equipment.
2. Tune ClassDefinition and WardrobeItem assets, adding desired examples to the lab's Items array.
3. Agree further item mechanics and how Strength modifier maps to physical behavior before production player integration.
4. Keep free placement and stitching deferred until explicitly resumed.

## Blockers and Open Questions
No blocker to testing the lab. Production stat consumers, networking, inventory instance state, charges/rerolls, paired equipment and knowledge outcomes remain future work. Broad existing movement/cloth test is not green because of GlideBlackBox. Types and slots are deliberately fixed now, so future shoulder/neck slots require an explicit extension.

## Workspace Differences
Main checkout had unrelated modified scenes, HeldItem, packages, ProjectVersion, gait code and design docs, plus many untracked assets/output. Only task-owned source files were integrated after comparing existing files against branch HEAD; no unrelated code overwritten. GDD/decisions/index were appended in both checkouts, preserving main-only document content. Unity-generated scene/data/metas copied back into Herdr worktree. Current main scene was clean before tests. Do not bulk-stage main checkout.

## Related Resources
Main project /Users/1nternetdirector/Unity/DarkFantasy. Worktree /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-item-mechanics-lab. Screenshot output/item-mechanics-lab/play-final.png exists in main project. Built-in UnityMCP endpoint showed no instances; live local MCP at localhost port 8080 worked, discovered through existing helper. Temporary helper /tmp/item-lab-mcp.py uses an initialized session; rediscover if expired, never store credentials in handoffs.

## Follow-up: real models and architecture assessment

User asks whether the implementation is production-ready/optimized and requires real models. Answer: reusable tested prototype, not production-ready; visual wardrobe owns equipment, no server/inventory persistence, repeated list/sort/wrapper/HashSet allocations remain unprofiled. No blanket architecture/performance guarantee. Replaced greybox bodies with actual GloomSprout prefab; copied existing fitted appearances from MageHat, StrongmanBootLeft, StrongmanBoot and RogueBelt. Six selectable property variants use these four model sources; advantage now on new ScribeBelt, unsupported glove/coat examples excluded from UI but old data retained unused. No source model/material modified, no paid generation.

New editor helper Assets/Game/Editor/ItemMechanicsLabVisuals.cs upgrades the existing lab or supplies fresh builds; preserves class/stat settings and uses bone sockets matching fitting tools. Camera now views the actual front of the models. Verified 20/20 EquipmentMechanicsTests (job fc16195030814e1ab518f567802de66d), 12 successful runtime equip operations, real skeleton has 52 bones, screenshot output/item-mechanics-lab/real-models.png inspected. Scene remains open outside Play. Head/body/hand primitive children removed from scene. Generated asset and scene changes mirrored back to Herdr branch.
