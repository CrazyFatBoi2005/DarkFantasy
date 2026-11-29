# Interaction targeting, sheep tether and item release

- Physical shapes continue to govern collision. Independent interaction volumes govern aim; a valid action highlights the physical object, not the aim volume. The aim volume is editable on prefab and scene instances and visible as a Scene gizmo.
- The farm lantern must be targetable across its visible body without changing its carry or collision shape.
- A free tether post can be used when the player reaches it with the lead, regardless of where the led sheep is. After attachment the sheep stays active and roams within a bounded radius.
- E interacts and picks up; it never places or throws the held item. Q handles item release.
- Verify unobstructed aim, solid occlusion, the lantern and tether station in FranksConveyor, and both release bindings.
