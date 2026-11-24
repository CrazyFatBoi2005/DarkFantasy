# Handoff: FranksConveyor shared junction migration

## Session Metadata

- Created: 2026-11-24 (Asia/Almaty)
- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-route-junctions
- Branch: codex/route-junctions
- PR: https://github.com/CrazyFatBoi2005/DarkFantasy/pull/93
- Continues from: 2026-11-24-004637-route-junctions.md

## Current State Summary

The user requested migration of existing FranksConveyor trail and fence forks with their original layout preserved, verified in the scene with orthographic before and after screenshots. The open route-authoring PR also carries the scene migration. The baseline includes main at db625c447.

## Work Completed

- The approach and backyard now each use one WaypointPath. Nine arms use eight shared junctions, including both ends of the coastal loop and the livestock aisle crossing.
- Imported arms retain their width, edge softness, smoothing and all 68 authored control points. Junctions inserted onto existing curves retain the neighboring tangents. Joining links are baked into the existing terrain mask.
- The livestock yard and terrace banks contain eight connected fence arms. The yard retains every post position and two 3.3 m gate openings. The terrace routes merge their slight overlaps with a maximum displacement of 8.24 cm. The two groups remove seven duplicate posts in total.
- Corrected fence rotation for exactly reversed horizontal spans. This was found during the orthographic close-up inspection.

## Decisions Made

- Reuse the existing farm fence bank, terrain receiver, material and mask asset.
- Consolidate actual overlapping or intersecting fence runs. Preserve intentional openings between runs and at the gates.
- Keep the original trail centers and widths. Trace the shortest links from old endpoints to their shared junctions rather than moving the old curves.
- Use identical orthographic cameras and temporary inspection lighting for each before and after pair.

## Critical Files

- Assets/Game/Scenes/FranksConveyor.unity
- Assets/Game/Art/PathMasks/14a3ad41b768e46a5b9980a74e516aee/1702076428.asset
- Assets/Game/Scripts/Environment/WaypointPathBranch.cs
- Assets/Game/Editor/Environment/WaypointPathEditor.cs
- Assets/Game/Editor/Environment/WaypointPathMaskBaker.cs
- Assets/Game/Editor/Environment/Fences/FenceRouteEditor.cs
- docs/testing/franks-conveyor-junctions/

## Pending Work

- Await team review of PR #93. A merge requires separate authorization.

## Immediate Next Steps

1. Review the saved scene and eight matched comparison pairs on PR #93.
2. After a separately authorized merge, verify main and follow Herdr cleanup.

## Important Context

- The authoring helper is disposable and stays outside the committed tree. The captures are from the actual scene before and after its saved roundtrip.
- Both Unity Editor slots are shared with other tasks. The queued command checks the live process count before opening its own editor.
- Temporary snapshots, source survey, logs, and the first geometry pass are in /tmp/df-conveyor-joints.x0Jcnj.

## Validation

The final validation reopened the saved scene, checked that all generated posts in both migrated networks stand upright, and verified that all three rail rows meet at the shared joints within 2 mm. Unity 6000.5.10f1 passed 22/22 targeted Edit Mode tests. At 0.2 m sampling there was no loss of previous trail coverage and 1.20 m² gained more than five percentage points near the junctions. Play Mode was outside this verification.

## Environment State

The project worktree is reserved for PR #93. The original root and local main have unrelated work. All Unity edits and checks use the PR worktree.

## Potential Gotchas

Compared with the original scene, Unity's serializer emits whitespace differences in some original blocks. The semantic comparison by file ID isolates route components and their hierarchy. Captures omit gameplay post-processing and have no perspective.
