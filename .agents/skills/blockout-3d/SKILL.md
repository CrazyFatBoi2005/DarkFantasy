---
name: blockout-3d
description: Build level geometry and props as ProBuilder meshes — rooms, corridors, stairs, arches, silhouette props. Use when the scene needs new 3D shapes, when tuning level layout, or when deciding how an asset should be authored for the ASCII renderer.
---

# Blockout with ProBuilder

`com.unity.probuilder` 6.1.2 is installed. Geometry is authored **in-editor via `manage_probuilder`**, not imported from a DCC tool.

## The constraint that decides everything

The game renders through a 64-column ASCII pass. A prop covering 10% of screen width is about **6 glyphs wide**. Normal maps, PBR, 4K textures, high-poly detail — none of it survives the glyph quantisation. What survives:

- **Silhouette** — the outline is the whole read
- **Large luminance blocks** — one value per cell, so contrast between big faces matters
- **Edges** — the shader picks directional glyphs on normal/depth discontinuities (`edgeSensitivity`, design 05 A14). Hard, deliberate edges read; soft bevels vanish

So: low poly, chunky forms, strong silhouettes. A model detailed enough to look good in the Scene view is already wasted work.

## Building

```
manage_probuilder action=create_shape target=<name>
  properties: { shape_type: "Cube"|"Cylinder"|"Stair"|"Arch"|"Door"|"Prism"|…, size/radius/height/… }
```

Shapes: Cube, Cylinder, Sphere, Plane, Cone, Torus, Pipe, Arch, Stair, CurvedStair, Door, Prism. `create_poly_shape` extrudes a 2D footprint (`points`, `extrudeHeight`) — the fastest way to a room outline.

Editing: `extrude_faces`, `extrude_edges`, `bevel_edges`, `subdivide`, `delete_faces`, `bridge_edges`, `flip_normals`, `merge_faces`, `combine_meshes`. Vertices: `move_vertices`, `weld_vertices`, `merge_vertices`, `insert_vertex`.

Use `flip_normals` on a cube to make a room interior — cheaper and tighter than six planes.

## Authoring rules for this project

- **Scale is metric and set by the controller**: walk 2.8 m/s, sprint 5, jump height 1.1 m, `stepOffset` limits what is climbable. Test every layout against `Dark Fantasy/Build Movement Testbed` before calling it done.
- **Materials come from `Assets/Game/Materials/`** (`Stone`, `Floor`, `Marker`, `Ember*`). Do not author new PBR maps — the ASCII pass only reads luminance and colour.
- **Anything worth keeping goes into an editor tool**, not hand-placed in the scene. `DarkFantasySetup.BuildMovementTestbed` is the pattern: idempotent, rebuildable, `[DarkFantasy]` summary log. A hand-built room is destroyed by the next `Build Test Scene`.
- Collider: ProBuilder adds a `MeshCollider`. For anything the player walks on, prefer a primitive collider — `MeshCollider` + `CharacterController` on stairs produces catching.

## Verify

Geometry is judged in the final image, never in the Scene view:

1. `Unity_Camera_Capture` — the game view, through the ASCII pass
2. Does the silhouette read at 64 columns? If not, the form is too small or too busy — enlarge or simplify, do not add detail
3. `read_console`, then EditMode tests (see `unity-editor-ops`)

## Imported / generated meshes

If a mesh comes from outside (Blender, Tripo, Meshy, Hunyuan3D), it is **not** game-ready on arrival: decimate to a low-poly silhouette, set scale and pivot, strip its textures, assign a project material, add a primitive collider. Under the ASCII pass UVs and texture maps are dead weight — do not spend time on them.
