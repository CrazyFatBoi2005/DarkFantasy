# Frank's illustrated atlas

Captured in the authored FranksConveyor Solo Playtest in Unity 6000.5.10f1, at 1280 × 720. The actor was placed at the same coordinates in the before and after open-map comparison. The two overview images use the same diagnostic exploration coverage.

The first-opening comparison starts with fresh exploration, then samples the normal exploration update while the player visits points along the forest road with the map closed. The distant yard remained hidden. The horizontal viewport starts at x = 0 and ends at x = 1280. The opening player marker comes from the same world coordinate calculation as the artwork. A right-button drag moved the viewport north. Opening again at a different position reset the center to that player position.

The Farm art is the chosen ImageGen treatment registered over the original orthographic shot's world rectangle, with the source-render treatment filling the rest of the world bounds. The Intake still uses its existing plan. The new floor-art texture uses the existing exploration mask and map coordinates. No exploration layout version change is needed.

A matched first-opening crop compares the 10 m and 12 m reveal radii. The final Solo Playtest recorded a 12 m circle and kept a distant point concealed. PlayerMapTests passed 23/23 after the change.

Separate-client co-op and player builds were outside this validation.
