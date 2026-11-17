# Handoff: Watcher fall feedback prototype

## Current State Summary

PR #70 prototypes the visual and physical fall on Frank's Conveyor. The user asked for the basic fall feedback set: peripheral streaks, camera shake, and wider FOV. The already agreed ragdoll hand-off remains in the prototype. The change is on the PR branch, not main.

## Important Context

The approved project palette and pixel-world rendering stay unchanged. The peripheral overlay uses the final screen dimensions rather than the reduced render target. Shake is low amplitude, does not roll the camera, and is reduced in spectator mode.

The user flagged rig judder and the initial streak shapes. The jump clip now releases visible bones as soon as the dangerous fall begins. The shared 8 fps pose hold skips live fall physics because the real rigidbodies are on the separate skeleton; it resumes for the get-up clip. The camera moves around a shoulder while following the same interpolated pelvis the model uses, and ten tapered streaks travel smoothly up the edges.

## Work Completed

The shared player warns from a downward speed of 7 m/s. At 12 m/s while still airborne, the ragdoll inherits the body velocity and keeps accelerating. The spectator camera clears the visible body and levels the horizon. After landing, damping helps the ragdoll settle and existing recovery returns control. Conveyor hazards test the actual pelvis position, preserving ash death and return/rollback.

## Decisions Made

Keep the three effects as the main visual vocabulary; do not add new color grading, full-screen blur, flashes or sound in this pass. The thresholds and intensity are playtest knobs. Only the owner sees the camera treatment; the server confirms transitions and recovery in an online session.

## Critical Files

- Assets/Game/Scripts/Locomotion/PlayerRagdoll.Fall.cs
- Assets/Game/Scripts/Locomotion/PlayerHeadCamera.cs
- Assets/Game/Scripts/Animation/PoseCadenceHold.cs
- Assets/Game/Scripts/FranksConveyor/ConveyorLevel.ThreadReturn.cs
- docs/game-design/fall-feedback.md
- docs/testing/watcher-fall-feedback/README.md

## Validation Performed

Final Unity run: 44 of 44 targeted tests passed. The real prefab was exercised in Play Mode for full acceleration, shoulder clearance, ownership of the visible pose and recovery on a safe floor. In the final local-host Conveyor capture, the visible and interpolated physics pelvis matched to 1 cm at the render boundary in 35 sampled frames. Local short clip: output/watcher-fall-feedback/fall-effects-polished.mp4.

## Blockers and Open Questions

No remote co-op playthrough of the new ragdoll yet. Visual tuning is awaiting user playtest. Do not treat test values as finished balance and do not merge the draft without authorization.

## Immediate Next Steps

Review the corrected clip with the user. Run a remote-owner fall and recovery test, including a fall into the authored hazard and rollback branch. Check the abrupt camera clamp near beams before widening the playtest. If another location opts in, validate its short drops and safe get-up spots.
