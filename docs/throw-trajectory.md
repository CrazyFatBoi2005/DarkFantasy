# Throw interaction

With an item in hand, hold **E** to see its path and release **E** to throw. Tapping E for less than **0.35 seconds** places the item. Holding E with an empty hand keeps the existing pickup behaviour. Escape/menu unlock, focus loss, pause or disabling the player cancels the charge without releasing the item.

The green line predicts the path of the item's centre of mass; an orange ring and normal mark the first possible impact. Both are ordinary depth-tested world geometry processed by the game's existing ASCII pass. Prediction ends at the first contact or the time/segment limit. It assumes obstacles remain stationary; it does not predict rebounds or spin. The enclosing sphere deliberately errs toward earlier contact for elongated or rotated props.

## Tuning

On the player's **ItemHands** component:

- **Throw Speed**: base maximum launch speed, default 12 m/s. The test-scene player and NetPlayer prefab use 12 m/s.
- **Throw Period**: full weak–strong–weak cycle, default 1.6 s. Maximum is reached 0.8 s after pressing E.
- **Throw Hold Seconds**: tap/throw threshold, default 0.35 s.
- **Trajectory Seconds**: preview horizon, default 3 s, additionally capped at 64 swept segments.
- **Throw Camera Offset**: camera-relative launch point, default right 0.18 m, down 0.12 m, forward 0.45 m. Forward clearance expands for large items and the near plane.
- **Hero Stats**: optional explicit reference to the hero's stats component.

Add **HeroStats** to a character prefab and set **Strength Multiplier** to author its strength. Missing components are added at runtime with multiplier 1 so existing scenes work. Maximum speed is `Throw Speed * Strength Multiplier`; progression/perks can update `HeroStats.StrengthMultiplier` later. This slice does not implement those systems.

The instantaneous launch speed is:

```
maxSpeed * (sin(2 * pi * holdSeconds / period - pi/2) + 1) / 2
```

Preview and release use the same launch description (velocity, camera-relative launch COM, gravity and damping). Physics sweeps use a conservative sphere enclosing the item's authored colliders. Release resets angular velocity and uses speculative continuous collision detection; owner collisions resume once the item has cleared the owner. Authored disabled colliders remain disabled, except for the all-disabled kinematic state used by TorchItemSetup.ParkPhysics for items starting in hand; their collisions are restored on release.

## Cost and verification

Prediction runs only for an enabled local player during charging and at most 30 times per gameplay second. Arrays, two LineRenderers and their shared material are reused. Origin safety adds two overlap queries and one sweep to the trace, which makes at most 64 swept queries plus one overlap query per update; it terminates conservatively if a 64-entry query buffer fills. It integrates using the current fixed physics timestep, up to three steps per swept segment. Render objects are released with ItemHands.

Tests cover waveform/strength, first contact and initial overlap, trigger/self exclusion, taps/holds/cancellation, owner collision restoration, physics integration, bounded work, allocation behaviour, shared render resources and cleanup. The graphics test verifies the actual URP/ASCII result and wall occlusion; its diagnostic PNGs are written to `Library/ThrowValidation` when run with a graphics device.

Aim uses the centre viewport ray of the active MainCamera belonging to this player; the configured Lens is a fallback. This keeps throws and preview aligned when possession replaces a saved camera reference, including camera projection/lens shift. Cameras owned by another player are not selected.

Release restores colliders and dynamic physics, then moves the actual COM to the freshly validated camera-relative origin and commits its Rigidbody pose. The physical COM used for sizing comes from the current transform rather than the previous physics tick. Placement still releases at the current hand position.

The camera eye must have room for the enclosing sphere. A sweep shortens the desired origin before a wall. If the eye or safe origin is blocked, the item stays held and preview is hidden. The origin is checked again on release, so a new obstacle cannot be bypassed using a cached forecast. See [the accepted origin update](game-design/camera-throw-origin.md).
