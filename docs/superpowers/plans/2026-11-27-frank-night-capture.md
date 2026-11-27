# Frank’s night capture implementation plan

**Goal** — Ship the ladder capture, room-based hearing and optional rescue as a playable FranksConveyor sequence.

**Architecture** — Reuse the existing Frank, ladder, event focus and sheep networking. Keep the sequence and extraction outcomes on the host. Bind room bounds, cage, keys and Raven placement in the existing scene.

**Tech stack** — Unity 6000.5.10f1, C#, Netcode for GameObjects, Unity Test Framework.

## Capture and confinement

- [ ] Route the first accepted climb during sheep escape into capture. Drop the ladder once, release focus at the threshold and preserve an independent captive lock through the escort.
- [ ] Reuse the ladder to raise and re-climb. Replicate the state and support the sheep carrier.
- [ ] Move the captive to the cage and play local horror cues. Bind the labeled key and a reachable solo escape interaction.

## Patrol and noise

- [ ] Begin house patrol after confinement. Source mic positions from the authoritative player position. Resolve the room or local source after 2–3 seconds.
- [ ] Verify separate-room and same-room decisions and repeat noises during a pending decision.

## Portal and checkpoints

- [ ] Allow individual evacuation after the sheep reaches the portal. Finalize only when the last free survivor leaves. Return an abandoned captive to the hub.
- [ ] Restore the ladder, cell and extraction state during rollback. Verify rescue, abandonment, sheep-carrier capture and late rescue after an early crossing.

## Scene and verification

- [ ] Place the shared ladder, Frank, Raven, keys and cage in the existing level. Author convoy path and room markers through Unity serialization.
- [ ] Run focused EditMode checks and the normal scene in Play Mode, exercise both outcomes and capture comparison footage from the game. Verify the media on GitHub.

See the [accepted scene design](../../game-design/farm/night-capture.md).
