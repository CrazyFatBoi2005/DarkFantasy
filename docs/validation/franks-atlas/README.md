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
