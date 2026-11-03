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

Current defaults: base speed 6 m/s (preserves the existing field), cycle 1.6 s, tap threshold 0.35 s, strength multiplier 1, preview horizon 3 s. These are implementation defaults and playtest hypotheses, not validated balance targets.

## Menu and hub implementation — 2026-11-03 integration

The approved terminal menu uses Departure Mono, Russian/English, adaptive layout and animated pixelated HOST/JOIN illustrations. Unselected choices are smaller and grayscale. Streamer mode masks the room code while retaining copy functionality. HOST/JOIN connects into PortalFloor; all connected players must gather physically inside its portal for three continuous seconds. Leaving resets the countdown. Escape opens the session/settings menu. The current destination is the Maze testbed, not campaign content. Canonical source: design/15-hub.md and newer design/24-hub-floors.md; implementation and verification: docs/ui/adaptive-menu.md. This section does not replace the item, character or narrative decisions above.

## 2026-11-04 — Fixed equipment prototype and deferred crafting

Accepted: retain six direct stat modifiers (STR/DEX/CON/INT/WIS/CHA), without manual progression; initial class numbers are playtest settings. Implement fixed typed equipment slots now. Free placement (including multiple hats and gloves worn on head/feet) and stitching same-type items are ideas explicitly deferred, not approved mechanics to implement now. See [deferred ideas](equipment-experiments-deferred.md) and [prototype rules and usage](item-mechanics-lab.md). Prototype effect combinations remain tunable; no production lobby/network or physics tuning is implied.
