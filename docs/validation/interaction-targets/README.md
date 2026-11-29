# Interaction volumes and item controls — Unity validation

Unity 6000.5.10f1, solo host for the farm scenario, plus Edit Mode tests (including Play Mode
coroutines). The first broad run covered 109 cases. After correcting the test setup and retesting,
108 distinct cases passed on their latest run. Two Castle tests remained red: the end-to-end
walkthrough stalled at crouching before it reached item handling (also seen in the separate Castle
validation), and the unchanged opening greeting has four sentences where the text test expects at
most three. The focused graphical run passed 52 of 53 cases. The separate graphical lantern outline test passed. No standalone remote client was run.

- **Lantern:** the actual FarmNetworkLantern prefab accepted an aim ray outside its solid body;
  the same ray selected and picked up the item. Picking it up disabled its world interaction
  trigger. Matched renders show the lantern silhouette before and after enabling the aim volume. A separate test verified that a solid wall hides a target.
- **Posts and sheep:** all 20 registered tie posts have separate saved aim volumes. The host
  aimed outside the physical post, got the tie prompt, and used E while the sheep was more than
  2.6 m away. The sheep entered the pen, moved at least 0.45 m over the next five seconds while
  staying within the 2.6 m radius, and kept the rope visible. The scenario also exercised cage
  delivery and the gate.
- **E/Q:** the graphical input fixture sent real Input System events. E kept the held object;
  tapping Q over reachable ground placed it at rest, and tapping Q into open space launched
  it forward. Other HUD, Castle hint and inspection regressions ran in the same editor.

## Comparison frames

| Ring lantern: ray outside the physical box | Same view: lantern outline visible once the aim trigger is enabled |
| --- | --- |
| ![No outline with the lantern aim collider disabled](lantern-physical-only.png) | ![The ring and lamp body outline when the aim collider is enabled](lantern-aim-volume.png) |

The lantern isolation fixture uses diagnostic lighting; see the farm captures below for in-level lighting.

| Physical post only (aim trigger disabled in the fixture) | Same aim with the trigger enabled |
| --- | --- |
| ![Crosshair beside the post, no tie prompt](post-physical-only.png) | ![Post outline and tie prompt](post-aim-with-sheep-apart.png) |

![Yard after tying the first sheep](tethered-sheep-roaming.png)

| Pressed E: the orange test item stays in hand | Pressed Q: the item rests on the ground |
| --- | --- |
| ![Held test item after E](e-keeps-item.png) | ![Placed item after Q](q-places-item.png) |

[Diagram of the aim collider and the solid collider](aim-volume.svg)
