# Accepted decisions

## 2026-11-01 — open palm for pickup feedback

The user chose an open-palm icon over a general crosshair or item outline, and approved conditional visibility. The icon communicates that an item is reachable and takeable; target selection is shared with E to keep the feedback actionable.

## 2026-11-01 — timing-based throwing

The user requested holding E to preview a throw, releasing to throw, sinusoidal power and a hero-strength dependency. They approved normalising `(sin(x)+1)` by 2, a base-power × hero-strength-multiplier relationship, world-space technical trajectory/first-contact marker, and common ASCII rendering. Short E presses retain placement.

Rationale: oscillation makes release timing part of aiming. Preview communicates the immediate result so the difficulty comes from timing rather than hidden force. Strength sets the maximum range without replacing the timing mechanic. Bounded reusable buffers and render objects keep the preview cost limited to active aiming.

The initial phase, 1.6-second period, 3-second forecast and current numeric defaults are provisional tuning choices. Physical verification and rendering tests establish implementation behaviour; they do not establish player difficulty or balance.

## 2026-11-02 — terminal menu and physical party gathering

The user approved the terminal menu, adaptive RU/EN layout, animated zombie art for HOST/JOIN, muted/shrunk inactive choices and streamer code masking. The user chose connection room → physical hub → readiness through the shared portal. The prototype uses PortalFloor and a cancellable three-second gathering timer, with the existing Maze as a test destination. These UI/session changes are integrated alongside the existing item and locomotion work; see docs/ui/adaptive-menu.md for implementation limits and validation.

## 2026-11-04 — Fixed equipment prototype and deferred crafting

Accepted: retain six direct stat modifiers (STR/DEX/CON/INT/WIS/CHA), without manual progression; initial class numbers are playtest settings. Implement fixed typed equipment slots now. Free placement (including multiple hats and gloves worn on head/feet) and stitching same-type items are ideas explicitly deferred, not approved mechanics to implement now. See [deferred ideas](equipment-experiments-deferred.md) and [prototype rules and usage](item-mechanics-lab.md). Prototype effect combinations remain tunable; no production lobby/network or physics tuning is implied.

## 2026-11-04 — Use real models in mechanics experiments

User requires real project models instead of placeholders. ItemMechanicsLab now uses Gloom Sprout and existing fitted hat, boots and belt. Missing glove/garment art is excluded from its selectable catalog; do not silently generate paid assets. Architecture is an extensible tested prototype, not claimed production-ready or performance-profiled.
