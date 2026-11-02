# Handoff: Meshy zombie integrated visual

## Current State Summary

User asked to finish and integrate the Meshy zombie, then supplied a textured FBX. Completed UV-preserving preparation, boundary closure, a fitted skin on the existing game skeleton, optimized texture import, NetPlayer/test-scene integration, source exports and focused Unity validation. Verified work is delivered through Herdr branch `codex/meshy-zombie` into primary `procedural-locomotion`.

## Important Context

Use the supplied textured export, not the earlier untextured FBX or the abandoned reference projection. The two supplied models have the same geometry. Original model, avatar, bone hierarchy, tuned rig poses, physics, item sockets and gameplay settings remain unchanged. New appearance uses one material/atlas and is a common body; four class mechanics or separate costumes were not implemented. Accepted class appearance remains governed by the main checkout's latest GDD and class-master handoff; do not treat this as new class design approval.

## Work Completed

Closed 11 source boundary edges with nine triangles. Retained supplied UVs and embedded texture. Fitted source geometry and weights to the existing 19 named bones. Generated a Unity mesh with bindposes and bone order taken from the original model. Updated NetPlayer and all four test-scene ZombieBody renderers, including imported-prefab overrides. Possession builder applies the new visual when rebuilding. Saved editable Blender/FBX and front, back, three-quarter plus actual Unity ASCII preview images.

## Decisions Made

Reuse existing skeleton to retain locomotion, camera and ragdoll behavior. Keep original source as a rollback/reference. Store supplied 2048 texture master but import at a 1024 maximum with mipmaps/compression. Retain readable mesh data because RigMetrics measures skinned vertices. No runtime replacement component or animation controller added. Initial fitted weights require human testing of extreme poses.

## Critical Files

- `docs/meshy-zombie-integration.md` — canonical implementation notes and rebuild instructions.
- `Assets/Game/Art/Models/MeshyZombie/` — Unity mesh, material, texture and editor source payload.
- `Assets/Game/Editor/MeshyZombieSetup.cs` — build, integration and validation entry points.
- `Assets/Game/Editor/PlayerZombieSetup.cs` — applies prepared visual during possession rebuild.
- `Assets/Game/Editor/Tests/MeshyZombieTests.cs` — integrity, prefab and live recovery checks.
- `Assets/Game/Prefabs/NetPlayer.prefab` and `Assets/Game/Scenes/DarkFantasy_Test.unity` — visual references.
- `output/meshy-zombie/` — editable sources, build script, previews and validation reports.

## Validation Performed

Blender import and three-angle texture inspection. Unity 6000.5.10f1 imports a valid humanoid avatar, 19 bones, 4,485 UV-split vertices and 5,208 triangles with one material. Height 1.8109 m, leg length 0.5189 m and head size 0.6907 m. Rendered actual normal Unity pipeline including ASCII effect. Focused tests: 100 passed, zero failed, two pre-existing ignored slope tests. Live test confirms new visual, owner head hiding, knockdown, finite bounds and recovery; existing locomotion and recovery-look checks also passed. Rebased onto the concurrent live-standing recovery fix and reran six selected visual/recovery tests: all passed. No two-client multiplayer session, standalone build or FPS benchmark.

## Immediate Next Steps

1. Let the open Unity Editor refresh the integrated assets, then inspect the new body in PortalFloor or DarkFantasy_Test.
2. Have the user playtest walking, held items, extreme arm poses and falling with the new body.
3. If changing the shared body later, rebuild the payload and rerun MeshyZombieTests before replacing references.

## Workspace Differences

Primary checkout had unrelated edits to PortalFloor, package manifests, ProjectVersion, design docs and untracked Meshy/plugin/output files. Do not revert them. Branch-local Unity batch imports upgraded package/version settings incidentally; those tracked changes were restored and excluded from the model commit. ProjectAuditorSettings is also excluded. Worktree Library is an independent APFS clone for validation, not a symlink to the open editor's Library. No credentials stored or external messages sent.

## Blockers and Open Questions

No asset integration blocker. Dedicated FPS profiling and multiplayer visual verification remain unperformed. Human inspection may reveal clothing intersections in poses not covered by automatic recovery tests. No new gameplay decisions are requested or implied.

## Additional Rig And Motion Delivery

User subsequently supplied a biped FBX with 28 Mixamo-style bones, no mesh/weights, and one 17.633-second take. Full-frame Blender audit found substantive movement only near the start. Imported raw take plus trimmed frames 1–20 as Meshy_Biped_Motion (0.633 seconds). Humanoid import and actual Play Mode retargeting onto the existing game avatar pass; runtime controllers and procedural gait remain unchanged. Footwear, belt and cuffs got rigid weights based on motion previews. Updated source mesh, Blender/FBX, validation reports and motion previews are delivered together. See canonical integration doc for paths and limitations.

The primary checkout acquired concurrent commit 891e2f9 solving the Meshy plugin global RenderPipeline enum collision, including three related test files. Preserve it when rebasing; our equivalent PlanarMirror-only commit is redundant. Latest assets are prepared in the same Herdr worktree for final merge. Mac became locked during native editor inspection; do not claim the main desktop window was finally verified. After unlock, refresh/compile; for an older unsaved scene use the Build And Integrate menu without discarding unrelated edits. Automated Play Mode validation ran in the independent worktree.
