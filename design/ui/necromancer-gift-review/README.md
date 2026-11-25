# The Orb · purchase flow review

Open [the interactive preview](index.html) as a local file. Click an offer or use arrow keys to select it. Use **Buy** or **Enter** to open confirmation, then confirm or return to the same selection. Use **Esc** to cancel the confirmation.

The demo opens with 80 Favor. The 90-Favor amulet shows the insufficient-balance state. Add `?item=7&favor=90` to review purchasing it with the exact required balance. Reloading the page resets the demo.

Effects and prices are transcribed from the [equipment assets](../../../Assets/Game/Data/Equipment) and [CastleRules](../../../Assets/Game/Scripts/Castle/CastleRules.cs). The confirmation and inventory receipt run locally in the preview. The models and proposed rarity colors come from the earlier review.

The heading uses [Grenze Gotisch SemiBold](../../../Assets/Game/Resources/Hints/GrenzeGotisch-OFL.txt), the in-world hint font. Labels use embedded Departure Mono from the HUD.

[Browse and compare the captured states](../../../docs/validation/ui-directed/README.md).

## Rotating offers

Hover or focus an offer for automatic rotation. Drag to turn and tilt it, or use W/A/S/D on the focused offer. Reduced motion allows manual rotation. The low-resolution canvas draws a complete mesh and applies ordered dithering.

The six equipment meshes come from MageHat, PotHat, StrongmanBootLeft, StrongmanBoot, StrongmanBelt and RogueBelt. The amulet uses a prototype faceted pendant and interlocking chain based on its existing portrait. The browser preview still uses simulated Favor.
