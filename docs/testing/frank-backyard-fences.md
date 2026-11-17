# Backyard path fences — 2026-11-17

Completed in PR #72. Seven editable instances of the existing FarmFenceRoute prefab add 58 spans and 65 posts along the saved backyard paths. Shared source: `Assets/Game/Art/FarmFences/FarmFenceRoute.prefab` and its eight-section bank. Only FranksConveyor scene placement changed; shared code, materials and prefab sources are unchanged.

Hierarchy: `Farm fences | authored routes/Backyard path completion`.

- Three split outer descent sections, plus the opposite lift approach edge.
- Upper shed bend, lower shed approach edge, and toilet approach edge.
- Height 1.1m, explicit ground snapping, distinct seeds, junction openings retained.
- Edit child points and height, then Rebuild fence. Points were sampled from current paths once; later path edits do not automatically move fences.

## Validation

Six existing FenceRouteIntegrationTests/FenceSequenceTests passed. Reopened saved scene: seven prefab routes, 58 spans, 65 grounded posts, no repeated neighbours and rail joins below 2mm. 3,945 capsule positions across all six backyard paths have no new-fence collision.

Solo Play Mode used the actual player CharacterController in scripted 0.06m steps along the main descent and both shed routes (1,787 / 707 / 464 steps), checking obstruction and terrain contact. This is controlled collision traversal, not a full manual playthrough. Sheep leading and multiplayer were not tested.

Read-only per-fileID comparison: every pre-existing scene object preserved byte-for-byte except the fence parent's added child reference; zero existing objects deleted, 471 new serialization blocks. Manual paths, terrain, props and existing fences are untouched. Other local main work was not modified.

## Evidence

Images in `frank-backyard-fences/`. Each before/after uses the same camera. Play images use the actual player world target and PixelPresent material without HUD; ambient particles/hand bob can differ with time. Other pairs are native Unity geometry inspection views without the gameplay postprocessing. Before hides only the new task-owned fence group temporarily; saved scene contains all seven routes enabled.

During verification an overlong shed-side fence was shortened to clear the canopy. A temporary screenshot-helper null reference while re-enabling an inactive group was fixed; the final pair and traversal completed successfully. The helper is not shipped.

## Design scope

Fences clarify the existing routes without changing their layout. This follows the readability guidance in [level/pacing notes](../../notes/01_геймдизайн.md#уровни-пейсинг-читаемость); these notes inform placement, not new gameplay rules.
