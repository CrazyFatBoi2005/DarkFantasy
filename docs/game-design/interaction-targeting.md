# Interaction targeting, sheep tether and item release

- Physical shapes continue to govern collision. Independent interaction volumes govern aim; a valid action highlights the physical object, not the aim volume. The aim volume is editable on prefab and scene instances and visible as a Scene gizmo.
- The farm lantern must be targetable across its visible body without changing its carry or collision shape.
- A free tether post can be used when the player reaches it with the lead, regardless of where the led sheep is. After attachment the sheep stays active and roams within a bounded radius.
- E interacts and picks up; it never places or throws the held item. Q handles item release.
- Verify unobstructed aim, solid occlusion, the lantern and tether station in FranksConveyor, and both release bindings.

## Unity authoring

Select a target and expand its physical collider object in the Hierarchy. Select the child
**Interaction Volume**. In **Box Collider**, use **Edit Collider** or edit **Center** and **Size**.
With **Gizmos** enabled the cyan wireframe shows the actual aim shape. Edit the prefab to change all
instances, or leave an override on the specific level instance. Do not resize its parent physical
collider to fix aiming. The aim collider is a trigger on the Ignore Raycast layer with collision
contacts excluded; gameplay's aim query explicitly includes it. The highlight uses the visible
target model, not the cyan aim box.

**DarkFantasy → Interaction → Add Missing Aim Volumes to Selected Roots** supplies the default for
an existing target. Aim normally stops at solid geometry. The group dialogue and the necromancer's
orb retain their existing proximity interaction rather than introducing a crosshair requirement.

## Farm and input

The project keeps the current sheep classification and pen rules. An unoccupied healthy-pen tie
post accepts the lead of a normal sheep if the player can reach the post, even while the sheep
is farther away. The tied sheep walks into the pen and roams within the **2.6 m** radius.
The pen still counts as ready only once the sheep are in place and the gate is secure.

**E** picks up or engages an interaction without freely releasing the held item. **Q** releases it:
tap when aiming at a valid nearby surface to place a light item, or tap into open space to quick
throw. Hold **Q** for a charged throw. An item that can only be placed uses its normal support
checks on **Q**. Handing a quest item to its designated socket remains a quest interaction rather
than a free placement.
