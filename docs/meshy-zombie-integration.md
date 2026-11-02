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

## Additional supplied rig and motion

Imported `Meshy_AI_Goblin_Squire_biped_Animation_all_without_skin.fbx` into `Assets/Game/Art/Animations/MeshyZombie/Meshy_Biped_All.fbx`. It contains a 28-bone Mixamo-style skeleton and one take, **without a mesh or skin weights**. It therefore supplies motion/retargeting data rather than replacement weights for the finished body.

The take spans 529 frames / 17.633 seconds at 30 fps, but substantial motion exists only in its first approximately 0.6 seconds. Preserve `Meshy_Biped_All` as the raw take and expose `Meshy_Biped_Motion` (frames 1–20, 0.633 seconds, nonlooping) as the useful trimmed clip. Source activity was sampled across all 530 Blender frames, not inferred from its filename. Audit and reports are in `output/meshy-zombie/motion/`.

`MeshyZombieMotionSetup.ImportAndValidate` configures humanoid import. A Play Mode test retargets the trimmed clip onto the original game avatar and verifies movement of the new skinned mesh. The preview test does not assign a runtime controller or replace procedural walking. More detailed action selection/looping requires deciding where this single short motion belongs. Extreme imported poses expose remaining sleeve intersections; the initial fitted weights are not a claim of final hand-authored deformation quality. Footwear, belt and wrist cuffs received a rigid-weight pass after previewing this motion.

The Meshy plugin installed in the primary checkout declares a global `RenderPipeline` enum. Unity render requests in PlanarMirror and associated tests must use the fully qualified `UnityEngine.Rendering.RenderPipeline` name; the concurrent primary-checkout fix is preserved. Do not edit or remove the plugin to solve this collision.

The final four Meshy asset/recovery/retarget checks pass with the rigid-accessory weight pass. The open desktop editor could not receive its final interactive check because macOS became locked. Assets are delivered on disk; after unlocking allow Unity to compile/refresh. If it retains an older unsaved scene in memory, use `Dark Fantasy/Meshy Zombie/Build And Integrate` to update those renderers while preserving the scene edits.

## Shoulder deformation correction — 2026-11-02

User reported broken in-game animations. Desktop inspection showed the new textured mesh was already visible. A reproducible skinned-mesh check then found raised shoulder-plate vertices assigned to Neck/Head by the height-band heuristic. Hiding the owner's skull pulled a checked shoulder vertex by 27.3 mm. Replaced this assignment with the corresponding upper-arm influence for the outboard raised plate, before evaluating the neck/head height bands. Skeleton transforms, bone order, bindposes and procedural settings were not changed.

Added a payload regression and an actual BakeMesh regression: hiding the head must leave outboard shoulder vertices within 1 mm. Actual test failed before rebuilding and passes after the fix. Seven selected tests pass, including mesh/rig checks, live knockdown/recovery, humanoid clip retargeting and live standing recovery. Reports are in `output/meshy-zombie/shoulder-fix/`. The older completion tests only checked movement and state transitions and did not catch this deformation. A prior transient ProceduralBench glide diagnostic is a separate planner observation, not evidence of this skin-weight defect or proof that all possible animation issues are solved.
