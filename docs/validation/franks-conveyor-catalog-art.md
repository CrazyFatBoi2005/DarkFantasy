# Frank’s Conveyor catalog art

The forest dressing uses the Low Res live and dead models from Pizza Doggy’s [Retro Tree Pack v1.0](https://pizzadoggy.itch.io/retro-tree-pack). Use a separately acquired copy registered in the team’s local asset catalog. From the project root, run:

```sh
python3 tools/install-conveyor-trees.py /path/to/output/itch-assets/catalog.json
```

Run this once per Git clone. The installer checks both Low Res files against the shipped checksums, installs them into the ignored Resources directory, and keeps copies in local Git metadata. Unity restores the pair from that cache when opening a linked worktree of the same clone. A separate clone or build machine needs its own licensed copy and one initial installation; no assets are downloaded or checked into Git.

The editor warns if FranksConveyor enters Play Mode without the pack and uses the original visuals for that session. Builds that include FranksConveyor fail if either model is missing instead of silently shipping the old forest. Builds without the scene are unaffected. For a headless build, run the installer first in the build checkout and then start Unity.

## Current tree prefabs

FranksConveyor saves 218 live and 5 dead prefab instances under `Forest | PSX Trees`. Select an individual tree in Scene View or expand `Forest and approach` and `West bank` in the Hierarchy to edit its Transform. The instances use the existing `PSX Live Tree` and `PSX Dead Tree` prefabs, with the same positions, rotations, scales and trunk capsules as before the conversion.

Each prefab loads its Low Res model from the installed pack. The original renderer stays beneath the same tree as a fallback, and its wind and shadow settings are applied to the installed model. Moving the tree moves its model, fallback and collider together.

## Original catalog art pass

- 46 live or dead trees on the forest approach use the new visuals. Distant trees and the NightMeshy landmarks retain their authored models. The trunks retain their measured height, terrain base and original collision. When an original uses the vegetation wind shader, the replacement inherits its wind settings.
- 104 prop placements use 24 catalog models. Their scene instances point to reusable imported assets. The canonical house prefab and its test-scene consumers retain their authored visuals.
- The scene retains its gameplay objects, collider definitions, doors, lighting and palette. The scene includes the playability changes merged in PR #89.

## Verification

Rechecked in Unity 6000.5.10f1 after merging the playability changes from main. Checked every bound tree and prop after loading the scene. All 46 trees had working alpha cutouts and proper terrain seating, and 42 inherited wind. Replacement tree triangles left all 126 sampled road sightlines unobstructed. All 104 props retained the checked position and size. The before/after run preserved the same set of enabled colliders and the 0.7 Readable palette strength.

The spawned Watcher’s CharacterController swept the 90 m cart road, 55 m footpath and 7.3 m house corridor with matching results before and after. The corridor sweep began on the interior side of the closed entry door.

A separate nine-minute graphical solo run used ordinary virtual keyboard and mouse input from the arrival portal through the final ritual. Both intake deliveries, the inspection ramp in both directions, both lift rides, five day manifests, two night manifests, release from the first dock, the stable carried sheep pose, key pickup, front door, chase and forest portal all passed. The final phase was Complete. The sheep was in the circle and the ingredient was visible. Multiplayer and standalone builds were outside this verification.

Edit Mode passed 28/28 tests in FranksConveyorTests, TerrainRemodelTests and VegetationWindTests.

| Matched Play Mode views |
| --- |
| [Forest approach](franks-conveyor-catalog-art/forest.jpg) |
| [House furniture](franks-conveyor-catalog-art/furniture.jpg) |
| [Shelves, storage and small props](franks-conveyor-catalog-art/storage.jpg) |
| [Tableware](franks-conveyor-catalog-art/tableware.jpg) |
| [Yard, forest rocks and bunker bed](franks-conveyor-catalog-art/exterior-and-bunker.jpg) |
| [End-to-end solo run](franks-conveyor-catalog-art/solo-route.jpg) |

Pairs use the same camera and live scene lighting. The prop sheets lift both sides equally for readability. Each changed prop model has one pair even where it is used more than once.

[Third-party notices](../../Assets/Game/Art/FranksConveyorCatalog/Models/ThirdPartyNotices.txt)
