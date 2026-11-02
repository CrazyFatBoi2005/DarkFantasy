# Parallel terminal reveal plan

**Goal:** Overlap glyph solving and complete the whole menu in 2.5 seconds.

- [x] Change per-glyph state to age = global tick - glyph index.
- [x] Share a duration-based schedule derived from the longest active label.
- [x] Verify overlapping candidates, RU/EN timing and existing source/input invariants.
- [x] Run full EditMode, bilingual layout checks and runtime 2.65-second completion assertion.
- [x] Capture updated 3-second Unity preview and preserve the prior implementation as history.
