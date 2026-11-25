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
