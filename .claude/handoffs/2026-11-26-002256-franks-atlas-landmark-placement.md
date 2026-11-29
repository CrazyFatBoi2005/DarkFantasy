# Frank's atlas landmark placement

Continues the [illustrated atlas handoff](2026-11-25-174505-illustrated-franks-atlas.md).

## Current State Summary

The user approved the flat map glyphs and asked to place them and update the map generation skill. The [draft PR #112](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/112) includes both illustrated floors of FranksConveyor and 13 anchored landmarks, six on Farm and seven on Intake. The local `darkfantasy-atlas-cartography` skill now covers capture, anchor resolution and floor-specific preview.

## Architecture Overview

The editor resolves reviewed Unity object IDs to three-dimensional points in the saved scene. It validates the job before writing X/Z coordinates and categories to the map definition. The map uses the same coordinates for its art, visible landmarks and player. The exploration raster controls whether a typed landmark is visible.

## Critical Files

| File | Purpose |
|---|---|
| Assets/Game/Art/Watcher/Map/FranksConveyorAnchors.json | Authored landmarks, scene IDs and floor art registration. |
| Assets/Game/Editor/Map/MapLandmarkAuthoring.cs | Editor command and batch verification for reusable landmark jobs. |
| Assets/Game/Editor/Map/FranksConveyorMapSetup.cs | Existing setup calls the landmark bake. |
| Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset | Resolved landmarks and assigned map artwork. |
| Assets/Game/Scripts/Map/PlayerMapView.cs | Draws the icon layer and labels over explored terrain. |
| docs/validation/franks-atlas/README.md | Screenshot notes and paths to the paired captures and anchor report. |

## Files Modified

Map definition, renderer, fog and focused tests support typed landmarks. The repository contains the Intake illustration and eight approved flat icon assets. The local skill's capture script exports scene object IDs, and its preview script reads the Unity report for a matching scene and floor.

## Decisions Made

Doors use the saved panel collider or the midpoint between two jambs. Lift icons use each approach's call control. Fixed objects use their geometry where applicable. The padlock remains available for a future marker with a confirmed lock state. Markers and labels are resolved outside the texture so the artwork can be regenerated independently.

## Important Context

Unity 6000.5.10f1 Solo Playtest captured matched views on both floors at 1280 × 720. At a fresh opening in Intake, the lift marker appeared and the distant storage marker stayed hidden. All 36 focused Edit Mode tests passed. A repeatable report reproduced 13 points byte for byte. Duplicate IDs, missing objects and wrong-floor anchors each failed before any asset write. Updated capture exported valid object IDs and produced floor previews. Separate-client co-op and standalone builds were outside this check.

## Assumptions Made

Map labels follow the existing English Atlas UI. The approved Intake artwork and the saved scene used for review are the sources for this iteration.

## Potential Gotchas

Use the saved scene when baking and review anchors after replacing their source objects. A render crop needs its exact world rectangle, then must be composed into the full world bounds for runtime use. The primary checkout held unrelated work. Verification used a disposable Unity snapshot and the PR uses the existing Herdr worktree.

## Immediate Next Steps

Leave the draft PR and its Herdr worktree available for user review. When regenerating any floor, follow the local cartography skill, verify the Unity report against the orthographic capture, then check the result in Play Mode. Once the team merges, apply the documented Herdr cleanup checks.

## Readability follow-up

The user found the original Atlas text and markers hard to see. The shared Atlas now uses the existing Inter body font at 16 pixels on dark label plates. Larger outlined glyphs stay distinguishable on light stone and dark water. A badge may shift to avoid covering the player or an adjacent badge. A leader keeps its world anchor visible. Farm quest and equipment hint strips are hidden while reading the Atlas.

Matched captures cover both authored Conveyor floors, the fresh lower lift reveal, and the legacy and dynamic icons in the offline Player Map Lab at 960 × 540. The Lab check counted four icons and four labels without overlapping rectangles. The local cartography skill records these Play Mode readability checks.

## November 26 · approved UI and assignment

Integrated the approved illustrated Atlas with the inspection backdrop, gameplay HUD and station hints. The merged sources passed 62 focused EditMode tests. The FranksConveyor Solo Playtest captured the farmhouse, inspection station, fresh lower lift and both 960×540 edges. The task board serves Zak's prefab-library assignment with all 42 original screenshots. The UI prefab standard is linked from AGENTS.md. Zak owns the implementation and one final PR; Stavr reviews and merges it.

Cleanup on this machine: preserve the hints and inspection worktrees because they contain local Unity outputs, and inspection contains locally modified materials and ignored asset files. The orb worktree still has a shell using its directory. The illustrated atlas worktree contains Unity-generated local material, project settings and output changes. Recheck these before removal.
