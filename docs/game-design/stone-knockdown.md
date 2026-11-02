# Stone impacts — accepted November 2, 2026

The user approved a small throwable stone: a head hit causes temporary knockdown into the existing ragdoll; a body hit pushes the standing character in the throw direction without ragdoll. Automatic recovery starts after 3 gameplay seconds and uses an approximately three-second animated stand-up with a smoothed head-follow camera. No health, permanent death or perk system is introduced.

## Player experience and rules

The distinction rewards a precise head shot while a less precise body shot still changes the opponent's position. Normal E pickup, camera-relative trajectory, sinusoidal release power and hero strength apply unchanged. Stronger incoming velocity gives a stronger bounded push/knockdown impulse. Timings and force multipliers remain playtest tuning values.

Only explicit throws arm the stone. Carrying, placement, slow resting contact and contact with the thrower do not cause an impact. The first non-owner solid collision consumes that flight; the stone must be thrown again to cause another effect. Hits on an already down character do not extend the timer.

A dedicated living head sphere follows the visible skull while avoiding its import scale and owner-only visual hiding. During knockdown, ordinary locomotion, head look and item controls stop; the existing physics skeleton takes over. Recovery restores previously enabled controls, respects network ownership and does not steal another player's cursor. A manual debug K death remains manual and uses R to stand.

Body pushes use CharacterController movement with decaying external velocity, bounded speed and ground-plane direction. Sub-minimum movement is accumulated so pushes remain effective at high frame rates. The head collider ignores the character's own controller and is disabled while ragdoll physics is active.

## Testable slice and limits

DarkFantasy_Test contains two pickup stones and Stone_Target_Zombie, an idle offline target with a full ragdoll, no active camera/audio listener and no player-keyboard control. The stone is a reusable faceted mesh prefab rendered by the common URP/ASCII pipeline.

Spawned NetPlayers route impact reports through the server and broadcast accepted target effects. This is an impact-event bridge over the project's existing local projectiles, not a server-authoritative projectile simulation or per-bone replication system. Two-client end-to-end testing was not performed in this slice.

See [setup, controls and validation](../stone-knockdown.md) and [the approved specification](../superpowers/specs/2026-11-02-stone-knockdown.md).

Updated recovery, local sensory feedback, elevated manual throws and the cannon testing slice are accepted in [Head-impact gameplay](head-impact-gameplay.md).
