# Raven flight laboratory

Current native Unity scene: Assets/Game/Scenes/Tests/RavenFlightLab.unity.
Animated asset: Assets/Game/Art/Models/NecromancerRaven/Raven_FlightRig.glb.
Branch: codex/necromancer-hints-art, based on origin/procedural-locomotion.

[Canonical instructions and actual checks](../../../docs/game-design/necromancer-raven-flight-lab.md).

- raven-tree-flight-smooth-8fps.gif (also raven-tree-flight.gif): native Unity flight/landing in both directions, 20 seconds, 8 fps character poses with continuous travel.
- RavenFlightLab.unitypackage: 12 own Assets, validated byte-for-byte; no Packages payload.
- play-validation.json: actual Play Mode, both directions/landings, passed.
- editmode-tests.xml: 13 target tests passed, including five clip seams and eight distinct bounded wingbeat steps.
- play-validation-initial.json: first run had a Unity AI connection timeout; all positions/landings were valid. The clean retry is play-validation.json.
- unity-build.json: imported skin, 18 bones, 4 clips, one folding morph.
- delivery-verification.json and native-files-manifest.json: provenance.
- frames/: 800 native scene frames at 0.025-second intervals; skeleton/morph sampled at 0.125-second intervals.
- prepare_rig.py: local skin/animation recipe; no cloud API or credits.
- encode_gif.py: encode native frames into the GIF; no synthetic movement.
- sync_native.py: copy only Raven-owned outputs and validate package/source integrity.
- rig-report.json, rig-definition.json: actual source-generation parameters.

The rigged GLB preserves the original Meshy base geometry/UV/image binary streams. The static Meshy FBX is not the animated asset. Fine toe/topology/art polish remains a separate review; do not claim production NPC, event/network/physics integration or whole-project validation.

The Unity scene is also present in the ready local checkout used for validation: C:/Users/zakor/Documents/ChatGPT/Dark fantasy. Native scene left in Edit Mode, no unsaved edits at the end of capture. Unrelated original work preserved. No commit or push.
