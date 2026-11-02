# Gloom Sprout shared base integration plan

**Goal:** Spawn the supplied native-rigged Gloom Sprout as the shared player visual and reuse the existing authored/procedural locomotion pipeline.

**Architecture:** Keep source skeleton and weights rather than fitting this mesh to the old 19-bone body. A reusable editor integrator replaces the visual child, remaps serialized animator/skin/humanoid-bone references, moves grip/wardrobe sockets, rebuilds the parallel ragdoll for measured dimensions, and assigns supplied locomotion/get-up clips. Root movement, item timing and existing recovery state machine remain authoritative.

**Tech Stack:** Unity 6000.5, Humanoid FBX imports, existing PlayableGraph hybrid locomotion, editor prefab authoring.

## Tasks

- [x] Audit all 15 source FBXs with offline Blender: confirm triangle count, rest hierarchy, weights and take ranges. Store report under output/gloom-sprout/.
- [x] Import source files under Assets/Game/Art/Animations/GloomSprout via GloomSproutMotionSetup; configure native Humanoid avatar and clip loops without altering source files.
- [x] Create Assets/Game/Editor/GloomSproutSetup.cs: BuildBase creates one material/base prefab from native Walking model; ApplyToHost remaps serialized references using HumanBodyBones, transfers grip and wardrobe sockets, preserves host placement and tuning, and rebuilds rig-specific ragdoll. BuildAndIntegrate updates NetPlayer prefab and DarkFantasy_Test only. Loaded-scene menu is explicit and must not overwrite dirty PortalFloor.
- [x] Update PlayerZombieSetup to use GloomSproutSetup when new base exists, keeping legacy fallback. Default player spawning must inherit Gloom prefab references.
- [x] Assign Walking and Running to existing ProceduralRig clip fields; Stand_Up2 and Stand_Up4 to ZombieRecovery. Spells/emotes/baseball remain library-only; no new input binding or release timing.
- [x] Add focused editor checks for valid Humanoid, source topology/material, native skin bone retention, default prefab source, finite rig metrics, referenced clips, grip and wardrobe socket remapping, and idempotent integration. Sample representative clips on an isolated prefab without running gameplay; verify root does not drift and source weights deform finite geometry.
- [x] Run isolated Unity import and focused checks in Herdr checkout, not live primary Library. Preserve incidental Unity settings/package changes outside feature commit. Manual gameplay remains with user.
- [x] Integrate authorized teeth worker changes and call ToothSetup.ConfigurePlayer after model binding. Tooth art/slots independent from visible gum holes; prototype count configurable.
- [ ] Commit feature files only, then integrate into primary checkout without overwriting concurrent dirty scene/item/settings changes. Update canonical docs and validated handoff with precise verification limits.

## Coordination

Motion importer worker owns new source animation assets/importer and its tests. Teeth worker owns Teeth system, prefabs/editor setup, tests and narrow ItemHands hook. Wardrobe worker owns proposals/art only for user approval. Root owns visual integrator, default prefab/test scene migration and final integration. Everyone preserves unrelated work.
