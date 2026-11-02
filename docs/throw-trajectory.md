# Throw interaction

With an item in hand, hold **E** to see its path and release **E** to throw. Tapping E for less than **0.35 seconds** places the item. Holding E with an empty hand keeps the existing pickup behaviour. Escape/menu unlock, focus loss, pause or disabling the player cancels the charge without releasing the item.

The green line predicts the path of the item's centre of mass; an orange ring and normal mark the first possible impact. Both are ordinary depth-tested world geometry processed by the game's existing ASCII pass. Prediction ends at the first contact or the time/segment limit. It assumes obstacles remain stationary; it does not predict rebounds or spin. The enclosing sphere deliberately errs toward earlier contact for elongated or rotated props.

## Tuning

On the player's **ItemHands** component:

- **Throw Speed**: base maximum launch speed, default 6 m/s. Existing scene values are preserved.
- **Throw Period**: full weak–strong–weak cycle, default 1.6 s. Maximum is reached 0.8 s after pressing E.
- **Throw Hold Seconds**: tap/throw threshold, default 0.35 s.
- **Trajectory Seconds**: preview horizon, default 3 s, additionally capped at 64 swept segments.
- **Hero Stats**: optional explicit reference to the hero's stats component.

Add **HeroStats** to a character prefab and set **Strength Multiplier** to author its strength. Missing components are added at runtime with multiplier 1 so existing scenes work. Maximum speed is `Throw Speed * Strength Multiplier`; progression/perks can update `HeroStats.StrengthMultiplier` later. This slice does not implement those systems.

The instantaneous launch speed is:

```
maxSpeed * (sin(2 * pi * holdSeconds / period - pi/2) + 1) / 2
```

Preview and release use the same launch description (velocity, actual hand-space COM, gravity and damping). Physics sweeps use a conservative sphere enclosing the item's authored colliders. Release resets angular velocity and uses speculative continuous collision detection; owner collisions resume once the item has cleared the owner. Authored disabled colliders remain disabled, except for the all-disabled kinematic state used by TorchItemSetup.ParkPhysics for items starting in hand; their collisions are restored on release.

## Cost and verification

Prediction runs only for an enabled local player during charging and at most 30 times per gameplay second. Arrays, two LineRenderers and their shared material are reused. The trace makes at most 64 swept queries plus one overlap query per update; it terminates conservatively if a 64-entry query buffer fills. It integrates using the current fixed physics timestep, up to three steps per swept segment. Render objects are released with ItemHands.

Tests cover waveform/strength, first contact and initial overlap, trigger/self exclusion, taps/holds/cancellation, owner collision restoration, physics integration, bounded work, allocation behaviour, shared render resources and cleanup. The graphics test verifies the actual URP/ASCII result and wall occlusion; its diagnostic PNGs are written to `Library/ThrowValidation` when run with a graphics device.

Aim uses the centre viewport ray of the active MainCamera belonging to this player; the configured Lens is a fallback. This keeps throws and preview aligned when possession replaces a saved camera reference, including camera projection/lens shift. Cameras owned by another player are not selected.

Release commits the animated Rigidbody transform to its physics pose before switching to dynamic motion. Preview COM is transformed from the current hand pose instead of reading the previous physics tick. This is required with auto-sync disabled and prevents stale-position launches or below-floor resumption.
