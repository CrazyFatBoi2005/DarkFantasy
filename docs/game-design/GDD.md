# DarkFantasy — accepted design excerpt

Scope: decisions confirmed in the November 1, 2026 item interaction conversation. The prior complete GDD is unavailable in this repository; broader lore, progression and character design are not reconstructed here.

## Item interaction

The first-person player aims at nearby items. A small open-palm cursor appears only when the aimed item can be picked up with the available hand. The cursor and pickup share target eligibility. Walls block selection; occupied hands and currently unsupported two-handed items do not show a pickup cursor.

E picks up with an empty hand. With an item held, a short press places it, while holding and releasing E throws. During holding, the player sees a technical trajectory and first-contact marker. Cancelling via focus loss, menu unlock or pause keeps the item in hand.

## Throw timing and strength

Throw speed oscillates according to `(sin(x) + 1) / 2 * power`, normalised to 0–1. The implementation starts the cycle at its minimum. The player must coordinate direction and release timing: waiting longer does not guarantee a stronger throw. Visible trajectory changes provide feedback about the current result.

Maximum power depends on hero strength: base launch speed multiplied by a per-hero strength multiplier. Each hero is intended to have stats and perks, but this slice only supplies the strength input. No progression curve, perk catalogue or character roster is approved here.

## Rendering and forecast limits

Trajectory and contact marker are depth-tested world geometry and follow the common ASCII renderer. Preview uses the same initial launch velocity, centre of mass, gravity and damping as release. Collision checks use a conservative enclosing sphere. Obstacles are treated at their current poses; the preview stops at first contact and does not predict bounces or rotation.

## Provisional tuning

Current defaults: base speed 12 m/s (November 2 tuning correction after weak-throw feedback), cycle 1.6 s, tap threshold 0.35 s, strength multiplier 1, preview horizon 3 s. These are implementation defaults and playtest hypotheses, not validated balance targets.
