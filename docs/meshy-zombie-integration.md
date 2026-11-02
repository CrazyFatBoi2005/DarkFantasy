# Meshy zombie visual integration — 2026-11-02

The supplied textured Meshy export replaces the visual on the existing 19-bone game skeleton. The original `zombie-rigged.fbx`, its avatar, tuned poses, camera, ragdoll, item sockets, colliders and locomotion settings remain the reference. This is a shared base visual, not implementation of four distinct classes.

## Assets

- `Assets/Game/Art/Models/MeshyZombie/MeshyZombie.asset`: skinned mesh, 5,208 triangles, 4,485 Unity vertices including UV splits, one submesh. Source had 2,658 vertices and 5,199 triangles; closing its boundary loops added nine triangles.
- `MeshyZombie_Albedo.png`: supplied embedded 2048 atlas, imported with a 1024 maximum, mipmaps and high-quality platform compression. One URP Lit material, no extra normal/metallic textures.
- `MeshyZombie_Source.json`: reproducible vertex/UV/weight payload fitted to the original rest skeleton, used only by the editor builder.
- `output/meshy-zombie/MeshyZombie.blend` and `MeshyZombie_Rigged.fbx`: editable/exported source with the original named skeleton and packed texture.
- `output/meshy-zombie/build_model.py`: Blender preparation script. Input paths at its top point to the supplied Downloads FBX; change those to rebuild elsewhere.

Unity retains CPU mesh data because `RigMetrics` measures the skinned soles and head during initialization. No animation controller or new runtime component is required.

## Integration and rebuilding

`NetPlayer.prefab` uses the new mesh/material with its existing bones. `DarkFantasy_Test.unity` also overrides its three imported original-model instances plus its standalone skinned model. Scenes spawning NetPlayer inherit the new appearance. `PlayerZombieSetup` calls `MeshyZombieSetup.ApplyVisual`, so rebuilding possession preserves this visual.

The `Dark Fantasy/Meshy Zombie/Build And Integrate` menu rebuilds the mesh and material and updates the network prefab and currently loaded scene. Save the loaded scene normally. `BuildAndValidate` is a batch validation entry point; it also explicitly updates the test scene. Its camera snapshot uses the project's normal rendering pipeline and ASCII feature.

To revert visually, restore the original FBX mesh and Zombie material on those renderers; the original skeleton and source assets have not been overwritten.

## Validation

Unity 6000.5.10f1: valid humanoid avatar, 19 bones, one material, measured height 1.8109 m, hips-to-sole 0.5189 m, head size 0.6907 m. Head rotation moves the new vertices. Actual Unity rendering checked in `unity-preview.png`; Blender front/three-quarter/back renders are separate source previews.

Focused EditMode run: **100 passed, zero failed, two pre-existing ignored tests**. Includes new mesh integrity/bone-order checks and a Play Mode transition test verifying the new visual, owner head hiding, knockdown, finite renderer bounds, successful recovery and retained material. Also covers procedural locomotion math and existing recovery-look behavior. Reports: `output/meshy-zombie/test-results.xml`, `unity-validation.txt`, `play-validation.txt`.

After rebasing onto the concurrent live-standing recovery fix, all six selected visual/recovery tests passed again; see `output/meshy-zombie/rebased-test-results.xml`.

No multiplayer two-client session, standalone player build, or FPS benchmark was performed. The weights are an initial fitted rig; extreme arm poses and costume intersections still deserve human playtesting. Geometry cost alone is not an FPS guarantee. No class mechanics, input bindings or gameplay balance were changed.
