# Castle hub prop replacement

Requested 2026-11-29: create 3D replacements for the necromancer door, portal statues, entrance gates, hall columns and single floor carpet, applying concept-art separately to each and replacing the old visuals in place.

## Accepted task constraints

- Keep the existing hall layout, shared portal VFX, player renderer, lights, traversal and carpet dust behaviour. Five requested asset types only.
- Guardian revision: user supplied two Warcraft portal pictures as good object references. Deep hood, broad shoulder mantle, robe and two hands on a centered downward-pointing sword replace the rejected offset staff. Transfer pose/silhouette, not the reference portal, green light or magenta stone.
- Door revision: user rejected the first door's stylistic fit and the paper-like triangle below the letter opening. Use coarse dark forged iron and a bare empty letter slot with a plain metal cover. No paper, envelope, chevron or protruding triangle.
- World style follows the actual stored Watcher skeleton capture and current concept-art/model-family skills; palette C remains unchanged. Generated masters remain candidates, not user-approved final art.

## Source and footprint

Canonical environment: Assets/Game/Art/CastleHub/CastleHubEnvironment.prefab in codex/castle-portal-vfx. Scene: Assets/Game/Scenes/Game/CastleHub.unity. Existing CastleHubAuthoring already owns all five placements and is extended rather than adding a second scene builder. EnvironmentBrush was checked: random scattering does not cover precise architectural replacement.

| Type | Existing placement retained | Model dimensions / quantity |
|---|---|---|
| Door | Lower landing, x supplied by existing room builder, bottom y=-3.725, z=11.13 | 2.65 x 3.25 m; 1 |
| Guardian | x=+/-3.55, y=.8, z=11.3, on existing plinths | 4.6 m high; 2 |
| Gates | x=0,y=0,z=-12, front toward hall | 5.95 x 8.1 m fitted pointed crown; 1 pair |
| Column | x=+/-6.75, z=-11.8,-6,0,6,11.8 | 6.4 m high; 10 |
| Carpet | Existing surface root x=z=0,y=.014 | 3.8 x 20 m; 1 |

These dimensions are measured authoring compatibility constraints, not new approved balance values. Keep simple primitive colliders, no rigidbodies on decor. Carpet uses its existing dust collider and emitter. Each type gets a persistent reusable prefab and mesh; no disabled old visual backups are left in scene. Rollback stays outside Assets.

## Visual review and validation

The model source compiled with Roslyn. It exported five OBJ meshes for inspection. The Unity Package Manager stalled before the scene could be rebuilt, so the saved scene, reusable prefab links, Play Mode, EditMode tests, and before/after captures still need verification. Follow the [team handoff](../../.claude/handoffs/2026-11-29-184000-castle-hub-props.md#team-handoff).

Apply the principle of clear landmarks and restrained accents from notes/01_геймдизайн.md, section «Уровни, пейсинг, читаемость»: the central portal remains the destination; the statue pair frames it without new glow; the single carpet indicates the axis; columns retain the route clearances.

Production source: CastleHubPropModels generates persistent native Unity meshes and reusable prefabs from controlled forms; the scene builder instantiates them. Native modeling does not use a paid Meshy job. Broad hand-authored material patches and ornament are stored in separate 64x64 base-color maps. No PBR texture set or new light is added.

Plan: native Unity before/after captures from identical cameras, individual studio captures explicitly labeled as such, actual mesh counts (maximum 1000 triangles per prop), exact 64x64 point-filtered base-color textures, persistent prefab links, shader/reference checks and targeted existing EditMode tests. Report results only after they run. Do not interpret concept images as engine validation.

## Concurrent work

The source checkout has active separate work on lantern stockpiles, plus pre-existing StoneLiftManual/SubfloorMagic.mat and ProjectSettings changes. This task prepares an isolated checkout from 9a3b47ef369419e6d61da4916a2d3a318dc9bc59. Do not reset, overwrite, stage or rebuild the other checkout. Target the existing castle branch for integration and preserve the lantern changes when branches are combined.
