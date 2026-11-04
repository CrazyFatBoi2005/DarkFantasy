# Light source fitting — 2026-11-04

Three generated props are placed beside player spawn in DarkFantasy_Test under LightSource_Fitting. They use HeldItem / ItemHands: E picks up or places, holding E charges a throw. Grip transforms are authored for the current test-player carry pose and remain editable in each prefab.

- Candle: side handle, 0.22 m height, dim warm preview light.
- Ring lantern: upper ring, 0.34 m height. RingHandle is separate from LampBody. Visual/BodySuspension sits at the connector; body and Light_Preview are children of this pivot.
- Torch: wooden shaft grip, 0.46 m height, brighter short-range preview light.

LanternBodySwing drives a damped two-axis visual suspension from hand acceleration and gravity while held; it settles to the authored pose after release. This is a lightweight secondary-motion simulation, without a second Rigidbody or collision-aware hinge. Frequency, damping, maximum angle, acceleration response and smoothing are Inspector parameters. Root Rigidbody remains responsible for drops/throws.

HeldItemPresentation synchronizes copied child transforms each frame, so the owner's first-person geometry shows suspension motion. It still does not duplicate gameplay scripts, physics, or lights.

The user explicitly assigned visible 2D fire to another agent. Flame anchors/effects should follow the lantern BodySuspension/LampBody, not RingHandle. This change does not implement fire, candle extinguishing or torch lifetime; accepted rules remain candle extinguishes on dropping, lantern stays lit, torch burns out over a duration still to be chosen.

Validation: seven focused EditMode checks passed (pickup/release and grip alignment for all three prefabs, swing limit/settling, 30/120 fps agreement, owner-view rendering and moving-child synchronization). Runtime movement probe confirmed held state, peak swing 31.90 degrees within 32-degree limit, and ring grip error below 0.000001 m. Carry orientation was subsequently adjusted after inspecting the game screenshot; prefab grip tests rerun after adjustment.

## Carry stability and visible hand — 2026-11-05

Fixed a first-person carry bug: copying the locomotion wrist's complete world rotation made held items tumble by over 100 degrees. All one-handed HeldItem views now use the item's editable View Rotation, with a shared acceleration/turn response capped at 3 degrees and a 4 mm walking bob. This changes owner-view presentation; physical items and remote-player arm animation remain on the existing rig.

The owner view now renders a compact skinned section of the current character's right hand and fingers, retaining the actual grasp relative to the item. A small view-only forearm continuation exits the frame; elbow offset, hand visibility, sway and motion response are editable on HeldItemPresentation. Mesh/material assets are shared where possible; no extra gameplay scripts, collisions or lights are cloned. Two-handed items continue using their existing world carry presentation.

LanternBodySwing now reads the carrier's smoothed locomotion acceleration instead of treating noisy wrist animation as physical acceleration. Initial tuning: 1.5 Hz, damping .6, maximum angle 18 degrees, acceleration response .5. The ring follows the stable item view; the body and light retain independent damped motion.

The original regression test failed at 102.9 degrees and passes after the fix. A repeated nine-second real-player walk/turn/stop capture measured 1.40 degrees maximum item sway and 14.24 degrees body swing. Video: output/held-carry-stability/lantern-stable-hand-final.mp4. Torch and candle owner-view screenshots also checked. Fire rendering remains another agent's work; fire assets were not edited here.

Final focused validation: 9/9 EditMode tests passed, including a real GloomSprout hand-mesh fixture and the wrist-roll regression. Editor left in Edit Mode.
