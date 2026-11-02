# Accepted decisions

## 2026-11-01 — open palm for pickup feedback

The user chose an open-palm icon over a general crosshair or item outline, and approved conditional visibility. The icon communicates that an item is reachable and takeable; target selection is shared with E to keep the feedback actionable.

## 2026-11-01 — timing-based throwing

The user requested holding E to preview a throw, releasing to throw, sinusoidal power and a hero-strength dependency. They approved normalising `(sin(x)+1)` by 2, a base-power × hero-strength-multiplier relationship, world-space technical trajectory/first-contact marker, and common ASCII rendering. Short E presses retain placement.

Rationale: oscillation makes release timing part of aiming. Preview communicates the immediate result so the difficulty comes from timing rather than hidden force. Strength sets the maximum range without replacing the timing mechanic. Bounded reusable buffers and render objects keep the preview cost limited to active aiming.

The initial phase, 1.6-second period, 3-second forecast and current numeric defaults are provisional tuning choices. Physical verification and rendering tests establish implementation behaviour; they do not establish player difficulty or balance.
