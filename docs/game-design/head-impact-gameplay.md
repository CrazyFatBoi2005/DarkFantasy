# Head impact: recovery, sensory feedback and cannon

Accepted 2026-11-02 in conversation.

## Player experience and rules
A head hit temporarily disorients the affected player: physical fall, quiet fading tinnitus and whole-view horizontal screen tears, brightness flicker and band shifts. The disturbance fades; body hits remain push-only. It is local to the victim and does not disturb an observer of an NPC hit. Hits while down do not restart the recovery timer.

The body stays down for three gameplay seconds, then rises with visible support and transfer of weight through an authored Humanoid get-up animation. Target rise time is approximately three seconds (shortest source clip is 3.1 seconds). Camera follows the animated head, showing floor/hands/body rising, with smoothing. Recovery must preserve pose continuity and restore prior input/ownership states.

Ordinary manual throws launch 15 degrees upward from the camera's current look. Prediction and release use the same launch, preserving the existing camera-relative release point and strength-modulated maximum speed.

## Cannon: accepted future behavior and current slice
Future game cannons repeatedly fire while players are within radius and visible. Current test slice only needs a visible fixed cannon and one-click real projectile aimed at the local player's head. Physical obstacles can block the shot and moving players can dodge. No synthetic damage call or projectile teleport is allowed. Bounded projectile reuse must preserve stones currently held by players.

## Feedback trade-offs
Reuse the common ASCII rendering pass to avoid a second full-screen render. The image may tear while the testing OnGUI controls remain readable. Sound is deliberately quiet and decays; it respects ordinary mute/volume and never changes global listener settings. All numeric effect envelopes and rise playback speeds remain playtest hypotheses.

## Validation
Implementation and test evidence are recorded in the feature handoff after integration. Multiplayer remains unverified until a two-client test is actually performed.

## Accepted follow-up: contact sound and current idle

On 2026-11-02 the user requested that the stone itself emit sound on collisions, and that recovery finish in the current standing-still pose rather than an obsolete idle. Spatial impact volume depends on normal contact speed with light-contact filtering. Recovery uses the live procedural idle solver; clip head turns are limited and gaze offsets must never accumulate. Audio timbre and thresholds remain tuning defaults.

## Accepted follow-up: look control during get-up

On 2026-11-02 the user requested head/look input from the start of the get-up animation, while retaining the no-input knockdown phase. Recovery now enables only local gaze input, not locomotion or item use. Camera world heading is preserved when the animation changes body heading; the local player's gaze replaces the clip's unrelated head turn. Chosen yaw/pitch survive the final handoff. NPC/remote bodies do not poll local input.

## Open issue: anatomical head hit versus controller capsule

User reports occasional visible head hits without knockdown. Current stone consumes its first solid contact, classifies a direct living-head collider hit or contact inside the current skull sphere plus0.1m tolerance, and rejects already-down or low-speed/unarmed hits. The locomotion capsule overlaps and extends above the skull sphere, so incoming top-down contacts can hit capsule outside that tolerance first. Geometry/code inspection identifies this as a plausible failure path; the user's exact shot has not been reproduced. Hit-zone redesign or controller-aware classification remains unresolved and was not silently changed in the look-control patch.

### Reproduced first-contact failure fixed

GPU scene diagnostics reproduced an earlier speculative contact with the cannon stand consuming a throw before a real character contact. Flying stones now use sphere-supported sweep CCD (ContinuousDynamic); pickup and pool relocation restore the kinematic-compatible mode. The anatomical head/contact-sphere classification is unchanged. The controller-overlap/top-down case remains a plausible independent limitation, not an exact reproduction of the user's shot. Readonly ThrownStone diagnostics identify the first collider, head classification and whether an impact was reported.

### Standing pose regression correction

The previous deterministic idle-sampler test was insufficient: it compared the helper with itself. User feedback led to a real before/after standing comparison. Recovery now preserves settled standing foot placement and avoids a false landing on controller re-enable; it also clears stale movement/yaw sensor history while preserving gaze. The controller's root placement is derived from its ground-point offset rather than a universal25mm lift. Script-reload caches are preserved and disabled-rig source references restored before sampling. This changes the get-up handoff, not the accepted down timer or current standing style.
