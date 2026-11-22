# Frank’s Conveyor catalog art

The forest dressing uses the Low Res live and dead models from Pizza Doggy’s [Retro Tree Pack v1.0](https://pizzadoggy.itch.io/retro-tree-pack). Use a separately acquired copy registered in the team’s local asset catalog. From the project root, run:

```sh
python3 tools/install-conveyor-trees.py /path/to/output/itch-assets/catalog.json
```

Unity imports the models from the ignored local Resources directory. Play Mode and builds use the originals when the local pack is absent. Install the pack in the release checkout before generating a build with the Pizza Doggy forest. Keep the files in a local licensed copy and use rendered screenshots for review.

## Scope

- 46 live or dead trees on the forest approach use the new visuals. Distant trees and the NightMeshy landmarks retain their authored models. The trunks retain their measured height, terrain base and original collision. When an original uses the vegetation wind shader, the replacement inherits its wind settings.
- 104 prop placements use 24 catalog models. Their scene instances point to reusable imported assets. The canonical house prefab and its test-scene consumers retain their authored visuals.
- The scene retains its gameplay objects, collider definitions, doors, lighting and palette. The separate playability repair is tracked in PR #89.

## Play Mode verification

Launched the authored solo session on the PR base using Unity 6000.5.10f1. Checked every bound tree and prop after loading the scene. All 46 trees had working alpha cutouts and proper terrain seating, and 42 inherited wind. Replacement tree triangles left all 126 sampled road sightlines unobstructed. All 104 props retained the checked position and size. The before/after run preserved the same set of enabled colliders and the 0.7 Readable palette strength.

The spawned Watcher’s CharacterController swept the 90 m cart road, 55 m footpath and 7.3 m house corridor with matching results before and after. The corridor sweep began on the interior side of the closed entry door. This check covers placement and traversal in the changed area. It does not exercise the conveyor mission, the lift or multiplayer.

| Matched Play Mode views |
| --- |
| [Forest approach](franks-conveyor-catalog-art/forest.jpg) |
| [House furniture](franks-conveyor-catalog-art/furniture.jpg) |
| [Shelves, storage and small props](franks-conveyor-catalog-art/storage.jpg) |
| [Tableware](franks-conveyor-catalog-art/tableware.jpg) |
| [Yard, forest rocks and bunker bed](franks-conveyor-catalog-art/exterior-and-bunker.jpg) |

Pairs use the same camera and live scene lighting. The prop sheets lift both sides equally for readability. Each changed prop model has one pair even where it is used more than once.

[Third-party notices](../../Assets/Game/Art/FranksConveyorCatalog/Models/ThirdPartyNotices.txt)
