# Dark Cathedral equipment implementation

User selected **B — Тёмный собор** from [the proposed designs](../../../output/ui-concepts/2026-11-16-stone-gothic/README.md). The rejected distant/broken-pose implementation is not acceptance evidence. Keep seven cells, real game models, owned-item filtering and retained right-side inspection. No class choice or invented equipment.

## Visual contract

Use the selected image as the artwork target: dark carved stone, pale bevels, architectural lancets/quatrefoils, substantial character arch, matching stone cells and description/list panels. UI text stays native Cyrillic text, not baked into generated artwork. Generated assets are decorative frames only, with genuine transparent interiors and reusable sliced borders. Center character fills about80–85% of the arch's usable portrait height with head/feet clearance. Dim actual location remains behind the portrait. Palette C and the game's faceted/painted character remain unchanged.

A larger paperdoll stage separates the4 clothing cells left and amulet/2 hand positions right. Reserve stays unlabeled and empty when no item. Opening a compatible-item list shifts the whole group right without losing any cell. Closeups stay inside the arch opening; Back/reopen returns overview. Card inspection and camera category remain independent.

## Portrait correction

Use an isolated visual-only replica made from the local player's actual meshes/materials, render bones and installed owned parts. No cloned MonoBehaviours, colliders, network objects, input or live animation controllers. Copy canonical settled standing pose data to replica bones only; never temporarily pose live gameplay bones. Respect the actual external skull attachment and real hand grip. Optional held-item visuals also use actual game meshes/materials. Regenerate preview for authoritative equipment/held changes, without moving the actor.

Render portrait to a transparent texture and composite it into the character opening over a subdued capture of the existing location. Its camera fits actual preview geometry to its own viewport, independently of the live scene's walls, actor position and unrelated drops. Smoothly change portrait camera target/size for explicit anatomical slot confirmation. Missing parts fall back to overview. Preview is frozen, so neither idle motion nor animated bounds jitter its camera. No changes to global8-fps pose cadence or actual gameplay animation.

## Shared implementation and validation

Extend current EquipmentWindowView/EquipmentWorldView and the canonical Player. Reuse the existing mesh/material-only preview approach used for item thumbnails. Keep one implementation across valid player locations, cleanly dispose owned preview meshes, textures, cameras and lights. Preserve input/window ownership and source camera state.

Checks: actual-game screenshots matching B, overview/portrait occupancy, all7 cells while browsing, head/torso/forearm/pants/amulet/hand framing, empty and lantern-held poses, open after side/down gaze, multiple actor positions near walls and after drops, Back/reopen and restored game view. Verify source rig transforms are identical before/after preview rendering, replica has no gameplay components, pose remains still, and closed previews release resources. Native compile/errors, focused EditMode tests, then actual FranksConveyor captures. Controlled54/782 results alone are insufficient; inspect images of these reported scenarios. Record unsupported two-client/every-level checks and keep PR draft if not performed.

Design basis: [readability and direct feedback](../../../notes/01_геймдизайн.md#игрок-и-обучение); rich stone surrounds keep dark cell contents and labels clear. [Palette C](../../game-design/color-palette.md).
