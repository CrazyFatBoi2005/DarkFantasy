# Gait transition and momentum

Approved by user: transition0.3s; moderate heavy inertia without strong sway.

Keep existing longer stride, world movement speeds, shared walk/run phase and procedural foot contacts. Ease mixer weights over0.3s. Reuse existing arm/torso springs with bounded delayed horizontal acceleration; keep vertical landing response. Add restrained running upper-torso lean, damped during acceleration/braking. No new oscillation or controller movement. Reset added state when rig disables.

Validation: runtime compilation and independent source review; visual acceptance in test-scene patrol remains with user. Main risk is subjective lean/lag tuning; adjust from observed game feedback.
