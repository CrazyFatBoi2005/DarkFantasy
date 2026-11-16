# Handoff: V19 Raven Unity prefab

## Current State Summary

The approved V19 separate head is combined with the movement rig in a reusable Unity prefab. No level was edited.

## Important Context

V19 is the frequent speaking NPC. Old flight-lab raven is scenery only. At spawn V19 should already be perched, looking at players and available to talk. Actual targeting and dialogue remain separate work.

## Architecture Overview

`Assets/Game/Prefabs/Raven_V19.prefab` nests the glTF model. It has a skinned body, a rigid head on the animated head pivot and six imported clips with 125 ms steps. A looping purple particle system follows the cuff.

## Critical Files

- `Assets/Game/Prefabs/Raven_V19.prefab` — reusable asset.
- `Assets/Game/Art/Models/RavenV19/Raven_V19.glb` — two meshes and six clips; original albedo.
- `docs/game-design/references/raven-v19-prefab/validation.txt` — Unity import and sample results.

## Work Completed

Generated the prefab through Unity 6000.5.10f1 in an isolated project using the same glTFast and URP versions because the shared Unity checkout was busy. Native import found two render meshes, six clips and the folded-wing blend shape. Sampled head rotation and captured both views at 224 lines. Independently checked 125 ms per exported GLB pose and preserved source texture.

## Decisions Made

Keep prefab independent of scenes and shared Player. Use one material for the body and head, continuous cuff particles, and baked cuff inertia until a dynamic version is checked.

## Immediate Next Steps

Place the prefab at the agreed spawn point and verify in the real game renderer. Add live target selection and connect the existing dialogue system. No real Rigidbody, dialogue or multiplayer verification yet.

## Environment State

Isolated Unity proof project, scoped prefab/model/evidence files only in the PR. Existing edits in shared checkout were not staged.
