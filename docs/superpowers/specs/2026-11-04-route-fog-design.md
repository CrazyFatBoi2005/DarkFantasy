# Route fog — approved design

User approved implementation after the design dialogue on November 4.

A separate FogController enables/disables all world fog. Its baseline is always present when enabled. Each FogRoute is one transition between two complete FogState values: density, color, start/end visibility distances, outline softness. Intermediate scene handles define a smooth 3D path only. Multiple transitions use separate components. Progress is arc distance along that path, reversible, with endpoint clamping. Leaving the route's configurable corridor freezes the reached state per camera/player until re-entry. Highest inspector priority wins among eligible routes, with stable ties. Completed route states persist outside the corridor, superseded by another entered transition. Each camera/player owns its progress; no network/global shared player state.

Scene editor handles, labels A/B and intermediate points show the path and activation width. Inspector exposes endpoints, curve, priority, corridor radius and sampling resolution. At self-crossings use the previously followed path segment to avoid skipping to a distant part of the route. One local camera may optionally follow an explicit player Transform.

World fog renders after sky/opaque geometry and before transparents. Additive embers attenuate emission using their own geometric distance, not opaque background depth. Throw trajectory supplies DepthOnly and DepthNormals passes, preserving wall occlusion and near clarity. ASCII remains a common final pass for all effects. Old ASCII fog is suppressed whenever the new fog controller owns the pipeline, including when disabled; legacy scenes remain backward compatible until installation.

Validation: route bend/elevation/reversal/endpoints/off-route retention/priority/per-observer independence; fog-enabled render comparisons for near/far trajectory over different backgrounds, particle own-depth consistency and occlusion; shader compilation and renderer suite; game-scene captures and motion where available. Preserve unrelated main changes and integrate through Herdr.

Review clarification: a newly entered route supplies its interpolated state; camera output smooths toward it with configurable 0.2 s time constant (zero disables smoothing). Equal priorities retain the current route; otherwise first enabled route wins for a stable play-session tie. Explicit different priorities are recommended for intentional overlaps.
