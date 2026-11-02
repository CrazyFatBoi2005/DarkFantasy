# Handoff: Separate Meshy recovery clips

## Current State Summary

User supplied Downloads/Meshy_AI_Goblin_Squire_biped-2 with 15 separate skinned FBX animations after the previous combined export proved incomplete. Imported all 15 and replaced recovery references in NetPlayer and DarkFantasy_Test with Stand_Up1 and push_up_to_idle. Work branch codex/meshy-recovery-clips, Herdr checkout. Preserve unrelated primary checkout changes.

## Important Context

User explicitly wants manual gameplay/visual testing left to them. No long gameplay tests. Existing head look during rise, three seconds down, three-second rise and live procedural standing pose are preserved. Meshy skeleton names match supplied earlier Mixamo-style source. Imports use existing humanoid bone mapping, nonlooping clips, no imported materials/lights/cameras. Other animations are library assets only. Primary has unrelated dirty PortalFloor, packages/settings, design documents and Meshy plugin; never overwrite them.

## Work Completed

Added Assets/Game/Art/Animations/MeshyZombie/Separated with 15 FBX files and importer metadata. Updated Assets/Game/Prefabs/NetPlayer.prefab and Assets/Game/Scenes/DarkFantasy_Test.unity clip references. Updated Assets/Game/Editor/ZombieRecoverySetup.cs so rebuilding recovery retains Meshy assignments and added a lightweight import/reference validator. Recorded notes in docs/stone-knockdown.md.

## Decisions Made

Use two get-up clips, selected by existing fallen pelvis pose matching; do not wire walking, spells or boxing into locomotion. Do not replace the game skeleton or new skinned visual. Keep existing recovery control behavior and duration to isolate source animation replacement.

## Validation Performed

Binary FBX inspection confirms 15 distinct named animation stacks in separate files. Stand_Up1 source lasts 8.267 seconds; push_up_to_idle 3.067 seconds. Unity import/compilation and both serialized humanoid clip references passed. Fixed skinned-export SmartRigArmature rest-hierarchy mismatch in all importers. No visual/gameplay acceptance was performed; user owns manual Play checks.

## Immediate Next Steps

1. Check new get-up poses in DarkFantasy_Test by firing cannon at local head.
2. Assess whether the longer Stand_Up1 requires trimming rather than scaling to the current three-second rise.
3. If grounding or transition still looks poor, inspect the actual selected clip and phase before changing locomotion or skin weights.

## Blockers And Open Questions

No design blocker. Visual quality, contact grounding and initial pose selection remain for manual acceptance. Previous Meshy_Biped_All is a different export with only short motion and must not be treated as this new collection.
