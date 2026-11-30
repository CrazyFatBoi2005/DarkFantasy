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

## Interaction highlight

The standard interaction highlight is the **Inner** contour with the **Bone** look. The visible parts
of the target form one silhouette. The bright edge sits inside that silhouette and follows the
pixel width of the game camera. Foreground geometry clips the silhouette and the lantern's flame
billboard is excluded from its mask.

The **Conveyor Aim Highlight** component on the shared Player prefab exposes **Outline Style** and
**Outline Look**.

| Setting | Result |
| --- | --- |
| Inner | The standard soft inner edge |
| Double | The optional light contour with a dark outer edge |
| Bone | The quiet bone-coloured standard |
| Ember | An amber edge with a faint warm surface tint |
| Frost | A cool edge and one bright band rising as focus begins |
| Silver | A silver edge with a short brightness lift when focus begins |

The style and look can be combined. The selection and its acquisition time come from the local
player's interaction code. The URP pass calls the first shader pass to record the visible
silhouette and its depth, then calls the second pass to compare neighbouring pixels and blend the
contour. The colour presets change the blend and focus animation in that second pass.
