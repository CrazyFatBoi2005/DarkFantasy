# Handoff: shared-skeleton shirt wardrobe

## Current State Summary

User explicitly requested weighted clothing support and a simple test shirt verified during movement and falling, using subagents. Runtime worker extended wardrobe; shirt worker built real garment/demo; independent review checked bindposes, rollback and source transforms. Root added differential geometry and real ragdoll tests. Work ready in Herdr branch codex/skinned-wardrobe for primary integration.

## Important Context

Continues rigid wardrobe delivery 2026-11-03-021554-character-wardrobe.md. Final bare base is still pending. Existing dressed Meshy source is only a test stand; do not interpret the shirt shell as final costume art or auto-fitting. Rigid items remain default mode0. No class mechanics, network equipment protocol or cloth physics added.

## Work Completed

WardrobeAttachmentMode.Skinned; explicit SkinnedWardrobeBinding per renderer with bone names/root name; accessory marker excludes worn items from skeleton search. Skinned items occupy a slot without a physical socket. Equip/rebind validate before replacing old outfit. Source mesh/bindposes and target skeleton are not modified. Generated persistent shirt mesh/prefab/item/material, separate interactive SkinnedWardrobeDemo scene and controls. Shirt source renderer transform matches body; palette compacted to seven actually weighted bones, excluding unused head/legs. Turn input corrected to normalized .25 for a readable walking circle.

## Decisions Made

Preserve authored bindposes and mesh-space fitting rather than recomputing from a posed target. Map exact bone names, preferring base renderer bone references over incidental same-name mesh nodes; reject ambiguous required bones. Do not claim matching names can auto-fit different anatomy. Shirt uses body upper-surface triangles, blended weights and 25mm offset as a minimal deformation proof. No second skeleton or garment rigidbody.

## Critical Files

- Assets/Game/Scripts/Wardrobe/SkinnedWardrobeBinding.cs — validation and shared bone mapping.
- Assets/Game/Scripts/Wardrobe/CharacterWardrobe.cs — transactional rigid/skinned equip/rebind.
- Assets/Game/Editor/SkinnedWardrobeDemoSetup.cs — shirt asset and demo generator.
- Assets/Game/Editor/Tests/SkinnedWardrobeTests.cs — scaled coordinate, failed mapping/rebind and physical tests.
- Assets/Game/Art/WardrobeDemo/Shirt/ — persistent generated clothing.
- Assets/Game/Scenes/SkinnedWardrobeDemo.unity — isolated interactive demo.
- docs/characters/wardrobe.md — setup and limitations.
- output/skinned-wardrobe/ — XML, physical/asset reports, walking/falling images.

## Validation Performed

Unity 6000.5.10f1: 17/17 tests pass (12 rigid regressions plus 5 skinned tests). Player autopilot walked 3.019987m on flat test floor, then ZombieRagdoll.KnockDown physically fell and recovered. Actual baked shirt world vertices were compared against an independent skinning calculation using body bones/bindposes; max error 0.000097704m. Nonzero cloth vertex motion, finite bounds, shared bone identity verified. Walking/falling images visually inspected; owner head is intentionally hidden in player captures. Shirt: 1751 vertices, 1859 triangles, seven weighted bones. No multiplayer or standalone player build. BakeMesh(true) is required for the imported renderer scale; false produced a test-harness double-scale discrepancy, not a production binder bug.

## Immediate Next Steps

1. Merge scoped change into primary and open SkinnedWardrobeDemo to use wear/remove, walk, elbow and fall controls.
2. When final base arrives, author compatible shirt fitting/weights and renderer transform against its actual rest skeleton.
3. Add body masking, final garment art, cloth simulation or networking only on explicit subsequent scope.

## Blockers And Open Questions

No blocker for this fitted garment proof. Built-in clothing on temporary Meshy base can peek through; body masking remains outside scope. The shirt is a rough upper-body shell, not a final clean sewn garment. No assertion that arbitrary future skeleton proportions will fit without authoring.

## Workspace Differences

Primary checkout has unrelated PortalFloor, HeldItem, package/settings and design work; preserve it. Herdr checkout uses an independent APFS-cloned Library. Incidental Unity project/package upgrades are excluded. Original gameplay scenes and NetPlayer prefab were not changed by this feature. Concurrent latest menu/movement commits must be preserved when rebasing/merging.
