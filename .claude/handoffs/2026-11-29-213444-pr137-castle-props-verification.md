# Handoff: PR #137 Castle Hub prop replacement

## Session Metadata

- Created 2026-11-29, Asia/Almaty.
- Branch: `codex/castle-hub-props`, Herdr workspace wF1.
- Base: `codex/castle-portal-vfx` at 9a3b47ef3 (PR #124).
- Continues from [the original prop handoff](2026-11-29-184000-castle-hub-props.md); supersedes its pending-build and Windows editor status.

## Current State Summary

[PR #137](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/137) replaces five visual types in the existing Castle Hub: one necromancer door, two statues, one entrance gate pair, ten columns and one carpet. The models and prefab links now exist in Unity. The change is for team review; no merge or artistic approval is implied.

## Important Context

Keep the previously selected hooded guardian pose and centered sword, the forged-iron door without paper in its mail slot, the single carpet and existing sparse lighting. The mailbox and gates are not made interactive. Do not replace the scene or assets of any separately edited lantern stockpile. That work was not present in the PR's remote parent when verified.

## Work Completed

- Generated and saved five native, reusable mesh prefabs, each under 1,000 triangles, with 64×64 point-filtered textures. Updated the gate OBJ exported from the same source.
- Applied the changes to the existing environment prefab, rather than delivering the full scratch rebuild. Of 313 original serialized records, 287 retained their IDs; only the two parent Transform child lists changed among retained records. The scene, lantern mesh, lighting and player/renderer assets remain the originals.
- Reused the original door and gate collision footprints and carpet dust surface. Columns and guardians remain decorative without added solid colliders.
- Produced matched Unity Readable 224-row before/after views for all five changes. Images show the actual scene; studio views are for model inspection only.

## Decisions Made

The full rebuild was used only to derive prop placements and affected architecture batches. Its first test exposed unrelated regenerated lantern vertex bytes; the saved result restores the original asset byte-for-byte and applies only the five visual replacements. The gate backing follows the curved leaves so the plank joints do not show through, without changing its collider.

## Critical Files

- `Assets/Game/Art/CastleHub/CastleHubEnvironment.prefab` — shared saved environment.
- `Assets/Game/Art/CastleHub/PropsR1/Prefabs/` — five reusable prop sources.
- `Assets/Game/Editor/CastleHub/CastleHubPropsBatch.cs` — scoped migration and native verification.
- [Design constraints and campaign scope](../../docs/game-design/castle-hub-props.md).
- `output/castle-hub-props/` — local full screenshots, logs, results and rollback. Do not commit them indiscriminately.

## Validation Performed

Unity 6000.5.10f1 compiled and completed native placement, shader-reference, texture/triangle and collision comparisons. CastleHubAssemblyTests, PortalVfxPrefabTests and ReadableRendererTests: 16 passed, none failed or skipped. Original CastleHub.unity and Combined_RingLantern.asset compared byte-for-byte. The final graphical Unity run passed 17/17 including the Play Mode probe. The real controller moved at least 3 m under scripted input; four dust bursts (24/128 at peak) cleared after stopping, and runtime rays hit the gate and door. Earlier background keyboard attempts did not drive movement, and a fixed wait in the batch probe did not establish particle lifetime; the passing graphical probe uses an explicit settling timeout. No keyboard, standalone build or multiplayer result is claimed.

## Immediate Next Steps

1. Review the actual models via the matched frames in PR #137; final art acceptance is still open.
2. If the lantern stockpile changes land on the parent first, verify both changes survive together, including its mesh and the store door, before merging.
3. When someone merges #137, verify integration on the pushed parent and whether this worktree's local rollback/evidence still needs to be retained. Clean up via Herdr only after those checks.

## Pending Work

Team review and any requested art changes. The Herdr worktree and branch remain in use while the PR is unmerged.
