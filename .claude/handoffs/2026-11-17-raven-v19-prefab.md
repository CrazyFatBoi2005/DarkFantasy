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

## Arrival encounter update

The farm now places one instance of the shared V19 prefab on a short oak post, 2.75 m forward and .72 m to the left of the first authored spawn. The existing farm E prompt starts the optional solo dialogue. A scene NetworkObject replicates one stepped head pose from the host: nearby players are watched in randomized order, with short looks away and more frequent sideways tilts. An active solo interlocutor has priority. No routes, quest flags or Player prefab were altered.

Unity authored and saved the native scene. The final editor scripts and test fixture compile using the project's compiler references. The first auxiliary still selected the map camera; a corrected spawn capture and full host test are pending a free Unity editor slot. Full co-op verification is still pending. Worktree is retained while draft PR 69 is open. Unrelated Unity reimports to materials and fonts are excluded from the commit.

## Arrival verification

Captured the authored spawn eye position and closer view at 496×224 without the live host lantern. See `docs/game-design/references/raven-v19-prefab/arrival-validation.txt` for results. Two Edit Mode tests passed; the first no-graphics host run aborted before input because the farm camera requires a render texture. Rerun the E-input test with graphics before considering the draft ready.

## Dialogue variety and scale

The host chooses among three opening lines and two possible name answers, sending the same selected line to the participant and observers. Road instructions and choices remain stable. Verified the prefab's existing size from mesh measurements: about .60 m tall, .73 m beak-to-tail and 1.32 m spread, against the 1.70 m skeleton. Three native checks passed and the local player successfully opened a dialogue via the normal request API; synthetic E remains unconfirmed. Next user-requested work is the raven VFX, after this dialogue and scale pass.

## Size correction and VFX audition

User found 60 cm too large. Unity saved the shared prefab at 50 cm and recalculated the visual origin so the feet remain at the same perch height. Matched 224-line size frames are in `docs/game-design/references/raven-v19-prefab/size-before.png` and `docs/game-design/references/raven-v19-prefab/size-after.png`. A and B are disposable scene renders using the project's necromancer thread shader and one matched preview lantern. The local loop is `output/raven-v19-vfx-preview/raven-v19-vfx-options.gif`. The existing prefab particle effect was not replaced. Await the user's visual choice before changing the persistent effect; no effect audio layer is approved.

## Whole-bird VFX correction

User rejected tying the effect to the cuff. The new requirement is red eye accents and small red sparks, plus a separate necromancer presence around the whole raven. Native 496×224 disposable farm preview used the existing thread shader for blue-violet wisps around the body, three head-local red accents, and five sparse spark positions. A two-second native-frame loop is at `output/raven-v19-vfx-whole-bird/raven-v19-whole-vfx.gif`; reference still: `docs/game-design/references/raven-v19-prefab/whole-vfx-preview.png`. Preview suppressed the old cuff effect temporarily. Persistent prefab and scene are unchanged pending visual acceptance.

## Neck and inversion audition

V19's GLB now has a rounded overlapping neck socket plus a small extension near the lower cut. The original texture, eye/beak shape, hierarchy structure, separate swivel and all six animation key streams were retained. Native farm 224-line captures tested the seam with aura disabled at 42 degrees and through a 16-frame gaze loop with bright cloud background. The matched files are `docs/game-design/references/raven-v19-prefab/neck-before.png` and `docs/game-design/references/raven-v19-prefab/neck-after.png`.

User proposed an inversion cloud instead of strands and requested sparks emitted from the eyes. The disposable Unity audition is `docs/game-design/references/raven-v19-prefab/inversion-preview.png` and local `output/raven-v19-inversion/raven-v19-inversion.gif`. The cloud sampled opaque background, kept the bird's original feather colour, and used eye-local spark origins. Full inversion gets very bright against the dark farm wall and does not guarantee contrast on mid-light backgrounds. The cloud shader and eyes/sparks are not part of the persistent prefab. Next choose density and verify against a second, brighter background before installing an effect.

## Perch body movement and screen inversion proof

The shared GLB now has a stepped chest/weight shift and tail motion in Perch only. No head or foot animation tracks were changed. Unity sampled the new clip and verified that body/tail move, both feet stay planted and a pose holds for a 125 ms step. The exact RGB inversion proof inverts rendered background frames, keeps the front layer and fully encloses the bird for all 16 samples. Thin black strands alternate with red. This is an offline composite of actual Unity frames, not a persistent screen effect. The local preview is `output/raven-v19-disc-exact/raven-v19-screen-inversion-8fps.gif`; the VFX still need game camera integration.

## Gameplay merge closeout — PR #69

On the farm, the raven stays perched and watches a spawned player continuously. With several players the host takes them in shuffled order, prioritising the active interlocutor. With no player present the pose stays at rest or holds its last gaze; there are no idle looks at random directions. The head can aim behind the perch, rolls independently, and holds each sample for 125 ms. See `Assets/Game/Scripts/FranksConveyor/RavenArrivalLook.cs` and `Assets/Game/Editor/Tests/RavenArrivalTests.cs`.

Five focused Unity tests passed against main at `703fba82`, including the local host dialogue request and rear gaze. Physical E and a two-client session still need a manual check. The cracked sphere with preserved feather light and red eye effects remains a visual audition (`docs/game-design/references/raven-v19-prefab/sphere-lighting-before-after.png`), with no game camera integration.

After merge, retain Herdr workspace `wCY` and branch `codex/raven-v19-prefab` while the worktree contains local preview tools and renders, as well as unrelated Unity changes. Retry cleanup only after their owner has preserved them and freed the checkout. The local main checkout also contains unrelated changes; do not force-update it.
