# Frank's illustrated atlas

Captured in the authored FranksConveyor Solo Playtest in Unity 6000.5.10f1, at 1280 × 720. The actor was placed at the same coordinates in the before and after open-map comparison. The two overview images use the same diagnostic exploration coverage.

The first-opening comparison starts with fresh exploration, then samples the normal exploration update while the player visits points along the forest road with the map closed. The distant yard remained hidden. The horizontal viewport starts at x = 0 and ends at x = 1280. The opening player marker comes from the same world coordinate calculation as the artwork. A right-button drag moved the viewport north. Opening again at a different position reset the center to that player position.

The Farm art is the chosen ImageGen treatment registered over the original orthographic shot's world rectangle, with the source-render treatment filling the rest of the world bounds. The original surface comparison used the old Intake plan. The new floor-art texture uses the existing exploration mask and map coordinates. No exploration layout version change is needed.

A matched first-opening crop compares the 10 m and 12 m reveal radii. The final Solo Playtest recorded a 12 m circle and kept a distant point concealed. PlayerMapTests passed 23/23 after the change.

Separate-client co-op and player builds were outside this validation.


## Scene-anchored landmarks

Thirteen reviewed anchors were baked from active Unity scene objects, six on the Farm and seven on Intake. The sidecar records stable Unity object identifiers instead of image pixels. Doors use a panel collider or paired jambs. Lift calls come from each floor’s approach. The Intake image matches the existing world bounds and is drawn behind the circular exploration mask.

The two screenshot pairs use the same actor position and exploration per floor. The lower fog screenshot is from a fresh opening at the lift. The lift was revealed, and the unreached storage point was hidden.

- `landmarks-surface.jpg` compares the map at the farmhouse.
- `landmarks-intake.jpg` compares the map near the lower bridge.
- `landmarks-fog.jpg` shows the initial reveal at the lower lift.
- `resolved-landmarks.json` records the three-dimensional anchors returned by Unity.

The padlock art is part of the approved set. The current markers describe static features, with no inferred lock state. Separate-client co-op and standalone builds were outside this check.

## Label and icon legibility

The matched crops compare the shared Atlas renderer before and after the readability update. Both levels use the same actor positions, opening scale and exploration coverage as the landmark placement check.

- `legibility-intake.jpg` shows larger labels on solid plates and outlined landmark badges over stone and water.
- `legibility-surface.jpg` shows the same treatment on the textured farmhouse exterior.
- `legibility-lift.jpg` shows a fresh opening at the call point, where the player and lift originally overlapped. The player remains at the center. The lift uses a short leader to its anchor, and storage stays hidden in fog.

Gameplay quest and equipment hint text is hidden while the map is open so it cannot cover Atlas controls. The labels use the game's existing Inter body font. The shared renderer places labels around the occupied marker rectangles and checks them against the visible viewport.

The shared renderer also passed the offline Player Map Lab at 960 × 540. The four icons and their four labels fit without overlaps. The paired crop is in `legibility-lab.jpg`.

## Charcoal map labels

The lettering has a one-pixel dark halo. A thinner, neutral ring surrounds each landmark glyph. The more compact label bounds give the existing placement routine more room between neighboring icons.

| Location | Matched Unity views, previous treatment on the left |
| --- | --- |
| Frank’s house | [Farmhouse, 1280 × 720](ink-farmhouse.jpg) |
| Inspection station | [Intake, 1280 × 720](ink-inspection.jpg) |
| Lower lift with fresh fog | [Player and lift call, 1280 × 720](ink-lift.jpg) |

The test opened the map with the configured key at each location. It placed the solo player at the comparison coordinates and seeded matching exploration for the two overview frames. The lower lift used fresh exploration. Both small-viewport captures exercised the map’s drag and scroll handlers with synthetic input and checked the occupied rectangles for overlaps. [Farm edge, 960 × 540](ink-surface-edge.jpg) · [Intake edge, 960 × 540](ink-intake-edge.jpg).

## Fullscreen layout

The illustration fills the viewport. Floor tabs and controls use the HUD font and sit on top of the map. Opening centers the player at 1.7× the former scale. The mouse wheel can still return to the previous overview. The standalone conveyor phase banner has been removed.

Matched 1280 × 720 Solo Playtest captures show the [farmhouse](fullscreen-farm.jpg), [inspection station](fullscreen-inspection.jpg), and [lower lift](fullscreen-lift.jpg). The capture harness placed the player at each location and opened the runtime map. The first two views use matching seeded exploration. The lift starts with fresh fog.

At 960 × 540 the harness sent a right-button drag through the Game view and checked the resulting map center on both floors. [Farm edge](fullscreen-surface-edge.jpg) · [Intake edge](fullscreen-intake-edge.jpg).

## Charcoal texture

The two registered illustrations share a graphite-to-chalk palette, paper grain from Frank’s house and broken directional hatching. The shader uses illustration coordinates so the marks follow the drawing during navigation. It renders exploration and the shared HUD separately.

Matched Unity Solo Playtest frames at 1280 × 720 show [Frank’s house](charcoal-farm.jpg), [the inspection post](charcoal-inspection.jpg) and [the lower lift with fresh fog](charcoal-lift.jpg). The overview frames use identical player positions and exploration coverage.

## Dry-brush paint

Both illustrations use a painted pigment texture with long, broken bristle marks. Water carries longer strokes. On land the map samples shorter marks along architectural edges. This keeps openings and crossings in their registered positions. Fog, labels and controls are composited separately.

Matched Play Mode captures compare the preceding charcoal version and the paint at [the farmhouse](brush-farm.jpg), [the inspection post](brush-inspection.jpg) and [the lift with fresh fog](brush-lift.jpg).
