# Throw interaction

With an item in hand, hold **E** to see its path and release **E** to throw. Tapping E for less than **0.35 seconds** places the item. Holding E with an empty hand keeps the existing pickup behaviour. Escape/menu unlock, focus loss, pause or disabling the player cancels the charge without releasing the item.

The green line predicts the path of the item's centre of mass; an orange ring and normal mark the first possible impact. Both are ordinary depth-tested world geometry processed by the game's existing ASCII pass. Prediction ends at the first contact or the time/segment limit. It assumes obstacles remain stationary; it does not predict rebounds or spin. The enclosing sphere deliberately errs toward earlier contact for elongated or rotated props.

## Tuning

On the player's **ItemHands** component:

- **Throw Speed**: base maximum launch speed, default 12 m/s. The test-scene player and network-player prefab use this value.
- **Throw Period**: full weak–strong–weak cycle, default 1.6 s. Maximum is reached 0.8 s after pressing E.
- **Throw Hold Seconds**: tap/throw threshold, default 0.35 s.
- **Trajectory Seconds**: preview horizon, default 3 s, additionally capped at 64 swept segments.
- **Hero Stats**: optional explicit reference to the hero's stats component.

Add **HeroStats** to a character prefab and set **Strength Multiplier** to author its strength. Missing components are added at runtime with multiplier 1 so existing scenes work. Maximum speed is `Throw Speed * Strength Multiplier`; progression/perks can update `HeroStats.StrengthMultiplier` later. This slice does not implement those systems.

The instantaneous launch speed is:

```
maxSpeed * (sin(2 * pi * holdSeconds / period - pi/2) + 1) / 2
```

Preview and release use the same launch description (velocity, actual hand-space COM, gravity and damping). Physics sweeps use a conservative sphere enclosing the item's authored colliders. Release resets angular velocity and uses speculative continuous collision detection; owner collisions resume once the item has cleared the owner. Authored disabled colliders remain disabled.

## Cost and verification

Prediction runs only for an enabled local player during charging and at most 30 times per gameplay second. Arrays, two LineRenderers and their shared material are reused. The trace makes at most 64 swept queries plus one overlap query per update; it terminates conservatively if a 64-entry query buffer fills. It integrates using the current fixed physics timestep, up to three steps per swept segment. Render objects are released with ItemHands.

Tests cover waveform/strength, first contact and initial overlap, trigger/self exclusion, taps/holds/cancellation, owner collision restoration, physics integration, bounded work, allocation behaviour, shared render resources and cleanup. The graphics test verifies the actual URP/ASCII result and wall occlusion; its diagnostic PNGs are written to `Library/ThrowValidation` when run with a graphics device.

November 2 tuning correction: the previous 6 m/s maximum produced a weak arc from the low hand position. Maximum speed is now 12 m/s, retaining the exact 0–1 wave and strength multiplier. Near a wave minimum the throw will still be weak by design. The new value remains a playtest hypothesis.
