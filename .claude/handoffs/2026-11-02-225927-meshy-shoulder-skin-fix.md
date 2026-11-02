# Handoff: Meshy raised shoulder skin correction

## Current State Summary

User reported broken animations or stale model. Inspected main Unity desktop: new textured model visible. Reproduced a real skin defect in the prepared mesh, corrected weights and rebuilt sources/Unity mesh. Seven focused tests pass after the correction. Deliver via Herdr branch codex/meshy-skin-fix.

## Important Context

Continues from 2026-11-02-215044-meshy-zombie-integration.md. The new mesh uses the old game skeleton and its valid avatar. Do not replace locomotion or bone transforms to mask skin defects. Primary checkout has unrelated dirty PortalFloor, settings/packages and design documents; preserve all.

## Work Completed

Raised shoulder plate overlaps the neck/head height band. The previous heuristic assigned outboard plate vertices to Head/Neck. Actual head-scale-to-zero BakeMesh regression failed with a 27.3 mm shoulder displacement. Added payload and baked-geometry regression tests, prioritized outboard plate upper-arm weights before neck/head classification, rebuilt Unity mesh plus editable Blender and FBX exports.

## Decisions Made

Change only affected skin weights, preserving skeleton, bone order, bindposes, gameplay, camera and procedural tuning. The owner intentionally hides the skull, so shoulder independence is required even if an ordinary full-body animation appears acceptable. Prior tests did not cover that condition and were inadequate for this defect.

## Critical Files

- output/meshy-zombie/build_model.py — shoulder classification priority.
- Assets/Game/Art/Models/MeshyZombie/MeshyZombie_Source.json — corrected weights.
- Assets/Game/Art/Models/MeshyZombie/MeshyZombie.asset — rebuilt runtime mesh.
- Assets/Game/Editor/Tests/MeshyZombieTests.cs — two added regressions.
- docs/meshy-zombie-integration.md — canonical diagnosis/validation notes.
- output/meshy-zombie/shoulder-fix/before.xml and after.xml — failing then passing reports.

## Validation Performed

Desktop screenshot confirms new visual in main scene. A source-data check failed before correction. Actual skinned-mesh hiding test failed before rebuild, then passed. Seven selected tests passed after rebuild: mesh integrity, shoulder weight independence, actual head hiding geometry, network prefab bone order, live knockdown/recovery, humanoid motion retargeting and standing recovery. No FPS benchmark or multiplayer two-client session.

## Immediate Next Steps

1. Merge corrected mesh and sources into primary and let Unity refresh outside Play mode.
2. Recheck shoulder while looking around and holding items; inspect further reported deformations independently.
3. Treat transient ProceduralBench glide logs as a separate planner issue if reproducible; one such episode recovered in the captured main log.

## Blockers And Open Questions

No blocker to this correction. Cannot claim every possible animation issue was the shoulder defect. Main native scene inspection is available, while Unity MCP has no connected instance. Automated checks use an independent copied worktree Library.

## Workspace Differences

Herdr isolated checkout. Incidental Unity package/version/material/scene reserialization was restored and excluded. Only generated model weights/sources, regressions, reports and documentation belong to this fix. Preserve unrelated primary checkout modifications and latest modular-character design handoff.
